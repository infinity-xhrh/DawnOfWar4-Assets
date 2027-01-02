using Assets.Code.Gameplay;
using Assets.Code.Gameplay.CombatDirector;
using Assets.Code.Gameplay.Construction;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.StructureTransit;
using Code.Gameplay.Weapons;
using KingArt.Entities;
using KingArt.Application;
using ReactionType=KingArt.BattleLib.Systems.ReactionType;
using Attack=KingArt.BattleLib.Systems.Attack;
using PuppetState=Assets.Code.Gameplay.Puppet.State;

namespace PlagueMarines;

// Only touch the puppet of our own model, never its shared prefab or another
// unit using the same prefab. Each puppet pool can recycle a root in one frame.
[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
static class Fleet
{
    static readonly Dictionary<IntPtr,Marine> actors=new();
    static readonly List<IntPtr> stale=new();
    readonly record struct Spot(int Owner,int Layer,uint Mask,Vector3 Point,int Frame);
    static readonly Dictionary<int,Spot> visible=new();
    static readonly List<int> outdated=new();
    static readonly List<Spores> clouds=new();
    static readonly UnitStreaming.Infantry waiting=new(Own,actors.ContainsKey);
    internal static void Remember(int id,int owner,int layer,uint mask,Vector3 point)
        =>visible[id]=new Spot(owner,layer,mask,point,Time.frameCount);
    // A synced puppet can be returned to the pool before the next rendered
    // frame. Use only this client's recently visible poses and apply fog again.
    static void Effects()
    {
        var service=PuppetFactory.Instance?.EntityService;
        bool Seen(int owner)=>service!=null&&service.IsVisibleInFogOfWar(owner,out bool fog)&&!fog;
        int now=Time.frameCount;
        if(visible.Count>0&&(now&15)==0){
            outdated.Clear();
            foreach(var row in visible)if(now-row.Value.Frame>6)outdated.Add(row.Key);
            foreach(int key in outdated)visible.Remove(key);
        }
        while(Simulation.NextNotice(out var entity)){
            if(!visible.Remove(entity,out var spot)||now-spot.Frame>6||!Seen(spot.Owner))continue;
            try{
                clouds.Add(new Spores(spot.Layer,spot.Mask,entity,spot.Owner,spot.Point));
            }catch(Exception ex){Msg.LogWarning(ex);}
        }
        for(int i=clouds.Count-1;i>=0;i--){
            var c=clouds[i];
            try{if(Seen(c.Owner)&&c.Update())continue;}
            catch(Exception ex){Msg.LogWarning(ex);}
            c.Dispose();clouds.RemoveAt(i);
        }
    }
    static bool unavailable;
    static void Postfix(RunAndGunSystem __instance)
    {
        if(!Factory.Active)return;
        if(unavailable){
            // The simulation still emits cosmetic notifications when art has failed.
            while(Simulation.NextNotice(out _)){}
            return;
        }
        try
        {
            if(Garage.Art.Purged())Clear();
            if(!Garage.Pump()){Effects();if(Garage.Art.Failed){waiting.Clear();unavailable=true;}return;}
            waiting.Update(__instance,p=>Bind(p._model.transform,p,null));
            stale.Clear();
            foreach(var pair in actors)if(!pair.Value.Frame())stale.Add(pair.Key);
            foreach(var id in stale)Release(id);
            Effects();
        }
        catch(Exception e){Failed(e);}
    }
    static bool Bind(Transform root,RunAndGunVisualPuppet p,SyncPuppet sync,
                     TransitVisualPuppetModel transit=null,ConstructorVisualPuppet builder=null,ReactionVisualPuppet reaction=null)
    {
        if(!Garage.Art.Ready||root==null)return false;
        var driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(driver==null)return false;
        if(!Garage.Art.TryBind())return false;
        IntPtr old=IntPtr.Zero;
        foreach(var pair in actors)if(pair.Value.Root==root){old=pair.Key;break;}
        if(old!=IntPtr.Zero)Release(old);
        var key=p?.Pointer??sync?.Pointer??transit?.Pointer??builder?.Pointer??reaction.Pointer;
        var actor=Garage.Art.Bind(()=>new Marine(p,root,driver,sync,transit,builder,reaction));
        actors.Add(key,actor);
        if(!actor.Frame())Release(key);
        return true;
    }
    static void Failed(Exception ex)
    {
        Msg.LogError("Guard visual error: "+ex);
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
        foreach(var cloud in clouds)cloud.Dispose();
        visible.Clear();outdated.Clear();clouds.Clear();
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
                if(__instance._model==null||!Own(__instance.PuppetConfig?.Identifier)||__instance.IsDeadAndDown)return;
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
    static bool IsGuard(int owner)
    {
        var service=PuppetFactory.Instance?.EntityService;
        return service!=null && service.TryGetEntityInfo(owner,out _,out _,out string unit) && unit==UnitKey;
    }
    [HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.UpdateFrame))]
    static class Fall
    {
        static void Postfix(ReactionVisualPuppet __instance)
        {
            if(!Factory.Active||unavailable||!Garage.Art.Ready||actors.ContainsKey(__instance.Pointer))return;
            try{
                if(__instance._model==null||!Own(__instance.Config?.Identifier??__instance.SharedState.ModelIdentifier))return;
                Bind(__instance._model.transform,null,null,reaction:__instance);
            }catch(Exception e){Failed(e);}
        }
    }
    [HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.ResetVisualPuppet))]
    static class ResetReaction
    {
        static void Prefix(ReactionVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    [HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.Destroy))]
    static class EndReaction
    {
        static void Prefix(ReactionVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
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
                if(!IsGuard(__instance.UnitEntityId))return;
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
                if(model==null || !__instance.IsVisible || !Own(model.EntityInfo?.Identifier) ||
                   !IsGuard(__instance.UnitEntityId))return;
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
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ResetVisualPuppet))]
    static class Reset
    {
        static void Prefix(RunAndGunVisualPuppet __instance){if(Factory.Active)Release(__instance.Pointer);}
    }
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ReloadVisualPuppet))]
    static class ChaosVisualReload {
        static void Prefix(RunAndGunVisualPuppet __instance){
            if(Factory.Active&&Own(__instance.Config?.Identifier)){Release(__instance.Pointer);}
        }
        static void Postfix(RunAndGunVisualPuppet __instance){
            if(Factory.Active){if(!unavailable)waiting.Add(__instance);}
        }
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

sealed class Marine:IDisposable
{
    readonly RunAndGunVisualPuppet p;
    readonly SyncPuppet duel;
    readonly TransitVisualPuppetModel transit;
    readonly ConstructorVisualPuppet builder;
    readonly ReactionVisualPuppet reaction;
    readonly int weaponIndex,variant;
    internal readonly Transform Root;
    readonly Transform body,muzzle;
    readonly int entity,owner,revision;
    readonly Transform[] bones=new Transform[RelicRig.Count];
    readonly ChaosPortraits.BodyVisibility veil=new();
    readonly SkinnedMeshRenderer skin;
    readonly Vector3 muzzlePos;
    readonly Quaternion muzzleRot;
    readonly Motion motion;
    Vector3 previous;
    bool shown;

    readonly int layer;
    readonly uint mask;

    internal Marine(RunAndGunVisualPuppet puppet,Transform model,SkinnedMeshRenderer driver,SyncPuppet sync,
                 TransitVisualPuppetModel arrival,ConstructorVisualPuppet worker,ReactionVisualPuppet fall)
    {
        p=puppet;duel=sync;transit=arrival;builder=worker;reaction=fall;Root=model;
        entity=p?.EntityId??duel?.EntityId??arrival?.EntityId??worker?.EntityId??fall.EntityId;
        owner=p?.UnitEntityId??duel?.UnitEntityId??arrival?.UnitEntityId??worker?.UnitEntityId??fall.UnitEntityId;
        foreach(var t in Root.GetComponentsInChildren<Transform>(true))
        {
            if(t.name!="eff_shoota")continue;
            muzzle=t;muzzlePos=t.localPosition;muzzleRot=t.localRotation;break;
        }
        revision=Garage.Revision;
        layer=driver.gameObject.layer;mask=driver.renderingLayerMask;
        string key=p?.Config?.Identifier??duel?.PuppetConfig?.Identifier??builder?._model?.EntityInfo?.Identifier??
            fall?.Config?.Identifier??arrival?._modelData?.Identifier;
        if(!Own(key)){
            var service=PuppetFactory.Instance?.EntityService;
            if(service!=null&&service.TryGetEntityInfo(entity,out _,out _,out string member)&&Own(member))key=member;
        }
        int offset=(entity-owner-1)&0x7fffffff;
        weaponIndex=key==Gunner||!Own(key)&&offset==3?1:0;
        variant=weaponIndex==1?5:offset%3;
        motion=new Motion(Garage.Rig,entity,weaponIndex);
        body=new GameObject("Plague Marine | II HKX"){layer=driver.gameObject.layer}.transform;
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
            skin.sharedMesh=Garage.Meshes[variant];skin.bones=bones;skin.rootBone=body;skin.skinnedMotionVectors=true;
            skin.localBounds=new Bounds(new Vector3(0,1.65f,.35f),new Vector3(8,7,9));
            skin.sharedMaterial=Garage.Finish;skin.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
            skin.shadowCastingMode=driver.shadowCastingMode;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
        }
        catch{Dispose();throw;}
    }

    void Hide()
    {
        if(body!=null)body.gameObject.SetActive(false);
        veil.Restore();
        if(muzzle!=null)muzzle.SetLocalPositionAndRotation(muzzlePos,muzzleRot);
        shown=false;
    }
    public void Dispose()
    {
        if(shown)Hide();
        if(body!=null)U.Destroy(body.gameObject);
    }
    internal bool Frame()
    {
        if(Root==null||body==null||skin==null||revision!=Garage.Revision)return false;
        if(reaction!=null)
        {
            if(reaction._model==null||reaction._model.transform!=Root||reaction.EntityId!=entity||
               !Own(reaction.Config?.Identifier??reaction.SharedState.ModelIdentifier))return false;
        }
        else if(builder!=null)
        {
            if(builder._model==null || builder._model.transform!=Root || builder.EntityId!=entity ||
               builder.UnitEntityId!=owner || !Own(builder._model.EntityInfo?.Identifier))return false;
        }
        else if(transit!=null)
        {
            if(transit._model==null || transit._model.transform!=Root || transit.EntityId!=entity ||
               transit.UnitEntityId!=owner || !transit.IsSpawnedVisually)return false;
        }
        else if(duel!=null)
        {
            if(duel._model==null||duel._model.transform!=Root||duel.EntityId!=entity||duel.IsDeadAndDown||
                !Own(duel.PuppetConfig?.Identifier))return false;
        }
        else if(p._model==null||p._model.transform!=Root||p.EntityId!=entity||!Own(p.Config?.Identifier))return false;
        var service=PuppetFactory.Instance?.EntityService;
        bool visible=p?.IsVisible??duel?.IsVisible??builder?.IsVisible??reaction?.IsVisible??(transit.IsVisible&&!transit._isInFogOfWar);
        if(!visible||!Root.gameObject.activeInHierarchy||service==null||
           reaction==null&&(!service.IsVisibleInFogOfWar(owner,out bool fog)||fog))
        {
            if(shown)Hide();
            return true;
        }
        if(!shown){shown=true;previous=Root.position;body.gameObject.SetActive(true);}
        veil.Maintain(Root,body);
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
        motion.Animate(bones,dt,distance,retreat,aiming,firing,melee,assisting,
                       reaction?.SharedState.Type==ReactionType.Killed,reaction?.SharedState.Type==ReactionType.Knockdown);
        Fleet.Remember(entity,owner,layer,mask,previous);
        if(muzzle!=null)
        {
            var barrel=bones[RelicRig.Socket];
            // marker_muzzle is oriented along the second column of II's MRKS transform.
            var axis=weaponIndex==0?new Vector3(.997f,0,-.076f):new Vector3(.983f,.019f,-.183f);
            muzzle.SetPositionAndRotation(barrel.TransformPoint(Garage.Muzzle[weaponIndex]),
                                          Quaternion.LookRotation(barrel.TransformDirection(axis),barrel.up));
        }
        return true;
    }
}
