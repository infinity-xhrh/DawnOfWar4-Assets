using Assets.Code.Gameplay.Vehicles;
using UnitStreaming;
namespace MadDread;
static class Fleet
{
    static readonly Vehicles<Walker> pool=new(Factory.Ours,p=>new Walker(p));
    static bool unavailable;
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
        if(Garage.Art.Ready)Markers.Update(system);
    }
    internal static void Fault(Exception error){
        if(unavailable)return;
        try{Clear();}finally{unavailable=true;Garage.Art.Load.Report(error);}
    }
    internal static void Clear(){
        unavailable=false;
        pool.Clear();
        Markers.Clear();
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
