using Assets.Code.Gameplay;
using Assets.Code.Gameplay.Vehicles;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.CombatDirector;
using Code.Gameplay.Weapons;
using KingArt.Entities;
using Attack=KingArt.BattleLib.Systems.Attack;
using Reaction=KingArt.BattleLib.Systems.ReactionType;
using Stance=Assets.Code.Gameplay.Puppet.State;
namespace NurgleReserve;

// References and pointer keys here belong exclusively to Unity's local presentation pool.
internal sealed class SourceView {
    internal readonly int Owner,Member,Epoch;
    internal readonly string Key;
    internal readonly IntPtr Pointer;
    readonly VehicleVisualPuppet vehicle;
    readonly RunAndGunVisualPuppet foot;
    readonly ReactionVisualPuppet reaction;
    readonly SyncPuppet duel;
    internal SourceView(Profile p,int epoch,VehicleVisualPuppet v=null,RunAndGunVisualPuppet f=null,ReactionVisualPuppet r=null,SyncPuppet s=null){
        Key=p.Key;Epoch=epoch;vehicle=v;foot=f;reaction=r;duel=s;
        Pointer=v?.Pointer??f?.Pointer??r?.Pointer??s.Pointer;
        Owner=v?.UnitEntityId??f?.UnitEntityId??r?.UnitEntityId??s.UnitEntityId;
        Member=v?.EntityId??f?.EntityId??r?.EntityId??s.EntityId;
    }
    internal bool Matches(SourceView other)=>other!=null&&other.Epoch==Epoch&&other.Owner==Owner&&other.Member==Member&&other.Key==Key;
    internal bool Chassis=>vehicle!=null;
    internal int Tries;
    internal bool Valid(){
        if(!Active||Theatre.Epoch!=Epoch)return false;
        var id=Roster.Find(Key).MemberId;
        if(vehicle!=null)return vehicle.EntityId==Member&&vehicle.UnitEntityId==Owner&&vehicle.Identifier==id;
        if(foot!=null)return foot.EntityId==Member&&foot.UnitEntityId==Owner&&foot.Config?.Identifier==id;
        if(duel!=null)return !duel.IsDeadAndDown&&duel.EntityId==Member&&duel.UnitEntityId==Owner&&duel.PuppetConfig?.Identifier==id;
        return reaction!=null&&reaction.EntityId==Member&&reaction.UnitEntityId==Owner&&(reaction.Config?.Identifier??reaction.SharedState.ModelIdentifier)==id;
    }
    internal Transform Root()=>vehicle!=null?vehicle.Model?.transform:foot!=null?foot._model?.transform:duel!=null?duel._model?.transform:reaction?._model?.transform;
    internal bool Dying=>vehicle!=null&&vehicle.IsEnabled==EnablingState.Dying||reaction!=null&&reaction.Type==Reaction.Killed;
    // The combat director may still own a paired animation after lethal damage.
    // Only read this on the presentation thread, never write to the battle.
    internal bool Eliminated(){
        if(!Active||Epoch!=Theatre.Epoch||!Battle.UnitSystem.TryGetUnit(Owner,out KingArt.BattleLib.Entities.Unit u))return false;
        return u.Identifier==Roster.Find(Key).UnitId&&Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth<=0;
    }
    internal bool Visible(){
        bool visible=vehicle?.IsVisible??foot?.IsVisible??duel?.IsVisible??reaction.IsVisible;
        if(!visible&&!(Plugin.C30&&vehicle!=null&&vehicle._inCoDi))return false;
        var system=PuppetFactory.Instance?.EntityService;
        return system!=null&&system.IsVisibleInFogOfWar(Owner,out bool fog)&&!fog;
    }
    internal Cue Action(){
        if(Dying)return Cue.Death;
        if(duel!=null||Plugin.C30&&vehicle!=null&&vehicle._inCoDi)return Cue.Duel;
        if(reaction!=null)return Cue.Guard;
        if(foot!=null){
            var state=foot.SharedState;
            if(state.IsAttacking||state.Attack is Attack.MeleeLeft or Attack.MeleeRight||
                foot._weaponContainer?._visualPuppetWeapon?.TryCast<MeleeVisualPuppetWeapon>()?.AttackTarget!=null)return Cue.Melee;
            if(state.State==Stance.Charging)return Cue.Charge;
            return state.State is Stance.Retreating or Stance.ForcedRetreating?Cue.Run:Cue.Rest;
        }
        if(vehicle.IsEnabled==EnablingState.Disabled)return Cue.Guard;
        if(vehicle.IsCharging)return Cue.Charge;
        var list=vehicle._weapons?._visualWeapons;
        if(list==null)return Cue.Rest;
        bool aimed=false;
        foreach(var it in list){
            if(it.Value?.TryCast<MeleeVisualPuppetWeapon>() is {} claw&&(claw.AttackTarget!=null||claw.AttackStarted))return Cue.Melee;
            var shot=it.Value?.TryCast<RangedVisualPuppetWeapon>();
            if(shot!=null&&(shot._visualState&(VisualWeaponState.Shooting|VisualWeaponState.Aiming))!=0)aimed=true;
        }
        return aimed?Cue.Fire:vehicle._inCombat&&Key=="beast"?Cue.Melee:Cue.Rest;
    }
}

internal sealed class NativeMask {
    readonly Dictionary<IntPtr,(Renderer model,bool hidden)> originals=new();
    internal int Count=>originals.Count;
    internal void Apply(Transform root,string key){
        bool infantry=Roster.Find(key).Infantry;
        foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
            if(r==null||(r.TryCast<SkinnedMeshRenderer>()==null&&r.TryCast<MeshRenderer>()==null&&
                (infantry||r.TryCast<ParticleSystemRenderer>()==null)))continue;
            originals.TryAdd(r.Pointer,(r,r.forceRenderingOff));
            r.forceRenderingOff=true;
        }
    }
    internal void Restore(){
        foreach(var r in originals.Values)if(r.model!=null)r.model.forceRenderingOff=r.hidden;
        originals.Clear();
    }
}

internal sealed class Actor:IDisposable {
    internal SourceView Source {get;private set;}
    internal Body Body {get;}
    internal bool Ready=>Body.Fitted;
    internal Transform Root {get;private set;}
    readonly ChaosPortraits.BodyVisibility veil=new();
    bool shown;
    float fade=-1;
    Vector3 last,origin;
    internal bool Falling=>fade>=0;
    float yaw;

    internal Actor(SourceView src,Materials art,Transform root){
        Root=root;Source=src;
        Renderer driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(driver==null)driver=root.GetComponentInChildren<MeshRenderer>(true);
        if(driver==null)throw new InvalidOperationException("No native renderer "+src.Key);
        int variant=(src.Member&int.MaxValue)%art.Anim.Rig.Looks;
        Body=(src.Chassis?ReadyBodies.Take(art,variant,src.Member,driver):null)??new Body(art,variant,src.Member,driver);
    }
    internal bool Valid()=>Root!=null&&Body.Root!=null&&Source.Valid()&&Source.Root()==Root;
    internal bool Fit()=>Body.Fit();
    internal void Park()=>Hide();
    internal void AfterVehicleFrame(){
        if(!Valid()||Source.Dying)return;
        if(!Root.gameObject.activeInHierarchy||!Source.Visible()){
            if(shown)Hide();
            return;
        }
        if(!shown){
            last=Root.position;yaw=Root.eulerAngles.y;
            Body.Root.SetPositionAndRotation(last,Root.rotation);
            Body.Root.gameObject.SetActive(true);shown=true;
        }
        veil.Maintain(Root,Body.Root,true);
    }
    internal bool Rebind(SourceView src,Transform root){
        if(!Ready||Falling||Body.Root==null||root==null||!Source.Matches(src))return false;
        Hide();Source=src;Root=root;
        return true;
    }

    internal void Unmask()=>veil.Restore();
    void Hide(){
        Unmask();shown=false;
        if(Body.Root!=null)Body.Root.gameObject.SetActive(false);
    }
    // Only a fully visible fitting can leave a short-lived body. No simulation state or
    // native puppet is retained by the animation after the engine recycles the source.
    internal void Fall(){
        if(Falling||!shown||!Ready||Body.Root==null)return;
        fade=0;origin=Body.Root.position;
        Voices.Fallen(Source.Key,Source.Owner,origin);
    }
    internal bool Remains(){
        if(!Falling||Body.Root==null||Source.Epoch!=Theatre.Epoch||Theatre.Get(Source.Key)==null)return false;
        var dt=Math.Clamp(Time.deltaTime,0,.085f);
        Body.Apply(Body.Player.Step(dt,0,0,0,Cue.Death));
        if(Body.Player.Phase>=1)fade+=dt;
        if(fade>1.1f)return false;
        if(fade>0){
            float t=fade/1.1f;
            float h=Source.Key switch {"kugath"=>12f,"beast" or "grinder"=>7f,_=>3.3f};
            Body.Root.position=origin-Vector3.up*(t*t*h);
        }
        return true;
    }
    internal bool Frame(){
        if(Falling)return Remains();
        if(!Valid())return false;
        if(Source.Dying){Fall();return Remains();}
        if(!Ready)return !Source.Dying;
        if(!Root.gameObject.activeInHierarchy||!Source.Visible()){
            if(shown)Hide();return true;
        }
        var pos=Root.position;var rot=Root.rotation;float angle=Root.eulerAngles.y;
        if(!shown){last=pos;yaw=angle;}
        var delta=pos-last;delta.y=0;
        float dt=Math.Clamp(Time.deltaTime,0,.085f);
        float dist=dt>0&&delta.sqrMagnitude<4?delta.magnitude:0;
        float forward=dist>.0001f?Vector3.Dot(delta,Root.forward)/dist:0;
        var cue=Source.Action();
        var step=Body.Player.Step(dt,dist,forward,Mathf.DeltaAngle(yaw,angle),cue);
        Voices.Observe(Source.Key,Source.Owner,pos,cue);
        Body.Root.SetPositionAndRotation(pos,rot);
        Body.Apply(step);last=pos;yaw=angle;
        if(!shown){Body.Root.gameObject.SetActive(true);shown=true;}
        veil.Maintain(Root,Body.Root,!Roster.Find(Source.Key).Infantry);
        return true;
    }
    public void Dispose(){Hide();Body.Dispose();}
}

[HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.SetupVisualPuppet))]
static class FootSpawn {
    internal static void Postfix(RunAndGunVisualPuppet __instance){
        if(!Active)return;
        var key=__instance.Config?.Identifier;
        if(Theatre.Ours(key) is {} p)Theatre.Enqueue(new(p,Theatre.Epoch,f:__instance));
        else if(key is "md_c30_plaguemarines_bolter" or "md_c30_plaguemarines_launcher")Voices.Legacy(__instance.UnitEntityId,key);
    }
}
[HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ReloadVisualPuppet))]
static class FootReload {
    static void Postfix(RunAndGunVisualPuppet __instance)=>FootSpawn.Postfix(__instance);
}
[HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ResetVisualPuppet))]
static class FootReturn {
    static void Prefix(RunAndGunVisualPuppet __instance){if(Active)Theatre.Reset(__instance.Pointer);}
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class VehicleSpawn {
    static void Postfix(VehicleVisualPuppet __result){
        if(!Active||__result==null)return;
        var key=__result.Identifier;
        if(Theatre.Ours(key) is {} p)Theatre.Enqueue(new(p,Theatre.Epoch,v:__result));
        else if(key=="c30_greatuncleanone")Voices.Legacy(__result.UnitEntityId,key);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.Reset))]
static class VehicleReturn {
    static void Prefix(VehicleVisualPuppet __instance){
        if(!Active)return;
        if((__instance.IsEnabled==EnablingState.Dying||__instance._health<=0)&&Theatre.Ours(__instance.Identifier)!=null)
            Theatre.Lost(__instance.UnitEntityId,__instance.EntityId);
        Theatre.Reset(__instance.Pointer);
    }
}
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.SetupVisualPuppet))]
static class SyncSpawn {
    internal static void Postfix(SyncPuppet __instance){
        if(Active&&Theatre.Ours(__instance.PuppetConfig?.Identifier) is {} p)Theatre.Enqueue(new(p,Theatre.Epoch,s:__instance));
    }
}
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.ReloadVisualPuppet))]
static class SyncReload {
    static void Postfix(SyncPuppet __instance)=>SyncSpawn.Postfix(__instance);
}
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.Destroy))]
static class SyncReturn {
    static void Prefix(SyncPuppet __instance){if(Active)Theatre.Reset(__instance.Pointer);}
}
[HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.SetupVisualPuppet))]
static class ReactSpawn {
    static void Postfix(ReactionVisualPuppet __instance){
        if(Active&&Theatre.Ours(__instance.Config?.Identifier??__instance.SharedState.ModelIdentifier) is {} p){
            if(__instance.Type==Reaction.Killed)Theatre.Lost(__instance.UnitEntityId,__instance.EntityId);
            else Theatre.Enqueue(new(p,Theatre.Epoch,r:__instance));
        }
    }
}
[HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.ResetVisualPuppet))]
static class ReactReturn {
    static void Prefix(ReactionVisualPuppet __instance){if(Active)Theatre.Reset(__instance.Pointer);}
}
[HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.Destroy))]
static class ReactDestroy {
    static void Prefix(ReactionVisualPuppet __instance){if(Active)Theatre.Reset(__instance.Pointer);}
}

[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.StartDestruction))]
static class VehicleFall {
    static void Prefix(VehicleVisualPuppet __instance){
        if(Active&&Theatre.Ours(__instance.Identifier)!=null)
            Theatre.Lost(__instance.UnitEntityId,__instance.EntityId);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.SpawnDestructionVFX))]
static class VehicleWreck {
    static bool Prefix(VehicleVisualPuppet __instance,ref bool __result){
        if(!Active||Theatre.Ours(__instance.Identifier)==null)return true;
        Theatre.Lost(__instance.UnitEntityId,__instance.EntityId);
        __result=true;return false;
    }
}
[HarmonyPatch(typeof(KingArt.BattleLib.Entities.Unit),nameof(KingArt.BattleLib.Entities.Unit.Remove))]
static class FatalNotice {
    static void Prefix(KingArt.BattleLib.Entities.Unit __instance,KingArt.BattleLib.Entities.IUnitMember __0,KingArt.BattleLib.Entities.EntityRemovalType __1){
        if(!Active||__1!=KingArt.BattleLib.Entities.EntityRemovalType.FatalDamage||__0==null)return;
        string id=__instance.Identifier;
        if(id!=null&&id.StartsWith("unit_nrv_",StringComparison.Ordinal)&&Roster.Find(id)!=null)
            Theatre.Lost(__instance.EntityId,__0.EntityId);
    }
}

[HarmonyPatch(typeof(DamageModel),"DoDamageToHealth")]
static class FatalSquadNotice {
    // Persist only public unit/member IDs. Removal without fatal damage never spawns a death sequence.
    static void Postfix(DamageModel __instance){
        if(!Active||__instance.CurrentHealth>0)return;
        int id=__instance.EntityId;
        if(!Battle.UnitSystem.TryGetUnit(id,out KingArt.BattleLib.Entities.Unit u))return;
        if(Roster.Find(u.Identifier)!=null)Theatre.Lost(id,-1);
        else Voices.LegacyDeath(id,u.Identifier);
    }
}
