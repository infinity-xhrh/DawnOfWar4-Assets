using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnitStreaming;

namespace UnitFoundry;

// Only prepare our own managed methods, one per loading frame. Never invoke
// them with a fake entity, issue orders, or wait for compilation in battle.
internal static class LoadingPrep
{
    const string Key="prepare/UnitFoundry.Mork";
    const BindingFlags flags=BindingFlags.DeclaredOnly|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    static readonly (Type type,string name)[] steps={
        (typeof(HullSurface),"Seal"),(typeof(Armour),"Surface"),
        (typeof(WazEffects),"Prepare"),(typeof(WazEffects),"Attach"),
        (typeof(ExtraRow),"Attach"),(typeof(ExtraRow),"Pump"),(typeof(Markers),"Refresh"),
        (typeof(Rig),"Pose"),(typeof(Rig),"Shell"),(typeof(Motion.Sample),"Joint"),
        (typeof(LocalPose),"Mix"),(typeof(Rig),"DrawEffects"),(typeof(WazEffects),"Quad"),
        (typeof(Skills),"Actions"),(typeof(Skills),"Pose"),(typeof(Skills),"Cast"),
        (typeof(Skills),"Hit"),(typeof(Skills),"Launch"),(typeof(Skills),"Cable"),
        (typeof(Skills),"Orders"),(typeof(Skills),"Summon"),(typeof(Salvage),"Collect"),
        (typeof(Fields),"Tick"),(typeof(Fields),"Impact"),(typeof(Fields),"Raise")
    };
    static int cursor;
    static double peak;
    internal static void Close()=>FrameBudget.Forget(Key);
    internal static void Step()
    {
        if(cursor==steps.Length)return;
        if(LoadingFrames.Interpolated){Close();cursor=steps.Length;return;}
        if(!FrameBudget.Spend(Key,UnityEngine.Time.frameCount))return;
        try
        {
            long at=Stopwatch.GetTimestamp();
            var (type,name)=steps[cursor++];
            var m=type.GetMethod(name,flags)??throw new MissingMethodException(type.Name,name);
            RuntimeHelpers.PrepareMethod(m.MethodHandle);
            peak=Math.Max(peak,ArtLoad.Milliseconds(at));
            if(cursor==steps.Length)Plugin.Msg.LogInfo($"Mork managed preparation count={cursor} peakMs={peak:F2}");
        }
        catch(Exception e)
        {
            cursor=steps.Length;
            Plugin.Msg.LogInfo("Mork optional preparation skipped: "+e.Message);
        }
    }
}
