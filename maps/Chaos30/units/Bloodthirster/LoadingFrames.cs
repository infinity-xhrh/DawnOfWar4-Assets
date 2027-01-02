using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using StreamFrameUpdater=KingArt.GameCore.Internal.ApplicationUpdater.ApplicationUpdateBehaviour;

namespace UnitStreaming;

// Match admission and production remain owned by the existing factory. Between
// SetupBattle and interpolation the loading screen still supplies render frames.
// Use the same shared slot as normal interpolation. Never pump a second time.
[HarmonyPatch(typeof(StreamFrameUpdater),"Update")]
static class LoadingFrames
{
    internal static bool Interpolated;
    static bool running;
    static MethodBase[] methods;
    static int next;
    static BepInEx.Logging.ManualLogSource log;
    static readonly string key="prepare/"+typeof(UnitArtActor).FullName;
    static MethodBase[] BindMethods()
    {
        const BindingFlags local=BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        return typeof(UnitArtActor).GetConstructors(local).Cast<MethodBase>()
            .Concat(typeof(UnitArtActor).GetMethods(local).Where(m=>m.Name=="Frame"&&!m.ContainsGenericParameters))
            .ToArray();
    }

    static void Postfix()
    {
        if(!UnitArtOwner.Active)
        {
            if(running){FrameBudget.Forget(key);running=false;}
            Interpolated=false;return;
        }
        if(Interpolated)return;
        running=true;
        try
        {
#if SOLEMNACE
            var art=UnitArtProvider.Set;
#else
            var art=UnitArtProvider.Art;
#endif
            if(art.Failed){Interpolated=true;return;}
            if(!art.Ready){art.Pump(true);return;}
            methods??=BindMethods();
            if(next>=methods.Length){Interpolated=true;return;}
            if(FrameBudget.Spend(key,UnityEngine.Time.frameCount))
                RuntimeHelpers.PrepareMethod(methods[next++].MethodHandle);
        }
        catch(Exception ex)
        {
            // The ordinary interpolation path owns fallback and cleanup.
            Interpolated=true;
            (log??=BepInEx.Logging.Logger.CreateLogSource(key)).LogWarning("Early preparation skipped: "+ex.Message);
        }
    }
}
