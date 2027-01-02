using Assets.Code.Animation;
using KingArt.combatdirectordata;
using UnityEngine.AddressableAssets;
using Handle=UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<UnityEngine.AnimationClip>;

namespace NurgleReserve;

// Preload only on an explicit presentation hint. The stock combat director may request
// hundreds of animation references together on first use. Acquire our own addressable
// handles gradually. Never edit a shared reference or a director, never force completion.
internal static class NativeClips {
    const int MaxClips=512;
    static readonly HashSet<IntPtr> plans=new();
    static readonly Queue<IEnumerator<AssetReferenceAnimationClip>> tasks=new();
    static readonly HashSet<string> requested=new(StringComparer.Ordinal);
    static readonly List<Handle> owned=new();
    static readonly Queue<Handle> inflight=new();
    static bool failed;
    static IEnumerable<AssetReferenceAnimationClip> References(PlanningModelData cfg){
        var basics=new[]{cfg.RotationAnim,cfg.RotationLeft,cfg.RotationRight,cfg.MoveBackwards};
        foreach(var pivot in basics)if(pivot!=null&&pivot.Exists)yield return pivot.Asset;
        foreach(var group in new[]{cfg.Idles,cfg.GenericAttacks,cfg.SyncParents,cfg.SyncChildren,cfg.Couples,cfg.SyncOptional}){
            var refs=group?.AnimationRef;
            if(refs==null)continue;
            for(int i=0;i<refs.Length;i++)yield return refs[i];
        }
    }
    internal static void Add(Profile p){
        if(failed)return;
        try{
            var u=Reserve.Lookup(p.Key);
            var cfg=p.Infantry?u.Models[0].Model.CombatDirectorConfig:u.Vehicles[0].Vehicle.CodiConfig;
            if(cfg!=null&&plans.Add(cfg.Pointer))tasks.Enqueue(References(cfg).GetEnumerator());
        }catch(Exception e){Disable(e);}
    }
    internal static void Step(){
        if(failed||tasks.Count==0||owned.Count>=MaxClips)return;
        try{
            while(inflight.TryPeek(out var h)&&(!h.IsValid()||h.IsDone))inflight.Dequeue();
            if(inflight.Count>=3)return;
            for(int i=0;i<8&&tasks.TryDequeue(out var worker);i++){
                if(!worker.MoveNext()){worker.Dispose();continue;}
                tasks.Enqueue(worker);
                var reference=worker.Current;
                if(reference==null||reference.IsValid()||!reference.RuntimeKeyIsValid())continue;
                var key=reference.RuntimeKey;
                if(key==null||!requested.Add(key.ToString()))continue;
                var handle=Addressables.LoadAssetAsync<AnimationClip>(key);
                if(handle.IsValid()){
                    owned.Add(handle);inflight.Enqueue(handle);
                }
                return;
            }
        }catch(Exception e){Disable(e);}
    }
    static void Disable(Exception e){
        failed=true;
        Msg.LogWarning("Optional animation prefetch unavailable. Using native loading. "+e.Message);
    }
    internal static void Clear(){
        foreach(var h in owned){
            try{if(h.IsValid())Addressables.Release<AnimationClip>(h);}
            catch(Exception e){if(!failed)Disable(e);}
        }
        while(tasks.TryDequeue(out var t))t.Dispose();
        plans.Clear();requested.Clear();inflight.Clear();owned.Clear();failed=false;
    }
}
