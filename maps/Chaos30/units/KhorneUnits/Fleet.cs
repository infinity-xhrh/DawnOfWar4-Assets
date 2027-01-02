using Assets.Code.Gameplay;
using Assets.Code.Gameplay.Puppet;
using Assets.Code.Gameplay.CombatDirector;
using KingArt.Entities;
using System.Collections.Concurrent;
using Watch=System.Diagnostics.Stopwatch;
namespace KhorneUnits;

// Only the visual layer indexes engine objects. Neither their order nor their
// availability ever enters the battle. A recycled puppet invalidates its ticket.
internal static partial class Fleet
{
    readonly record struct Change(IntPtr Id,Ticket Ticket,bool Dead,bool Reset);
    static ConcurrentQueue<Change> queue=new();
    static readonly Dictionary<IntPtr,Ticket> waiting=new();
    static readonly Dictionary<IntPtr,Actor> live=new();
    static readonly List<Actor> remains=new();
    static readonly List<IntPtr> stale=new();
    static readonly HashSet<IntPtr> rejected=new();
    static int frame=-1,scanM,warnings;
    static bool failed;
    static void Error(Exception e)
    {
        if(warnings++<3)Msg.LogWarning("Khorne display: "+e);
    }
    internal static void New(RunAndGunVisualPuppet p)
    {
        if(p==null||Roster.ByBody(p.Config?.Identifier) is not {} k)return;
        queue.Enqueue(new(p.Pointer,new Ticket(p.Pointer,k,p.EntityId,p.UnitEntityId,Man:p),false,false));
    }
    internal static void New(ReactionVisualPuppet p)
    {
        if(p==null||Known(p.Pointer)||p._model==null||Roster.ByBody(p.Config?.Identifier??p.SharedState.ModelIdentifier) is not {} k)return;
        queue.Enqueue(new(p.Pointer,new Ticket(p.Pointer,k,p.EntityId,p.UnitEntityId,Reaction:p),false,false));
    }
    internal static void New(SyncPuppet p)
    {
        if(p==null||Known(p.Pointer)||p._model==null||p.IsDeadAndDown||Roster.ByBody(p.PuppetConfig?.Identifier) is not {} k)return;
        queue.Enqueue(new(p.Pointer,new Ticket(p.Pointer,k,p.EntityId,p.UnitEntityId,Duel:p),false,false));
    }
    internal static void Reset(IntPtr ptr,bool dead=false,bool reset=true)=>queue.Enqueue(new(ptr,null,dead,reset));
    static bool Known(IntPtr id)=>live.ContainsKey(id)||waiting.ContainsKey(id)||rejected.Contains(id);
    internal static bool UseNativeCorpse(SyncPuppet p)
    {
        if(!Factory.Active||Roster.ByBody(p.PuppetConfig?.Identifier) is not {} kind)return true;
        // If the art isn't usable, keep the whole original death sequence.
        var kit=Garage.For(kind);
        return kit.Failed||!kit.Ready||rejected.Contains(p.Pointer);
    }
    static void Retire(Actor actor)
    {
        if(!actor.Falling){actor.Dispose();return;}
        actor.Detach();remains.Add(actor);
    }
    static void Drain()
    {
        while(queue.TryDequeue(out var x))
        {
            if(x.Dead&&live.TryGetValue(x.Id,out var dying))dying.Fall();
            if(x.Reset)
            {
                Voices.Untrack(x.Id,x.Dead);
                waiting.Remove(x.Id);rejected.Remove(x.Id);
                if(live.Remove(x.Id,out var found))Retire(found);
            }
            if(x.Ticket is not {} t)continue;
            if(live.TryGetValue(x.Id,out var prev))
            {
                if(prev.Ticket.Entity==t.Entity&&prev.Ticket.Owner==t.Owner&&prev.Ticket.Kind==t.Kind)continue;
                live.Remove(x.Id);Retire(prev);
            }
            if(!rejected.Contains(x.Id)){
                waiting[x.Id]=t;
                Voices.Track(t);
            }
        }
    }
    static bool Attach(bool readyOnly=false)
    {
        bool used=false;
        stale.Clear();
        foreach(var row in waiting)
        {
            var t=row.Value;var kit=Garage.For(t.Kind);
            if(kit.Failed){stale.Add(row.Key);continue;}
            if(!kit.Ready||readyOnly&&!ReadyBlades.Available(t.Kind))continue;
            try
            {
                var root=t.Root;
                if(root==null){stale.Add(row.Key);continue;}
                if(!root.gameObject.activeInHierarchy||!t.Visible)continue;
                var driver=(Renderer)root.GetComponentInChildren<SkinnedMeshRenderer>(true)??root.GetComponentInChildren<MeshRenderer>(true);
                if(driver==null)continue;
                var at=Watch.GetTimestamp();
                IntPtr old=IntPtr.Zero;
                foreach(var pair in live)if(pair.Value.Root==root){old=pair.Key;break;}
                if(old!=IntPtr.Zero&&live.Remove(old,out var a))Retire(a);
                live[row.Key]=new Actor(t,root,driver);
                Voices.Untrack(t.Id,false);
            }
            catch(Exception e){Error(e);rejected.Add(row.Key);}
            used=true;stale.Add(row.Key);
            break;
        }
        foreach(var id in stale)waiting.Remove(id);
        return used;
    }
    // The checks below recover visual models created before the setup callback.
    internal static void Update(RunAndGunSystem men)
    {
        if(!Factory.Active||failed)return;
        try
        {
            if(men!=null&&--scanM<=0)
            {
                scanM=47;
                foreach(var pair in men._entityIdToVisualPuppet)
                {
                    var p=pair.Value;
                    if(p!=null&&!Known(p.Pointer)&&p._model!=null)New(p);
                }
            }
            if(frame==Time.frameCount)return;
            frame=Time.frameCount;
            bool uploaded=Voices.Pump(false)||Garage.Pump();
            Drain();
            // One global rig at a time. If an asset upload ran this frame, defer the rig.
            if(!uploaded&&waiting.Count>0)
            {
                // Receive at most one fully assembled spare in addition to
                // the normal binding. At most one new skeleton per frame.
                bool spare=ReadyBlades.Active&&Attach(readyOnly:true);
                uploaded=Attach()||spare;
            }
            if(!uploaded&&!Voices.Pump(true))ReadyBlades.Step();
            stale.Clear();
            foreach(var row in live)
            {
                var actor=row.Value;
                try
                {
                    if(actor.Frame())continue;
                    if(!Garage.For(actor.Ticket.Kind).Ready)scanM=0;
                    Retire(actor);
                }catch(Exception e){actor.Dispose();rejected.Add(row.Key);Error(e);}
                stale.Add(row.Key);
            }
            foreach(var id in stale)live.Remove(id);
            for(int i=remains.Count-1;i>=0;i--)
            {
                var corpse=remains[i];
                try{if(corpse.Remains())continue;}catch(Exception e){Error(e);}
                corpse.Dispose();remains.RemoveAt(i);
            }
            Voices.Flush();
        }
        catch(Exception e){Error(e);Clear();failed=true;}
    }
    internal static void Clear()
    {
        Voices.Clear();
        foreach(var a in live.Values)a.Dispose();
        foreach(var a in remains)a.Dispose();
        queue=new();live.Clear();remains.Clear();waiting.Clear();stale.Clear();rejected.Clear();
        ReadyBlades.Clear();Garage.Clear();warnings=scanM=0;frame=-1;failed=false;
    }
}
[HarmonyPatch(typeof(RunAndGunSystem),nameof(RunAndGunSystem.Interpolate))]
static class ManDisplay{static void Postfix(RunAndGunSystem __instance)=>Fleet.Update(men:__instance);}
[HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ReloadVisualPuppet))]
    static class ChaosVisualReload {
        static void Prefix(RunAndGunVisualPuppet __instance){
            if(Factory.Active&&Roster.ByBody(__instance.Config?.Identifier)!=null){Fleet.Reset(__instance.Pointer);}
        }
        static void Postfix(RunAndGunVisualPuppet __instance){
            if(Factory.Active){Fleet.New(__instance);}
        }
    }
    [HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.SetupVisualPuppet))]
static class InfantrySpawn{static void Postfix(RunAndGunVisualPuppet __instance){if(Factory.Active)Fleet.New(__instance);}}
[HarmonyPatch(typeof(RunAndGunVisualPuppet),nameof(RunAndGunVisualPuppet.ResetVisualPuppet))]
static class InfantryReset
{
    static void Prefix(RunAndGunVisualPuppet __instance)
    {if(Factory.Active&&Roster.ByBody(__instance.Config?.Identifier)!=null)Fleet.Reset(__instance.Pointer);}
}
[HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.UpdateFrame))]
static class Reaction{static void Postfix(ReactionVisualPuppet __instance){if(Factory.Active)Fleet.New(__instance);}}
[HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.ResetVisualPuppet))]
static class ReactionReset{static void Prefix(ReactionVisualPuppet __instance){if(Factory.Active)Fleet.Reset(__instance.Pointer);}}
[HarmonyPatch(typeof(ReactionVisualPuppet),nameof(ReactionVisualPuppet.Destroy))]
static class ReactionEnd{static void Prefix(ReactionVisualPuppet __instance){if(Factory.Active)Fleet.Reset(__instance.Pointer);}}
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.UpdateFrame))]
static class Duel{static void Postfix(SyncPuppet __instance){if(Factory.Active)Fleet.New(__instance);}}
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.Destroy))]
static class DuelEnd
{
    static void Prefix(SyncPuppet __instance)
    {
        if(!Factory.Active)return;
        bool own=Roster.ByBody(__instance.PuppetConfig?.Identifier)!=null;
        Fleet.Reset(__instance.Pointer,own&&Ticket.DuelDead(__instance));
    }
}

// The original choreography can create a separate animated body at the end
// of a synchronized kill. Our own fallen rig already represents this member.
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.TrySpawnCorpse))]
static class DuelBody
{
    static bool Prefix(SyncPuppet __instance)=>Fleet.UseNativeCorpse(__instance);
}
[HarmonyPatch(typeof(SyncPuppet),nameof(SyncPuppet.SwitchToAnimatedCorpse))]
static class AnimatedBody
{
    static bool Prefix(SyncPuppet __instance)=>Fleet.UseNativeCorpse(__instance);
}
