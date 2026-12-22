using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.BattleLib.Config;
using KingArt.GameLib;
using KingArt.Application;
using Mork=UnitFoundry.Plugin;
using Cart=MekGunz.Plugin;

namespace CoopGateCompat;

[BepInPlugin("local.dow4.coopgate","Coop Gate Compat","2.0.3")]
[BepInProcess("DawnOfWar4.exe")]
[BepInDependency("local.dow4.unitfoundry","2.0.3")]
[BepInDependency("local.orks.mekgunz","2.0.3")]
public sealed class Plugin:BasePlugin
{
    static ManualLogSource log;
    static readonly Pair lifecycle=new();
    public override void Load()
    {
        log=Log;
        var version=Path.Combine(Paths.GameRootPath,"..","version.txt");
        if(!File.Exists(version) || !File.ReadAllText(version).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
            log.LogError("Requires Dawn of War IV 7153.120364. Both units inactive.");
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
            h.Patch(setup,prefix:new HarmonyMethod(typeof(Plugin),nameof(Prepare)){priority=Priority.High});
            log.LogInfo($"Coop v2.0.3 ready | Game.SetupBattle | maps={Policy.Maps.Length}");
        }catch(Exception ex){log.LogError("Coop startup failed: "+ex);}
    }

    static void Prepare(Game __instance,ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5)
    {
        try{
            string scene=__1?.Identifier,field=__2?.Identifier;
            int mode=__4==null ? 0 : (int)__4.ScenarioModes;
            bool allowed=__instance!=null && Policy.Allowed(scene,field,mode,__5);
            log.LogInfo($"SetupBattle scene={scene} field={field} modes={mode} network={__5} allowed={allowed}");
            lifecycle.Begin(allowed,()=>{
                Mork.Bind();
                Cart.Bind();
                Mork.StartBattle(__instance);
                Cart.StartBattle();
            },Cart.StopBattle,Mork.StopBattle);
            if(lifecycle.Active)log.LogInfo("Coop v2.0.3 ACTIVE | Morkanaut + Mek Gunz | "+scene);
        }catch(Exception e){
            log.LogError("Coop setup failed. Stop the match and compare logs. "+e);
            End();
        }
    }

    static void End()
    {
        try{
            if(lifecycle.Active)log.LogInfo("Coop v2.0.3 unloading both production options");
            lifecycle.Stop(Cart.StopBattle,Mork.StopBattle);
        }catch(Exception e){log.LogError("Coop cleanup failed. Restart required. "+e);}
    }
}
