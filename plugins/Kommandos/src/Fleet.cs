using Assets.Code.Gameplay;
using Assets.Code.Gameplay.CombatDirector;
using Assets.Code.Gameplay.Puppet;
using Code.Gameplay.Weapons;
using KingArt.Entities;
using KingArt.Application;
using KingArt.VisualEffects;
using Attack=KingArt.BattleLib.Systems.Attack;
using PuppetState=Assets.Code.Gameplay.Puppet.State;

namespace Kommandos;

// Only touch the puppet of our own model, never its shared prefab or another
// unit using the same prefab. Both puppet pools can recycle a root in one frame.
[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
static class Fleet
{
    static readonly Dictionary<IntPtr,Ork> actors=new();
    static readonly List<IntPtr> stale=new();
    static int delay;
    static bool unavailable;
    static void Postfix(RunAndGunSystem __instance)
    {
        if(!Factory.Active||unavailable)return;
        try
        {
            if(actors.Count>0&&!Garage.Valid)Clear();
            if(--delay<=0)
            {
                delay=25;
                foreach(var pair in __instance._entityIdToVisualPuppet)
                {
                    var p=pair.Value;
                    if(p==null||actors.ContainsKey(p.Pointer)||p.Config?.Identifier!=Boy||p._model==null)continue;
                    if(!Bind(p._model.transform,p,null))delay=1;
                }
            }
            stale.Clear();
            foreach(var pair in actors)if(!pair.Value.Frame())stale.Add(pair.Key);
            foreach(var id in stale)Release(id);
        }
        catch(Exception e){Failed(e);}
    }
    static bool Bind(Transform root,RunAndGunVisualPuppet p,SyncPuppet sync)
    {
        if(root==null)return false;
        var driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(driver==null)return false;
        IntPtr old=IntPtr.Zero;
        foreach(var pair in actors)if(pair.Value.Root==root){old=pair.Key;break;}
        if(old!=IntPtr.Zero)Release(old);
        Garage.Load();
        actors.Add(p?.Pointer??sync.Pointer,new Ork(p,root,driver,sync));
        return true;
    }
    static void Failed(Exception ex)
    {
        Msg.LogError("Kommando visual error: "+ex);
        Clear();unavailable=true;
    }
    static void Release(IntPtr id)
    {
        if(actors.Remove(id,out var actor))actor.Dispose();
    }
    internal static void Clear()
    {
        delay=0;unavailable=false;
        foreach(var a in actors.Values)a.Dispose();
        actors.Clear();stale.Clear();Garage.Free();
    }
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.UpdateFrame))]
    static class Duel
    {
        static void Postfix(SyncPuppet __instance)
        {
            if(!Factory.Active||unavailable||actors.ContainsKey(__instance.Pointer))return;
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
            if(Factory.Active&&__instance.Config?.Identifier==Boy)delay=0;
        }
    }
}

sealed class Ork:IDisposable
{
    readonly RunAndGunVisualPuppet p;
    readonly SyncPuppet duel;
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

    internal Ork(RunAndGunVisualPuppet puppet,Transform model,SkinnedMeshRenderer driver,SyncPuppet sync)
    {
        p=puppet;duel=sync;Root=model;
        entity=p?.EntityId??duel.EntityId;owner=p?.UnitEntityId??duel.UnitEntityId;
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
            Info($"Bound {entity} owner={owner} duel={sync!=null} scale={Root.lossyScale} muzzle={muzzle!=null} materials={skin.sharedMaterials.Length}");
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
    internal bool Frame()
    {
        if(Root==null||body==null||skin==null||revision!=Garage.Revision)return false;
        if(duel!=null)
        {
            if(duel._model==null||duel._model.transform!=Root||duel.EntityId!=entity||duel.IsDeadAndDown||
                duel.PuppetConfig?.Identifier!=Boy)return false;
        }
        else if(p._model==null||p._model.transform!=Root||p.EntityId!=entity||p.Config?.Identifier!=Boy)return false;
        var service=PuppetFactory.Instance?.EntityService;
        if(!(p?.IsVisible??duel.IsVisible)||!Root.gameObject.activeInHierarchy||service==null||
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
        motion.Animate(bones,dt,distance,retreat,aiming,firing,melee,concealed,state==PuppetState.Shoving);
        if(muzzle!=null)
        {
            var barrel=bones[62];
            muzzle.SetPositionAndRotation(barrel.TransformPoint(Garage.Muzzle),barrel.rotation);
        }
        return true;
    }
}
