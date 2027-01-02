using Assets.Code.Gameplay.Vehicles;
using System.Collections.Concurrent;
namespace WraithKnight;
static class Fleet
{
    static readonly Dictionary<IntPtr,Walker> carts=new();
    static readonly List<IntPtr> old=new();
    readonly record struct Ticket(IntPtr Key,int Vehicle,int Unit,bool Spawn,int FirstFrame=0);
    static ConcurrentQueue<Ticket> queue=new();
    static readonly Dictionary<IntPtr,Ticket> pending=new();
    static readonly HashSet<IntPtr> failed=new();
    static int scan;
    internal static void Add(VehicleVisualPuppet p,bool spawn){
        if(p==null)return;
        if(spawn)Silence.Track(p.UnitEntityId,p.EntityId);
        queue.Enqueue(new(p.Pointer,p.EntityId,p.UnitEntityId,spawn));
    }
    static void Drop(Walker p){
        try{p.Dispose();}catch(Exception e){Preload.Warning(e);}
    }
    internal static void Update(VehicleSystem system){
        while(queue.TryDequeue(out var change)){
            var key=change.Key;
            pending.Remove(key);failed.Remove(key);
            if(carts.Remove(key,out var previous))Drop(previous);
            if(change.Spawn&&!Preload.Failed)pending[key]=change with {FirstFrame=Time.frameCount+1};
        }
        if(Preload.Failed){pending.Clear();return;}
        var current=system._puppetsByEntityId;
        if(Preload.CoreReady&&current!=null){
            if(--scan<=0){
                scan=300;
                foreach(var pair in current){
                    var p=pair.Value;
                    if(p!=null&&Factory.Ours(p.Identifier)&&!carts.ContainsKey(p.Pointer)&&!failed.Contains(p.Pointer))
                        pending.TryAdd(p.Pointer,new(p.Pointer,p.EntityId,p.UnitEntityId,true,Time.frameCount+1));
                }
            }
            old.Clear();
            foreach(var ticket in pending.Values){
                try{
                    if(!current.TryGetValue(ticket.Vehicle,out var p)||p==null||p.Pointer!=ticket.Key||
                        p.EntityId!=ticket.Vehicle||p.UnitEntityId!=ticket.Unit||!Factory.Ours(p.Identifier)||
                        p.IsEnabled==EnablingState.Dying){
                        old.Add(ticket.Key);continue;
                    }
                    if(p.Model==null||Time.frameCount<ticket.FirstFrame)continue;
                    if(!Preload.TryBind())break;
                    // Keep portal and path-light setup off the vehicle creation and rig frames.
                    if(Fx.BindSceneEffects(p.Model.transform))break;
                    old.Add(ticket.Key);
                    var sw=System.Diagnostics.Stopwatch.StartNew();
                    carts[ticket.Key]=new Walker(p);
                    Info($"WK spawn assembly {sw.Elapsed.TotalMilliseconds:F2}ms for {ticket.Unit} frame={Time.frameCount}");
                }catch(Exception e){old.Add(ticket.Key);failed.Add(ticket.Key);Preload.Warning(e);}
                break;
            }
            foreach(var id in old)pending.Remove(id);
        }
        Preload.Interpolating();
        try{Fx.UpdateLight();}catch(Exception e){Preload.Warning(e);}
        old.Clear();
        foreach(var pair in carts){
            try{if(pair.Value.Frame())continue;}
            catch(Exception e){failed.Add(pair.Key);Preload.Warning(e);}
            Drop(pair.Value);old.Add(pair.Key);
        }
        foreach(var id in old)carts.Remove(id);
    }
    internal static void Clear(){
        scan=0;queue=new();pending.Clear();old.Clear();failed.Clear();
        foreach(var p in carts.Values)Drop(p);
        carts.Clear();Silence.Clear();Panel.Reset();Fx.ClearLight();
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

        try{Fleet.Update(__instance);}catch(Exception e){Preload.Warning(e);}
        try{Panel.Tick();}catch(Exception e){Preload.Warning(e);}

    }
}
