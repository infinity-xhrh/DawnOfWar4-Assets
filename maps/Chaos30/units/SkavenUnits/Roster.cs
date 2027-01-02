namespace SkavenUnits;

// Fixed order for all seats. The native combat, movement, targeting and upkeep systems
// own the simulation. No time, model or local-player data is involved in this table.
internal enum Kind { Verminking, Warlord, Ogres, Cannons, Projectors, GunTeams, Spears, Pusbags }
internal enum Body { LightInfantry, Infantry, HeavyInfantry, Monster }
internal sealed record Definition(Kind Kind,string Id,string Title,string Role,string Description,
    string Hand,string Gun,Body Body,int Members,int Health,int Armor,int Pop,float Radius,float Speed,
    int Melee,int MeleeAP,int Range=0,int Ranged=0,int RangedAP=0)
{
    internal int Index=>(int)Kind;
    internal readonly string Unit="unit_skv_"+Id+"_default";
    internal readonly string Model="md_skv_"+Id;
    internal readonly string Close="wpn_skv_"+Id+"_melee";
    internal readonly string Far="wpn_skv_"+Id+"_ranged";
    internal readonly string Face="SkavenUnits_"+Id;
    internal bool Shoots=>Range>0;
    internal bool Flame=>Kind==Kind.Projectors;
    internal int Total=>Members*Health;
    internal float ArtScale=>Kind switch{
        Kind.Verminking=>1.38f,Kind.Warlord=>1.54f,Kind.Ogres=>1.61f,Kind.Cannons or Kind.Projectors=>1.58f,
        Kind.GunTeams=>1.39f,Kind.Spears=>1.43f,_=>1.33f
    };
    internal int Rating=>Kind switch { Kind.Verminking=>18, Kind.Warlord=>9, Kind.Ogres=>12,
        Kind.Cannons or Kind.Projectors=>13, Kind.GunTeams=>7, Kind.Spears=>4, _=>3 };
    internal float Reach=>Kind switch {Kind.Verminking=>6.6f, Kind.Ogres or Kind.Cannons or Kind.Projectors=>5.5f, Kind.Spears=>5.25f,_=>4f};
}
internal static class Roster
{
    internal const int Count=8;
    internal const int ConeDegrees=28;
    internal static readonly Definition[] All={
        new(Kind.Verminking,"skreech","斯奎奇鼠王","巨兽 · 重甲猎手",
            "独自作战的巨兽。挥舞双刃长戟和钩镰，适合对付重甲步兵、载具和巨兽。",
            "厄运长戟与瘟疫钩镰",null,Body.Monster,1,2800,7,14,1.74f,5.25f,5650,9),
        new(Kind.Warlord,"warlord","斯卡文军阀","重装步兵 · 剑盾近战",
            "披甲军阀持剑盾独立作战。护甲较厚，适合在前线牵制敌人。",
            "军阀锯刃剑",null,Body.HeavyInfantry,1,1180,6,6,.88f,5.35f,2380,5),
        new(Kind.Ogres,"rat_ogres","鼠巨魔","巨兽 · 近战突击",
            "三头鼠巨魔结队冲锋，利爪适合撕开步兵阵线和轻型载具。",
            "变异利爪",null,Body.Monster,3,660,3,10,1.28f,6.2f,1360,5),
        new(Kind.Cannons,"stormfiend_ratling","暴风鼠魔（鼠特林）","巨兽 · 持续火力",
            "三组旋转炮管提供中远程穿甲火力。停步时开火，近身后改用重拳。",
            "装甲重拳","鼠特林机炮",Body.Monster,1,1720,6,10,1.43f,4.15f,1520,5,47,4050,6),
        new(Kind.Projectors,"stormfiend_warpfire","暴风鼠魔（次元火焰喷射装置）","巨兽 · 近程范围火力",
            "停步后向正面喷射次元火焰，灼烧 28 度扇区内的敌军。适合对付密集步兵。",
            "喷射臂重击","次元火焰喷射装置",Body.Monster,1,1760,6,10,1.43f,4.35f,1580,5,21,880,4),
        new(Kind.GunTeams,"ratling_guns","鼠特林","武器小队 · 远程压制",
            "两组双人枪组，每组共用一挺鼠特林和一份生命值。需要停步射击，近战脆弱。",
            "枪托","鼠特林转管枪",Body.Infantry,2,285,2,6,.99f,4.25f,230,1,51,1340,4),
        new(Kind.Spears,"clanrat_spears","长矛氏族鼠","步兵 · 长矛拦截",
            "十名无盾长矛兵。攻击距离长于一般近战步兵，对巨兽和轻型载具更有效。",
            "氏族长矛",null,Body.Infantry,10,95,1,5,.63f,5.6f,181,3),
        new(Kind.Pusbags,"pusbags","烂命鼠","轻步兵 · 近战缠斗",
            "十二名手持短棍的轻步兵。移动迅速，依靠数量缠住敌军，难以击穿重甲。",
            "尖刺短棍",null,Body.LightInfantry,12,61,0,4,.56f,5.95f,129,1)
    };
    internal static Definition ByModel(string id){
        if(id!=null&&id.StartsWith("md_skv_",StringComparison.Ordinal))foreach(var d in All)if(d.Model==id)return d;
        return null;
    }
    internal static Definition ByUnit(string id){
        if(id!=null&&id.StartsWith("unit_skv_",StringComparison.Ordinal))foreach(var d in All)if(d.Unit==id)return d;
        return null;
    }
    internal static void Check(){
        if(All.Length!=Count)throw new InvalidDataException("Roster count");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<All.Length;i++){
            var d=All[i];
            if(d.Index!=i||!ids.Add(d.Id)||d.Members is <1 or >16||d.Health<1||d.Melee<=0||d.Pop<=0||
               d.Shoots!=(d.Gun!=null)||d.Shoots!=(d.Ranged>0)||d.Range<0||d.Armor<0)
                throw new InvalidDataException("Invalid rule "+i);
        }
    }
}
