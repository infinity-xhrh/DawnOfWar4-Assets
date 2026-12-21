using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using HarmonyLib;
using KingArt.BattleLib.Config;
using KingArt.GameLib;
using UnityEngine;

namespace UnitFoundry;

[BepInPlugin("local.dow4.unitfoundry","Unit Foundry","2.0.2")]
[BepInIncompatibility("local.orks.redmork")]
public sealed class Plugin:BasePlugin
{
    internal static ManualLogSource Msg;
    internal static string Folder => Path.Combine(Paths.PluginPath,"UnitFoundry");

    static bool bound;
    public override void Load()
    {
        Msg=Log;
        Log.LogInfo("Waiting for Coop Gate Compat 2.0.2.");
    }
    public static void Bind()
    {
        if(bound)return;
        if(Msg==null)throw new InvalidOperationException("Unit module not loaded");
        var hooks=new Harmony("local.orks.coop.UnitFoundry");
        var types=typeof(Plugin).Assembly.GetTypes().Where(t=>t.IsDefined(typeof(HarmonyPatch),false))
            .OrderBy(t=>t.FullName,StringComparer.Ordinal).ToArray();
        foreach(var t in types)hooks.CreateClassProcessor(t).Patch();
        bound=true;
        Msg.LogInfo($"Bound {types.Length} battle callbacks.");
    }
    public static void StartBattle(Game game)
    {
        Forge.Install();
        WorkshopMenu.Setup(game);
    }
    public static void StopBattle()
    {
        Registry.Reset();
        Forge.Detach();
    }
}

internal static class Registry
{
    static int frame=-1;
    internal static void Reset()=>frame=-1;
    internal static void Tick(string source)
    {
        if(!Forge.Active)return;
        int now=Time.frameCount;
        if(frame==now)return;
        if(frame==-1)Plugin.Msg.LogInfo("Battle frame callback: "+source);
        frame=now;
        WorkshopMenu.Update();
        if(Forge.ArtReady)
        {
            try{Hangar.LateUpdate();}
            catch(Exception e){Forge.ArtReady=false;Plugin.Msg.LogWarning("Mork visuals: "+e);}
        }
    }
}

[HarmonyPatch(typeof(Assets.Code.Gameplay.Vehicles.VehicleSystem), nameof(Assets.Code.Gameplay.Vehicles.VehicleSystem.Interpolate))]
internal static class VehicleFrame
{
    static void Postfix(Assets.Code.Gameplay.Vehicles.VehicleSystem __instance)
    {
        if(!Forge.Active || !Forge.ArtReady)return;
        Hangar.Discover(__instance);
        Registry.Tick("vehicle interpolation");
    }
}
