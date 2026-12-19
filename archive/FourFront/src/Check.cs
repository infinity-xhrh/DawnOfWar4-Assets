using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Security.Cryptography;
using static FourFront.Api;
using static FourFront.Plan;

namespace FourFront;

internal sealed record LiveSeat(int Id, int Team, bool Human, bool Ai, int Hqs, Pt At,
                                float Requisition, float Power, string Settings, string Difficulty, string Faction);

internal static class Check
{
    internal static string Fingerprint(string scenario, LiveSeat[] rows)
    {
        var lines = rows.OrderBy(r=>r.Id).Select(r=>FormattableString.Invariant(
            $"{r.Id}|{r.Team}|{r.Ai}|{r.Human}|{r.Hqs}|{r.At.X:R}|{r.At.Y:R}|{r.Faction}|{(r.Ai ? r.Difficulty : "-")}|{r.Requisition:R}|{r.Power:R}|{r.Settings}"));
        string data = scenario.ToLowerInvariant()+"\n"+string.Join("\n",lines);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data)))[..12];
    }
    internal static string Validate(LiveSeat[] rows, bool online, Plan? plan)
    {
        Require(rows.Select(r=>r.Id).OrderBy(id=>id).SequenceEqual(Enumerable.Range(1,8)),
                "未读取到独立的 1 至 8 号位置");
        Require(rows.All(x=>x.Ai != x.Human),"检测到空位或控制者冲突");
        var teams=rows.GroupBy(x=>x.Team).OrderByDescending(g=>g.Count(r=>r.Human)).ToArray();
        Require(teams.Length==2 && teams.All(t=>t.Count()==4),"不满足两队各四席");
        Require(teams[0].Count(x=>x.Human)==(online ? 4 : 1) && teams[1].All(x=>x.Ai),
                online ? "四名真人未同队或对面没有四个 AI" : "演练必须是一名真人加三个友方 AI，对四个敌方 AI");
        Require(teams[1].Select(x=>x.Difficulty).Distinct().Count()==1,"四个对手的难度不同");
        Require(rows.Select(x=>x.Settings).Distinct().Count()==1,"资源、人口或对战倍率配置不同");
        Require(rows.All(x=>x.Hqs==1),"八席没有各自唯一的总部");
        Require(rows.All(x=>float.IsFinite(x.At.X) && float.IsFinite(x.At.Y)),"无法确认总部位置");
        Require(rows.All(a=>rows.All(b=>a.Id==b.Id || a.At.Distance(b.At)>=36)),"总部间距低于 36");
        Require(rows.All(x=>float.IsFinite(x.Requisition) && float.IsFinite(x.Power) &&
                Math.Abs(x.Requisition-rows[0].Requisition)<.01f && Math.Abs(x.Power-rows[0].Power)<.01f),
                "首次采样的征调与电力不相等，请核对难度、开局花费与初始资源");
        if (plan!=null)
        {
            var map=rows.ToDictionary(r=>r.Id);
            Require(plan.Seats.All(s=>map[s.Id].Faction==s.Faction),"实际阵营和分配方案不一致");
            plan.Audit(i=>map[i].Team,i=>map[i].Human,i=>map[i].Ai,i=>map[i].Hqs,i=>map[i].At);
        }
        return online ? "本机开局检查通过，四名真人同队对四个 AI，八个总部。仍需核对其他客户端与整局同步。"
                      : "单机演练检查通过，一名真人和三个友方 AI 对四个 AI。尚未验证真人联机。";
    }

    // A slot flagged as AI can still be idle. Require a separate skirmish planner
    // for each bot before announcing a working opening. No native addresses are logged.
    internal static bool Planners(object battle,LiveSeat[] rows)
    {
        var ai=Maybe(battle,"AiSystem");
        if (ai==null) return false;
        var find=Method(ai.GetType(),"TryGetSkirmishAIPlanner",2);
        Type idType=find.GetParameters()[0].ParameterType;
        var planners=new HashSet<IntPtr>();
        foreach(var seat in rows.Where(s=>s.Ai))
        {
            object?[] query={Enum.ToObject(idType,seat.Id),null};
            if (!(bool)find.Invoke(ai,query)! || query[1]==null) return false;
            object planner=query[1]!;
            Require(Int(planner,"BattleSlotId")==seat.Id,"AI 逻辑与席位不匹配");
            IntPtr address=(IntPtr)Get(planner,"Pointer");
            Require(address!=IntPtr.Zero && planners.Add(address),"存在缺失或共享的 AI 控制器");
        }
        return planners.Count>=4;
    }

    internal static int[] Headquarters(object battle, object id)
    {
        var structures=Get(battle,"StructureSystem");
        var fn=Method(structures.GetType(),"GetHqEntitiesOfBattleSlot",2);
        object ids=Create(fn.GetParameters()[1].ParameterType);
        fn.Invoke(structures,new[]{id,ids});
        return Items(ids).Select(x=>Convert.ToInt32(x)).ToArray();
    }

    internal static int[] UnitCounts(object battle)
    {
        var system=Get(battle,"UnitSystem");
        var count=Method(system.GetType(),"GetUnitCountForBattleSlot",1);
        var slot=count.GetParameters()[0].ParameterType;
        return Enumerable.Range(1,8).Select(n=>Convert.ToInt32(count.Invoke(system,new[]{Enum.ToObject(slot,n)}))).ToArray();
    }

    internal static Pt Location(object battle,int entity)
    {
        object system=Get(battle,"SpatialSystem");
        var m=system.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(x=>x.Name=="TryGetPosition" && x.GetParameters().Length==2 &&
                       x.GetParameters()[0].ParameterType==typeof(int));
        object?[] a={entity,null};
        Require((bool)m.Invoke(system,a)! && a[1]!=null,"无法定位总部");
        return Point(a[1]!);
    }
    internal static LiveSeat[] Read(object battle)
    {
        var participants=Get(battle,"BattleParticipantSystem");
        var resources=Get(battle,"ResourceSystem");
        var getter=Method(resources.GetType(),"GetResource",2);
        var type=getter.GetParameters()[1].ParameterType;
        float Amount(object id,string name) => Convert.ToSingle(getter.Invoke(resources,new[]{id,Enum.Parse(type,name)}));
        var setup=Get(battle,"BattleSetup");
        var slots=Items(Call(setup,"GetPlayableSlots"));
        Require(slots.Length==8,$"引擎只提供 {slots.Length} 个可玩席位，未形成 4v4");
        var ops=Items(Get(Get(setup,"OperatorsConfig"),"Operators"));
        Require(ops.Length==8 && ops.Select(o=>Int(o,"Id")).Distinct().Count()==8 &&
                ops.Select(o=>Int(o,"BattleSlotId")).OrderBy(i=>i).SequenceEqual(Enumerable.Range(1,8)),
                "八个位置没有一一对应的独立控制者");
        return slots.OrderBy(s=>Int(s,"BattleSlotId")).Select(s=>{
            object id=Get(s,"BattleSlotId");
            var hq=Headquarters(battle,id);
            var live=Call(participants,"GetBattleSlotById",id);
            return new LiveSeat(Convert.ToInt32(id),Int(live,"TeamId"),
                (bool)Call(participants,"HasHumanOperator",id),(bool)Call(participants,"HasAIOperator",id),
                hq.Length,hq.Length==1 ? Location(battle,hq[0]) : default,
                Amount(id,"Requisition"),Amount(id,"Power"),Settings(s),Text(s,"AIDifficulty"),Text(s,"ChosenFaction"));
        }).ToArray();
    }
}
