using System;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Systems;

namespace TrinityGuard;

// Per-entity only. The original campaign definition is shared with other maps.
internal static class Honours {
    internal const string Lion="unit_spm_primarch_lion";
    // The original single-boss mission grants its entire army a +100% HP
    // passive. Retire only that instance on each of the three wave actors.
    // Slot, group and identifier are checked in Siege.Spawn before entry.
    internal static void Command(Unit unit,int lane){
        var sys=Battle.AbilitySystem;
        int id=unit.EntityId;
        bool Remove(string ability){
            for(int k=(int)AbilityType.Buff;k<=(int)AbilityType.Retreat;k++){
                var type=(AbilityType)k;
                if(sys.HasAbility(type,id,ability,out var key,true))
                    return sys.RemoveAbility(type,key);
            }
            return false;
        }
        bool army=Remove("abi_spm_primarch_c04m14_boost_allies");
        if(!army)DraftPlugin.Warn($"TG5 commander {id} campaign order was not present.");
        if(lane==1)return; // Lion retains his own combat kit.
        bool cry=Remove("abi_spm_lion_battlecry");
        bool charge=Remove("abi_spm_lion_charge");
        DraftPlugin.Info($"TG5 W20 commander {id} distinct orders: army={army} cry={cry} charge={charge}");
    }
    internal static bool Rank(Unit unit,int goal,bool captain,out int rank) {
        rank=-1;
        int id=unit.EntityId;
        var system=Battle.VeterancySystem;
        if(!system.HasVeterancy(id,out var veteran)) {
            if(!captain || unit.Identifier!=Lion)return false;
            if(!UnitSimulationData.TryGetEntry("unit_spm_termcptuniq_default",out var hero)||
               hero?.VeterancySimulationData==null)return false;
            var handle=unit.StatsHandle;
            veteran=system.CreateVeterancy(id,unit.DamageModelId,ref handle,hero.VeterancySimulationData);
            unit.VeterancyId=veteran;
            if(!system.HasVeterancy(id,out veteran))return false;
        }
        if(!system.TryGetLevel(veteran,out rank,out var max))return false;
        if(rank<goal) {
            system.SetToLevel(id,Math.Min(goal,max));
            if(!system.TryGetLevel(veteran,out rank,out max))return false;
        }
        return rank>=goal;
    }
}
