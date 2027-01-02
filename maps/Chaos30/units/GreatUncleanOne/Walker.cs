using Assets.Code.Gameplay.Vehicles;
using KingArt.Entities;
namespace GreatUncleanOne;

sealed class Walker : IDisposable {
 const float Scale=1.76f;
 readonly VehicleVisualPuppet puppet;
 readonly Transform root,body;
 readonly int owner,member;
 readonly Renderer[] original;
 readonly ChaosPortraits.BodyVisibility veil=new();
 readonly Transform[] rig=new Transform[Motion.Count];
 readonly Miasma effects;
 readonly Motion.Pose[] current=new Motion.Pose[Motion.Count];
 bool shown,initial=true;
 Vector3 last;
 float lastYaw,clock,idle,phase,turnPhase,turn,stride,death=-1;
 int cycle,rest,move=5,action=-1;
 float observed,sampled,display;
 int disabled=-1;
 float elapsed;
 internal Walker(VehicleVisualPuppet p){
  puppet=p;owner=p.UnitEntityId;member=p.EntityId;root=p.Model.transform;
  original=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(r=>(Renderer)r)
                .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(r=>(Renderer)r)).ToArray();
  if(original.Length==0)throw new InvalidOperationException("No vehicle renderer");

  var driver=original[0];
  uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
  body=new GameObject("Great Unclean One").transform;
  // The vehicle puppet can be returned to its pool on the very first lethal tick.
  // A separate world transform lets a visible body complete its own death clip.
  body.gameObject.SetActive(false);body.localScale=Vector3.one*Scale;
  try{
   for(int j=0;j<rig.Length;j++){
    int parent=Motion.Parent[j];
    rig[j]=new GameObject(Motion.Names[j]).transform;rig[j].SetParent(parent<0?body:rig[parent],false);
   }
   for(int i=0;i<Garage.Parts.Length;i++){
    var child=new GameObject(Garage.Names[i]){layer=driver.gameObject.layer};
    child.transform.SetParent(body,false);
    var skin=child.AddComponent<SkinnedMeshRenderer>();
    skin.sharedMesh=Garage.Parts[i];skin.bones=rig;skin.rootBone=body;
    skin.quality=SkinQuality.Bone4;skin.skinnedMotionVectors=true;
    skin.localBounds=new Bounds(new Vector3(0,3,1),new Vector3(17,16,19));
    skin.sharedMaterial=Garage.Finish[i];skin.renderingLayerMask=layers;
    skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
    skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   }
   effects=new Miasma(driver);idle=(owner&15)/16f;cycle=owner&3;
   Info($"Unclean One mounted #{owner}, puppet {p.EntityId}, scale {body.lossyScale}");
  }catch{Dispose();throw;}
 }
 internal void Restore()=>veil.Restore();
 void Hide(){
  Restore();effects?.Hide();if(body!=null)body.gameObject.SetActive(false);
  shown=false;initial=true;
 }
 internal bool LeaveCorpse(){
  if(!shown||initial||body==null||!Simulation.View(owner).Dying||!Fleet.Claim(owner))return false;
  shown=false;
  if(death<0)death=0;
  return true;
 }
 internal bool Fall(){
  if(body==null)return false;
  float dt=Math.Clamp(Time.deltaTime,0,.085f);
  death+=dt;
  int index=16+(owner&1);
  float duration=Motion.Duration(index);
  if(death>duration+.75f)return false;
  var sample=new Motion.Sample(index,Mathf.Clamp01(death/duration));
  float blend=Mathf.Clamp01(death*5);
  for(int i=0;i<rig.Length;i++){
   var joint=current[i].Mix(sample.Joint(i),blend);
   rig[i].SetLocalPositionAndRotation(joint.Point,joint.Turn);
  }
  var p=body.position;effects.Draw(p,p,clock,default,death);
  if(death>duration)body.position=p-Vector3.up*(dt*10);
  return true;
 }
 internal void Burnout(){
  if(shown)Hide();
  effects?.Dispose();
  if(body!=null)U.Destroy(body.gameObject);
 }
 public void Dispose(){Restore();Burnout();}
 Simulation.Pose Interpolate(Simulation.Pose p,float dt){
  if(p.Dying||puppet.IsEnabled==EnablingState.Dying||death>=0){
   death=death<0?0:death+dt;
   int index=16+(owner&1);
   return new(index,Mathf.Clamp01(death/Motion.Duration(index)),Mathf.Clamp01(death*5),default,true,false);
  }
  if(puppet.IsEnabled==EnablingState.Disabled){
   if(disabled<0||disabled==20){disabled=19;elapsed=0;}
   if(disabled==19&&elapsed>=1.05f){disabled=18;elapsed=0;}
  }else if(disabled is 18 or 19){disabled=20;elapsed=0;}
  if(disabled>=0){
   elapsed+=dt;float t=disabled==18?Mathf.Repeat(elapsed/Motion.Duration(18),1):elapsed/(disabled==19?1.05f:1.35f);
   if(t<=1)return new(disabled,t,1,default,false,false);
   disabled=-1;
  }
  if(p.Clip!=action||p.Phase<observed||p.Phase-observed>.2f){
   display=sampled=observed=p.Phase;action=p.Clip;
  }else if(observed!=p.Phase){sampled=display;observed=p.Phase;}
  display=Mathf.MoveTowards(display,observed,Math.Abs(observed-sampled)*16*dt);
  return p with{Phase=display};
 }
 internal bool Frame(){
  if(root==null||body==null||puppet.Model==null||puppet.Model.transform!=root||puppet.EntityId!=member||puppet.UnitEntityId!=owner||!Factory.Ours(puppet.Identifier))return false;
  if(Simulation.View(owner).Dying)return false;
  var entities=PuppetFactory.Instance?.EntityService;
  if(!puppet.IsVisible||!root.gameObject.activeInHierarchy||entities==null||!entities.IsVisibleInFogOfWar(owner,out bool fog)||fog){
   if(shown)Hide();return true;
  }
  if(!shown){
   shown=true;last=root.position;lastYaw=root.eulerAngles.y;body.gameObject.SetActive(true);
  }
  veil.Maintain(root,body);
  body.SetPositionAndRotation(root.position,root.rotation);
  float dt=Math.Clamp(Time.deltaTime,0,.085f);
  if(!initial&&dt==0)return true;
  clock+=dt;
  Vector3 delta=root.position-last;
  float angle=Mathf.DeltaAngle(lastYaw,root.eulerAngles.y);
  lastYaw=root.eulerAngles.y;last=root.position;
  if(delta.sqrMagnitude>4)delta=Vector3.zero;
  float f=Vector3.Dot(delta,root.forward),side=Vector3.Dot(delta,root.right);
  float travel=Mathf.Sqrt(f*f+side*side);
  float speed=travel/Math.Max(dt,.001f);
  if(speed>.24f){
   move=Math.Abs(side)>Math.Abs(f)*1.25f?(side<0?22:23):f<0?7:speed>6.1f?21:speed>3.65f?6:5;
   float length=move switch {21=>5.9f,6=>4.5f,7=>2.2f,22 or 23=>1.1f,_=>3.53f};
   phase=Mathf.Repeat(phase+travel/(Scale*length),1);
  }
  stride=Mathf.MoveTowards(stride,Mathf.Clamp01(speed/1.4f),dt*5);
  turn=Mathf.MoveTowards(turn,Mathf.Clamp(angle/Math.Max(dt,.001f)/80,-1,1),dt*7);
  turnPhase=Math.Abs(turn)<.05f?0:Mathf.Repeat(turnPhase+Math.Abs(angle)/90f,1);
  var p=Interpolate(Simulation.View(owner),dt);
  if(stride>.1f||Math.Abs(turn)>.1f||p.Clip!=0){rest=0;idle=0;}
  idle+=dt/Motion.Duration(rest);
  if(idle>=1){idle=0;rest=rest==0?1+cycle++%4:0;}
  var still=new Motion.Sample(rest,idle);
  var pivot=new Motion.Sample(turn>0?9:8,turnPhase);
  var gait=new Motion.Sample(move,phase);
  var actionPose=new Motion.Sample(p.Clip,p.Phase);
  float blend=initial?1:1-Mathf.Exp(-dt*(p.Weight>0?36:22));
  for(int j=0;j<rig.Length;j++){
   var a=still.Joint(j);
   if(Math.Abs(turn)>.035f)a=a.Mix(pivot.Joint(j),Math.Abs(turn));
   if(stride>0)a=a.Mix(gait.Joint(j),stride);
   if(p.Weight>0)a=a.Mix(actionPose.Joint(j),p.Weight);
   if(!initial)a=current[j].Mix(a,blend);
   current[j]=a;rig[j].SetLocalPositionAndRotation(a.Point,a.Turn);
  }
  initial=false;
  effects.Draw(root.position,rig[75].position,clock,p,death);
  return true;
 }
}
