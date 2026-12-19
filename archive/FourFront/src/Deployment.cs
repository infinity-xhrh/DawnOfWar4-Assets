using System;
using System.Collections.Generic;
using System.Linq;
using static FourFront.Api;
using static FourFront.Plan;

namespace FourFront;

// Optional standalone experiment, never used to edit a community-provided eight-seat map.
// Capture only the initial, owned buildings. The stock neutral map objectives stay in place.
internal sealed class Deployment
{
    readonly Plan plan;
    readonly Func<int,object> slotId;
    readonly List<Building>[] packages = { new(), new() };
    readonly Pt?[] bases = new Pt?[9];
    readonly HashSet<int> nativeHqs = new();
    readonly HashSet<int> observed = new();
    readonly int[] count = new int[9];
    int stableCount=-1;
    Pt enemyAnchor;
    bool creating;
    bool alreadyMoved;
    internal Action<string>? Trace;
    internal bool Complete {get;private set;}
    internal Deployment(Variant v) : this(v.Match,v.Id) { }
    internal Deployment(Plan match, Func<int,object> id) { plan=match; slotId=id; }
    internal sealed record Building(Type Type,string Name,object Position,Pt Offset,object Direction,
                         object Phase,object Damage,object Skip,object Origin,object Protected,object Source);

    internal void Capture(object action)
    {
        if (creating || Complete) return;
        int owner=Int(action,"_battleSlotId");
        if (owner<1 || owner>8) return;
        string name=Text(action,"_identifier");
        if (!name.StartsWith("bdg_",StringComparison.Ordinal) || name.StartsWith("bdg_com_",StringComparison.Ordinal)) return;
        bool hq=name.Contains("_hq_",StringComparison.Ordinal);
        if (!observed.Add(Int(action,"_entityId"))) return;
        if(hq) nativeHqs.Add(owner);
        count[owner]++;
        Trace?.Invoke($"Spawn {owner} {name} {Point(Get(action,"_position"))}");
        int donor=Array.FindIndex(plan.Donors,s=>s.Id==owner);
        if (owner!=plan.Fourth.Id && donor<0) return;
        var vec=Get(action,"_position");
        Pt at=Point(vec);
        if(hq)
        {
            Require(!bases[owner].HasValue,$"第 {owner} 席有重复总部");
            bases[owner]=at;
        }
        if(hq && owner==plan.Fourth.Id)
        {
            // Some versions place the HQ from the camera start, others use a scripted location.
            // If the engine already moved it, keep seat 7 at the old enemy-side start.
            bool moved=at.Distance(plan.Map.Home)<at.Distance(plan.Fourth.Start);
            alreadyMoved=moved;
            Require(at.Distance(moved ? plan.Map.Home : plan.Fourth.Start)<65,
                    "本图实际出生区偏离配置过远");
            enemyAnchor=moved ? plan.Fourth.Start : at;
            Require(plan.Seats.Where(s=>s.Id!=7).All(s=>s.Start.Distance(enemyAnchor)>=36),
                    "第七席出生位置与其他基地过近");
        }
        Require(bases[owner].HasValue,"开局生成顺序不符，未先检测到总部");
        var offset=at-bases[owner].GetValueOrDefault();
        Require(offset.Distance(default)<60 && count[owner]<=12,"开局建筑分布不符合预期");
        if(donor>=0)
        {
            packages[donor].Add(new(action.GetType(),name,vec,offset,Get(action,"_direction"),
                Get(action,"_structurePhase"),Get(action,"_damageRatio"),Get(action,"_skipTransitionAnimation"),
                Get(action,"_origin"),Get(action,"_isInvulnerable"),Get(action,"_source")));
            return;
        }
        if(alreadyMoved) return;
        Set(action,"_legalizePosition",true);
        Set(action,"_position",Vector(vec,plan.Map.Home-offset));
    }

    internal bool TryFinish(object battle)
    {
        if (Complete) return true;
        if (nativeHqs.Count==8) return Complete=true;
        if (!Enumerable.Range(1,6).All(nativeHqs.Contains)) return false;
        // Stock logs show an HQ and two turrets, or an Ork HQ, two banners and a gun.
        // Mechanicus was only preloaded in local logs. Also wait for a quiet tick in that case.
        var native=plan.Seats.Take(6);
        if(native.Any(s=>count[s.Id]<(s.Faction=="Ork" ? 4 : 3))) return false;
        if(native.Any(s=>s.Faction=="AdeptusMechanicus") && stableCount!=observed.Count)
        {
            stableCount=observed.Count;
            return false;
        }
        var entities=Get(battle,"EntitySystem");
        var anchors=new[]{enemyAnchor,plan.Map.Away};
        creating=true;
        try
        {
            for(int n=7;n<=8;n++)
            {
                var id=slotId(n);
                if (nativeHqs.Contains(n) || Check.Headquarters(battle,id).Length>0) continue;
                foreach(var b in packages[n-7])
                {
                    int entity=(int)Call(entities,"NextEntityId",-1);
                    object command=Create(b.Type,entity,b.Name,id,Vector(b.Position,anchors[n-7]+b.Offset),
                        b.Direction,b.Phase,true,b.Damage,b.Skip,b.Origin,b.Protected,-1,b.Source);
                    Call(command,"Execute");
                }
            }
            Complete=true;
            return true;
        }
        finally { creating=false; }
    }
}
