using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.BattleLib.Config;
using KingArt.GameLib;
using KingArt.Application;
using Assets.Code;
using Assets.Code.GameSetup;
using KingArt.GameCore;
using KingArt.OnlineServices.ClientApi.SignalR.Data;
using Kans=KillaKans.Plugin;
using Vault=Solemnace.Plugin;
using Mork=UnitFoundry.Plugin;
using Cart=MekGunz.Plugin;

namespace CoopGateCompat;

[BepInPlugin("local.dow4.coopgate","Coop Gate Compat","2.2.0")]
[BepInProcess("DawnOfWar4.exe")]
[BepInDependency("local.dow4.unitfoundry","2.0.3")]
[BepInDependency("local.orks.mekgunz","2.0.3")]
[BepInDependency("local.orks.killakans","1.2.0")]
[BepInDependency("local.necron.solemnace","1.4.1")]
public sealed class Plugin:BasePlugin
{
    static ManualLogSource log;
    static readonly Pair lifecycle=new();
    static string startingScene;
    static BattleSetup playerBattle;
    static bool ThisBattle(BattleSetup setup) => setup!=null && playerBattle!=null &&
        setup.Pointer==playerBattle.Pointer && lifecycle.Active;

    // CurrentVisibility alone defaults to Private even when there is no lobby.
    // A hosted player room is accepted whether it is private or public: the
    // host chose to start this non-ranked lobby. Matchmaking and ranked games
    // have a different setup/lobby type and never reach this decision.
    static bool Friends(GameSetupConfig config)
    {
        if(config==null || config.SetupType!=GameSetupType.Multiplayer || config.IsRankedGame)return false;
        var scene=config.Scenario;
        var settings=config.KaosManager?.Lobby?.Settings;
        return scene!=null && settings!=null && Policy.Lobby(scene.Identifier,(int)scene.ScenarioType,
            config.IsMultiplayer,config.IsRankedGame,settings.Type==LobbyType.Multiplayer);
    }

    // Both start paths may discard the lobby before the simulation is created.
    // Save the launch decision just once, before the game leaves the lobby.
    static void Capture(GameSetupService __instance)
    {
        startingScene=null;
        try{
            var cfg=__instance.CurrentSetup;
            if(Friends(cfg))startingScene=cfg.Scenario.Identifier;
            log.LogInfo("Lobby start: "+(startingScene??"not a player lobby"));
        }catch(Exception e){log.LogWarning(e);}
    }
    static void Forget() => startingScene=null;
    public override void Load()
    {
        log=Log;
        var version=Path.Combine(Paths.GameRootPath,"..","version.txt");
        if(!File.Exists(version) || !File.ReadAllText(version).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
            log.LogError("Requires Dawn of War IV 7153.120364. Friend units inactive.");
            return;
        }
        var h=new Harmony("local.dow4.coopgate");
        try{
            var setup=AccessTools.Method(typeof(Game),"SetupBattle") ?? throw new MissingMethodException("SetupBattle");
            var args=setup.GetParameters();
            if(args.Length!=9 || args[1].ParameterType!=typeof(ScenarioConfig) ||
               args[2].ParameterType!=typeof(BattlefieldConfig) || args[4].ParameterType!=typeof(BattleSetup) ||
               args[5].ParameterType!=typeof(bool) || args[5].Name!="isMultiplayerGame")
                throw new MissingMethodException("Unsupported SetupBattle signature");
            h.Patch(AccessTools.Method(typeof(ServiceGame),"CleanUp",Type.EmptyTypes),prefix:new HarmonyMethod(typeof(Plugin),nameof(End)));
            h.Patch(AccessTools.Method(typeof(Game),"UnloadBattle",Type.EmptyTypes),postfix:new HarmonyMethod(typeof(Plugin),nameof(End)));
            h.Patch(AccessTools.Method(typeof(GameSetupService),"SetupGame"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Forget)));
            h.Patch(AccessTools.Method(typeof(GameSetupService),"OnGameStarted"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Capture)));
            h.Patch(AccessTools.Method(typeof(GameSetupService),"OnGameStartedAsync"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Capture)));
            h.Patch(setup,prefix:new HarmonyMethod(typeof(Plugin),nameof(Prepare)){priority=Priority.High});
            Kans.FriendBattle=Vault.FriendBattle=ThisBattle;
            Vault.FriendLobby=Friends;
            log.LogInfo("Coop v2.2.0 ready | Game.SetupBattle | skirmish + player lobbies");
        }catch(Exception ex){log.LogError("Coop startup failed: "+ex);}
    }

    static void Prepare(Game __instance,ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5,bool __6)
    {
        playerBattle=null;
        string confirmed=startingScene;
        Forget();
        try{
            string scene=__1?.Identifier,field=__2?.Identifier;
            int mode=__4==null ? 0 : (int)__4.ScenarioModes;
            bool network=Policy.Network(mode,__5);
            if(network){
                var cfg=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
                if(cfg!=null && (cfg.KaosManager?.Lobby?.Settings!=null ||
                    cfg.SetupType!=GameSetupType.Multiplayer || cfg.IsRankedGame || cfg.Scenario?.Identifier!=confirmed))
                    confirmed=Friends(cfg)?cfg.Scenario.Identifier:null;
                if(__6)confirmed=null;
            }
            bool allowed=__instance!=null && Policy.Allowed(scene,field,mode,__5,confirmed);
            log.LogInfo($"SetupBattle scene={scene} field={field} modes={mode} network={network} lobby={confirmed} allowed={allowed}");
            lifecycle.Begin(allowed,()=>{
                Mork.Bind();
                Cart.Bind();
                Mork.StartBattle(__instance);
                Cart.StartBattle();
            },Cart.StopBattle,Mork.StopBattle);
            if(lifecycle.Active && network)playerBattle=__4;
            if(lifecycle.Active)log.LogInfo("Coop v2.2.0 ACTIVE | Morkanaut + Mek Gunz | "+scene);
        }catch(Exception e){
            log.LogError("Coop setup failed. Stop the match and compare logs. "+e);
            End();
        }
    }

    static void End()
    {
        try{
            playerBattle=null;
            if(lifecycle.Active)log.LogInfo("Coop v2.2.0 unloading production options");
            lifecycle.Stop(Cart.StopBattle,Mork.StopBattle);
        }catch(Exception e){log.LogError("Coop cleanup failed. Restart required. "+e);}
    }
}
