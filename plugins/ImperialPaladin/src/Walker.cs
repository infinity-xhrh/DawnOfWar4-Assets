using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace ImperialPaladin;

// Pure presentation. Only the game's weapon simulation deals damage.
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
 int idleTrack=19,cycle,contact=-1;
 bool shown,backwards,second;
 int next;
 // Animated attachment points from the RGM bind frames, mirrored along X.
 // Neither an aim correction nor a missing socket changes the weapon simulation.
 sealed class Arm {
  internal RangedVisualPuppetWeapon channel;
  readonly Transform socket,joint;
  readonly Vector3 rest,tip;
  readonly Quaternion turn;
  readonly int side;
  internal float weight,shotAge=2;
  float shotTime=-1;
  bool firing;
  Vector3 target;
  internal Arm(Transform root,Transform[] rig,int index){
   side=index;joint=rig[index==0?52:34];
   tip=index==0?new Vector3(-.052f,-.723f,6.417f):new Vector3(-.001f,-.011f,3.023f);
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
   if((shotTime>=0&&stamp>shotTime)||(shot&&!firing)){
    shotAge=0;
#if DEBUG
    Info($"Shot {side} t={stamp:F3} -> {target}, socket {socket?.position}, muzzle {joint.TransformPoint(tip)}");
#endif
   }
   shotTime=stamp;firing=shot;
   weight=Mathf.MoveTowards(weight,aim!=null?1:0,dt*6);
  }
  internal void Pose(float limit){
   float t=limit*weight;
   if(t>.001f){
    // Account for the barrel below the wrist. Offsets are in the weapon frame.
    var d=target-joint.TransformPoint(new Vector3(tip.x,tip.y,0));
    if(d.sqrMagnitude>.1f){
     var correction=Quaternion.FromToRotation(joint.forward,d);
     var delta=Quaternion.RotateTowards(Quaternion.identity,correction,side==0?65:73);
     joint.rotation=Quaternion.SlerpUnclamped(Quaternion.identity,delta,t)*joint.rotation;
    }
   }
   if(socket!=null)socket.SetPositionAndRotation(joint.TransformPoint(tip),Quaternion.LookRotation(joint.forward,Vector3.up));
  }
 }
 internal Walker(VehicleVisualPuppet puppet){
  p=puppet;owner=p.UnitEntityId;root=p.Model.transform;
  stock=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(o=>(Renderer)o)
   .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(o=>(Renderer)o)).ToArray();
  if(stock.Length==0)throw new InvalidOperationException("No vehicle renderer");
  hidden=new bool[stock.Length];
  var driver=stock[0];uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
  body=new GameObject("Imperial Knight Paladin").transform;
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
    var skin=obj.AddComponent<SkinnedMeshRenderer>();
    skin.sharedMesh=Garage.Parts[i];skin.bones=rig;skin.rootBone=body;
    skin.quality=SkinQuality.Bone4;skin.skinnedMotionVectors=true;
    skin.localBounds=new Bounds(new Vector3(0,6,0),new Vector3(32,29,32));
    skin.sharedMaterial=Garage.Finish[i];skin.renderingLayerMask=layers;
    skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
    skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   }
   arms[0]=new Arm(root,rig,0);arms[1]=new Arm(root,rig,1);
   idle=(p.EntityId&15)/16f;
   Info($"Paladin assembled for {owner}, vehicle {p.EntityId}, scale {body.lossyScale}");
  }catch{Dispose();throw;}
 }
 void Hide(){
  if(body!=null)body.gameObject.SetActive(false);
  for(int i=0;i<stock.Length;i++)if(stock[i]!=null)stock[i].forceRenderingOff=hidden[i];
  foreach(var arm in arms)arm?.Reset();
  shown=false;
 }
 public void Dispose(){if(shown)Hide();if(body!=null)U.Destroy(body.gameObject);}
 internal bool Frame(){
  if(root==null||body==null||p.Model==null||p.Model.transform!=root||p.UnitEntityId!=owner||!Factory.Ours(p.Identifier))return false;
  var service=PuppetFactory.Instance?.EntityService;
  if(!p.IsVisible||!root.gameObject.activeInHierarchy||service==null||!service.IsVisibleInFogOfWar(owner,out bool fog)||fog){
   if(shown)Hide();return true;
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
     if(key==CannonKey||key==StubberKey)arms[key==CannonKey?0:1].channel=w;
    }else melee??=pair.Value?.TryCast<MeleeVisualPuppetWeapon>();
   }
  }
  float dt=Math.Clamp(Time.deltaTime,0,.08f),ds=Vector3.Dot(root.position-last,root.forward);
  float angle=Mathf.DeltaAngle(yaw,root.eulerAngles.y);
  last=root.position;yaw=root.eulerAngles.y;
  if(Math.Abs(ds)>1.75f)ds=0;
  if(Math.Abs(ds)>.005f)backwards=ds<0;
  // Travel for a complete pair of footsteps, from the planted ankle track.
  phase=Mathf.Repeat(phase+Math.Abs(ds)/(backwards?6.9333f:6.2667f),1);
  stride=Mathf.MoveTowards(stride,Math.Min(1,Math.Abs(ds)/Math.Max(.001f,dt*2.4f)),dt*6);
  turn=Mathf.MoveTowards(turn,Math.Clamp(angle/Math.Max(.01f,dt*75f),-1,1),dt*6);
  pivot=Mathf.Repeat(pivot+Math.Abs(angle)/90f,1);
  idle+=dt/Motion.Duration(idleTrack);
  if(idle>=1){idle-=1;idleTrack=19-cycle++%4;}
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
   if(contact!=28)React(28);
  }else if(p.IsEnabled==EnablingState.Disabled){
   if(contact!=23&&contact!=25)React(25);
   if(contact==25&&elapsed>=Motion.Duration(25))React(23);
  }else if(contact==23||contact==25)React(24);
  else if(contact==24&&elapsed>=Motion.Duration(24))React(-1);
  float t=contact>=0?elapsed/Motion.Duration(contact):0;
  float reaction=contact==24?Mathf.Clamp01((1-t)*3):contact<0?0:1;
  var stunned=new Motion.Sample(contact<0?19:contact,contact==23?Mathf.Repeat(t,1):Math.Min(t,1));
  var rest=new Motion.Sample(idleTrack,idle);var run=new Motion.Sample(backwards?6:7,phase);
  var step=new Motion.Sample(turn>0?8:12,pivot);
  var ready=new Motion.Sample(4,Mathf.Repeat(idle*3,1));
  var hit=new Motion.Sample(second?20:21,attack);
  float kick=arms[0].shotAge/Motion.Duration(3);
  float fire=Mathf.Clamp01((1-kick)*4);
  var recoil=new Motion.Sample(3,kick);
  for(int j=0;j<rig.Length;j++){
   var pose=rest.Joint(j);
   if(Math.Abs(turn)>.01f)pose=pose.Mix(step.Joint(j),Math.Abs(turn));
   if(stride>0)pose=pose.Mix(run.Joint(j),stride);
   // Keep the feet in their locomotion clip while firing on the move.
   float upper=(j>=30&&j<=52)?1:(1-stride)*(1-Math.Abs(turn));
   if(aim>0)pose=pose.Mix(ready.Joint(j),upper*aim);
   if(fire>0)pose=pose.Mix(recoil.Joint(j),upper*fire);
   if(swing>0)pose=pose.Mix(hit.Joint(j),swing);
   if(reaction>0)pose=pose.Mix(stunned.Joint(j),reaction);
   rig[j].SetLocalPositionAndRotation(pose.Point,pose.Turn);
  }
  foreach(var arm in arms)arm.Pose((1-swing)*(1-reaction));
#if DEBUG
  if(Time.frameCount%90==0)Info($"Pose #{owner} root {root.position}, stride={stride:F2}, melee={swing:F2}, L={arms[0].channel!=null} R={arms[1].channel!=null} aim={aim:F2}");
#endif
  return true;
 }
}

