using Assets.Code.Gameplay.Vehicles;
using System.Collections.Concurrent;
using Stopwatch=System.Diagnostics.Stopwatch;
#if PALADIN
namespace ImperialPaladin;
#else
namespace Solaria;
#endif
static class Fleet {
    static readonly Dictionary<IntPtr,Walker> live=new();
    static readonly Dictionary<IntPtr,VehicleVisualPuppet> pending=new();
    static readonly List<IntPtr> old=new();
    static readonly ConcurrentQueue<(IntPtr id,VehicleVisualPuppet puppet)> queue=new();
    static int scan,builtFrame=-1,errors,created;
    internal static void Add(VehicleVisualPuppet p,bool spawn)=>queue.Enqueue((p.Pointer,spawn?p:null));
    static void Error(Exception e){if(errors++<3)Msg.LogWarning("Knight presentation "+e);}
    static void Drain(){
        while(queue.TryDequeue(out var item)){
            if(live.Remove(item.id,out var previous))previous.Dispose();
            if(item.puppet==null||Garage.Failed)pending.Remove(item.id);
            else pending[item.id]=item.puppet;
        }
    }
    internal static void Update(VehicleSystem system){
        if(Garage.Purged){
            foreach(var rig in live.Values)rig.Dispose();
            live.Clear();scan=0;Garage.Free();
        }
        bool built=Garage.Pump();
        Drain();
        if(!built){if(Garage.Failed)pending.Clear();return;}
        // Native creation/reset hooks handle normal traffic. The safety pass
        // recovers puppets created before a visual hook became active.
        if(--scan<=0){
            scan=600;
            Garage.RefreshQuality();
            foreach(var pair in system._puppetsByEntityId){
                var p=pair.Value;
                if(p!=null&&Factory.Ours(p.Identifier)&&!live.ContainsKey(p.Pointer))pending[p.Pointer]=p;
            }
        }
        if(pending.Count>0&&builtFrame!=Time.frameCount){
            old.Clear();
            foreach(var entry in pending){
                try {
                    var p=entry.Value;
                    if(p==null||!Factory.Ours(p.Identifier)){old.Add(entry.Key);continue;}
                    if(p.Model==null)continue;
                    old.Add(entry.Key);
                    builtFrame=Time.frameCount;
                    long at=Stopwatch.GetTimestamp();
                    live[entry.Key]=new Walker(p);
                    if(++created<=4)Info($"Knight visual #{created} bindMs={(Stopwatch.GetTimestamp()-at)*1000.0/Stopwatch.Frequency:0.00}");
                }catch(Exception e){old.Add(entry.Key);Error(e);}
                break; // no burst of skeleton allocations after concurrent builds
            }
            foreach(var id in old)pending.Remove(id);
        }
        old.Clear();
        foreach(var pair in live){
            try {
#if PALADIN
                if(pair.Value.Frame())continue;
#else
                if(pair.Value.Frame(system))continue;
#endif
            }catch(Exception e){Error(e);}
            pair.Value.Dispose();old.Add(pair.Key);
        }
        foreach(var id in old)live.Remove(id);
    }
    internal static void Clear(){
        scan=created=errors=0;builtFrame=-1;queue.Clear();pending.Clear();old.Clear();
        foreach(var p in live.Values)p.Dispose();
        live.Clear();Garage.Free();Portrait.Release();
    }
    internal static void Report(Exception e)=>Error(e);
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class Spawn{
    static void Postfix(VehicleVisualPuppet __result){
        if(Factory.Active&&__result!=null&&Factory.Ours(__result.Identifier))Fleet.Add(__result,true);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.Reset))]
static class Recycle{
    static void Prefix(VehicleVisualPuppet __instance){
        if(Factory.Active&&Factory.Ours(__instance.Identifier))Fleet.Add(__instance,false);
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.Interpolate))]
static class Interpolate{
    static void Postfix(VehicleSystem __instance){
        if(!Factory.Active)return;
        try{Fleet.Update(__instance);}catch(Exception e){Fleet.Report(e);}
    }
}
