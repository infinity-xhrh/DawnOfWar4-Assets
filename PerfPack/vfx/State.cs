using System;
using KingArt.VFX;
using KingArt.VFX.Pooling;
using Cooldown = KingArt.VFX.EffectManagerBase.SpatialCooldown;

namespace CoopVfx;

internal readonly record struct Flags(bool Quiet, bool Limit)
{
    public static Flags Resolve(bool bypass,bool enabled,bool quiet,bool limit) =>
        enabled && !bypass ? new(quiet,limit) : default;
}

// A spatial cooldown discards redundant visual effects within the SAME grid cell.
// Use only existing initialized grids. Never alter registration, dispatch, pools,
// collision, time, draw distance, damage notifications or unit state.
internal sealed class SpatialOverride
{
    private readonly Cooldown source;
    private readonly bool active;
    private readonly float prior;
    private readonly float target;
    private bool changedActive,changedTime;

    internal SpatialOverride(Cooldown source)
    {
        this.source=source;
        active=source.Active;
        prior=source.Cooldown;
        target=Cooldown.BIG_COOLDOWN;
    }

    internal string Apply()
    {
        if(!float.IsFinite(prior) || prior<0 || !float.IsFinite(target) || target<=0 ||
            target>1f || source.GridSize<=0 || source._spatialEvents==null)
            return "skipped";
        if(prior<target)
        {
            changedTime=true;
            source.Cooldown=target;
        }
        if(!active)
        {
            changedActive=true;
            source.Active=true;
        }
        return FormattableString.Invariant($"{active}/{prior:F3}->{source.Active}/{source.Cooldown:F3}");
    }

    internal void Restore()
    {
        if(changedActive && source.Active) source.Active=active;
        if(changedTime && source.Cooldown==target) source.Cooldown=prior;
        changedActive=changedTime=false;
    }
}

// Scope snapshots to one battle and one manager. A disabled option never
// inspects its native fields and disabled settings never get written back.
internal sealed class State
{
    private readonly EffectManagerBase manager;
    private readonly Flags flags;
    private ParticleEffectPoolVFX? logPool;
    private bool restoreManagerLog;
    private SpatialOverride? impacts,decals;

    internal State(EffectManagerBase manager,Flags flags)
    {
        this.manager=manager;
        this.flags=flags;
    }
    internal bool Matches(EffectManagerBase value,Flags desired) =>
        flags==desired && manager.Pointer==value.Pointer;

    internal string Apply()
    {
        string logs="unchanged",hit="unchanged",mark="unchanged";
        if(flags.Quiet)
        {
            var pool=manager.EffectPool;
            if(manager._spawnLoggingEnabled)
            {
                restoreManagerLog=true;
                manager._spawnLoggingEnabled=false;
            }
            if(pool!=null && pool._spawnLoggingEnabled)
            {
                logPool=pool;
                pool._spawnLoggingEnabled=false;
            }
            logs=$"managerOff={restoreManagerLog} poolOff={logPool!=null}";
        }
        if(flags.Limit)
        {
            var i=manager.ImpactsSpatialCooldown;
            var d=manager.DecalSpatialCooldown;
            if(i!=null)
            {
                impacts=new SpatialOverride(i);
                hit=impacts.Apply();
            }
            if(d!=null)
            {
                decals=new SpatialOverride(d);
                mark=decals.Apply();
            }
        }
        return $"Spawn log changes: {logs}. Spatial cooldown: impacts={hit}, decals={mark}.";
    }

    internal void Restore(Action<Exception> warn)
    {
        void Try(Action action)
        {
            try { action(); } catch(Exception e) { warn(e); }
        }
        if(restoreManagerLog)
            Try(()=>{if(!manager._spawnLoggingEnabled) manager._spawnLoggingEnabled=true;});
        if(logPool!=null)
            Try(()=>{if(!logPool._spawnLoggingEnabled) logPool._spawnLoggingEnabled=true;});
        if(impacts!=null) Try(impacts.Restore);
        if(decals!=null) Try(decals.Restore);
        restoreManagerLog=false;
        logPool=null;
        impacts=decals=null;
    }
}
