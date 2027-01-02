using System;
using System.Collections.Generic;
using UnityEngine;
namespace ChaosGuard;

// A fatal reaction has its own native puppet. Its host can stay on screen after
// the living actor is returned or its death animation finishes. This lease owns
// Renderer.enabled only, leaving the living rig's forceRenderingOff leases intact.
internal sealed class AftermathLease {
    private sealed record Saved(Renderer Item,bool Enabled);
    internal readonly Transform Root;
    internal readonly IntPtr Owner,RootKey;
    internal readonly int Entity;
    private readonly Dictionary<int,Saved> state=new();
    private readonly HashSet<int> seen=new();
    private readonly List<int> expired=new();
    private readonly bool attachedMarine;
    private int remaining,children;
    internal AftermathLease(Transform root,IntPtr owner,int entity,bool marine){
        Root=root;RootKey=root.Pointer;Owner=owner;Entity=entity;attachedMarine=marine;
    }
    private bool IsMarine(Transform t){
        if(!attachedMarine)return false;
        // Only the marine's replacement mesh is parented directly to the driver.
        for(var p=t;p!=null&&p!=Root;p=p.parent)
            if(p.name=="Plague Marine | II HKX")return true;
        return false;
    }
    private static void Release(Saved item){
        if(item.Item!=null&&item.Item.enabled!=item.Enabled)item.Item.enabled=item.Enabled;
    }
    internal void Restore(){
        foreach(var entry in state.Values)Release(entry);
        state.Clear();seen.Clear();expired.Clear();remaining=0;
    }
    internal void Apply(){
        if(Root==null){Restore();return;}
        bool refresh=--remaining<=0||children!=Root.childCount;
        foreach(var old in state.Values){
            var item=old.Item;
            if(item==null){refresh=true;continue;}
            if(item.enabled){
                if(!item.transform.IsChildOf(Root)){refresh=true;continue;}
                item.enabled=false;
            }
        }
        if(!refresh)return;
        remaining=9+(Entity&3);children=Root.childCount;
        seen.Clear();
        foreach(var r in Root.GetComponentsInChildren<Renderer>(true)){
            if(r==null||(r.TryCast<SkinnedMeshRenderer>()==null&&r.TryCast<MeshRenderer>()==null)||IsMarine(r.transform))continue;
            int id=r.GetInstanceID();seen.Add(id);
            if(state.TryGetValue(id,out var old)&&old.Item!=r){Release(old);state.Remove(id);}
            if(!state.ContainsKey(id))state.Add(id,new Saved(r,r.enabled));
            if(r.enabled)r.enabled=false;
        }
        expired.Clear();
        foreach(int id in state.Keys)if(!seen.Contains(id))expired.Add(id);
        foreach(int id in expired){Release(state[id]);state.Remove(id);}
    }
}

// Two-way lookup is important when a single native renderer is reassigned
// before its old puppet's Destroy callback. A late return must be a no-op.
internal sealed class AftermathPool {
    private readonly Dictionary<IntPtr,AftermathLease> actors=new();
    private readonly Dictionary<IntPtr,AftermathLease> roots=new();
    internal int Count=>actors.Count;
    internal void Drop(IntPtr owner){
        if(!actors.Remove(owner,out var old))return;
        if(roots.TryGetValue(old.RootKey,out var current)&&current==old)roots.Remove(old.RootKey);
        old.Restore();
    }
    internal void Reclaim(Transform? root){
        if(root!=null&&roots.TryGetValue(root.Pointer,out var stale))Drop(stale.Owner);
    }
    internal void Cover(IntPtr owner,int entity,Transform? root,bool marine){
        if(root==null){Drop(owner);return;}
        if(actors.TryGetValue(owner,out var old)){
            if(old.Entity==entity&&old.Root==root){old.Apply();return;}
            Drop(owner);
        }
        Reclaim(root);
        var next=new AftermathLease(root,owner,entity,marine);
        actors.Add(owner,next);roots.Add(root.Pointer,next);
        next.Apply();
    }
    internal void Reset(){
        foreach(var a in actors.Values)a.Restore();
        actors.Clear();roots.Clear();
    }
}
