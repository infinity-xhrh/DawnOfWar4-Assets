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
global using static KhorneUnits.Plugin;
using Assets.Code.GameSetup;
using BepInEx.Unity.IL2CPP;
using CoopGateCompat;
using KingArt.Application;
using KingArt.OnlineServices.ClientApi.SignalR.Data;

namespace KhorneUnits;

[BepInPlugin(Id,"KhorneUnits","1.2.1")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin : BasePlugin
{
    internal const string Id="local.neutral.khorneunits";
    public const string Skarbrand="unit_neutral_skarbrand_default";
    public const string Chosen="unit_neutral_khorne_chosen_default";
    public const string Bloodletters="unit_neutral_bloodletters_default";
    internal static string Folder=>Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
    internal static BepInEx.Logging.ManualLogSource Msg;
    internal static void Info(object text)=>Msg.LogInfo(text);
    static string starting;
    Harmony hooks;

    static bool Private(GameSetupConfig cfg)
    {
        if(cfg==null || cfg.SetupType!=GameSetupType.Multiplayer || cfg.IsRankedGame)return false;
        var scene=cfg.Scenario;
        var lobby=cfg.KaosManager?.Lobby?.Settings;
        return scene!=null && lobby!=null && Policy.Lobby(scene.Identifier,(int)scene.ScenarioType,
            cfg.IsMultiplayer,cfg.IsRankedGame,lobby.Type==LobbyType.Multiplayer,lobby.Visibility==LobbyVisibility.Private);
    }
    // The native lobby can be disposed by the time the battle is constructed.
    static void Capture(GameSetupService __instance)
    {
        Forget();
        try{
            var cfg=__instance.CurrentSetup;
            if(Private(cfg))starting=cfg.Scenario.Identifier;
        }catch(Exception e){Msg.LogWarning(e);}
    }
    static void Forget()=>starting=null;
    static void End(){Forget();Factory.Stop();}
    static void Prepare(ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5,bool __6)
    {
        var confirmed=starting;
        Forget();
        try
        {
            Factory.Stop();
            if(__4==null)return;
            int modes=(int)__4.ScenarioModes;
            bool network=Policy.Network(modes,__5);
            if(network)
            {
                var cfg=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
                if(cfg!=null && (cfg.KaosManager?.Lobby?.Settings!=null || cfg.SetupType!=GameSetupType.Multiplayer ||
                   cfg.IsRankedGame || cfg.Scenario?.Identifier!=confirmed))
                    confirmed=Private(cfg)?cfg.Scenario.Identifier:null;
                if(__6)confirmed=null;
            }
            if(!Policy.Allowed(__1?.Identifier,__2?.Identifier,modes,__5,confirmed))return;
            // A scenario can supply these units to the neutral slot. No
            // player's faction, tech, loadout or chosen hero is read or changed.
            var slots=new SortedSet<int>{0};
            foreach(var slot in __4.Slots)slots.Add((int)slot.BattleSlotId);
            Factory.Start(slots.ToArray());
            ReadyBlades.Active=Factory.Active&&__1.Identifier=="Highlands_PrismSite_Custom_Chaos30";
            Info($"Active on {__1.Identifier} | network={network} | slots={string.Join(",",slots)} | neutral definition only");
        }
        catch(Exception e){Msg.LogError(e);Factory.Stop();}
    }
    public override void Load()
    {
        Msg=Log;
        string version=Path.Combine(Paths.GameRootPath,"..","version.txt");
        if(!File.Exists(version)||!File.ReadAllText(version).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
            Msg.LogWarning("KhorneUnits inactive, expected 7153.120364");return;
        }
        hooks=new Harmony(Id);
        try
        {
            var setup=AccessTools.Method(typeof(Game),"SetupBattle")??throw new MissingMethodException("SetupBattle");
            var p=setup.GetParameters();
            if(p.Length!=9 || p[1].ParameterType!=typeof(ScenarioConfig) || p[2].ParameterType!=typeof(BattlefieldConfig) ||
               p[4].ParameterType!=typeof(BattleSetup) || p[5].Name!="isMultiplayerGame" || p[6].ParameterType!=typeof(bool))
                throw new MissingMethodException("Unexpected SetupBattle signature");
            hooks.PatchAll(typeof(Plugin).Assembly);
            void Hook(Type type,string key,string method)
            {
                var m=AccessTools.Method(type,key)??throw new MissingMethodException(key);
                hooks.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),method));
            }
            Hook(typeof(GameSetupService),"SetupGame",nameof(Forget));
            Hook(typeof(GameSetupService),"OnGameStarted",nameof(Capture));
            Hook(typeof(GameSetupService),"OnGameStartedAsync",nameof(Capture));
            Hook(typeof(Game),"UnloadBattle",nameof(End));
            Hook(typeof(ServiceGame),"CleanUp",nameof(End));
            hooks.Patch(setup,prefix:new HarmonyMethod(typeof(Plugin),nameof(Prepare)){priority=Priority.Last-81});
            Voices.Hook(hooks);
            Info("KhorneUnits 1.2.1 ready | battle voices | skirmish + private player lobbies | no faction assignments");
        }
        catch(Exception e){Msg.LogError(e);hooks.UnpatchSelf();}
    }
    public override bool Unload(){End();hooks?.UnpatchSelf();return true;}
}
