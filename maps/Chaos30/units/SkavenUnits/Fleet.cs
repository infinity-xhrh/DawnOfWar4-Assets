using Assets.Code.Gameplay;
using Assets.Code.Gameplay.CombatDirector;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.StructureTransit;
using Watch=System.Diagnostics.Stopwatch;
using KingArt.Application;
using KingArt.RTSCamera.Public;
namespace SkavenUnits;

[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
internal static class Fleet
{
    static readonly Dictionary<IntPtr,Ticket> pending=new();
    static readonly Dictionary<IntPtr,Actor> actors=new();
    // Native handles identify presentation instances only, never simulation actors.
    static readonly Dictionary<IntPtr,IntPtr> rootOwners=new();
    static readonly Dictionary<IntPtr,int> misses=new();
    static readonly HashSet<IntPtr> rejected=new();
    static readonly List<IntPtr> remove=new();
    static readonly List<Ticket> work=new();
    static readonly List<Actor> fallen=new(10);
    static int last=-1,warnings,scan;
    static ICameraManager camera;
    static bool noCamera,batch;
    static float fitAfter;
    static readonly Dictionary<IntPtr,int> revisit=new();
    static bool Nearby(Ticket t,Transform root)
    {
        // Off-screen puppets can be recycled several times a second. Leave the
        // native model in place until the bounding sphere approaches the view.
        if(noCamera)return true;
        try{
            camera??=ServiceLocator.GetService<ICameraManager>();
            if(camera==null||camera.IsSphereOnScreen(root.position,t.Def.Body==Body.Monster?10:6))return true;
            revisit[t.Key]=last+4+(t.Entity&3);
            return false;
        }catch(Exception e){
            noCamera=true;Msg.LogDebug(e.Message);return true;
        }
    }
    internal static int Generation{get;private set;}
    static void Issue(Ticket t)
    {
        if(rejected.Contains(t.Key)||Garage.For(t.Def).Failed||actors.ContainsKey(t.Key))return;
        pending.TryAdd(t.Key,t);
    }
    static void Drop(IntPtr key)
    {
        rejected.Remove(key);pending.Remove(key);misses.Remove(key);revisit.Remove(key);
        if(actors.Remove(key,out var actor)){
            rootOwners.Remove(actor.RootKey);
            try{
                if(actor.FinishDeath()){
                    if(fallen.Count==10){fallen[0].Dispose();fallen.RemoveAt(0);}
                    fallen.Add(actor);return;
                }
            }catch(Exception e){if(warnings++<3)Msg.LogWarning("Death pose: "+e.Message);}
            actor.Dispose();
        }
    }
    static void Reject(IntPtr key,Exception e)
    {
        Drop(key);rejected.Add(key);
        if(warnings++<3)Msg.LogWarning("Retaining original puppet: "+e);
    }
    internal static void Clear()
    {
        Generation++;
        foreach(var a in actors.Values)try{a.Dispose();}catch(Exception e){Msg.LogDebug(e.Message);}
        foreach(var a in fallen)try{a.Dispose();}catch(Exception e){Msg.LogDebug(e.Message);}
        fallen.Clear();
        actors.Clear();rootOwners.Clear();pending.Clear();misses.Clear();rejected.Clear();work.Clear();remove.Clear();
        camera=null;batch=noCamera=false;fitAfter=0;revisit.Clear();
        last=-1;warnings=scan=0;Volley.Clear();Voices.Clear();
    }
    static void Check(RunAndGunVisualPuppet p)
    {
        if(p==null||actors.ContainsKey(p.Pointer)||pending.ContainsKey(p.Pointer)||rejected.Contains(p.Pointer))return;
        var d=Roster.ByModel(p.Config?.Identifier);
        if(d!=null)Issue(new Ticket(Generation,p.Pointer,d,p.EntityId,p.UnitEntityId,Man:p));
    }
    static void Fit()
    {
        if(pending.Count==0)return;
        if(batch&&Time.unscaledTime<fitAfter)return;
        work.Clear();
        foreach(var t in pending.Values){
            var kit=Garage.For(t.Def);
            if(kit.Ready&&last>=revisit.GetValueOrDefault(t.Key)||kit.Failed||t.Generation!=Generation)work.Add(t);
        }
        foreach(var t in work){
            try{
                if(!pending.ContainsKey(t.Key))continue;
                var kit=Garage.For(t.Def);
                if(t.Generation!=Generation||kit.Failed){Drop(t.Key);continue;}
                var root=t.Root;
                if(root==null){
                    int count=misses.GetValueOrDefault(t.Key)+1;
                    if(count>35)Drop(t.Key);else misses[t.Key]=count;
                    continue;
                }
                if(!root.gameObject.activeInHierarchy||!t.Visible){
                    revisit[t.Key]=last+2+(t.Entity&1);continue;
                }
                if(!Plugin.C30&&!Nearby(t,root))continue;
                var driver=root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if(driver==null){
                    if(misses.GetValueOrDefault(t.Key)>35)Reject(t.Key,new InvalidDataException("No skinned driver"));
                    else misses[t.Key]=misses.GetValueOrDefault(t.Key)+1;
                    continue;
                }
                // Reuse of a native model during a combat state change must not hide the
                // next owner's renderer when the previous reference is subsequently released.
                if(rootOwners.TryGetValue(root.Pointer,out var prior))Drop(prior);
                pending.Remove(t.Key);misses.Remove(t.Key);revisit.Remove(t.Key);
                var actor=new Actor(t,root,driver);actors.Add(t.Key,actor);rootOwners[actor.RootKey]=t.Key;
                if(!actor.Frame())Drop(t.Key);
            }catch(Exception ex){if(Garage.For(t.Def).Renew()){Drop(t.Key);scan=1;}else Reject(t.Key,ex);}
            break; // one skeleton globally, even when eight types arrive on the same tick
        }
        work.Clear();
    }
    static void Postfix(RunAndGunSystem __instance)
    {
        if(!Factory.Active||last==Time.frameCount)return;
        last=Time.frameCount;
        try{
            // For a burst larger than the largest squad, avoid competing with the
            // engine's initial mass creation. This is a visual grace period only.
            if(pending.Count==0)batch=false;
            if(!Plugin.C30&&!batch&&pending.Count>12&&actors.Count<=1){
                batch=true;
                fitAfter=Time.unscaledTime+(pending.Count>31?.24f:.17f);
            }
            // A busy load frame never also instantiates a skeleton. Give a ready
            // waiting body one turn in three while other types are still streaming.
            bool attachTurn=pending.Count!=0&&last%3==0&&pending.Values.Any(t=>Garage.For(t.Def).Ready);
            bool busy=!attachTurn&&Garage.Pump();
            Voices.Pump();
            if(--scan<=0){
                scan=Plugin.C30?24:145;
                foreach(var p in __instance._entityIdToVisualPuppet)Check(p.Value);
            }
            remove.Clear();
            foreach(var pair in actors){
                try{if(!pair.Value.Frame())remove.Add(pair.Key);}
                catch(Exception e){
                    remove.Add(pair.Key);if(warnings++<3)Msg.LogWarning("Actor: "+e);
                    if(Garage.For(pair.Value.Ticket.Def).Renew())scan=1;else rejected.Add(pair.Key);
                }
            }
            foreach(var key in remove){
                bool failed=rejected.Contains(key);Drop(key);if(failed)rejected.Add(key);
            }
            for(int i=fallen.Count-1;i>=0;i--){
                var a=fallen[i];
                try{if(a.DeathFrame())continue;}catch(Exception e){if(warnings++<3)Msg.LogWarning("Death pose: "+e.Message);}
                fallen.RemoveAt(i);a.Dispose();
            }
            if(!busy)Fit();
        }catch(Exception e){if(warnings++<3)Msg.LogWarning("Display: "+e);}
    }
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ReloadVisualPuppet))]
    static class ChaosVisualReload {
        static void Prefix(RunAndGunVisualPuppet __instance){
            if(Factory.Active&&Roster.ByModel(__instance.Config?.Identifier)!=null){Drop(__instance.Pointer);}
        }
        static void Postfix(RunAndGunVisualPuppet __instance){
            if(Factory.Active){Check(__instance);}
        }
    }
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.SetupVisualPuppet))]
    static class Spawn
    {
        static void Postfix(RunAndGunVisualPuppet __instance){
            if(!Factory.Active)return;
            try{Check(__instance);if(__instance.Config==null)scan=1;}catch(Exception e){if(warnings++<3)Msg.LogDebug(e.Message);}
        }
    }
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ResetVisualPuppet))]
    static class Reset{static void Prefix(RunAndGunVisualPuppet __instance){if(Factory.Active)Drop(__instance.Pointer);}}
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.Destroy))]
    static class End{static void Prefix(RunAndGunVisualPuppet __instance){if(Factory.Active)Drop(__instance.Pointer);}}
    [HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.UpdateFrame))]
    static class Fall
    {
        static void Postfix(ReactionVisualPuppet __instance){
            var p=__instance;
            if(!Factory.Active||actors.ContainsKey(p.Pointer)||pending.ContainsKey(p.Pointer))return;
            var d=Roster.ByModel(p.Config?.Identifier??p.SharedState.ModelIdentifier);
            if(d!=null)Issue(new Ticket(Generation,p.Pointer,d,p.EntityId,p.UnitEntityId,Reaction:p));
        }
    }
    [HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.ResetVisualPuppet))]
    static class ClearReaction{static void Prefix(ReactionVisualPuppet __instance){if(Factory.Active)Drop(__instance.Pointer);}}
    [HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.Destroy))]
    static class EndReaction{static void Prefix(ReactionVisualPuppet __instance){if(Factory.Active)Drop(__instance.Pointer);}}
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.UpdateFrame))]
    static class Duel
    {
        static void Postfix(SyncPuppet __instance){
            var p=__instance;
            if(!Factory.Active||actors.ContainsKey(p.Pointer)||pending.ContainsKey(p.Pointer)||p.IsDeadAndDown)return;
            var d=Roster.ByModel(p.PuppetConfig?.Identifier);
            if(d!=null)Issue(new Ticket(Generation,p.Pointer,d,p.EntityId,p.UnitEntityId,Duel:p));
        }
    }
    // Stock synchronization profiles share the Ork AnimatedCorpse prefab.
    // Once our rig is ready, let it finish its own death instead of spawning
    // a second, green-skin body. Leave combat choreography and kill timing alone.
    static bool NativeBody(SyncPuppet p,bool animated=false)
    {
        if(!Factory.Active||Roster.ByModel(p.PuppetConfig?.Identifier) is not {} d)return true;
        var kit=Garage.For(d);
        if(kit.Failed||!kit.Ready||rejected.Contains(p.Pointer))return true;
        if(!animated&&!p.IsDeadAndDown)return true;
        if(actors.TryGetValue(p.Pointer,out var a)&&a.Ticket.Entity==p.EntityId)a.DuelDeath=true;
        return false;
    }
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.TrySpawnCorpse))]
    static class FallenBody{static bool Prefix(SyncPuppet __instance)=>NativeBody(__instance);}
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.SwitchToAnimatedCorpse))]
    static class FallenSwitch{static bool Prefix(SyncPuppet __instance)=>NativeBody(__instance,true);}
    [HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.Destroy))]
    static class EndDuel{static void Prefix(SyncPuppet __instance){if(Factory.Active)Drop(__instance.Pointer);}}
    [HarmonyPatch(typeof(TransitVisualPuppetModel),nameof(TransitVisualPuppetModel.UpdateFrame))]
    static class Transit
    {
        static void Postfix(TransitVisualPuppetModel __instance){
            var p=__instance;
            if(!Factory.Active||actors.ContainsKey(p.Pointer)||pending.ContainsKey(p.Pointer)||!p.IsSpawnedVisually)return;
            var d=Roster.ByModel(p._modelData?.Identifier);
            if(d!=null)Issue(new Ticket(Generation,p.Pointer,d,p.EntityId,p.UnitEntityId,Transit:p));
        }
    }
    [HarmonyPatch(typeof(TransitVisualPuppetModel),nameof(TransitVisualPuppetModel.HideInternal))]
    static class HideTransit{static void Prefix(TransitVisualPuppetModel __instance){if(Factory.Active)Drop(__instance.Pointer);}}
    [HarmonyPatch(typeof(TransitVisualPuppetModel),nameof(TransitVisualPuppetModel.Destroy))]
    static class EndTransit{static void Prefix(TransitVisualPuppetModel __instance){if(Factory.Active)Drop(__instance.Pointer);}}
}

// Give the game's existing prewarm pass our neutral puppet identities.
// Only the fallback is prepared here. WH3 assets are never read by the pool.
[HarmonyPatch(typeof(KingArt.Application.ApplicationSequenceTasks.PrewarmPoolsTask),"PreloadModels")]
internal static class Fallbacks {
    static void Prefix(Il2CppSystem.Collections.Generic.List<Il2CppSystem.ValueTuple<ModelData,KingArt.BattleLib.Factions.BattleSlotId>> __0){
        if(!Factory.Active||__0==null)return;
        try{
            var seat=KingArt.BattleLib.Factions.BattleSlotId.Neutral;
            int added=0;
            foreach(var d in Roster.All){
                var m=UnitData.DataByName[d.Unit].Models[0].Model;
                if(m==null)continue;
                bool present=false;
                for(int j=0;j<__0.Count;j++)if(__0[j].Item1?.Pointer==m.Pointer&&__0[j].Item2==seat){present=true;break;}
                if(!present){__0.Add(new(m,seat));added++;}
            }
        }catch(Exception e){Msg.LogWarning("Fallback preload: "+e.Message);}
    }
}
