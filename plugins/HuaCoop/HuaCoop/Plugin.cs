global using BepInEx;
global using HarmonyLib;
global using KingArt.GameCore;
global using KingArt.GameLib;
global using KingArt.BattleLib.Config;
global using KingArt.BattleLib;
global using KingArt.BattleLib.Data;
global using KingArt.BattleLib.Factions;
global using KingArt.Data;
global using Assets.Code;
global using Assets.Code.GameSetup;
global using U=UnityEngine.Object;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using KingArt.Application;
using KingArt.OnlineServices.ClientApi.SignalR.Data;

namespace HuaCoop;

[BepInPlugin(Id,"华 · 联机协作","1.1.1")]
[BepInDependency("narfman0.dow4.custommaps","0.2.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin:BasePlugin {
    const string Id="local.dow4.huacoop";
    internal static ManualLogSource Msg;
    static string launch;
    Harmony hooks;
    static bool Friends(GameSetupConfig c) {
        if(c==null||c.SetupType!=GameSetupType.Multiplayer||c.IsRankedGame||!c.IsMultiplayer)return false;
        var lobby=c.KaosManager?.Lobby?.Settings;
        return c.Scenario!=null && lobby!=null && lobby.Type==LobbyType.Multiplayer &&
            lobby.Visibility==LobbyVisibility.Private && (int)c.Scenario.ScenarioType is 10 or 11;
    }
    static void Forget()=>launch=null;
    static void Capture(GameSetupService __instance){
        Forget();
        try {var c=__instance.CurrentSetup;if(Friends(c))launch=c.Scenario.Identifier;}
        catch(Exception e){Msg.LogWarning(e);}
    }
    static void Prepare(ScenarioConfig __1,BattlefieldConfig __2,BattlePlanConfig __3,BattleSetup __4,bool __5,bool __6,int __7) {
        var known=launch;
        End();
        try {
            if(__4==null||__6||__1==null||__2==null||string.IsNullOrEmpty(__1.Identifier)||
                __1.Identifier!=__2.Identifier||(int)__4.ScenarioModes is not (9 or 10 or 11))return;
            bool online=__5||((int)__4.ScenarioModes&2)!=0;
            if(online){
                var c=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
                if(c!=null && (c.KaosManager?.Lobby?.Settings!=null || c.SetupType!=GameSetupType.Multiplayer ||
                   c.IsRankedGame || c.Scenario?.Identifier!=known)) known=Friends(c)?c.Scenario.Identifier:null;
                if(known!=__1.Identifier)return;
            }
            var seats=new SortedSet<int>();
            foreach(var slot in __4.Slots)if((int)slot.BattleSlotId>0&&slot.ChosenFaction==Faction.SpaceMarine)seats.Add((int)slot.BattleSlotId);
            Trace.Begin(__1.Identifier,online,__7);
            if(__1.Identifier==Reserves.Map)Reserves.Begin(__3);
            if(seats.Count!=0)Bladeguard.Begin(seats.ToArray());
            Trace.Catalog(__4);
        } catch(Exception ex){Msg.LogError("协作组件未能完整启用，请结束本局并核对版本。"+ex);End();}
    }
    static void End(){
        Forget();
        try {Bladeguard.End();} catch(Exception ex){Msg.LogError(ex);}
        Reserves.End();Trace.End();
    }
    public override void Load(){
        Msg=Log;
        var path=Path.Combine(Paths.GameRootPath,"..","version.txt");
        if(!File.Exists(path)||!File.ReadAllText(path).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
            Log.LogError("华 · 联机协作仅适用于 7153.120364");return;
        }
        hooks=new Harmony(Id);
        try{
            hooks.PatchAll(typeof(Plugin).Assembly);
            void Before(Type t,string name,string f,int priority=Priority.Normal){
                var m=AccessTools.Method(t,name)??throw new MissingMethodException(name);
                var patch=new HarmonyMethod(typeof(Plugin),f){priority=priority};
                if(f==nameof(Prepare))patch.after=new[]{"local.orks.maddread","local.orks.kommandos","local.orks.tankbustas","local.spm.imperialpaladin","local.spm.solaria"};
                hooks.Patch(m,prefix:patch);
            }
            Before(typeof(GameSetupService),"SetupGame",nameof(Forget));
            Before(typeof(GameSetupService),"OnGameStarted",nameof(Capture));
            Before(typeof(GameSetupService),"OnGameStartedAsync",nameof(Capture));
            Before(typeof(Game),"SetupBattle",nameof(Prepare),Priority.Last-110);
            Before(typeof(Game),"UnloadBattle",nameof(End));
            Before(typeof(ServiceGame),"CleanUp",nameof(End));
            Log.LogInfo("华 · 联机协作 1.1.1 | 八席大厅、剑卫老兵、对局诊断");
        }catch(Exception e){hooks.UnpatchSelf();Log.LogError("协作组件挂接失败 "+e);}
    }
    public override bool Unload(){SeatViewport.Restore();End();hooks?.UnpatchSelf();return true;}
}
