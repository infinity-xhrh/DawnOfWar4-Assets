using System;
using System.Collections.Generic;
using System.Linq;
using static FourFront.Api;
using static FourFront.Plan;

namespace FourFront;

// Only active for the opening wave. Preserve the game's actual squad choices,
// including faction variants and the distinction between scripted and AI starts.
internal sealed class Units
{
    readonly Plan plan;
    readonly Func<int,object> id;
    readonly Action<string> trace;
    readonly List<string>[] starters={new(),new()};
    readonly HashSet<int> seen=new();
    readonly List<(int Owner,int Entity)> squadIds=new();
    readonly int[] counts=new int[9];
    bool creating;
    internal bool Complete {get; private set;}

    internal Units(Plan plan,Func<int,object> id,Action<string> trace)
    {
        this.plan=plan;
        this.id=id;
        this.trace=trace;
    }

    // Stagger squads in front of each new HQ, independent of old camera and
    // script positions. Opposing starts use the same spacing.
    Pt SpawnPoint(int n,int index)
    {
        var anchor=plan.Seats[n-1].Start;
        var toCenter=plan.Map.Center-anchor;
        float length=toCenter.Distance(default);
        var forward=length<0.001f ? new Pt(0,1) : toCenter*(1f/length);
        var side=new Pt(-forward.Y,forward.X);
        int column=index%3;
        return anchor+forward*(24+6*(index/3))+side*(column==0 ? 0 : column==1 ? 7 : -7);
    }

    static Pt Limit(Pt offset,float max)
    {
        float length=offset.Distance(default);
        Require(float.IsFinite(length),"开局单位坐标无效");
        return length>max ? offset*(max/length) : offset;
    }
    static void Place(object action,Pt center,bool mirror)
    {
        var pos=Get(action,"Position");
        var old=Point(pos);
        Pt Orient(Pt diff)=>mirror ? -diff : diff;
        object Shift(object v)=>Vector(v,center+Orient(Limit(Point(v)-old,16)));
        foreach(var key in new[]{"MemberPositions","PatrolTargetPositions"})
        {
            var list=Maybe(action,key);
            if(list==null) continue;
            var moved=Items(list,512).Select(v=>
                key=="MemberPositions" && Point(v).Distance(default)<Point(v).Distance(old)
                    ? Vector(v,Orient(Point(v))) : Shift(v));
            Set(action,key,ListLike(list,moved));
        }
        // Scripted starters in this scenario have no initial move order.
        // The IL2CPP wrapper throws when boxing a null Nullable<Vector2D>.
        Set(action,"Position",Vector(pos,center));
        Set(action,"_legalizePosition",true);
        if(mirror) Set(action,"Direction",Convert.ToSingle(Get(action,"Direction"))+180f);
    }

    internal void Capture(object action)
    {
        if(Complete || creating) return;
        int n=Int(action,"BattleSlotId");
        if(n<1 || n>8 || !seen.Add(Int(action,"EntityId"))) return;
        string name=Text(action,"Identifier");
        if(!name.StartsWith("unit_",StringComparison.OrdinalIgnoreCase)) { trace("Unrecognized starter "+name); return; }
        var at=Point(Get(action,"Position"));
        var source=Text(action,"SpawnedSource");
        trace($"Unit {n} {name} at {at} source={source}");
        if(source is "Reinforce" or "Ability" or "Conversion" or "Revive" or "Upgrade" or "Replace") return;
        counts[n]++;
        squadIds.Add((n,Int(action,"EntityId")));
        if(n==plan.Fourth.Id || n>=7) {
            Place(action,SpawnPoint(n,counts[n]-1),n==plan.Fourth.Id);
            trace($"Unit {n} moved to {Point(Get(action,"Position"))}");
        }
        if(n>=7) return;
        int donor=Array.FindIndex(plan.Donors,s=>s.Id==n);
        if(donor<0) return;
        starters[donor].Add(name);
    }

    // Call after the tick that spawned the native squads, once the HQs are live.
    internal bool Finish(object battle)
    {
        if(Complete) return true;
        if(creating) return false;
        var live=Check.UnitCounts(battle);
        if(live.Take(6).Any(x=>x==0)) return false;
        creating=true;
        try
        {
            var entities=Get(battle,"EntitySystem");
            for(int k=0;k<2;k++)
            {
                int n=7+k, donor=plan.Donors[k].Id;
                if(counts[n]>0 || live[n-1]>0) continue;
                object slot=id(n);
                var hq=Check.Headquarters(battle,slot);
                Require(hq.Length==1,$"位置 {n} 无唯一总部，无法部署开局单位");
                int index=0;
                var group=starters[k];
                Require(group.Count>0 && group.Count==live[donor-1],"开局编队数与原席不一致");
                var t=Game("KingArt.BattleLib.Control.Actions.SpawnUnitAction");
                var position=Method(t,"Spawn",5).GetParameters()[3].ParameterType;
                foreach(var name in group)
                {
                    var pt=SpawnPoint(n,index++);
                    var cmd=Create(t);
                    Set(cmd,"_legalizePosition",true);
                    trace($"Starting unit {n} {name} {pt}");
                    int entity=(int)Call(entities,"NextEntityId",-1);
                    Call(cmd,"Spawn",entity,name,slot,Create(position,pt.X,pt.Y),0f);
                    squadIds.Add((n,entity));
                }
            }
            foreach(var (n,entity) in squadIds)
            {
                try {
                    var pt=Check.Location(battle,entity);
                    trace($"Live unit slot {n} entity {entity} at {pt} distance={pt.Distance(plan.Seats[n-1].Start):F1}");
                } catch(Exception e){trace($"Unit position unavailable {n} "+e.GetBaseException().Message);}
            }
            Complete=true;
            return true;
        }
        finally {creating=false;}
    }
}
