using Assets.Code.Gameplay;
using Assets.Code.Gameplay.CombatDirector;
using Assets.Code.Gameplay.Puppet;
using Code.Gameplay.Weapons;
using KingArt.Entities;
namespace Tankbustas;

[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
static class Fleet {
 static readonly Dictionary<IntPtr,Ork> actors=new();
 static readonly List<IntPtr> stale=new();
 static readonly UnitStreaming.Infantry waiting=new(id=>id==Boy,actors.ContainsKey);
 static bool unavailable;
 static void Postfix(RunAndGunSystem __instance){
  if(!Factory.Active||unavailable)return;
  try{
   if(Garage.Art.Purged())Clear();
   if(!Garage.Pump()){if(Garage.Art.Failed){waiting.Clear();unavailable=true;}return;}
   waiting.Update(__instance,Bind);
   stale.Clear();
   foreach(var pair in actors)if(!pair.Value.Frame())stale.Add(pair.Key);
   foreach(var id in stale)Release(id);
  }catch(Exception e){Msg.LogError("Tankbusta visuals: "+e);Clear();unavailable=true;}
 }
 static bool Bind(RunAndGunVisualPuppet p){
    var root=p._model.transform;
    if(root==null||root.GetComponentInChildren<SkinnedMeshRenderer>(true)==null)return false;
    if(!Garage.Art.TryBind())return false;
    actors.Add(p.Pointer,Garage.Art.Bind(()=>new Ork(p,root)));
    return true;
 }
 // The combat director replaces the walking puppet during a melee encounter.
 // Its visual root is separately pooled. Never bind the two at the same time.
 [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.UpdateFrame))]
 static class Duel{
  static void Postfix(SyncPuppet __instance){
   if(!Factory.Active||unavailable||!Garage.Art.Ready||actors.ContainsKey(__instance.Pointer))return;
   try{
    if(__instance._model==null||__instance.PuppetConfig?.Identifier!=Boy||__instance.IsDeadAndDown)return;
    var root=__instance._model.transform;
    if(root==null||root.GetComponentInChildren<SkinnedMeshRenderer>(true)==null)return;
    if(Garage.Art.TryBind())actors.Add(__instance.Pointer,Garage.Art.Bind(()=>new Ork(null,root,__instance)));
   }catch(Exception e){Msg.LogError(e);Clear();unavailable=true;}
  }
 }
 [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.Destroy))]
 static class EndDuel{
  static void Prefix(SyncPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
 }
 internal static void Release(IntPtr id){waiting.Remove(id);if(actors.Remove(id,out var ork))ork.Dispose();}
 internal static void Clear(){
  waiting.Clear();unavailable=false;
  foreach(var a in actors.Values)a.Dispose();
  actors.Clear();stale.Clear();Garage.Free();
 }
 [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ResetVisualPuppet))]
 static class Reset {
  static void Prefix(RunAndGunVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
 }
 [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.SetupVisualPuppet))]
 static class Spawn {
  static void Postfix(RunAndGunVisualPuppet __instance){if(Factory.Active&&!unavailable)waiting.Add(__instance);}
 }
}

sealed class Ork:IDisposable {
 readonly RunAndGunVisualPuppet p;
 readonly SyncPuppet duel;
 readonly Transform root,body;
 readonly int entity,owner;
 readonly Transform[] bones=new Transform[Motion.Count];
 readonly Dictionary<IntPtr,(Renderer item,bool wasOff)> hidden=new();
 readonly SkinnedMeshRenderer skin;
 readonly Transform muzzle;
 readonly Vector3 originalPosition;
 readonly Quaternion originalRotation;
 Vector3 previous;
 bool shown,wasShooting,alternate;
 float idle,walk,stride,aim,shot=3,blend,swing;
 int check;
 public Ork(RunAndGunVisualPuppet puppet,Transform model,SyncPuppet sync=null){
  p=puppet;duel=sync;root=model;entity=p?.EntityId??duel.EntityId;owner=p?.UnitEntityId??duel.UnitEntityId;
  var driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
  foreach(var t in root.GetComponentsInChildren<Transform>(true)){
   if(t.name!="eff_shoota")continue;
   muzzle=t;originalPosition=t.localPosition;originalRotation=t.localRotation;break;
  }
  body=new GameObject("Tankbusta"){layer=driver.gameObject.layer}.transform;
  body.gameObject.SetActive(false);body.SetParent(root,false);body.localScale=Vector3.one*1.19f;
  try{
   for(int j=0;j<bones.Length;j++){
    int parent=Motion.Parent[j];
    bones[j]=new GameObject(Motion.Names[j]).transform;
    bones[j].SetParent(parent<0?body:bones[parent],false);
   }
   skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
   skin.sharedMesh=Garage.mesh;skin.bones=bones;skin.rootBone=body;skin.skinnedMotionVectors=true;
   skin.localBounds=new Bounds(new Vector3(0,1,.5f),new Vector3(5,5,6));
   skin.sharedMaterial=Garage.enamel;skin.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
   skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
   skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   idle=(entity%17)/17f;walk=(entity%7)/7f;
#if DEBUG
   Info($"Bound {entity} melee={duel!=null} owner={owner} scale={root.lossyScale} root={root.name} muzzle={muzzle!=null} driver={driver.name}");
#endif
  }catch{Dispose();throw;}
 }
 void Mask(){
  foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
   if(r==null||r.Pointer==skin.Pointer||r.TryCast<SkinnedMeshRenderer>()==null&&r.TryCast<MeshRenderer>()==null)continue;
   hidden.TryAdd(r.Pointer,(r,r.forceRenderingOff));r.forceRenderingOff=true;
  }
 }
 void Hide(){
  if(body!=null)body.gameObject.SetActive(false);
  foreach(var item in hidden.Values)if(item.item!=null)item.item.forceRenderingOff=item.wasOff;
  hidden.Clear();
  if(muzzle!=null)muzzle.SetLocalPositionAndRotation(originalPosition,originalRotation);
  shown=false;
 }
 public void Dispose(){if(shown)Hide();if(body!=null)U.Destroy(body.gameObject);}
 internal bool Frame(){
    if(root==null||body==null||skin==null||Garage.mesh==null||Garage.enamel==null)return false;
  if(duel!=null){
   if(duel._model==null||duel._model.transform!=root||duel.EntityId!=entity||duel.IsDeadAndDown)return false;
  }else if(p._model==null||p._model.transform!=root||entity!=p.EntityId||p.Config?.Identifier!=Boy)return false;
  var service=PuppetFactory.Instance?.EntityService;
  if(!(p?.IsVisible??duel.IsVisible)||!root.gameObject.activeInHierarchy||service==null||!service.IsVisibleInFogOfWar(owner,out bool fog)||fog){
   if(shown)Hide();return true;
  }
  if(!shown){shown=true;check=0;previous=root.position;body.gameObject.SetActive(true);}
  if(--check<=0){check=40;Mask();}
  var dt=Math.Min(Time.deltaTime,.075f);
  var d=root.position-previous;previous=root.position;d.y=0;
  float distance=d.magnitude;
  if(distance>1.5f)distance=0;
  float speed=distance/Math.Max(.0001f,dt);
  walk=Mathf.Repeat(walk+distance/3.75f,1);idle=Mathf.Repeat(idle+dt/4.33333f,1);
  stride=Mathf.MoveTowards(stride,Mathf.Clamp01(speed*.5f),dt*8);
  var gun=p?._weaponContainer?._visualPuppetWeapon;
  var channel=gun?.TryCast<RangedVisualPuppetWeapon>();
  bool shooting=channel!=null&&(channel._visualState&VisualWeaponState.Shooting)!=0;
  if(shooting&&!wasShooting){
   shot=0;
#if DEBUG
   Info("Fire "+entity+" distance="+distance);
#endif
  }
  wasShooting=shooting;
  bool melee=duel!=null||gun?.TryCast<MeleeVisualPuppetWeapon>()!=null&&gun.AttackTarget!=null;
  blend=Mathf.MoveTowards(blend,melee?1:0,dt*6);
  if(blend>0){swing+=dt;if(swing>=1){swing-=1;alternate=!alternate;}}else swing=0;
  aim=Mathf.MoveTowards(aim,(p?.IsAiming==true||channel?.AttackTarget!=null||shot<2.2f)&&!melee?1:0,dt*8);
  var stand=new Motion.Sample(0,idle);
  var run=new Motion.Sample(speed>6.6f?6:1,walk);
  var attack=shot<2.2f?new Motion.Sample(3,shot/2.2f):new Motion.Sample(2,idle);
  var strike=new Motion.Sample(alternate?5:4,swing);
  shot+=dt;
  for(int j=0;j<bones.Length;j++){
   var local=stand.Joint(j);
   if(aim>0)local=local.Mix(attack.Joint(j),aim);
   if(stride>0)local=local.Mix(run.Joint(j),stride);
   if(blend>0)local=local.Mix(strike.Joint(j),blend*(1-stride));
   bones[j].SetLocalPositionAndRotation(local.Point,local.Turn);
  }
  if(muzzle!=null){
   var launcher=bones[Motion.Launcher];
   muzzle.SetPositionAndRotation(launcher.TransformPoint(new Vector3(-.17f,1.5f,0)),Quaternion.LookRotation(launcher.up,-launcher.right));
  }
  return true;
 }
}
