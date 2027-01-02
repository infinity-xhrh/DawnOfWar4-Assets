using static WraithKnight.WkReader;
using static System.MathF;
using static WraithKnight.Skills;
using UnityEngine.Rendering.HighDefinition;
namespace WraithKnight;
sealed partial class Fx {
 const int Cyan=15,Glint=16,Azure=17,Lilac=18,Haze=19,Sun=20,Faint=21,Earth=22,Stone=23,Abyss=24,Umber=25,Prism=26;
 static Texture2D sheet;
 static readonly Texture2D[] warp=new Texture2D[7];
 const int Depth=Prism+7;
 static readonly Texture2D[] whorl=new Texture2D[2];
 static readonly (int cols,int rows,float duration,Vector2[] scale)[] optics=new (int,int,float,Vector2[])[7];
 static readonly Dictionary<int,Layer> art=new();
 internal static void Emitter(Optics o){
  optics[o.Index]=(o.N,o.M,o.Life,System.Runtime.InteropServices.MemoryMarshal.Cast<float,Vector2>(o.Points.AsSpan()).ToArray());
 }
 static void FreeSheet(){
  if(sheet!=null)U.Destroy(sheet);sheet=null;art.Clear();Array.Clear(optics);
  for(int i=0;i<warp.Length;i++){if(warp[i]!=null)U.Destroy(warp[i]);warp[i]=null;}
  for(int i=0;i<2;i++){if(whorl[i]!=null)U.Destroy(whorl[i]);whorl[i]=null;}
 }
 static Material VectorPass(Material m,int i,Texture2D texture=null){
  if(!m.HasProperty("_DistortionEnable")||!m.HasProperty("_DistortionVectorMap")||m.FindPass("DistortionVectors")<0){
   Info("No HDRP distortion pass, disabling vector surfaces");
   m.SetColor("_UnlitColor",Color.clear);m.SetColor("_EmissiveColor",Color.clear);
   m.SetShaderPassEnabled("ForwardOnly",false);m.SetShaderPassEnabled("Forward",false);return m;
  }
  void Scalar(string key,float v){if(m.HasProperty(key))m.SetFloat(key,v);}
  Scalar("_DistortionEnable",1);Scalar("_DistortionOnly",1);Scalar("_DistortionDepthTest",1);
  Scalar("_DistortionScale",i switch {0=>49,1=>16,2=>34,3=>17,4=>16,5=>10,7=>34,8=>11,_=>22});Scalar("_DistortionVectorScale",2);
  Scalar("_DistortionVectorBias",-1);Scalar("_DistortionBlurScale",0);Scalar("_DistortionBlendMode",0);
  m.SetTexture("_DistortionVectorMap",texture??warp[i]);m.SetColor("_UnlitColor",Color.clear);m.SetColor("_EmissiveColor",Color.clear);
  HDMaterial.ValidateMaterial(m);m.renderQueue=3000;
  m.EnableKeyword("_DISTORTION_ON");m.SetShaderPassEnabled("DistortionVectors",true);
  m.SetShaderPassEnabled("ForwardOnly",false);m.SetShaderPassEnabled("Forward",false);
  Info($"Vector pass {i} {m.shader.name} pass={m.FindPass("DistortionVectors")} enabled={m.GetShaderPassEnabled("DistortionVectors")}");
  return m;
 }

 // Reuse terrain samples across the rotating layers of the same ground effect.
 readonly Dictionary<(int,int),float> heights=new(2048);
 readonly Vector3[] patch=new Vector3[81];

 void Grid(Vector3 p,Vector3 a,Vector3 b,int n,float lift){
  // A moving landing and stationary rift can both draw in the same frame.
  // Retain both world-space footprints for the life of their overlapping layers.
  if(heights.Count>8192)heights.Clear();
  float H(int x,int z){
   if(!heights.TryGetValue((x,z),out float y))heights[(x,z)]=y=Ground.Height(new Vector3(x*2,p.y,z*2),p.y);
   return y;
  }
  for(int iy=0;iy<=n;iy++)for(int ix=0;ix<=n;ix++){
   var v=p+a*(ix*2f/n-1)+b*(iy*2f/n-1);
   float x=v.x*.5f,z=v.z*.5f;
   int i=(int)Floor(x),j=(int)Floor(z);
   float a0=H(i,j),b0=H(i,j+1),fx=x-i,fz=z-j;
   float row=a0+(H(i+1,j)-a0)*fx;
   v.y=row+(b0+(H(i+1,j+1)-b0)*fx-row)*fz+lift;
   patch[iy*9+ix]=v;
  }
 }
 void Card(int id,int mat,Vector3 p,Vector3 a,Vector3 b,int tile=0,bool terrain=false){
  if(a.sqrMagnitude<.000001f||b.sqrMagnitude<.000001f)return;
  var data=art[id];int f=(tile&0x7fffffff)%(data.n*data.m);
  var batch=B(mat);
  if(!terrain)batch.Stamp(data,f,p-a-b,p-a+b,p+a+b,p+a-b,4096);
  else{
   int n=a.sqrMagnitude>110?8:a.sqrMagnitude>18?4:2;
   Grid(p,a,b,n,.43f);
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
    int i=y*9+x;
    batch.Stamp(data,f,patch[i],patch[i+9],patch[i+10],patch[i+1],4096,x,y,n);
   }
  }

 }
 void Lens(int style,Vector3 p,Vector3 a,Vector3 b,bool ground=false){

  if(a.sqrMagnitude<.0001f||b.sqrMagnitude<.0001f)return;
  var batch=B(Prism+style);
  if(!ground){batch.LensTile(p-a-b,p-a+b,p+a+b,p+a-b,0,0,1);return;}
  Grid(p,a,b,8,.65f);
  for(int y=0;y<8;y++)for(int x=0;x<8;x++){
   int i=y*9+x;
   batch.LensTile(patch[i],patch[i+9],patch[i+10],patch[i+1],x,y,.125f);
  }
 }
 void Disk(int id,int mat,Vector3 p,float size,float angle,int tile=0,float squash=1){
  if(size<.006f)return;
  var view=(eye-p).normalized;var x=Lateral(view);var y=Vector3.Cross(x,view);
  Card(id,mat,p,(x*Cos(angle)+y*Sin(angle))*size,(y*Cos(angle)-x*Sin(angle))*size*squash,tile);
 }
 void Pad(int id,int mat,Vector3 p,float size,float angle,int tile=0){
  if(size>.005f)Card(id,mat,p,XY(angle)*size,XY(angle+PI/2)*size,tile,true);
 }
 void Band(int id,int mat,Vector3 a,Vector3 b,float width,int tile=0){
  var v=(b-a)*.5f;
  Card(id,mat,(a+b)*.5f,v,Vector3.Cross(v,eye-a).normalized*(width*.5f),tile);
 }
 static float Sat(float f)=>Math.Clamp(f,0,1);
 void CannonLens(int style,Vector3 p,Vector3 dir,float age){
  var q=optics[style];if(age<0||age>=q.duration)return;
  float t=age/q.duration;
  int i=Math.Min(q.scale.Length-1,(int)(t*q.scale.Length));
  var size=q.scale[i];
  var view=(eye-p).normalized;var side=Lateral(view);
  var a=side*size.x;var b=Vector3.Cross(side,view)*size.x;
  if(style==3){
   a=dir*size.x*.5f;b=Vector3.Cross(dir,view).normalized*(size.y*.5f);p+=a;
  }
  B(Prism+style).LensTile(p-a-b,p-a+b,p+a+b,p+a-b,i%q.cols,i/q.cols,1f/q.cols,1f/q.rows);
 }
 static float Wave(float f)=>f-Floor(f);
 static float Ease(float f)=>Sat(f)*Sat(f)*(3-2*Sat(f));
 static float J(int i,int j)=>ShotPattern.Seed(9987+i*281,j+71);
 static float Shape(int id,float t){
  var layer=art[id];float v=layer.Value(5,Sat(t));
  return Sqrt(Sat(v*1.6f));
 }

 void Beam(Vector3 src,Vector3 finish,Vector3 left,Vector3 right,float t,Transform[] rig){
  if(!SpellReady)return;
  Pulse(src,finish,left,right,rig[6].position,rig[11].position,rig[24].position,rig[47].position,t);
  Streams(src,finish,left,right,t-3.01f);
  float power=Ease((t-1.76f)*.83f)*Ease((5.22f-t)*4.5f);
  if(power>.001f){
   Disk(3199,Glint,left,1.37f*power,-t);Disk(3199,Glint,right,1.37f*power,t);
  }
 }
 void Whorl(int layer,Vector3 p,float size,float angle){
  if(size<.01f)return;
  var batch=B(Depth+layer);
  Grid(p,XY(angle)*size,XY(angle+PI/2)*size,8,.52f+layer*.018f);
  for(int y=0;y<8;y++)for(int x=0;x<8;x++){
   int i=y*9+x;
   batch.LensTile(patch[i],patch[i+9],patch[i+10],patch[i+1],x,y,.125f);
  }
 }
 float hitTime=-100;Vector3 hitAt;
 internal void HandHit(Vector3 p){hitTime=time;hitAt=p;contactId++;

 }
}
