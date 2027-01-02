using static System.MathF;
using UnityEngine.Rendering.HighDefinition;
using static WraithKnight.Skills;
namespace WraithKnight;
sealed partial class Fx {
 readonly Light[] transient=new Light[3];
 void LocalLight(int slot,float u,Vector3 pos,float[] energy,float[] radius,Color tint,float gain){
  var lamp=transient[slot];
  if(u<0||u>=1){if(lamp!=null&&lamp.enabled)lamp.enabled=false;return;}
  if(lamp==null){
   var o=new GameObject("WK local "+slot){layer=layer};o.transform.SetParent(host.transform,false);
   lamp=transient[slot]=o.AddComponent<Light>();lamp.type=LightType.Point;lamp.shadows=LightShadows.None;
   if(o.GetComponent<HDAdditionalLightData>()==null)o.AddComponent<HDAdditionalLightData>();
   lamp.renderingLayerMask=unchecked((int)mask)|1;lamp.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
   lamp.color=tint;
  }
  lamp.transform.position=pos;lamp.range=Max(.1f,SampleRadius(radius,u));
  lamp.intensity=Max(0,SampleRadius(energy,u))*(daylight>0?daylight:1500)*gain;
  lamp.enabled=true;

 }
 void Locals(State s,float frac,Vector3 body,Vector3 mid){
  float age=s==null?-1:s.Age+frac,ground=s==null?-1:s.Vortex+frac;
  LocalLight(0,s?.Mode==1?age-.35f:-1,body,Glow5406,Range5406,Hue5406,6.9f);
  LocalLight(1,s?.Mode==3?(age-.38f)*2:-1,mid+up*.438f,Glow9193,Range9193,Hue9193,4.35f);
  var stain=ground>=0&&ground<5.5f?Ground.Place(World(s.Center,body.y),2.6f):default;
  LocalLight(2,ground/5.5f,stain,Glow10960,Range10960,Hue10960,1.14f);
 }
 // Lock the release position once. Neither retreating arms nor a changing camera
 // can reattach a trail to a muzzle after the projectile has left the weapon.
 int stampE=int.MinValue;
 Vector3 releasePoint;
 void RiftCast(Vector3 left,Vector3 right,Vector3 dest,float t,int start){
  var center=(left+right)*.5f;
  float phase=t-.38f,release=phase-.5f;
  if(phase<0)return;
  if(release<=0||stampE!=start){stampE=start;releasePoint=center;}
  if(release>0)center=releasePoint;
  var view=(eye-center).normalized;
  var x=Lateral(view);var y=Vector3.Cross(x,view);
  var axis=(dest-center).normalized;
  if(phase<.74f){
   // The 0.5 s portal forms in front of the two muzzles. Two emitter groups
   // repeatedly cross the core, then the delayed group releases the shot.
   float lens=0;
   foreach(var drop in S1376){
    float a=phase-drop.At;if(a<0||a>=.30f)continue;
    lens=Max(lens,SampleRadius(Warp1431,a/.30f)*drop.Scale);
    Disk(2250,Lilac,center,Rad(2250,a)*drop.Scale,drop.At*17,(int)(a*20));
    Disk(2658,Haze,center,Rad(2658,a)*drop.Scale,-drop.At*23,(int)(a*20));
   }
   foreach(var drop in S3247){
    float a=phase-drop.At;if(a<0||a>=.30f)continue;
    var origin=((int)(drop.At*20)&1)==0?left:right;
    var root=Vector3.Lerp(origin-axis*1.1f,center,a/.30f);
    Band(3652,Azure,root,center,Rad(3652,a)*drop.Scale);
    Band(4036,Lilac,root,center,Rad(4036,a)*drop.Scale,(int)(a*14));
   }
   Disk(5000,Faint,center,Rad(5000,phase)*.54f,t);
   Disk(974,Umber,center+view*.16f,Rad(974,phase)*.81f,t);
   Disk(1342,Abyss,center+view*.28f,Rad(1342,phase)*.74f,t);
   Refraction(5,center,x*lens,y*lens,Wave(phase*4));
  }
  if(release<0)return;
  if(release<.32f){
   float r=SampleRadius(Warp5062,release/.30f)*Ease((.30f-release)*17);
   Refraction(6,center,x*r,y*r,release/.30f);
   Disk(5849,Lilac,center,Rad(5849,release)*.82f,t);
   Disk(6245,Cyan,center,Rad(6245,release)*.92f,-t);
   // Expose the original burst's white core briefly at release only.
   float peak=Ease(release/.038f)*Ease((.205f-release)/.13f);
   if(peak>.001f){
    Disk(5849,Glint,center+view*.10f,Rad(5849,release)*.66f*peak,t);
    Sprite(R_PaintedFlare,D_SoulCore,center,2.04f*peak,0f,.19f);
   }
  }
  void Arclets(int id,Drop[] keys,int mat,float gain){
   int k=0;foreach(var drop in keys){
    float a=release-drop.At;
    float rad=Rad(id,a)*drop.Scale*gain;
    if(rad<.01f)continue;
    float angle=Tau*J(k++,id);
    var p=center+(x*Cos(angle)+y*Sin(angle))*(a*drop.Speed*.59f);
    Disk(id,mat,p,rad,angle,k);
   }
  }
  Arclets(6676,S6279,Lilac,.46f);Arclets(7052,S6279,Cyan,.58f);
  Arclets(8063,S7666,Lilac,.79f);Arclets(8439,S7666,Azure,.42f);
  // fx_ability_distortion_rift_tracer. 1033 is a single burst.
  // 3460 is a trail, 3680 a streamer. Never bridge the entire shot.
  const float flight=.4325f;
  if(release>=flight)return;
  float f=Sat(release/flight);
  var head=Vector3.Lerp(center,dest,f);
  float visible=Ease((flight-release)*20)*Ease(release*40);
  float reach=(head-center).magnitude;
  var side=Lateral(axis);var top=Vector3.Cross(axis,side);
  void Section(int id,int tone,float startOffset,float len,float width,int tile=0){
   float end=Min(reach,startOffset+len);
   if(end<=startOffset+.002f)return;
   Band(id,tone,head-axis*end,head-axis*startOffset,width*visible,tile);
  }
  // Local motion measured from the forward edge; both glow cards read
  // their own radius and width. The ambient and core passes fade separately.
  float phase1=Sat(release/.3f),phase2=Sat(release/.5f);
  float shortGain=art[1524].Value(5,phase1),b=art[1984].Value(5,phase2);
  Section(1524,Lilac,0,art[1524].Value(0,phase1),art[1524].Value(1,phase1)*shortGain*.66f,1);
  Section(1984,Faint,.4f,art[1984].Value(0,phase2),art[1984].Value(1,phase2)*b*.53f,2);
  var tailStart=head-axis*Min(reach,1f);
  var tailEnd=head-axis*Min(reach,3f);
  float spread=Sin(PI*f)*.27f;
  Band(3646,Lilac,tailStart+side*spread,head,.85f*visible,1);
  Band(3909,Haze,tailEnd,head,.76f*visible);
  Band(2990,Abyss,head-axis*Min(reach,1.42f),head,.71f*visible);
  Card(3426,Lilac,head,side*(.94f*visible),top*(.94f*visible));
  Disk(631,Lilac,head,1.82f*visible,t);Disk(999,Lilac,head,1.45f*visible,t);
  if(release<.25f)Disk(999,Glint,head,.89f*visible,t);
  for(int i=0;i<5;i++){
   float k=Wave(i*.234f+release*4);
   var p=head-axis*Min(reach,4.45f*k)+side*(Sin(i*1.6f)*k*.83f)+top*(Cos(i*2.7f)*k*.72f);
   Disk(8439,Lilac,p,(.17f+.16f*J(i,71))*visible*(1-k),t);
  }

 }
}
