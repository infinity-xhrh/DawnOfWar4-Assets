using Assets.Code.Gameplay.Vehicles;
using KingArt.BattleLib.Entities;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace Solemnace;

// Rigid two-link limbs. Positions and rotations are in the puppet's local frame.
// This keeps the feet level and the hand welded to the grip irrespective of LOD.
internal sealed class Motion {
 readonly Transform pelvis,spine,head,apron,cape;
 readonly Limb front,back,staff,free;
 readonly VehicleVisualPuppet puppet;
 readonly Transform root;
 readonly int id;
 sealed class Limb {
  readonly Transform upper,lower,end;
  readonly V restA,restB;
  readonly float a,b;
  internal readonly V origin;
  internal float Reach=>a+b-.001f;
  internal Limb(Dictionary<string,Transform> parts,string side,bool leg){
   upper=parts[(leg?"Femur":"Upper")+side];
   lower=parts[(leg?"Tibia":"Forearm")+side];
   end=parts[(leg?"Foot":"Hand")+side];
   origin=upper.localPosition;
   restA=lower.localPosition;restB=end.localPosition;
   a=restA.magnitude;b=restB.magnitude;
  }
  internal void Pose(V start,V target,V pole,Q parent,Q final){
   var ray=target-start;
   float distance=Clamp(ray.magnitude,Abs(a-b)+.002f,a+b-.001f);
   var direction=ray.normalized;
   float x=(distance*distance+a*a-b*b)/(2*distance);
   var bend=V.ProjectOnPlane(pole,direction).normalized;
   var hinge=direction*x+bend*Sqrt(Max(0,a*a-x*x));
   var rotA=Q.FromToRotation(restA,hinge);
   var rotB=Q.FromToRotation(restB,direction*distance-hinge);
   upper.localRotation=Q.Inverse(parent)*rotA;
   lower.localRotation=Q.Inverse(rotA)*rotB;
   end.localRotation=Q.Inverse(rotB)*final;
  }
 }
 V last;
 float cycle,speed,weight,clock,combat,phase,yaw,lag,heading,lean;
 int combo;
 bool rebase=true;
 V travel=V.forward;
 internal Motion(Dictionary<string,Transform> bones,VehicleVisualPuppet p){
  puppet=p;root=p.Model.transform;id=p.UnitEntityId;
  pelvis=bones["Pelvis"];spine=bones["Spine"];head=bones["Mask"];apron=bones["Apron"];cape=bones["Mantle"];
  front=new(bones,"1",true);back=new(bones,"-1",true);staff=new(bones,"1",false);free=new(bones,"-1",false);
 }
 internal void Hidden(){rebase=true;}
 // Pitch tilts the shaft away from vertical, azimuth directs the blade.
 // Guard, draw, acceleration, contact, follow-through, recover. Tangents are
 // calculated across adjacent poses for continuous velocity at the keys.
 readonly record struct Key(float t,float turn,float lean,float lower,float reach,float high,float side,float pitch,float azimuth);
 static readonly Key[] cleave={
  new(0,0,0,0,.60f,2.24f,-1.05f,15,-12),
  new(.20f,-17,-5,.05f,.25f,2.62f,-1.22f,31,-81),
  new(.33f,-27,-8,.02f,.16f,2.94f,-1.24f,37,-103),
  new(.46f,3,2,.08f,.85f,2.73f,-1.07f,55,-43),
  new(.55f,27,12,.18f,1.35f,2.02f,-.79f,100,6),
  new(.67f,34,15,.20f,1.26f,1.68f,-.44f,112,34),
  new(.80f,13,7,.10f,1.04f,1.96f,-.90f,65,11),
  new(1,0,0,0,.60f,2.24f,-1.05f,15,-12)
 };
 static readonly Key[] sweep={
  new(0,0,0,0,.60f,2.24f,-1.05f,15,-12),
  new(.20f,-25,1,.13f,.30f,1.98f,-1.35f,56,-63),
  new(.32f,-32,4,.18f,.29f,1.82f,-1.45f,82,-70),
  new(.44f,12,8,.12f,1.12f,1.98f,-.96f,94,-18),
  new(.52f,31,8,.08f,1.38f,2.20f,-.46f,90,16),
  new(.64f,38,4,.03f,1.24f,2.54f,-.04f,77,56),
  new(.76f,23,-2,.06f,1.05f,2.66f,-.48f,46,34),
  new(1,0,0,0,.60f,2.24f,-1.05f,15,-12)
 };
 static Key Sample(Key[] keys,float t){
  int j=1;while(j<keys.Length-1&&keys[j].t<t)j++;
  var a=keys[Max(0,j-2)];var b=keys[j-1];var c=keys[j];var d=keys[Min(j+1,keys.Length-1)];
  float h=c.t-b.t,u=Clamp01((t-b.t)/h),v=1-u;
  float p=-u*v*v*h/(c.t-a.t),s=-u*u*v*h/(d.t-b.t);
  float q=v*v*(1+2*u)-s,r=u*u*(1+2*v)-p;
  float C(float w,float x,float y,float z)=>p*w+q*x+r*y+s*z;
  return new(t,C(a.turn,b.turn,c.turn,d.turn),C(a.lean,b.lean,c.lean,d.lean),C(a.lower,b.lower,c.lower,d.lower),C(a.reach,b.reach,c.reach,d.reach),C(a.high,b.high,c.high,d.high),C(a.side,b.side,c.side,d.side),C(a.pitch,b.pitch,c.pitch,d.pitch),C(a.azimuth,b.azimuth,c.azimuth,d.azimuth));
 }
 bool InReach(){
  if(!Battle.UnitSystem.TryGetUnit(id,out Unit u)||u.IsMarkedForDelayedDeath)return false;
  var targets=u.SyncAttackTargets;
  if(targets==null||targets.Count==0)return false;
  var at=u.Position;
  for(int i=0;i<targets.Count;i++){
   if(!Battle.UnitSystem.TryGetUnit(targets[i],out Unit foe)){
    if(puppet._inCombat&&!puppet.IsMoving)return true;
    continue;
   }
   float Sq(Vectrics.Vector2D to){
    float x=at.X-to.X,y=at.Y-to.Y;
    return x*x+y*y;
   }
   if(Sq(foe.Position)<30.25f)return true;
   var members=foe.Members;
   if(members!=null)for(int j=0;j<members.Count;j++){
    var member=members[j];
    if(member!=null&&!member.IsDead&&Battle.SpatialSystem.TryGetPosition(member.EntityId,out var pos)&&Sq(pos)<30.25f)return true;
   }
   // A melee engagement can be anchored to a large formation whose centre
   // is outside weapon reach. Only accept this fallback if the caster stopped.
   if((puppet._inCombat||puppet._inCoDi)&&speed<.55f)return true;
  }
  return false;
 }
 internal void Update(float deltaTime){
  var here=root.position;float angle=root.eulerAngles.y;
  if(rebase){last=here;heading=angle;rebase=false;}
  float dt=Clamp(deltaTime,0,.08f);
  V displacement=Q.Inverse(root.rotation)*(here-last);last=here;displacement.y=0;
  float distance=displacement.magnitude;
  if(distance>1.5f)distance=0;
  if(dt<=0)return;
  clock+=dt;
  if(distance>.0001f)travel=V.Lerp(travel,displacement.normalized,1-Exp(-18*dt)).normalized;
  speed=Lerp(speed,distance/dt,1-Exp(-14*dt));
  float turn=Clamp(DeltaAngle(heading,angle)/dt,-200,200);heading=angle;
  lean=Lerp(lean,turn*.022f,1-Exp(-8*dt));
  float desired=Clamp01(speed*1.45f);
  weight=MoveTowards(weight,desired,dt*(desired<weight?6:11));
  // One two-step cycle advances 3.2 local units at marching speed. Blend to
  // a faster, shorter stance at high speeds instead of spinning the legs.
  float stride=Clamp(speed*.84f,2.62f,3.38f);
  cycle=Repeat(cycle+Min(distance/stride,dt*1.87f),1);
  bool hit=InReach();
  combat=MoveTowards(combat,hit?1:0,dt*(hit?6:4));
  if(hit||combat>0){
   phase+=dt/((combo&1)==0?1.68f:1.44f);
   if(phase>=1){phase-=1;combo++;}
  }else phase=0;
  var k=Sample((combo&1)==0?cleave:sweep,phase);
  float w=weight*(1-combat*.15f),f=cycle*PI*2;
  float strideWave=Sin(f)*w,support=Cos(f)*w;
  float footFall=(.5f+.5f*Cos(2*f))*w;
  float pulse=Sin(clock*1.95f);
  float thrust=Max(0,k.turn/38)*combat;
  var hip=new V(-.056f*strideWave+.056f*thrust,1.62f-.046f*w-.121f*footFall-k.lower*combat,.17f*thrust);
  Q hips=Q.Euler(0,7*support+.37f*k.turn*combat,-2.2f*strideWave);
  pelvis.localPosition=hip;pelvis.localRotation=hips;
  Leg(front,cycle,-1,hips,hip,w,stride,thrust);
  Leg(back,Repeat(cycle+.5f,1),1,hips,hip,w,stride,thrust);
  float torsoTurn=-6*support+k.turn*combat+lean*.58f;
  float bend=1.2f*pulse+5*w+k.lean*combat;
  Q chest=Q.Euler(bend,torsoTurn,1.3f*strideWave+lean-3*thrust);
  spine.localRotation=Q.Inverse(hips)*chest;
  var pivot=hip+hips*spine.localPosition;
  yaw=Lerp(yaw,torsoTurn,1-Exp(-5*dt));
  lag=Lerp(lag,8*w+3*footFall+5*thrust,1-Exp(-7*dt));
  // Compensate torso pitch so the hanging mantle cannot swing through the legs.
  Q cloth=Q.Euler(1.2f+lag+1.1f*Sin(clock*2.2f),Lerp(yaw,torsoTurn,.32f),Clamp(lean*.56f+1.1f*strideWave,-2,2));
  cape.localRotation=Q.Inverse(chest)*cloth;
  float clothY=(pivot+chest*cape.localPosition).y;
  float minY=.045f+1.19f*Abs((cloth*V.right).y)+.19f*Abs((cloth*V.forward).y);
  cape.localScale=new V(1,Clamp((clothY-minY)/(2.962f*(cloth*V.up).y),.82f,1),1);
  Q chain=Q.Euler(-3-13*w-10*thrust,2.8f*support,2*strideWave);
  apron.localRotation=Q.Inverse(hips)*chain;
  apron.localScale=new V(1,Clamp(((hip+hips*apron.localPosition).y-.055f)/(1.49f*(chain*V.up).y),.82f,1),1);
  head.localRotation=Q.Euler(-.5f*bend+1.6f*Sin(1.4f*clock),-.78f*torsoTurn+3*Sin(.7f*clock)*(1-combat),-lean*.6f);
  var grip=V.Lerp(new V(-1.10f,2.17f+.024f*pulse+.105f*w-.06f*footFall,.56f-.20f*support),new V(k.side,k.high,k.reach),combat);
  float tilt=Lerp(7+w*12+support*6,k.pitch,combat);
  var staffOrigin=pivot+chest*staff.origin;
  // Keep the long counterweight on the outside of the hip throughout a
  // wind-up. The tangent of the waist cylinder bounds the wrist azimuth.
  float azimuth=Lerp(-12+3*strideWave,k.azimuth,combat);
  var from=grip-staffOrigin;
  var handle=staffOrigin+V.ClampMagnitude(from,staff.Reach)-hip;
  float clearance=Asin(Clamp01(.61f/Max(.001f,Sqrt(handle.x*handle.x+handle.z*handle.z))));
  azimuth=Max(azimuth,(Atan2(handle.x,handle.z)+clearance)*Rad2Deg);
  staff.Pose(staffOrigin,grip,new V(-.8f,-1,-.3f),chest,Q.Euler(tilt,azimuth,0));
  var other=pivot+chest*free.origin;
  var palm=other+new V(.21f+.15f*thrust,-.69f+.13f*w+.19f*combat,.51f+.36f*support-.46f*thrust);
  free.Pose(other,palm,new V(.34f,-.88f,-1),chest,Q.Euler(-23*support+13*combat,14*thrust,-11*thrust));
#if DEBUG
  Trial.Pose(id,weight,phase,combo,combat,here,deltaTime);
#endif
 }
 void Leg(Limb leg,float time,int side,Q hips,V hip,float w,float stride,float thrust){
  // Constant backward speed through stance, then ease the knee forward.
  const float contact=.425f;
  float t=Clamp01((time-contact)/(1-contact));
  float lift=Sin(t*PI);
  float z=time<contact?.5f*contact-time:contact*(t*t*(3-2*t)-.5f);
  float ankle=.255f+w*lift*(side<0?.250f:.267f);
  var goal=new V(side*(.55f-.16f*w),ankle,-side*(.12f*(1-w)+.23f*thrust))+travel*(z*stride*w);
  var pole=new V(side*.23f,0,1);
  float roll=lift*Cos(PI*t)*34*w;
  leg.Pose(hip+hips*leg.origin,goal,pole,hips,Q.Euler(roll,side*5*w,0));
 }
}
