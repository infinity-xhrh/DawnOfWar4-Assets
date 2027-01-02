using static System.MathF;
using UnityEngine.Rendering.HighDefinition;
using System.IO.Compression;
namespace WraithKnight;
sealed partial class Fx {
 sealed class Curve {
  internal int id,pass,row,variants;
  internal float start,duration;
  readonly float[] values;
  readonly int stride,steps;
  internal Curve(BinaryReader f,bool light){
   id=f.ReadInt32();
   if(light){start=f.ReadSingle();stride=9;steps=60;}
   else{pass=f.ReadInt32();row=f.ReadInt32();variants=f.ReadInt32();stride=5;steps=32;}
   duration=f.ReadSingle();
   if((uint)pass>3||row<0||row+variants>33||duration<.001f||duration>4)throw new InvalidDataException("W BFX curve");
   values=new float[(steps+1)*stride];
   for(int k=0;k<values.Length;k++)values[k]=f.ReadSingle();
  }
  internal float Get(int j,float t){
   t=Sat(t)*steps;int i=Math.Min((int)t,steps-1);
   int at=i*stride+j;
   return values[at]+(values[at+stride]-values[at])*(t-i);
  }
 }
 readonly struct Particle {
  internal readonly Curve profile;
  internal readonly int side,row;
  internal readonly float birth,scale,speed,spin,d1,d2;
  internal readonly Vector3 volume;
  internal Particle(BinaryReader f,Dictionary<int,Curve> library){
   profile=library[f.ReadInt32()];side=f.ReadInt32();row=profile.row+f.ReadInt32();
   if((uint)side>1||row<profile.row||row>=profile.row+profile.variants)throw new InvalidDataException("W BFX spawn");
   birth=f.ReadSingle();scale=f.ReadSingle();speed=f.ReadSingle();
   spin=f.ReadSingle();d1=f.ReadSingle();d2=f.ReadSingle();
   volume=new(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
  }
 }
 static Particle[] emit;
 static readonly Curve[] lamps=new Curve[3];
 static readonly Material[] pulseMats=new Material[4];
 static Texture2D pulseAtlas,pulseNoise;
 internal static void CommitParticles(BinaryReader r){
  for(int i=0;i<4;i++){
   var m=pulseMats[i]=new Material(MaterialFor(Depth)){name="WK W layer "+i,hideFlags=HideFlags.DontUnloadUnusedAsset};
   if(i==3){VectorPass(m,8,pulseNoise);continue;}
   m.SetTexture("_UnlitColorMap",pulseAtlas);m.SetTexture("_EmissiveColorMap",pulseAtlas);
   m.SetFloat("_BlendMode",i==1?1:0);
   m.SetColor("_UnlitColor",i==1?new Color(1.15f,1.74f,2.05f,.81f):Color.white);
   m.SetColor("_EmissiveColor",Color.clear);
   HDMaterial.ValidateMaterial(m);m.EnableKeyword("_EMISSIVE_COLOR_MAP");
   m.SetFloat("_SrcBlend",1);m.SetFloat("_DstBlend",i==1?1:10);
   m.renderQueue=i==2?3002:i==1?3012:3011;
  }
  var library=new Dictionary<int,Curve>();
  for(int i=0;i<19;i++){var q=new Curve(r,false);library.Add(q.id,q);}
  var stream=new Particle[678];
  for(int i=0;i<stream.Length;i++)stream[i]=new Particle(r,library);
  for(int i=0;i<3;i++)lamps[i]=new Curve(r,true);
  if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("W BFX tail");
  emit=stream;
  Info("WK.pulse 19 render nodes, 678 scheduled events, 3 light curves");
 }
 static void FreePulse(){
  foreach(var mat in pulseMats)if(mat!=null)U.Destroy(mat);
  if(pulseAtlas!=null)U.Destroy(pulseAtlas);
  if(pulseNoise!=null)U.Destroy(pulseNoise);
  Array.Clear(lamps);Array.Clear(pulseMats);emit=null;pulseAtlas=pulseNoise=null;
 }
 readonly Batch[] pulseBatch=new Batch[4];
 readonly Light[] hot=new Light[4];
 float daylight;

 readonly Dictionary<(int,int),float> sand=new();
 bool pulseOn;
 void StopPulse(){
  if(!pulseOn)return;
  foreach(var q in pulseBatch)q?.Flush();
  foreach(var l in hot)if(l!=null)l.enabled=false;
  sand.Clear();pulseOn=false;
 }
 void DropPulse(){foreach(var q in pulseBatch)q?.Free();}
 void Illuminate(Vector3 origin,Vector3 left,Vector3 right,Vector3 dir,float t){
  if(daylight<=0){
   float sun=0;
   foreach(var lamp in U.FindObjectsByType<Light>(FindObjectsSortMode.None)){
    if(lamp==null||!lamp.enabled||lamp.type!=LightType.Directional)continue;
    sun=Max(sun,lamp.intensity);

   }
   daylight=sun>0?Math.Clamp(sun,1500f,140000f):60000;
   Info($"W measured sun={sun} gain={daylight} driver={mask}");
  }
  for(int j=0;j<4;j++){
   var q=lamps[j<2?0:j-1];float f=(t-q.start)/q.duration;
   var l=hot[j];
   if(f<0||f>=1){if(l!=null&&l.enabled)l.enabled=false;continue;}
   if(l==null){
    var o=new GameObject("WK W light "+q.id){layer=layer};o.transform.SetParent(host.transform,false);
    l=hot[j]=o.AddComponent<Light>();l.type=LightType.Point;l.shadows=LightShadows.None;
    if(o.GetComponent<HDAdditionalLightData>()==null)o.AddComponent<HDAdditionalLightData>();
    l.renderingLayerMask=unchecked((int)mask)|1;
    l.lightUnit=UnityEngine.Rendering.LightUnit.Candela;
   }
   var point=j<2?(j==0?left:right):origin+dir*(q.Get(4,f)*.89f)+up*(q.Get(3,f)*.84f);
   l.transform.position=point;
   l.color=new Color(q.Get(5,f),q.Get(6,f),q.Get(7,f));
   l.range=q.Get(0,f)*.92f;
   float energy=q.Get(1,f)*q.Get(8,f)*daylight*(j<2?1.55f:2.85f);

   l.intensity=energy;
   l.enabled=true;

  }
 }
 Vector3 Soil(Vector3 pt,float ground){
  var k=((int)Round(pt.x),(int)Round(pt.z));
  if(!sand.TryGetValue(k,out var y))sand[k]=y=Ground.Height(new Vector3(k.Item1,ground,k.Item2),ground);
  pt.y=y+.34f;return pt;
 }
 void Pulse(Vector3 src,Vector3 finish,Vector3 left,Vector3 right,Vector3 footL,Vector3 footR,Vector3 markL,Vector3 markR,float t,int filter=15){
  if(t<.66f||t>=6){StopPulse();return;}
  if(!PulseReady)return;
  pulseOn=true;
  var dir=Vector3.ProjectOnPlane(finish-src,up).normalized;
  var cross=Vector3.Cross(up,dir);
  if(Vector3.Dot(cross,right-left)<0)cross=-cross;
  Illuminate(src,left,right,dir,(filter&8)!=0?t:0);
  foreach(ref readonly var a in emit.AsSpan()){
   var q=a.profile;float age=t-a.birth;if(age<0||age>=q.duration)continue;
   int id=q.id;
   bool floor=q.pass==2;
   bool charge=id is 457 or 833 or 1828 or 2785 or 3229 or 4536 or 4928 or 6050 or 6434 or 141 or 616 or 1052;
   if((filter&(floor?4:charge?1:2))==0)continue;
   var b=pulseBatch[q.pass]??=new Batch(host.transform,layer,mask,Haze,pulseMats[q.pass]);
   float f=age/q.duration;
   int frame=Math.Clamp((int)(f*31+.5f),0,31);
   Vector3 pt=a.side==0?left:right;
   float radius=q.Get(0,f)*a.scale;
   float spin=a.spin;
   var radial=cross*Cos(spin)+up*Sin(spin);
   Vector3 x,y;
   if(floor){
    float length=radius*.72f*(.8f+.4f*a.d1);
    float offset=a.volume.y;
    if(id==238){
     pt=src+dir*(10.4f+offset*.9f+q.Get(4,f)*.7f)+cross*((a.side==0?-1:1)*(3.1f+a.d1*1.1f));
     x=dir*length;y=cross*length;
    }else{
     pt=a.side==0?footL:footR;
     if(id==289){
      var v=-dir*(1.55f+.44f*a.d1)+cross*((a.d2-.5f)*1.12f);
      x=v*Math.Min(q.Get(1,f),35*age)*.31f;y=cross*(.25f*length);
      pt+=x+v*Max(0,age-.22f)*3.72f+dir*offset;
     }else{
      pt-=dir*(f*3+offset);x=XY(spin)*length;y=XY(spin+PI*.5f)*length;
     }
    }
   }else if(id is 141 or 616 or 1052){
    var joint=a.side==0?markL:markR;
    var axis=(pt-joint).normalized;
    var normal=Vector3.Cross(axis,eye-joint).normalized;
    x=axis*Min((pt-joint).magnitude*.54f,q.Get(1,f)*.42f);
    pt=joint+x+normal*(q.Get(2,f)*.29f);y=normal*(radius*.33f);
   }else if(id is 1828 or 2785 or 3229){
    var fan=(dir+radial*(id==1828?.3f:.81f)).normalized;
    x=fan*(q.Get(1,f)*.39f);y=Vector3.Cross(fan,eye-pt).normalized*(radius*.37f);
    pt+=x+fan*(q.Get(3,f)*.68f);
   }else if(id==6434){
    var ray=dir*(a.volume.y*.86f)+radial*((1-f)*1.55f);
    x=ray*(.08f+.044f*a.d1);y=Vector3.Cross(ray,eye-pt).normalized*Max(.065f,radius*.48f);
    pt+=ray*(1-f);
   }else{
    if(id is 6050 or 4536 or 4928){
     float span=id==6050?a.volume.y*.86f:3.4f*a.d1;
     pt+=(dir*span+radial*(id==6050?1.55f:3.84f*a.d2))*(1-f);
    }
    if(id==7235)pt+=dir*(a.volume.y*.82f+age*a.speed*.68f);
    if(id==2841)pt+=dir*1.27f;
    float size=radius*(id==2841?.53f:id==7235?.56f:id==1454||id==1822?.85f:.83f);
    var view=(eye-pt).normalized;var u=Lateral(view);var v=Vector3.Cross(u,view);
    float phase=spin+f*(a.side==0?1:-1)*1.42f;
    x=(u*Cos(phase)+v*Sin(phase))*size;y=(v*Cos(phase)-u*Sin(phase))*size;
   }
   var A=pt-x-y;var B=pt-x+y;var C=pt+x+y;var D=pt+x-y;
   if(floor){A=Soil(A,src.y);B=Soil(B,src.y);C=Soil(C,src.y);D=Soil(D,src.y);}
   b.Cell(A,B,C,D,frame,a.row,q.pass==3?1:33);

  }
  foreach(var b in pulseBatch)b?.Flush();
 }
}
