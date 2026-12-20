using System;
using HarmonyLib;
using Assets.Code;
using Assets.Code.GameSetup;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Config.OperatorConfigs;
using KingArt.BattleLib.Factions;
namespace TrinityGuard;

// A defence map has a wave owner, not a fifth lobby user. Only consider
// this map and the real, active, hidden opponent recorded in its scenario.
// Leave readiness, user count, slot occupancy and all network code to the game.
internal static class OathRoom {
    private static bool logged,failed;
#if OATH_TEST
    private const string Map="Highlands_PrismSite_Custom_EclipseQA";
#else
    private const string Map="Highlands_PrismSite_Custom_Trinity";
#endif
    internal static void Setup(Harmony h) {
        void After(string method,string target) {
            var m=AccessTools.Method(typeof(GameSetupConfig),method)??throw new MissingMethodException(method);
            h.Patch(m,postfix:new HarmonyMethod(typeof(OathRoom),target));
        }
        After("HasTwoOpposingTeams",nameof(CountWaves));
        var m=AccessTools.Method(typeof(KingArt.GameLib.Game),"SetupBattle")??throw new MissingMethodException("SetupBattle");
        h.Patch(m,prefix:new HarmonyMethod(typeof(OathRoom),nameof(Prepare)){priority=Priority.Last});
        DraftPlugin.Info("TG5 four-seat defence lobby enabled.");
    }
    private static bool Match(GameSetupConfig cfg){
        return cfg!=null&&(cfg.SetupType==GameSetupType.Skirmish||cfg.SetupType==GameSetupType.Multiplayer)&&
            !cfg.IsRankedGame&&cfg.Scenario?.Identifier==Map;
    }
    private static void Problem(Exception e) {
        if(failed)return;
        failed=true;DraftPlugin.Warn("TG5 room layout "+e);
    }
    private static bool Layout(ScenarioConfig scenario) {
        var enemy=scenario.GetBattleSlotByID((BattleSlotId)5);
        if(enemy==null||enemy.IsPlayable||!enemy.Active||!enemy.HideInScenarioSetUpWindow||(int)enemy.ChosenTeam!=2||!enemy.UseAsEnemyOverrides)return false;
        for(int i=1;i<=4;i++){
            var c=scenario.GetBattleSlotByID((BattleSlotId)i);
            if(c==null||!c.Active||!c.IsPlayable||c.HideInScenarioSetUpWindow||(int)c.ChosenTeam!=1)return false;
        }
        return true;
    }
    private static bool TwoSides(GameSetupConfig cfg) {
        if(!Layout(cfg.Scenario))return false;
        int defenders=0;
        var rows=cfg.SetupSlots;
        for(int j=0;j<rows.Count;j++){
            var row=rows[j];
            var d=row.DefaultConfig;
            int id=(int)d.BattleSlotId;
            if(id<1)continue;
            if(id==5){if(d.IsPlayable||!d.HideInScenarioSetUpWindow)return false;continue;}
            if(id>4||row.BattleSetup==null||(int)row.BattleSetup.ChosenTeam!=1||row.IsFree)return false;
            defenders|=1<<(id-1);
        }
        return defenders==15;
    }
    private static void CountWaves(GameSetupConfig __instance,ref bool __result,ref string __0){
        try {
            if(__result||!Match(__instance)||!TwoSides(__instance))return;
            if(!logged){DraftPlugin.Info("TG5 team 1 has four defenders. Team 2 uses the scripted wave owner, slot 5.");logged=true;}
            __0=string.Empty;__result=true;
        }catch(Exception e){Problem(e);}
    }
    // The game creates its operator list after GetBattleSetup. A hidden wave slot
    // can be present in the scenario but omitted from that final participant list.
    // Only supply the missing scripted AI. Do not change any lobby users.
    private static void Prepare(ScenarioConfig __1,BattleSetup __4,bool __5,bool __6) {
        if(__1==null||__1.Identifier!=Map||__4==null)return;
        try {
            if(!Layout(__1))return;
            var ops=__4.OperatorsConfig?.Operators;
            if(ops==null){DraftPlugin.Warn("TG5 no operator list");return;}
            int seen=0,maxId=0;
            string text=$"TG5 match online={__5} save={__6} operators";
            for(int j=0;j<ops.Count;j++) {
                var op=ops[j];
                int id=(int)op.BattleSlotId;
                text+=$" [{op.Id} -> {id}]";
                maxId=Math.Max(maxId,op.Id);
                if(id>0&&id<=5)seen|=1<<(id-1);
            }
            DraftPlugin.Info(text);
            if(seen!=15||ops.Count!=4)return;
            var rows=__4.Slots;
            BattleSetup.Slot? enemy=null;
            int defenses=0;
            for(int j=0;j<rows.Count;j++) {
                var slot=rows[j];int id=(int)slot.BattleSlotId;
                if(id<=0)continue;
                if(id<=4&&(int)slot.ChosenTeam==1)defenses|=1<<(id-1);
                else if(id==5&&(int)slot.ChosenTeam==2)enemy=slot;
                else return;
            }
            if(enemy==null||defenses!=15)return;
            var owner=new AIOperatorConfig {
                Id=checked(maxId+1),BattleSlotId=(BattleSlotId)5,PlayerName="棱镜军势",
                AIType=AIType.Scripted,AIDifficulty=AIDifficulty.Easy
            };
            ops.Add(owner);
            enemy.AIType=AIType.Scripted;
            enemy.AIDifficulty=AIDifficulty.Easy;
            var cfg=__1.GetBattleSlotByID((BattleSlotId)5);
            cfg.AssignedPlayerId=owner.Id;
            DraftPlugin.Info($"TG5 assigned wave opponent {owner.Id} -> 5, total {ops.Count}.");
            Board.RequestWarmup();
        }catch(Exception e){Problem(e);}
    }
}
