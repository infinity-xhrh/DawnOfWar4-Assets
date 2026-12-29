using System;
using System.Collections.Generic;
namespace TrinityGuard;

// Numeric choices use the existing match seed and integer wave number only.
// No local clock, locale, operator id, iteration order or new network packet.
internal readonly struct Pressures {
    internal const int Screen=1, Rampart=2, Veil=4, Salvo=8, Lance=16, Reckoning=32, Wrath=64, Vendetta=128;
    internal readonly int Flags,Lane,Wave;
    internal Pressures(int seed,int wave){
        Wave=wave;
        uint Code(int k)=>Dice.Mix(unchecked((uint)seed^(uint)k*0x27d4eb2du));
        // Add either one or two to the previous index, so the next draw in
        // a family cannot equal the previous one.
        int Roll(int key,int size){
            int index=(int)(Code(key)%(uint)size);
            for(int i=2;i<=wave;i++)index=(index+1+(int)(Code(key+i*83)%(uint)(size-1)))%size;
            return index;
        }
        Lane=Roll(11,3);
        int defence=1<<Roll(23,3),attack=8<<Roll(41,3),blood=64<<Roll(71,2);
        Flags=wave is <2 or >20 ? 0: wave<8?((wave&1)==0?defence:attack):
              wave<16?defence|attack:defence|attack|blood;
    }
    internal int Active(int lane,int age,bool anchor,bool alive,bool hurt,bool half) {
        int bits=0;
        if(lane==Lane&&alive&&!anchor)bits|=Screen;
        if(age<16*16)bits|=Rampart;
        if(age>=35*16)bits|=Veil;
        if(age%(24*16)>=12*16&&age%(24*16)<20*16)bits|=Salvo;
        if(lane==Lane)bits|=Lance;
        if(age>=42*16)bits|=Reckoning;
        if(hurt)bits|=Wrath;
        if(half)bits|=Vendetta;
        return bits&Flags;
    }
    internal string[] Warnings(){
        var a=new List<string>(3);
        string lane=Lane==0?"左路":Lane==1?"中路":"右路";
        if((Flags&Screen)!=0)a.Add("虚空盾阵 · "+lane+"首队存活时，同路其余部队承伤 −20%");
        if((Flags&Rampart)!=0)a.Add("陶钢前锋 · 首批抵达后 16 秒内护甲 +1");
        if((Flags&Veil)!=0)a.Add("长夜降临 · 35 秒后承伤 −10%，尽早清场");
        if((Flags&Salvo)!=0)a.Add("齐射钟声 · 每 24 秒的第 12–20 秒射速 +50%、冷却速度 +30%");
        if((Flags&Lance)!=0)a.Add("裂甲长矛 · "+lane+"穿甲 +2，避开正面硬接");
        if((Flags&Reckoning)!=0)a.Add("末日清算 · 42 秒后伤害 +30%，别留下远程火力");
        if((Flags&Wrath)!=0)a.Add("焚血 · 半血及以下伤害 +40%、承伤 +30%，集中火力收尾");
        if((Flags&Vendetta)!=0)a.Add("复仇誓约 · 战损过半后，幸存者伤害 +20%、承伤 −10%");
        return a.ToArray();
    }
}

internal static class Creeds {
    internal static bool Special(string key)=>key.StartsWith("Spec",StringComparison.Ordinal);
    // Indices 0..5 are picked boons. 6 and 7 are the 4- and 8-card bonuses
    // paid in addition to the battle plan's original global reward.
    internal static int Mask(Seat seat,int group){
        int n=seat.Counts[group];
        int mask=(n>=4?64:0)|(n>=8?128:0);
        foreach(var c in seat.Kept)if(c.School==group&&Special(c.Key))mask|=1<<(c.Key[5]-'0');
        return mask;
    }
    internal static string[] Preview(Seat s)=>new Pressures(s.MatchSeed,s.Wave+1).Warnings();
}
