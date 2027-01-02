using Assets.Code.Gameplay.Vehicles;
using UnitStreaming;
namespace GreatUncleanOne;
static class Fleet
{
    static readonly Vehicles<Walker> pool=new(Factory.Ours,p=>new Walker(p),
        p=>waitingForReset.ContainsKey(p.Pointer)||Simulation.View(p.UnitEntityId).Dying,Release,RecycleOld);
    static bool unavailable;
    static readonly List<Walker> deaths=new();
    // Keep the hidden chassis masked until its own puppet is returned to the pool.
    static readonly Dictionary<IntPtr,Walker> waitingForReset=new();
    static readonly HashSet<int> played=new();
    internal static bool Claim(int owner)=>played.Add(owner);
    static void Release(IntPtr key,Walker walker,bool recycled){
        if(!walker.LeaveCorpse()){walker.Dispose();return;}
        if(recycled)walker.Restore();else waitingForReset[key]=walker;
        deaths.Add(walker);
    }
    static void RecycleOld(IntPtr id){
        if(waitingForReset.Remove(id,out var hidden))hidden.Restore();
    }
    internal static void Add(VehicleVisualPuppet p,bool spawn){
        if(!unavailable)pool.ChangePuppet(p,spawn);
    }
    internal static bool Bound(VehicleVisualPuppet p)=>pool.Bound(p.Pointer);
    internal static void Update(VehicleSystem system){
        if(unavailable)return;
        if(Garage.Art.Purged())Clear();
        pool.Update(system,Garage.Art);
        if(Garage.Art.Failed){unavailable=true;pool.Clear();return;}
        pool.Animate(Garage.Art,actor=>actor.Frame());
        for(int i=deaths.Count-1;i>=0;i--){
            try{if(deaths[i].Fall())continue;}
            catch(Exception e){Msg.LogWarning(e);}
            deaths[i].Burnout();deaths.RemoveAt(i);
        }
    }
    internal static void Fault(Exception error){
        if(unavailable)return;
        try{Clear();}finally{unavailable=true;Garage.Art.Load.Report(error);}
    }
    internal static void Clear(){
        unavailable=false;
        pool.Clear();
        foreach(var fallen in deaths)fallen.Dispose();
        foreach(var hidden in waitingForReset.Values)hidden.Restore();
        waitingForReset.Clear();deaths.Clear();played.Clear();
        Garage.Free();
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
        try{Fleet.Update(__instance);}catch(Exception e){Fleet.Fault(e);}
    }
}


// This method creates a separate destruction prefab. Keep native death, removal,
// and pooling intact, suppress only this unit's decorative walker wreck.
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.SpawnDestructionVFX))]
static class FleshDeath {
    static bool Prefix(VehicleVisualPuppet __instance,ref bool __result){
        if(!Factory.Active||!Factory.Ours(__instance.Identifier)||!Fleet.Bound(__instance))return true;
        __result=false;return false;
    }
}
