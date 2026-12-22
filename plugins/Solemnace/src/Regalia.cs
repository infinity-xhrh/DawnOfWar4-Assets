using System.IO.Compression;
using System.Text;
using Assets.Code.Gameplay.Vehicles;
using KingArt.Entities;
namespace Solemnace;

static class Art {
 internal static readonly string Folder=Path.Combine(Paths.PluginPath,"Solemnace");
 internal static Material enamel,green;
 internal record Section(string name,Vector3 pivot,Mesh[] meshes);
 internal static Section[] parts;
 static Texture2D Atlas(byte[] raw,bool mask){
  var t=new Texture2D(256,256,TextureFormat.RGBA32,false,mask);
  t.LoadRawTextureData(raw);t.Apply(false,true);t.hideFlags=HideFlags.DontUnloadUnusedAsset;return t;
 }
 internal static void Load(){
  if(parts!=null&&enamel!=null&&green!=null&&parts[0].meshes[0]!=null)return;
  using var file=File.OpenRead(Path.Combine(Folder,"Solemnace.mesh"));
  using var r=new BinaryReader(new GZipStream(file,CompressionMode.Decompress));
  if(Encoding.ASCII.GetString(r.ReadBytes(4))!="SOL4"||r.ReadInt32()!=18||r.ReadInt32()!=3)throw new InvalidDataException("Unknown mesh");
  byte[] paint=new byte[256*256*4],mask=new byte[paint.Length];var rng=new System.Random(124);
  for(int i=0;i<15;i++){
   var rgb=new[]{r.ReadSingle(),r.ReadSingle(),r.ReadSingle()};float m=r.ReadSingle(),rough=r.ReadSingle();
   for(int j=0;j<4096;j++){
    int offset=(64*(i%4)+j%64+256*(64*(i/4)+j/64))*4;
    float wear=(float)rng.NextDouble()-.5f;
    float cavity=.36f+.64f*(j/64)/63f;
    for(int c=0;c<3;c++)paint[offset+c]=(byte)Math.Clamp(255*MathF.Pow(rgb[c],1f/2.2f)*cavity*(1+.158f*wear),0,255);
    paint[offset+3]=255;mask[offset]=(byte)(m*210);mask[offset+1]=(byte)(255*cavity);mask[offset+3]=(byte)((.89f-rough+wear*.12f)*255);
   }
  }
  var shader=Shader.Find("HDRP/Lit");if(shader==null||!shader.isSupported)throw new InvalidOperationException("Lit shader unavailable");
  enamel=new Material(shader){name="Solemnace • Necrodermis",hideFlags=HideFlags.DontUnloadUnusedAsset};
  enamel.SetTexture("_BaseColorMap",Atlas(paint,false));enamel.SetColor("_BaseColor",Color.white);
  enamel.SetTexture("_MaskMap",Atlas(mask,true));enamel.SetFloat("_SupportDecals",0);enamel.SetFloat("_ZWrite",1);
  enamel.SetFloat("_MetallicRemapMin",0);enamel.SetFloat("_MetallicRemapMax",1);
  enamel.SetFloat("_SmoothnessRemapMin",0);enamel.SetFloat("_SmoothnessRemapMax",1);
  enamel.SetColor("_EmissiveColor",Color.black);
  UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(enamel);
  enamel.EnableKeyword("_MASKMAP");enamel.EnableKeyword("_DISABLE_DECALS");
  green=new Material(enamel){name="Solemnace • Phase core",hideFlags=HideFlags.DontUnloadUnusedAsset};
  green.SetColor("_EmissiveColor",new Color(.045f,.8f,.13f,1));green.SetFloat("_EmissiveExposureWeight",0);
  var list=new Section[18];
  for(int i=0;i<list.Length;i++)list[i]=new(Encoding.ASCII.GetString(r.ReadBytes(16)).TrimEnd('\0'),new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),new Mesh[3]);
  for(int level=0;level<3;level++)foreach(var p in list){
   int nv=r.ReadInt32(),nt=r.ReadInt32();
   if(nv<3||nv>300000||nt<3||nt%3!=0||nt>600000)throw new InvalidDataException("Bad section "+p.name);
   var v=new Vector3[nv];var n=new Vector3[nv];var uv=new Vector2[nv];
   var b=r.ReadBytes(nv*32);var f=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(b);
   for(int j=0;j<nv;j++){
    int a=8*j;v[j].x=f[a];v[j].y=f[a+1];v[j].z=f[a+2];n[j].x=f[a+3];n[j].y=f[a+4];n[j].z=f[a+5];uv[j].x=f[a+6];uv[j].y=f[a+7];
   }
   var idx=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,int>(r.ReadBytes(nt*4));
   var lit=new List<int>();var matte=new List<int>();
   for(int j=0;j<nt;j+=3){
    if((uint)idx[j]>=nv)throw new InvalidDataException("Index");
    var z=uv[idx[j]];var tile=4*(int)(z.y*4)+(int)(z.x*4);
    var tr=tile==11||tile==12?lit:matte;
    for(int k=0;k<3;k++){
     if((uint)idx[j+k]>=nv)throw new InvalidDataException("Index");
     tr.Add(idx[j+k]);
    }
   }
   var me=new Mesh(){name=p.name+" LOD "+level,hideFlags=HideFlags.DontUnloadUnusedAsset};
   if(nv>65535)me.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
   me.vertices=v;me.normals=n;me.uv=uv;me.subMeshCount=lit.Count>0?2:1;me.SetTriangles(matte.ToArray(),0);
   if(lit.Count>0)me.SetTriangles(lit.ToArray(),1);
   me.RecalculateBounds();me.RecalculateTangents();me.UploadMeshData(true);p.meshes[level]=me;
  }
  parts=list;Info("Solemnace mesh loaded.");
 }
}

internal sealed class Effigy:IDisposable {
 readonly GameObject holder;
 readonly VehicleVisualPuppet puppet;
 readonly Transform root;
 readonly int id;
 readonly Dictionary<string,Transform> bones=new();
 readonly List<(MeshFilter filter,Art.Section part,MeshRenderer renderer)> pieces=new();
 readonly Dictionary<IntPtr,(Renderer r,bool saved)> original=new();
 int lod=-1,scan;
 readonly Motion motion;
 internal Effigy(VehicleVisualPuppet p){
  Art.Load();
  puppet=p;id=p.UnitEntityId;root=p.Model.transform;var last=root.position;
  holder=new GameObject("Solemnace | Trazyn");holder.SetActive(false);holder.transform.SetParent(root,false);
  try{
   Refresh();
   var driver=original.Values.FirstOrDefault(x=>x.r.name=="main").r??original.Values.First().r;
   foreach(var item in Art.parts){
    var go=new GameObject(item.name){layer=driver.gameObject.layer};
    go.transform.SetParent(holder.transform,false);go.transform.localPosition=item.pivot;
    var filter=go.AddComponent<MeshFilter>();
    var renderer=go.AddComponent<MeshRenderer>();
    renderer.renderingLayerMask=(driver.renderingLayerMask|128u)&~3136u;
    renderer.shadowCastingMode=driver.shadowCastingMode;
    renderer.lightProbeUsage=driver.lightProbeUsage;renderer.receiveShadows=true;
    pieces.Add((filter,item,renderer));bones[item.name]=go.transform;
   }
   void Link(string a,string b)=>bones[a].SetParent(bones[b],true);
   Link("Spine","Pelvis");Link("Mask","Spine");Link("Obliterator","Hand1");
   Link("Mantle","Spine");Link("Apron","Pelvis");
   foreach(string k in new[]{"1","-1"}){
    Link("Femur"+k,"Pelvis");Link("Tibia"+k,"Femur"+k);Link("Foot"+k,"Tibia"+k);
    Link("Hand"+k,"Forearm"+k);Link("Forearm"+k,"Upper"+k);Link("Upper"+k,"Spine");
   }
   motion=new Motion(bones,p);
   Info($"Equipped #{id} position={last} scale={root.lossyScale} meshes={original.Count}");
#if DEBUG
   foreach(var a in original.Values)Info($"driver {a.r.name} {a.r.bounds} layer={a.r.gameObject.layer}");
#endif
  }catch{Dispose();throw;}
 }
 void Refresh(){
  foreach(var a in root.GetComponentsInChildren<Renderer>(true)){
   if(a==null||a.transform.IsChildOf(holder.transform)||a.TryCast<SkinnedMeshRenderer>()==null&&a.TryCast<MeshRenderer>()==null)continue;
   original.TryAdd(a.Pointer,(a,a.forceRenderingOff));
  }
 }
 internal void Frame(float dt){
  if(root==null||holder==null||puppet.Model==null||puppet.Model.transform!=root||puppet.UnitEntityId!=id||puppet.Identifier!=Body)throw new InvalidOperationException("returned to pool");
  if(--scan<=0){Refresh();scan=15;}
  bool visible=puppet.IsVisible&&original.Values.Any(x=>x.r!=null&&x.r.enabled&&x.r.gameObject.activeInHierarchy);
  var service=PuppetFactory.Instance?.EntityService;
  if(visible)visible=service!=null&&service.IsVisibleInFogOfWar(id,out bool hidden)&&!hidden;
  foreach(var pair in original.Values)if(pair.r!=null)pair.r.forceRenderingOff=true;
  if(!visible){motion.Hidden();if(holder.activeSelf)holder.SetActive(false);return;}
  var cam=Camera.main;
  float distance=cam==null?60:(cam.transform.position-root.position).magnitude;
  // A little hysteresis avoids reassigning every mesh when the camera
  // sits exactly on a distance boundary.
  int level=distance<(lod==0?22:20)?0:distance<(lod==2?41:43)?1:2;
  if(lod!=level){
   foreach(var (filter,part,r) in pieces){
    var m=part.meshes[level];filter.sharedMesh=m;
    if(m.subMeshCount==2)r.sharedMaterials=new Material[]{Art.enamel,Art.green};else r.sharedMaterial=Art.enamel;
   }
   lod=level;
#if DEBUG
   Info($"Trazyn visible lod={lod} distance={distance} pos={root.position}");
#endif
  }
  if(!holder.activeSelf)holder.SetActive(true);
  motion.Update(dt);
#if DEBUG
  Trial.Trace(bones,root);
#endif
 }
 public void Dispose(){
  foreach(var pair in original.Values)if(pair.r!=null)pair.r.forceRenderingOff=pair.saved;
  if(holder!=null){holder.SetActive(false);U.Destroy(holder);}
 }
}
[HarmonyPatch(typeof(VehicleSystem),"Interpolate")]
static class Show {
 static readonly Dictionary<IntPtr,Effigy> active=new();
 static int scan;
 internal static void Clear(){
  foreach(var f in active.Values)f.Dispose();active.Clear();scan=0;
 }
 internal static void Remove(IntPtr key){if(active.Remove(key,out var v))v.Dispose();}
 static void Postfix(VehicleSystem __instance,float __1){
  if(!Vault.Active)return;
  try{
   if(--scan<=0){
    scan=12;
    foreach(var pair in __instance._puppetsByEntityId){
     var p=pair.Value;
     if(p!=null&&p.Identifier==Body&&p.Model!=null&&!active.ContainsKey(p.Pointer)&&p.Model.transform.GetComponentInChildren<SkinnedMeshRenderer>(true)!=null)
      active.Add(p.Pointer,new Effigy(p));
    }
   }
   if(active.Count==0)return;
   IntPtr stale=IntPtr.Zero;
   foreach(var kv in active)try{kv.Value.Frame(__1);}catch(Exception ex){stale=kv.Key;if(ex.Message!="returned to pool")log.LogWarning(ex);break;}
   if(stale!=IntPtr.Zero)Remove(stale);
  }catch(Exception e){scan=300;log.LogError(e);}
 }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),"Reset")]
static class ReturnToPool {
 static void Prefix(VehicleVisualPuppet __instance){if(Vault.Active)Show.Remove(__instance.Pointer);}
}
