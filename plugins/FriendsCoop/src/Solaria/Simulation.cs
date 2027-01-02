using System.Collections.Concurrent;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Public.Combat;
using Squad=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;

namespace Solaria;

// All state here is advanced by Battle.ComputeTick. A missing visual never
// changes attack results. The display takes immutable snapshots only.
static class Simulation {
    internal readonly record struct Display(bool Hot,int Heat,float Remaining,float Sweep,float Salvo,
                                            V SweepDirection, V Impact, float Burn, bool Firing);
    static readonly ConcurrentDictionary<int,Display> screens=new();
    internal static Display View(int id)=>screens.TryGetValue(id,out var p)?p:new(false,0,0,-1,-1,default,default,-1,false);

    sealed class State {
        internal int Heat,HotUntil,LastFire=-1000,Sweep=-1,Salvo=-1,Burn=-1;
        internal bool Sweeping,Launching,HotSweep,HotSalvo;
        internal V SweepDir,Impact;
        internal WeaponModelId RightGun=WeaponModelId.Invalid,LeftGun=WeaponModelId.Invalid;
        internal bool Boosted;
        internal float LeftBase,RightBase;
    }
    static readonly SortedDictionary<int,State> active=new();
    static readonly List<Squad> roster=new();
    static bool ordered;
    static int tick=-1,hz;
    static bool failed;
    internal static void Clear(){
        active.Clear();roster.Clear();screens.Clear();failed=false;tick=-1;
    }
    static bool Live(Squad u)=>u!=null&&u.IsActive&&!u.IsMarkedForDelayedDeath&&u.MemberCount>0;
    static bool Enemy(Squad a,Squad b)=>b.EntityId!=a.EntityId&&Live(b)&&
        Battle.BattleParticipantSystem.IsEnemy(a.BattleSlotId,b.BattleSlotId);
    static V Direction(V from,V to){
        float x=to.X-from.X,y=to.Y-from.Y;
        var len=MathF.Sqrt(x*x+y*y);
        return len>.01f?new(x/len,y/len):new(0,1);
    }
    static bool Casting(int id,AbilityType type,string key,out V target){
        var sys=Battle.AbilitySystem;
        if(sys.HasAbility(type,id,key,out var aid,false)&&sys.TryGetAbility(type,aid,out var ab)&&ab.State==AbilityState.Executing){
            target=ab.TargetPosition;return true;
        }
        target=default;return false;
    }
    static bool Firing(WeaponModelId id){
        if(id==WeaponModelId.Invalid)return false;
        var combat=Battle.CombatSystem;
        return (combat.GetWeaponState(id)&(WeaponState.Attacking|WeaponState.Bursting|WeaponState.InDuration))!=0||
               combat.HasWeaponAttacked(id);
    }
    static void Boost(State s,bool hot){
        if(hot==s.Boosted||s.LeftGun==WeaponModelId.Invalid||s.RightGun==WeaponModelId.Invalid)return;
        var l=Battle.CombatSystem.GetWeapon(s.LeftGun);var r=Battle.CombatSystem.GetWeapon(s.RightGun);
        if(l==null||r==null||l.Identifier!=Left||r.Identifier!=Right)return;
        if(hot){
            s.LeftBase=l.DamageEfficiencyMultiplier;s.RightBase=r.DamageEfficiencyMultiplier;
        }
        // Per-weapon simulation instances, never the shared unit definition.
        l.DamageEfficiencyMultiplier=s.LeftBase*(hot?1.25f:1);
        r.DamageEfficiencyMultiplier=s.RightBase*(hot?1.25f:1);
        s.Boosted=hot;
#if DEBUG
        Info($"Heat x{(hot?1.25:1)} L={l.DamageEfficiencyMultiplier} R={r.DamageEfficiencyMultiplier}");
#endif
    }
    static void Area(Squad owner,V center,float radius,V direction,bool cone,float damage){
        // Only sort on actual area damage ticks. The ordered snapshot is
        // reused by all other impacts within this simulation step.
        if(!ordered){roster.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));ordered=true;}
        var cause=DamageCause.NonVisual(owner.EntityId);
        foreach(var enemy in roster){
            if(!Enemy(owner,enemy))continue;
            var pos=enemy.Position;float x=pos.X-center.X,y=pos.Y-center.Y;
            float d2=x*x+y*y;
            if(d2>radius*radius)continue;
            float dot=x*direction.X+y*direction.Y;
            if(cone&&(dot<0||2*dot*dot<d2))continue;
            Battle.CombatSystem.ApplyNonHitDamage(enemy.DamageModelId,damage,8,0,0,ref cause);
#if DEBUG
            Info($"Area {owner.EntityId} -> {enemy.EntityId} raw={damage} cone={cone} tick={tick}");
#endif
        }
    }
    static void Advance(Squad u,State s){
        int id=u.EntityId;
        if(s.RightGun==WeaponModelId.Invalid||s.LeftGun==WeaponModelId.Invalid){
            s.RightGun=Battle.CombatSystem.GetWeapon(id,WeaponIterationMode.IncludeMembers,Right);
            s.LeftGun=Battle.CombatSystem.GetWeapon(id,WeaponIterationMode.IncludeMembers,Left);
        }
        bool sweeping=Casting(id,AbilityType.MultiStep,Barrage,out var towards);
        bool launching=Casting(id,AbilityType.TriggerWeapon,Ironstorm,out var target);
        bool hot=tick<s.HotUntil;
        if(sweeping&&!s.Sweeping){
            s.Sweep=tick;s.SweepDir=Direction(u.Position,towards);s.HotSweep=hot;
            if(hot)Area(u,u.Position,10,default,false,300);
#if DEBUG
            Info($"Gatling barrage #{id} {u.Position} -> {towards} hot={hot}");
#endif
        }
        if(!sweeping)s.Sweep=-1;
        if(launching&&!s.Launching){
            s.Salvo=tick;s.Impact=target;s.HotSalvo=hot;
#if DEBUG
            Info($"Ironstorm #{id} {u.Position} -> {target} hot={hot}");
#endif
        }
        s.Sweeping=sweeping;s.Launching=launching;
        int age=s.Sweep<0?-1:tick-s.Sweep;
        bool spray=age>=hz&&age<hz*5;
        if(spray&&(age-hz)%Math.Max(1,hz/2)==0)
            Area(u,u.Position,40,s.SweepDir,true,s.HotSweep?112.5f:90);
        // TriggerWeapon performs the actual launches. Time the incendiary
        // follow-up from the simulation's first confirmed shot, never the VFX.
        if(s.HotSalvo&&s.Salvo>=0){
            var pod=Battle.CombatSystem.GetWeapon(id,WeaponIterationMode.IncludeMembers,Pod);
            if(Firing(pod)){
                float dx=s.Impact.X-u.Position.X,dy=s.Impact.Y-u.Position.Y;
                s.Burn=tick+Math.Max(1,(int)(hz*MathF.Sqrt(dx*dx+dy*dy)/49));s.HotSalvo=false;
            }
        }
        if(s.Salvo>=0&&tick-s.Salvo>=4*hz)s.Salvo=-1;
        if(s.Burn>=0&&tick>=s.Burn){
            if(tick-s.Burn>=5*hz)s.Burn=-1;
            else if((tick-s.Burn)%hz==0)Area(u,s.Impact,7,default,false,65);
        }
        bool guns=Firing(s.RightGun)||Firing(s.LeftGun);
        if(guns||spray)s.LastFire=tick;
        if(!hot){
            int cap=8*hz;
            if(tick-s.LastFire<hz/4)s.Heat++;
            else if(tick-s.LastFire>=hz)s.Heat=Math.Max(0,s.Heat-2);
            if(s.Heat>=cap){s.HotUntil=tick+10*hz;s.Heat=0;hot=true;}
        }
        Boost(s,hot);
        screens[id]=new(hot,hot?100:s.Heat*100/(8*hz),Math.Max(0,s.HotUntil-tick)/(float)hz,
            age<0?-1:age/(float)hz,s.Salvo<0?-1:(tick-s.Salvo)/(float)hz,s.SweepDir,s.Impact,
            s.Burn<0?-1:(tick-s.Burn)/(float)hz,guns);
    }

    [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
    static class Clock {
        static void Prefix(Battle __instance,int __0){
            if(!Factory.Active||failed||tick==__0)return;
            try{
                if(tick<0)hz=SimulationConversionUtil.SecondsToTicks(1f);
                tick=__0;
                var units=__instance._unitSystem;
                if(units==null)return;
                bool scan=active.Count>0;
                if(!scan){
                    foreach(int n in Factory.Seats)
                        if(units.GetUnitCountForBattleSlotWithIdentifier((BattleSlotId)n,UnitKey)>0){scan=true;break;}
                    if(!scan)return;
                }
                roster.Clear();
                foreach(var uid in units.GetUnitIds()){
                    var u=units.GetUnit(uid);
                    if(!Live(u))continue;
                    roster.Add(u);
                    if(u.Identifier==UnitKey&&!active.ContainsKey(u.EntityId))active.Add(u.EntityId,new State());
                }
                ordered=false;
                foreach(int id in active.Keys.ToArray()){
                    if(units.TryGetUnit(id,out Squad u)&&Live(u)&&u.Identifier==UnitKey)Advance(u,active[id]);
                    else {active.Remove(id);screens.TryRemove(id,out _);}
                }
            }catch(Exception e){failed=true;Msg.LogError("Solaria simulation: "+e);}
        }
    }
}
