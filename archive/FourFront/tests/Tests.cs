using System;
using System.Linq;
using static FourFront.Plan;

namespace FourFront;
internal static class Tests
{
    static int cases;
    static void Expect(bool condition)
    {
        if(!condition) throw new Exception("Check failed at "+(cases+1));
        cases++;
    }
    static void Reject(Action a)
    {
        try { a(); }
        catch(InvalidOperationException) { cases++; return; }
        throw new Exception("Invalid state was accepted at "+(cases+1));
    }
    static LiveSeat[] Live(Plan p) => p.Seats.Select(r=>new LiveSeat(r.Id,r.Team,!r.Bot,r.Bot,1,r.Start,
                                                     100,100,r.Settings,r.Difficulty,r.Faction)).ToArray();
    static void Main()
    {
        MapTests.Run();
        var real=Layout.Build(new Pt[]{new(-.6485177f,351.44608f), new(210.1636f,295.85443f), new(293.44257f,82.06259f)},
            new Pt[]{new(-363.4903f,1.3656006f),new(-307.14154f,-241.37683f),new(-85.75679f,-307.01648f)});
        Console.WriteLine("Barren Frontline fourth bases "+real);
        SessionTests.Run();
        TemplateTests.Run();
        Console.WriteLine("Map tests passed");
        VariantTests.Run();
        ReadTests.Run();
        Console.WriteLine("Variant, controller and rollback tests passed");
        Expect(IsMap(Scenario) && IsMap(Scenario.ToUpperInvariant()));
        Expect(!IsMap(Scenario+"_other") && !IsMap(Scenario.Replace("6p","2p")));
        Expect(AllowsPrivate(true,"Multiplayer","Private",false,"FF44"));
        Expect(!AllowsPrivate(false,"Multiplayer","Private",false,"FF44"));
        Expect(!AllowsPrivate(true,"Multiplayer","Public",false,"FF44"));
        Expect(!AllowsPrivate(true,"Multiplayer","Private",true,"FF44"));
        Expect(!AllowsPrivate(true,"Matchmaking","Private",false,"FF44"));
        Expect(!AllowsPrivate(true,"Multiplayer","Private",false,"another"));
        var s=Enumerable.Range(1,6).Select(i=>new Seat(i,i<=3 ? 1 : 2,i>4,"Ork","Medium","default",
                                              new(i<=3?-300:300,(i%3-1)*180))).ToArray();
        var p=Make(s,true);
        foreach(bool reverse in new[]{false,true})
        {
            var plan=Make(reverse ? s.Select(x=>x with{Bot=x.Id<3}) : s,true,true);
            Expect(plan.Seats.Select(x=>x.Start).Distinct().Count()==8);
            var groupA=plan.Seats.Where(x=>!x.Bot).Select(x=>x.Start).ToArray();
            var groupB=plan.Seats.Where(x=>x.Bot).Select(x=>x.Start).ToArray();
            Expect(groupA.Length==4 && groupB.Length==4 && plan.Map.Home+plan.Map.Away==2*plan.Map.Center);
            Expect(TwinBeacons.Map.Hq.All(x=>plan.Seats.Count(y=>y.Start==x)==1));
            Expect(plan.Seats[6].Start==TwinBeacons.Map.Hq[plan.Fourth.Id-1]);
            Check.Validate(Live(plan),true,plan);
        }
        Expect(p.Seats.Count(r=>r.Team==1&&!r.Bot)==4 && p.Seats.Count(r=>r.Team==2&&r.Bot)==4);
        Expect(p.Seats.Select(r=>r.Start).Distinct().Count()==8);
        Expect(Make(s.Reverse(),true).Seats.SequenceEqual(p.Seats));
        for(int friend=1;friend<=6;friend++)
        {
            var variant=Make(s.Select(r=>r with { Bot=r.Team==(friend<=3 ? 1:2) && r.Id!=friend }),true);
            Expect(variant.Fourth.Id==friend);
            Check.Validate(Live(variant),true,variant);
            var steel=Make(s.Select(r=>r with { Bot=r.Team==(friend<=3 ? 1:2) && r.Id!=friend }),true,true);
            var design=TwinBeacons.Map;
            Expect(steel.Seats[6].Start==design.Hq[friend-1] && steel.Seats[6].Bot);
            Expect(steel.Seats[friend-1].Start==design.Hq[friend<=3?7:6] && !steel.Seats[friend-1].Bot);
            Expect(steel.Seats[7].Start==design.Hq[friend<=3?6:7] && steel.Seats[7].Bot);
            Expect(steel.Seats.Take(6).Where(x=>x.Id!=friend).All(x=>x.Start==design.Hq[x.Id-1]));
            Check.Validate(Live(steel),true,steel);
        }
        Expect(TwinBeacons.Map.Power[0]+TwinBeacons.Map.Power[1]==2*TwinBeacons.Map.Center);
        Expect(TwinBeacons.Map.Beacons[0]+TwinBeacons.Map.Beacons[1]==2*TwinBeacons.Map.Center);
        foreach(int index in Enumerable.Range(0,4))
            Expect(TwinBeacons.Map.Position(TwinBeacons.Map.Hq[6],index)+TwinBeacons.Map.Position(TwinBeacons.Map.Hq[7],index)==2*TwinBeacons.Map.Center);
        var solo=Make(s.Select(r=>r with{Bot=r.Id!=2}),false);
        Check.Validate(Live(solo),false,solo);
        Reject(()=>Check.Validate(Live(solo),true,null));
        Reject(()=>Make(s,false));
        Reject(()=>Make(s.Take(5),true));
        Reject(()=>Make(s.Append(s[0]),true));
        Reject(()=>Make(s.Select(r=>r.Id==2 ? r with{Settings="boosted"}:r),true));
        Reject(()=>Make(s.Select(r=>r.Id==6 ? r with{Difficulty="Easy"}:r),true));
        Reject(()=>Make(s.Select(r=>r.Id==4 ? r with{Team=1}:r),true));
        Reject(()=>Make(s.Select(r=>r.Id==6 ? r with{Bot=false}:r),true));
        Reject(()=>Make(s.Select(r=>r.Id==1 ? r with{Faction="Random"}:r),true));
        string[] picks={"SpaceMarine","Ork","Necron","AdeptusMechanicus","SpaceMarine","Ork"};
        var mixed=Make(s.Select(r=>r with{Faction=picks[r.Id-1]}),true);
        Expect(mixed.Seats.Select(r=>r.Faction).SequenceEqual(picks.Concat(picks.Skip(4))));
        Check.Validate(Live(mixed),true,mixed);
        var good=Live(p);
        Expect(IsMap(Factory));
        var code=Check.Fingerprint(Scenario,good);
        Expect(code.Length==12 && code==Check.Fingerprint(Scenario,good.Reverse().ToArray()));
        Expect(code!=Check.Fingerprint(Factory,good));
        Expect(code!=Check.Fingerprint(Scenario,good.Select(x=>x with { Faction="SpaceMarine" }).ToArray()));
        Expect(code!=Check.Fingerprint(Scenario,good.Select(x=>x with { At=x.At+new Pt(1,1) }).ToArray()));
        Check.Validate(good,true,p);
        Check.Validate(good.Reverse().ToArray(),true,null);
        Reject(()=>Check.Validate(good.Take(6).ToArray(),true,null));
        void Bad(LiveSeat replacement) => Reject(()=>Check.Validate(good.Take(7).Append(replacement).ToArray(),true,null));
        var a=good.Last();
        Bad(a with{Id=1}); Bad(a with{Hqs=0}); Bad(a with{Hqs=2}); Bad(a with{At=good[2].At});
        Bad(a with{Ai=false}); Bad(a with{Human=true}); Bad(a with{Human=true,Ai=false});
        Bad(a with{Team=1}); Bad(a with{Power=200}); Bad(a with{Settings="different"});
        Bad(a with{Requisition=float.NaN}); Bad(a with{Difficulty="Low"});
        Console.WriteLine($"OK: {cases} additional checks including invalid sessions and 4v4 fairness");
    }
}
