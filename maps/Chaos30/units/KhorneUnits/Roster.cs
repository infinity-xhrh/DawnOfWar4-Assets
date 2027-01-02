namespace KhorneUnits;
internal sealed record Kind(int Index,string Art,string Key,string Name,string Role,string WeaponName,
    int Members,int Health,int Armour,int Dps,int Penetration,float Speed,float Height,float Scale,
    float VsHeavy,float VsVehicles,float VsBuildings)
{
    internal bool Giant=>Index==0;
    internal string Body{get;}="md_"+Key[5..^8];
    internal string Weapon{get;}="wpn_"+Key[5..^8]+"_melee";
    internal string Portrait{get;}="KU_"+Art+"_Card";
    internal int Total=>Health*Members;
    internal string Text=>$"{Role}。"+(Giant?"双斧近战，地面行走。":$"{Members} 人一队，每人 {Health} 生命。")+
        $"总生命 {Total}，护甲 {Armour}，近战穿甲 {Penetration}。";
}
internal static class Roster
{
    internal static readonly Kind[] All={
        new(0,"Skarbrand",Plugin.Skarbrand,"『流放者』斯卡布兰德","大型恶魔","斯卡布兰德双斧",
            1,10800,6,212,9,3.75f,10.6f,2.12f,1,.92f,.78f),
        new(1,"Chosen",Plugin.Chosen,"恐虐神选者","重甲近战步兵","神选战斧",
            5,390,5,24,5,3.75f,3.8f,1.27f,.91f,.30f,.45f),
        new(2,"Bloodletters",Plugin.Bloodletters,"恐虐放血鬼","恶魔近战步兵","狱火魔剑",
            8,175,2,16,6,4.85f,3.7f,1.16f,1,.21f,.34f)
    };
    internal static Kind ByBody(string id)=>id switch{
        "md_neutral_skarbrand"=>All[0],"md_neutral_khorne_chosen"=>All[1],"md_neutral_bloodletters"=>All[2],_=>null};
    internal static Kind ByKey(string key)=>key switch{
        Plugin.Skarbrand=>All[0],Plugin.Chosen=>All[1],Plugin.Bloodletters=>All[2],_=>null};
}
