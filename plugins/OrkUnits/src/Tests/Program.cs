using CoopGateCompat;

int tests=0;
void Check(bool pass) { ++tests; if(!pass)throw new Exception("Failure "+tests); }
Check(Policy.Maps.Length==9 && Policy.Maps.Distinct().Count()==9);
foreach(string id in Policy.Maps)
{
    for(int n=-1;n<=128;n++)
    {
        Check(Policy.Allowed(id,id,n,true)==(n==9||n==10||n==11));
        Check(Policy.Allowed(id,id,n,false)==(n==9||n==10||n==11));
        Check(!Policy.Allowed(id,id+"x",n,true));
        Check(!Policy.Allowed(id+"x",id,n,true));
        Check(!Policy.Allowed("Other","Other",n,true));
        Check(!Policy.Allowed(id,null,n,true));
        Check(!Policy.Allowed(null,id,n,false));
    }
    Check(!Policy.Allowed(id,id,int.MinValue|10,true));
    Check(!Policy.Allowed(id,id.ToUpperInvariant(),10,true));
}
Check(Policy.Allowed("Stock","Stock",9,false));
Check(!Policy.Allowed("Stock","Stock",10,false));
Check(!Policy.Allowed("Highlands_PrismSite_WaveDefense_01","Stock",9,false));
Check(!Policy.Allowed("OtherOath","Stock",9,false));
Check(!Policy.Allowed("Stock","CoopPlateau",9,false));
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