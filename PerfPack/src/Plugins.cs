using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace CoopRender;

internal sealed class Options
{
    private readonly ConfigFile file;
    private DateTime last;
    private readonly ConfigEntry<bool> enabled;
    private readonly ConfigEntry<int>? percent;

    internal Options(ConfigFile file, string description, bool scaling=false)
    {
        this.file=file;
        enabled=file.Bind("Render","Enabled",true,description);
        if(scaling)
            percent=file.Bind("Render","Percent",67,"Linear resolution percent (50-100). 100 disables scaling.");
        last=File.GetLastWriteTimeUtc(file.ConfigFilePath);
    }

    internal bool Enabled
    {
        get
        {
            var modified=File.GetLastWriteTimeUtc(file.ConfigFilePath);
            if(modified!=last)
            {
                last=modified;
                file.Reload();
            }
            return enabled.Value;
        }
    }
    internal int Percent => percent?.Value ?? 100;
}

[BepInPlugin(Id, "RTS Scale", Version)]
[BepInProcess("DawnOfWar4.exe")]
public sealed class ScalePlugin : BasePlugin
{
    internal const string Id="local.dow4.rtsscale", Version="1.0.1";
    internal static Options? Shadows,Post;
    internal static ScalePlugin? Host;
    private Options? scale;
    private Lease? lease;
    private bool? bypass;
    private bool failed;
    private static bool inBattle;
    private static long first;
    private static int frames;
    private static PropertyInfo? mainCamera;
    private readonly Harmony patches=new Harmony(Id);
    private long next;
    private string lastMeasurement="";
    private static readonly string vanilla=Path.Combine(Paths.ConfigPath,"coop-vanilla.flag");

    public override void Load()
    {
        string version=File.ReadAllText(Path.Combine(Paths.GameRootPath,"..","version.txt")).TrimStart();
        if(!version.StartsWith("7153.120364.",StringComparison.Ordinal))
        {
            Log.LogWarning("Inactive. Requires game build 7153.120364.");
            return;
        }
        scale=new Options(Config,"Use HDRP software scaling on the RTS camera when the game upscaler is off.",true);
        try
        {
            var service=Assembly.Load("Assembly-CSharp").GetType("KingArt.Application.ServiceGame",true)!;
            var cam=Assembly.Load("KingArt.RTSCamera.Public").GetType("KingArt.Cameras.RTS.RTSCamera",true)!;
            const BindingFlags all=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            mainCamera=cam.GetProperty("MainCamera",all) ?? throw new MissingMemberException("MainCamera");
            void Attach(Type target,string method,int args,string hook,bool prefix=false)
            {
                var original=target.GetMethods(all).Single(m=>m.Name==method && m.GetParameters().Length==args);
                var patch=new HarmonyMethod(typeof(ScalePlugin).GetMethod(hook,BindingFlags.NonPublic|BindingFlags.Static)!);
                if(prefix) patches.Patch(original,prefix:patch);
                else patches.Patch(original,postfix:patch);
            }
            Attach(service,"StartLocal",8,nameof(Enter));
            Attach(service,"StartClient",8,nameof(Enter));
            Attach(service,"StartReplay",7,nameof(Enter));
            Attach(service,"LeaveBattle",0,nameof(Exit),true);
            Attach(cam,"OnLateUpdate",1,nameof(Late));
            Host=this;
            Log.LogInfo("Waiting for battle camera. config/coop-vanilla.flag suspends all render overrides.");
        }
        catch(Exception e)
        {
            patches.UnpatchSelf();
            Log.LogError("Inactive: "+e);
        }
    }

    private static void Enter()
    {
        first=0;
        frames=0;
        inBattle=true;
    }
    private static void Exit()
    {
        inBattle=false;
        Host?.Restore();
    }
    private static void Late(object __instance)
    {
        if(!inBattle || Host==null || Host.failed) return;
        long now=Environment.TickCount64;
        if(first==0) { first=now; Host.Log.LogInfo("Battle camera warmup."); }
        if(++frames<60 || now-first<10000 || now<Host.next) return;
        Host.Update(__instance,now);
    }

    internal void Restore()
    {
        var old=lease;
        lease=null;
        if(old==null) return;
        try { old.Restore(); Log.LogInfo("Released camera overrides."); }
        catch(Exception e) { Log.LogWarning("Restore: "+e.GetBaseException().Message); }
    }

    public override bool Unload()
    {
        Host=null;
        Restore();
        patches.UnpatchSelf();
        return true;
    }

    private void Update(object owner,long now)
    {
        if(failed || now<next || scale==null) return;
        next=now+900;
        try
        {
            bool original=File.Exists(vanilla);
            if(original!=bypass)
            {
                bypass=original;
                Log.LogInfo(original ? "Mode VANILLA" : "Mode OPTIMIZED");
            }
            Profile profile=Profile.Resolve(original,scale.Enabled,scale.Percent,Shadows?.Enabled??false,Post?.Enabled??false);
            Camera? camera=mainCamera!.GetValue(owner) as Camera;
            if(!camera || !camera!.isActiveAndEnabled || !Profile.Target(camera.name) || camera.pixelWidth<=0 || camera.pixelHeight<=0)
            {
                Restore();
                lastMeasurement="";
                return;
            }
            var asset=HDRenderPipeline.currentAsset;
            if(!asset) { Restore(); return; }
            var data=camera!.GetComponent<HDAdditionalCameraData>();
            if(!data) { Restore(); return; }
            if(lease!=null && !lease.Matches(camera,data,asset,profile))
            {
                Restore();
                lastMeasurement="";
            }
            if(lease==null)
            {
                Log.LogInfo($"Battle ready {camera.name} at {camera.pixelWidth}x{camera.pixelHeight}.");
                lease=new Lease(camera,data,asset,profile);
                Log.LogInfo(lease.Apply());
                return;
            }
            var observation=lease.Measure();
            if(observation!=lastMeasurement)
            {
                lastMeasurement=observation;
                Log.LogInfo(observation);
            }
        }
        catch(Exception e)
        {
            Restore();
            failed=true;
            Log.LogError("Render overrides disabled for this run. "+e);
        }
    }

}

[BepInPlugin("local.dow4.rtsshadows","RTS Shadows",ScalePlugin.Version)]
[BepInDependency(ScalePlugin.Id)]
[BepInProcess("DawnOfWar4.exe")]
public sealed class ShadowPlugin : BasePlugin
{
    public override void Load() => ScalePlugin.Shadows=new Options(Config,
        "Disable real-time shadow maps, contact shadows and screen-space shadows for the RTS camera.");
    public override bool Unload() { ScalePlugin.Shadows=null; return true; }
}

[BepInPlugin("local.dow4.rtspost","RTS Post",ScalePlugin.Version)]
[BepInDependency(ScalePlugin.Id)]
[BepInProcess("DawnOfWar4.exe")]
public sealed class PostPlugin : BasePlugin
{
    public override void Load() => ScalePlugin.Post=new Options(Config,
        "Use low SMAA when selected, suppress motion blur and expensive lens effects on the RTS camera.");
    public override bool Unload() { ScalePlugin.Post=null; return true; }
}
