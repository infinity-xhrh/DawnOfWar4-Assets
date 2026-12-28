using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace PhantomTitan;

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
 float phase,stride,idle,swing,attack,linger,check;
 bool shown,backwards,second;
 int next;
 sealed class Arm {
  internal RangedVisualPuppetWeapon channel;
  readonly Transform socket,elbow,barrel;
  readonly Vector3 rest;
  readonly Quaternion turn;
  readonly int side;
  internal float weight;
  float kick=1,shotTime=-1;
  bool firing;
  Vector3 target;
  internal Arm(Transform root,Transform[] rig,int index){
   side=index;elbow=rig[side==0?23:46];barrel=rig[side==0?25:48];
   string key=side==0?"eff_R_heavyonslaughtgatlingcannon":"eff_heavyflamer";
   socket=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name==key);
   if(socket!=null){rest=socket.localPosition;turn=socket.localRotation;}else Msg.LogWarning("No socket "+key);
  }
  internal void Reset(){
   if(socket!=null)socket.SetLocalPositionAndRotation(rest,turn);
   weight=0;kick=1;firing=false;shotTime=-1;
  }
  internal void Read(float dt){
   var aim=channel?.AttackTarget??channel?.AimTarget;
   if(aim!=null)target=aim.RangedHitPosition;
   float stamp=channel?.FireControlModule?.LastShotTime??-1;
   bool shot=channel!=null&&(channel._visualState&VisualWeaponState.Shooting)!=0;
   // Persistent beams can refresh the shot timestamp for every damage tick.
   // The barrel should kick once at the start of a sustained burst.
   bool fired=shotTime>=0&&stamp>shotTime&&(side==0||stamp-shotTime>.34f);
   shotTime=stamp;
   if(kick>=.534f&&(fired||shot&&!firing)){
    kick=.18f;
#if DEBUG
    Info($"Shot {side} at {target}, socket {socket?.position}");
#endif
   }
   firing=shot;weight=Mathf.MoveTowards(weight,aim!=null?1:0,dt*6);
  }
  internal void Pose(float dt,float melee){
   var axis=Garage.Axis[side];
   if(weight>0){
    // Rotate around the elbow, then correct the residual lateral barrel offset.
    for(int pass=0;pass<2;pass++){
     var d=target-barrel.position;
     if(d.sqrMagnitude<.1f)break;
     var correction=Quaternion.FromToRotation(barrel.TransformDirection(axis),d);
     float t=weight*(1-melee);
     elbow.rotation=Quaternion.Slerp(Quaternion.identity,correction,pass==0?t:t*t)*elbow.rotation;
    }
   }
   if(kick<.534f){
    barrel.position-=barrel.TransformDirection(axis)*Garage.Kick(side,kick);
    kick+=dt;
   }
   if(socket!=null)socket.SetPositionAndRotation(barrel.TransformPoint(Garage.Tip[side]),
    Quaternion.LookRotation(barrel.TransformDirection(axis),Vector3.up));
  }
 }
 internal Walker(VehicleVisualPuppet puppet){
  p=puppet;owner=p.UnitEntityId;root=p.Model.transform;
  stock=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(o=>(Renderer)o)
   .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(o=>(Renderer)o)).ToArray();
  if(stock.Length==0)throw new InvalidOperationException("No vehicle renderer");
  hidden=new bool[stock.Length];
  var driver=stock[0];uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
  body=new GameObject("Aeldari Phantom").transform;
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
    skin.localBounds=new Bounds(new Vector3(0,8,1),new Vector3(35,29,38));
    skin.sharedMaterial=Garage.Finish[i];skin.renderingLayerMask=layers;
    skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
    skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   }
   arms[0]=new Arm(root,rig,0);arms[1]=new Arm(root,rig,1);
   idle=(p.EntityId&15)/16f;
   Info($"Phantom assembled for {owner}, vehicle {p.EntityId}, scale {body.lossyScale}");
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
   shown=true;last=root.position;body.gameObject.SetActive(true);
  }
  if(--next<=0){
   next=24;
   if(p._weapons?._visualWeapons!=null)foreach(var pair in p._weapons._visualWeapons){
    var w=pair.Value?.TryCast<RangedVisualPuppetWeapon>();
    if(w!=null){
     var key=w.WeaponData.WeaponSharedData.Identifier;
     if(key==Pulse||key==Lance)arms[key==Pulse?0:1].channel=w;
    }else melee??=pair.Value?.TryCast<MeleeVisualPuppetWeapon>();
   }
  }
  float dt=Math.Clamp(Time.deltaTime,0,.08f),ds=Vector3.Dot(root.position-last,root.forward);
  last=root.position;
  if(Math.Abs(ds)>1.75f)ds=0;
  if(Math.Abs(ds)>.005f)backwards=ds<0;
  phase=Mathf.Repeat(phase+Math.Abs(ds)/9.33f,1);
  idle=Mathf.Repeat(idle+dt/8,1);
  stride=Mathf.MoveTowards(stride,Math.Min(1,Math.Abs(ds)/Math.Max(.001f,dt*2.6f)),dt*4);
  foreach(var arm in arms)arm.Read(dt);
  float aim=Math.Max(arms[0].weight,arms[1].weight);
  if((check-=dt)<=0){
   check=.12f;
   if(melee?.AttackTarget!=null||p._inCoDi||Battle.CombatSystem.IsInCombat(p.EntityId,WeaponIterationMode.SelfOnly,CombatInteractionType.Melee))linger=.34f;
  }
  linger=Math.Max(0,linger-dt);
  swing=Mathf.MoveTowards(swing,linger>0?1:0,dt*5);
  if(swing>0){attack+=dt*.5f;if(attack>=1){attack-=1;second=!second;}}else attack=0;
  var rest=new Motion.Sample(0,idle);var run=new Motion.Sample(backwards?2:1,phase);
  var ready=new Motion.Sample(5,idle);var hit=new Motion.Sample(second?4:3,attack);
  for(int j=0;j<rig.Length;j++){
   var pose=rest.Joint(j);
   if(aim>0&&j>=19&&j<=64)pose=pose.Mix(ready.Joint(j),aim);
   if(stride>0)pose=pose.Mix(run.Joint(j),stride);
   if(swing>0)pose=pose.Mix(hit.Joint(j),swing);
   rig[j].SetLocalPositionAndRotation(pose.Point,pose.Turn);
  }
  foreach(var arm in arms)arm.Pose(dt,swing);
#if DEBUG
  if(Time.frameCount%90==0)Info($"Pose #{owner} root {root.position}, stride={stride:F2}, melee={swing:F2}, L={arms[0].channel!=null} R={arms[1].channel!=null} aim={aim:F2}");
#endif
  return true;
 }
}
