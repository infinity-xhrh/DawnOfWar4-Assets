using Assets.Code.Gameplay;
using Assets.Code.Gameplay.CombatDirector;
using Assets.Code.Gameplay.Construction;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.StructureTransit;
using Code.Gameplay.Weapons;
using KingArt.Entities;
using KingArt.Application;
using KingArt.VisualEffects;
using Attack=KingArt.BattleLib.Systems.Attack;
using PuppetState=Assets.Code.Gameplay.Puppet.State;

namespace Kommandos;

// Only touch the puppet of our own model, never its shared prefab or another
// unit using the same prefab. Each puppet pool can recycle a root in one frame.
[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
static class Fleet
{
    static readonly Dictionary<IntPtr,Ork> actors=new();
    static readonly List<IntPtr> stale=new();
    static readonly UnitStreaming.Infantry waiting=new(id=>id==Boy,actors.ContainsKey);
    static bool unavailable;
    static void Postfix(RunAndGunSystem __instance)
    {
        if(!Factory.Active||unavailable)return;
        try
        {
            if(Garage.Art.Purged())Clear();
            if(!Garage.Pump()){if(Garage.Art.Failed){waiting.Clear();unavailable=true;}return;}
            waiting.Update(__instance,p=>Bind(p._model.transform,p,null));
            stale.Clear();
            foreach(var pair in actors)if(!pair.Value.Frame())stale.Add(pair.Key);
            foreach(var id in stale)Release(id);
        }
        catch(Exception e){Failed(e);}
    }
    static bool Bind(Transform root,RunAndGunVisualPuppet p,SyncPuppet sync,
                     TransitVisualPuppetModel transit=null,ConstructorVisualPuppet builder=null)
    {
        if(!Garage.Art.Ready||root==null)return false;
        var driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(driver==null)return false;
        if(!Garage.Art.TryBind())return false;
        IntPtr old=IntPtr.Zero;
        foreach(var pair in actors)if(pair.Value.Root==root){old=pair.Key;break;}
        if(old!=IntPtr.Zero)Release(old);
        var key=p?.Pointer??sync?.Pointer??transit?.Pointer??builder.Pointer;
        actors.Add(key,Garage.Art.Bind(()=>new Ork(p,root,driver,sync,transit,builder)));
        return true;
    }
    static void Failed(Exception ex)
    {
        Msg.LogError("Kommando visual error: "+ex);
        Clear();unavailable=true;
    }
    static void Release(IntPtr id)
    {
        waiting.Remove(id);
        if(actors.Remove(id,out var actor))actor.Dispose();
    }
    internal static void Clear()
    {
        waiting.Clear();unavailable=false;
        foreach(var a in actors.Values)a.Dispose();
        actors.Clear();stale.Clear();Garage.Free();
    }
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.UpdateFrame))]
    static class Duel
    {
        static void Postfix(SyncPuppet __instance)
        {
            if(!Factory.Active||unavailable||!Garage.Art.Ready||actors.ContainsKey(__instance.Pointer))return;
            try
            {
                if(__instance._model==null||__instance.PuppetConfig?.Identifier!=Boy||__instance.IsDeadAndDown)return;
                Bind(__instance._model.transform,null,__instance);
            }
            catch(Exception e){Failed(e);}
        }
    }
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.Destroy))]
    static class EndDuel
    {
        static void Prefix(SyncPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    static bool IsKommando(int owner)
    {
        var service=PuppetFactory.Instance?.EntityService;
        return service!=null && service.TryGetEntityInfo(owner,out _,out _,out string unit) && unit==UnitKey;
    }
    // StructureTransit can use the shared exit template on the way in.
    [HarmonyPatch(typeof(TransitVisualPuppetModel),nameof(TransitVisualPuppetModel.UpdateFrame))]
    static class Transit
    {
        static void Postfix(TransitVisualPuppetModel __instance)
        {
            if(!Factory.Active || unavailable || !Garage.Art.Ready || actors.ContainsKey(__instance.Pointer))return;
            try
            {
                if(__instance._model==null || !__instance.IsVisible || !__instance.IsSpawnedVisually)return;
                if(!IsKommando(__instance.UnitEntityId))return;
                Bind(__instance._model.transform,null,null,__instance);
            }
            catch(Exception e){Failed(e);}
        }
    }
    [HarmonyPatch(typeof(TransitVisualPuppetModel),nameof(TransitVisualPuppetModel.HideInternal))]
    static class HideTransit
    {
        static void Prefix(TransitVisualPuppetModel __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    [HarmonyPatch(typeof(TransitVisualPuppetModel),nameof(TransitVisualPuppetModel.Destroy))]
    static class EndTransit
    {
        static void Prefix(TransitVisualPuppetModel __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    // One member can help an Ork building while the rest stay in RunAndGun.
    // The game assigns a new display object to that same member for the job.
    [HarmonyPatch(typeof(ConstructorVisualPuppet),nameof(ConstructorVisualPuppet.UpdateFrame))]
    static class Construction
    {
        static void Postfix(ConstructorVisualPuppet __instance)
        {
            if(!Factory.Active || unavailable || !Garage.Art.Ready || actors.ContainsKey(__instance.Pointer))return;
            try
            {
                var model=__instance._model;
                if(model==null || !__instance.IsVisible || model.EntityInfo?.Identifier!=Boy ||
                   !IsKommando(__instance.UnitEntityId))return;
                Bind(model.transform,null,null,builder:__instance);
            }
            catch(Exception e){Failed(e);}
        }
    }
    [HarmonyPatch(typeof(ConstructorVisualPuppet),nameof(ConstructorVisualPuppet.ResetVisualPuppet))]
    static class ResetBuilder
    {
        static void Prefix(ConstructorVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    [HarmonyPatch(typeof(ConstructorVisualPuppet),nameof(ConstructorVisualPuppet.Destroy))]
    static class EndWork
    {
        static void Prefix(ConstructorVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
#if DEBUG
    internal static void Inspect(int squad,int phase)
    {
        foreach(var a in actors.Values)a.Inspect(squad,phase);
    }
#endif
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ResetVisualPuppet))]
    static class Reset
    {
        static void Prefix(RunAndGunVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.SetupVisualPuppet))]
    static class Spawn
    {
        static void Postfix(RunAndGunVisualPuppet __instance)
        {
            if(Factory.Active&&!unavailable)waiting.Add(__instance);
        }
    }
}

sealed class Ork:IDisposable
{
    readonly RunAndGunVisualPuppet p;
    readonly SyncPuppet duel;
    readonly TransitVisualPuppetModel transit;
    readonly ConstructorVisualPuppet builder;
    internal readonly Transform Root;
    readonly Transform body,muzzle;
    readonly int entity,owner,revision;
    readonly Transform[] bones=new Transform[RelicRig.Count];
    readonly Dictionary<IntPtr,(Renderer item,bool off)> hidden=new();
    readonly SkinnedMeshRenderer skin;
    readonly Vector3 muzzlePos;
    readonly Quaternion muzzleRot;
    readonly Motion motion;
    Vector3 previous;
    bool shown,concealed;
    int check;

    internal Ork(RunAndGunVisualPuppet puppet,Transform model,SkinnedMeshRenderer driver,SyncPuppet sync,
                 TransitVisualPuppetModel arrival,ConstructorVisualPuppet worker)
    {
        p=puppet;duel=sync;transit=arrival;builder=worker;Root=model;
        entity=p?.EntityId??duel?.EntityId??arrival?.EntityId??worker.EntityId;
        owner=p?.UnitEntityId??duel?.UnitEntityId??arrival?.UnitEntityId??worker.UnitEntityId;
        foreach(var t in Root.GetComponentsInChildren<Transform>(true))
        {
            if(t.name!="eff_shoota")continue;
            muzzle=t;muzzlePos=t.localPosition;muzzleRot=t.localRotation;break;
        }
        revision=Garage.Revision;
        motion=new Motion(Garage.Rig,entity);
        body=new GameObject("Kommando | RHKA"){layer=driver.gameObject.layer}.transform;
        body.gameObject.SetActive(false);
        body.SetParent(Root,false);
        body.localScale=Vector3.one*Motion.ModelScale;
        try
        {
            for(int j=0;j<bones.Length;j++)
            {
                int parent=Garage.Rig.Parents[j];
                bones[j]=new GameObject(Garage.Rig.Names[j]).transform;
                bones[j].SetParent(parent<0?body:bones[parent],false);
            }
            skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=Garage.Mesh;skin.bones=bones;skin.rootBone=body;skin.skinnedMotionVectors=true;
            skin.localBounds=new Bounds(new Vector3(0,1.65f,.35f),new Vector3(8,7,9));
            skin.sharedMaterials=Garage.Finish;skin.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
            skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
#if DEBUG
            Info($"Bound {entity} owner={owner} duel={sync!=null} transit={transit!=null} builder={builder!=null} scale={Root.lossyScale} muzzle={muzzle!=null} materials={skin.sharedMaterials.Length}");
#endif
        }
        catch{Dispose();throw;}
    }

    void Mask()
    {
        foreach(var r in Root.GetComponentsInChildren<Renderer>(true))
        {
            if(r==null || r.Pointer==skin.Pointer ||
                r.TryCast<SkinnedMeshRenderer>()==null&&r.TryCast<MeshRenderer>()==null)continue;
            hidden.TryAdd(r.Pointer,(r,r.forceRenderingOff));
            r.forceRenderingOff=true;
        }
    }
    void Hide()
    {
        if(body!=null)body.gameObject.SetActive(false);
        foreach(var pair in hidden.Values)if(pair.item!=null)pair.item.forceRenderingOff=pair.off;
        hidden.Clear();
        if(muzzle!=null)muzzle.SetLocalPositionAndRotation(muzzlePos,muzzleRot);
        shown=false;
    }
    public void Dispose()
    {
        if(shown)Hide();
        if(body!=null)U.Destroy(body.gameObject);
    }
#if DEBUG
    internal void Inspect(int squad,int phase)
    {
        if(owner!=squad || body==null || skin==null)return;
        int exposed=hidden.Values.Count(x=>x.item!=null && x.item.enabled && x.item.gameObject.activeInHierarchy && !x.item.forceRenderingOff);
        Info($"VISUAL phase={phase} member={entity} owner={owner} transit={transit!=null} builder={builder?._sharedState.CurrentState} shown={shown} body={body.gameObject.activeInHierarchy} enabled={skin.enabled && !skin.forceRenderingOff} drawn={skin.isVisible} exposed={exposed} position={Root.position}");
    }
#endif
    internal bool Frame()
    {
        if(Root==null||body==null||skin==null||revision!=Garage.Revision)return false;
        if(builder!=null)
        {
            if(builder._model==null || builder._model.transform!=Root || builder.EntityId!=entity ||
               builder.UnitEntityId!=owner || builder._model.EntityInfo?.Identifier!=Boy)return false;
        }
        else if(transit!=null)
        {
            if(transit._model==null || transit._model.transform!=Root || transit.EntityId!=entity ||
               transit.UnitEntityId!=owner || !transit.IsSpawnedVisually)return false;
        }
        else if(duel!=null)
        {
            if(duel._model==null||duel._model.transform!=Root||duel.EntityId!=entity||duel.IsDeadAndDown||
                duel.PuppetConfig?.Identifier!=Boy)return false;
        }
        else if(p._model==null||p._model.transform!=Root||p.EntityId!=entity||p.Config?.Identifier!=Boy)return false;
        var service=PuppetFactory.Instance?.EntityService;
        bool visible=p?.IsVisible??duel?.IsVisible??builder?.IsVisible??(transit.IsVisible&&!transit._isInFogOfWar);
        if(!visible||!Root.gameObject.activeInHierarchy||service==null||
           !service.IsVisibleInFogOfWar(owner,out bool fog)||fog)
        {
            if(shown)Hide();
            return true;
        }
        if(!shown){shown=true;check=0;previous=Root.position;body.gameObject.SetActive(true);}
        if(--check<=0)
        {
            check=16;
            Mask();
            concealed=ServiceLocator.GetService<VisualEffectSystem>()?.IsStealthActive(owner)==true;
        }
        float dt=Math.Clamp(Time.deltaTime,0,.075f);
        var movement=Root.position-previous;previous=Root.position;movement.y=0;
        float distance=movement.magnitude;
        if(distance>1.6f||dt<=0)distance=0;
        var weapon=p?._weaponContainer?._visualPuppetWeapon;
        var ranged=weapon?.TryCast<RangedVisualPuppetWeapon>();
        var state=p?.SharedState.State;
        var attack=p?.SharedState.Attack;
        bool retreat=state is PuppetState.Retreating or PuppetState.ForcedRetreating;
        bool firing=attack is Attack.Ranged or Attack.RangedMiss ||
                    ranged!=null&&(ranged._visualState&VisualWeaponState.Shooting)!=0;
        bool melee=duel!=null||attack is Attack.MeleeLeft or Attack.MeleeRight||
                   weapon?.TryCast<MeleeVisualPuppetWeapon>()!=null&&weapon.AttackTarget!=null;
        bool aiming=p?.IsAiming==true||ranged?.AttackTarget!=null;
        bool assisting=builder?._sharedState.CurrentState==ConstructorState.Constructing;
        motion.Animate(bones,dt,distance,retreat,aiming,firing,melee,concealed,state==PuppetState.Shoving,assisting);
        if(muzzle!=null)
        {
            var barrel=bones[62];
            muzzle.SetPositionAndRotation(barrel.TransformPoint(Garage.Muzzle),barrel.rotation);
        }
        return true;
    }
}
