using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.VFX;

namespace CoopVfx;

[BepInPlugin(Id,"RTS VFX","1.0.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin : BasePlugin
{
    private const string Id="local.dow4.coopvfx";
    private static Plugin? host;
    private static bool battle;
    private static long next;
    private readonly Harmony patches=new Harmony(Id);
    private ConfigEntry<bool> enabled=null!,quiet=null!,limit=null!;
    private string flag="";
    private DateTime last;
    private bool failed;
    private State? state;

    public override void Load()
    {
        try
        {
            string version=File.ReadAllText(Path.Combine(Paths.GameRootPath,"..","version.txt")).TrimStart();
            if(!version.StartsWith("7153.120364.",StringComparison.Ordinal))
            {
                Log.LogWarning("Inactive. Requires 7153.120364.");
                return;
            }
            enabled=Config.Bind("VFX","Enabled",true,"Enable the selected local VFX options.");
            quiet=Config.Bind("VFX","QuietSpawnLogs",true,"Turn off the VFX manager and effect pool spawn log flags only.");
            limit=Config.Bind("VFX","ExtraSpatialCooldown",false,"Optional. Rate-limit nearby impact effects and decals using the built-in large cooldown.");
            flag=Path.Combine(Paths.ConfigPath,"coop-vanilla.flag");
            last=File.GetLastWriteTimeUtc(Config.ConfigFilePath);
            const BindingFlags all=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
            void Hook(Type target,string method,int count,string hook,bool prefix=false)
            {
                var original=target.GetMethods(all).Single(m=>m.Name==method && m.GetParameters().Length==count);
                var patch=new HarmonyMethod(typeof(Plugin).GetMethod(hook,BindingFlags.NonPublic|BindingFlags.Static)!);
                if(prefix) patches.Patch(original,prefix:patch);
                else patches.Patch(original,postfix:patch);
            }
            var service=Assembly.Load("Assembly-CSharp").GetType("KingArt.Application.ServiceGame",true)!;
            Hook(service,"StartLocal",8,nameof(Enter));
            Hook(service,"StartReplay",7,nameof(Enter));
            Hook(service,"StartClient",8,nameof(Enter));
            Hook(service,"LeaveBattle",0,nameof(Exit),true);
            Hook(typeof(EffectManagerBase),"OnUpdate",1,nameof(Observe));
            Hook(typeof(EffectManagerBase),"CleanUp",0,nameof(Release),true);
            host=this;
            Log.LogInfo("Ready. No change to Unity logging or combat rules.");
        }
        catch(Exception e)
        {
            patches.UnpatchSelf();
            Log.LogError("Inactive. "+e);
        }
    }
    private static void Enter()
    {
        battle=true;
        next=Environment.TickCount64+10000;
    }
    private static void Exit()
    {
        battle=false;
        Release();
    }
    private static void Release() => host?.Restore();

    private static void Observe(EffectManagerBase __instance)
    {
        if(!battle || host==null || host.failed) return;
        long now=Environment.TickCount64;
        if(now<next) return;
        next=now+950;
        host.Configure(__instance);
    }

    private void Configure(EffectManagerBase manager)
    {
        try
        {
            var stamp=File.GetLastWriteTimeUtc(Config.ConfigFilePath);
            if(stamp!=last)
            {
                last=stamp;
                Config.Reload();
            }
            var requested=Flags.Resolve(File.Exists(flag),enabled.Value,quiet.Value,limit.Value);
            if(state!=null && !state.Matches(manager,requested)) Restore();
            if(state!=null || requested==default) return;
            state=new State(manager,requested);
            Log.LogInfo(state.Apply());
        }
        catch(Exception e)
        {
            failed=true;
            Restore();
            Log.LogError("VFX adjustment disabled for this run. "+e);
        }
    }

    private void Restore()
    {
        if(state==null) return;
        var old=state;
        state=null;
        old.Restore(e=>Log.LogWarning("VFX restore: "+e.GetBaseException().Message));
        Log.LogInfo("Released VFX options.");
    }

    public override bool Unload()
    {
        Exit();
        host=null;
        patches.UnpatchSelf();
        return true;
    }
}
