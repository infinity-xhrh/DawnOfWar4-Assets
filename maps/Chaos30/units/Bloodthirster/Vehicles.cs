using Assets.Code.Gameplay.Vehicles;
using System.Collections.Concurrent;

namespace UnitStreaming;

// Pointer keys are ONLY for visual pooling. Capture both simulation IDs at creation,
// then resolve the puppet again in the current vehicle system before touching it.
internal sealed class Vehicles<T> where T:class,IDisposable
{
    readonly record struct Ticket(IntPtr Key,int Entity,int Owner,string Model);
    readonly record struct Change(Ticket Ticket,bool Spawn,bool Dead,bool Reset);
    ConcurrentQueue<Change> changes=new();
    readonly Dictionary<IntPtr,Ticket> pending=new();
    readonly HashSet<IntPtr> rejected=new();
    readonly List<IntPtr> old=new();
    readonly Func<string,bool> ours;
    readonly Func<VehicleVisualPuppet,T> create;
    readonly Action<IntPtr,T,bool> retire;
    readonly Action<IntPtr> recycle;
    readonly Action<T> death;
    readonly Func<VehicleVisualPuppet,bool> skip;
    internal readonly Dictionary<IntPtr,T> Live=new();
    int scan;
    internal Vehicles(Func<string,bool> ours, Func<VehicleVisualPuppet,T> create,
                      Func<VehicleVisualPuppet,bool> skip=null, Action<IntPtr,T,bool> retire=null,
                      Action<IntPtr> recycle=null,Action<T> death=null)
    {
        this.ours=ours;this.create=create;this.skip=skip;this.recycle=recycle;this.death=death;
        this.retire=retire??((_,actor,_)=>actor.Dispose());
    }

    static Ticket Identify(VehicleVisualPuppet p)=>new(p.Pointer,p.EntityId,p.UnitEntityId,p.Identifier);
    internal void ChangePuppet(VehicleVisualPuppet p,bool spawn,bool dead=false)
        =>changes.Enqueue(new(Identify(p),spawn,dead,!spawn));
    internal void Dying(VehicleVisualPuppet p)=>changes.Enqueue(new(Identify(p),false,true,false));
    internal bool Bound(IntPtr pointer)=>Live.ContainsKey(pointer);

    void Drain(ArtSet art)
    {
        while(changes.TryDequeue(out var e))
        {
            var key=e.Ticket.Key;
            pending.Remove(key);
            if(e.Dead && Live.TryGetValue(key,out var dying))death?.Invoke(dying);
            if(e.Dead&&!e.Reset){rejected.Add(key);continue;}
            rejected.Remove(key);
            recycle?.Invoke(key);
            if(Live.Remove(key,out var previous))retire(key,previous,true);
            if(e.Spawn && !art.Failed)pending[key]=e.Ticket;
        }
    }

    internal void Update(VehicleSystem system,ArtSet art)
    {
        Drain(art);
        if(!art.Pump()){if(art.Failed)pending.Clear();return;}
        var current=system._puppetsByEntityId;
        if(current==null)return;
        if(--scan<=0)
        {
            // Only for puppets predating a hook or a quality reload.
            scan=300;
            foreach(var pair in current)
            {
                var p=pair.Value;
                if(p!=null && ours(p.Identifier) && !Live.ContainsKey(p.Pointer) &&
                   !rejected.Contains(p.Pointer) && !pending.ContainsKey(p.Pointer))pending[p.Pointer]=Identify(p);
            }
        }
        if(pending.Count==0)return;
        old.Clear();
        foreach(var pair in pending)
        {
            var t=pair.Value;
            try
            {
                if(!current.TryGetValue(t.Entity,out var p) || p==null || p.Pointer!=t.Key ||
                   p.EntityId!=t.Entity || p.UnitEntityId!=t.Owner || p.Identifier!=t.Model ||
                   !ours(p.Identifier) || p.IsEnabled==EnablingState.Dying || (skip?.Invoke(p)??false))
                {
                    old.Add(t.Key);continue;
                }
                if(p.Model==null)continue;
                if(!art.TryBind())break;
                old.Add(t.Key);
                Live[t.Key]=art.Bind(()=>create(p));
            }
            catch(Exception error)
            {
                old.Add(t.Key);rejected.Add(t.Key);art.Load.Report(error);
            }
            break;
        }
        foreach(var id in old)pending.Remove(id);
    }

    internal void Animate(ArtSet art,Func<T,bool> frame)
    {
        old.Clear();
        foreach(var pair in Live)
        {
            try { if(frame(pair.Value))continue; }
            catch(Exception error){rejected.Add(pair.Key);art.Load.Report(error);}
            try { retire(pair.Key,pair.Value,false); }
            catch(Exception error){art.Load.Report(error);}
            old.Add(pair.Key);
        }
        foreach(var id in old)Live.Remove(id);
    }

    internal void Clear()
    {
        changes=new();pending.Clear();rejected.Clear();scan=0;old.Clear();
        foreach(var item in Live.Values)try{item.Dispose();}catch(Exception){/* permit remaining cleanup */}
        Live.Clear();
    }
}
