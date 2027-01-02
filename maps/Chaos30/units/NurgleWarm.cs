using UnityEngine;
namespace NurgleReserve;

// Fit a bounded set of large actors while their entry lanes are empty.
// The native entity, stats and movement never wait for this pool. Meshes,
// textures, materials and animation clips are shared with normal actors.
internal static class ReadyBodies {
    private sealed class Spare {
        internal Materials Art;
        internal string Key;
        internal Body Body;
    }
    // Maximum simultaneous spawns measured from the local wave table.
    // The Beast of Nurgle has three looks. Fill round-robin, taking
    // the member's exact look first. Selection changes only local visuals.
    private static readonly (string key,int max)[] limits={("kugath",1),("grinder",8),("beast",9)};
    private static readonly List<Spare> ready=new(18);
    private static readonly HashSet<string> disabled=new();
    private static Spare current;
    private static int cursor;
    private static bool usedBoss;
    private static int Count(string name){
        int count=0;
        foreach(var b in ready)if(b.Key==name)count++;
        return count;
    }
    private static int Look(Materials art){
        int best=0,balance=int.MaxValue;
        for(int i=0;i<art.Anim.Rig.Looks;i++){
            int n=0;
            foreach(var b in ready)if(b.Art==art&&b.Body.Look==i)n++;
            if(n<balance){balance=n;best=i;}
        }
        return best;
    }
    internal static bool CanTake(string name){
        if(!Plugin.C30)return false;
        foreach(var s in ready)if(s.Key==name&&s.Body.Root!=null)return true;
        return false;
    }
    internal static Body Take(Materials art,int look,int seed,Renderer driver){
        if(!Plugin.C30)return null;
        for(int i=ready.Count-1;i>=0;i--)if(ready[i].Body.Root==null)ready.RemoveAt(i);
        int use=-1;
        for(int i=ready.Count-1;i>=0;i--){
            var s=ready[i];
            if(s.Art!=art)continue;
            if(use<0||s.Body.Look==look){use=i;if(s.Body.Look==look)break;}
        }
        if(use<0)return null;
        var item=ready[use];ready.RemoveAt(use);
        if(item.Key=="kugath")usedBoss=true;
        try{
            item.Body.Bind(driver,seed);
            return item.Body;
        }catch(Exception e){
            item.Body.Dispose();
            Fail(item.Key,e);
            return null;
        }
    }
    private static void Fail(string key,Exception e){
        if(disabled.Add(key))Msg.LogWarning("C30 standby rig unavailable "+key+" "+e.Message);
        Invalidate(key);
    }
    internal static void Invalidate(string key){
        if(current?.Key==key){current.Body.Dispose();current=null;}
        for(int i=ready.Count-1;i>=0;i--)if(ready[i].Key==key){
            ready[i].Body.Dispose();ready.RemoveAt(i);
        }
    }
    internal static void Clear(){
        current?.Body.Dispose();current=null;
        foreach(var spare in ready)spare.Body.Dispose();
        ready.Clear();disabled.Clear();cursor=0;usedBoss=false;
    }
    // One skeleton step, in an otherwise idle upload frame only.
    internal static bool Step(){
        if(!Plugin.C30)return false;
        string name=current?.Key;
        try{
            if(current!=null){
                if(current.Body.Root==null||Theatre.Get(name)!=current.Art){
                    current.Body.Dispose();current=null;return true;
                }
                if(current.Body.Fit()){ready.Add(current);current=null;}
                return true;
            }
            for(int i=0;i<limits.Length;i++){
                int at=(cursor+i)%limits.Length;
                var limit=limits[at];name=limit.key;
                if(disabled.Contains(name)||name=="kugath"&&usedBoss||Count(name)>=limit.max)continue;
                var art=Theatre.Get(name);
                if(art==null)continue;
                cursor=(at+1)%limits.Length;
                current=new Spare{Key=name,Art=art,Body=new Body(art,Look(art),0,null)};
                return true;
            }
        }catch(Exception e){Fail(name,e);}
        return false;
    }
}
