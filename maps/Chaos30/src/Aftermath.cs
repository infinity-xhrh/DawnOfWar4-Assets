using System;
using System.Collections.Generic;
using Assets.Code.Gameplay;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.CombatDirector;
using HarmonyLib;
using UnityEngine;
using ReactionType=KingArt.BattleLib.Systems.ReactionType;
namespace ChaosGuard;

// The model's Corpses list is not the only source of debris. The reaction
// animation and a sync kill set can also provide prefabs copied from a donor.
// Never cancel damage, destruction, position updates, cleanup, or a stock death.
internal static class Aftermath {
    private static volatile HashSet<string>? enrolled;
    private static HashSet<string>? active;
    private static readonly AftermathPool pool=new();
    private static int thread,warnings;
    internal static void Enter(HashSet<string> ids)=>enrolled=new HashSet<string>(ids,StringComparer.Ordinal);
    internal static void Leave(){
        enrolled=null;
        if(Environment.CurrentManagedThreadId==thread)Refresh();
    }
    private static void Refresh(){
        var next=enrolled;
        if(active==next)return;
        pool.Reset();ArtTransfer.Clear();active=next;warnings=0;
    }
    internal static void ClearVisuals(){
        if(Environment.CurrentManagedThreadId!=thread)return;
        pool.Reset();ArtTransfer.Clear();active=null;
    }
    private static void Warn(Exception e){
        if(warnings++<3)DraftPlugin.Warn("C30 local death appearance: "+e.Message);
    }
    private static bool Owns(string? id)=>id!=null&&enrolled?.Contains(id)==true;
    private static string? Id(ReactionVisualPuppet p){
        var id=p.SharedState.ModelIdentifier;
        return string.IsNullOrEmpty(id)?p.Config?.Identifier:id;
    }
    private static bool AllowReactionBody(ReactionVisualPuppet __instance){
        if(!Readiness.Armed)return true;
        try{return !Owns(Id(__instance));}catch(Exception e){Warn(e);return true;}
    }
    private static bool AllowSyncBody(SyncPuppet __instance){
        if(!Readiness.Armed)return true;
        try{return !Owns(__instance.PuppetConfig?.Identifier);}catch(Exception e){Warn(e);return true;}
    }
    private static void Inspect(IntPtr key,int entity,string? id,Transform? root,bool fatal){
        Refresh();
        if(root==null||!Owns(id)){ArtTransfer.Forget(key);pool.Drop(key);return;}
        if(!fatal&&!ArtTransfer.Cover(key,entity,id!,root)){pool.Drop(key);return;}
        pool.Cover(key,entity,root,id!.StartsWith("md_c30_plaguemarines_",StringComparison.Ordinal));
    }
    private static void ReactionFrame(ReactionVisualPuppet __instance){
        if(!Readiness.Armed)return;
        try{
            var p=__instance;
            Inspect(p.Pointer,p.EntityId,Id(p),p._model==null?null:p._model.transform,p.Type==ReactionType.Killed);
        }catch(Exception e){Warn(e);}
    }
    private static void SyncFrame(SyncPuppet __instance){
        if(!Readiness.Armed)return;
        try{
            var p=__instance;
            var s=p._sharedState;
            bool dead=p.IsDeadAndDown||s.DeadAndEmpty||s.DeadAndPlayingDeath||s.PlayedSyncDeath;
            Inspect(p.Pointer,p.EntityId,p.PuppetConfig?.Identifier,p._model==null?null:p._model.transform,dead);
        }catch(Exception e){Warn(e);}
    }
    private static void ReleaseReaction(ReactionVisualPuppet __instance){
        ArtTransfer.Forget(__instance.Pointer);
        if(pool.Count!=0)try{pool.Drop(__instance.Pointer);}catch(Exception e){Warn(e);}
    }
    private static void ReleaseSync(SyncPuppet __instance){
        ArtTransfer.Forget(__instance.Pointer);
        if(pool.Count!=0)try{pool.Drop(__instance.Pointer);}catch(Exception e){Warn(e);}
    }
    private static void StartReaction(ReactionVisualPuppet __instance){
        ArtTransfer.Forget(__instance.Pointer);
        try{
            if(pool.Count>0&&__instance._model!=null)pool.Reclaim(__instance._model.transform);
            ReactionFrame(__instance);
        }catch(Exception e){Warn(e);}
    }
    private static void StartSync(SyncPuppet __instance){
        ArtTransfer.Forget(__instance.Pointer);
        try{
            if(pool.Count>0&&__instance._model!=null)pool.Reclaim(__instance._model.transform);
            SyncFrame(__instance);
        }catch(Exception e){Warn(e);}
    }
    private static void StartLive(RunAndGunVisualPuppet __instance){
        if(pool.Count==0)return;
        try{if(__instance._model!=null)pool.Reclaim(__instance._model.transform);}catch(Exception e){Warn(e);}
    }
    internal static void Install(Harmony h){
        thread=Environment.CurrentManagedThreadId;
        ArtTransfer.Install();
        void Hook(Type type,string method,string? pre=null,string? post=null){
            var target=AccessTools.Method(type,method)??throw new MissingMethodException(type.Name,method);
            h.Patch(target,
                prefix:pre==null?null:new HarmonyMethod(typeof(Aftermath),pre){priority=Priority.Last-80},
                postfix:post==null?null:new HarmonyMethod(typeof(Aftermath),post){priority=Priority.Last-80});
        }
        var r=typeof(ReactionVisualPuppet);
        var s=typeof(SyncPuppet);
        Hook(r,"SpawnCorpse",nameof(AllowReactionBody));
        Hook(r,"SetupAnimatedCorpseSpectacle",nameof(AllowReactionBody));
        Hook(s,"TrySpawnCorpse",nameof(AllowSyncBody));
        Hook(s,"SwitchToAnimatedCorpse",nameof(AllowSyncBody));
        Hook(r,"SetupVisualPuppet",post:nameof(StartReaction));
        Hook(r,"UpdateFrame",post:nameof(ReactionFrame));
        Hook(r,"ReloadVisualPuppet",nameof(ReleaseReaction),nameof(StartReaction));
        Hook(r,"ResetVisualPuppet",nameof(ReleaseReaction));
        Hook(r,"Destroy",nameof(ReleaseReaction));
        Hook(s,"SetupVisualPuppet",post:nameof(StartSync));
        Hook(s,"UpdateFrame",post:nameof(SyncFrame));
        Hook(s,"ReloadVisualPuppet",nameof(ReleaseSync),nameof(StartSync));
        Hook(s,"Destroy",nameof(ReleaseSync));
        Hook(typeof(RunAndGunVisualPuppet),"SetupVisualPuppet",post:nameof(StartLive));
        Hook(typeof(RunAndGunVisualPuppet),"ReloadVisualPuppet",post:nameof(StartLive));
    }
}
