using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace MadDread;

// Pure presentation. The pose never affects simulation hits or targeting.
sealed class Walker:IDisposable {
 readonly VehicleVisualPuppet p;
 readonly int owner;
 readonly Transform root,body;
 readonly Transform[] rig=new Transform[Motion.Count];
 readonly Renderer[] stock;
 readonly bool[] hidden;
 readonly SkinnedMeshRenderer[] skins=new SkinnedMeshRenderer[6];
 Vector3 last;
 float phase,stride,idle,age,turn,lastYaw;
 bool shown,backwards,raging;
 int idleClip=15,cycle;
 int reaction=-1,track=-1;
 float acted,sampled,seen,displayPhase,turnPhase;
 Simulation.Pose Display(Simulation.Pose state,float dt){
  bool dying=p.IsEnabled==EnablingState.Dying;
  bool stunned=p.IsEnabled==EnablingState.Disabled&&state.Clip<31;
  void Play(int clip){reaction=clip;acted=0;}
  if(dying){
   if(reaction!=27&&reaction!=28)Play(backwards?28:27);
  }else if(stunned){
   if(reaction!=22&&reaction!=24)Play(24);
   if(reaction==24&&acted>=Motion.Duration(24))Play(22);
  }else if(reaction==24||reaction==22)Play(23);
  else if(raging&&!state.Rage&&state.Fury>=1000&&state.Weight==0)Play(34);
  if(reaction>=0){
   acted+=dt;
   float t=acted/Motion.Duration(reaction);
   if(reaction==22)t=Mathf.Repeat(t,1);
   else if(!dying&&(t>=1||!stunned&&state.Weight>0))reaction=-1;
   if(reaction>=0)return state with{Clip=reaction,Phase=Mathf.Clamp01(t),Weight=1};
  }
  if(track!=state.Clip||state.Phase<seen||state.Phase-seen>.18f){
   track=state.Clip;displayPhase=seen=sampled=state.Phase;
  }else if(seen!=state.Phase){
   sampled=displayPhase;seen=state.Phase;
  }
  // Animate between confirmed 16 Hz samples, even on high-refresh displays.
  displayPhase=Mathf.MoveTowards(displayPhase,seen,Mathf.Abs(seen-sampled)*dt*16);
  return state with{Phase=displayPhase};
 }
 internal Walker(VehicleVisualPuppet puppet){
  p=puppet;owner=p.UnitEntityId;root=p.Model.transform;
  stock=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(o=>(Renderer)o)
   .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(o=>(Renderer)o)).ToArray();
  if(stock.Length==0)throw new InvalidOperationException("No vehicle renderer");
  hidden=new bool[stock.Length];
  var driver=stock[0];Markers.SetDriver(driver);uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
  body=new GameObject("Mad Dread").transform;
  body.gameObject.SetActive(false);body.SetParent(root,false);
  try{
   for(int j=0;j<rig.Length;j++){
    int parent=Motion.Parent[j];rig[j]=new GameObject(Motion.Names[j]).transform;
    rig[j].SetParent(parent<0?body:rig[parent],false);
    rig[j].localPosition=Motion.Bind[j]-(parent<0?Vector3.zero:Motion.Bind[parent]);
   }
   for(int i=0;i<skins.Length;i++){
    var obj=new GameObject(Garage.Names[i]){layer=driver.gameObject.layer};
    obj.transform.SetParent(body,false);
    var skin=skins[i]=obj.AddComponent<SkinnedMeshRenderer>();
    skin.sharedMesh=Garage.Parts[i];skin.bones=rig;skin.rootBone=body;
    skin.quality=SkinQuality.Bone4;skin.skinnedMotionVectors=true;
    skin.localBounds=new Bounds(new Vector3(0,2,1),new Vector3(22,26,26));
    skin.sharedMaterial=Garage.Finish[i];skin.renderingLayerMask=layers;
    skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
    skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   }
   idle=(p.EntityId&15)/16f;
   Info($"Mad Dread assembled for {owner}, vehicle {p.EntityId}, scale {body.lossyScale}");
  }catch{Dispose();throw;}
 }
 void Hide(){
  if(body!=null)body.gameObject.SetActive(false);
  for(int i=0;i<stock.Length;i++)if(stock[i]!=null)stock[i].forceRenderingOff=hidden[i];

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
   shown=true;last=root.position;lastYaw=root.eulerAngles.y;body.gameObject.SetActive(true);
  }
  float dt=Math.Clamp(Time.deltaTime,0,.08f),ds=Vector3.Dot(root.position-last,root.forward);
  if(dt<=0)return true;
  float angle=Mathf.DeltaAngle(lastYaw,root.eulerAngles.y);
  lastYaw=root.eulerAngles.y;last=root.position;
  if(Math.Abs(ds)>2)ds=0;
  if(Math.Abs(ds)>.005f)backwards=ds<0;
  float speed=Math.Abs(ds)/dt;
  phase=Mathf.Repeat(phase+Math.Abs(ds)/7.3f,1);
  stride=Mathf.MoveTowards(stride,Math.Min(1,speed/2.4f),dt*6);
  turn=Mathf.MoveTowards(turn,Math.Clamp(angle/dt/90,-1,1),dt*7);
  if(speed>.3f||Math.Abs(turn)>.18f){idleClip=15;age=0;}
  age+=dt;idle+=dt/Motion.Duration(idleClip);
  if(idle>=1){
   idle-=1;
   if(age>5){idleClip=12+cycle++%3;age=0;}else idleClip=15;
  }
  var state=Display(Simulation.View(owner),dt);
  if(raging!=state.Rage){
   raging=state.Rage;
   for(int i=0;i<skins.Length;i++)skins[i].sharedMaterial=raging?Garage.Enraged[i]:Garage.Finish[i];
  }
  int gait=backwards?(speed>6.5f?0:2):(speed>6.5f?1:3);
  var rest=new Motion.Sample(idleClip,idle);var run=new Motion.Sample(gait,phase);
  if(Math.Abs(turn)<.02f)turnPhase=0;
  else turnPhase=Mathf.Repeat(turnPhase+Math.Abs(angle)/90f,1);
  var pivot=new Motion.Sample(turn>0?4:8,turnPhase);
  var special=new Motion.Sample(state.Clip,state.Phase);
  for(int j=0;j<rig.Length;j++){
   var pose=rest.Joint(j);
   if(Math.Abs(turn)>.02f)pose=pose.Mix(pivot.Joint(j),Math.Abs(turn));
   if(stride>0)pose=pose.Mix(run.Joint(j),stride);
   if(state.Weight>0)pose=pose.Mix(special.Joint(j),state.Weight);
   rig[j].SetLocalPositionAndRotation(pose.Point,pose.Turn);
  }
  return true;
 }
}
