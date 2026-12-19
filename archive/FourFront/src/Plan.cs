using System;
using System.Linq;
using System.Collections.Generic;

namespace FourFront;

internal sealed record Seat(int Id, int Team, bool Bot, string Faction, string Difficulty,
                            string Settings, Pt Start);
internal sealed record Plan(Seat[] Seats, Seat Fourth, Seat[] Donors, int HomeTeam, int AwayTeam, Layout Map)
{
    internal const string Version = "7087.119646.2026-12-10T12-45-40";
    internal const string Scenario = "DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_6p";
    internal const string Factory = "HiveCity_Manufactorum_HiveCity_01_Skirmish_6P_01";
    internal static bool IsMap(string name) => string.Equals(Scenario,name,StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Factory,name,StringComparison.OrdinalIgnoreCase);

    internal static bool AllowsPrivate(bool enabled, string type, string visibility, bool ranked, string room)
        => enabled && type == "Multiplayer" && visibility == "Private" && !ranked && room == "FF44";

    internal static void Require(bool valid, string reason)
    {
        if (!valid) throw new InvalidOperationException(reason);
    }

    // The stock 3+3 roster carries the four original human IDs across loading.
    // Move one member across the map. The two added operator IDs always belong to AI.
    internal static Plan Make(IEnumerable<Seat> input, bool online, bool steel=false)
    {
        var s = input.OrderBy(x => x.Id).ToArray();
        Require(s.Select(x => x.Id).SequenceEqual(Enumerable.Range(1,6)), "需要原生的 1 到 6 号位");
        var groups = s.GroupBy(x => x.Team).OrderByDescending(g => g.Count(x => !x.Bot)).ToArray();
        Require(groups.Length == 2 && groups.All(g => g.Count() == 3), "大厅需保留原始 3+3 分队");
        var home = groups[0].ToArray();
        var away = groups[1].ToArray();
        Require(home.Count(x => !x.Bot) == (online ? 3 : 1) && away.Count(x => !x.Bot) == (online ? 1 : 0),
                online ? "私房要求一侧三位真人，对侧一位真人和两个 AI" : "单机演练需要一名真人和五个 AI");
        Require(s.Select(x => x.Settings).Distinct().Count() == 1, "双方初始资源、人口或战斗倍率有差异");
        Require(s.Where(x => x.Bot).Select(x => x.Difficulty).Distinct().Count() == 1, "请统一 AI 难度");
        Require(s.All(x=>x.Faction is "SpaceMarine" or "Ork" or "Necron" or "AdeptusMechanicus"),
                "请选择四个原版阵营，避免随机或自定义阵营");
        var fourth = online ? away.Single(x => !x.Bot) : away[0];
        var donors = away.Where(x => x.Id != fourth.Id).ToArray();
        var layout = steel ? TwinBeacons.Map.LayoutFor(home,away) : Layout.Build(home.Select(x => x.Start).ToArray(),away.Select(x => x.Start).ToArray());
        var output = s.Select(x => x.Id == fourth.Id ? x with {Team = home[0].Team, Start = layout.Home} : x)
            .Concat(new[] { donors[0] with {Id = 7, Start = fourth.Start},
                            donors[1] with {Id = 8, Start = layout.Away} }).ToArray();
        Require(output.Count(x => x.Team == away[0].Team && x.Bot) == 4 &&
                output.Count(x => x.Team == home[0].Team && !x.Bot) == (online ? 4 : 1),
                "八席分配校验失败");
        var plan=new Plan(output, fourth, donors, home[0].Team, away[0].Team, layout);
        return steel ? TwinBeacons.Map.Assign(plan) : plan;
    }

    internal void Audit(Func<int,int> team, Func<int,bool> human, Func<int,bool> bot,
                        Func<int,int> hq, Func<int,Pt> pos)
    {
        foreach (var s in Seats)
        {
            Require(team(s.Id) == s.Team, $"位置 {s.Id} 所属队伍错误");
            Require(bot(s.Id) == s.Bot && human(s.Id) != s.Bot, $"位置 {s.Id} 的实际控制者错误");
            Require(hq(s.Id) == 1, $"位置 {s.Id} 没有唯一总部");
            var here = pos(s.Id);
            Require(here.Distance(s.Start) < 65, $"位置 {s.Id} 的总部偏离预定区域");
            foreach (var other in Seats.Where(x => x.Id < s.Id))
                Require(here.Distance(pos(other.Id)) >= 36, "总部间距不足");
        }
    }
}
