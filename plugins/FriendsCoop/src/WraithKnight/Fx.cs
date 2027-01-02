using static WraithKnight.WkReader;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using static WraithKnight.Skills;
using static System.MathF;
namespace WraithKnight;

// One strip mesh per light colour. Ring segments and sparks share its vertex buffer.
sealed partial class Fx:IDisposable{
 const int Ice=0,Blue=1,Violet=2,Indigo=3,Ink=4,Gold=5;
 const int DecoStart=35,D_Face=35,D_ProngMist=36,D_ProngWisp=37,D_HairSoft=38,D_HairMid=39,D_GunSheath=40,D_GunPulse=41,D_SoulSoft=42,D_SoulCore=43,D_TipDisk=44,D_ProngCore=45,D_ProngFine=46,D_Jewel=47,D_JewelHalo=48,D_Anchor=49,D_TipHalo=50;
 static readonly Color[] colors={new(2.5f,4.6f,5.5f),new(.065f,.46f,1.6f),new(.86f,.12f,1.9f),new(.19f,.025f,.58f),new(.012f,.001f,.03f),new(1.6f,.74f,.16f),
  new(.009f,.048f,.09f),new(.032f,.15f,.26f),new(.085f,.39f,.61f),new(.13f,.73f,1.07f),
  new(.34f,1.37f,1.83f),new(1.17f,2.75f,3.92f),new(.024f,.16f,.32f),new(.068f,.66f,1.28f),new(3.3f,6.1f,7.2f),
  new(.20f,1.03f,1.38f),new(1.7f,3.77f,4.6f),new(.036f,.25f,.47f),new(.215f,.125f,.32f),new(.029f,.017f,.049f),new(2.37f,1.11f,.37f),new(.023f,.09f,.14f),
  new(.325f,.237f,.168f,.71f),new(.092f,.075f,.065f,.86f),new(.007f,.003f,.012f,.81f),new(.074f,.048f,.10f,.16f),
  Color.clear,Color.clear,Color.clear,Color.clear,Color.clear,Color.clear,Color.clear,Color.white,Color.white,
  new(.10f,.28f,.54f),new(.036f,.053f,.074f),new(.125f,.166f,.20f),new(.046f,.095f,.15f),new(.117f,.222f,.31f),
  new(.21f,.45f,.60f),new(.095f,.185f,.31f),new(.36f,.78f,1.30f),new(.82f,1.65f,2.45f),new(.22f,.75f,.95f,.85f),
  // Separate materials preserve the source core, spray and stone ratios.
  new(.285f,.407f,.475f),new(.068f,.087f,.112f),new(.29f,.61f,.88f),new(.128f,.227f,.36f),new(.16f,.26f,.37f),new(.11f,.29f,.36f)
 };
 static readonly Material[] mats=new Material[colors.Length];
 static Texture2D fade,decoTex;
 internal static bool CoreReady=>bank!=null&&sheet!=null&&decoTex!=null&&atlas!=null&&entrance!=null;
 internal static bool FlowReady=>sequence!=null;
 internal static bool PulseReady=>emit!=null;
 internal static bool SpellReady=>FlowReady&&PulseReady;
 static Texture2D Texture(Image image,string label,bool linear=false){
  bool sheetMap=image.Name=="sheet";
  var tex=sheetMap?new Texture2D(image.W,image.H,TextureFormat.DXT5,3,false,true):
    new Texture2D(image.W,image.H,TextureFormat.RGBA32,false,linear,true);
  try{
   tex.name=label;tex.wrapMode=TextureWrapMode.Clamp;tex.hideFlags=HideFlags.DontUnloadUnusedAsset;
   tex.filterMode=sheetMap?FilterMode.Trilinear:FilterMode.Bilinear;
   if(sheetMap){tex.ignoreMipmapLimit=true;tex.anisoLevel=4;}
   Preload.Upload(tex,image.Pixels);
   return tex;
  }catch{U.Destroy(tex);throw;}
 }
 internal static void ImageStep(Image img){
  switch(img.Name){
   case "cannon":bank=Texture(img,"WK cannon / melee");break;
   case "pigment":groundPigment=Texture(img,"WK portal colour");break;
   case "normal":groundNormal=Texture(img,"WK portal vectors",true);break;
   case "vent":motionMap=Texture(img,"WK vent / melee / rift",true);break;
   case "sheet":sheet=Texture(img,"WK source spells");break;
   case "warp":warp[img.Index]=Texture(img,"WK warp "+img.Index,true);break;
   case "rift":whorl[img.Index]=Texture(img,"WK rift "+img.Index);break;
   case "deco":decoTex=Texture(img,"WK DoW3 deco atlas");break;
   case "portal":atlas=Texture(img,"WK 6-stage gate");break;
   case "flow":FlowMap(img);break;
   case "pulse":pulseAtlas=Texture(img,"WK W sprites");break;
   case "noise":pulseNoise=Texture(img,"WK wavey beam",true);break;
   default:throw new InvalidDataException("Unknown image "+img.Name);
  }
 }
 static Material MaterialFor(int i){
  if(mats[i]!=null)return mats[i];
  var shader=Shader.Find("HDRP/Unlit");
  bool unlit=shader!=null&&shader.isSupported;
  if(!unlit)shader=Shader.Find("HDRP/Lit");
  if(fade==null){
   Info("Effects "+shader.name);
   fade=new Texture2D(1,64,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontUnloadUnusedAsset};
   for(int k=0;k<64;k++){
    float d=Abs((k-31.5f)/31.5f),f=Mathf.Exp(-5*d*d);
    fade.SetPixel(0,k,new Color(f,f,f,f));
   }
   fade.Apply(false,true);
  }
  var m=mats[i]=new Material(shader){name="WK spectral "+i,hideFlags=HideFlags.DontUnloadUnusedAsset};
  var c=colors[i];bool disc=i>=Paper;
  if(i!=Ink){
   m.SetFloat("_SurfaceType",1);m.SetFloat("_BlendMode",i>=Earth&&i<Prism||i>=Depth&&i<DecoStart||i==D_TipDisk?0:1);
   m.SetFloat("_ZWrite",0);m.SetFloat("_TransparentZWrite",0);
   m.SetFloat("_TransparentDepthPrepassEnable",0);
   m.SetFloat("_TransparentDepthPostpassEnable",0);
   if(i>=Prism&&i<Depth)return VectorPass(m,i-Prism);
   Texture2D mask=i>=DecoStart?decoTex:i>=Depth?whorl[i-Depth]:i>=Cyan?sheet:disc?bank:fade;
   m.SetTexture(unlit?"_UnlitColorMap":"_BaseColorMap",mask);
   m.SetTexture("_EmissiveColorMap",mask);
  }
  m.SetColor(unlit?"_UnlitColor":"_BaseColor",c);
  m.SetColor("_EmissiveColor",i>=Depth&&i<DecoStart?Color.clear:disc?c*.74f:c);
  if(m.HasProperty("_EmissiveExposureWeight"))m.SetFloat("_EmissiveExposureWeight",0);
  if(m.HasProperty("_DoubleSidedEnable"))m.SetFloat("_DoubleSidedEnable",1);
  HDMaterial.ValidateMaterial(m);
  if(i>=DecoStart){m.EnableKeyword("_EMISSIVE_COLOR_MAP");m.renderQueue=3000+i-29;}
  else if(i>=Depth)m.renderQueue=3020+i-Depth;
  else if(i!=Ink){m.EnableKeyword("_EMISSIVE_COLOR_MAP");m.renderQueue=i>=Earth?3001:3000+i;}
  else m.renderQueue=2227;
  return m;
 }
 internal static void Free(){foreach(var mat in mats)if(mat!=null)U.Destroy(mat);if(fade!=null)U.Destroy(fade);if(decoTex!=null)U.Destroy(decoTex);decoTex=fade=null;Array.Clear(mats,0,mats.Length);ReleaseBank();FreeSheet();FreeBeam();FreePulse();FreePortal();}
 sealed class Batch{
  readonly Mesh mesh;
  readonly MeshRenderer draw;
  readonly Vector3[] data;
  readonly Il2CppStructArray<Vector3> buffer;
  int active,previous;
  readonly Il2CppStructArray<Vector2> texcoords;
  readonly Vector2[] coords;
  internal void AddUV(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud){
   if(active>=data.Length)return;
   coords[active]=ua;coords[active+1]=ub;coords[active+2]=uc;coords[active+3]=ud;
   data[active++]=a;data[active++]=b;data[active++]=c;data[active++]=d;
  }
  internal void Stamp(Layer layer,int tile,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int atlas=2048,int ix=0,int iy=0,int n=1){
   if(active>=data.Length){

    return;
   }
   int col=tile%layer.n,row=(tile/layer.n)%layer.m;
   float w=(float)layer.w/layer.n,h=(float)layer.h/layer.m;
   float x=(layer.x+w*col+2)/atlas,y=(layer.y+h*row+2)/atlas;
   float dx=(w-4)/(atlas*n),dy=(h-4)/(atlas*n);
   float ex=x+dx*(ix+1),ey=y+dy*(n-iy);
   x+=dx*ix;y+=dy*(n-iy-1);
   coords[active]=new(x,ey);coords[active+1]=new(x,y);
   coords[active+2]=new(ex,y);coords[active+3]=new(ex,ey);
   Add(a,b,c,d);
  }
  internal void WaveTile(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int frame,int row,int x=0,int y=0,int n=1){
   if(active>=data.Length)throw new InvalidDataException("Wave capacity");
   const float pad=2f/128;float step=(1-2*pad)/n;
   float u=(frame+pad+step*x)/24,v=(row+pad+step*y)/7;
   float r=u+step/24,z=v+step/7;
   coords[active]=new(u,v);coords[active+1]=new(u,z);coords[active+2]=new(r,z);coords[active+3]=new(r,v);
   Add(a,b,c,d);
  }
  internal void ActionTile(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int frame,int row){
   if(active>=data.Length)throw new InvalidDataException("Action capacity");
   float u=(frame+.025f)/24,v=(row+.025f)/rows;
   float r=(frame+.975f)/24,z=(row+.975f)/rows;
   coords[active]=new(u,z);coords[active+1]=new(u,v);coords[active+2]=new(r,v);coords[active+3]=new(r,z);
   Add(a,b,c,d);
  }
  internal void Cell(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tile,int row,int rows){
   if(active>=data.Length)throw new InvalidDataException("Pulse capacity");
   float u=(tile+2f/96)/32f,v=(row+2f/96)/rows;
   float r=(tile+94f/96)/32f,z=(row+94f/96)/rows;
   coords[active]=new(u,z);coords[active+1]=new(u,v);coords[active+2]=new(r,v);coords[active+3]=new(r,z);
   Add(a,b,c,d);
  }
  internal Batch(Transform parent,int layer,uint mask,int color,Material overrideMat=null){

   int n=overrideMat!=null?(color==Paper?560:480):color==Ink?90:color==Gold?240:color==Haze?2688:color==Earth?670:color>=Paper?400:640;
   var go=new GameObject("WK light "+color){layer=layer};
   go.transform.SetParent(parent,false);
   data=new Vector3[4*n];buffer=new Il2CppStructArray<Vector3>(data.Length);
   if(color>=Paper){coords=new Vector2[data.Length];texcoords=new Il2CppStructArray<Vector2>(data.Length);}
   int[] triangles=new int[n*6];Vector2[] uv=new Vector2[data.Length];
   for(int j=0;j<n;j++){
    int v=j*4,k=j*6;
    uv[v]=new(0,0);uv[v+1]=new(0,1);uv[v+2]=new(1,1);uv[v+3]=new(1,0);
    triangles[k]=v;triangles[k+1]=v+1;triangles[k+2]=v+2;triangles[k+3]=v;triangles[k+4]=v+2;triangles[k+5]=v+3;
   }
   mesh=new Mesh{name="WK rays"};mesh.MarkDynamic();mesh.vertices=buffer;mesh.uv=uv;mesh.triangles=triangles;
   go.AddComponent<MeshFilter>().sharedMesh=mesh;
   draw=go.AddComponent<MeshRenderer>();draw.sharedMaterial=overrideMat??MaterialFor(color);
   draw.renderingLayerMask=mask;draw.shadowCastingMode=ShadowCastingMode.Off;draw.receiveShadows=false;
   draw.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;draw.enabled=false;
  }
  internal void LensTile(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int x,int y,float step,float vertical=0){
   if(active>=data.Length)return;
   float dy=vertical>0?vertical:step;
   coords[active]=new(x*step,y*dy);coords[active+1]=new(x*step,(y+1)*dy);
   coords[active+2]=new((x+1)*step,(y+1)*dy);coords[active+3]=new((x+1)*step,y*dy);
   Add(a,b,c,d);
  }
  internal void Add(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
   if(active>=data.Length){

    return;
   }
   data[active++]=a;data[active++]=b;data[active++]=c;data[active++]=d;
  }
  internal void Flush(){
   if(active==0){if(previous!=0)draw.enabled=false;previous=0;return;}
   if(previous>active)Array.Clear(data,active,previous-active);
   if(previous==0){draw.enabled=true;Array.Clear(data,active,data.Length-active);}
   data.AsSpan().CopyTo(buffer.AsSpan());mesh.SetVertices(buffer);
   if(texcoords!=null){coords.AsSpan().CopyTo(texcoords.AsSpan());mesh.uv=texcoords;}
   mesh.RecalculateBounds();previous=active;active=0;
  }
  internal void Free()=>U.Destroy(mesh);
 }
 readonly GameObject host;
 readonly int layer;readonly uint mask;
 readonly Batch[] batches=new Batch[colors.Length];
 Vector3 eye,up=Vector3.up;
 float time;
 internal void Advance(float dt)=>time+=dt;
 internal Fx(Renderer driver,uint layers){
  layer=driver.gameObject.layer;mask=layers;host=new GameObject("WK - spectral VFX");
 }
 public void Dispose(){FreeActions();DropPulse();DropBeams();foreach(var x in batches)x?.Free();if(host!=null)U.Destroy(host);}
 internal void Hide(){EndWake();prints.Clear();steps=0;jumpStart=-999;hitTime=-100;StopPulse();StopBeams();if(host!=null)host.SetActive(false);bolts.Clear();foreach(var a in trails)a.Reset();}
 Batch B(int color)=>batches[color]??=new Batch(host.transform,layer,mask,color);
 static Vector3 XY(float t)=>new(Cos(t),0,Sin(t));
 void Line(Vector3 a,Vector3 b,float width,int color,float taper=1){
  Vector3 v=Vector3.Cross(b-a,eye-a).normalized*(width*.5f);
  B(color).Add(a-v,a+v,b+v*taper,b-v*taper);
 }
 void Arc(Vector3 o,float r,float width,int color,float phase=0,float span=Tau,int count=48,float end=-1,float rise=0){
  Vector3 a=o+XY(phase)*r;
  for(int j=1;j<=count;j++){
   float f=(float)j/count,rad=end<0?r:r+(end-r)*f;
   Vector3 n=XY(phase+span*f),b=o+n*rad+up*(rise*f),v=n*(width*.5f*(end<0?1:1-.84f*f));
   B(color).Add(a-v,a+v,b+v,b-v);
   a=b;
  }
 }
 void Flash(Vector3 p,float radius,int tone,int count=7,int salt=0){
  for(int i=0;i<count;i++){
   float a=i*2.4f+salt*.137f;
   var d=(XY(a)+up*(.83f*Sin(a*6+salt)))*radius*(.55f+.35f*Cos(a*8+salt));
   Line(p,p+d,.39f*radius,tone,0);
  }
  Line(p-up*radius*.29f,p+up*radius*.29f,radius,Ice);
 }
 void BoltFx(Vector3 a,Vector3 b,float width,float t,int salt){
  Line(a,b,width*3.45f,Blue);Line(a,b,width,Ice);
  var d=(b-a).normalized;var x=Vector3.Cross(d,up).normalized;var y=Vector3.Cross(d,x);var last=a;
  for(int j=1;j<=18;j++){
   float f=j/18f,k=t*37+salt+j*1.96f;
   var v=Vector3.Lerp(a,b,f)+(x*Sin(k)+y*Cos(k*1.65f))*width*(.6f+.7f*Sin(k*.44f))*Sin(f*PI);
   Line(last,v,width*.2f,Ice);last=v;
  }
 }
 void Marker(int action,Vector3 src,Vector3 aim){
  var d=aim-src;d.y=0;
  Vector3 side=Vector3.Cross(up,d.normalized)*Skills.Half;
  var dir=d.normalized;float dist=d.magnitude;
  var pt=src+dir*(action==1?Math.Clamp(dist,Skills.Min,Leap):action==2?Length:Math.Min(dist,Reach));pt.y=aim.y+.53f;
  if(action!=2){
   Arc(src,action==1?Leap:Reach,.27f,Blue,0,Tau,86);
   Arc(pt,action==1?Land:Radius,.46f,action==1?Gold:Violet);
   Arc(pt,action==1?Land*.8f:Radius*.46f,.21f,Blue,time*2,4.2f);
   Line(src,pt,.13f,Blue);
  }
  if(action!=3){
   var a=action==1?pt:src;var b=action==1?pt+dir*Slide:pt;
   Line(a-side,b-side,.32f,Blue);Line(a+side,b+side,.32f,Blue);Line(a,b,.16f,Ice);
   Line(b-side,b+side,.3f,Blue);Line(b-side,b+dir*4,.32f,Ice);Line(b+side,b+dir*4,.32f,Ice);
  }
 }
 // The original RGO assigns weapon_backtrails to fx_gun_end, adjacent
 // to the elbow. Sample the actual moving mount, never a fixed world offset.
 sealed class Flow{
  readonly Vector3[] points=new Vector3[14];
  int head;
  float next=-1;
  internal void Reset(){next=-1;}
  internal void Step(float now,Vector3 at){
   if(next<0||now-next>.24f||(points[head]-at).sqrMagnitude>42f){
    Array.Fill(points,at);head=0;next=now+.026f;return;
   }
   if(now>=next){
    head=(head+1)%points.Length;points[head]=at;next=now+.026f;
   }
  }
  internal Vector3 Past(int i)=>points[(head-i+points.Length)%points.Length];
 }
 readonly Flow[] trails={new(),new()};
 internal void Depart(Transform[] rig,Vector3 floor,Vector3 left,Vector3 right,float remaining){
  if(!host.activeSelf)host.SetActive(true);
  var camera=Camera.main;eye=camera==null?floor+new Vector3(45,55,32):camera.transform.position;
  time+=Time.deltaTime;
  var src=floor+up*.57f;
  if(remaining<1.42f){
   for(int j=0;j<3;j++)Arc(src+up*(Math.Max(0,remaining-j*.2f)*10),5.8f*(1-.53f*remaining),.58f,Blue,3*remaining+j*2,4.93f);
  }
  DrawDecorations(rig,left,right,0);
  foreach(var b in batches)b?.Flush();
 }
 internal void Frame(Transform[] rig,int id,State s,Vector3 floor,Vector3 left,Vector3 right,float dt,float frac,float born){
  // Launch stamps and the frame that draws them share one clock.
  var camera=Camera.main??ServiceLocator.GetService<KingArt.RTSCamera.Public.ICameraManager>()?.MainCamera;
  eye=camera==null?floor+new Vector3(45,55,32):camera.transform.position;
  if(!host.activeSelf)host.SetActive(true);
  var src=floor+up*.57f;

  BeginActions();
  if(born<1.42f){
   for(int j=0;j<3;j++)Arc(src+up*(Math.Max(0,born-j*.2f)*10),5.8f*(1-.53f*born),.58f,Blue,3*born+j*2,4.93f);
  }
  int marker=Panel.Aim(id,out var pt);if(marker!=0)Marker(marker,src,pt);

  if(s==null||s.Mode!=2){StopPulse();StopBeams();}
  Locals(s,frac,rig[14].TransformPoint(new Vector3(0,-.77406f,-1.67704f)),(left+right)*.5f);
  if(s==null||s.Mode!=1)EndWake();
  if(s!=null){
   float t=s.Age+frac,v=s.Vortex+frac;
   var dest=Ground.Place(World(s.Point,src.y),.22f);
   if(v>=0&&v<30)RiftGround(Ground.Place(World(s.Center,src.y),.17f),v);
   if(v>=0&&v<5.50f)Rift(Ground.Place(World(s.Center,src.y),.17f),v);
   if(s.Mode==1)LeapFX(rig,src,dest,s,t);
   else if(s.Mode==2)Beam(src,dest+up*1.53f,left,right,t,rig);
   else if(s.Mode==3)RiftCast(left,right,dest+up*1.4f,t,s.Start);
  }
  CloseFX();
  DrawSteps();
  float boost=s?.Mode==2&&s.Age>1&&s.Age<5?.86f:s?.Mode==1?.42f:0;
  DrawDecorations(rig,left,right,boost);
  Shots(left,right);EndActions();
  foreach(var b in batches)b?.Flush();
 }
}
