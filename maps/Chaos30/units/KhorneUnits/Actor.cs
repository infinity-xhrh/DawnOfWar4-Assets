using Assets.Code.Gameplay;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.CombatDirector;
using KingArt.Entities;
using KingArt.Application;
using Code.Gameplay.Weapons;
using ReactionType=KingArt.BattleLib.Systems.ReactionType;
using Attack=KingArt.BattleLib.Systems.Attack;
using PuppetState=Assets.Code.Gameplay.Puppet.State;
namespace KhorneUnits;

// A ticket snapshots both IDs; an engine puppet can be recycled for another model.
sealed record Ticket(IntPtr Id,Kind Kind,int Entity,int Owner,RunAndGunVisualPuppet Man=null,
    ReactionVisualPuppet Reaction=null,SyncPuppet Duel=null)
{
    internal Transform Root
    {
        get
        {
            if(Man!=null)return Man.EntityId==Entity&&Man.UnitEntityId==Owner&&Man.Config?.Identifier==Kind.Body&&Man._model!=null?Man._model.transform:null;
            if(Reaction!=null)return Reaction.EntityId==Entity&&Reaction.UnitEntityId==Owner&&
                (Reaction.Config?.Identifier??Reaction.SharedState.ModelIdentifier)==Kind.Body&&Reaction._model!=null?Reaction._model.transform:null;
            return Duel!=null&&Duel.EntityId==Entity&&Duel.UnitEntityId==Owner&&Duel.PuppetConfig?.Identifier==Kind.Body&&
                Duel._model!=null?Duel._model.transform:null;
        }
    }
    internal bool Visible
    {
        get
        {
            if(!(Man?.IsVisible??Reaction?.IsVisible??Duel?.IsVisible??false))return false;
            var service=PuppetFactory.Instance?.EntityService;
            return service!=null&&(service.IsVisibleInFogOfWar(Owner,out bool fog)?!fog:Reaction!=null);
        }
    }
    internal static bool DuelDead(SyncPuppet p)
    {
        var s=p._sharedState;
        return p.IsDeadAndDown||s.DeadAndPlayingDeath||s.PlayedSyncDeath||s.DeadAndEmpty;
    }
    internal bool Dead=>Reaction?.SharedState.Type==ReactionType.Killed||Duel!=null&&DuelDead(Duel);
    internal Heard Activity(Vector3 delta,float dt)
    {
        var state=Man?.SharedState.State;
        var result=Heard.Present;
        if(dt>0&&delta.sqrMagnitude>dt*dt*.9f)result|=Heard.Moving;
        if(state is PuppetState.Retreating or PuppetState.ForcedRetreating)result|=Heard.Retreat;
        if(state==PuppetState.Charging)result|=Heard.Charging;
        if(Melee)result|=Heard.Fighting;
        if(Man?.SharedState.IsTakingDamage==true||Reaction!=null)result|=Heard.Hit;
        return result;
    }
    internal bool Melee
    {
        get
        {
            if(Man==null)return Duel!=null;
            var state=Man.SharedState;
            var weapon=Man._weaponContainer?._visualPuppetWeapon;
            return state.Attack is Attack.MeleeLeft or Attack.MeleeRight||state.IsAttacking||
                weapon?.TryCast<MeleeVisualPuppetWeapon>()!=null&&(weapon.AttackStarted||weapon.AttackTarget!=null);
        }
    }
}

sealed class Actor:IDisposable
{
    internal readonly Ticket Ticket;
    internal readonly Transform Root;
    readonly Transform body;
    readonly SkinnedMeshRenderer skin;
    readonly Transform[] bones;
    readonly Garage garage;
    readonly Motion motion;
    readonly int generation,variant;
    readonly ChaosPortraits.BodyVisibility veil=new();
    bool shown,buried;

    Vector3 last,origin;
    float yaw,death=-1;
    internal bool Falling=>death>=0;
    internal Actor(Ticket ticket,Transform root,Renderer driver)
    {
        Ticket=ticket;Root=root;
        var k=ticket.Kind;
        garage=Garage.For(k);generation=garage.Generation;
        var rig=garage.Rig;
        int offset=(ticket.Entity-ticket.Owner-1)&int.MaxValue;
        variant=offset%garage.Meshes.Length;
        motion=new Motion(rig,ticket.Entity,k.Scale);
        var shell=ReadyBlades.Take(k);
        body=shell.Body;
        try
        {
            body.name=k.Art+" "+ticket.Entity;body.gameObject.layer=driver.gameObject.layer;
            body.localScale=Vector3.one*k.Scale;
            skin=shell.Skin;bones=shell.Bones;
            skin.sharedMesh=garage.Meshes[variant];skin.quality=SkinQuality.Bone4;
            skin.localBounds=k.Giant?new Bounds(new Vector3(0,2,0),new Vector3(18,16,18)):
                new Bounds(new Vector3(0,1,0),new Vector3(8,8,9));
            skin.sharedMaterials=garage.Finish;skin.skinnedMotionVectors=true;
            skin.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            skin.shadowCastingMode=driver.shadowCastingMode;skin.receiveShadows=driver.receiveShadows;
            skin.lightProbeUsage=driver.lightProbeUsage;skin.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
        }
        catch{Dispose();throw;}
    }
    internal void Detach()=>veil.Restore();
    void Hide()
    {
        if(body!=null)body.gameObject.SetActive(false);
        Detach();shown=false;
    }
    public void Dispose(){Hide();if(body!=null)U.Destroy(body.gameObject);}
    internal void Fall()
    {
        if(!shown||Falling||body==null)return;
        death=0;origin=body.position;
        Voices.See(Ticket,origin,Heard.Fell);
    }
    bool Valid=>skin!=null&&body!=null&&garage.Ready&&generation==garage.Generation;
    internal bool Remains()
    {
        if(!Valid||!Falling||buried||!shown)return false;
        float dt=Math.Clamp(Time.deltaTime,0,.095f);
        death+=dt;
        if(death>motion.DeathDuration+1.2f)return false;
        float sink=Mathf.Clamp01((death-motion.DeathDuration)/1.2f);
        body.position=origin-Vector3.up*(sink*sink*Ticket.Kind.Height);
        motion.Animate(bones,dt,0,0,0,false,false,false,false,true);
        return true;
    }
    void ContinueFall()
    {
        // Keep the native renderer masked even if its lifetime exceeds the clip.
        if(!buried&&!Remains()){buried=true;body.gameObject.SetActive(false);}
    }
    internal bool Frame()
    {
        if(!Valid||Root==null||Ticket.Root!=Root)return false;
        // A synchronized kill may remove the owner or deactivate the driver before
        // Destroy. Finish an already visible death at the last observed position.
        // Do not consult a hidden unit's new position or discover new actors here.
        if(Falling)
        {
            veil.Maintain(Root,body);
            ContinueFall();
            return true;
        }
        if(!Root.gameObject.activeInHierarchy||!Ticket.Visible)
        {
            if(shown)Hide();
            return true;
        }
        var position=Root.position;var rotation=Root.rotation;
        float heading=rotation.eulerAngles.y;
        if(!shown)
        {
            shown=true;last=position;yaw=heading;
            body.SetPositionAndRotation(position,rotation);body.gameObject.SetActive(!buried);
        }
        veil.Maintain(Root,body);
        if(Ticket.Dead)
        {
            Fall();ContinueFall();
            return true;
        }
        body.SetPositionAndRotation(position,rotation);
        float dt=Math.Clamp(Time.deltaTime,0,.095f);
        var diff=position-last;last=position;diff.y=0;
        if(diff.sqrMagnitude>3.24f||dt==0)diff=Vector3.zero;
        float turn=Mathf.DeltaAngle(yaw,heading);yaw=heading;
        if(Math.Abs(turn)>60||dt==0)turn=0;
        float forward=Vector3.Dot(diff,rotation*Vector3.forward),side=Vector3.Dot(diff,rotation*Vector3.right);
        var heard=Ticket.Activity(diff,dt);
        motion.Animate(bones,dt,forward,side,turn,(heard&Heard.Retreat)!=0,
            (heard&Heard.Charging)!=0,(heard&Heard.Fighting)!=0,(heard&Heard.Hit)!=0,false);
        Voices.See(Ticket,position,heard);
        return true;
    }
}
