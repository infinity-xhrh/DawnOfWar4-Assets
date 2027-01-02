using System.Collections.Concurrent;
using KingArt.BattleLib;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Combat;
using KingArt.BattleLib.Data.Actions;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Navigation;
using KingArt.BattleLib.Resources;
using V=Vectrics.Vector2D;
namespace UnitFoundry;

// All commands are read from the native ability state after their normal cost,
// range, cooldown and command checks. No Unity clock or renderer feeds back here.
internal static partial class Skills
{
    internal readonly record struct Bolt(int Start,float X,float Y,float DestinationX,float DestinationY,float Phase);
    internal readonly record struct Bubble(int Born,float Age,float X,float Y);
    internal readonly record struct Effects(int Main,float FieldAge,float GunAge,float LaunchAge,float LandAge,
        bool Returning,Bubble One,Bubble Two,Bubble Three);
    internal readonly record struct Frame(int Clip,float Phase,float Weight,int Crew,int HP,
        bool Away,float X,float Y,float Height,float Tilt,float Yaw,Bolt A=default,Bolt B=default,Bolt C=default,Effects FX=default);
    static readonly ConcurrentDictionary<int,Frame> views=new();
    internal static Frame View(int owner)=>views.TryGetValue(owner,out var p)?p:new(17,0,0,Rules.MaxCrew,0,false,0,0,0,0,0,FX:new(-1,0,999,999,999,false,default,default,default));
    readonly record struct Shell(V Origin,V Point,int Fire,int Impact);
    readonly record struct Assignment(int Owner,int Ready,int Until);
    sealed class State
    {
        internal readonly Engine Engine=new();
        internal readonly Fields Fields;
        internal readonly SortedSet<int> Held=new(),Swept=new();
        internal readonly SortedSet<WeaponModelId> Claw=new();
        internal readonly List<Shell> Shots=new(3);
        internal V Target,Previous,Start;
        internal int ManualWeapons,SummonAt=-1;
        internal int Playing=17,Began=-1,End=-1,Swings,Gun=-1;
        internal WeaponModelId Main=WeaponModelId.Invalid,Close=WeaponModelId.Invalid;
        internal State(int id){Fields=new Fields(id,Engine);}
        internal void Play(int clip,int t,int duration){Playing=clip;Began=t;End=t+duration;}
    }
    static readonly SortedDictionary<int,State> owners=new();
    static readonly SortedDictionary<int,Assignment> crews=new();
    static readonly List<int> retired=new();
    static int tick=-1,hz;
    static bool enabled,failed;
    internal static void Reset()
    {
        tick=-1;failed=enabled=false;
        owners.Clear();crews.Clear();views.Clear();retired.Clear();
        near.Clear();locks.Clear();pushes.Clear();found=null;weapons=null;
    }
    internal static void Join(int owner)
    {
        if(!owners.ContainsKey(owner))owners.Add(owner,new State(owner));
    }
    static bool Room(Unit u)
    {
        int cost=Panel.GrotPopulation;
        return cost<=0||Battle.ResourceSystem.CanPayResource(u.BattleSlotId,
            new ResourceCost(ResourceType.Population,cost),RoundingType.None);
    }
    static void Summon(Unit u,State s)
    {
        s.SummonAt=-1;
        // SpawnUnitAction registers population itself. Recheck at the actual
        // spawn tick, including other vehicles ordered on this same tick.
        if(s.Engine.Crew==0||!Room(u))return;
        var spawn=new SpawnUnitActionConfigSimulationData
        {
            UnitIdentifier=Panel.Grot,SpawnedSource=EntitySpawnedSource.Ability,
            CombatStance=CombatStance.Defensive,LegalizePosition=true,SpawnFacingDirection=new V(1,0)
        };
        int id=Battle.EntitySystem.NextEntityId(-1);
        spawn.Execute(id,u.EntityId,u.BattleSlotId,new V(u.Position.X-4,u.Position.Y+3),0);
        if(!s.Engine.SpendCrew())throw new InvalidDataException("Double maintenance order");
        crews.Add(id,new(u.EntityId,tick+Math.Max(3,hz/4),tick+hz*3));
        Plugin.Msg.LogInfo($"Repair {u.EntityId} tick={tick} crew={id} left={s.Engine.Crew}");
    }
    static void Orders()
    {
        if(crews.Count==0)return;
        foreach(int id in crews.Keys.ToArray())
        {
            var order=crews[id];
            if(tick>=order.Until||!TryUnit(order.Owner,out var owner)){crews.Remove(id);continue;}
            if(tick<order.Ready)continue;
            var sys=Battle.AbilitySystem;
            if(!TryUnit(id,out var crew)||crew.Identifier!=Panel.Grot||crew.BattleSlotId!=owner.BattleSlotId||
               !sys.HasAbility(AbilityType.Aid,id,Panel.Aid,out var aid,false))continue;
            crews.Remove(id);
            // The initial move and auto-target scan both supersede an immediate
            // repair. Issue one manual order on this spawned squad only.
            bool sent=sys.TryGetAbility(AbilityType.Aid,aid,out var work)&&
                work.State==AbilityState.Executing&&work.TargetEntityId==owner.EntityId;
            if(!sent)
            {
                if(sys.IsAbilityAutoExecuting(AbilityType.Aid,aid))
                    sys.ToggleAutoExecute(AbilityType.Aid,aid,false,false);
                Battle.UnitSystem.StopUnitMovement(crew.UnitId);
                sent=sys.TriggerAbility(AbilityType.Aid,aid,owner.EntityId,owner.Position,
                    Direction(crew.Position,owner.Position),PathGroupId.Invalid,false);
            }
            Plugin.Msg.LogInfo($"Grot {id} assists {owner.EntityId} tick={tick} issued={sent}");
        }
    }
    static void Cast(Unit u,State s,Skill skill,V p)
    {
        var e=s.Engine;
        if(!e.Can(skill,tick))return;
        switch(skill)
        {
            case Skill.Fist:Launch(u,s,p);break;
            case Skill.Recall:Recall(u,s);break;
            case Skill.Field:s.Fields.Raise(u.Position,tick,hz);s.Play(39,tick,hz);break;
            case Skill.Blast:
                if(!s.Fields.Spend())return;
                int end=tick+Math.Max(1,hz/2)+Rules.Flight(MathF.Sqrt(Sq(u.Position,p)),hz,10,1);
                s.Gun=tick+Math.Max(1,hz/2);
                s.Shots.Add(new(u.Position,p,s.Gun,end));s.Play(0,tick,hz);
                Plugin.Msg.LogInfo($"KFF shot {u.EntityId} tick={tick} left={e.FieldHP} impact={end}");
                break;
            case Skill.Repair:
                if(s.SummonAt>=0||!Room(u))return;
                s.SummonAt=tick+(3*hz+7)/8;
                s.Play(33,tick,2*hz);
                break;
            case Skill.Loot:
                if(!Salvage.Collect(tick,u.Position,p))return;
                e.Salvage();s.Play(38,tick,2*hz);
                Plugin.Msg.LogInfo($"Loot {u.EntityId} tick={tick} crew={e.Crew}");
                break;
        }
    }
    static void Actions(Unit u,State s)
    {
        int owner=u.EntityId;var sys=Battle.AbilitySystem;
        // A newly cloned Castellan auto-casts both special attacks as soon as an
        // enemy gets close. That can occupy the active ability channel just when
        // the player orders a fist. Change each installed command once, scoped
        // to this vehicle. Manual attacks and subsequent player toggles are native.
        for(int i=0;s.ManualWeapons!=3&&i<Panel.SpecialWeapons.Length;i++)
        {
            int bit=1<<i;
            if((s.ManualWeapons&bit)!=0)continue;
            AbilityType type=Panel.SpecialTypes[i];
            if(!sys.HasAbility(type,owner,Panel.SpecialWeapons[i],out var weapon,false))continue;
            if(sys.IsAbilityAutoExecuting(type,weapon))sys.ToggleAutoExecute(type,weapon,false,false);
            s.ManualWeapons|=bit;
        }
        for(int i=0;i<Panel.Abilities.Length;i++)
        {
            string key=Panel.Abilities[i];var skill=(Skill)i;
            if(!sys.HasAbility(AbilityType.MultiStep,owner,key,out var id,false)||
               !sys.TryGetAbility(AbilityType.MultiStep,id,out var ab))continue;
            bool casting=ab.State==AbilityState.Executing;
            if(s.Engine.Edge(i,casting)&&!locks.ContainsKey(owner))Cast(u,s,skill,ab.TargetPosition);
            if(casting)continue;
            // Disabling an ability also pauses its native cooldown. Let cooldowns
            // advance even while the claw is out or the field is up.
            bool allow=ab.State==AbilityState.Cooldown||(s.Engine.Can(skill,tick)&&!locks.ContainsKey(owner)
                &&(skill!=Skill.Repair||(s.SummonAt<0&&Room(u))));
            if(ab.Enabled!=allow)sys.SetAbilityEnabled(owner,key,AbilityType.MultiStep,allow,AbilityDisableReason.TemporarilyLocked);
        }
    }
    static void Pose(Unit u,State s)
    {
        var c=Battle.CombatSystem;int id=u.EntityId;
        var e=s.Engine;
        if(s.Main==WeaponModelId.Invalid)s.Main=c.GetWeapon(id,WeaponIterationMode.IncludeMembers,Forge.Cannon);
        if(s.Close==WeaponModelId.Invalid)s.Close=c.GetWeapon(id,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee);
        bool fired=s.Main!=WeaponModelId.Invalid&&c.HasWeaponAttacked(s.Main);
        if(fired&&tick>s.Gun)s.Gun=tick;
        if(tick>=s.End)
        {
            if(!e.Out&&s.Close!=WeaponModelId.Invalid&&c.HasWeaponAttacked(s.Close))
                s.Play(18+(s.Swings++&1),tick,hz);
            else if(fired)s.Play(0,tick,Math.Max(1,hz*3/4));
        }
        int clip=s.Playing;float phase=Rules.Ease(tick,s.Began,s.End);
        float weight=tick<s.End?Math.Min(1,(1-phase)*6):0;
        bool away=e.Out&&tick>=e.Launch;
        float height=0,tilt=0,yaw=0;V p=default;
        if(away)
        {
            V dir=Direction(s.Start,s.Target);
            yaw=MathF.Atan2(dir.X,-dir.Y)*57.29578f;
            if(!e.Returning)
            {
                float f=Rules.Ease(tick,e.Launch,e.Land);
                float distance=MathF.Sqrt(Sq(s.Start,s.Target));
                V wrist=Plus(Plus(s.Start,dir,Math.Min(5.31f,distance)),new V(dir.Y,-dir.X),Math.Min(4.48f,distance));
                p=Lerp(wrist,s.Target,f);
                height=5.84f-1.79f*f+4*4*f*(1-f);tilt=90*Math.Clamp((f-.6f)*2.5f,0,1);
                if(tick<e.Launch+hz&&weight<=0){clip=32;phase=Rules.Ease(tick,e.Launch,e.Launch+hz);weight=1;}
            }
            else
            {
                float f=Rules.Ease(tick,e.Recall,e.Return);
                p=s.Previous;height=4.05f+f*1.35f+10*f*(1-f);tilt=90*(1-f);
                clip=f<.32f?28:30;phase=f<.32f?f/.32f:(f-.32f)/.68f;weight=1;
            }
        }
        Bolt a=default,b=default,d=default;
        int i=0;
        foreach(var shot in s.Shots)
        {
            if(tick<shot.Fire)continue;
            var bolt=new Bolt(shot.Fire,shot.Origin.X,shot.Origin.Y,shot.Point.X,shot.Point.Y,Rules.Ease(tick,shot.Fire,shot.Impact));
            if(i==0)a=bolt;else if(i==1)b=bolt;else d=bolt;
            i++;
        }
        float Age(int when)=>when<0?999:(tick-when)/(float)hz;
        var fx=new Effects(s.Fields.Mobile,e.Shield?Rules.FieldSeconds+(tick-e.Until)/(float)hz:0,
            Age(s.Gun),Age(e.Launch),Age(e.Land),e.Returning,
            s.Fields.View(0,tick,hz),s.Fields.View(1,tick,hz),s.Fields.View(2,tick,hz));
        views[id]=new(clip,phase,weight,e.Crew,e.FieldHP,away,p.X,p.Y,height,tilt,yaw,a,b,d,fx);
    }
    internal static void Tick(Battle battle,int t)
    {
        if(failed||battle==null||tick==t)return;
        try
        {
            if(!enabled)
            {
                hz=SimulationConversionUtil.SecondsToTicks(1);
                if(hz<=0||Battle.UpgradeSystem==null||battle._battleSetup?.Slots==null)return;
                Panel.Enable(battle);enabled=true;
                Plugin.Msg.LogInfo($"Wazmakka online at tick {t}, {hz} ticks/s.");
            }
            tick=t;
            Restrain();Orders();retired.Clear();
            foreach(var item in owners)
            {
                int id=item.Key;var s=item.Value;
                if(!Battle.UnitSystem.TryGetUnit(id,out Unit u)||u.IsMarkedForDelayedDeath||
                   (u.Identifier!=Forge.M&&u.OriginalIdentifier!=Forge.M))
                {
                    s.Fields.Clear();retired.Add(id);continue;
                }
                if(!Live(u)||!s.Engine.Advance(t,hz))continue;
                s.Fields.Tick(u,t,hz);
                // A short-range second blast can land before its predecessor.
                // Resolve simultaneous impacts by launch order.
                for(int i=0;i<s.Shots.Count;)
                {
                    var shot=s.Shots[i];
                    if(t<shot.Impact){i++;continue;}
                    s.Shots.RemoveAt(i);s.Fields.Impact(u,shot.Point,t,hz);
                }
                if(s.SummonAt>=0&&t>=s.SummonAt)Summon(u,s);
                Fly(u,s);Actions(u,s);Pose(u,s);
            }
            foreach(int id in retired){owners.Remove(id);views.TryRemove(id,out _);}
        }
        catch(Exception ex)
        {
            failed=true;
            Plugin.Msg.LogError("Wazmakka simulation stopped: "+ex);
        }
    }
}
