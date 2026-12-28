using Assets.Code.Gameplay.Vehicles;
using System.Collections.Concurrent;
namespace ImperialPaladin;
static class Fleet
{
    static readonly Dictionary<IntPtr,Walker> walkers=new();
    static readonly List<IntPtr> old=new();
    static readonly ConcurrentQueue<(IntPtr id,VehicleVisualPuppet puppet)> queue=new();
    static int scan;
    internal static void Add(VehicleVisualPuppet p,bool spawn)=>queue.Enqueue((p.Pointer,spawn?p:null));
    internal static void Update(VehicleSystem system){
        if(--scan<=0 && queue.IsEmpty){
            scan=90;
            Garage.RefreshQuality();
            foreach(var pair in system._puppetsByEntityId){
                var p=pair.Value;
                if(p!=null && Factory.Ours(p.Identifier) && !walkers.ContainsKey(p.Pointer) && p.Model!=null)Add(p,true);
            }
        }
        while(queue.TryDequeue(out var item)){
            if(walkers.Remove(item.id,out var previous))previous.Dispose();
            var p=item.puppet;
            if(p==null||!Factory.Ours(p.Identifier)||p.Model==null)continue;
            Garage.Load();walkers[p.Pointer]=new Walker(p);
        }
        old.Clear();
        foreach(var pair in walkers){
            try{if(pair.Value.Frame())continue;}
            catch(Exception e){Plugin.Msg.LogError("Pose: "+e);}
            pair.Value.Dispose();old.Add(pair.Key);
        }
        foreach(var id in old)walkers.Remove(id);
    }
    internal static void Clear(){
        scan=0;queue.Clear();foreach(var p in walkers.Values)p.Dispose();
        walkers.Clear();Garage.Free();Portrait.Release();
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.CreateVisualPuppet))]
static class Spawn{
    static void Postfix(VehicleVisualPuppet __result){
        if(Factory.Active && __result!=null && Factory.Ours(__result.Identifier))Fleet.Add(__result,true);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.Reset))]
static class Recycle{
    static void Prefix(VehicleVisualPuppet __instance){
        if(Factory.Active && Factory.Ours(__instance.Identifier))Fleet.Add(__instance,false);
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.Interpolate))]
static class Interpolate{
    static void Postfix(VehicleSystem __instance){
        if(!Factory.Active)return;
        try{Fleet.Update(__instance);}catch(Exception e){Plugin.Msg.LogWarning(e);}
    }
}

