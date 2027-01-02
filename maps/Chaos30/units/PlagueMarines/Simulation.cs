using System.Collections.Concurrent;
using KingArt.BattleLib.Data.Overrides;
using Removal=KingArt.BattleLib.Entities.EntityRemovalType;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Public.Combat;
using KingArt.BattleLib.Public.Stats;
using KingArt.BattleLib.Upgrades;
using KingArt.Code.Data;
using Buff=Assets.Code.Data.Buff.ComponentBasedBuffData;
using Squad=KingArt.BattleLib.Entities.Unit;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
using V=Vectrics.Vector2D;
using static PlagueMarines.PlagueRules;

namespace PlagueMarines;

// The only inputs are the shared battle setup, simulation events and simulation clock.
// Never query a local player, a visual puppet, a frame timestamp or a loaded mesh here.
internal static class Simulation
{
    internal const string Mist="buff_c30_plaguemarines_mist",Corrosion="buff_c30_plaguemarines_corrosion";
    internal static void Define()
    {
        void Slow(string key,float delta){
            if(Buff.DataByName.ContainsKey(key))return;
            var template=Buff.DataByName["buff_generic_retreat_speed"];
            var copy=U.Instantiate(template);
            if(copy.Components.Pointer==template.Components.Pointer)throw new InvalidDataException("Shared speed effect");
            copy._identifier=copy.name=key;
            int i=0;
            foreach(var raw in copy.Components._list){
                if(raw.Pointer==template.Components._list[i++].Pointer)throw new InvalidDataException("Shared component");
                if(raw.TryCast<BuffModifierComponentData>() is not {} mod)continue;
                mod._absoluteModifier=mod._multiplicativeModifier=0;
                mod._relativeModifier=delta;
                mod._skirmishOverrides=new SkirmishOverrideCollection();
                copy.Register();
                if(!Buff.DataByName.ContainsKey(key))throw new InvalidDataException("Unregistered slow "+key);
                return;
            }
            throw new InvalidDataException("Missing speed modifier");
        }
        Slow(Mist,AuraSlow);Slow(Corrosion,MissileSlow);
    }

    readonly record struct Death(int Member,int Owner,BattleSlotId Side,V Center);
    sealed class Slow
    {
        internal StatsHandle Handle;
        internal int Until;
        internal bool Missile;
    }
    static readonly SortedDictionary<int,Death> fallen=new();
    static readonly HashSet<int> spent=new();
    // One way only. Display code can drain IDs but cannot alter the combat queue.
    static readonly ConcurrentQueue<int> notices=new();
    internal static bool NextNotice(out int member)=>notices.TryDequeue(out member);
    static readonly SortedSet<int> strikes=new();
    static readonly SortedDictionary<int,Slow> slows=new();
    static readonly List<Squad> units=new();
    static readonly List<int> expired=new();
    static int tick=-1,hz=16;
    static bool failed;

    static bool Live(Squad u)=>u!=null&&u.IsActive&&!u.IsMarkedForDelayedDeath&&u.MemberCount>0;
    static bool Infantry(Tag t)=>t is Tag.LightInfantry or Tag.Infantry or Tag.HeavyInfantry;
    static bool Armour(Tag t)=>t is Tag.LightVehicle or Tag.Vehicle or Tag.HeavyVehicle or Tag.Monster;
    static bool Enemy(BattleSlotId a,BattleSlotId b)=>a!=b&&Battle.BattleParticipantSystem.IsEnemy(a,b);
    static bool Ally(BattleSlotId a,BattleSlotId b)=>a==b||Battle.BattleParticipantSystem.IsAlly(a,b);
    static bool Near(V a,V b,int r)=>InRange(a.X-b.X,a.Y-b.Y,r);
    static void Fail(Exception e){failed=true;Msg.LogError("Plague Marine combat: "+e);}

    internal static void Clear()
    {
        try{
            if(slows.Count>0&&Battle.Stats!=null&&Battle.BuffSystem!=null)
                foreach(var x in slows.Values)Remove(x);
        }catch(Exception ex){Msg.LogWarning(ex);}
        fallen.Clear();spent.Clear();notices.Clear();strikes.Clear();slows.Clear();units.Clear();expired.Clear();
        tick=-1;hz=16;failed=false;
    }
    static void Remove(Slow effect)
    {
        var handle=effect.Handle;
        if(Battle.Stats.IsAlive(ref handle))Battle.BuffSystem.RemoveComponentBasedBuff(handle);
    }
    static void Refresh(int target,bool missile)
    {
        if(slows.TryGetValue(target,out var effect)){
            var handle=effect.Handle;
            if(Battle.Stats.IsAlive(ref handle)){
                if(effect.Missile==missile){
                    effect.Until=Renew(effect.Until,tick,hz,missile);return;
                }
                Remove(effect);
            }
            slows.Remove(target);
        }
        var result=Battle.BuffSystem.AddComponentBasedBuff(target,missile?Corrosion:Mist);
        if(!result.IsSome)return;
        slows[target]=new Slow{Handle=result.ValueOrError(),Until=Renew(0,tick,hz,missile),Missile=missile};
    }
    static void DeathAt(Squad u,int index,string source)
    {
        var m=u.Members[index];
        int member=m.EntityId,owner=u.EntityId;
        if(m.IsAttached||!Own(m.Identifier)||!spent.Add(member))return;
        var center=Battle.UnitSystem.TryGetMemberPosition(owner,index,out var pos)?pos:u.Position;
        fallen.Add(member,new Death(member,owner,u.BattleSlotId,center));
        notices.Enqueue(member);
    }
    static void Confirm(int owner,int member,string source)
    {
        if(spent.Contains(member)||!Battle.UnitSystem.TryGetUnit(owner,out Squad u)||u.Identifier!=UnitKey)return;
        for(int i=0;i<u.Members.Count;i++)
            if(u.Members[i].EntityId==member){DeathAt(u,i,source);return;}
    }
    // Some directed melee kills bypass the upgrade notification. Resolve the
    // death while the native combat member still belongs to its damage model.
    // Reactions and kills can both arrive for the same unique entity.
    [HarmonyPatch(typeof(CombatSystem),"KillMember")]
    static class Killed
    {
        static void Prefix(CombatSystem __instance,DamageModelMemberId __0)
        {
            if(!Factory.Active||failed||__0==DamageModelMemberId.Invalid)return;
            try{
                var id=__instance.GetDamageModelIdForMemberId(__0);
                if(id==DamageModelId.Invalid)return;
                int owner=__instance.GetDamageModel(id).EntityId;
                if(!Battle.UnitSystem.TryGetUnit(owner,out Squad u)||u.Identifier!=UnitKey)return;
                for(int i=0;i<u.Members.Count;i++)
                    if(u.Members[i].DamageModelMemberId==__0){DeathAt(u,i,"combat");return;}
            }catch(Exception e){Fail(e);}
        }
    }
    // If a unit is removed immediately, require the game's fatal damage reason.
    // Transport, detachment, replacement, conversion and teardown are excluded.
    [HarmonyPatch(typeof(UnitSystem),"RemoveMember")]
    static class Fatal
    {
        static void Prefix(UnitSystem __instance,int __0,Removal __1)
        {
            if(!Factory.Active||failed||spent.Contains(__0)||__1!=Removal.FatalDamage)return;
            try{
                if(__instance.TryGetMember(__0,out var m)&&Own(m.Identifier))Confirm(m.UnitEntityId,__0,"fatal");
            }catch(Exception e){Fail(e);}
        }
    }
    [HarmonyPatch(typeof(UpgradeSystem),"HandleUnitMemberDeathIsCertain")]
    static class Casualty
    {
        static void Prefix(UnitMemberDeathIsCertainMessage __0)
        {
            if(!Factory.Active||failed)return;
            try{Confirm(__0.UnitEntityId,__0.MemberEntityId,"certain");}catch(Exception e){Fail(e);}
        }
    }

    [HarmonyPatch(typeof(CombatSystem),"NotifyAreaEffectDamageDealt")]
    static class Impact
    {
        static void Prefix(CombatAreaOfEffect __0,DamageModel __1,float __3)
        {
            if(!Factory.Active||failed||__3<=0)return;
            try{
                if(__0.SourceWeaponIdentifier!=Launcher||!Armour(__1.Tag)||!Enemy(__0.BattleSlotId,__1.BattleSlotId))return;
                // DirectHitEntityId is usually the vehicle member (e.g. 465),
                // while DamageModel is its owning squad (e.g. 464). Splash
                // against a second vehicle must never apply this debuff.
                int direct=__0.DirectHitEntityId;
                if(direct<=0)return;
                if(direct!=__1.EntityId){
                    if(!Battle.UnitSystem.TryGetUnit(__1.EntityId,out Squad target))return;
                    bool found=false;
                    foreach(var member in target.Members)if(member.EntityId==direct){found=true;break;}
                    if(!found)return;
                }
                strikes.Add(__1.EntityId);
            }catch(Exception e){Fail(e);}
        }
    }

    // IV stores health on a squad. Count it once when the centre or any
    // living member is inside the cloud. This includes spread-out formations.
    static bool Caught(V center,Squad other)
    {
        if(Near(center,other.Position,CloudRadius))return true;
        for(int i=0;i<other.Members.Count;i++){
            var member=other.Members[i];
            if(member.IsDead||member.IsDying)continue;
            if(Battle.UnitSystem.TryGetMemberPosition(other.EntityId,i,out var pos)&&Near(center,pos,CloudRadius))return true;
        }
        return false;
    }
    static void Burst(Death d)
    {
        foreach(var other in units){
            int id=other.EntityId;
            if(id==d.Owner||!Live(other)||!Caught(d.Center,other))continue;
            var dm=Battle.CombatSystem.GetDamageModel(other.DamageModelId);
            if(dm.CurrentHealth<=0)continue;
            if(Enemy(d.Side,other.BattleSlotId)){
                var cause=DamageCause.NonVisual(d.Owner);
                Battle.CombatSystem.ApplyNonHitDamage(other.DamageModelId,Damage,9,1,0,ref cause);
            }
            else if(Infantry(dm.Tag)&&Ally(d.Side,other.BattleSlotId)&&dm.CurrentHealth<dm.MaxHealth){
                Battle.CombatSystem.ApplyHealing(other.DamageModelId,Heal,UnitAttachmentTargeting.MainOnly);
            }
        }
    }

    static void Compute(int now)
    {
        if(tick<0)hz=Math.Max(1,SimulationConversionUtil.SecondsToTicks(1));
        tick=now;
        var system=Battle.UnitSystem;
        if(system==null)return;
        foreach(int id in strikes)
            if(system.TryGetUnit(id,out Squad t)&&Live(t)&&Armour(Battle.CombatSystem.GetTag(t.DamageModelId)))Refresh(id,true);
        strikes.Clear();
        expired.Clear();
        foreach(var pair in slows){
            if(pair.Value.Until<=tick||!system.TryGetUnit(pair.Key,out Squad t)||!Live(t)){
                Remove(pair.Value);expired.Add(pair.Key);
            }
        }
        foreach(var id in expired)slows.Remove(id);
        bool pulse=tick%Math.Max(1,hz/4)==0,regen=tick%hz==0;
        if(fallen.Count==0){
            if(!pulse&&!regen)return;
            bool any=false;
            foreach(int seat in Factory.Seats)
                if(system.GetUnitCountForBattleSlotWithIdentifier((BattleSlotId)seat,UnitKey)>0){any=true;break;}
            if(!any)return;
        }
        units.Clear();
        foreach(var key in system.GetUnitIds()){
            var u=system.GetUnit(key);
            if(Live(u))units.Add(u);
        }
        units.Sort((a,b)=>a.EntityId.CompareTo(b.EntityId));
        // Snapshot first. A chain kill always resolves at the start of the next tick.
        if(fallen.Count>0){
            var pending=fallen.Values.ToArray();fallen.Clear();
            foreach(var death in pending)Burst(death);
        }
        foreach(var u in units){
            if(u.Identifier!=UnitKey||!Live(u))continue;
            var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
            if(dm.CurrentHealth<=0)continue;
            if(regen&&dm.CurrentHealth<dm.MaxHealth){
                var living=u.GetAliveMemberCount(UnitAttachmentTargeting.MainOnly);
                if(living>0)Battle.CombatSystem.ApplyHealing(u.DamageModelId,Regen(living),UnitAttachmentTargeting.MainOnly);
            }
            if(!pulse)continue;
            var origin=u.Position;var side=u.BattleSlotId;
            foreach(var other in units){
                if(!Live(other)||other.BattleSlotId==side||!Near(origin,other.Position,AuraRadius))continue;
                if(Enemy(side,other.BattleSlotId)&&Infantry(Battle.CombatSystem.GetTag(other.DamageModelId)))Refresh(other.EntityId,false);
            }
        }
        units.Clear();
    }
    [HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
    static class Clock
    {
        static void Prefix(int __0)
        {
            if(!Factory.Active||failed||tick==__0)return;
            try{Compute(__0);}catch(Exception e){Fail(e);}
        }
    }
}
