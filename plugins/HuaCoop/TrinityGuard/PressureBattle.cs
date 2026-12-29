using System;
using System.Collections.Generic;
using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Factions;
using Pack=Il2CppSystem.Collections.Generic.List<KingArt.BattleLib.Public.Stats.StatsHandle>;
using IdList=Il2CppSystem.Collections.Generic.List<int>;

namespace TrinityGuard;

// One handle list per source. Remove only handles created by this controller.
// Reapplying the same mask never adds an extra stack.
internal sealed class Grant {
    public const string Damage="buff_adm_kastelan_protocol_protector",Aegis="buff_adm_kastelan_protocol_aegis",
        Ap2="TG5_two_ap_applications",Rapid="buff_spm_chflibruniq_rapid",
        Steel="buff_crsd_adm_unit_defense",Cross="buff_spm_termcptuniq_attach_buff",
        Fort="tls_buff_ork_warbossuniq_deflectdamage_buff",Storm="battle_slot_firing_rate_buff_sample",
        Ap="buff_adm_skimarshaluniq_attach_buff_ap",Save="buff_spm_termcptuniq_attach_buff_toughness",
        Armor="buff_crsd_sample_skill",Gamble="buff_adm_tchnoarchuniq_overload",Late=Damage;
    static string[] Line(string four,string eight)=>new[]{Damage,Aegis,Ap2,Rapid,Steel,Cross,four,eight};
    internal static readonly string[][] Creeds={Line(Fort,Storm),Line(Ap,Save),Line(Armor,Storm)};
    internal static readonly string[] Attack={Aegis,Armor,Fort,Rapid,Ap2,Late,Gamble,Cross};
    internal readonly int Id,Seat,Group;
    readonly Pack?[] slots=new Pack?[8];
    // Single component entries and multiple component entries live in distinct
    // IL2CPP catalogues. A battle-slot scoped AP buff cannot target one squad.
    // Use two independent +1 grants. Keep the actual handles for both.
    static readonly HashSet<string> reported=new(StringComparer.Ordinal);
    internal static void CheckCatalogue(){
        reported.Clear();
        var required=new SortedSet<string>(StringComparer.Ordinal);
        foreach(var line in Creeds)foreach(var name in line)required.Add(name);
        foreach(var name in Attack)required.Add(name);
        required.Remove(Ap2);required.Add(Ap);
        foreach(string name in required){
            bool ok=name==Storm
                ?Assets.Code.Data.Buff.ComponentBasedBuffData.DataByName.ContainsKey(name)
                :Assets.Code.Data.Buff.MultipleComponentBasedBuffData.DataByName.ContainsKey(name);
            if(!ok)throw new System.InvalidOperationException("Missing Trinity effect "+name);
        }
        DraftPlugin.Info("TG5 typed effects confirmed="+required.Count);
    }
    Pack Install(string name){
        var pack=new Pack();
        if(name==Storm){
            var one=Battle.BuffSystem.AddComponentBasedBuff(Id,Storm);
            if(one.IsSome)pack.Add(one.ValueOrError());
        }else if(name==Ap2){
            Battle.BuffSystem.AddMultipleBuffs(Id,Ap,pack);
            var next=new Pack();
            try{
                Battle.BuffSystem.AddMultipleBuffs(Id,Ap,next);
                for(int i=0;i<next.Count;i++)pack.Add(next[i]);
            }catch{
                if(pack.Count>0)Battle.BuffSystem.RemoveBuffs(pack);
                throw;
            }
        }else Battle.BuffSystem.AddMultipleBuffs(Id,name,pack);
        if(reported.Add(name))DraftPlugin.Info($"TG5 grant {name} handles={pack.Count}");
        return pack;
    }
    int active;
    internal Grant(int id,int seat,int group){Id=id;Seat=seat;Group=group;}
    internal void Set(int mask,string[] names){
        int changes=active^mask;
        if(changes==0)return;
        for(int j=0;j<8;j++){
            int bit=1<<j;
            if((changes&bit)==0)continue;
            if((mask&bit)!=0){
                slots[j]=Install(names[j]);active|=bit;
            }else{
                var pack=slots[j];
                if(pack!=null&&pack.Count>0)Battle.BuffSystem.RemoveBuffs(pack);
                slots[j]=null;active&=~bit;
            }
        }
    }
    internal void Release(){
        if(active!=0&&Battle.EntitySystem.ContainsEntity(Id))Set(0,Attack);
    }
}

internal sealed class Boons {
    // At 16 simulation ticks/second each player gets a single scan per
    // second, staggered over the second rather than on a render callback.
    readonly int[,] flags=new int[5,3];
    readonly int[] changes={0,-1,-1,-1,-1};
    readonly SortedDictionary<int,Grant> current=new();
    readonly List<int> remove=new(),ordered=new();
    readonly HashSet<int> seen=new();
    IdList? scratch;
    internal void Step(int tick,Seat[] seats){
        if((tick&3)!=0)return;
        int id=1+((tick>>2)&3);
        var seat=seats[id];
        if(seat.History.Count==0)return;
        if(changes[id]!=seat.History.Count){
            for(int group=0;group<3;group++)flags[id,group]=Creeds.Mask(seat,group);
            changes[id]=seat.History.Count;
        }
        if((flags[id,0]|flags[id,1]|flags[id,2])==0)return;
        scratch??=new IdList();
        seen.Clear();
        void Attach(int entity,int group) {
            int mask=flags[id,group];if(mask==0||!seen.Add(entity))return;
            if(current.TryGetValue(entity,out var old)&&old.Seat==id&&old.Group==group){
                old.Set(mask,Grant.Creeds[group]);return;
            }
            old?.Release();
            var row=current[entity]=new Grant(entity,id,group);
            row.Set(mask,Grant.Creeds[group]);
        }
        void Sort(){
            ordered.Clear();
            for(int j=0;j<scratch.Count;j++)ordered.Add(scratch[j]);
            ordered.Sort();
        }
        if(flags[id,0]!=0){
            scratch.Clear();Battle.StructureSystem.GetBattleSlotStructuresEntityIds((BattleSlotId)id,scratch);
            Sort();
            foreach(int entity in ordered)
                if(Battle.StructureSystem.IsStructure(entity,out var data)&&
                   (int)Battle.StructureSystem.GetBattleSlotId(data)==id)Attach(entity,0);
        }
        if((flags[id,1]|flags[id,2])!=0){
            scratch.Clear();Battle.UnitSystem.GetBattleSlotUnitsEntityIds((BattleSlotId)id,scratch);
            Sort();
            foreach(int entity in ordered){
                if(!Battle.UnitSystem.TryGetUnit(entity,out Unit u)||u==null||(int)u.BattleSlotId!=id||
                    u.IsMarkedForDelayedDeath||!u.IsActive||u.MemberCount<=0)continue;
                Attach(entity,u.HasVehicleMember()?2:1);
            }
        }
        remove.Clear();
        foreach(var pair in current)if(pair.Value.Seat==id&&!seen.Contains(pair.Key)){
            pair.Value.Release();remove.Add(pair.Key);
        }
        foreach(int entity in remove)current.Remove(entity);
    }
}

internal sealed partial class Siege {
    Pressures pressure;
    sealed class Foe {
        internal readonly Grant Bonus;
        internal bool Alive,Hurt;
        internal Foe(int id,int lane){Bonus=new Grant(id,5,lane);}
    }
    readonly SortedDictionary<int,Foe> column=new();
    int anchor;
    bool changed;
    void ResetPressure(int seed,int number){
        foreach(var row in column.Values)row.Bonus.Release();
        column.Clear();anchor=0;changed=false;pressure=new Pressures(seed,number);
        Say($"W{number} mutations={pressure.Flags} lane={pressure.Lane}");
    }
    void Enlist(int id,int lane){
        if(pressure.Flags==0)return;
        if(lane==pressure.Lane&&anchor==0)anchor=id;
        column.Add(id,new Foe(id,lane));changed=true;
    }
    void PulsePressure(int tick){
        if(pressure.Flags==0||(!changed&&(tick-started)%16!=0))return;
        changed=false;
        int losses=0;
        foreach(var pair in column){
            var row=pair.Value;
            row.Alive=Living(pair.Key,out float hp,out float max);
            row.Hurt=row.Alive&&hp*2<=max;
            if(!row.Alive)losses++;
        }
        bool intact=anchor>0&&column[anchor].Alive;
        foreach(var row in column.Values){
            var item=row.Bonus;
            if(!row.Alive)continue;
            item.Set(pressure.Active(item.Group,tick-started,item.Id==anchor,intact,row.Hurt,losses*2>expected),Grant.Attack);
        }
    }
}
