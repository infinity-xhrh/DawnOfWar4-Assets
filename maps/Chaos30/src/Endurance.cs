using System;
using System.Collections.Generic;
using KingArt.BattleLib;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Entities;
using UnitData=KingArt.Data.UnitData;
using Squad=KingArt.BattleLib.Entities.Unit;

namespace ChaosGuard;

// Only edit the already cloned neutral model definitions during this scenario.
// Save the exact fields and restore on a new battle, clean-up, abort or unload.
internal static class Endurance {
    sealed record Change(string Key,ModelSimulationData? Man,VehicleSimulationData? Machine,int Before,int After){
        internal void Set(int hp){
            if(Man!=null)Man._maxHealth=hp;
            else Machine!._maxHealth=hp;
        }
    }
    static readonly List<Change> changes=new();
    static readonly HashSet<int> promoted=new();
    sealed record Card(string Id,string Name,string FullBefore,string FullAfter,string MemberBefore,string MemberAfter);
    static volatile Card[] cards=Array.Empty<Card>();
    // The source unit plugins also include flavour text with numbers baked in.
    // Use the new field value only in these exact unit descriptions.
    public static void Text(string __0,ref string __result){
        if(!Readiness.Armed||__0==null||__result==null||!__result.Contains("总生命 ",StringComparison.Ordinal))return;
        foreach(var card in cards){
            if(!__0.Contains(card.Id,StringComparison.Ordinal)&&!__0.Contains(card.Name,StringComparison.Ordinal))continue;
            __result=__result.Replace(card.FullBefore,card.FullAfter,StringComparison.Ordinal)
                .Replace(card.MemberBefore,card.MemberAfter,StringComparison.Ordinal);
            return;
        }
    }
    static bool Private(string key)=>key.StartsWith("md_skv_",StringComparison.Ordinal)||
        key.StartsWith("md_nrv_",StringComparison.Ordinal)||key.StartsWith("veh_nrv_",StringComparison.Ordinal)||
        key.StartsWith("md_neutral_",StringComparison.Ordinal)||key=="neutral_bloodthirster"||
        key is "c30_greatuncleanone" or "md_c30_plaguemarines_bolter" or "md_c30_plaguemarines_launcher";
    internal static void Enter(){
        if(changes.Count!=0||BattleBook.Balance.Length!=20)throw new InvalidOperationException("Cannot start roster");
        var text=new List<Card>();var plan=new List<Change>();var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in BattleBook.Balance){
            var u=UnitData.DataByName[row.Unit];
            if(u==null||u.Identifier!=row.Unit||!string.IsNullOrEmpty(u.BaseUnitIdentifier)||
               u.Faction!=Faction.Neutral||u.SimulationData.GetMaxHealth()!=row.Before*row.Members)
                throw new InvalidOperationException("Not a private neutral squad: "+row.Unit);
            int count=0;
            void Plan(string key,int amount,ModelSimulationData? man,VehicleSimulationData? vehicle){
                if(!Private(key)||!names.Add(key)||amount<1||(man?.MaxHealth??vehicle!.MaxHealth)!=row.Before)
                    throw new InvalidOperationException("Unexpected member "+key);
                text.Add(new Card(row.Unit,key,"总生命 "+row.Before*row.Members+"，",
                    row.Goal==0?"基础总生命 "+row.Health*row.Members+"，":"终战生命上限 "+row.Goal+"，",
                    "每人 "+row.Before+" 生命","每人 "+row.Health+" 基础生命"));
                count+=amount;plan.Add(new Change(key,man,vehicle,row.Before,row.Health));
            }
            if(u.Models!=null)foreach(var slot in u.Models)
                if(slot.Amount>0)Plan(slot.Model.Identifier,slot.Amount,slot.Model.SimulationData,null);
            if(u.Vehicles!=null)foreach(var slot in u.Vehicles)
                if(slot.Amount>0)Plan(slot.Vehicle.Identifier,slot.Amount,null,slot.Vehicle.SimulationData);
            if(count!=row.Members||row.Health<row.Before||row.Goal!=0&&row.Goal!=row.Health*4)
                throw new InvalidOperationException("Unexpected roster count or balance "+row.Unit);
        }
        if(plan.Count!=21)throw new InvalidOperationException("Expected 21 unique member definitions");
        foreach(var patch in plan){changes.Add(patch);patch.Set(patch.After);}
        foreach(var row in BattleBook.Balance){
            if(!UnitSimulationData.TryGetEntry(row.Unit,out var u)||u.GetMaxHealth()!=row.Health*row.Members)
                throw new InvalidOperationException("Health readback failed "+row.Unit);
        }
        cards=text.ToArray();
        Aftermath.Enter(names);
        DraftPlugin.Info($"C30 neutral data {BattleBook.Balance.Length} squads, {plan.Count} unique members. Field HP checked.");
    }
    internal static void Chief(Squad u,int lane){
        // Final-wave HP comes entirely from the private definition and the
        // native tier 5 / rank 10 multipliers. No health writing during combat.
        if((int)u.BattleSlotId!=5 || lane<0||lane>=3||!promoted.Add(u.EntityId))
            throw new InvalidOperationException("Duplicate or invalid boss");
        foreach(var row in BattleBook.Balance)
            if(row.Unit==u.Identifier&&row.Goal==ChiefVitals.Target(lane)&&row.Health*4==row.Goal)return;
        throw new InvalidOperationException("Incorrect lane or chief health profile");
    }
    internal static void Restore(){
        cards=Array.Empty<Card>();promoted.Clear();
        if(changes.Count==0)return;
        int reverted=0;
        foreach(var patch in changes)try{patch.Set(patch.Before);reverted++;}
        catch(Exception e){DraftPlugin.Warn("C30 restore "+patch.Key+" "+e.Message);}
        DraftPlugin.Info($"C30 restored {reverted}/{changes.Count} private models");
        changes.Clear();
    }
}
