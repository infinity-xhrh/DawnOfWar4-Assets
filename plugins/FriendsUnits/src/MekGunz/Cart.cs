using UnityEngine;
using HarmonyLib;
using KingArt.Entities;
using Assets.Code.Gameplay.Vehicles;
using Code.Gameplay.Weapons;
using System.Collections.Concurrent;
using U=UnityEngine.Object;

namespace MekGunz;
internal sealed class Cart : IDisposable
{
    readonly VehicleVisualPuppet puppet;
    readonly int owner;
    readonly Transform root,barrel,socket;
    readonly Vector3 home;
    readonly Quaternion rotation;
    readonly GameObject body;
    readonly SkinnedMeshRenderer[] stock;
    readonly bool[] suppressed;
    readonly MeshFilter[] filters=new MeshFilter[6];
    readonly MeshRenderer[] renderers=new MeshRenderer[6];
    readonly Transform[] parts=new Transform[6];
    readonly List<IntPtr> feet=new();
    readonly List<(Assets.Code.WalkerIK.WalkerIKFootHandler foot,Assets.Code.WalkerIK.WalkerFootstepConfig original,Assets.Code.WalkerIK.WalkerFootstepConfig copy)> stepConfigs=new();
    readonly Vector3 pivot;
    RangedVisualPuppetWeapon channel;
    Vector3 last,forward;
    bool shown,shooting;
    int countdown,level=-1;
    float yaw,elevation,kick;
    readonly float[] turn=new float[6];

    void AttachFoot(Assets.Code.WalkerIK.WalkerIKFootHandler foot)
    {
        if(foot==null || feet.Contains(foot.Pointer))return;
        feet.Add(foot.Pointer);Dust.handlers.Add(foot.Pointer);
        var original=foot.Config;
        if(original==null)return;
        // Only shrink the local footprint. This does not suppress all dust
        // particles and must never mutate the pooled driver's shared config.
        var copy=U.Instantiate(original);
        copy.FootprintScale=.0001f;
        stepConfigs.Add((foot,original,copy));
        foot.Config=copy;
    }

    public Cart(VehicleVisualPuppet p){
        owner=p.UnitEntityId;puppet=p;root=p.Model.transform;
        stock=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToArray();
        if(stock.Length==0)throw new InvalidOperationException("No native rig");
        suppressed=new bool[stock.Length];
        socket=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="eff_bigshoota_L");
        if(socket!=null){home=socket.localPosition;rotation=socket.localRotation;}
        var driver=stock[0];
        body=new GameObject("Mek Gunz | four-wheel drive");
        body.SetActive(false);body.transform.SetParent(root,false);
        try{
            var layers=HullSurface.VehicleLayers(driver.renderingLayerMask);
            var model=Garage.Level(2);
            for(int i=0;i<6;i++){
                var o=new GameObject(model[i].Name){layer=driver.gameObject.layer};
                Transform t=parts[i]=o.transform;t.SetParent(body.transform,false);t.localPosition=model[i].Pivot;
                filters[i]=o.AddComponent<MeshFilter>();
                var mr=renderers[i]=o.AddComponent<MeshRenderer>();
                mr.renderingLayerMask=layers;mr.lightProbeUsage=driver.lightProbeUsage;mr.receiveShadows=driver.receiveShadows;
                mr.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            }
            barrel=parts[1];pivot=model[1].Pivot;
            foreach(var f in root.GetComponentsInChildren<Assets.Code.WalkerIK.WalkerIKFootHandler>(true))
                AttachFoot(f);
            if(puppet.IKEventHandler?.FootHandlers!=null)
                foreach(var f in puppet.IKEventHandler.FootHandlers)
                    AttachFoot(f);
            Plugin.Msg.LogInfo($"Mek Gunz assembled on {owner}, muzzle={socket!=null}, renderers={stock.Length}, footprint copies={stepConfigs.Count}/{feet.Count}.");
        }catch{Dispose();throw;}
    }
    void Select(){
        var quality=GraphicsProfile.Read();
        var c=Camera.main;int next=quality.Finest;
        if(c!=null){
            float h=c.orthographic?c.orthographicSize*2:2*Vector3.Distance(root.position,c.transform.position)*MathF.Tan(c.fieldOfView*.00872664626f);
            next=Math.Max(next,h>55?2:h>27?1:0);
        }
        if(level==next)return;
        level=next;
        for(int i=0;i<6;i++){
            var part=Garage.Level(next)[i];
            filters[i].sharedMesh=part.Mesh;renderers[i].sharedMaterials=part.Paint;
            renderers[i].shadowCastingMode=quality.Shadows&&next<2?stock[0].shadowCastingMode:UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
    void Restore(){
        if(body!=null)body.SetActive(false);
        for(int i=0;i<stock.Length;i++)if(stock[i]!=null)stock[i].forceRenderingOff=suppressed[i];
        if(socket!=null){socket.localPosition=home;socket.localRotation=rotation;}
        shown=false;
    }
    internal bool Frame(){
        if(root==null || body==null || puppet.Model==null || puppet.Model.transform!=root ||
           puppet.UnitEntityId!=owner || puppet.Identifier!=Factory.Vehicle)return false;
        var entities=PuppetFactory.Instance?.EntityService;
        if(!puppet.IsVisible || !root.gameObject.activeInHierarchy || entities==null ||
            !entities.IsVisibleInFogOfWar(owner,out bool hidden)||hidden){
            if(shown)Restore();
            return true;
        }
        if(!shown||--countdown<=0){
            countdown=20;Select();
            if(channel==null && puppet._weapons?._visualWeapons!=null){
                foreach(var e in puppet._weapons._visualWeapons){
                    channel=e.Value?.TryCast<RangedVisualPuppetWeapon>();
                    if(channel!=null)break;
                }
            }
        }
        if(!shown){
            for(int i=0;i<stock.Length;i++)if(stock[i]!=null){
                suppressed[i]=stock[i].forceRenderingOff;stock[i].forceRenderingOff=true;
            }
            last=root.position;forward=root.forward;
            shown=true;body.SetActive(true);
        }
        // Wheel rotation is based on travel along the wheel, including the two sides of a turn.
        var ahead=root.forward;var pos=root.position;
        float dist=Vector3.Dot(pos-last,ahead),delta=Vector3.SignedAngle(forward,ahead,root.up)*.017453293f;
        last=pos;forward=ahead;
        if(Math.Abs(dist)<4 && (Math.Abs(dist)>.0001f||Math.Abs(delta)>.0001f)){
            for(int i=2;i<6;i++){
                var t=parts[i];var hub=t.localPosition;
                turn[i]=(turn[i]+(dist-hub.x*delta)*57.29578f/hub.y)%360;
                t.localRotation=Quaternion.Euler(turn[i],0,0);
            }
        }
        float dt=Math.Min(Time.deltaTime,.08f),ay=0,ax=0;
        if(channel!=null){
            bool fire=(channel._visualState&VisualWeaponState.Shooting)!=0;
            if(fire&&!shooting)kick=.103f;
            shooting=fire;
            var target=channel.AttackTarget??channel.AimTarget;
            if(target!=null){
                var vec=root.InverseTransformPoint(target.RangedHitPosition)-pivot;
                if(vec.z>.1f){
                    ay=Math.Clamp(MathF.Atan2(vec.x,vec.z)*57.29578f,-12,12);
                    ax=Math.Clamp(-MathF.Atan2(vec.y,MathF.Sqrt(vec.x*vec.x+vec.z*vec.z))*57.29578f,-10,5);
                }
            }
        }
        yaw=Mathf.MoveTowards(yaw,ay,dt*70);elevation=Mathf.MoveTowards(elevation,ax,dt*55);
        var rot=Quaternion.Euler(elevation,yaw,0);
        barrel.localRotation=rot;barrel.localPosition=pivot-rot*Vector3.forward*kick;
        if(socket!=null){
            socket.position=barrel.TransformPoint(new Vector3(0,.459f,4.047f));
            socket.rotation=barrel.rotation;
        }
        kick=Mathf.MoveTowards(kick,0,dt*.47f);
        return true;
    }
    public void Dispose(){
        foreach(var f in feet)Dust.handlers.Remove(f);
        feet.Clear();
        try { if(shown)Restore(); }
        catch(Exception ex){Plugin.Msg.LogWarning("Cart renderer restore: "+ex.Message);}
        foreach(var item in stepConfigs){
            try {
                if(item.foot!=null && item.foot.Config==item.copy)item.foot.Config=item.original;
                if(item.copy!=null)U.Destroy(item.copy);
            }catch(Exception ex){Plugin.Msg.LogWarning("Cart foot restore: "+ex.Message);}
        }
        stepConfigs.Clear();
        if(body!=null)U.Destroy(body);
    }
}
static class Fleet
{
    static readonly Dictionary<IntPtr,Cart> carts=new();
    static readonly List<IntPtr> old=new();
    static readonly ConcurrentQueue<(IntPtr id,VehicleVisualPuppet puppet)> queue=new();
    static int scan;
    internal static void Add(VehicleVisualPuppet p,bool spawn)=>queue.Enqueue((p.Pointer,spawn?p:null));
    internal static void Update(VehicleSystem system){
        if(--scan<=0 && queue.IsEmpty){
            scan=90;
            foreach(var pair in system._puppetsByEntityId){
                var p=pair.Value;
                if(p!=null && p.Identifier==Factory.Vehicle && !carts.ContainsKey(p.Pointer) && p.Model!=null)Add(p,true);
            }
        }
        while(queue.TryDequeue(out var item)){
            if(carts.Remove(item.id,out var previous))previous.Dispose();
            var p=item.puppet;
            if(p==null||p.Identifier!=Factory.Vehicle||p.Model==null)continue;
            Garage.Load();carts[p.Pointer]=new Cart(p);
        }
        old.Clear();
        foreach(var pair in carts){
            try{if(pair.Value.Frame())continue;}
            catch(Exception e){Plugin.Msg.LogError("Pose: "+e);}
            pair.Value.Dispose();old.Add(pair.Key);
        }
        foreach(var id in old)carts.Remove(id);
    }
    internal static void Clear(){
        scan=0;queue.Clear();foreach(var p in carts.Values)p.Dispose();
        carts.Clear();Dust.handlers.Clear();Garage.Free();
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class Spawn{
    static void Postfix(VehicleVisualPuppet __result){
        if(Factory.Active && __result!=null && __result.Identifier==Factory.Vehicle)Fleet.Add(__result,true);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.Reset))]
static class Recycle{
    static void Prefix(VehicleVisualPuppet __instance){
        if(Factory.Active && __instance.Identifier==Factory.Vehicle)Fleet.Add(__instance,false);
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.Interpolate))]
static class Interpolate{
    static void Postfix(VehicleSystem __instance){
        if(!Factory.Active)return;
        try{Fleet.Update(__instance);}catch(Exception e){Plugin.Msg.LogWarning(e);}
    }
}
[HarmonyPatch(typeof(Assets.Code.WalkerIK.WalkerIKFootHandler),nameof(Assets.Code.WalkerIK.WalkerIKFootHandler.PlayVFX))]
static class Dust{
    internal static readonly HashSet<IntPtr> handlers=new();
    static bool Prefix(Assets.Code.WalkerIK.WalkerIKFootHandler __instance)=>!Factory.Active||!handlers.Contains(__instance.Pointer);
}
