using Assets.Code.Gameplay.Vehicles;
using KingArt.Entities;
using UnitStreaming;
namespace Solemnace;

static class Art {
 internal static readonly string Folder=Path.Combine(Paths.PluginPath,"Solemnace");
 internal static readonly ArtSet Set=new("Solemnace",Folder,Info,s=>log.LogWarning(s),
     54,2,VaultData.Decode,Install,Release,HullSurface.Seal);
 internal static Material enamel,green;
 internal record Section(string name,Vector3 pivot,Mesh[] meshes);
 internal static readonly Section[] parts=new Section[18];
 static void Release(){Array.Clear(parts);enamel=green=null;}
 static void Install(object item){
  if(item is Geometry g){
   var part=parts[g.Index]??=new(g.Name,Upload.Point(g.Pivot),new Mesh[3]);
   part.meshes[g.Level]=Set.GPU.Model(g);
   return;
  }
  var map=(Raster)item;
  if(map.Layer==0){
   enamel=Set.GPU.Keep(new Material(Set.GPU.Lit){name="Solemnace • Necrodermis"});
   Set.Paint(enamel,map,"Solemnace");
   return;
  }
  Set.Paint(enamel,map,"Solemnace");enamel.SetColor("_BaseColor",Color.white);
  enamel.SetFloat("_MetallicRemapMin",0);enamel.SetFloat("_MetallicRemapMax",1);
  enamel.SetFloat("_SmoothnessRemapMin",0);enamel.SetFloat("_SmoothnessRemapMax",1);
  enamel.SetColor("_EmissiveColor",Color.black);
  Set.Seal(enamel,false);enamel.EnableKeyword("_MASKMAP");
  green=Set.GPU.Keep(new Material(enamel){name="Solemnace • Phase core"});
  green.SetColor("_EmissiveColor",new Color(.045f,.8f,.13f,1));green.SetFloat("_EmissiveExposureWeight",0);
  Set.Seal(green,false);green.EnableKeyword("_MASKMAP");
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
    renderer.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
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
 static readonly Vehicles<Effigy> pool=new(id=>id==Body,p=>new Effigy(p));
 static bool unavailable;
 internal static void Clear(){unavailable=false;pool.Clear();Art.Set.Free();}
 internal static void Add(VehicleVisualPuppet p,bool spawn){
  if(Vault.Active&&!unavailable&&p!=null&&p.Identifier==Body)pool.ChangePuppet(p,spawn);
 }
 static void Postfix(VehicleSystem __instance,float __1){
  if(!Vault.Active||unavailable)return;
  try{
   if(Art.Set.Purged())Clear();
   pool.Update(__instance,Art.Set);
   if(Art.Set.Failed){pool.Clear();unavailable=true;return;}
   pool.Animate(Art.Set,actor=>{actor.Frame(__1);return true;});
  }catch(Exception error){Clear();unavailable=true;Art.Set.Load.Report(error);}
 }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class Discover {
 static void Postfix(VehicleVisualPuppet __result)=>Show.Add(__result,true);
}
[HarmonyPatch(typeof(VehicleVisualPuppet),"Reset")]
static class ReturnToPool {
 static void Prefix(VehicleVisualPuppet __instance)=>Show.Add(__instance,false);
}
