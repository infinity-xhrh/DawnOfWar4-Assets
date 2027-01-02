using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ChaosGuard {
internal sealed class Card {
    internal readonly string Key, Mode, Name, Effect, Story;
    internal readonly int School, Grade, First, Weight, Last;
    internal Card(string key,int school,string mode,int grade,int first,int weight,string name,string effect,string story,int last) {
        Key=key; School=school; Mode=mode; Grade=grade; First=first; Weight=weight;
        Name=name; Effect=effect; Story=story; Last=last;
    }
    internal bool Lasting=>Mode=="P"||Mode=="R";
    internal string Duration=>Mode switch {
        "P"=>"本局常驻","R"=>"立即及每次清波","W"=>"至下次清波","I"=>"立即生效","U"=>"限量征调","B"=>"本局常驻",_=>"每次清波"
    };
    internal string Info=>Name+"   "+Effect;
    internal static readonly string[] Factions={"壁垒","歼灭","铸造"};
    internal static readonly string[] Rarity={"精工","珍稀","圣物"};
    internal static Card Find(string name)=>Array.Find(Library.All,c=>c.Key==name)??throw new InvalidOperationException(name);
    internal static Card Path(int school,int tier)=>Find("Path"+school.ToString(CultureInfo.InvariantCulture)+tier.ToString(CultureInfo.InvariantCulture));
}

// All operations below use only integers and ordered arrays. No OS clock,
// locale-dependent comparisons, frame count, platform RNG or local user id.
internal struct Dice {
    private uint value;
    internal static uint Mix(uint v) {
        unchecked {v ^= v >> 16; v *= 0x7feb352du; v ^= v >> 15; v *= 0x846ca68bu; return v ^ (v>>16);}
    }
    internal Dice(uint seed){value=seed;}
    internal int Next(int stop){return (int)(Mix(unchecked(value+=0x9e3779b9u))%(uint)stop);}
}

internal sealed class Seat {
    internal readonly int Id;
    internal readonly int[] Counts=new int[3];
    internal readonly List<Card> Kept=new(), Prizes=new(), History=new();
    internal readonly string Deck;
    internal readonly int Early, Late;
    internal int Wave, Opened, Rolls=3, Units;
    internal Card[] Hand=Array.Empty<Card>();
    internal bool Rerolled;
    internal Card? Timed, Recent, Bonus;
    internal bool Pending=>Hand.Length==3;
    internal bool CanRoll=>Pending&&!Rerolled&&Rolls>0;
    internal int Limit=>Wave<6?2:Wave<11?3:Wave<15?4:5;
    internal uint Token {get;private set;}
    private uint seed, path;
    internal Seat(int id,int matchSeed,string deck) {
        Id=id; Deck=deck;
        seed=Dice.Mix(unchecked((uint)matchSeed+0x1b873593u*(uint)id));
        var d=new Dice(seed);
        Early=5+d.Next(4); Late=20+d.Next(5);
    }
    internal int NextRank(int school)=>Counts[school]<4?4:Counts[school]<8?8:0;
    internal bool Activates(Card c)=>Counts[c.School]+1==NextRank(c.School);
    internal void Open(int wave,int tick,Action<string>? fire) {
        if(wave!=Wave+1||Pending||wave>29) throw new InvalidOperationException("Out-of-order wave");
        if(Timed!=null){fire?.Invoke("End"+Timed.Key);Timed=null;}
        foreach(var c in Kept)if(c.Mode=="R")fire?.Invoke(c.Key);
        foreach(var c in Prizes)if(c.Mode=="A")fire?.Invoke(c.Key);
        Wave=wave;Opened=tick;Rerolled=false;Bonus=null;
        Hand=Draw(Array.Empty<Card>());
    }
    private int Weight(Card c) {
        int w=c.Weight;
        if(Wave>=12&&c.Grade==2)w*=2;
        if(Wave>=17&&c.Mode=="W")w*=2;
        if(Counts[c.School]>0&&Counts[c.School]<8)w+=3;
        if(Recent==c)w=Math.Max(1,w/4);
        return w;
    }
    private Card[] Draw(Card[] skip) {
        Token=Dice.Mix(unchecked(seed ^ (uint)Opened*0x9e3779b9u ^ (uint)Wave*0x85ebca6bu ^ path ^ (Rerolled?0x4cf5ad43u:0u)));
        var d=new Dice(Token);
        var pool=new List<Card>();
        foreach(var c in Library.All) {
            if(c.Weight<=0||Wave<c.First||Wave>c.Last||Array.IndexOf(skip,c)>=0)continue;
            if(c.Lasting&&(Kept.Count>=Limit||Kept.Contains(c)))continue;
            pool.Add(c);
        }
        var hand=new List<Card>(3);
        if(Wave==Early||Wave==Late) {
            int window=Wave==Early?0:3;
            int idx=d.Next(3);
            var unit=Card.Find("U"+Deck[window+idx]);
            if(Array.IndexOf(skip,unit)>=0)unit=Card.Find("U"+Deck[window+(idx+1+d.Next(2))%3]);
            hand.Add(unit);
        }
        while(hand.Count<3) {
            // Keep a lasting option when available. The first hand has all
            // three paths. Later hands still have at least two paths.
            var eligible=pool.Where(c=>hand.All(x=>x.School!=c.School)).ToList();
            if(eligible.Count==0)eligible=new List<Card>(pool);
            if(hand.All(c=>!c.Lasting)||Wave==1) {
                var permanent=eligible.FindAll(c=>c.Lasting);
                if(permanent.Count>0)eligible=permanent;
            }
            if(eligible.Count==0)throw new InvalidOperationException("Empty draw pool");
            int marker=d.Next(eligible.Sum(Weight));
            var pick=eligible.First(c=>(marker-=Weight(c))<0);
            hand.Add(pick);pool.Remove(pick);
        }
        for(int n=2;n>=1;n--){int i=d.Next(n+1);var a=hand[n];hand[n]=hand[i];hand[i]=a;}
        return hand.ToArray();
    }
    internal bool Roll() {
        if(!CanRoll)return false;
        Rerolled=true;Rolls--;Hand=Draw(Hand);
        return true;
    }
    internal int Automatic() {
        int chosen=-1, best=-1;
        for(int i=0;i<Hand.Length;i++) {
            var c=Hand[i];
            if(c.Mode=="U")continue;
            int score=(c.Lasting?36:0)+(Activates(c)?23:0)+(c.Mode=="W"?5:0)+c.Grade*8+Counts[c.School];
            if(score>best){chosen=i;best=score;}
        }
        return chosen;
    }
    internal int Choose(int index,Action<string>? fire) {
        if(!Pending||index<0||index>=Hand.Length)return 0;
        var c=Hand[index];
        Recent=c;
        History.Add(c);
        Hand=Array.Empty<Card>();
        if(c.Lasting)Kept.Add(c);
        if(c.Mode=="W")Timed=c;
        if(c.Mode=="U")Units++;
        fire?.Invoke(c.Key);
        int total=++Counts[c.School];
        if(total==4||total==8){
            Bonus=Card.Path(c.School,total);
            Prizes.Add(Bonus);
            fire?.Invoke(Bonus.Key);
        }
        int code=1+Array.IndexOf(Library.All,c)+(Rerolled?100:0);
        path=Dice.Mix(unchecked(path*71u+(uint)code));
        return code;
    }
    internal void Restore(int wave,int tick,int code) {
        Open(wave,tick,null);
        if(code==-1||code>100)if(!Roll())throw new InvalidOperationException("Invalid saved reroll");
        if(code>0){
            int result=Choose(Array.IndexOf(Hand,Library.All[code%100-1]),null);
            if(result!=code)throw new InvalidOperationException("Saved choices differ");
        }
    }
    // Slot is intentionally absent. Only the game's assigned operator can
    // make a choice for that slot. Wave and token reject duplicate input.
    internal string Request(int option)=>FormattableString.Invariant($"C30.{Wave}.{Token:x8}.{option}");
    internal bool Accepts(string command,out int choice) {
        choice=-1;
        if(!Pending)return false;
        for(int i=0;i<(CanRoll?4:3);i++)if(command==Request(i)){choice=i;return true;}
        return false;
    }
    internal string ListKeys()=>string.Join("/",Hand.Select(c=>c.Key));
}
}
