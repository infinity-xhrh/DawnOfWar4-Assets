namespace HuaCoop;

// Single-use slots are independent. The gate on each option is a native
// minimum veterancy check. No reward callback and no direct resource edits.
internal readonly record struct Tier(int Rank,int Added,int Req,int Power,int Seconds,string Mark,string ActionId,string ConditionId){
    internal string Tag=>"hua_bladeguard_"+Rank;
    internal string Key=>"upg_spm_"+Tag;
    internal string Title=>"剑卫老兵 · 扩编 "+Mark+"（+"+Added+"）";
    internal string Body=>$"小队达到 {Rank} 级后可购买一次。消耗 {Req} 军备、{Power} 电力，耗时 {Seconds} 秒，增加 {Added} 名剑卫老兵。各档独立，全部购入后满编 7 人。";
    internal static readonly Tier[] All={
        new(3,1,110,10,10,"I","d0e68b7a-d585-414a-8393-83bf241eab11","81883e23-b09d-4194-863c-11220f0d4b21"),
        new(5,1,130,15,12,"II","d0e68b7a-d585-414a-8393-83bf241eab12","81883e23-b09d-4194-863c-11220f0d4b22"),
        new(7,2,240,25,18,"III","d0e68b7a-d585-414a-8393-83bf241eab13","81883e23-b09d-4194-863c-11220f0d4b23")
    };
}
