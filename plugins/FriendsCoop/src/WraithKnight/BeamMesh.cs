using static WraithKnight.WkReader;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System.IO.Compression;
namespace WraithKnight;

sealed partial class Fx {
 static Texture2D[] flowMaps;
 static int[] kinds;
 static StreamTrack[] sequence;
 static Material[] passes;
 static Material FlowPass(int index){
  int kind=kinds[index];var tex=flowMaps[index];
  if(kind==2){
   var lens=new Material(Shader.Find("HDRP/Unlit")){name="WK W refraction "+index,hideFlags=HideFlags.DontUnloadUnusedAsset};
   lens.SetFloat("_SurfaceType",1);lens.SetFloat("_BlendMode",0);lens.SetFloat("_DoubleSidedEnable",1);
   lens.SetFloat("_ZWrite",0);lens.SetFloat("_TransparentZWrite",0);
   return VectorPass(lens,7,tex);
  }
  var m=new Material(MaterialFor(Depth)){name="WK Focus "+index,hideFlags=HideFlags.DontUnloadUnusedAsset};
  m.SetTexture("_UnlitColorMap",tex);m.SetTexture("_EmissiveColorMap",tex);
  m.SetColor("_UnlitColor",kind==1?new Color(1.26f,1.35f,1.44f,.69f):new Color(1.13f,1.17f,1.12f,.88f));
  m.SetColor("_EmissiveColor",Color.clear);
  HDMaterial.ValidateMaterial(m);
  m.EnableKeyword("_EMISSIVE_COLOR_MAP");
  m.SetFloat("_SrcBlend",1);m.SetFloat("_DstBlend",10);

  m.renderQueue=kind==1?3007:kind==3?3005:3003;
  return m;
 }
 static void FlowMap(Image img){
  if(img.Index==0){flowMaps=new Texture2D[16];kinds=new int[16];passes=new Material[16];}
  int i=img.Index;kinds[i]=img.Kind;
  flowMaps[i]=Texture(img,"WK Focus "+i,img.Kind==2);
  passes[i]=FlowPass(i);
 }
 internal static void Tracks(StreamTrack[] tracks){
  sequence=tracks;
  Info("WK.flow 60 Hz 48 sheets 22 color histories 22 refraction histories 20 volumes");
 }
 sealed class StreamDraw{
  readonly Mesh mesh;
  readonly MeshRenderer draw;
  readonly Material mat;
  readonly bool volume;
  readonly Vector3[] verts;
  readonly Vector2[] uv;
  readonly Il2CppStructArray<Vector3> positions;
  readonly Il2CppStructArray<Vector2> coords;
  bool active,shown;
  internal StreamDraw(Transform parent,int layer,uint mask,int slot){

   volume=kinds[slot]==3;
   int n=0;var ix=new List<int>();
   foreach(var tr in sequence){
    if(tr.slot!=slot)continue;
    foreach(int k in tr.ix)ix.Add(n+k);
    n+=tr.n;
    if(volume)break;
   }
   verts=new Vector3[n];uv=new Vector2[n];
   positions=new(n);coords=new(n);
   var obj=new GameObject("WK W "+slot){layer=layer};obj.transform.SetParent(parent,false);
   mesh=new Mesh{name="WK stream "+slot};mesh.MarkDynamic();mesh.vertices=positions;mesh.uv=coords;mesh.triangles=ix.ToArray();
   obj.AddComponent<MeshFilter>().sharedMesh=mesh;draw=obj.AddComponent<MeshRenderer>();
   mat=volume?new Material(passes[slot]):passes[slot];draw.sharedMaterial=mat;
   draw.shadowCastingMode=ShadowCastingMode.Off;draw.receiveShadows=false;draw.renderingLayerMask=mask;
   draw.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;draw.enabled=false;
  }
  internal void Sample(StreamTrack tr,int step,float f,Vector3 p,Vector3 x,Vector3 y,Vector3 z){
   int k=volume?0:tr.offset;
   if(step<tr.first||step>=tr.end){Array.Fill(verts,p,k,tr.n);return;}
   active=true;
   var a=tr.keys;int stride=8+3*tr.n;
   int i=(step-tr.first)*stride,j=step+1>=tr.end?i:i+stride;
   float u=a[i],v=a[i+1],du=a[i+2],dv=a[i+3];
   if(volume){
    float opacity=a[i+7]+(a[j+7]-a[i+7])*f;
    mat.SetColor("_UnlitColor",new Color(.81f*a[i+4],1.01f*a[i+5],.93f*a[i+6],opacity*.26f));
   }
   i+=8;j+=8;
   for(int q=0;q<tr.n;q++,k++,i+=3,j+=3){
    var s=tr.uv[q];uv[k]=new Vector2(u+s.x*du,v+s.y*dv);
    float dx=a[i]+(a[j]-a[i])*f,dy=a[i+1]+(a[j+1]-a[i+1])*f,dz=a[i+2]+(a[j+2]-a[i+2])*f;
    verts[k]=p+x*dx+y*dy+z*dz;
   }
  }
  internal void Flush(){
   if(shown!=active){shown=active;draw.enabled=active;}
   if(!active)return;
   verts.AsSpan().CopyTo(positions.AsSpan());uv.AsSpan().CopyTo(coords.AsSpan());
   mesh.SetVertices(positions);mesh.uv=coords;mesh.RecalculateBounds();
   active=false;
  }
  internal void Free(){U.Destroy(mesh);if(volume)U.Destroy(mat);}
 }
 readonly StreamDraw[] shapes=new StreamDraw[22];
 bool beamsOn;
 void StopBeams(){
  if(!beamsOn)return;
  foreach(var q in shapes)q?.Flush();
  beamsOn=false;
 }

 void Streams(Vector3 src,Vector3 finish,Vector3 left,Vector3 right,float age,int filter=15){
  if(age<0||age>=2.34f){StopBeams();return;}
  var dir=Vector3.ProjectOnPlane(finish-src,up).normalized;
  var side=Vector3.Cross(up,dir);
  if(Vector3.Dot(side,right-left)<0)side=-side;
  int step=(int)(age*60);float mix=age*60-step;
  int volumes=16;

  Vector3 forward=-(dir-up*.035f)*3.28f;
  foreach(var tr in sequence){
   int kind=kinds[tr.slot];
   if((filter&(1<<kind))==0)continue;
   bool alive=step>=tr.first&&step<tr.end;
   int slot=tr.slot;
   if(kind==3){if(!alive)continue;slot=volumes++;}
   if(!alive&&shapes[slot]==null)continue;
   var q=shapes[slot]??=new StreamDraw(host.transform,layer,mask,tr.slot);
   float wide=kind==0?4.05f:kind==3?4.25f:kind==2?5.39f:4.27f;
   q.Sample(tr,step,mix,tr.side==0?left:right,side*wide,forward,up*wide);

  }
  beamsOn=true;
  foreach(var q in shapes)q?.Flush();
 }
 void DropBeams(){foreach(var q in shapes)q?.Free();}
 static void FreeBeam(){
  if(passes!=null)foreach(var q in passes)if(q!=null)U.Destroy(q);
  if(flowMaps!=null)foreach(var q in flowMaps)if(q!=null)U.Destroy(q);
  passes=null;flowMaps=null;sequence=null;
 }
}
