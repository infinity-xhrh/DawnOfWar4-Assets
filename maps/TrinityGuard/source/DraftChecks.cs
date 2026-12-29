using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using TrinityGuard;

static class Checks {
    static void Assert(bool x,string msg){if(!x)throw new Exception(msg);}
    static string CheckLedger(Seat s) {
        var l=new OathLedger(s);
        Assert(l.Id==s.Id&&l.Round==s.Wave,"owner");
        var expected = s.History.Where(c=>c.Lasting).Concat(s.Prizes).ToList();
        if(s.Timed!=null)expected.Add(s.Timed);
        Assert(l.Rows.Length==expected.Count&&expected.Count<=10,"size");
        Assert(l.Rows.Select(r=>r.Card).ToHashSet().SetEquals(expected),"unearned row");
        Assert(l.Tone==(s.Timed!=null?2:expected.Count==0?0:1),"tone");
        foreach(var r in l.Rows){
            Assert(r.Tag==(r.Card.Mode switch {"P"=>"常驻","B"=>"誓约","A" or "R"=>"清波","W"=>"限时",_=>"?"}),"source");
            Assert(r.Text==r.Card.Effect.Replace("每次清波",""),"wrong value");
        }
        Assert((s.Timed==null)||l.Expiry.Contains(s.Wave==19?"终战结束":"第 "+(s.Wave+1)+" 波"),"expiry text");
        return l.Header+"|"+l.Round+"|"+l.Note+"|"+l.Expiry+"|"+string.Join("*",l.Rows.Select(r=>r.Tag+r.Card.Name+r.Text));
    }
    static void Main(string[] args) {
        int checkedSizes=0;
        for(int g=1;g<=Drift.Groups;g++){
            int cap=g>=64?360:g>=36?504:720;
            float rate=g>=64?20:g>=36?24:30;
            Assert(Drift.Budget(g)==cap&&Math.Abs(rate*Drift.Interval(g)-1f)<1e-5f,"particle budget");
            for(int size=4;size<=1080;size+=4){
                int count=Drift.Count(size,g);
                Assert(count>=2&&count<=18&&g*count<=cap&&g*count<=Drift.Limit,"mesh capacity");
                var a=Drift.Sample(234+g,count-1,12.34f,size);
                Assert(float.IsFinite(a.X+a.Y+a.SideX+a.SideY+a.TailX+a.TailY),"particle position");
                checkedSizes++;
            }
        }
        Console.WriteLine("Particle density checks {0}, peak high-density budget {1}",checkedSizes,Drift.Budget(64));
        int loops=int.Parse(args[0]);
        string[] decks={"BMFDTG","XPOGHB","SRHSRH","CKGCKG","LSGPOR"};
        int offers=0,rerolls=0,maxUnits=0,active=0,autos=0,autoUnits=0,maxLast=0,combos=0,expired=0;
        var builds=new HashSet<string>();var starts=new HashSet<string>();
        var handCount=new Dictionary<string,int>();var chosen=new Dictionary<string,int>();
        var first=new int[20];var last=new int[20];var units=new int[4];
        for(int n=0;n<loops;n++){
            var d=new Dice((uint)n);
            int seed=unchecked((int)Dice.Mix((uint)n));
            string deck=decks[n%decks.Length];
            for(int i=1;i<=4;i++){
                var s=new Seat(i,seed,deck);var replica=new Seat(i,seed,deck);
                first[s.Early]++;last[s.Late]++;
                var fired=new List<string>();string previous="";int u=0;
                for(int wave=1;wave<20;wave++){
                    int tick=wave*563+d.Next(433);
                    var timed=s.Timed;
                    fired.Clear();
                    s.Open(wave,tick,fired.Add);var startLedger=CheckLedger(s);
                    if(timed!=null){Assert(fired.First()=="End"+timed.Key,"expiration");expired++;}
                    var expected=s.Kept.Where(c=>c.Mode=="R").Concat(s.Prizes.Where(c=>c.Mode=="A")).Select(c=>c.Key).ToArray();
                    Assert(fired.Skip(timed==null?0:1).SequenceEqual(expected),"recurring");
                    Assert(!s.Accepts(previous,out _),"stale");
                    var old=s.Hand;
                    if(wave==1)starts.Add(s.ListKeys());
                    if((n%4==0&&wave>=17||d.Next(6)==1)&&s.CanRoll) {
                        Assert(s.Accepts(s.Request(3),out int k)&&k==3,"reroll request");
                        string stale=s.Request(2);
                        Assert(s.Roll()&&!s.Roll()&&!s.Accepts(stale,out _),"duplicate reroll");
                        Assert(!s.Hand.Intersect(old).Any(),"reroll overlap");
                        rerolls++;Assert(CheckLedger(s)==startLedger,"reroll changed active statuses");
                    }
                    offers++;
                    Assert(s.Hand.Length==3&&s.Hand.Distinct().Count()==3,"duplicates");
                    Assert(s.Hand.Select(c=>c.School).Distinct().Count()==3,"one of each school");
                    foreach(var c in s.Hand){
                        Assert(!s.Kept.Contains(c),"repeat passive");Assert(wave>=c.First&&wave<=c.Last,"wave gate");
                        handCount[c.Key]=handCount.GetValueOrDefault(c.Key)+1;
                    }
                    var troop=Array.FindIndex(s.Hand,c=>c.Mode=="U");
                    Assert(s.Hand.Count(c=>c.Mode=="U")==((wave==s.Early||wave==s.Late)?1:0),"troop window");
                    if(troop>=0) {
                        u++;
                        Assert(deck.Substring(wave<10?0:3,3).Contains(s.Hand[troop].Key[1]),"correct pool");
                    }
                    int auto=s.Automatic();
                    Assert(auto>=0&&s.Hand[auto].Mode!="U","auto reinforcement");
                    int pick=i==1?auto:i==2&&troop!=-1?troop:i==3?Array.FindIndex(s.Hand,c=>c.School==n%3):d.Next(3);
                    previous=s.Request(pick);
                    Assert(s.Accepts(previous,out var option)&&option==pick,"lookup");
                    Assert(!s.Accepts("TG5.xxx",out _)&&!s.Accepts(s.Request(4),out _),"invalid");
                    fired.Clear();
                    int code=s.Choose(pick,fired.Add);
                    Assert(code>0&&!s.Accepts(previous,out _)&&s.Choose(0,fired.Add)==0,"duplicate");
                    Assert(fired.Count==1+(s.Bonus==null?0:1),"action count");
                    Assert(s.Kept.Count<=s.Limit,"passive cap");
                    var c0=s.Recent!;chosen[c0.Key]=chosen.GetValueOrDefault(c0.Key)+1;
                    if(c0.Mode=="U")active++;
                    if(i==1){autos++;if(c0.Mode=="U")autoUnits++;}
                    if(s.Bonus!=null)combos++;
                    replica.Restore(wave,tick,code);Assert(CheckLedger(s)==CheckLedger(replica),"reconnect changed display");
                    Assert(replica.Token==s.Token&&replica.History.SequenceEqual(s.History)&&s.Prizes.SequenceEqual(replica.Prizes)&&s.Rolls==replica.Rolls,"replay");
                }
                Assert(u==2&&s.Units<=2&&s.Rolls>=0&&s.Rolls<=2&&s.Counts.Sum()==19,"run");
                if(i==2)Assert(s.Units==2,"opted in");
                maxLast=Math.Max(maxLast,s.Kept.Count);maxUnits=Math.Max(maxUnits,s.Units);
                units[s.Units]++;
                builds.Add(string.Join(",",s.Kept.Select(c=>c.Key).OrderBy(x=>x)));
            }
        }
        Assert(autoUnits==0&&maxUnits==2&&maxLast==5,"caps");
        var missed=Library.All.Where(c=>c.Weight>0&&!chosen.ContainsKey(c.Key)).ToArray();
        Assert(missed.Length==0,"missing "+string.Join(" ",missed.Select(c=>c.Key)));
        Console.WriteLine($"PASS {loops} games {loops*4} seats {offers} choices, {rerolls} rerolls, {combos} combos, {expired} expiry checks");
        Console.WriteLine($"auto {autos} troops={autoUnits}, activeTroops={active}, maxTroops={maxUnits}, permanentCap={maxLast}, openingOrders={starts.Count} uniquePassiveSets={builds.Count}");
        Console.WriteLine("early "+string.Join(",",first.Skip(5).Take(4))+" late "+string.Join(",",last.Skip(14).Take(5)));
        Console.WriteLine("units taken 0/1/2 = "+string.Join(",",units.Take(3)));
        Console.WriteLine(string.Join(" ",chosen.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value)));
    }
}
