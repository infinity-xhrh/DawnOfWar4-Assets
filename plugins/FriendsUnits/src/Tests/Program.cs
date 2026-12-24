using CoopGateCompat;

int tests=0;
void Check(bool pass) { ++tests; if(!pass)throw new Exception("Failure "+tests); }
string[] custom={
    "Highlands_PrismSite_Custom_Oath20",
    "Highlands_PrismSite_Custom_PrimarchTrial",
    "Highlands_PrismSite_Custom_Trinity",
    "Highlands_Scrapyard_Custom_FactoryMid_4P",
    "Highlands_Scrapyard_Custom_FactoryMid_6P",
    "Highlands_Scrapyard_Custom_FactoryMid_8P",
    "HiveCity_Manufactorum_Custom_MidRich_4P",
    "HiveCity_Manufactorum_Custom_MidRich_6P",
    "HiveCity_Manufactorum_Custom_SinglePass_6P",
    "HiveCity_Manufactorum_Custom_SinglePass_8P",
    "HiveCity_Manufactorum_Custom_Labyrinth_8P"
};
string[] stock={
    "DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",
    "Highlands_PrismSite_WaveDefense_01"
};
Check(custom.Length==11 && custom.Distinct().Count()==11);
foreach(string id in custom.Concat(stock).Append("New_Map"))
{
    for(int n=-1;n<=128;n++)
    {
        Check(!Policy.Allowed(id,id,n,true));
        Check(Policy.Allowed(id,id,n,false)==(n==9));
        Check(Policy.Allowed(id,id,n,true,id)==(n==9||n==10||n==11));
        Check(Policy.Allowed(id,id,n,false,id)==(n==9||n==10||n==11));
        Check(!Policy.Allowed(id,id,n,true,id+"x"));
        Check(!Policy.Allowed(id,id+"x",n,true,id));
        Check(!Policy.Allowed(id+"x",id,n,true,id));
        for(int flags=0;flags<16;flags++)
            Check(Policy.Lobby(id,n,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0)==
                ((flags&7)==5 && n is 10 or 11));
        Check(!Policy.Allowed(id,id+"x",n,true));
        Check(!Policy.Allowed(id+"x",id,n,true));
        Check(!Policy.Allowed("Other","Other",n,true));
        Check(!Policy.Allowed(id,null,n,true));
        Check(!Policy.Allowed(null,id,n,false));
        Check(!Policy.Allowed(id,id+"x",n,false));
    }
    Check(!Policy.Allowed(id,id,int.MinValue|10,true));
    Check(!Policy.Allowed(id,id.ToUpperInvariant(),10,true));
}
Check(Policy.Allowed("Stock","Stock",9,false));
Check(!Policy.Allowed("Stock","Stock",10,false));
Check(!Policy.Allowed("Highlands_PrismSite_WaveDefense_01","Stock",9,false));
// A custom map that was installed after the old fixed list worked in solo but
// was refused in multiplayer. Both 20-wave custom maps are now ordinary
// skirmish maps, in solo and in a non-ranked hosted lobby.
foreach(string id in custom){
    Check(Policy.Allowed(id,id,9,false));
    Check(Policy.Lobby(id,11,true,false,true));
    Check(Policy.Allowed(id,id,10,true,id));
    Check(!Policy.Allowed(id,id,10,true,id+"x"));
}
foreach(var id in new[]{null,"","  "}){
    Check(!Policy.Lobby(id,11,true,false,true));
    Check(!Policy.Allowed(id,id,10,true,id));
}
var p=new Pair();
string calls="";
Action start=()=>calls+="U+M+",cart=()=>calls+="M-",mork=()=>calls+="U-";
p.Begin(false,start,cart,mork);Check(!p.Active && calls=="");
p.Begin(true,start,cart,mork);Check(p.Active && calls=="U+M+");
p.Begin(true,start,cart,mork);Check(p.Active && calls=="U+M+M-U-U+M+");
p.Begin(false,start,cart,mork);Check(!p.Active && calls=="U+M+M-U-U+M+M-U-");
p.Stop(cart,mork);Check(calls=="U+M+M-U-U+M+M-U-");
calls="";
try{p.Begin(true,()=>{calls+="U+";throw new IOException();},cart,mork);Check(false);}catch(IOException){}
Check(!p.Active && calls=="U+M-U-");
try{p.Begin(true,start,cart,mork);Check(false);}catch(InvalidOperationException){}
Check(!p.Active && calls=="U+M-U-");
p=new Pair();calls="";
p.Begin(true,start,cart,mork);
try{p.Stop(()=>throw new IOException(),mork);Check(false);}catch(IOException){}
Check(!p.Active && calls=="U+M+U-");
Console.WriteLine("PASS policy + lifecycle: "+tests);
SurfaceTests.CheckBoth();
BattleTests.Run();
