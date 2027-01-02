using Assets.Code.Gameplay;
using Assets.Code.Gameplay.Puppet;
using Squad=KingArt.BattleLib.Entities.Unit;
namespace UnitStreaming;

internal sealed class Infantry
{
    readonly record struct Ticket(int Member,int Owner);
    readonly Dictionary<IntPtr,Ticket> waiting=new();
    readonly Queue<(IntPtr key, Ticket ticket)> order=new();
    readonly Func<string,bool> owns;
    readonly Func<IntPtr,bool> bound;
    int scan;

    internal Infantry(Func<string,bool> owns, Func<IntPtr,bool> bound)
    {
        this.owns=owns;this.bound=bound;
    }
    internal void Add(RunAndGunVisualPuppet p)
    {
        if(!owns(p.Config?.Identifier))return;
        var t=new Ticket(p.EntityId,p.UnitEntityId);
        if(waiting.TryGetValue(p.Pointer,out var old)&&old==t)return;
        waiting[p.Pointer]=t;
        order.Enqueue((p.Pointer,t));
    }
    internal void Remove(IntPtr key){waiting.Remove(key);if(waiting.Count==0)order.Clear();}
    internal void Clear(){waiting.Clear();order.Clear();scan=0;}

    static bool Alive(Ticket t)
    {
        return Battle.UnitSystem.TryGetUnit(t.Owner,out Squad u)&&u!=null&&!u.IsMarkedForDelayedDeath&&
               Battle.UnitSystem.TryGetMember(t.Member,out var m)&&m!=null&&m.UnitEntityId==t.Owner&&
               !m.IsDead&&!m.IsDying;
    }
    internal void Update(RunAndGunSystem system,Func<RunAndGunVisualPuppet,bool> bind)
    {
        var puppets=system._entityIdToVisualPuppet;
        if(puppets==null)return;
        if(--scan<=0)
        {
            scan=43;
            foreach(var pair in puppets)
            {
                var p=pair.Value;
                if(p!=null&&!bound(p.Pointer)&&!waiting.ContainsKey(p.Pointer))Add(p);
            }
        }
        // Give a pooled model without a renderer another turn without blocking
        // a whole squad behind it. An expired key cannot bind a recycled puppet.
        for(int i=order.Count;i>0&&order.Count!=0;i--)
        {
            var (key,t)=order.Dequeue();
            if(!waiting.TryGetValue(key,out var actual)||t!=actual)continue;
            if(bound(key)||!puppets.TryGetValue(t.Member,out var p)||p==null||
               p.Pointer!=key||p.EntityId!=t.Member||p.UnitEntityId!=t.Owner||!owns(p.Config?.Identifier)||!Alive(t))
            {
                waiting.Remove(key);
                continue;
            }
            if(p._model==null){order.Enqueue((key,t));continue;}
            if(bind(p))waiting.Remove(key);
            else order.Enqueue((key,t));
            break;
        }
    }
}
