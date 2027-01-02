// Local graphics only. Ownership never enters the simulation. A pooled visual puppet
// may pass from movement to reaction/sync to movement before its old lease is released.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace ChaosPortraits {
    internal sealed class BodyVisibility {
        sealed class Entry {
            internal readonly Renderer Item;
            internal readonly bool Saved;
            internal int Users;
            internal Entry(Renderer r){Item=r;Saved=r.forceRenderingOff;}
        }
        static readonly Dictionary<int,Entry> shared=new();
        readonly Dictionary<int,Entry> owned=new();
        readonly HashSet<int> found=new();
        readonly List<int> gone=new();
        Transform prior;
        int check,children;
        internal int Count=>owned.Count;
        static void Release(int id,Entry h){
            if(--h.Users>0)return;
            if(!shared.TryGetValue(id,out var latest)||latest!=h)return;
            shared.Remove(id);
            if(h.Item!=null)h.Item.forceRenderingOff=h.Saved;
        }
        internal void Restore(){
            foreach(var x in owned)Release(x.Key,x.Value);
            owned.Clear();found.Clear();gone.Clear();prior=null;check=0;
        }
        // Reassert known flags on each visual frame after the native animator has run.
        // Enumerate components only when actors/children change or on a staggered pass.
        internal void Maintain(Transform root,Transform rig,bool particles=false){
            if(root==null||rig==null||!rig.gameObject.activeInHierarchy){Restore();return;}
            if(prior!=root){Restore();prior=root;}
            bool scan=--check<=0||children!=root.childCount;
            foreach(var pair in owned){
                var r=pair.Value.Item;
                if(r==null){scan=true;continue;}
                if(!r.forceRenderingOff){
                    if(!r.transform.IsChildOf(root)){scan=true;continue;}
                    r.forceRenderingOff=true;
                }
            }
            if(!scan)return;
            children=root.childCount;check=9+(root.GetInstanceID()&7);
            found.Clear();
            foreach(var r in root.GetComponentsInChildren<Renderer>(true)){
                if(r==null||r.transform.IsChildOf(rig))continue;
                if(r.TryCast<SkinnedMeshRenderer>()==null&&r.TryCast<MeshRenderer>()==null&&
                    (!particles||r.TryCast<ParticleSystemRenderer>()==null))continue;
                int key=r.GetInstanceID();
                found.Add(key);
                if(owned.TryGetValue(key,out var previous)&&previous.Item!=r){
                    Release(key,previous);owned.Remove(key);
                }
                if(!owned.ContainsKey(key)){
                    if(!shared.TryGetValue(key,out var e)||e.Item!=r)shared[key]=e=new Entry(r);
                    ++e.Users;
                    owned.Add(key,e);
                }
                if(!r.forceRenderingOff)r.forceRenderingOff=true;
            }
            gone.Clear();
            foreach(int key in owned.Keys)if(!found.Contains(key))gone.Add(key);
            foreach(int key in gone){Release(key,owned[key]);owned.Remove(key);}
        }
    }
}
