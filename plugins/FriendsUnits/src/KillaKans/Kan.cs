using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using KingArt.Entities;
using System.IO.Compression;
using System.Text;
using System.Runtime.InteropServices;
namespace KillaKans;

static class Garage {
 internal record Part(Mesh Mesh,Vector3 Pivot);
 internal static readonly Dictionary<string,Part> parts=new(StringComparer.OrdinalIgnoreCase);
 internal static Material enamel;
 static Texture2D atlas;
 static BinaryReader Data(string name)=>new(new GZipStream(File.OpenRead(Path.Combine(Folder,name)),CompressionMode.Decompress));
 internal static void Load(){
  if(parts.Count==11&&enamel!=null&&parts["Hull"].Mesh!=null)return;
  Free();
  var shader=Shader.Find("HDRP/Lit");
  if(shader==null||!shader.isSupported)throw new Exception("HDRP/Lit unavailable");
  using var tex=Data("steel.bin");var raw=tex.ReadBytes(4194304);
  if(raw.Length!=4194304)throw new InvalidDataException("Atlas");
  Array.Resize(ref raw,5592404);
  atlas=new Texture2D(1024,1024,TextureFormat.RGBA32,true,false){name="Kan | steel",ignoreMipmapLimit=true,filterMode=FilterMode.Trilinear,anisoLevel=2};
  atlas.LoadRawTextureData(raw);atlas.Apply(true,true);
  enamel=new Material(shader){name="Kan | red enamel"};enamel.SetTexture("_BaseColorMap",atlas);
  enamel.SetColor("_BaseColor",Color.white);enamel.SetFloat("_Metallic",.24f);enamel.SetFloat("_Smoothness",.34f);
  HullSurface.Seal(enamel);
  Info($"Killa Kan material {enamel.name} queue={enamel.renderQueue}");
  using var r=Data("Kans.mesh");
  if(r.ReadInt32()!=0x334e414b||r.ReadInt32()!=11)throw new InvalidDataException("Kans header");
  Motion.Load(r);
  for(int j=0;j<11;j++){
   var key=Encoding.ASCII.GetString(r.ReadBytes(12)).TrimEnd('\0');
   Vector3 pivot=new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
   int n=r.ReadInt32(),m=r.ReadInt32();
   if(n<3||n>65000||m<3||m>250000||m%3!=0)throw new InvalidDataException(key);
   var pos=new Vector3[n];var norm=new Vector3[n];var uv=new Vector2[n];
   var a=MemoryMarshal.Cast<byte,float>(r.ReadBytes(n*32));
   for(int k=0;k<n;k++){
    int i=k*8;pos[k]=new(a[i],a[i+1],a[i+2]);norm[k]=new(a[i+3],a[i+4],a[i+5]);uv[k]=new(a[i+6],a[i+7]);
   }
   var tris=MemoryMarshal.Cast<byte,int>(r.ReadBytes(m*4)).ToArray();
   if(tris.Length!=m||tris.Any(v=>v<0||v>=n))throw new InvalidDataException(key);
   var mesh=new Mesh{name="Kan | "+key,vertices=pos,normals=norm,uv=uv,triangles=tris};
   var ids=r.ReadBytes(n*3);
   if(ids.Length!=n*3)throw new InvalidDataException(key);
   if(key!="Salvo"&&key!="Blade"){
    var weights=new BoneWeight[n];
    for(int k=0;k<n;k++){
     int x=ids[3*k],y=ids[3*k+1];
     if(x>=Motion.Count||y>=Motion.Count)throw new InvalidDataException(key);
     float t=ids[3*k+2]/255f;
     weights[k]=new BoneWeight{boneIndex0=x,boneIndex1=y,weight0=1-t,weight1=t};
    }
    mesh.bindposes=Motion.Inverse;mesh.boneWeights=weights;
   }
   mesh.RecalculateBounds();mesh.RecalculateTangents();mesh.UploadMeshData(true);
   parts.Add(key,new(mesh,pivot));
  }
  Info("Loaded Killa Kan rig, 32 joints, 5 motion tracks, 11 meshes");
 }
 internal static void Free(){
  foreach(var x in parts.Values)if(x.Mesh!=null)U.Destroy(x.Mesh);
  parts.Clear();
  if(enamel!=null)U.Destroy(enamel);
  if(atlas!=null)U.Destroy(atlas);
  atlas=null;enamel=null;
 }
}
sealed class Kan:IDisposable {
 readonly VehicleVisualPuppet p;
 readonly int owner,index;
 readonly string id;
 readonly Transform root,body,gun,magazine,blade;
 readonly Transform[] rig=new Transform[Motion.Count];
 readonly Renderer[] stock;
 readonly bool[] hidden;
 readonly List<(Transform t,Vector3 pos,Quaternion rot)> sockets=new();
 readonly Vector3 tip;
 RangedVisualPuppetWeapon channel;
 MeleeVisualPuppetWeapon melee;
 Vector3 last;
 float phase,stride,kick,aimWeight,swing,reload,angle,idle,attack,linger,check;
 bool second;
 Quaternion sight=Quaternion.identity;
 bool shown,fired;
 int delay;
 public Kan(VehicleVisualPuppet puppet){
  p=puppet;id=p.Identifier;owner=p.UnitEntityId;root=p.Model.transform;
  index=Array.FindIndex(Names,x=>id.Equals(Prefix+x,StringComparison.OrdinalIgnoreCase));
  stock=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Select(o=>(Renderer)o)
   .Concat(root.GetComponentsInChildren<MeshRenderer>(true).Select(o=>(Renderer)o)).ToArray();
  if(stock.Length==0||index<0||index>4)throw new Exception("Missing walker rig "+id);
  hidden=new bool[stock.Length];
  var driver=stock[0];
  uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
  body=new GameObject("Killa Kan").transform;body.gameObject.SetActive(false);
  body.SetParent(root,false);body.localScale=Vector3.one*.89f;
  for(int j=0;j<rig.Length;j++){
   int parent=Motion.Parent[j];
   rig[j]=new GameObject(Motion.Names[j]).transform;
   rig[j].SetParent(parent<0?body:rig[parent],false);
   rig[j].localPosition=Motion.Bind[j]-(parent<0?Vector3.zero:Motion.Bind[parent]);
  }
  gun=rig[Motion.Elbow];
  idle=(p.EntityId&15)*.061f;
  second=(p.EntityId&1)!=0||index==3;
  Transform Link(string key,bool rigid=false){
   var part=Garage.parts[key];
   var o=new GameObject(key){layer=driver.gameObject.layer};
   var t=o.transform;
   Renderer m;
   if(rigid){
    t.SetParent(gun,false);t.localPosition=part.Pivot-Motion.Bind[Motion.Elbow];
    o.AddComponent<MeshFilter>().sharedMesh=part.Mesh;m=o.AddComponent<MeshRenderer>();
   }else{
    t.SetParent(body,false);
    var skin=o.AddComponent<SkinnedMeshRenderer>();
    skin.sharedMesh=part.Mesh;skin.bones=rig;skin.rootBone=body;skin.skinnedMotionVectors=true;
    skin.localBounds=new Bounds(new Vector3(0,2,1),new Vector3(12,8,12));
    m=skin;
   }
   m.sharedMaterial=Garage.enamel;
   m.renderingLayerMask=layers;
   m.receiveShadows=driver.receiveShadows;m.lightProbeUsage=driver.lightProbeUsage;
   m.shadowCastingMode=driver.shadowCastingMode;m.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
   return t;
  }
  try{
   Link("Hull");Link("Left");Link("Right");Link("Klaw");Link(Names[index]);
   if(index==1)magazine=Link("Salvo",true);
   if(index==3)blade=Link("Blade",true);
   tip=new Vector3(-1.93f,2.73f,index switch{1=>1.74f,2=>2.32f,4=>2.22f,_=>2.34f})-Motion.Bind[Motion.Elbow];
   foreach(var t in root.GetComponentsInChildren<Transform>(true)){
    var name=t.name.ToLowerInvariant();
    if(name!=new[]{"eff_bigshoota_l","eff_rokkit_l_01","eff_kustommegablasta_l","eff_arm_saw_l","eff_skorcha_l_01"}[index] && !(index==1 && name=="eff_rokkit_l_02"))continue;
    sockets.Add((t,t.localPosition,t.localRotation));
   }
   Info($"Assembled {owner}/{p.EntityId} {id} sockets={string.Join(",",sockets.Select(a=>a.t.name))}");
#if DEBUG
   if(DebugSeen.Add(id))Info("FX "+string.Join(" ",root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("eff_")).Select(t=>t.name)));
#endif
  }catch{Dispose();throw;}
 }
#if DEBUG
 static readonly HashSet<string> DebugSeen=new();
#endif
 void Hide(){
  if(body!=null)body.gameObject.SetActive(false);
  for(int i=0;i<stock.Length;i++)if(stock[i]!=null)stock[i].forceRenderingOff=hidden[i];
  foreach(var e in sockets)if(e.t!=null){e.t.localPosition=e.pos;e.t.localRotation=e.rot;}
  shown=false;
 }
 public void Dispose(){if(shown)Hide();if(body!=null)U.Destroy(body.gameObject);}
 int opponent=-1;
 Vector3 direction;
 bool InMelee(){
  if(!Battle.UnitSystem.TryGetUnit(owner,out KingArt.BattleLib.Entities.Unit u)||u.IsMarkedForDelayedDeath)return false;
  var combat=Battle.CombatSystem;
  bool hit=melee?.AttackTarget!=null||p._inCoDi||
    combat.IsInCombat(p.EntityId,WeaponIterationMode.SelfOnly,CombatInteractionType.Melee);
  if(!hit&&(channel!=null&&(channel._visualState&VisualWeaponState.Shooting)!=0||
     !combat.IsInCombat(owner,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee)))return false;

  // The underlying vehicle keeps facing along its path, even while the
  // combat director is fighting behind it. Steer only our visual child.
  var origin=root.position;
  float best=float.MaxValue,range=float.MaxValue;
  int chosen=-1;
  void Consider(int entity,Vectrics.Vector2D pos){
   float x=pos.X-origin.x,z=-pos.Y-origin.z;
   float d=x*x+z*z;
   if(d<.04f||d>121)return;
   float score=d*(entity==opponent ? .55f : 1f);
   if(score>=best)return;
   best=score;range=d;chosen=entity;direction=new Vector3(x,0,z);
  }
  var targets=u.SyncAttackTargets;
  if(targets!=null)for(int i=0;i<targets.Count;i++){
   int id=targets[i];
   if(id==owner||id==p.EntityId)continue;
   if(Battle.UnitSystem.TryGetUnit(id,out KingArt.BattleLib.Entities.Unit foe)){
    if(foe.IsMarkedForDelayedDeath||foe.BattleSlotId==u.BattleSlotId)continue;
    var members=foe.Members;
    if(members!=null)for(int j=0;j<members.Count;j++){
     var m=members[j];
     if(m!=null&&!m.IsDead&&Battle.SpatialSystem.TryGetPosition(m.EntityId,out var pos))Consider(m.EntityId,pos);
    }
    if(chosen<0)Consider(id,foe.Position);
   }else if(Battle.SpatialSystem.TryGetPosition(id,out var at))Consider(id,at);
  }
  opponent=chosen;
#if DEBUG
  if(sampleState++%5==0)Info($"Duel {owner}/{p.EntityId} director={p._inCoDi} targets={targets?.Count} nearest={chosen} distance={MathF.Sqrt(range):F1} dot={Vector3.Dot(body.forward,direction.normalized):F2} swing={swing:F2} second={second} frame={attack*45:F1} claw={rig[13].position} saw={blade?.position}");
#endif
  return hit||range<49||p._inCombat&&stride<.35f;
 }
 internal bool Frame(){
  if(root==null||body==null||p.Model==null||p.Model.transform!=root||p.UnitEntityId!=owner||p.Identifier!=id)return false;
  var service=PuppetFactory.Instance?.EntityService;
  if(!p.IsVisible||!root.gameObject.activeInHierarchy||service==null||!service.IsVisibleInFogOfWar(owner,out bool fog)||fog){
   if(shown)Hide();return true;
  }
  if(!shown){
   for(int i=0;i<stock.Length;i++)if(stock[i]!=null){hidden[i]=stock[i].forceRenderingOff;stock[i].forceRenderingOff=true;}
   shown=true;body.gameObject.SetActive(true);last=root.position;
  }
  if(--delay<=0){
   delay=24;
   if(p._weapons?._visualWeapons!=null)foreach(var pair in p._weapons._visualWeapons){
    channel??=pair.Value?.TryCast<RangedVisualPuppetWeapon>();melee??=pair.Value?.TryCast<MeleeVisualPuppetWeapon>();
   }
  }
  float dt=Math.Min(.07f,Time.deltaTime),ds=Vector3.Dot(root.position-last,root.forward);
  last=root.position;
  if(Math.Abs(ds)>1.5f)ds=0;
  phase=Mathf.Repeat(phase+ds/6.2f,1);
  idle=Mathf.Repeat(idle+dt/.966667f,1);
  stride=Mathf.MoveTowards(stride,Math.Min(1,Math.Abs(ds)/Math.Max(.001f,dt*2.5f)),dt*5);
  if((check-=dt)<=0){
   check=.085f;
   if(InMelee())linger=.33f;
  }
  linger=Math.Max(0,linger-dt);
  bool engaged=linger>0;
  var face=Quaternion.identity;
  if(engaged&&opponent>=0){
   Vector3 to=root.InverseTransformDirection(direction);
   face=Quaternion.Euler(0,MathF.Atan2(to.x,to.z)*57.29578f,0);
  }
  body.localRotation=Quaternion.RotateTowards(body.localRotation,face,dt*420);
  swing=Mathf.MoveTowards(swing,engaged?1:0,dt*(engaged?7:5));
  if(swing>0){
   attack+=dt/1.5f;
   if(attack>=1){attack-=1;second=!second;}
  }else attack=0;
  var rest=new Motion.Sample(0,idle);
  var walk=new Motion.Sample(1,phase);
  var strike=new Motion.Sample(second?(index==3?4:3):2,attack);
  for(int j=0;j<rig.Length;j++){
   var pose=rest.Joint(j);
   if(stride>0)pose=pose.Mix(walk.Joint(j),stride);
   if(swing>0)pose=pose.Mix(strike.Joint(j),swing);
   rig[j].SetLocalPositionAndRotation(pose.Point,pose.Turn);
  }
  if(blade!=null){
   angle=(angle+dt*(92+1010*swing))%360;
   blade.localRotation=Quaternion.AngleAxis(angle,Vector3.right);
  }
  bool aiming=false;
  if(channel!=null){
   bool fire=(channel._visualState&VisualWeaponState.Shooting)!=0;
   if(fire&&!fired){
    kick=.1f;
    if(magazine!=null){reload=1.15f;magazine.gameObject.SetActive(false);}
   }
   fired=fire;
   var aim=channel.AttackTarget??channel.AimTarget;
   if(aim!=null){
    var d=body.InverseTransformDirection(aim.RangedHitPosition-gun.position);
    if(d.z>.1f){
     float ay=Math.Clamp(MathF.Atan2(d.x,d.z)*57.29578f,-42,42);
     float ax=Math.Clamp(-MathF.Atan2(d.y,MathF.Sqrt(d.x*d.x+d.z*d.z))*57.29578f,-18,15);
     sight=Quaternion.RotateTowards(sight,Quaternion.Euler(ax,ay,0),dt*160);
     aiming=true;
    }
   }
  }
  aimWeight=Mathf.MoveTowards(aimWeight,aiming?1:0,dt*7);
  if(aimWeight>0)gun.rotation=Quaternion.Slerp(gun.rotation,body.rotation*sight,aimWeight*(1-swing));
  if(kick>0){gun.position-=gun.forward*kick;kick=Mathf.MoveTowards(kick,0,dt*.8f);}
  if(magazine!=null&&reload>0){
   reload-=dt;
   if(reload<=0)magazine.gameObject.SetActive(true);
  }
  foreach(var e in sockets)if(e.t!=null){
   var local=index==3?blade.localPosition:tip;
   if(index==1)local+=e.t.name.EndsWith("01")?new Vector3(-.057f,.16f,.024f):new Vector3(-.02f,-.18f,-.022f);
   e.t.position=gun.TransformPoint(local);e.t.rotation=gun.rotation;
  }
#if DEBUG
  if(index==1&&++sample%100==3)Info($"RACK {p.EntityId} stock={stock.Count(s=>s!=null&&!s.forceRenderingOff)} floating={root.GetComponentsInChildren<Renderer>(true).Count(o=>o!=null&&o.enabled&&!o.forceRenderingOff&&(o.name.ToLower().Contains("rokkit")||o.name.ToLower().Contains("rocket"))&&!o.transform.IsChildOf(body))} ready={magazine.gameObject.activeSelf}");
#endif
  return true;
 }
#if DEBUG
 int sample,sampleState;
#endif
}


