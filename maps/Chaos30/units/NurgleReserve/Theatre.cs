using System.Collections.Concurrent;
using Assets.Code.Gameplay;
using Assets.Code.Gameplay.Vehicles;
namespace NurgleReserve;

internal static partial class Theatre {
    sealed class Job:IDisposable {
        internal AssetReader Read;
        internal bool Wanted,Failed,Retried,Hint;
        internal Materials Art=new();
        internal void Close(){Read?.Cancel();Read=null;Art.Dispose();}
        public void Dispose()=>Close();
    }
    static readonly Job[] jobs=AssetIndex.Files.Select(_=>new Job()).ToArray();
    static readonly ConcurrentQueue<(int epoch,IntPtr id,SourceView src)> events=new();
    static readonly HashSet<IntPtr> live=new();
    static readonly ConcurrentQueue<(int epoch,int owner,int member)> losses=new();
    static readonly List<Actor> deaths=new();
    // The native combat director switches a living member between movement, hit and
    // paired-combat puppets. Retain a disabled, already fitted body during the handoff.
    static readonly List<(Actor actor,int expires)> parked=new();
    static void Drop(int i){parked[i].actor.Dispose();parked.RemoveAt(i);}
    static void Expire(){
        for(int i=parked.Count-1;i>=0;i--)
            if(parked[i].expires<=lastFrame||parked[i].actor.Body.Root==null)Drop(i);
    }
    internal static void Lost(int owner,int member){
        if(!Active||losses.Count>=512)return;
        losses.Enqueue((Epoch,owner,member));
    }
    static void Fatalities(){
        for(int i=0;i<96&&losses.TryDequeue(out var hit);i++){
            if(hit.epoch!=Epoch)continue;
            foreach(var a in actors.Values)if(a.Source.Owner==hit.owner&&(hit.member<0||a.Source.Member==hit.member))a.Fall();
            for(int j=parked.Count-1;j>=0;j--){
                var src=parked[j].actor.Source;
                if(src.Owner==hit.owner&&(hit.member<0||src.Member==hit.member))Drop(j);
            }
            for(int j=pending.Count-1;j>=0;j--)if(pending[j].Owner==hit.owner&&(hit.member<0||pending[j].Member==hit.member))pending.RemoveAt(j);
        }
    }
    // During a long native paired kill a new sync puppet can be assigned to an
    // eliminated squad. Keep only a renderer mask for it, never a second live rig.
    sealed record Hidden(SourceView Source,Transform Root,NativeMask Mask);
    static readonly Dictionary<IntPtr,Hidden> finished=new();
    static readonly List<IntPtr> unhide=new();
    static void Restore(IntPtr id){
        if(finished.Remove(id,out var h))h.Mask.Restore();
    }
    static bool Suppress(SourceView src,Transform root){
        if(root==null||Get(src.Key)==null||!src.Eliminated())return false;
        if(finished.Count>=128)return true;
        var mask=new NativeMask();
        try{
            mask.Apply(root,src.Key);
            finished.Add(src.Pointer,new(src,root,mask));
        }catch{mask.Restore();throw;}
        return true;
    }
    static void CheckHidden(){
        if(finished.Count==0)return;
        unhide.Clear();
        foreach(var item in finished){
            var h=item.Value;
            try{
                if(h.Root!=null&&h.Source.Valid()&&h.Source.Root()==h.Root){
                    if((lastFrame+(h.Source.Member&15))%12!=0)continue;
                    if(h.Source.Eliminated()){h.Mask.Apply(h.Root,h.Source.Key);continue;}
                    // A revived member can be fitted again, but a pooled or removed one cannot.
                    if(Battle.UnitSystem.TryGetUnit(h.Source.Owner,out KingArt.BattleLib.Entities.Unit u)&&
                        u.Identifier==Roster.Find(h.Source.Key).UnitId)Enqueue(h.Source);
                }
            }catch(Exception e){Warn(e);}
            unhide.Add(item.Key);
        }
        foreach(var id in unhide)Restore(id);
        unhide.Clear();
    }
    static readonly object sync=new();
    static readonly Dictionary<IntPtr,Actor> actors=new();
    static readonly List<SourceView> pending=new();
    static readonly List<IntPtr> stale=new();
    static readonly Queue<Actor> fitting=new();
    static int lastFrame=-1,cursor,errors,epoch;
    static bool turn,prefetching;
    internal static int Epoch=>Volatile.Read(ref epoch);
    internal static Profile Ours(string id){
        if(id==null||(!id.StartsWith("md_nrv_",StringComparison.Ordinal)&&!id.StartsWith("veh_nrv_",StringComparison.Ordinal)))return null;
        return Roster.Find(id);
    }
    static int Index(string key){
        for(int i=0;i<jobs.Length;i++)if(AssetIndex.Files[i].Key==key)return i;
        throw new ArgumentException(key);
    }
    internal static void Request(string key,bool hint=false){
        if(Active){var job=jobs[Index(key)];job.Wanted=true;if(hint)job.Hint=true;Media.Want(key);}
    }
    internal static Materials Get(string key){
        if(!Active)return null;
        var j=jobs[Index(key)];return j.Art.Ready?j.Art:null;
    }
    internal static bool ReleasePoint(string key,int owner,int member,out Vector3 point,out int layer){
        point=default;layer=0;
        foreach(var a in actors.Values){
            var who=a.Source;
            if(who.Key!=key||!(who.Owner==owner||who.Member==owner||who.Member==member||who.Owner==member))continue;
            if(!a.Ready||a.Falling||!a.Valid()||!a.Body.Root.gameObject.activeInHierarchy||!who.Visible())continue;
            point=a.Body.Release(key=="kugath");layer=a.Body.Root.gameObject.layer;return true;
        }
        return false;
    }
    internal static void Enqueue(SourceView v){
        lock(sync){
            if(v.Epoch!=Epoch||!Active||events.Count>=512)return;
            live.Add(v.Pointer);events.Enqueue((v.Epoch,v.Pointer,v));
        }
    }
    internal static void Reset(IntPtr id){
        lock(sync){if(live.Remove(id))events.Enqueue((Epoch,id,null));}
    }
    static void Release(IntPtr key,bool handoff=false){
        if(!actors.Remove(key,out var a))return;
        if(a.Falling&&deaths.Count<40&&a.Body.Root!=null){a.Unmask();deaths.Add(a);}
        else if(handoff&&!a.Falling&&a.Ready&&a.Source.Epoch==Epoch&&a.Body.Root!=null&&parked.Count<32){
            a.Park();parked.Add((a,lastFrame+24));
        }else a.Dispose();
    }
    static bool Handoff(SourceView src,Transform root){
        IntPtr other=IntPtr.Zero;
        foreach(var pair in actors)if(pair.Value.Source.Matches(src)){other=pair.Key;break;}
        if(other!=IntPtr.Zero)Release(other,true);
        for(int j=parked.Count-1;j>=0;j--){
            var body=parked[j].actor;
            if(!body.Source.Matches(src))continue;
            if(!body.Rebind(src,root)){Drop(j);continue;}
            parked.RemoveAt(j);actors.Add(src.Pointer,body);
            return true;
        }
        return false;
    }
    static void Warn(Exception e){if(errors++<6)Msg.LogWarning("Native appearance retained. "+e);}
    static void Changes(){
        for(int i=0;i<64&&events.TryDequeue(out var evt);i++){
            if(evt.epoch!=Epoch)continue;
            ObserveCarrier(evt.id,evt.src);
            Restore(evt.id);Release(evt.id,true);
            for(int j=pending.Count-1;j>=0;j--)if(pending[j].Pointer==evt.id)pending.RemoveAt(j);
            if(evt.src==null)continue;
            try{
                if(!evt.src.Valid()||evt.src.Dying)continue;
                if(Plugin.C30&&SharedChassis(evt.src,evt.src.Root()))continue;
                Request(evt.src.Key);
                if(parked.Count>0||actors.Count>0){
                    var root=evt.src.Root();
                    if(root!=null&&(Suppress(evt.src,root)||Handoff(evt.src,root)))continue;
                }
                pending.Add(evt.src);
            }catch(Exception e){Warn(e);}
        }
    }
    static void Fail(Job job,string key,Exception ex,bool quality=false){
        ReadyBodies.Invalidate(key);
        bool retry=quality&&!job.Retried;
        stale.Clear();
        foreach(var pair in actors)if(pair.Value.Source.Key==key){
            if(retry)pending.Add(pair.Value.Source);
            stale.Add(pair.Key);
        }
        foreach(var id in stale)Release(id);
        unhide.Clear();foreach(var item in finished)if(item.Value.Source.Key==key)unhide.Add(item.Key);
        foreach(var id in unhide)Restore(id);unhide.Clear();
        for(int j=parked.Count-1;j>=0;j--)if(parked[j].actor.Source.Key==key)Drop(j);
        for(int j=deaths.Count-1;j>=0;j--)if(deaths[j].Source.Key==key){deaths[j].Dispose();deaths.RemoveAt(j);}
        job.Close();job.Failed=!retry;job.Retried=true;
        if(retry){job.Art=new();job.Wanted=true;}
        else{pending.RemoveAll(p=>p.Key==key);Warn(ex);}
    }
    static bool Upload(){
        int reading=0;
        foreach(var job in jobs)if(job.Read!=null)reading++;
        bool first=!Media.Idle&&lastFrame%3==0;
        if(first&&Media.Step(reading))return true;
        if(Media.Reading)reading++;
        for(int n=0;n<jobs.Length;n++){
            int i=(cursor+n)%jobs.Length;var j=jobs[i];
            if(!j.Wanted||j.Failed||j.Art.Ready)continue;
            try{
                if(j.Read==null){
                    if(reading>=2)continue;
                    j.Read=new AssetReader(AssetIndex.Files[i],Folder);
                    cursor=(i+1)%jobs.Length;
                    return true;
                }
                if(!j.Read.Take(out var item))continue;
                cursor=(i+1)%jobs.Length;
                j.Art.Accept(item);
                if(j.Art.Ready){j.Read.Cancel();j.Read=null;Portrait.Loaded(AssetIndex.Files[i].Key);}
                return true;
            }catch(Exception e){Fail(j,AssetIndex.Files[i].Key,e);return true;}
        }
        return !first&&!Media.Idle&&Media.Step(reading-(Media.Reading?1:0));
    }
    static bool Assemble(){
        while(fitting.TryDequeue(out var a)){
            IntPtr id=a.Source.Pointer;
            if(!actors.TryGetValue(id,out var known)||known!=a)continue;
            try{
                if(!a.Valid()||a.Source.Dying){Release(id);continue;}
                if(!a.Fit())fitting.Enqueue(a);
                return true;
            }catch(Exception e){Release(id);Warn(e);return true;}
        }
        for(int i=0;i<pending.Count;){
            var src=pending[i];var j=jobs[Index(src.Key)];
            if(DisplayedThisFrame(src.Key)){i++;continue;}
            if(j.Failed){pending.RemoveAt(i);continue;}
            if(!j.Art.Ready){i++;continue;}
            Transform root;
            try{
                if(!src.Valid()||src.Dying){pending.RemoveAt(i);continue;}
                root=src.Root();
                if(root==null){
                    if(++src.Tries<48)i++;
                    else pending.RemoveAt(i);
                    continue;
                }
            }catch(Exception e){pending.RemoveAt(i);Warn(e);continue;}
            pending.RemoveAt(i);
            try{
                if(SharedChassis(src,root)||Suppress(src,root)||Handoff(src,root))continue;
                IntPtr other=IntPtr.Zero;
                foreach(var pair in actors)if(pair.Value.Root==root){other=pair.Key;break;}
                if(other!=IntPtr.Zero)Release(other);
                var instance=new Actor(src,j.Art,root);
                actors.Add(src.Pointer,instance);if(!instance.Ready)fitting.Enqueue(instance);
            }catch(Exception e){Warn(e);}
            return true;
        }
        return false;
    }
    // One budget for the entire army. No second heavy operation from the other Interpolate hook.
    internal static void Pump(){
        if(!Active||lastFrame==Time.frameCount)return;
        lastFrame=Time.frameCount;
        Expire();Fatalities();Changes();CheckHidden();RecoverCarriers();DressReady();Portrait.Pump();Voices.Pump();
        for(int i=0;i<jobs.Length;i++){
            var j=jobs[i];
            if(j.Hint){j.Hint=false;prefetching=true;NativeClips.Add(Roster.Units[i]);}
            if(j.Art.Ready&&((lastFrame+i)%17==0)&&j.Art.Lost)
                Fail(j,AssetIndex.Files[i].Key,new InvalidOperationException("Quality reload"),true);
        }
        turn=!turn;
        bool busy=turn?(Assemble()||Upload()):(Upload()||Assemble());
        if(!busy&&!ReadyBodies.Step()&&prefetching)NativeClips.Step();
        stale.Clear();
        foreach(var pair in actors){
            try{if(pair.Value.Frame())continue;}catch(Exception e){Warn(e);}
            stale.Add(pair.Key);
        }
        for(int j=deaths.Count-1;j>=0;j--){
            var a=deaths[j];
            try{if(a.Remains())continue;}catch(Exception e){Warn(e);}
            a.Dispose();deaths.RemoveAt(j);
        }
        foreach(var key in stale){
            var a=actors[key];
            Release(key,true);
            if(a.Falling&&a.Source.Epoch==Epoch)try{
                if(a.Source.Valid()&&a.Source.Root()==a.Root)Suppress(a.Source,a.Root);
            }catch(Exception e){Warn(e);}
        }
    }
    internal static void SafePump(){
        if(!Active)return;
        try{Pump();}catch(Exception e){Warn(e);Clear();}
    }
    internal static void Clear(){
        lock(sync){Interlocked.Increment(ref epoch);events.Clear();live.Clear();}
        carriers.Clear();returned.Clear();used.Clear();ReadyBodies.Clear();
        pending.Clear();stale.Clear();fitting.Clear();losses.Clear();Portrait.Clear();Media.Clear();
        if(prefetching){NativeClips.Clear();prefetching=false;}
        foreach(var h in finished.Values)h.Mask.Restore();finished.Clear();unhide.Clear();
        foreach(var pair in parked)pair.actor.Dispose();
        parked.Clear();
        foreach(var a in deaths)a.Dispose();
        deaths.Clear();
        foreach(var a in actors.Values)a.Dispose();
        actors.Clear();
        for(int i=0;i<jobs.Length;i++){jobs[i].Close();jobs[i]=new Job();}
        lastFrame=-1;turn=false;cursor=errors=0;
    }
}
[HarmonyPatch(typeof(VehicleSystem),nameof(VehicleSystem.Interpolate))]
static class VehicleFrame {
    static void Postfix(){Theatre.SafePump();Theatre.FinishCarriers();}
}
[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
static class FootFrame {static void Postfix()=>Theatre.SafePump();}
