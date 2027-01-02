using static WraithKnight.WkReader;
using static System.MathF;
using static WraithKnight.ShotPattern;
using UnityEngine.Rendering.HighDefinition;
namespace WraithKnight;
sealed partial class Fx {
 const int Paper=6;
 static Texture2D bank,groundPigment,groundNormal;
 internal sealed class Layer {
  internal readonly int x,y,w,h,n,m;
  internal readonly float duration;
  readonly float[] data=new float[33*6];
  internal Layer(BinaryReader b,int size=2048){
   x=b.ReadInt32();y=b.ReadInt32();w=b.ReadInt32();h=b.ReadInt32();n=b.ReadInt32();m=b.ReadInt32();duration=b.ReadSingle();
   if(x<0||y<0||n<1||m<1||x+w>size||y+h>size||duration<=0)throw new InvalidDataException("Layer bounds");
   for(int i=0;i<data.Length;i++)data[i]=b.ReadSingle();
  }
  internal float Value(int j,float u){
   float t=Sat(u)*32;int i=Math.Min((int)t,31),o=i*6+j;
   return data[o]+(t-i)*(data[o+6]-data[o]);
  }
 }
 sealed class SpriteKey {
  internal int id,row,count,mode;
  internal float life,epsilon;
  internal float[] data;
  internal SpriteKey(BinaryReader r,bool lamp=false){
   id=r.ReadInt32();
   if(!lamp){row=r.ReadInt32();count=r.ReadInt32();mode=r.ReadInt32();}
   life=r.ReadSingle();if(!lamp)epsilon=r.ReadSingle();
   data=new float[lamp?390:66];for(int i=0;i<data.Length;i++)data[i]=r.ReadSingle();
   if(life<=0||!lamp&&(row<0||count<1||row+count>rows||mode<0||mode>3))throw new InvalidDataException("Action curve");
  }
  internal float At(int c,float t,int size=2){
   int n=size==2?32:64;
   float q=Sat(t)*n;int j=Math.Min((int)q,n-1),a=j*size+c;
   return data[a]+(q-j)*(data[a+size]-data[a]);
  }
 }
 static readonly Dictionary<int,SpriteKey> sprites=new(),localCurves=new();
 static int rows;
 static readonly Material[] inks=new Material[4];
 readonly Batch[] flashBatch=new Batch[4];
 static void ReleaseBank(){
  foreach(var m in inks)if(m!=null)U.Destroy(m);
  Array.Clear(inks,0,inks.Length);
  if(motionMap!=null)U.Destroy(motionMap);if(displace!=null)U.Destroy(displace);motionMap=null;displace=null;
  if(bank!=null)U.Destroy(bank);if(groundPigment!=null)U.Destroy(groundPigment);if(groundNormal!=null)U.Destroy(groundNormal);
  sprites.Clear();localCurves.Clear();bank=groundPigment=groundNormal=null;
 }
 internal static void Metadata(Meta meta){
  using var r=new BinaryReader(new MemoryStream(meta.Bytes,false));
  switch(meta.Name){
   case "curves":
    rows=92;sprites.Clear();localCurves.Clear();
    for(int i=0;i<53;i++){var q=new SpriteKey(r);sprites.Add(q.id,q);}
    for(int i=0;i<6;i++){var q=new SpriteKey(r,true);localCurves.Add(q.id,q);}
    break;
   case "layers":
    art.Clear();
    for(int i=0;i<117;i++)art.Add(r.ReadInt32(),new Layer(r,4096));
    break;
   case "particles":CommitParticles(r);break;
   default:throw new InvalidDataException("Unknown metadata "+meta.Name);
  }
  if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException(meta.Name+" trailing data");
 }
 static Material InkFor(int pass){
  if(inks[pass]!=null)return inks[pass];
  var m=inks[pass]=new Material(MaterialFor(Depth)){name="WK impact / "+pass,hideFlags=HideFlags.DontUnloadUnusedAsset};
  m.SetTexture("_UnlitColorMap",bank);m.SetTexture("_EmissiveColorMap",bank);
  m.SetFloat("_BlendMode",pass==0?0:1);
  m.SetColor("_UnlitColor",pass switch {
   0=>new Color(.36f,.58f,.8f,.58f),1=>new Color(.19f,.33f,.48f,.48f),
   2=>new Color(.65f,1.48f,2.12f,.91f),_=>new Color(1.40f,3.18f,3.94f,1)});
  m.SetColor("_EmissiveColor",Color.clear);HDMaterial.ValidateMaterial(m);m.renderQueue=3023+pass;
  return m;
 }

 bool contact;float floorY;
 void Sprite(SpriteKey q,int tile,float u,Vector3 p,Vector3 a,Vector3 b){
  if(a.sqrMagnitude<.000001f||b.sqrMagnitude<.000001f)return;
  if(contact&&eye.y>floorY+.1f){
   float under=p.y-Abs(a.y)-Abs(b.y);
   if(under<floorY){float k=Mathf.Clamp((eye.y-floorY)/(eye.y-under),.4f,1);p=eye+(p-eye)*k;a*=k;b*=k;}
  }
  int r=q.row+(tile&0x7fffffff)%q.count;
  var batch=flashBatch[q.mode]??=new Batch(host.transform,layer,mask,Paper,InkFor(q.mode));
  batch.ActionTile(p-a-b,p-a+b,p+a+b,p+a-b,(int)(Sat(u)*23+.5f),r);

 }
 void Orb(int id,Vector3 p,float age,float size,float angle,int tile=0,float life=0,float stretch=1){
  var q=sprites[id];float f=age/(life<=0?q.life:life);if(f<0||f>=1)return;
  var v=(eye-p).normalized;var x=Lateral(v);var y=Vector3.Cross(x,v);
  float r=q.At(0,f)*size;
  Sprite(q,tile,f,p,(x*Cos(angle)+y*Sin(angle))*r,(y*Cos(angle)-x*Sin(angle))*(r*stretch));
 }
 void Strip(int id,Vector3 a,Vector3 b,float width,float u,int tile=0){
  var axis=(b-a)*.5f;
  Sprite(sprites[id],tile,u,(a+b)*.5f,axis,Vector3.Cross(axis,eye-a).normalized*(width*.5f));
 }
 void Bar(int id,Vector3 origin,Vector3 dir,float age,float length,float width,int tile,float life=0){
  var q=sprites[id];float f=age/(life>0?life:q.life);if(f<0||f>=1)return;
  Strip(id,origin,origin+dir*(q.At(0,f)*length),q.At(1,f)*width,f,tile);
 }
 void Paint(Bolt shot,Vector3 tip,float age){
  contact=false;
  var l=shot.A;var p=shot.B;
  Vector3 d=(p-l).sqrMagnitude>.0001f?(p-l).normalized:Vector3.right;
  int seed=shot.Seed;
  float angle=Seed(seed,400)*Tau;
  float t=age-shot.Delay;
  if(shot.Delay>0){
   if(age<.41f){
    EmitLight(shot.Side,525,tip+up*.5f,age,1.26f);
    CannonLens(3,tip,d,age);CannonLens(4,tip+up*.369f,d,age);
    float a=age-.1f;
    Orb(1606,tip,age,.68f,angle);Orb(2010,tip,a,.48f,angle);
    Orb(3618,tip,a,.87f,angle,0,0,.71f);Orb(7143,tip,age,.59f,angle);
    Orb(7563,tip,age,.68f,angle);
    Bar(6007,tip,d,a,.48f,.93f,seed);Bar(5503,tip,d,a,.61f,.75f,seed);
    Bar(4999,tip,d,a,.74f,.50f,seed);Bar(6467,tip,d,a,.61f,.75f,seed);
   }
   var x=Lateral(d);var y=Vector3.Cross(x,d);
   if(age>=.1f&&age<.5f)for(int i=0;i<18;i++){
    float u=age-.1f,r=angle+i*2.4f;
    var dir=(d*(.28f+Seed(seed,510+i))+(x*Cos(r)+y*Sin(r))*.83f).normalized;
    var at=l+dir*((24.088f+Seed(seed,545+i)*28.624f)*Drag(u)*.71f)-up*(u*u*5);
    Bar(2418,at,-dir,u,.72f,.84f,i);
   }
   for(int i=0;i<3;i++)Orb(4041,l+up*(age*(.65f+i))+x*((i-1)*age*1.7f),age-.1f,.78f,angle+i,seed+i);
   // Emitter 228 has random combo 260. One child is held for the life of each puff.
   for(int i=0;i<16;i++){
    float sec=age-.13333f-i*.1f;if(sec<0)break;
    int choice=(int)(3*Seed(seed,600+i));float g=1.415f-.845f*i/15;
    var origin=Vector3.Lerp(l,tip,Sat((age-sec)*4));
    var pos=origin+(up*1.53f+x*(Seed(seed,630+i)-.5f)*1.5f-d*.31f)*sec;
    if(choice==2)CannonLens(5,pos,d,sec);
    else Orb(choice==0?283:659,pos,sec,g*.88f,angle+i+sec*.6f,seed+i);
   }
   Projectile(shot,age,d);
  }
  if(t<0||t>2.15f)return;
  Impact(p,d,t,angle,seed,shot.Side);
 }
 void Projectile(Bolt s,float age,Vector3 d){
  float t=age-s.Delay;if(t>=.34f)return;
  float dist=(s.B-s.A).magnitude;
  var head=Vector3.Lerp(s.A,s.B,Travel(age,s.Delay));
  if(t<0){
   Orb(322,head,age%.25f,.82f,0);Orb(690,head,age%.25f,.71f,0);
   Bar(1058,head-d*1.15f,d,age%.3f,.95f,.82f,s.Seed);
   Bar(3049,head-d*.85f,d,age%.3f,.87f,.87f,s.Seed);
  }
  float fade=1-Smooth(t/.19f);
  float reach=dist*Travel(age,s.Delay);
  int i=s.Seed;
  void Ray(int id,float len,float w,int tile,float life){
   float span=Min(reach,len*fade);if(span>.02f)Strip(id,head-d*span,head,w*fade,t<0?life:Sat(life+t/.32f),tile);
  }
  Ray(1559,3.42f,.74f,i>>4,.17f);Ray(2019,6.97f,1.2f,i>>5,.21f);
  Ray(3485,.136f*Speed,.71f,i>>2,.02f);Ray(3705,.12f*Speed,.47f,0,.13f);
 }
 void Impact(Vector3 p,Vector3 d,float t,float angle,int seed,int side){
  var x=Lateral(d);var z=Vector3.Cross(up,x);
  floorY=p.y+.16f;contact=true;p+=up*1.35f;
  EmitLight(2+side,13212,p+up*.3f,t,1.72f);
  CannonLens(6,p,d,t);
  if(t<1){
   Orb(728,p,t,.9f,angle);Orb(1112,p,t,.88f,0);Orb(1501,p,t,.83f,angle);Orb(1877,p,t,.89f,angle);
   Orb(2253,p,t,1.27f,angle);Orb(6664,p,t,.8f,angle);
   if(t<.5f)Strip(2637,p-x*3.25f,p+x*3.25f,sprites[2637].At(1,t*2)*.37f,Sat(t*2));
   Orb(5280,p,t,1.26f,angle,seed,.1f+.2f*Seed(seed,405));
   Orb(5664,p,t,1.17f,-angle,seed>>2,.05f+.4f*Seed(seed,406));
   Orb(10725,p,t,.65f,angle);Orb(11101,p,t,.87f,angle);Orb(11477,p,t,.73f,angle);
   Orb(11990,p,t,.89f,angle);Orb(12398,p,t-.05f,.8f,angle);Orb(12398,p,t-.10f,.83f,-angle);
  }
  // Directed arms, then five parent groups at 50 ms intervals. Their children share the birth origin.
  for(int i=0;i<3;i++){
   var ray=new ShotPattern.Ray(seed,0,i);float a=ray.Angle;
   a=Atan2(Abs(Sin(a))+.16f,Cos(a))+(Seed(seed,201+i)-.5f)*.71f;
   var v=(x*Cos(a)+up*Sin(a)+z*ray.Depth).normalized;
   var root=p+v*(ray.Speed*t);
   int tile=(seed>>(i*2))&3;
   Bar(3297,root,v,t,ray.Size*2.16f,1.02f,tile,ray.A);
   Bar(3783,root,v,t,ray.Size*1.91f,1.02f,tile,ray.B);
   Bar(4259,root,v,t,ray.Size*1.26f,.61f,tile,ray.C);
  }
  for(int j=0;j<5;j++){
   float dt=t-j*.05f;if(dt<0)break;
   int key=unchecked(seed+193*j);float rot=angle+j*2.4f;
   var center=p+x*(Cos(rot)*.31f)+up*(Sin(rot)*.32f+dt*.1f);
   Orb(7973,center,dt,.53f,rot);Orb(8357,center,dt,.72f,rot);Orb(8745,center,dt,.88f,rot);
   for(int family=1;family<=2;family++)for(int i=0;i<3;i++){
    var r=new ShotPattern.Ray(key,family,i);
    float sec=dt-(family==1?(i+1)*.10f:0);
    if(sec<0||sec>=r.A)continue;
    float a=Seed(key,family*99+i)*Tau;
    var dir=(x*Cos(a)+up*Sin(a)+z*r.Depth).normalized;
    var dot=center+dir*(r.Speed*Drag(sec)*.84f)-up*(4.9f*sec*sec);
    if(dot.y<floorY)continue;
    if(family==1)Orb(7139,dot,sec,.80f,rot+i,0,r.A);
    else Orb(9216,dot,sec,.80f,rot+i,0,r.A);
   }
  }
  contact=false;
 }
 void CloseFX(){
  float t=time-hitTime;if(t<0||t>1.32f)return;
  var p=hitAt;var view=(eye-p).normalized;var x=Lateral(view);var y=Vector3.Cross(x,view);
  float age=t-.10f;
  EmitLight(4,6861,p+up*.5f,age,1.66f);
  for(int i=0;i<2;i++){
   float a=t-.05f*(i+1);if(a<0)break;
   int seed=contactId*6157+i;float theta=(i==0?.48f:3.57f)+Seed(seed,0)*.76f;
   var axis=x*Cos(theta)+y*Sin(theta);
   Refraction(1,p+axis*6.9f,axis*6.9f,Vector3.Cross(axis,view)*1.52f,a/.24f);
   Bar(559,p,axis,a,.56f,.68f,seed);Bar(1067,p,axis,a,.51f,.68f,seed);
   Bar(3765,p,axis,a,.56f,.73f,seed);Bar(4225,p,axis,a,.48f,.52f,seed);
   for(int j=0;j<26;j++){
    float born=(j+1)/132.891f;float sec=a-born;if(sec<0)break;
    float da=theta+(Seed(seed,j+1)-.5f)*.9f;
    var v=x*Cos(da)+y*Sin(da);
    var spawn=p+axis*(2.65f-5.1f*born/.2f);
    var g=up*(sec*sec*6.1f);
    Orb(2464,spawn+v*((22+80*Seed(seed,40+j))*Drag(sec)*.48f)-g,sec,.95f,da,seed+j);
    Orb(1607,spawn+v*((11+18*Seed(seed,80+j))*Drag(sec)*.7f)-g,sec,.51f,da,seed+j);
   }
  }
  Orb(5273,p,age,.81f,t,contactId);Orb(5673,p,age,.71f,-t,contactId);
  Orb(6073,p,age,.52f,t);Orb(6461,p,age,.84f,-t);
 }
}
