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
global using static Kommandos.Plugin;
using BepInEx.Unity.IL2CPP;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Factions;

namespace Kommandos;
using KingArt.Application;
using Assets.Code.GameSetup;
using CoopGateCompat;
using KingArt.OnlineServices.ClientApi.SignalR.Data;

[BepInPlugin(Id,"Kommandos","1.0.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin:BasePlugin {
 internal const string Id="local.orks.kommandos";
 internal const string UnitKey="unit_ork_kommando_default",Boy="md_ork_kommando_speshulshoota";
 internal const string Stock="unit_ork_shootaboy_shoota_default",Yard="bdg_ork_production1_s1";
 internal const string Shotgun="wpn_ork_kommando_speshulshoota",Blade="wpn_ork_kommando_bayonet";
 internal static string Folder=>Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
 internal static BepInEx.Logging.ManualLogSource Msg;
 internal static void Info(object item)=>Msg.LogInfo(item);
 static string starting;
 static bool Friends(GameSetupConfig cfg){
  if(cfg==null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame)return false;
  var s=cfg.Scenario;var lobby=cfg.KaosManager?.Lobby?.Settings;
  return s!=null&&lobby!=null&&Policy.Lobby(s.Identifier,(int)s.ScenarioType,cfg.IsMultiplayer,cfg.IsRankedGame,
      lobby.Type==LobbyType.Multiplayer,lobby.Visibility==LobbyVisibility.Private);
 }
 static void Capture(GameSetupService __instance){
  starting=null;
  try{var cfg=__instance.CurrentSetup;if(Friends(cfg))starting=cfg.Scenario.Identifier;}
  catch(Exception e){Msg.LogWarning(e);}
 }
 static void Forget()=>starting=null;
 static void Prepare(ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5,bool __6){
  var confirmed=starting;Forget();
  try{
   Factory.Stop();
   if(__4==null)return;
   int modes=(int)__4.ScenarioModes;
   if(Policy.Network(modes,__5)){
    var cfg=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
    if(cfg!=null&&(cfg.KaosManager?.Lobby?.Settings!=null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame||cfg.Scenario?.Identifier!=confirmed))
     confirmed=Friends(cfg)?cfg.Scenario.Identifier:null;
    if(__6)confirmed=null;  // Network save, no fresh private lobby.
   }
   if(!Policy.Allowed(__1?.Identifier,__2?.Identifier,modes,__5,confirmed))return;
   var seats=new SortedSet<int>();
   foreach(var slot in __4.Slots)if(slot.ChosenFaction==Faction.Ork)seats.Add((int)slot.BattleSlotId);
   if(seats.Count==0)return;
   Info($"Ork slots {string.Join(",",seats)} on {__1.Identifier}");
#if DEBUG
   if(Trial.on&&!__5&&modes==9){
    int start=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
    Factory.Start(seats.ToArray());Factory.Stop();
    if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=start)throw new Exception("Yard rollback failed");
    Info("Yard registration cycle clean");
   }
#endif
   Factory.Start(seats.ToArray());
  }catch(Exception e){Msg.LogError(e);Factory.Stop();}
 }
 static void End(){Factory.Stop();Forget();}
 public override void Load(){
  Msg=Log;
  var version=Path.Combine(Paths.GameRootPath,"..","version.txt");
  if(!File.Exists(version)||!File.ReadAllText(version).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
   Msg.LogWarning("Kommandos inactive: expected 7153.120364");return;
  }
  var h=new Harmony(Id);
  try{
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
   // Register after the other units in this workspace, including Tankbustas.
   Hook(typeof(Game),"SetupBattle",nameof(Prepare),Priority.Last-60);
   Info("Kommandos 1.0.0 ready | skirmish + private lobbies");
  }catch(Exception e){Msg.LogError(e);h.UnpatchSelf();}
 }
}




