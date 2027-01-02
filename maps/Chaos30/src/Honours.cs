using System;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Data;

namespace ChaosGuard;

// The custom neutral builders intentionally omit veterancy. Attach one native
// track only to the entity proven by its wave script group and enemy seat.
// Never mutate UnitData, shared templates, a player army or another scenario.
internal static class Honours {
    internal const string Troop="unit_spm_intercessor_boltrifle_default";
    internal const string Captain="unit_spm_termcptuniq_default";
    internal static void Validate(){
        foreach(var row in BattleBook.Roster) {
            if(!UnitSimulationData.TryGetEntry(row.Unit,out var unit)||unit==null||unit.GetMaxHealth()!=row.HP)
                throw new InvalidOperationException("Missing or incompatible definition "+row.Unit);
        }
        foreach(string model in new[]{Troop,Captain}){
            if(!UnitSimulationData.TryGetEntry(model,out var source)||source?.VeterancySimulationData==null)
                throw new InvalidOperationException("Missing veterancy "+model);
        }
    }
    internal static bool Valid(string key,int wave,int lane,bool boss){
        foreach(var row in BattleBook.Roster){
            if(row.Unit!=key)continue;
            if(row.Boss!=boss||wave<1||wave>30||lane<0||lane>2)return false;
            if(wave==30)return row.Faction==lane;
            return !boss&&row.Faction<=(wave-1)/10;
        }
        return false;
    }
    internal static bool Rank(Unit unit,int goal,bool captain,out int rank){
        rank=-1;
        if((int)unit.BattleSlotId!=5||goal<0||goal>10)return false;
        int id=unit.EntityId;var system=Battle.VeterancySystem;
        if(!system.HasVeterancy(id,out var veteran)){
            if(!UnitSimulationData.TryGetEntry(captain?Captain:Troop,out var donor)||donor?.VeterancySimulationData==null)return false;
            var handle=unit.StatsHandle;
            veteran=system.CreateVeterancy(id,unit.DamageModelId,ref handle,donor.VeterancySimulationData);
            unit.VeterancyId=veteran;
            if(!system.HasVeterancy(id,out veteran))return false;
        }
        if(!system.TryGetLevel(veteran,out rank,out var max)||max<goal)return false;
        if(rank<goal) {
            system.SetToLevel(id,goal);
            if(!system.TryGetLevel(veteran,out rank,out max))return false;
        }
        return rank>=goal;
    }
}
