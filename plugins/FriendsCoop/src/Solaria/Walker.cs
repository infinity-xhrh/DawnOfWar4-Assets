using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace Solaria;

// Pure presentation. No simulation writes from the render thread.
sealed class Walker:IDisposable {
 readonly VehicleVisualPuppet p;
 readonly int owner;
 readonly Transform root,body;
 readonly Transform[] rig=new Transform[Motion.Count];
 readonly Renderer[] stock;
 readonly bool[] hidden;
 readonly Arm[] arms=new Arm[2];
 MeleeVisualPuppetWeapon melee;
 Vector3 last;
 float stride,phase,turn,pivot,yaw,idle,swing,attack,linger,check,elapsed;
 int idleTrack=23,cycle,contact=-1;
 bool shown,backwards,second;
 int next;
 readonly SkinnedMeshRenderer[] skins=new SkinnedMeshRenderer[Garage.Parts.Length];
 readonly List<(Transform socket,Vector3 rest,Quaternion turn,Vector3 tip)> pod=new();
 bool hot;
 FireEffects effects;
 float fire,firePhase,abilityClock=-1,blast;
 int activeSkill;
 sealed class Arm {
  internal RangedVisualPuppetWeapon channel;
  readonly Transform socket,cup,barrel;
  readonly Vector3 rest,tip;
  readonly Quaternion turn;
  readonly int side;
  internal float weight,shotAge=2;
  internal WeaponModelId gun=WeaponModelId.Invalid;
  float shotTime=-1;
  bool firing;
  Vector3 target;
  internal Arm(Transform root,Transform[] rig,int index){
   // The mirrored RGM bind has the left-labelled barrel on Unity's +X side.
   side=index;cup=rig[index==0?42:52];barrel=rig[index==0?44:54];
   tip=new Vector3(side==0?.009f:-.009f,-.025f,2.916f);
   string key=side==0?"eff_R_heavyonslaughtgatlingcannon":"eff_heavyflamer";
   socket=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name==key);
   if(socket!=null){rest=socket.localPosition;turn=socket.localRotation;}else Msg.LogWarning("No socket "+key);
  }
  internal void Reset(){
   if(socket!=null)socket.SetLocalPositionAndRotation(rest,turn);
   weight=0;shotAge=2;firing=false;shotTime=-1;channel=null;
  }
  internal void Read(float dt){
   var aim=channel?.AttackTarget??channel?.AimTarget;
   if(aim!=null)target=aim.RangedHitPosition;
   float stamp=channel?.FireControlModule?.LastShotTime??-1;
   bool shot=channel!=null&&(channel._visualState&VisualWeaponState.Shooting)!=0;
   shotAge+=dt;
   if((shotTime>=0&&stamp>shotTime)||shot){
#if DEBUG
    if(!firing&&shotAge>.5f)Info($"Shot {side} -> {target}, socket {socket?.position}, muzzle {barrel.TransformPoint(tip)}");
#endif
    shotAge=0;
   }
   shotTime=stamp;firing=shot;
   weight=Mathf.MoveTowards(weight,aim!=null?1:0,dt*6);
  }
  internal void Pose(float limit,float sweep){
   float t=limit*weight;
   if(t>.001f){
    var d=target-barrel.position;
    if(d.sqrMagnitude>.1f){
     var correction=Quaternion.FromToRotation(barrel.forward,d);
     var delta=Quaternion.RotateTowards(Quaternion.identity,correction,70);
     cup.rotation=Quaternion.SlerpUnclamped(Quaternion.identity,delta,t)*cup.rotation;
    }
   }
   if(sweep>0)cup.rotation=Quaternion.AngleAxis(side==0?sweep:-sweep,Vector3.up)*cup.rotation;
   if(socket!=null)socket.SetPositionAndRotation(barrel.TransformPoint(tip),Quaternion.LookRotation(barrel.forward,Vector3.up));
  }
 }
 void AttachPod(){
  string[] keys={"L1","L","L3","L2","R1","R","R3","R2"};
  var points=root.GetComponentsInChildren<Transform>(true);
  for(int n=0;n<6;n++){
   var socket=points.FirstOrDefault(o=>o.name=="eff_fraglauncher_"+keys[n]);
   if(socket==null)continue;
   float x=(n%2==0?-1:1)*(n<2?.919f:.537f);
   pod.Add((socket,socket.localPosition,socket.localRotation,new Vector3(x,n<2?.716f:n<4?.937f:.495f,n<2?1.1f:1.15f)));
  }
  if(pod.Count!=6)Msg.LogWarning($"Ironstorm sockets {pod.Count}/6");
 }
 internal Walker(VehicleVisualPuppet puppet){
  p=puppet;owner=p.UnitEntityId;root=p.Model.transform;
  stock=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(o=>(Renderer)o)
   .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(o=>(Renderer)o)).ToArray();
  if(stock.Length==0)throw new InvalidOperationException("No vehicle renderer");
  hidden=new bool[stock.Length];
  var driver=stock[0];uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
  body=new GameObject("Imperial Knight Solaria").transform;
  body.gameObject.SetActive(false);body.SetParent(root,false);
  try{
   for(int j=0;j<rig.Length;j++){
    int parent=Motion.Parent[j];rig[j]=new GameObject(Motion.Names[j]).transform;
    rig[j].SetParent(parent<0?body:rig[parent],false);
    rig[j].localPosition=Motion.Bind[j]-(parent<0?Vector3.zero:Motion.Bind[parent]);
   }
   for(int i=0;i<Garage.Parts.Length;i++){
    var obj=new GameObject(Garage.Names[i]){layer=driver.gameObject.layer};
    obj.transform.SetParent(body,false);
    var skin=skins[i]=obj.AddComponent<SkinnedMeshRenderer>();
    skin.sharedMesh=Garage.Parts[i];skin.bones=rig;skin.rootBone=body;
    skin.quality=SkinQuality.Bone4;skin.skinnedMotionVectors=true;
    skin.localBounds=new Bounds(new Vector3(0,6,0),new Vector3(32,29,32));
    skin.sharedMaterial=Garage.Finish[i];skin.renderingLayerMask=layers;
    skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
    skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   }
   arms[0]=new Arm(root,rig,0);arms[1]=new Arm(root,rig,1);
   AttachPod();
   idle=(p.EntityId&15)/16f;
   Info($"Solaria assembled for {owner}, vehicle {p.EntityId}, scale {body.lossyScale}");
  }catch{Dispose();throw;}
 }
 void Hide(){
  if(body!=null)body.gameObject.SetActive(false);
  for(int i=0;i<stock.Length;i++)if(stock[i]!=null)stock[i].forceRenderingOff=hidden[i];
  foreach(var arm in arms)arm?.Reset();
  foreach(var m in pod)if(m.socket!=null)m.socket.SetLocalPositionAndRotation(m.rest,m.turn);
  shown=false;
 }
 public void Dispose(){if(shown)Hide();effects?.Dispose();if(body!=null)U.Destroy(body.gameObject);}
 internal bool Frame(VehicleSystem system){
  if(root==null||body==null||p.Model==null||p.Model.transform!=root||p.UnitEntityId!=owner||!Factory.Ours(p.Identifier))return false;
  var service=PuppetFactory.Instance?.EntityService;
  if(!p.IsVisible||!root.gameObject.activeInHierarchy||service==null||!service.IsVisibleInFogOfWar(owner,out bool fog)||fog){
   if(shown)Hide();effects?.Hide();return true;
  }
  if(!shown){
   for(int i=0;i<stock.Length;i++)if(stock[i]!=null){hidden[i]=stock[i].forceRenderingOff;stock[i].forceRenderingOff=true;}
   shown=true;next=0;last=root.position;yaw=root.eulerAngles.y;body.gameObject.SetActive(true);
  }
  if(--next<=0){
   next=24;
   if(p._weapons?._visualWeapons!=null)foreach(var pair in p._weapons._visualWeapons){
    var w=pair.Value?.TryCast<RangedVisualPuppetWeapon>();
    if(w!=null){
     var key=w.WeaponData.WeaponSharedData.Identifier;
     if(key==Right||key==Left){
      var arm=arms[key==Right?0:1];arm.channel=w;arm.gun=pair.Key;
     }
    }else melee??=pair.Value?.TryCast<MeleeVisualPuppetWeapon>();
   }
  }
  float dt=Math.Clamp(Time.deltaTime,0,.08f),ds=Vector3.Dot(root.position-last,root.forward);
  float angle=Mathf.DeltaAngle(yaw,root.eulerAngles.y);
  last=root.position;yaw=root.eulerAngles.y;
  if(Math.Abs(ds)>1.75f)ds=0;
  if(Math.Abs(ds)>.005f)backwards=ds<0;
  // Travel for a complete pair of footsteps, from the planted ankle track.
  phase=Mathf.Repeat(phase+Math.Abs(ds)/6.9333f,1);
  stride=Mathf.MoveTowards(stride,Math.Min(1,Math.Abs(ds)/Math.Max(.001f,dt*2.4f)),dt*6);
  turn=Mathf.MoveTowards(turn,Math.Clamp(angle/Math.Max(.01f,dt*75f),-1,1),dt*6);
  pivot=Mathf.Repeat(pivot+Math.Abs(angle)/90f,1);
  idle+=dt/Motion.Duration(idleTrack);
  if(idle>=1){idle-=1;idleTrack=23-cycle++%4;}
  foreach(var arm in arms)arm.Read(dt);
  float aim=Math.Max(arms[0].weight,arms[1].weight);
  if((check-=dt)<=0){
   check=.12f;
   if(melee?.AttackTarget!=null||p._inCoDi||Battle.CombatSystem.IsInCombat(p.EntityId,WeaponIterationMode.SelfOnly,CombatInteractionType.Melee))linger=.34f;
  }
  linger=Math.Max(0,linger-dt);
  swing=Mathf.MoveTowards(swing,linger>0?1:0,dt*5);
  if(swing>0){attack+=dt/3f;if(attack>=1){attack-=1;second=!second;}}else attack=0;
  // Stun, recovery and collapse are visual reactions to native state only.
  void React(int index){contact=index;elapsed=0;}
  elapsed+=dt;
  if(p.IsEnabled==EnablingState.Dying){
   if(contact!=32)React(32);
  }else if(p.IsEnabled==EnablingState.Disabled){
   if(contact!=27&&contact!=29)React(29);
   if(contact==29&&elapsed>=Motion.Duration(29))React(27);
  }else if(contact==27||contact==29)React(28);
  else if(contact==28&&elapsed>=Motion.Duration(28))React(-1);
  float t=contact>=0?elapsed/Motion.Duration(contact):0;
  float reaction=contact==28?Mathf.Clamp01((1-t)*3):contact<0?0:1;
  var stunned=new Motion.Sample(contact<0?23:contact,contact==27?Mathf.Repeat(t,1):Math.Min(t,1));
  var rest=new Motion.Sample(idleTrack,idle);var run=new Motion.Sample(backwards?11:10,phase);
  var step=new Motion.Sample(turn>0?12:16,pivot);
  var ready=new Motion.Sample(7,idle);
  var hit=new Motion.Sample(second?24:25,attack);
  var state=Simulation.View(owner);
  if(hot!=state.Hot){
   hot=state.Hot;
   for(int i=0;i<skins.Length;i++)skins[i].sharedMaterial=hot?Garage.Hot[i]:Garage.Finish[i];
  }
  bool shooting=state.Firing||arms[0].shotAge<.2f||arms[1].shotAge<.2f;
  fire=Mathf.MoveTowards(fire,shooting?1:0,dt*7);
  firePhase=Mathf.Repeat(firePhase+dt/Motion.Duration(6),1);
  var recoil=new Motion.Sample(6,firePhase);
  int skill=state.Sweep>=0?1:state.Salvo>=0?2:0;
  float stamp=skill==1?state.Sweep:state.Salvo;
  if(skill!=activeSkill||Math.Abs(stamp-abilityClock)>.18f)abilityClock=stamp;
  else abilityClock=Mathf.MoveTowards(abilityClock,stamp,dt*1.25f);
  activeSkill=skill;
  float clock=abilityClock;
  bool sweep=skill==1;
  float finish=sweep?6:4,exit=sweep?5:2.6f,windup=sweep?1:.42f;
  int clip=clock<windup?(sweep?39:35):clock<exit?(sweep?40:36):(sweep?37:34);
  var ability=new Motion.Sample(clip,clock<windup?clock/windup:clock<exit?(clock-windup)/(exit-windup):(clock-exit)/(finish-exit));
  float blend=skill==0?0:Mathf.Clamp01(Math.Min(clock,finish-clock)*5);
  for(int j=0;j<rig.Length;j++){
   var pose=rest.Joint(j);
   if(Math.Abs(turn)>.01f)pose=pose.Mix(step.Joint(j),Math.Abs(turn));
   if(stride>0)pose=pose.Mix(run.Joint(j),stride);
   float upper=j>=27&&j<=54?1:(1-stride)*(1-Math.Abs(turn));
   if(aim>0)pose=pose.Mix(ready.Joint(j),upper*aim);
   if(fire>0)pose=pose.Mix(recoil.Joint(j),upper*fire);
   if(swing>0)pose=pose.Mix(hit.Joint(j),swing);
   if(blend>0)pose=pose.Mix(ability.Joint(j),blend);
   if(reaction>0)pose=pose.Mix(stunned.Joint(j),reaction);
   rig[j].SetLocalPositionAndRotation(pose.Point,pose.Turn);
  }
  bool sweeping=sweep&&clock>=1&&clock<5&&reaction==0;
  float angleOut=sweeping?43.5f*Mathf.Sin((clock-1)*Mathf.PI/4):0;
  foreach(var arm in arms)arm.Pose((1-swing)*(1-reaction)*(1-blend),angleOut);
  foreach(var m in pod)if(m.socket!=null)m.socket.SetPositionAndRotation(rig[34].TransformPoint(m.tip),rig[34].rotation);
  bool burning=state.Burn>=0&&system.VisionService!=null&&system.VisionService.IsPositionKnown(new Vector2(state.Impact.X,-state.Impact.Y));
  if(sweeping||burning){
   effects??=new FireEffects(skins[0]);
   if(sweeping){effects.Tracers(rig[44],clock);effects.Tracers(rig[54],clock+.038f);}
   if(burning)effects.Burn(state.Impact,state.Burn);
   effects.Draw();
  }else effects?.Hide();
  if(sweeping&&(blast-=dt)<=0){
   blast=.105f;
   foreach(var arm in arms)if(arm.gun!=WeaponModelId.Invalid)p.ShootManually(arm.gun,0);
  }
#if DEBUG
  if(Time.frameCount%90==0)Info($"Pose #{owner} root {root.position}, stride={stride:F2}, melee={swing:F2}, L={arms[0].channel!=null} R={arms[1].channel!=null} aim={aim:F2}");
#endif
  return true;
 }
}
