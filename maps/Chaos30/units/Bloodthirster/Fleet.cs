using Assets.Code.Gameplay.Vehicles;
using UnitStreaming;
namespace Bloodthirster;
static class Fleet
{
    static readonly Vehicles<Walker> pool=new(Factory.Ours,p=>new Walker(p),
        p=>Simulation.View(p.UnitEntityId).Dead,Retire,death:actor=>actor.Fall());
    static bool unavailable;
    static readonly List<Walker> remains=new();
    internal static void Dying(VehicleVisualPuppet p)=>pool.Dying(p);
    static void Retire(IntPtr id,Walker old,bool recycled){
        if(!old.Falling){old.Dispose();return;}
        old.Detach();remains.Add(old);
    }
    internal static void Add(VehicleVisualPuppet p,bool spawn){
        if(!unavailable)pool.ChangePuppet(p,spawn,
        !spawn&&(p.IsEnabled==EnablingState.Dying||p._health<=0));
    }
    internal static bool Bound(VehicleVisualPuppet p)=>pool.Bound(p.Pointer);
    internal static void Update(VehicleSystem system){
        if(unavailable)return;
        if(Garage.Art.Purged())Clear();
        pool.Update(system,Garage.Art);
        if(Garage.Art.Failed){unavailable=true;pool.Clear();return;}
        pool.Animate(Garage.Art,actor=>actor.Frame());
        for(int i=remains.Count-1;i>=0;i--)
        {
            var corpse=remains[i];
            try{if(corpse.Afterlife())continue;}
            catch(Exception e){Plugin.Msg.LogError("Death pose: "+e);}
            corpse.Dispose();remains.RemoveAt(i);
        }
    }
    internal static void Fault(Exception error){
        if(unavailable)return;
        try{Clear();}finally{unavailable=true;Garage.Art.Load.Report(error);}
    }
    internal static void Clear(){
        unavailable=false;
        pool.Clear();
        foreach(var corpse in remains)corpse.Dispose();
        remains.Clear();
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
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.StartDestruction))]
static class Dying
{
    static void Prefix(VehicleVisualPuppet __instance)
    {
        if(Factory.Active && Factory.Ours(__instance.Identifier))Fleet.Dying(__instance);
    }
}
[HarmonyPatch(typeof(VehicleVisualPuppet),nameof(VehicleVisualPuppet.SpawnDestructionVFX))]
static class SuppressWreck
{
    static bool Prefix(VehicleVisualPuppet __instance,ref bool __result)
    {
        if(!Factory.Active||!Factory.Ours(__instance.Identifier)||!Fleet.Bound(__instance))return true;
        Fleet.Dying(__instance);
        __result=true;
        return false;
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.Interpolate))]
static class Interpolate{
    static void Postfix(VehicleSystem __instance){
        if(!Factory.Active)return;
        try{Fleet.Update(__instance);}catch(Exception e){Fleet.Fault(e);}
    }
}
