using KingArt.BattleLib.BattlePlan;
namespace HuaCoop;

// Scenario-local, same number of spawns, no alternate spawn API. The stock
// groups, spawn points, delays, route orders and wave end conditions survive.
internal static class Reserves {
    internal const string Map="Highlands_PrismSite_Custom_Trinity";
    const string K="unit_ork_kommando_default", T="unit_ork_tankbustas_default",
        M="unit_ork_maddread_default", P="unit_spm_imperialpaladin_default", S="unit_spm_solaria_default";
    internal readonly record struct Rule(int Wave,int Id,string Old,string Next);
    internal static readonly Rule[] Orders={
        new(3,108477,"unit_ork_shootaboy_shoota_default",K),
        new(4,108518,"unit_ork_flashgitz_snazzgun_default",T),
        new(6,108588,"unit_ork_deffdread_bigshoota_default",M),
        new(7,108632,"unit_ork_flashgitz_snazzgun_default",T),
        new(8,108661,"unit_ork_deffdread_bigshoota_default",M),
        new(10,108753,"unit_adm_knightcastellan_standard_default",P),
        new(10,108761,"unit_adm_knightcastellan_standard_default",S),
        new(12,108828,"unit_nec_deathmark_disintegrator_default",K),
        new(12,108846,"unit_ork_flashgitz_snazzgun_default",T),
        new(14,108935,"unit_ork_deffdread_bigshoota_default",M),
        new(15,108966,"unit_ork_deffdread_bigshoota_default",M),
        new(15,108981,"unit_ork_deffdread_bigshoota_default",M),
        new(16,109015,"unit_ork_gunwagon_kannon_default",S),
        new(17,109081,"unit_ork_stormboy_choppa_default",K),
        new(17,109093,"unit_ork_deffdread_bigshoota_default",M),
        new(19,109180,"unit_adm_knightcastellan_standard_default",S),
        new(19,109172,"unit_ork_meganob_kustomshoota_default",P),
        new(20,109209,"unit_adm_ironstrider_cognisauto_default",P),
        new(20,109219,"unit_ork_flashgitz_snazzgun_default",S)
    };
    static readonly List<(IdentifierWaveSpawnScriptingConfig Node,Rule Change)> applied=new();
    internal static void Begin(BattlePlanConfig plan) {
        if(plan?.Identifier!=Map)throw new InvalidDataException("Unexpected Trinity battle plan");
        var waves=plan.Data.WaveSequences[0].Waves;
        if(waves.Count!=20)throw new InvalidDataException("Expected 20 waves");
        var pending=new List<(IdentifierWaveSpawnScriptingConfig Node,Rule Change)>();
        foreach(var r in Orders){
            if(!UnitSimulationData.HasEntry(r.Next))throw new InvalidDataException("缺少围城联军 "+r.Next);
            var groups=waves[r.Wave-1].WaveGroups;
            int hits=0;
            for(int j=0;j<groups.Count;j++){
                var group=groups[j].Cast<UnitWaveGroupConfig>();
                var spawns=group.WaveSpawns.Value;
                for(int i=0;i<spawns.Count;i++){
                    var item=spawns[i].Cast<IdentifierWaveSpawnScriptingConfig>();
                    if(item.SUID!=r.Id)continue;
                    if(item.UnitIdentifier!=r.Old||group.Identifier[5]!='E')throw new InvalidDataException("Unexpected original "+r.Id);
                    pending.Add((item,r));hits++;
                }
            }
            if(hits!=1)throw new InvalidDataException("Spawn count mismatch "+r.Id);
        }
        foreach(var pair in pending){
            applied.Add(pair);pair.Node.UnitIdentifier=pair.Change.Next;
        }
        Plugin.Msg.LogInfo($"围城联军已就绪，原位替换 {applied.Count} 支部队");
    }
    internal static void End(){
        for(int i=applied.Count-1;i>=0;i--){
            var p=applied[i];
            try{if(p.Node.UnitIdentifier==p.Change.Next)p.Node.UnitIdentifier=p.Change.Old;}
            catch(Exception e){Plugin.Msg.LogWarning("还原联军配置 "+e.GetType().Name);}
        }
        applied.Clear();
    }
}
