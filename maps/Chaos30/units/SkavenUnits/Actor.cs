using Assets.Code.Gameplay;
using Assets.Code.Gameplay.CombatDirector;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.StructureTransit;
using Code.Gameplay.Weapons;
using KingArt.Entities;
using KingArt.Application;
using ReactionType=KingArt.BattleLib.Systems.ReactionType;
using Attack=KingArt.BattleLib.Systems.Attack;
using PuppetState=Assets.Code.Gameplay.Puppet.State;
namespace SkavenUnits;

// Puppet pointers are used only to restore per-instance render state on recycle.
// The two entity IDs, model and session must still match before attaching.
internal sealed record Ticket(int Generation,IntPtr Key,Definition Def,int Entity,int Owner,
    RunAndGunVisualPuppet Man=null,ReactionVisualPuppet Reaction=null,SyncPuppet Duel=null,TransitVisualPuppetModel Transit=null)
{
    internal Transform Root{
        get{
            if(Generation!=Fleet.Generation)return null;
            if(Man!=null)return Man.EntityId==Entity&&Man.UnitEntityId==Owner&&Man.Config?.Identifier==Def.Model&&Man._model!=null?Man._model.transform:null;
            if(Reaction!=null)return Reaction.EntityId==Entity&&Reaction.UnitEntityId==Owner&&
                (Reaction.Config?.Identifier??Reaction.SharedState.ModelIdentifier)==Def.Model&&Reaction._model!=null?Reaction._model.transform:null;
            if(Transit!=null)return Transit.EntityId==Entity&&Transit.UnitEntityId==Owner&&Transit.IsSpawnedVisually&&
                Transit._model!=null&&Transit._modelData?.Identifier==Def.Model?Transit._model.transform:null;
            return Duel!=null&&Duel.EntityId==Entity&&Duel.UnitEntityId==Owner&&Duel.PuppetConfig?.Identifier==Def.Model&&
                !Duel.IsDeadAndDown&&Duel._model!=null?Duel._model.transform:null;
        }
    }
    internal bool Visible{
        get{
            bool yes=Man?.IsVisible??Reaction?.IsVisible??Duel?.IsVisible??(Transit!=null&&Transit.IsVisible&&!Transit._isInFogOfWar);
            if(!yes)return false;
            var service=PuppetFactory.Instance?.EntityService;
            return service!=null&&(service.IsVisibleInFogOfWar(Owner,out bool fog)?!fog:Reaction!=null);
        }
    }
}

internal sealed class Actor:IDisposable
{
    internal readonly Ticket Ticket;
    internal readonly Transform Root;
    internal readonly IntPtr RootKey;
    Garage.Shell shell;
    readonly Garage garage;
    readonly Transform body,muzzle;
    readonly Vector3 muzzlePos;
    readonly Quaternion muzzleRot;
    readonly Transform[] bones;
    readonly ChaosPortraits.BodyVisibility veil=new();
    readonly int generation,variant;
    readonly SkinnedMeshRenderer skin;
    readonly Motion motion;
    readonly Volley fire;
    readonly float scale;
    bool shown;
    float walking,keepShot;
    int priorTrack=-1;
    bool swung;

    float accumulated,travel,turn,yaw,reactionTimer;
    Vector3 last;
    internal bool Falling{get;private set;}
    internal bool DuelDeath;
    bool released;
    float remains;
    internal static float ScaleFor(Definition d)=>d.ArtScale;
    internal Actor(Ticket ticket,Transform root,SkinnedMeshRenderer driver)
    {
        Ticket=ticket;Root=root;RootKey=root.Pointer;var d=ticket.Def;garage=Garage.For(d);generation=garage.Generation;
        scale=ScaleFor(d);
        variant=((ticket.Entity-ticket.Owner-1)&0x7fffffff)%garage.Meshes.Length;
        motion=new Motion(garage.Rig,ticket.Entity,scale);
        shell=garage.Borrow();var model=shell.Model;
        body=shell.Body;
        try{
            model.name="Skaven | "+d.Id+" "+ticket.Entity;
            model.layer=driver.gameObject.layer;
            skin=shell.Skin;bones=shell.Bones;
            if(bones.Length!=motion.Poses)throw new InvalidDataException("Mismatched animation");
            skin.sharedMesh=garage.Meshes[variant];
            skin.renderingLayerMask=HullSurface.VehicleLayers(driver.renderingLayerMask);
            skin.receiveShadows=driver.receiveShadows;skin.lightProbeUsage=driver.lightProbeUsage;
            skin.shadowCastingMode=driver.shadowCastingMode;
            if(d.Shoots&&ticket.Man!=null){
                foreach(var t in root.GetComponentsInChildren<Transform>(true)){
                    if(t.name!="eff_shoota")continue;
                    muzzle=t;muzzlePos=t.localPosition;muzzleRot=t.localRotation;break;
                }
            }
            fire=new Volley(d,model.layer,skin.renderingLayerMask,ticket.Entity);
        }catch{
            fire?.Dispose();U.Destroy(model);shell=null;throw;
        }
    }
    void Unmask(){
        if(released)return;
        veil.Restore();
        if(muzzle!=null)muzzle.SetLocalPositionAndRotation(muzzlePos,muzzleRot);
    }
    void Hide(){
        if(body!=null)body.gameObject.SetActive(false);
        Unmask();fire?.Hide();shown=false;walking=keepShot=0;priorTrack=-1;swung=false;
    }
    public void Dispose(){
        var old=shell;if(old==null)return;
        shell=null;
        try{Hide();fire?.Dispose();}
        finally{garage.Return(old,generation);}
    }
    void Apply(MotionInput input)
    {
        var pose=motion.Step(input);
        for(int i=0;i<pose.Length;i++){
            var p=pose[i].Position;var q=pose[i].Rotation;
            bones[i].SetLocalPositionAndRotation(new Vector3(p.X,p.Y,p.Z),new Quaternion(q.X,q.Y,q.Z,q.W));
        }
    }
    bool Valid=>shell!=null&&skin!=null&&body!=null&&garage.Ready&&generation==garage.Generation;
    // Finish only a visible, confirmed death. Never query the old host or its
    // renderer again after handoff. Unmask it before the native pool reuses it.
    internal bool FinishDeath()
    {
        if((!Falling&&!DuelDeath)||!Valid||!shown||!skin.isVisible)return false;
        Unmask();released=true;fire?.Hide();
        if(!Falling){
            Falling=true;reactionTimer=0;
            Voices.Call(Ticket.Def,Cue.Death,Ticket.Owner,body.position);
        }
        accumulated=remains=0;
        return true;
    }
    internal bool DeathFrame()
    {
        if(!Valid||!released||!skin.isVisible)return false;
        float dt=Math.Clamp(Time.deltaTime,0,.10f);
        remains+=dt;accumulated+=dt;
        if(remains>=2.8f)return false;
        if(accumulated>=.045f&&(motion.Current is not (10 or 11)||motion.Normalized<1)){
            Apply(new MotionInput(accumulated,0,0,false,false,false,false,false,false,false,true));
            accumulated=0;
        }
        return true;
    }
    internal bool Frame()
    {
        if(!Valid||Root==null)return false;
        if(Ticket.Duel is {} pvp&&pvp.EntityId==Ticket.Entity&&pvp.IsDeadAndDown)DuelDeath=true;
        if(DuelDeath||Ticket.Root!=Root)return false;
        if(!Root.gameObject.activeInHierarchy||!Ticket.Visible){if(shown)Hide();return true;}
        var position=Root.position;var rotation=Root.rotation;
        float heading=rotation.eulerAngles.y;
        bool fresh=!shown;
        if(fresh){
            last=position;yaw=heading;accumulated=travel=turn=0;
            body.SetPositionAndRotation(position,rotation);
            body.gameObject.SetActive(true);shown=true;
        }
        veil.Maintain(Root,body);
        float dt=Math.Clamp(Time.deltaTime,0,.10f);
        var diff=position-last;last=position;diff.y=0;
        float angle=Mathf.DeltaAngle(yaw,heading);yaw=heading;
        if(diff.sqrMagnitude<3.24f&&dt>0)travel+=diff.magnitude;
        if(Math.Abs(angle)<65&&dt>0)turn+=angle;
        accumulated+=dt;
        if(!Falling)body.SetPositionAndRotation(position,rotation);
        var reaction=Ticket.Reaction?.SharedState.Type;
        bool dead=reaction==ReactionType.Killed,down=reaction==ReactionType.Knockdown;
        if(dead&&!Falling){Falling=true;reactionTimer=0;}
        if(Falling)reactionTimer+=dt;
        // Staggered animation on distant / idle bodies. A newly visible actor samples immediately.
        float interval=!skin.isVisible?.11f:Ticket.Def.Body==Body.Monster||Ticket.Def.Shoots?.030f:.045f;
        if(!fresh&&accumulated<interval&&!(dead&&reactionTimer<=dt))return true;
        var p=Ticket.Man;
        var weapon=p?._weaponContainer?._visualPuppetWeapon;
        var ranged=weapon?.TryCast<RangedVisualPuppetWeapon>();
        var state=p?.SharedState.State;var attack=p?.SharedState.Attack;
        bool retreat=state is PuppetState.Retreating or PuppetState.ForcedRetreating;
        bool shooting=Ticket.Def.Shoots&&(attack is Attack.Ranged or Attack.RangedMiss||
                    ranged!=null&&(ranged._visualState&VisualWeaponState.Shooting)!=0);
        bool melee=Ticket.Duel!=null||attack is Attack.MeleeLeft or Attack.MeleeRight||
            weapon?.TryCast<MeleeVisualPuppetWeapon>()!=null&&(weapon.AttackTarget!=null||weapon.AttackStarted)||
            !Ticket.Def.Shoots&&p?.SharedState.IsAttacking==true;
        bool aiming=p?.IsAiming==true||ranged?.AttackTarget!=null||attack==Attack.RangedPreAttack;
        bool hit=reaction==ReactionType.Stumble;
        Apply(new MotionInput(accumulated,travel,turn,retreat,state==PuppetState.Charging,aiming,shooting,melee,hit,down,dead));
        var def=Ticket.Def;
        bool inView=skin.isVisible;
        bool swing=motion.Current is >=6 and <=8;
        if(priorTrack!=motion.Current)swung=false;
        if(inView||dead||down||hit){
            if(dead&&!swung)Voices.Call(def,Cue.Death,Ticket.Owner,position);
            else if((hit||down)&&priorTrack!=motion.Current)Voices.Call(def,Cue.Pain,Ticket.Owner,position);
            if(!hit&&!dead&&!down){
                if(shooting||melee||state==PuppetState.Charging){
                    if(priorTrack!=motion.Current)Voices.Call(def,Cue.Attack,Ticket.Owner,position);
                }
                else if(travel>.008f){
                    walking+=travel;
                    if(walking>.54f)Voices.Call(def,retreat?Cue.Withdraw:Cue.Move,Ticket.Owner,position);
                }else walking=0;
            }
        }
        if(dead)swung=true;
        if(swing&&inView&&!down&&!dead){
            var track=garage.Rig.Clips[motion.Current];
            float hitTime=track.Contact>0?track.Contact:track.Seconds*.47f;
            float elapsed=motion.Normalized*track.Seconds-hitTime;
            if(elapsed>=-.125f&&!swung){
                swung=true;Voices.Call(def,Cue.Melee,Ticket.Owner,position);
                if(!def.Shoots)Voices.Call(def,Cue.Impact,Ticket.Owner,position);
            }
            fire.Swipe(bones,(elapsed+.175f)/.46f,motion.Current);
        }else if(def.Shoots&&Ticket.Man!=null&&!down&&!dead&&inView&&!melee){
            var target=ranged?.AttackTarget;
            bool visible=target!=null&&target.IsVisible;
            Vector3 dest=visible?target.RangedHitPosition:position+rotation*Vector3.forward*def.Range+Vector3.up;
            keepShot=shooting?.17f:Math.Max(0,keepShot-accumulated);
            if(keepShot>0&&visible)Voices.Barrel(def,Ticket.Owner,position,dest);
            fire.Update(garage.Rig.Muzzles,bones,muzzle,dest,keepShot>0,visible,accumulated);
        }else {fire.Hide();keepShot=0;}
        priorTrack=motion.Current;
        accumulated=travel=turn=0;
        return true;
    }
}
