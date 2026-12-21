using UnityEngine;
using HarmonyLib;
using U=UnityEngine.Object;
using KingArt.Entities;
using Assets.Code.Gameplay.Vehicles;
using System.IO.Compression;
using System.Text;
namespace UnitFoundry;

// Each Morkanaut owns a private model under its pooled vehicle instance.
// Use the game's animated pivots as input. Do not change their bind pose or scale.
internal sealed class Rig : IDisposable
{
    internal readonly VehicleVisualPuppet Puppet;
    readonly Transform root;
    internal readonly int Owner;
    internal bool TryCenter(out Vector3 center){
        center=default;
        if(root==null || Puppet.UnitEntityId!=Owner)return false;
        center=root.position;
        return true;
    }
    readonly SkinnedMeshRenderer driver;
    readonly GameObject body;
    readonly Renderer[] native;
    readonly bool[] previous;
    readonly List<(Transform joint, Transform part, Quaternion correction)> mounts = new();
    readonly List<(Transform node, Vector3 saved, Quaternion bindRotation, Transform part, Vector3 tip, Quaternion axis)> sockets = new();
    readonly List<(MeshFilter filter, MeshRenderer renderer, Mesh[] levels)> models=new();
    readonly List<IntPtr> feet=new();
    readonly List<(Assets.Code.WalkerIK.WalkerIKFootHandler foot,Assets.Code.WalkerIK.WalkerFootstepConfig original,Assets.Code.WalkerIK.WalkerFootstepConfig copy)> stepConfigs=new();
    void AttachFoot(Assets.Code.WalkerIK.WalkerIKFootHandler foot)
    {
        if(foot==null || feet.Contains(foot.Pointer))return;
        feet.Add(foot.Pointer);
        var original=foot.Config;
        if(original==null)return;
        // Keep IK, sound and foot sticking. Keep size positive for inverse-scale stamp maths.
        var copy=U.Instantiate(original);
        copy.FootprintScale=.0001f;
        stepConfigs.Add((foot,original,copy));
        foot.Config=copy;
    }
    int currentLevel=2,revision=-1;
    bool inView=true;
    bool? moving;
    bool stopped;
    int settle;
    Transform barrel,gunBone;
    Vector3 barrelBase;
    readonly Vector3 bearing=new(4.182f,6.405f,-.52f);
    Transform head, chin, headBone, chinBone, spineBone, hip;
    Vector3 headBase, chinBase, backBase, hipBase;
    readonly Vector3 neck=new(0,7.53f,1.65f), hinge=new(0,6.97f,1.59f);
    int nextCheck;
    Transform cabin, launchStand, launchRack;
    Vector3 rackOffset, standOffset;
    bool visible;
    bool logged;
    bool resetVelocity;
    void Motion(bool discontinuity)
    {
        if(discontinuity==resetVelocity)return;
        // New, reactivated or re-tessellated parts have no reliable previous pose.
        var mode=discontinuity?MotionVectorGenerationMode.Camera:MotionVectorGenerationMode.Object;
        foreach(var part in models)part.renderer.motionVectorGenerationMode=mode;
        resetVelocity=discontinuity;
    }

    internal Rig(Transform model, VehicleVisualPuppet puppet)
    {
        root = model;
        Puppet = puppet;
        Owner=puppet.UnitEntityId;
        var transforms = root.GetComponentsInChildren<Transform>(true);
        var nodes = new Dictionary<string, Transform>();
        foreach (var t in transforms)
            nodes[t.name] = t;

        driver = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (driver == null) throw new InvalidOperationException("Missing animation driver");
        native = root.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.Pointer == driver.Pointer || r.name == "rokkit").ToArray();
        previous = new bool[native.Length];
        var timer = System.Diagnostics.Stopwatch.StartNew();
        Armour.Poll();
        body = new GameObject("Morkanaut | Red Foundry");
        body.SetActive(false);
        body.transform.SetParent(root, false);
        try
        {
            uint layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
            foreach (var piece in Armour.Pieces)
            {
                bool rocket = piece.Bone.StartsWith("rocket_", StringComparison.Ordinal);
                if (!nodes.TryGetValue(rocket?"back_JNT":piece.Bone, out var bone))
                    throw new InvalidOperationException("Missing pivot " + piece.Bone);

                var obj = new GameObject(piece.Bone + " | Mork");
                obj.layer = driver.gameObject.layer;
                var tr = obj.transform;
                tr.SetParent(body.transform, false);
                tr.localPosition = piece.Pivot;
                var filter=obj.AddComponent<MeshFilter>();
                filter.sharedMesh=piece.Level[currentLevel];
                
                var renderer = obj.AddComponent<MeshRenderer>();
                models.Add((filter,renderer,piece.Level));
                if(piece.Level[currentLevel].subMeshCount==2)renderer.sharedMaterials = new Material[] { Armour.Paint, piece.Bone=="head_JNT" ? Armour.Optic : Armour.Energy };
                else renderer.sharedMaterial = Armour.Paint;
                renderer.renderingLayerMask = layers;
                renderer.lightProbeUsage = driver.lightProbeUsage;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
                renderer.shadowCastingMode = driver.shadowCastingMode;
                renderer.receiveShadows = driver.receiveShadows;

                // The leg bones have a rotated bind frame. Remove it before
                // reflecting the live animation to match the left-hand gun.
                var bind = piece.Bone switch
                {
                    "L_thigh_JNT" or "R_thigh_JNT" => new Quaternion(.23692f, .66624f, .23692f, .66624f),
                    "L_knee_JNT" or "R_knee_JNT" => new Quaternion(.57547f, .41089f, .57547f, .41089f),
                    "L_ankle_JNT" or "R_ankle_JNT" => new Quaternion(.12611f, .69577f, .12611f, .69577f),
                    _ => Quaternion.identity
                };
                if(piece.Bone=="head_JNT"){head=tr;headBone=bone;headBase=piece.Pivot;}
                else if(piece.Bone=="jaw_JNT"){chin=tr;chinBone=bone;chinBase=piece.Pivot;}
                else if(piece.Bone=="L_elbow_JNT"){barrel=tr;gunBone=bone;barrelBase=piece.Pivot;}
                else if(!rocket)mounts.Add((bone,tr,Quaternion.Inverse(bind.normalized)));
                if(piece.Bone=="back_JNT"){cabin=tr;spineBone=bone;backBase=piece.Pivot;}
                if(piece.Bone=="hip_JNT"){hip=tr;hipBase=piece.Pivot;}
                if(piece.Bone=="rocket_hori_JNT")launchStand=tr;
                if(piece.Bone=="rocket_verti_JNT")launchRack=tr;
                void Muzzle(string key, float x, float height, float forward, float down=0)
                {
                    if (nodes.TryGetValue(key, out var point))
                        sockets.Add((point, point.localPosition, point.localRotation, tr, new Vector3(x,height,forward)-piece.Pivot, Quaternion.Euler(down,0,0)));
                }
                switch (piece.Bone)
                {
                    case "head_JNT":
                        for(int i=1;i<=6;i++)
                            Muzzle("eff_weapon_gatling"+i,.568f,7.837f,2.843f);
                        break;
                    case "R_elbow_JNT":
                        for(int i=0;i<4;i++)
                            Muzzle("eff_weapon_twinBigShoota_0"+(i+1),
                                -(3.656f+i*.686f),4.002f+((i==1 || i==2) ? .39f : 0f),3.36f,12.59f);
                        break;
                    case "L_elbow_JNT":
                        Muzzle("eff_weapon_megaShoota",4.074f,6.465f,3.947f);
                        break;
                    case "hip_JNT":
                        Muzzle("eff_skorcha", 0, 5.515f, 5.344f);
                        break;
                    case "rocket_verti_JNT":
                        for (int i = 0; i < 4; i++)
                            Muzzle("eff_weapon_rokkitLauncha_0" + (i + 1),
                                   i % 2 == 0 ? 2.117f : 1.143f, i < 2 ? 11.007f : 10.175f, -.944f);
                        break;
                }
            }
            barrel.SetParent(cabin,false);
            barrel.localPosition=barrelBase-backBase;
            head.SetParent(cabin,false);
            chin.SetParent(head,false);
            head.localPosition=headBase-backBase;
            chin.localPosition=chinBase-headBase;
            // The stock footstep impact is a large opaque plume over the lower
            // hull. Filter only this rig's impact particles, leaving IK and sound alone.
            foreach(var foot in root.GetComponentsInChildren<Assets.Code.WalkerIK.WalkerIKFootHandler>(true))
                AttachFoot(foot);
            if(puppet!=null && puppet.IKEventHandler?.FootHandlers!=null)
                foreach(var foot in puppet.IKEventHandler.FootHandlers)
                    AttachFoot(foot);
            foreach(var id in feet) FootPlume.Owned.Add(id);
            // Attach both pieces in model space before the first pose. Animated
            // aiming pivots from the source vehicle cannot move the stand or rack.
            rackOffset=launchRack.localPosition-cabin.localPosition;
            standOffset=launchStand.localPosition-cabin.localPosition;
            launchStand.SetParent(cabin, false);
            launchStand.localPosition=standOffset;
            launchRack.SetParent(launchStand,false);
            launchRack.localPosition=rackOffset-standOffset;
            Plugin.Msg.LogInfo($"Morkanaut assembled in {timer.ElapsedMilliseconds}ms, {mounts.Count} joints, shoulder bearing, rigid launcher, {sockets.Count}/16 sockets, filtered {feet.Count} step plumes.");
        }
        catch { Dispose(); throw; }
    }

    void Show(bool on)
    {
        if (visible == on) return;
        for (int i = 0; i < native.Length; i++)
        {
            var r = native[i];
            if (r == null) continue;
            if (on) previous[i] = r.forceRenderingOff;
            r.forceRenderingOff = on || previous[i];
        }
        if (!on)
            foreach (var s in sockets)
                if (s.node != null) s.node.SetLocalPositionAndRotation(s.saved,s.bindRotation);
        if (body != null) body.SetActive(on);
        if(!on){moving=null;nextCheck=0;settle=0;}
        visible = on;
    }

    internal void Pose()
    {
        var inverse = Quaternion.Inverse(root.rotation);
        foreach (var m in mounts)
        {
            var p = root.InverseTransformPoint(m.joint.position);
            var q = inverse * m.joint.rotation * m.correction;
            p.x = -p.x;
            q.y = -q.y;
            q.z = -q.z;
            m.part.SetLocalPositionAndRotation(p, q);
        }
        Face();
        foreach (var s in sockets)
            if (s.node != null) s.node.SetPositionAndRotation(s.part.TransformPoint(s.tip),s.part.rotation*s.axis);
    }

    internal float RackError() => Math.Max(
        (cabin.InverseTransformPoint(launchStand.position)-standOffset).magnitude,
        (cabin.InverseTransformPoint(launchRack.position)-rackOffset).magnitude);

    static float Limit(float value,float cap)=>Math.Clamp(Mathf.DeltaAngle(0,value),-cap,cap);
    void Face()
    {
        // Bound the relative pose instead of transferring translations of the stock jaw.
        var baseRotation=Quaternion.Inverse(spineBone.rotation);
        var angles=(baseRotation*headBone.rotation).eulerAngles;
        // Use only the angular aim of the stock elbow. The trunnion stays inside the hood.
        var aim=(baseRotation*gunBone.rotation).eulerAngles;
        var gun=Quaternion.Euler(Limit(aim.x,4f),-Limit(aim.y,3f),0f);
        barrel.SetLocalPositionAndRotation(bearing-backBase+gun*(barrelBase-bearing),gun);
        var look=Quaternion.Euler(Limit(angles.x,2.2f),-Limit(angles.y,8f),0);
        float open=Limit((Quaternion.Inverse(headBone.rotation)*chinBone.rotation).eulerAngles.x,2.5f);
        var bite=Quaternion.Euler(Math.Max(0,open),0,0);
        head.SetLocalPositionAndRotation(neck-backBase+look*(headBase-neck),look);
        chin.SetLocalPositionAndRotation(hinge-headBase+bite*(chinBase-hinge),bite);

        // Limit downward pitch and roll relative to the moving breastplate.
        var inv=Quaternion.Inverse(hip.localRotation);
        var rot=(inv*cabin.localRotation).eulerAngles;
        var delta=inv*(cabin.localPosition-hip.localPosition)-(backBase-hipBase);
        delta.x=Math.Clamp(delta.x,-.06f,.06f);
        delta.y=Math.Clamp(delta.y,-.02f,.12f);
        delta.z=Math.Clamp(delta.z,-.09f,.09f);
        cabin.SetLocalPositionAndRotation(hip.localPosition+hip.localRotation*(backBase-hipBase+delta),
             hip.localRotation*Quaternion.Euler(Limit(rot.x,1.5f),Limit(rot.y,5f),Limit(rot.z,2f)));
    }
    void ClearDust()
    {
        if(stopped)return;
        try{
            bool current=Puppet.IsMoving;
            if(moving!=current)settle=0;
            if(settle>48)return;
            int t=settle++;
            if(t is not (0 or 8 or 48))return;
            var fx=Puppet.VisualEffectSystem;
            if(fx==null){settle=0;return;}
            moving=current;
            // vehicle_ork_gorkanaut_vfx_config assigns Exhaust_01..06 to
            // VisualEffectIdle (21). These can start after the model is pooled.
            // Only this vehicle receives this stop, never an army or squad.
            fx.StopEffect(Puppet.EntityId,KingArt.VFX.EffectType.VisualEffectIdle,false);
            if(t==0){
                fx.StopEffect(Puppet.EntityId,KingArt.VFX.EffectType.Movement,false);
                fx.StopEffect(Owner,KingArt.VFX.EffectType.Movement,false);
                fx.StopEffect(Puppet.EntityId,KingArt.VFX.EffectType.Exhaust,false);
                fx.StopEffect(Owner,KingArt.VFX.EffectType.Exhaust,false);
            }
        }catch(Exception ex){stopped=true;Plugin.Msg.LogWarning("Vehicle smoke unchanged: "+ex.Message);}
    }
    internal void SelectLevel(int level)
    {
        if(currentLevel==level && revision==Armour.Revision)return;
        var cast=Armour.Shadows && level<3 ? driver.shadowCastingMode:UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach(var model in models){
            if(level!=currentLevel)model.filter.sharedMesh=model.levels[level];
            model.renderer.shadowCastingMode=cast;
        }
        currentLevel=level;
        revision=Armour.Revision;
    }

    void CheckLevel()
    {
        if(--nextCheck>0 && Armour.Revision==revision)return;
        nextCheck=6;
        var camera=Camera.main;
        if(camera==null){inView=true;SelectLevel(Armour.Finest);return;}
        var point=root.TransformPoint(new Vector3(0,5.9f,0));
        var vp=camera.WorldToViewportPoint(point);
        float height=12f*Math.Abs(root.lossyScale.y);
        float worldHeight=camera.orthographic?2*camera.orthographicSize:
            2*Math.Abs(vp.z)*MathF.Tan(camera.fieldOfView*.00872664626f);
        float size=height/Math.Max(.01f,worldHeight);
        float margin=.10f+size*.85f;
        inView=vp.z>0 && vp.x>=-margin && vp.x<=1+margin && vp.y>=-margin && vp.y<=1+margin;
        float bias=Armour.Finest==2?1.45f:Armour.Finest==1?1.15f:1;
        size/=bias;
        int level=size>(currentLevel==0?.50f:.57f)?0:
                  size>(currentLevel<=1?.315f:.36f)?1:
                  size>(currentLevel<=2?.186f:.219f)?2:
                  size>(currentLevel<=3?.103f:.129f)?3:4;
        SelectLevel(inView?Math.Max(Armour.Finest,level):4);
    }
    internal bool Frame()
    {
        if (root == null || body == null || driver == null ||
            Puppet.UnitEntityId!=Owner || Puppet.Model == null || Puppet.Model.transform != root ||
            (nextCheck<=1 && Puppet.Identifier!=Forge.V))
            return false;
        var entities = PuppetFactory.Instance?.EntityService;
        if (!driver.enabled || driver.sharedMesh == null || !driver.gameObject.activeInHierarchy ||
            !Puppet.IsVisible || entities == null ||
            !entities.IsVisibleInFogOfWar(Puppet.UnitEntityId, out bool hidden) || hidden)
        {
            Show(false);
            return true;
        }
        int lastLevel=currentLevel;
        bool wasInView=inView;
        CheckLevel();
        Motion(!visible || currentLevel!=lastLevel || (inView && !wasInView));
        ClearDust();
        // Don't hold alternate frames at long range. A stale previous pose causes
        // spikes in object velocity and can drag history across the silhouette.
        if(inView || !visible || nextCheck==6)Pose();
        Show(true);
        if (!logged)
        {
            Plugin.Msg.LogInfo("Morkanaut in battle " + Puppet.EntityId);
            logged = true;
        }
        return true;
    }

    public void Dispose()
    {
        Show(false);
        if (body != null) U.Destroy(body);
        foreach(var id in feet)FootPlume.Owned.Remove(id);
        foreach(var item in stepConfigs){
            if(item.foot!=null && item.foot.Config==item.copy)item.foot.Config=item.original;
            if(item.copy!=null)U.Destroy(item.copy);
        }
        stepConfigs.Clear();
        feet.Clear();
        mounts.Clear();
        sockets.Clear();
    }
}
internal static class Hangar {
 static readonly Dictionary<IntPtr,Rig> rigs=new();
 static readonly List<IntPtr> stale=new();
 static readonly System.Collections.Concurrent.ConcurrentQueue<(IntPtr id,VehicleVisualPuppet puppet)> queue=new();
 internal static Dictionary<IntPtr,Rig>.ValueCollection ActiveModels => rigs.Values;
 internal static void Queue(VehicleVisualPuppet p,bool add){
    if(add){
       Plugin.Msg.LogInfo($"Vehicle ready: unit={p.UnitEntityId} entity={p.EntityId}");
    }
    queue.Enqueue((p.Pointer,add?p:null));
 }
 static int nextScan,lastCount=-1;
 internal static void Discover(VehicleSystem system){
    if(--nextScan>0 || !queue.IsEmpty)return;
    nextScan=120;
    try{
      int count=system._puppetsByEntityId.Count;
      if(lastCount==count)return;
      lastCount=count;
      foreach(var kv in system._puppetsByEntityId){
        var p=kv.Value;
        if(p!=null && p.Identifier==Forge.V && !rigs.ContainsKey(p.Pointer) && p.Model!=null)Queue(p,true);
      }
    }catch(Exception e){nextScan=int.MaxValue;Plugin.Msg.LogWarning(e.Message);}
 }
 internal static void Clear(){nextScan=0;lastCount=-1;queue.Clear();foreach(var r in rigs.Values)try{r.Dispose();}catch(Exception e){Plugin.Msg.LogWarning(e.Message);}
    rigs.Clear();FootPlume.Owned.Clear();}
 internal static void LateUpdate(){
  while(queue.TryDequeue(out var job)){
   try{
    if(rigs.Remove(job.id,out var old))old.Dispose();
    var p=job.puppet;
    if(p!=null && p.Identifier==Forge.V && Forge.Active){
      if(p.Model!=null)rigs[job.id]=new Rig(p.Model.transform,p);
    }
   }catch(Exception e){Plugin.Msg.LogWarning("Morkanaut assembly error: "+e);}
  }
  if(rigs.Count==0)return;
  Armour.Poll();
  stale.Clear();
  foreach(var item in rigs){
   try{if(Forge.Active && item.Value.Frame())continue;}catch(Exception e){Plugin.Msg.LogWarning(e);}
   stale.Add(item.Key);item.Value.Dispose();
  }
  foreach(var id in stale)rigs.Remove(id);
 }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class Spawn {
 static void Postfix(VehicleVisualPuppet __result){
  if(Forge.Active && Forge.ArtReady && __result!=null && __result.Identifier==Forge.V)Hangar.Queue(__result,true);
 }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.Reset))]
static class Recycle {
 static void Prefix(VehicleVisualPuppet __instance){
  if(Forge.Active && Forge.ArtReady && __instance.Identifier==Forge.V)Hangar.Queue(__instance,false);
 }
}
[HarmonyPatch(typeof(Assets.Code.WalkerIK.WalkerIKFootHandler),nameof(Assets.Code.WalkerIK.WalkerIKFootHandler.PlayVFX))]
static class FootPlume
{
    internal static readonly HashSet<IntPtr> Owned=new();
    static bool Prefix(Assets.Code.WalkerIK.WalkerIKFootHandler __instance)
        => !Forge.Active || !Owned.Contains(__instance.Pointer);
}
