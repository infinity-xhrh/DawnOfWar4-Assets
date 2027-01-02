using System;
using System.IO;
using System.Security.Cryptography;
using Assets.Code;
using Assets.Code.GameSetup;
using BepInEx;
using HarmonyLib;
using KingArt.Application;
using KingArt.BattleLib.Config;
using KingArt.GameCore;
using KingArt.GameLib;
using KingArt.OnlineServices.ClientApi.SignalR.Data;

namespace ChaosGuard;

// Restrict this map to the two modes accepted by all six unit builders.
// Neither readiness nor presence of any decoded artwork is consulted here.
internal static class Readiness {
    internal static volatile bool Armed;
    static bool startPrivate,installed;
    static bool Integrity(){
        try{
            foreach(var r in BattleBook.Required){
                var path=Path.Combine(Paths.PluginPath,r.File);
                if(!File.Exists(path)||Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))!=r.Sha)
                    throw new InvalidDataException("版本或文件不符 "+r.File);
            }
            return true;
        }catch(Exception e){DraftPlugin.Error("C30 installation: "+e.Message);return false;}
    }
    static bool Private(GameSetupConfig cfg){
        if(cfg==null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame||!cfg.IsMultiplayer||
            cfg.Scenario?.Identifier!=DraftPlugin.Map||!((int)cfg.Scenario.ScenarioType is 10 or 11))return false;
        var lobby=cfg.KaosManager?.Lobby?.Settings;
        return lobby!=null&&lobby.Type==LobbyType.Multiplayer&&lobby.Visibility==LobbyVisibility.Private;
    }
    internal static bool Allowed(GameSetupConfig cfg)=>installed&&cfg!=null&&!cfg.IsRankedGame&&
        cfg.Scenario?.Identifier==DraftPlugin.Map&&((cfg.SetupType==GameSetupType.Skirmish&&!cfg.IsMultiplayer)||Private(cfg));
    private static void Forget()=>startPrivate=false;
    static void Capture(GameSetupService __instance){
        startPrivate=false;
        try{startPrivate=Private(__instance.CurrentSetup);}catch(Exception e){DraftPlugin.Warn("C30 room: "+e.Message);}
    }
    static bool Guard(ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5,bool __6){
        Armed=false;
        bool wasPrivate=startPrivate;Forget();
        if(__1?.Identifier!=DraftPlugin.Map)return true;
        try{
            if(!installed||__2?.Identifier!=DraftPlugin.Map||__4==null)throw new InvalidDataException("Missing map data");
            int modes=(int)__4.ScenarioModes;
            if(modes is not (9 or 10 or 11))throw new InvalidDataException("Wrong game mode");
            bool online=__5||(modes&2)!=0;
            if(online){
                var cfg=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
                if(cfg!=null&&(cfg.KaosManager?.Lobby?.Settings!=null||cfg.SetupType!=GameSetupType.Multiplayer||
                    cfg.IsRankedGame||cfg.Scenario?.Identifier!=DraftPlugin.Map))wasPrivate=Private(cfg);
                if(!wasPrivate||__6)throw new InvalidDataException("Private new battles only");
            }
            // Runs after the six registered factories, before the battle
            // instance is created. The whole roster is checked in fixed order.
            Honours.Validate();
            Endurance.Enter();
            Armed=true;
            DraftPlugin.Info($"C30 registered {BattleBook.Roster.Length} profiles; two native veteran tracks; online={online}.");
            Board.RequestWarmup();
            return true;
        }catch(Exception e){Release();DraftPlugin.Error("C30 blocked before battle: "+e);return false;}
    }
    internal static void Release(){
        Armed=false;Aftermath.Leave();Endurance.Restore();ChiefVitals.Reset();
    }
    internal static void Install(Harmony h){
        installed=Integrity();
        var localize=AccessTools.Method(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString");
        if(localize!=null)h.Patch(localize,postfix:new HarmonyMethod(typeof(Endurance),nameof(Endurance.Text)));
        void Hook(Type type,string name,string method,int order=Priority.Normal){
            h.Patch(AccessTools.Method(type,name)??throw new MissingMethodException(name),
                prefix:new HarmonyMethod(typeof(Readiness),method){priority=order});
        }
        Hook(typeof(GameSetupService),"SetupGame",nameof(Forget));
        Hook(typeof(GameSetupService),"OnGameStarted",nameof(Capture));
        Hook(typeof(GameSetupService),"OnGameStartedAsync",nameof(Capture));
        Hook(typeof(Game),"SetupBattle",nameof(Release),Priority.First+220);
        Hook(typeof(Game),"UnloadBattle",nameof(Release),Priority.First+220);
        Hook(typeof(ServiceGame),"CleanUp",nameof(Release),Priority.First+220);
        Hook(typeof(Game),"SetupBattle",nameof(Guard),Priority.Last-220);
    }
}
