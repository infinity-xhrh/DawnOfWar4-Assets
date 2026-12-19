using System;
using KingArt.VFX;
using CoopVfx;

namespace KingArt.VFX.Pooling
{
    sealed class ParticleEffectPoolVFX
    {
        public bool _spawnLoggingEnabled;
    }
}
namespace KingArt.VFX
{
    sealed class EffectManagerBase
    {
        public nint Pointer=1;
        public bool _spawnLoggingEnabled;
        public Pooling.ParticleEffectPoolVFX EffectPool=new();
        public SpatialCooldown ImpactsSpatialCooldown=new(),DecalSpatialCooldown=new();
        internal sealed class SpatialCooldown
        {
            public int GridSize=4;
            public float Cooldown=0.075f;
            public static float BIG_COOLDOWN=0.15f;
            public object _spatialEvents=new();
            public bool Active;
        }
    }
}

static class VfxTests
{
    static void Assert(bool result){if(!result) throw new InvalidOperationException("Failed VFX test.");}
    static void Main()
    {
        for(int n=0;n<128;n++)
        {
            bool Is(int bit)=>(n&(1<<bit))!=0;
            var m=new EffectManagerBase{_spawnLoggingEnabled=Is(0)};
            m.EffectPool._spawnLoggingEnabled=Is(1);
            m.ImpactsSpatialCooldown.Active=Is(2);
            m.DecalSpatialCooldown.Cooldown=0.2f;
            bool bypass=Is(3),enabled=Is(4),quiet=Is(5),limit=Is(6);
            var flags=Flags.Resolve(bypass,enabled,quiet,limit);
            var s=new State(m,flags);
            Assert(s.Matches(m,flags));
            s.Apply();
            Assert(m._spawnLoggingEnabled==(Is(0) && (bypass||!enabled||!quiet)));
            Assert(m.EffectPool._spawnLoggingEnabled==(Is(1) && (bypass||!enabled||!quiet)));
            Assert(m.ImpactsSpatialCooldown.Active==(Is(2)||(!bypass && enabled && limit)));
            Assert(m.DecalSpatialCooldown.Cooldown==0.2f);
            Assert(m.ImpactsSpatialCooldown.Cooldown==(!bypass && enabled && limit ? 0.15f : 0.075f));
            s.Restore(e=>throw e);
            Assert(m._spawnLoggingEnabled==Is(0) && m.EffectPool._spawnLoggingEnabled==Is(1));
            Assert(m.ImpactsSpatialCooldown.Active==Is(2) && m.ImpactsSpatialCooldown.Cooldown==0.075f);
            Assert(!m.DecalSpatialCooldown.Active && m.DecalSpatialCooldown.Cooldown==0.2f);
        }
        var manager=new EffectManagerBase();
        manager.ImpactsSpatialCooldown.GridSize=0;
        var test=new State(manager,new Flags(false,true));
        test.Apply();
        Assert(!manager.ImpactsSpatialCooldown.Active);
        manager.DecalSpatialCooldown.Cooldown=0.33f;
        test.Restore(e=>throw e);
        Assert(manager.DecalSpatialCooldown.Cooldown==0.33f);
        Console.WriteLine("PASS: 128 modeled VFX configurations, invalid grids, user edits and restoration.");
    }
}
