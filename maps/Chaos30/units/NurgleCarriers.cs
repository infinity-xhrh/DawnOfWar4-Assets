using UnityEngine;
namespace NurgleReserve;

// A vehicle's local puppet survives a combat-director sequence. Often both
// puppets drive exactly the same ModelInstance. In that case the custom actor
// must stay on its original carrier, including during transient sync resets.
internal static partial class Theatre {
    sealed class Carrier {
        internal readonly SourceView Source;
        internal Transform LastRoot;
        internal int Tries;
        internal Carrier(SourceView source)=>Source=source;
    }
    static readonly Dictionary<IntPtr,Carrier> carriers=new();
    static readonly List<IntPtr> returned=new();

    static void ObserveCarrier(IntPtr id,SourceView src){
        if(!Plugin.C30)return;
        carriers.Remove(id);
        if(src!=null&&src.Chassis)carriers.Add(id,new Carrier(src));
    }
    static bool SharedChassis(SourceView src,Transform root){
        if(!Plugin.C30||src.Chassis||root==null||Roster.Find(src.Key).Infantry)return false;
        foreach(var c in carriers.Values){
            var man=c.Source;
            if(man.Matches(src)&&man.Valid()&&!man.Dying&&man.Root()==root)return true;
        }
        return false;
    }
    // The main native puppet need not fire another CreateVisualPuppet event
    // after a paired attack or a quality reload. Check only registered carriers.
    static void RecoverCarrier(Carrier c){
        var src=c.Source;
        if(src.Epoch!=Epoch||!src.Valid()||src.Dying){
            returned.Add(src.Pointer);return;
        }
        if(actors.TryGetValue(src.Pointer,out var actor)){
            if(actor.Falling)return;
            if(actor.Valid()){
                c.LastRoot=actor.Root;
                if(actor.Ready)c.Tries=0;
                return;
            }
        }
        var root=src.Root();
        if(root==null||!root.gameObject.activeInHierarchy||!src.Visible())return;
        if(c.LastRoot!=root){c.LastRoot=root;c.Tries=0;}
        if(actor!=null&&actor.Ready&&actor.Rebind(src,root))return;
        if(actor!=null)Release(src.Pointer,true);
        if(Get(src.Key)==null||finished.ContainsKey(src.Pointer)||src.Eliminated())return;
        for(int i=pending.Count-1;i>=0;i--){
            var alt=pending[i];
            if(!alt.Matches(src))continue;
            if(alt.Pointer==src.Pointer)return;
            if(alt.Valid()&&alt.Root()!=root&&alt.Visible())return;
            pending.RemoveAt(i);
        }
        foreach(var old in actors.Values){
            if(!old.Source.Matches(src))continue;
            // An independent director model may own the current pose. If it
            // goes away, reclaim the existing rig immediately on the next pump.
            if(old.Falling||old.Root!=root&&old.Valid()&&old.Source.Visible())return;
        }
        if(Handoff(src,root)){c.Tries=0;return;}
        // Genuine failures leave the original puppet functional. No per-frame
        // fitting or disk work, even if the art fails to upload.
        if(c.Tries<2){c.Tries++;src.Tries=0;pending.Add(src);}
    }
    static void RecoverCarriers(){
        if(!Plugin.C30||carriers.Count==0)return;
        returned.Clear();
        foreach(var pair in carriers){
            try{RecoverCarrier(pair.Value);}
            catch(Exception ex){Warn(ex);returned.Add(pair.Key);}
        }
        foreach(var id in returned)carriers.Remove(id);
        returned.Clear();
    }
    static readonly Dictionary<string,int> used=new();
    static bool DisplayedThisFrame(string key)=>used.TryGetValue(key,out int when)&&when==lastFrame;
    static void DressReady(){
        if(!Plugin.C30||pending.Count==0)return;
        for(int i=0;i<pending.Count;){
            var src=pending[i];
            if(!src.Chassis||DisplayedThisFrame(src.Key)||!ReadyBodies.CanTake(src.Key)){i++;continue;}
            try{
                if(!src.Valid()||src.Dying){pending.RemoveAt(i);continue;}
                var root=src.Root();
                var art=Get(src.Key);
                if(root==null||art==null){i++;continue;}
                pending.RemoveAt(i);
                if(Suppress(src,root)||Handoff(src,root))continue;
                IntPtr other=IntPtr.Zero;
                foreach(var pair in actors)if(pair.Value.Root==root){other=pair.Key;break;}
                if(other!=IntPtr.Zero)Release(other);
                var instance=new Actor(src,art,root);
                used[src.Key]=lastFrame;
                actors.Add(src.Pointer,instance);
                if(!instance.Ready)fitting.Enqueue(instance);
            }catch(Exception e){
                if(i<pending.Count&&pending[i]==src)pending.RemoveAt(i);
                Warn(e);
            }
        }
    }
    // The first Interpolate of a frame can belong to infantry. Refresh the
    // vehicle pose's visibility after native vehicles have actually advanced.
    // Never run animation, sound, uploads or simulation a second time here.
    internal static void FinishCarriers(){
        if(!Plugin.C30||!Active)return;
        if(!events.IsEmpty){
            try{Changes();RecoverCarriers();DressReady();}catch(Exception e){Warn(e);}
        }
        foreach(var pair in carriers){
            if(!actors.TryGetValue(pair.Key,out var a)||a.Falling||!a.Ready)continue;
            try{a.AfterVehicleFrame();}catch(Exception e){Warn(e);}
        }
    }
}
