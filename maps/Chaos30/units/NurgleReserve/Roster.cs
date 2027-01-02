namespace NurgleReserve;

// The only balance source. Changes to presentation, extraction, locale, or asset loading
// cannot alter registration order or the combat values passed to the native simulation.
public sealed record Profile(
    string Key,string Name,string Role,string Weapon,int Count,int Health,int Armor,int Population,
    float Speed,float Spacing,int Rating,int MeleeDps,int MeleePen,float Reach,
    string RangedWeapon="",int Range=0,int Impact=0,int Blast=0,float Radius=0,int Penetration=0,float Period=0)
{
    public string UnitId {get;}="unit_nrv_"+Key;
    public string MemberId {get;}=(Count>1?"md_nrv_":"veh_nrv_")+Key;
    public string MeleeId=>"wpn_nrv_"+Key+"_melee";
    public string RangedId=>"wpn_nrv_"+Key+"_ranged";
    public string ProjectileId=>"proj_nrv_"+Key;
    public bool Infantry=>Count>1;
    public bool Ranged=>Range>0;
    public int TotalHealth=>Count*Health;
    public string Description=>$"{Role}，{Count} 个兵模，总生命 {TotalHealth}，护甲 {Armor}，人口 {Population}。{Weapon}每个兵模基础近战伤害每秒 {MeleeDps}，穿甲 {MeleePen}。"
        +(Ranged?$"{RangedWeapon}射程 {Range}，直击 {Impact}，爆炸 {Blast}，半径 {Radius:0.#}，穿甲 {Penetration}。":"");
}

public static class Roster
{
    public const string Version="0.3.1";
    public static IReadOnlyList<Profile> Units { get; }=Array.AsReadOnly(new Profile[]{
        new("kugath","库噶斯·瘟父","乘轿大魔 · 远程压制","瘟父重击",1,11800,8,20,3.6f,3.9f,40,124,7,8.4f,"瘟疫投掷",65,310,85,5.2f,6,5.7f),
        new("nurglings","纳垢灵","群体恶魔 · 近身缠斗","撕咬",3,260,1,3,5.6f,1.05f,4,9,1,4.5f),
        new("plaguebearers","纳垢携疫者","恶魔步兵 · 近战","瘟疫剑",6,225,3,6,3.8f,.85f,8,14,3,5.5f),
        new("beast","纳垢兽","大型恶魔 · 快速突击","触须扑击",1,3300,4,8,5.4f,2.05f,15,77,4,6.5f),
        new("grinder","纳垢磨魂者","恶魔战械 · 远近两用","磨魂巨钳",1,5800,7,13,4.6f,2.85f,26,104,8,7.2f,"腐蚀炮",54,335,45,3.3f,9,4.1f),
        new("chosen","纳垢神选者","斧盾重步兵 · 近战","腐蚀战斧",4,455,6,8,4.1f,.96f,13,25,5,5.7f)
    });
    public static Profile Find(string id){
        if(id==null)return null;
        for(int i=0;i<Units.Count;i++){
            var p=Units[i];
            if(id==p.Key||id==p.UnitId||id==p.MemberId)return p;
        }
        return null;
    }
    internal static void Validate(){
        var ids=new HashSet<string>(StringComparer.Ordinal);
        if(Units.Count!=6||AssetIndex.Files.Length!=Units.Count)throw new InvalidDataException("Roster count");
        for(int i=0;i<Units.Count;i++){
            var p=Units[i];
            if(p.Key!=AssetIndex.Files[i].Key||p.Health<=0||p.Count<1||p.Population<=0||p.MeleeDps<=0||p.Speed<=0||
               (p.Ranged&&(p.Impact<=0||p.Penetration<1||p.Period<=0||p.Radius<=0))||
               !ids.Add(p.Key)||!ids.Add(p.MemberId)||!ids.Add(p.UnitId)||!ids.Add(p.MeleeId)||
               (p.Ranged&&(!ids.Add(p.RangedId)||!ids.Add(p.ProjectileId))))throw new InvalidDataException(p.Key);
        }
    }
}
