global using BepInEx;
global using HarmonyLib;
global using KingArt.GameCore;
global using KingArt.GameLib;
global using KingArt.BattleLib.Config;
global using KingArt.BattleLib;
global using KingArt.BattleLib.Data;
global using KingArt.BattleLib.Combat;
global using KingArt.Data;
global using Assets.Code;
global using UnityEngine;
global using U=UnityEngine.Object;
global using static NurgleReserve.Plugin;
using BepInEx.Unity.IL2CPP;
using KingArt.Application;
using Assets.Code.GameSetup;
using KingArt.OnlineServices.ClientApi.SignalR.Data;
namespace NurgleReserve;

[BepInPlugin(Id,"Nurgle Reserve",Roster.Version)]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin:BasePlugin {
    internal const string Id="local.reserve.nurgle";
    internal static string Folder { get; private set; }
    internal static BepInEx.Logging.ManualLogSource Msg;
    internal static void Info(object text)=>Msg.LogInfo(text);
    internal static bool Active { get; private set; }
    internal static bool C30;
    static string starting;
    static Harmony patches;
    static bool Private(GameSetupConfig cfg){
        if(cfg==null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame)return false;
        var scene=cfg.Scenario;var lobby=cfg.KaosManager?.Lobby?.Settings;
        return scene!=null&&lobby!=null&&Policy.Lobby(scene.Identifier,(int)scene.ScenarioType,cfg.IsMultiplayer,cfg.IsRankedGame,
            lobby.Type==LobbyType.Multiplayer,lobby.Visibility==LobbyVisibility.Private);
    }
    static void Capture(GameSetupService __instance){
        starting=null;
        try{var c=__instance.CurrentSetup;if(Private(c))starting=c.Scenario.Identifier;}
        catch(Exception e){Msg.LogWarning(e.Message);}
    }
    static void Forget()=>starting=null;
    static void Prepare(ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5,bool __6){
        var saved=starting;
        End();
        if(__4==null)return;
        int modes=(int)__4.ScenarioModes;
        if(Policy.Network(modes,__5)){
            var cfg=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
            if(cfg!=null&&(cfg.KaosManager?.Lobby?.Settings!=null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame||cfg.Scenario?.Identifier!=saved))
                saved=Private(cfg)?cfg.Scenario.Identifier:null;
            if(__6)saved=null;
        }
        if(!Policy.Allowed(__1?.Identifier,__2?.Identifier,modes,__5,saved))return;
        try{
            // No slot is queried or modified. No producer, deck, AI pool, or spawn command.
            Factory.RegisterAll();
            C30=__1.Identifier=="Highlands_PrismSite_Custom_Chaos30";
            Active=true;
            Info("Six unowned definitions ready. No roster assignments. "+__1.Identifier);
        }catch(Exception e){
            End();Msg.LogError("Invalid unit definitions. Stop the test. "+e);
            throw;
        }
    }
    static void End(){Active=false;C30=false;Forget();Theatre.Clear();}
    public override bool Unload(){End();patches?.UnpatchSelf();return true;}
    public override void Load(){
        Msg=Log;Folder=Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
        string version=Path.Combine(Paths.GameRootPath,"..","version.txt");
        if(!File.Exists(version)||!File.ReadAllText(version).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
            Msg.LogWarning("Requires the 7153.120364 game data layout.");return;
        }
        Roster.Validate();
        var h=patches=new Harmony(Id);
        try{
            var args=AccessTools.Method(typeof(Game),"SetupBattle")?.GetParameters();
            if(args?.Length!=9||args[4].ParameterType!=typeof(BattleSetup)||args[5].Name!="isMultiplayerGame"||args[6].ParameterType!=typeof(bool))
                throw new MissingMethodException("Game.SetupBattle layout");
            h.PatchAll(typeof(Plugin).Assembly);
            void Hook(Type t,string name,string method,int order=Priority.Normal){
                var m=AccessTools.Method(t,name)??throw new MissingMethodException(name);
                h.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),method){priority=order});
            }
            Hook(typeof(GameSetupService),"SetupGame",nameof(Forget));
            Hook(typeof(GameSetupService),"OnGameStarted",nameof(Capture));
            Hook(typeof(GameSetupService),"OnGameStartedAsync",nameof(Capture));
            Hook(typeof(Game),"UnloadBattle",nameof(End));
            Hook(typeof(ServiceGame),"CleanUp",nameof(End));
            Hook(typeof(Game),"SetupBattle",nameof(Prepare),Priority.Last-82);
            Info("Nurgle Reserve "+Roster.Version+" | definitions only");
        }catch(Exception e){h.UnpatchSelf();Msg.LogError(e);throw;}
    }
}

// For a future scripted scenario. This is a local presentation hint only.
public static class Reserve {
    public static bool Ready=>Plugin.Active;
    public static UnitData Lookup(string key){
        var p=Roster.Find(key);
        return Ready&&p!=null&&UnitData.DataByName.TryGetValue(p.UnitId,out var u)?u:null;
    }
    public static void PreloadArt(string key){
        if(Ready&&Roster.Find(key) is {} p)Theatre.Request(p.Key,true);
    }
}
