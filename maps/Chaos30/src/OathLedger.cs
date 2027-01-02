using System;
using System.Collections.Generic;
using System.Linq;
namespace ChaosGuard;

// Render-only snapshot. The card accepted on the simulation thread is the only
// source of a status. There is no inference from offer contents or local clicks.
internal sealed class OathLedger {
    internal readonly int Id,Round,Tone;
    internal readonly Entry[] Rows;
    internal readonly string Header,Expiry,Note;
    internal readonly struct Entry {
        internal readonly Card Card;
        internal readonly string Tag,Text;
        internal Entry(Card card,string tag,string text){Card=card;Tag=tag;Text=text;}
    }
    internal OathLedger(Seat s) {
        Id=s.Id;Round=s.Wave;
        var rows=new List<Entry>(12);
        void Add(Card c,string tag,string effect)=>rows.Add(new Entry(c,tag,effect));
        if(s.Timed!=null)Add(s.Timed,"限时",s.Timed.Effect);
        foreach(var c in s.Kept)if(c.Mode=="P")Add(c,"常驻",c.Effect);
        foreach(var c in s.Prizes)if(c.Mode=="B")Add(c,"誓约",c.Effect);
        foreach(var c in s.Kept)if(c.Mode=="R")Add(c,"清波",c.Effect);
        foreach(var c in s.Prizes)if(c.Mode=="A")Add(c,"清波",c.Effect.Replace("每次清波",""));
        Rows=rows.ToArray();
        Tone=s.Timed!=null?2:Rows.Length>0?1:0;
        Header="战地誓约  ·  "+"ABCD"[Id-1]+" 号位";
        Expiry=s.Timed!=null?(Round==29?"限时效果持续至终战结束":"限时效果在第 "+(Round+1)+" 波清场时失效"):"常驻加成与已达成的誓约持续至本局结束";
        Note=Rows.Length==0?"暂无持续增益。已结算的物资和治疗不在此处显示。":
             Rows.Any(r=>r.Tag=="清波")?"「清波」在每次守住一波后结算，资源归指挥官。":"以下是你选取的誓约效果，不含装备和科技。";
    }
    internal int Height=>123+Math.Max(1,Rows.Length)*35;
}
