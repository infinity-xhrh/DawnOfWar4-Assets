global using BepInEx;
global using BepInEx.Unity.IL2CPP;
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
global using Updater=KingArt.GameCore.Internal.ApplicationUpdater.ApplicationUpdateBehaviour;
global using static Solemnace.Plugin;
namespace Solemnace;

[BepInPlugin("local.necron.solemnace","Solemnace","1.4.0")]
public class Plugin:BasePlugin {
 public static Func<BattleSetup,bool> FriendBattle { private get; set; }
 public static Func<Assets.Code.GameSetup.GameSetupConfig,bool> FriendLobby { private get; set; }
 internal static bool Approved(BattleSetup setup)=>FriendBattle?.Invoke(setup)==true;
 internal static bool PrivateRoom(Assets.Code.GameSetup.GameSetupConfig setup)=>FriendLobby?.Invoke(setup)==true;
 internal const int BaseDps=200;
 internal const string Source="unit_nec_chronomancuniq_default", Guard="unit_nec_lychguard_hyperphaseswd_default", Warrior="unit_nec_warrior_gaussflayer_default",Lord="unit_nec_trazyn_default", Body="md_nec_trazyn", Staff="wpn_nec_trazyn_obliterator";
 internal static BepInEx.Logging.ManualLogSource log;
 internal static void Info(object s)=>log.LogInfo(s);
 internal static IEnumerable<T> Parts<T>(KingArt.ListWrapper.SystemDataList list) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase {
  foreach(var v in list._list)if(v?.TryCast<T>() is T a)yield return a;
 }
 public override void Load(){
  log=Log;
  try{new Harmony("local.necron.solemnace").PatchAll(typeof(Plugin).Assembly);Info("Vault ready");}catch(Exception e){log.LogError(e);}
 }
}
