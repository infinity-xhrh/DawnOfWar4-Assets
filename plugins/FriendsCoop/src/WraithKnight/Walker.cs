using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace WraithKnight;

// Pure presentation. Only the game's weapon simulation deals damage.
sealed class Walker:IDisposable {
 readonly VehicleVisualPuppet p;
 readonly int owner;
 readonly Transform root,body;
 readonly Transform[] rig=new Transform[Motion.Count];
 readonly Renderer[] stock;
 readonly bool[] hidden;
 readonly Sound sound;
 readonly Fx fx;
 float born,prevAttack,frac,prevYaw,turnWeight,turnTime=1;
 float motion,speed,reverse,runBlend,ahead,steer,turnAngle,turnIdle;
 const float Cycle=9.33f,SprintCycle=10.66f;
 // Each arm uses its own horizontal and vertical parameter curves. Zero is
 // sample 0 (sample 18 is the opposite direction), matching the recoil pose.
 readonly struct AimedArm {
  readonly Motion.Sample h,v,zero;
  readonly int elbow;
  internal AimedArm(int side,float yaw,float elevation){
   int track=38+2*side;elbow=side==0?23:46;
   h=new(track,Mathf.Repeat(-yaw/360,1));
   v=new(track+1,Mathf.Repeat(-elevation/360,1));
   zero=new(track,0);
  }
  internal Motion.Pose Joint(int j){
   var horizontal=h.Joint(j);
   if(j!=elbow&&j!=elbow+3&&j!=elbow+4)return horizontal;
   var vertical=v.Joint(j);var mid=zero.Joint(j);
   return new(horizontal.Point+vertical.Point-mid.Point,horizontal.Turn*Quaternion.Inverse(mid.Turn)*vertical.Turn);
  }
 }
 static float Ease(float t){t=Mathf.Clamp01(t);return t*t*t*(10+t*(-15+6*t));}
 static Motion.Pose Look(Motion.Pose pose,int joint,int track,float deg,float weight){
  if(weight<=0||Math.Abs(deg)<.05f)return pose;
  var zero=new Motion.Sample(track,0f).Joint(joint);
  var aimPose=new Motion.Sample(track,Mathf.Repeat(-deg/360f,1f)).Joint(joint);
  var twist=aimPose.Turn*Quaternion.Inverse(zero.Turn);
  return new(pose.Point,Quaternion.Slerp(Quaternion.identity,twist,weight)*pose.Turn);
 }
 int lastFired=-1000,lastTick=-1,lastCast=-1000,lastIdle,queueEvent,pivot=27;
 bool selected,moving,called,prevAim;
 bool fxFailed;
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
  float raise,hold;
  internal float weight=>Ease(raise);
  internal Vector3 Focus=>target;
  internal float kick=1;float shotTime=-1;
  internal Motion.Pose Overlay(Motion.Pose pose,int j,bool twin){
   if(kick>=.534f)return pose;
   int index=twin?11:9+side;
   var zero=new Motion.Sample(index,0).Joint(j);
   var frame=new Motion.Sample(index,kick*30/16).Joint(j);
   return new(pose.Point+frame.Point-zero.Point,frame.Turn*Quaternion.Inverse(zero.Turn)*pose.Turn);
  }
  bool firing,pending;
  internal Vector3 Tip=>barrel.TransformPoint(Garage.Tip[side]);
  Vector3 target;
  internal Arm(Transform[] sockets,Transform[] rig,int index){
   side=index;elbow=rig[side==0?23:46];barrel=rig[side==0?25:48];
   string key=side==0?"eff_R_heavyonslaughtgatlingcannon":"eff_heavyflamer";
   socket=Array.Find(sockets,x=>x.name==key);
   if(socket!=null){rest=socket.localPosition;turn=socket.localRotation;}else Msg.LogWarning("No socket "+key);
  }
  internal void Reset(){
   if(socket!=null)socket.SetLocalPositionAndRotation(rest,turn);
   raise=hold=yawArm=pitchArm=0;kick=1;firing=false;shotTime=-1;pending=false;
  }
  float yawArm,pitchArm;
  internal AimedArm Aim(float dt,Transform body,float spine){
   var d=target-elbow.position;
   float azimuth=weight>0?Math.Clamp(Vector3.SignedAngle(body.forward,new Vector3(d.x,0,d.z),Vector3.up)-spine,-54f,54f):0;
   float elevation=weight>0?Math.Clamp(Mathf.Atan2(d.y,Mathf.Sqrt(d.x*d.x+d.z*d.z))*Mathf.Rad2Deg,-62,48):0;
   yawArm=Mathf.MoveTowards(yawArm,azimuth,dt*240);
   pitchArm=Mathf.MoveTowards(pitchArm,elevation,dt*185);
   return new AimedArm(side,yawArm,pitchArm);
  }
  internal void Slide(Vector3 dest){
   target=dest;pending=true;kick=.165f;
  }
  internal void Read(float dt){
   var attackTarget=channel?.AttackTarget;
   var aim=attackTarget??channel?.AimTarget;
   float stamp=channel?.FireControlModule?.LastShotTime??-1;
   bool shot=channel!=null&&(channel._visualState&VisualWeaponState.Shooting)!=0;
   bool fired=shotTime>=0&&stamp>shotTime;
   shotTime=stamp;
   bool valid=false;
   if(aim!=null){
    var point=aim.RangedHitPosition;
    float d2=(point-elbow.position).sqrMagnitude;
    valid=d2>1&&d2<95*95&&point!=Vector3.zero;
    if(valid)target=point;
   }
   if(valid)hold=.28f;
   else hold=Math.Max(0,hold-dt);
   raise=Mathf.MoveTowards(raise,hold>0?1:0,dt*3);
   if(kick>=.534f&&valid&&(fired||shot&&!firing)){
    kick=.164f;pending=true;raise=1;
   }
   firing=shot;
  }
  internal void Pose(float dt,float melee,Walker walker,State state,float t){
   bool sliding=state!=null&&state.Mode==1&&state.Tick-state.Fired>=0&&state.Tick-state.Fired<6&&side==(state.Fired-state.Start==43?0:1);
   bool casting=state!=null&&state.Mode!=0&&!sliding;
   var dest=target;float blend=weight*(1-melee);
   if(sliding){dest=target=Skills.World(state.Victim,walker.root.position.y+1.8f);blend=1;}
   if(casting){
    pending=false;kick=1;blend=0;
    if(state.Mode==2){
     dest=barrel.position+Skills.World(state.Dir,0)*37f-Vector3.up*1.3f;
     blend=Mathf.Clamp01(Math.Min((t-1.65f)*1.2f,(5.61f-t)*1.92f));
    }
   }
   var axis=Garage.Axis[side];
   // Free travel only. Retain variation across footfalls but soften high peaks.
   // Blend corrections out before the aimed-arm and landing solutions.
   if(!casting&&!sliding&&walker.stride>.001f&&blend<1){
    var along=barrel.TransformDirection(axis).normalized;
    var tilt=Vector3.Cross(Vector3.up,along);
    if(tilt.sqrMagnitude>.001f){
     float pitch=Mathf.Asin(Mathf.Clamp(along.y,-1f,1f))*Mathf.Rad2Deg;
     float drop=side==1?Mathf.Clamp(23.5f+.39f*(pitch-34f),19.5f,29f)
                       :Mathf.Clamp(7.5f+.21f*(pitch+35f),4f,10f);
     // Use tip clearance to protect the lowered barrel on each step.
     float room=Mathf.Max(0f,Tip.y-walker.body.position.y-1.30f);
     float limit=room/Mathf.Max(.1f,Vector3.Distance(Tip,elbow.position))*Mathf.Rad2Deg;
     float correction=Mathf.Min(drop,limit)*walker.stride*(1-blend)*(1-melee);
     elbow.rotation=Quaternion.AngleAxis(correction,tilt.normalized)*elbow.rotation;
    }
   }
   if(blend>.001f){
    var delta=dest-elbow.position;
    // Solve at the actual target radius, including shots during the landing slide.
    // The forward-ray test below suppresses an effect when the muzzle is past it.
    var bore=barrel.TransformDirection(axis).normalized;
    var offset=Tip-elbow.position;
    var lateral=offset-Vector3.Dot(bore,offset)*bore;
    float reach=delta.sqrMagnitude-lateral.sqrMagnitude;
    if(reach>.001f){
     var ray=lateral+bore*Mathf.Sqrt(reach);
     var correction=Quaternion.FromToRotation(ray,delta);
     elbow.rotation=Quaternion.Slerp(Quaternion.identity,correction,blend)*elbow.rotation;
    }
   }
   if(kick<.534f)kick+=dt;
   if(pending){
    pending=false;
    // A skidding shot is already confirmed by the simulation. A nearby unit can
    // hold the melee blend for a few frames after landing; never suppress that shot.
    // When the barrel has passed the target, retain the contact instead of a
    // backwards projectile. No change to targeting, cooldown or damage.
    var offset=target-Tip;
    bool validRay=offset.sqrMagnitude>1&&Vector3.Dot(offset,barrel.TransformDirection(axis))>.45f;
    if(target!=Vector3.zero&&(sliding||validRay&&melee<.68f)){
     bool contactOnly=!validRay;
     walker.fx.Shoot(Tip,target,side,walker.owner,contactOnly);

     walker.sound.Play(side==0?"FireLeft":"FireRight",.42f);

    }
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
  var sockets=root.GetComponentsInChildren<Transform>(true).ToArray();
  body=new GameObject("Alaitoc Wraithknight").transform;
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
   arms[0]=new Arm(sockets,rig,0);arms[1]=new Arm(sockets,rig,1);
   sound=new Sound(body.gameObject);fx=new Fx(driver,layers);
   Silence.MuteStockSources(root,body);
   idle=(p.EntityId&15)/16f;
   Info($"Wraithknight assembled for {owner}, vehicle {p.EntityId}, scale {body.lossyScale}");
  }catch{Dispose();throw;}
 }
 void Hide(){
  if(body!=null)body.gameObject.SetActive(false);
  for(int i=0;i<stock.Length;i++)if(stock[i]!=null)stock[i].forceRenderingOff=hidden[i];
  foreach(var arm in arms)arm?.Reset();
  fx?.Hide();shown=false;
 }
 public void Dispose(){if(shown)Hide();fx?.Dispose();if(body!=null)U.Destroy(body.gameObject);}
 bool leaving;
 Quaternion departureTurn;
 Vector3 departureFloor;
 // The simulation has already entered reserve. Keep its existing visual rig in
 // world space until the mirrored reveal sample, without duplicating a unit.
 bool ExitPose(){
  if(Webway.Leaving(owner,out var gate)){
   var game=ServiceLocator.GetService<Game>();
   int age=game==null?128:game._battle.CurrentTick-gate.Start;
   if(age>=0&&age<52&&game!=null&&gate.Owner==(int)game.LocalPlayerBattleSlotId){
    if(!leaving){
     leaving=true;departureTurn=body.rotation;
     departureFloor=Ground.Place(Skills.World(gate.Point,0),0);
     body.SetParent(null,true);body.gameObject.SetActive(true);
     fx.Hide();foreach(var arm in arms)arm.Reset();
     Info($"WK departure body visible age={age}");
    }
    body.SetPositionAndRotation(departureFloor,departureTurn);
    float seconds=(52-age)/16f;
    var pose=new Motion.Sample(24,seconds/8);
    for(int i=0;i<rig.Length;i++){
     var joint=pose.Joint(i);rig[i].SetLocalPositionAndRotation(joint.Point,joint.Turn);
    }
    fx.Depart(rig,body.position,arms[0].Tip,arms[1].Tip,seconds);
    return true;
   }
  }
  if(leaving){
   leaving=false;born=0;body.gameObject.SetActive(false);body.SetParent(root,false);
   body.localPosition=Vector3.zero;body.localRotation=Quaternion.identity;
   fx.Hide();if(shown)Hide();
   Info($"WK departure body hidden age={(gate==null?-1:ServiceLocator.GetService<Game>()._battle.CurrentTick-gate.Start)}");
  }
  return false;
 }
 internal bool Frame(){
  if(root==null||body==null||p.Model==null||p.Model.transform!=root||p.UnitEntityId!=owner||!Factory.Ours(p.Identifier))return false;
  fx?.WarmStep();
  if(ExitPose())return true;
  if(Webway.Busy(owner)){if(shown)Hide();return true;}
  var service=PuppetFactory.Instance?.EntityService;
  if(!p.IsVisible||!root.gameObject.activeInHierarchy||service==null||!service.IsVisibleInFogOfWar(owner,out bool fog)||fog){
   if(shown)Hide();return true;
  }
  if(!shown){
   for(int i=0;i<stock.Length;i++)if(stock[i]!=null){hidden[i]=stock[i].forceRenderingOff;stock[i].forceRenderingOff=true;}
   Silence.MuteStockSources(root,body);
   shown=true;last=root.position;prevYaw=root.eulerAngles.y;
   speed=motion=stride=reverse=runBlend=turnWeight=steer=0;turnTime=1;backwards=false;body.gameObject.SetActive(true);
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
  float dt=Math.Clamp(Time.deltaTime,0,.08f);
  Skills.Status.TryGetValue(owner,out var state);

  var travel=root.position-last;last=root.position;travel.y=0;
  float ds=Vector3.Dot(travel,root.forward);
  if(travel.sqrMagnitude>3.0625f||state?.Mode==1||dt<=0)ds=0;
  speed=Mathf.Lerp(speed,Math.Min(12,Math.Abs(ds)/Math.Max(.001f,dt)),1-Mathf.Exp(-dt*14));
  ahead=Mathf.Lerp(ahead,ds/Math.Max(.001f,dt),1-Mathf.Exp(-dt*16));
  if(Math.Abs(ahead)>.42f)backwards=ahead<0;
  // The backward clip plants the opposite foot. Run it in its authored
  // direction and mirror its phase while blending between the two cycles.
  reverse=Mathf.MoveTowards(reverse,backwards?1:0,dt*6);
  runBlend=Mathf.MoveTowards(runBlend,!backwards&&(p._isRetreating||speed>6.1f)?1:0,dt*5);
  float yaw=root.eulerAngles.y,delta=Mathf.DeltaAngle(prevYaw,yaw);prevYaw=yaw;
  bool pivoting=Math.Abs(delta)>Math.Max(.001f,dt*22)&&speed<2.3f;
  if(motion==0)phase=8f/56;
  float before=phase;
  phase=Mathf.Repeat(phase+ds/Mathf.Lerp(Cycle,SprintCycle,Ease(runBlend)),1);
  bool footfall=Math.Abs(phase-before)>.5f||(phase>=.5f)!=(before>=.5f);
  bool walking=!pivoting&&(speed>.48f||(speed>.12f&&p._isMoving));
  motion=Mathf.MoveTowards(motion,walking?1:0,dt*(walking?5.5f:4.2f));
  stride=Ease(motion);
  if(motion==0)idle=Mathf.Repeat(idle+dt/8,1);
  born+=dt;
  if(state!=null&&state.Tick!=lastTick){frac=0;lastTick=state.Tick;}else frac=Math.Min(.0615f,frac+dt);
  int cast=state?.Mode??0;
  float age=cast==0?0:state.Age+frac,duration=cast==1?3.875f:cast==2?6:2.125f;
  float mix=cast==0?0:Mathf.SmoothStep(0,1,Math.Min(age,duration-age)*5);
  body.localPosition=Vector3.zero;body.localRotation=Quaternion.identity;
  if(cast!=0){
   var face=Quaternion.LookRotation(Skills.World(state.Dir,0),Vector3.up);
   body.rotation=Quaternion.Slerp(root.rotation,face,mix);
   if(cast==1&&age<2.5f){
    float progress=Mathf.Clamp01((age-.43f)/2.07f);
    var airborne=Vector3.Lerp(Skills.World(state.Origin,root.position.y),Skills.World(state.Point,root.position.y),progress);
    var origin=Skills.World(state.Origin,root.position.y);
    var landing=Skills.World(state.Point,root.position.y);
    float baseY=Mathf.Lerp(Ground.Height(origin,root.position.y),Ground.Height(landing,root.position.y),progress);
    airborne.y=Mathf.Max(Ground.Height(airborne,baseY),baseY+3.45f*Mathf.Sin(progress*Mathf.PI));
    body.position=airborne;
   }else if(cast==1){
    float f=Mathf.Clamp01(age-2.5f);
    var path=Vector3.Lerp(Skills.World(state.Point,root.position.y),Skills.World(state.End,root.position.y),f*(2-f));
    path.y=Ground.Height(path,root.position.y);
    body.position=Vector3.Lerp(path,root.position,Mathf.SmoothStep(0,1,(age-3.51f)/.34f));

   }
   if(lastCast!=state.Start){
    lastCast=state.Start;queueEvent=0;
    sound.Play(cast==1?"JumpStart":cast==2?"BeamUp":"RiftUp");
    if(Panel.Selected(owner))sound.Play(cast==1?"V_jump":cast==2?"V_beam":"V_rift");
   }
   void Cue(float stamp,int flag,string key,float gain=.58f){
    if(age<stamp||(queueEvent&flag)!=0)return;
    queueEvent|=flag;sound.Play(key,gain);
   }
   if(cast==1){Cue(2.5f,1,"JumpLand",.79f);}
   if(cast==2){Cue(.72f,1,"BeamSetup");Cue(1.8f,2,"BeamCharge");Cue(3,4,"BeamShot",.78f);Cue(5,8,"BeamDown");}
   if(cast==3){Cue(.42f,1,"RiftCharge");Cue(.88f,2,"RiftProjectile");Cue(1.31f,4,"RiftGround");Cue(1.87f,8,"RiftDown");}
  }
  fx.Advance(dt);
  foreach(var arm in arms)arm.Read(dt);
  if(cast==1&&state.Fired>lastFired&&state.Tick-state.Fired<5){
   lastFired=state.Fired;arms[state.Fired-state.Start==43?0:1].Slide(Skills.World(state.Victim,root.position.y+1.8f));
  }
  float aim=Math.Max(arms[0].weight,arms[1].weight);
  if((check-=dt)<=0){
   check=.12f;
   if(melee?.AttackTarget!=null||p._inCoDi||Battle.CombatSystem.IsInCombat(p.EntityId,WeaponIterationMode.SelfOnly,CombatInteractionType.Melee))linger=.34f;
  }
  linger=Math.Max(0,linger-dt);
  swing=Mathf.MoveTowards(swing,linger>0?1:0,dt*5);
  if(swing>0){attack+=dt*.5f;if(attack>=1){attack-=1;second=!second;}}else attack=0;
  bool pick=Panel.Selected(owner);
  if(!called&&state!=null&&born<.8f){
   called=true;if(!Webway.Returned(owner))sound.Play("EntrancePortalV5",.24f);if(pick)sound.Play("V_ready");
  }
  if(pick&&!selected)sound.Play("V_select");
  if(pick&&stride>.5f&&!moving&&cast==0)sound.Play("V_move");
  if(pick&&aim>.6f&&!prevAim&&cast==0)sound.Play("V_attack_order");
  if(cast==0&&stride>.5f&&footfall)sound.Play(runBlend>.5f?"FootRunAll":"FootWalkAll",.4f);
  if(cast==0&&swing>.1f){
   if(prevAttack<.14f&&attack>=.14f)sound.Play(second?"AttackB":"AttackA");
   if(prevAttack<.47f&&attack>=.47f){sound.Play("MeleeHit");fx.HandHit(Ground.Place(root.position+root.forward*6.4f,1.23f));}
  }
  selected=pick;moving=stride>.5f;prevAim=aim>.6f;prevAttack=attack;
  bool turning=cast==0&&swing<=0&&(stride<.7f||pivoting)&&Math.Abs(delta)>Math.Max(.001f,dt*12);
  if(turning){
   if(turnTime>=1||turnIdle>.105f||delta*turnAngle<0){
    var goal=state==null?Vector3.zero:Skills.World(state.Heading,0);
    if(goal.sqrMagnitude<1){
     var focusTarget=arms[arms[0].weight>=arms[1].weight?0:1].Focus;
     if(focusTarget!=Vector3.zero&&aim>0){goal=focusTarget-root.position;goal.y=0;}
    }
    float degrees=goal.sqrMagnitude>1?Math.Abs(Vector3.SignedAngle(root.forward,goal,Vector3.up)):45;
    int steps=Math.Clamp(Mathf.RoundToInt(degrees/45),1,4);
    pivot=(steps==1?27:steps==2?16:steps==3?29:31)+(delta>0?1:0);
    turnAngle=steps*(delta>0?45:-45);turnTime=0;

   }
   turnIdle=0;
   turnTime=Math.Min(1,turnTime+Math.Abs(delta/turnAngle));
  }else turnIdle+=dt;
  turnWeight=Mathf.MoveTowards(turnWeight,turnIdle<.065f&&turnTime<1&&cast==0?1:0,dt*7);
  float pivotMix=Ease(turnWeight)*(1-stride);
  var turn=new Motion.Sample(pivot,turnTime);
  if(motion==0&&idle<dt/8)lastIdle=(lastIdle+1)%4;
  var rest=new Motion.Sample(lastIdle==1?18:lastIdle==2?21:lastIdle==3?23:24,idle);
  var skill=new Motion.Sample(cast==0?24:cast+5,age/duration);
  var run=new Motion.Sample(25,phase);var back=new Motion.Sample(26,1-phase);
  var fast=new Motion.Sample(20,phase);
  var focus=arms[arms[0].weight>=arms[1].weight?0:1].Focus-body.position;focus.y=0;
  float desired=aim>0&&focus.sqrMagnitude>.1f?Vector3.SignedAngle(body.forward,focus,Vector3.up):0;
  steer=Mathf.MoveTowards(steer,Math.Clamp(desired,-62,62),dt*185);
  var readyL=arms[0].Aim(dt,body,steer*.68f);
  var readyR=arms[1].Aim(dt,body,steer*.68f);
  var slideReadyL=new Motion.Sample(38,0f);var slideReadyR=new Motion.Sample(40,0f);
  var hit=new Motion.Sample(second?34:33,attack);
  float sprint=Ease(runBlend),rev=Ease(reverse);
  for(int j=0;j<rig.Length;j++){
   var pose=rest.Joint(j);
   if(stride>0){
    var step=run.Joint(j);
    if(sprint>0)step=step.Mix(fast.Joint(j),sprint);
    if(rev>0)step=step.Mix(back.Joint(j),rev);
    pose=pose.Mix(step,stride);
   }
   if(pivotMix>0)pose=pose.Mix(turn.Joint(j),pivotMix);
   if(j==13)pose=Look(pose,13,35,steer*.68f,aim);
   if(j==18)pose=Look(pose,18,36,steer*.32f,aim);
   if(aim>0&&j>=19&&j<=64)pose=pose.Mix((j<42?readyL:readyR).Joint(j),arms[j<42?0:1].weight);
   if(cast==0&&((j>=24&&j<=40)||(j>=47&&j<=63)))pose=arms[j<42?0:1].Overlay(pose,j,Math.Abs(arms[0].kick-arms[1].kick)<.01f);
   if(swing>0)pose=pose.Mix(hit.Joint(j),swing);
   if(mix>0)pose=pose.Mix(skill.Joint(j),mix);
   if(cast==1&&state.Tick-state.Fired<6&&j>=19&&j<=64&&(j<42)==(state.Fired-state.Start==43)){
    var a=arms[j<42?0:1];pose=(j<42?slideReadyL:slideReadyR).Joint(j);if(j>=24&&j!=41&&j<=63)pose=a.Overlay(pose,j,false);
   }
   rig[j].SetLocalPositionAndRotation(pose.Point,pose.Turn);
  }
  foreach(var arm in arms)arm.Pose(dt,swing,this,state,age);
  if(cast==0&&stride>.5f&&footfall&&Math.Abs(ds)>.0001f){
   bool left=(phase<.25f||phase>.75f)^(ds<0);
   fx.Foot(Ground.Place(rig[left?6:11].position),left);
  }

  if(!fxFailed){
   try{fx.Frame(rig,owner,state,body.position,arms[0].Tip,arms[1].Tip,dt,frac,born);}
   catch(Exception e){fxFailed=true;fx.Hide();Msg.LogError("Effects "+e);}
  }
  return true;
 }
}
