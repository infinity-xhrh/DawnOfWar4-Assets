using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using static FourFront.Plan;
using static FourFront.Api;

namespace FourFront;

internal sealed class TwinBeacons
{
    public static readonly TwinBeacons Map=new();
    internal readonly Pt Center;
    internal readonly Pt[] Hq, Beacons, Power, Defense;
    internal readonly string Name;
    TwinBeacons()
    {
        using var stream=typeof(TwinBeacons).Assembly.GetManifestResourceStream("FourFront.TwinBeacons.json")!;
        using var file=JsonDocument.Parse(stream);
        var root=file.RootElement;
        Pt Read(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());
        Pt[] ReadAll(string key)=>root.GetProperty(key).EnumerateArray().Select(Read).ToArray();
        Name=root.GetProperty("name").GetString()!;
        Require(root.GetProperty("base").GetString()==Factory,"自制地图地形版本不匹配");
        Center=Read(root.GetProperty("center"));
        Hq=ReadAll("headquarters");
        Beacons=ReadAll("beacons");
        Power=ReadAll("power");
        Defense=ReadAll("defense");
        Require(Hq.Length==8 && Beacons.Length==2 && Power.Length==2 && Defense.Length==3,"地图配置不完整");
        Require(Hq[6]+Hq[7]==Center*2 && Beacons[0]+Beacons[1]==Center*2 && Power[0]+Power[1]==Center*2,
                "新增总部或资源点失去对称性");
        Require(Hq.Distinct().Count()==8 && Hq.All(x=>Hq.All(y=>x==y || x.Distance(y)>52)),"基地距离过近");
    }
    internal Layout LayoutFor(Seat[] home, Seat[] away)
    {
        bool low=home.All(s=>s.Id<=3);
        Require((low && away.All(s=>s.Id>=4)) || (home.All(s=>s.Id>=4) && away.All(s=>s.Id<=3)),
            "请保持原生两侧 1–3 和 4–6 的分组");
        return new Layout(Hq[low?6:7],Hq[low?7:6],Center);
    }
    internal Plan Assign(Plan p)
    {
        var native=p.Seats.Take(6).Select(s=>s.Id==p.Fourth.Id?p.Fourth:s).ToArray();
        var layout=LayoutFor(native.Where(s=>s.Team==p.HomeTeam).ToArray(),
                             native.Where(s=>s.Team==p.AwayTeam).ToArray());
        Pt Place(int n)=> n==p.Fourth.Id?layout.Home : n==8?layout.Away : Hq[(n==7?p.Fourth.Id:n)-1];
        return p with {Seats=p.Seats.Select(s=>s with {Start=Place(s.Id)}).ToArray(),Map=layout};
    }
    internal Pt Position(Pt anchor,int index)
    {
        if(index==0)return anchor;
        Require(anchor==Hq[6] || anchor==Hq[7],"新增基地锚点无效");
        var at=Defense[index-1];
        return anchor==Hq[6]?at:Center*2-at;
    }
}

// Route the opening structure commands through the same command path used by
// the simulation. Each base gets its faction's own HQ and defense package.
internal sealed class TwinOpening
{
    readonly Variant variant;
    readonly Plan plan;
    readonly Action<string> trace;
    readonly TwinBeacons map=TwinBeacons.Map;
    readonly List<Deployment.Building>[] sets=Enumerable.Range(0,9).Select(i=>new List<Deployment.Building>()).ToArray();
    readonly HashSet<int> observed=new();
    readonly List<Pt> resourcePoints=new();
    Deployment.Building? beacon,power;
    object? neutral;
    bool creating;
    internal bool Complete {get;private set;}
    internal TwinOpening(Variant v,Action<string> log){variant=v;plan=v.Match;trace=log;}
    internal void Capture(object a)
    {
        if(creating||Complete)return;
        int n=Int(a,"_battleSlotId");
        string name=Text(a,"_identifier");
        bool resource=name is "bdg_com_requisition_s1" or "bdg_com_powernode_edge_s1";
        if(!resource && (n<1 || n>8 || name.StartsWith("bdg_com_") || !name.StartsWith("bdg_")))return;
        if(!observed.Add(Int(a,"_entityId")))return;
        var v=Get(a,"_position");
        var item=new Deployment.Building(a.GetType(),name,v,default,Get(a,"_direction"),Get(a,"_structurePhase"),
                Get(a,"_damageRatio"),Get(a,"_skipTransitionAnimation"),Get(a,"_origin"),Get(a,"_isInvulnerable"),Get(a,"_source"));
        if(resource)
        {
            neutral=Get(a,"_battleSlotId");
            if(name=="bdg_com_requisition_s1")beacon=item;else power=item;
            resourcePoints.Add(Point(v));return;
        }
        var pack=sets[n];
        bool main=name.Contains("_hq_");
        if(main && pack.Any(x=>x.Name.Contains("_hq_")))throw new InvalidOperationException("重复总部 "+n);
        int index=main?0:1+pack.Count(x=>!x.Name.Contains("_hq_"));
        if(index>3)return;
        // Keep each original starting compound intact. The slot of the
        // fourth friend will be occupied by a new independent opponent.
        if(n!=plan.Fourth.Id && n!=8) { pack.Add(item);return; }
        var at=map.Position(plan.Seats[n-1].Start,index);
        Set(a,"_legalizePosition",true);
        Set(a,"_position",Vector(v,at));
        pack.Add(item);
        trace($"Base {n} {name} {Point(v)} -> {at}");
    }
    internal bool Finish(object battle)
    {
        if(Complete || creating)return Complete;
        if(sets.Skip(1).Take(6).Any(s=>!s.Any(x=>x.Name.Contains("_hq_"))) || beacon==null || power==null || neutral==null)return false;
        creating=true;
        try
        {
            var entities=Get(battle,"EntitySystem");
            void Spawn(Deployment.Building item,object id,Pt at)
            {
                int entity=(int)Call(entities,"NextEntityId",-1);
                var command=Create(item.Type,entity,item.Name,id,Vector(item.Position,at),item.Direction,
                    item.Phase,true,item.Damage,item.Skip,item.Origin,item.Protected,-1,item.Source);
                trace($"Extra {id} {item.Name} {at} #{entity}");
                Call(command,"Execute");
                var actual=Check.Location(battle,entity);
                trace($"Placed {id} {item.Name} {actual} #{entity}");
                if(item==beacon || item==power)
                    Require(actual.Distance(at)<0.2f,"新增资源点被地形推移");
            }
            foreach(var seat in plan.Seats)
            {
                var id=variant.Id(seat.Id);
                if(Check.Headquarters(battle,id).Length!=0)continue;
                var preferred=seat.Id>=7 ? plan.Donors[seat.Id-7].Id : seat.Id;
                var source=plan.Seats.Where(s=>s.Faction==seat.Faction && sets[s.Id].Any(b=>b.Name.Contains("_hq_")))
                    .OrderByDescending(s=>s.Id==preferred).FirstOrDefault();
                var model=sets.SelectMany(s=>s).First(x=>x.Name.Contains("_hq_"));
                var pack=source==null ? Names(seat.Faction).Select(name=>model with {Name=name}).ToArray()
                    :sets[source.Id].OrderByDescending(x=>x.Name.Contains("_hq_")).ToArray();
                if(seat.Id==7)
                {
                    // Use the original map commands as anchors, including the
                    // original faction-specific HQ position of the vacated slot.
                    var old=sets[plan.Fourth.Id].OrderByDescending(x=>x.Name.Contains("_hq_")).ToArray();
                    for(int i=0;i<pack.Length;i++)
                    {
                        var anchor=i<old.Length?Point(old[i].Position):
                            (Point(old[1].Position)+Point(old[2].Position))*0.5f;
                        Spawn(pack[i] with {Direction=old[Math.Min(i,old.Length-1)].Direction},id,anchor);
                    }
                }
                else if(seat.Id==8)
                {
                    // Stock Ork compounds can list the gun and banners in
                    // different orders. Pair like structures across the centre
                    // while preserving the donor's own facing on this side.
                    if(seat.Faction==plan.Fourth.Faction)
                    {
                        var opposite=sets[plan.Fourth.Id].OrderByDescending(x=>x.Name.Contains("_hq_")).ToArray();
                        var available=pack.ToList();
                        for(int i=0;i<opposite.Length;i++)
                        {
                            int pick=available.FindIndex(b=>b.Name==opposite[i].Name);
                            Require(pick>=0,"同阵营新增基地的建筑种类不一致");
                            pack[i]=available[pick];
                            available.RemoveAt(pick);
                        }
                        Require(available.Count==0,"同阵营新增基地的建筑数量不一致");
                    }
                    for(int i=0;i<pack.Length;i++)Spawn(pack[i],id,map.Position(seat.Start,i));
                }
                else throw new InvalidOperationException("原生总部生成失败，席位 "+seat.Id);
            }
            var extra=map.Beacons.Concat(map.Power).ToArray();
            float clearance=extra.Min(x=>resourcePoints.Min(x.Distance));
            trace("Resource clearance "+clearance);
            Require(clearance>=30,"新增资源与原版资源过近");
            foreach(var pt in map.Beacons)Spawn(beacon,neutral,pt);
            foreach(var pt in map.Power)Spawn(power,neutral,pt);
            return Complete=true;
        }
        finally {creating=false;}
    }
    static string[] Names(string faction)=>faction switch {
        "SpaceMarine"=>new[]{"bdg_spm_hq_s1","bdg_spm_turretsmall_base_s1","bdg_spm_turretsmall_base_s1"},
        "Necron"=>new[]{"bdg_nec_hq_s1","bdg_nec_turretsmall_gaussexterminator_s1","bdg_nec_turretsmall_gaussexterminator_s1"},
        "Ork"=>new[]{"bdg_ork_hq_s1","bdg_ork_banner_s1","bdg_ork_banner_s1","bdg_ork_mekgun_megakannon_s1"},
        "AdeptusMechanicus"=>new[]{"bdg_adm_hq_s1","bdg_adm_turretsmall_cognishvystubber_s1","bdg_adm_turretsmall_cognishvystubber_s1","bdg_adm_turretsmall_cognishvystubber_s1"},
        _=>throw new InvalidOperationException(faction)
    };
}
