using System.Collections.Concurrent;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Public.Combat;
using Squad=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;

namespace Bloodthirster;

// Only the simulation thread writes combat state. Rendering consumes snapshots
// and can be absent for the entire match without altering timing or damage.
internal static class Simulation
{
    internal readonly record struct Pose(int Clip,float T,float Weight,V Target,int Event,float Flash,bool Dead);
    static readonly ConcurrentDictionary<int,Pose> poses=new();
    internal static Pose View(int owner)=>poses.TryGetValue(owner,out var p)?p:default;
    sealed class State
    {
        public int start=-1,hits,clip,spell=-1,step=-1,castAt,shots,flashAt=-10000,effect,flight;
        public V target,point;
        public bool dealt,landed;
    }
    static readonly SortedDictionary<int,State> states=new();
    static readonly List<Squad> roster=new();
    static int tick=-1,hz;
    internal static int Current=>Volatile.Read(ref tick);
    internal static int Frequency=>Volatile.Read(ref hz);
    static bool failed;
    internal static void Clear()
    {
        tick=-1;failed=false;states.Clear();roster.Clear();poses.Clear();
    }

    static bool Alive(Squad u)=>u!=null&&u.IsActive&&!u.IsMarkedForDelayedDeath&&u.MemberCount>0;
    static bool Enemy(Squad u,Squad v)=>u.EntityId!=v.EntityId&&Alive(v)&&
        Battle.BattleParticipantSystem.IsEnemy(u.BattleSlotId,v.BattleSlotId);
    static void Harm(Squad owner,Squad victim,int damage)
    {
        var cause=DamageCause.NonVisual(owner.EntityId);
        Battle.CombatSystem.ApplyNonHitDamage(victim.DamageModelId,damage,9,1,0,ref cause);
    }
    static void Area(Squad u,State s,V point,float radius,int damage,int effect)
    {
        s.flashAt=tick;s.effect=effect;s.point=point;
        foreach(var other in roster)
        {
            if(!Enemy(u,other))continue;
            var v=other.Position;
            if(Rules.Within(v.X-point.X,v.Y-point.Y,radius))Harm(u,other,damage);
        }
    }
    static MultiStepAbilityState Casting(int id,string key)
    {
        var sys=Battle.AbilitySystem;
        if(sys==null || !sys.HasAbility(AbilityType.MultiStep,id,key,out var aid,false) ||
           !sys.TryGetAbility(AbilityType.MultiStep,aid,out var a)||a.State!=AbilityState.Executing)return null;
        return a.TryCast<MultiStepAbilityState>();
    }
    static Pose Publish(State s,int clip,float t,float weight)
    {
        float progress=(tick-s.flashAt)/(.67f*hz);
        return new Pose(clip,Math.Clamp(t,0,1),Math.Clamp(weight,0,1),
            clip==41?s.target:s.point,progress<1?s.effect:0,Math.Clamp(progress,0,1),false);
    }
    static Pose Spell(Squad u,State s,MultiStepAbilityState a,bool leap)
    {
        int kind=leap?12:41;
        if(s.spell!=kind)
        {
            s.start=-1;s.step=-1;s.spell=kind;s.castAt=tick;s.shots=0;s.landed=false;
            s.target=a.TargetPosition;
            s.flight=Rules.FlightTicks(s.target.X-u.Position.X,s.target.Y-u.Position.Y,hz);
        }
        int age=tick-s.castAt;
        var jump=Rules.Jump(age,s.flight,hz);
        int step=leap?jump.Clip:41;
        if(s.step!=step)
        {
            s.step=step;
        }
        if(leap)
        {
            // The ability's aggregate step progress can stay at zero even
            // when its member has moved. Use simulation ticks and apply
            // impact at the unit's actual position during the recovery clip.
            if(!s.landed&&age>=hz+s.flight+Rules.TickAt(9,hz))
            {
                s.landed=true;
                Area(u,s,u.Position,Rules.LandingRadius,Rules.LandingDamage,1);
            }
            return Publish(s,jump.Clip,jump.Phase,jump.Weight);
        }
        // DOW3 combo D releases right / left / right at frames 45, 104, 164.
        // The projectile reaches the designated ground point 13 frames later.
        while(s.shots<3 && age>=Rules.TickAt(Rules.ReleaseFrame(s.shots)+13,hz))
        {
            s.shots++;
            Area(u,s,s.target,Rules.FireRadius,Rules.FireDamage,2);
        }
        float time=age*30f/(199*hz);
        return Publish(s,41,time,Math.Min(time,1-time)*28);
    }
    static Pose Swing(Squad u,State s)
    {
        bool attacking=Battle.CombatSystem.IsInCombat(u.EntityId,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee);
        int elapsed=tick-s.start;
        bool tail=s.clip is 26 or 27;
        if(s.start>=0 && elapsed>=(tail?4:3)*hz)
        {
            if(s.dealt)s.hits++;
            s.start=-1;
        }
        if(s.start<0)
        {
            if(!attacking)return Publish(s,17,0,0);
            s.start=tick;s.dealt=false;s.clip=Rules.Clip(s.hits);
            elapsed=0;tail=s.clip is 26 or 27;
        }
        if(!attacking && !s.dealt){s.start=-1;return Publish(s,17,0,0);}
        if(!s.dealt&&elapsed==Rules.TickAt(Rules.HitFrame(s.clip),hz))
        {
            s.dealt=true;
            if(tail)Area(u,s,u.Position,Rules.TailReach,Rules.TailDamage,3);
            else
            {
                // The primary target already receives native weapon damage.
                // Test only secondary enemies in a 90-degree arc around it.
                int primary=Battle.CombatSystem.GetCurrentTargetEntityId(u.EntityId,WeaponIterationMode.IncludeMembers,
                                                                         CombatInteractionType.Melee,false);
                var ahead=u.CalculateDirection();
                foreach(var victim in roster)
                {
                    if(victim.EntityId!=primary)continue;
                    ahead=new V(victim.Position.X-u.Position.X,victim.Position.Y-u.Position.Y);
                    break;
                }
                foreach(var victim in roster)
                {
                    if(!Enemy(u,victim)||victim.EntityId==primary)continue;
                    if(Rules.Arc(ahead.X,ahead.Y,victim.Position.X-u.Position.X,victim.Position.Y-u.Position.Y))
                        Harm(u,victim,Rules.SweepDamage);
                }
            }
        }
        float t=elapsed/(float)((tail?4:3)*hz);
        return Publish(s,s.clip,t,Math.Min(t,1-t)*12);
    }
    static void Advance(Squad u,State s)
    {
        int id=u.EntityId;
        if(Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth<=0)
        {
            poses[id]=new(24,0,1,default,0,0,true);return;
        }
        var jump=Casting(id,Leap);
        if(jump!=null){poses[id]=Spell(u,s,jump,true);return;}
        var fire=Casting(id,Fire);
        if(fire!=null){poses[id]=Spell(u,s,fire,false);return;}
        s.spell=-1;
        poses[id]=Swing(u,s);
    }

    [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
    static class Clock
    {
        static void Prefix(Battle __instance,int __0)
        {
            if(!Factory.Active||failed||__0==tick)return;
            try
            {
                if(tick<0)hz=SimulationConversionUtil.SecondsToTicks(1);
                tick=__0;
                var units=__instance._unitSystem;
                if(units==null)return;
                if(states.Count==0)
                {
                    bool any=false;
                    foreach(int slot in Factory.Seats)
                        if(units.GetUnitCountForBattleSlotWithIdentifier((BattleSlotId)slot,UnitKey)>0){any=true;break;}
                    if(!any)return;
                }
                roster.Clear();
                foreach(var key in units.GetUnitIds())
                {
                    var u=units.GetUnit(key);
                    if(!Alive(u))continue;
                    roster.Add(u);
                    if(u.Identifier==UnitKey&&!states.ContainsKey(u.EntityId))states.Add(u.EntityId,new State());
                }
                roster.Sort((x,y)=>x.EntityId.CompareTo(y.EntityId));
                foreach(int id in states.Keys.ToArray())
                {
                    if(units.TryGetUnit(id,out Squad u)&&Alive(u)&&u.Identifier==UnitKey)Advance(u,states[id]);
                    else{states.Remove(id);poses.TryRemove(id,out _);}
                }
                roster.Clear();
            }
            catch(Exception e){failed=true;Msg.LogError("Monster simulation stopped: "+e);}
        }
    }
}
