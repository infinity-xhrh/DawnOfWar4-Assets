using KingArt.BattleLib;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Combat;
using KingArt.BattleLib.Control.Actions;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Public.Combat;
using KingArt.BattleLib.Spatial;
using KingArt.GameConfig.Public.Types;
using V=Vectrics.Vector2D;

namespace UnitFoundry;
internal static partial class Skills
{
    static readonly SortedSet<int> near=new();
    static Il2CppSystem.Collections.Generic.List<int> found;
    static Il2CppSystem.Collections.Generic.List<WeaponModelId> weapons;
    internal static float Sq(V a,V b){float x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;}
    static V Direction(V a,V b)
    {
        float d=MathF.Sqrt(Sq(a,b));
        return d<.001f?new V(1,0):new V((b.X-a.X)/d,(b.Y-a.Y)/d);
    }
    static V Plus(V p,V d,float x)=>new(p.X+x*d.X,p.Y+x*d.Y);
    static V Lerp(V a,V b,float t)=>new(a.X+t*(b.X-a.X),a.Y+t*(b.Y-a.Y));
    static bool Live(Unit u)=>u!=null&&u.IsActive&&!u.IsMarkedForDelayedDeath&&!u.SyncIsInReserve&&u.MemberCount>0;
    static bool TryUnit(int id,out Unit u)=>Battle.UnitSystem.TryGetUnit(id,out u)&&Live(u);
    static SortedSet<int> Query(V p,float radius)
    {
        near.Clear();found??=new();found.Clear();
        var spatial=Battle.SpatialSystem;
        var q=spatial.QueryModelsInCircle(p,radius,SpatialSystem.SpatialModelType.Unit);
        spatial.ProcessQueryImmediately(q);
        spatial.FillEntityIdsInto(q,found);
        for(int i=0;i<found.Count;i++)near.Add(found[i]);
        return near;
    }
    sealed class Stun
    {
        internal int Until;
        internal readonly SortedSet<WeaponModelId> Locked=new();
    }
    static readonly SortedDictionary<int,Stun> locks=new();
    static readonly SortedDictionary<int,(V dir,int remaining)> pushes=new();
    static void Stagger(Unit e,int seconds)
    {
        int id=e.EntityId;
        if(!locks.TryGetValue(id,out var stun))locks[id]=stun=new Stun();
        int until=tick+hz*seconds;
        if(stun.Until>=until)return;
        stun.Until=until;
        Battle.AbilitySystem.CancelAbilities(id,AbilityCancelReason.NewOrderReceived,true);
        Battle.UnitSystem.StopUnitMovement(e.UnitId);
        var c=Battle.CombatSystem;
        weapons??=new();
        c.FillEnabledWeaponIdsInto(id,WeaponIterationMode.IncludeMembers,weapons,true);
        for(int i=0;i<weapons.Count;i++)
        {
            var w=weapons[i];
            if(stun.Locked.Add(w))c.DisableWeaponShooting(w);
        }
        new ApplyStatusEffectAction(id,StatusEffectType.Electrocuted,seconds).Execute();
    }
    static void Restrain()
    {
        if(locks.Count>0)foreach(int id in locks.Keys.ToArray())
        {
            var s=locks[id];
            if(!TryUnit(id,out var u)){locks.Remove(id);continue;}
            if(tick<s.Until){Battle.UnitSystem.StopUnitMovement(u.UnitId);continue;}
            // Weapon ids can be released and reused on reinforcement. Only restore
            // weapons that still belong to this particular squad.
            var c=Battle.CombatSystem;
            c.FillAllWeaponIdsInto(id,WeaponIterationMode.IncludeMembers,weapons,true);
            foreach(var w in s.Locked)if(weapons.Contains(w))c.EnableWeaponShooting(w);
            locks.Remove(id);
        }
        if(pushes.Count>0)foreach(int id in pushes.Keys.ToArray())
        {
            var push=pushes[id];
            if(!TryUnit(id,out var u)||push.remaining<=0||!Step(u,push.dir,12f/hz))pushes.Remove(id);
            else pushes[id]=(push.dir,push.remaining-1);
        }
    }
    static bool Step(Unit u,V dir,float length)
    {
        var goal=Plus(u.Position,dir,length);var units=Battle.UnitSystem;
        if(length>4||!Battle.NavigationSystem.IsLegalPosition(goal,units.GetNavMeshType(u.UnitId)))return false;
        units.Teleport(u.UnitId,goal,dir);return true;
    }
    internal static int Hit(Unit owner,V p,float radius,int damage,bool fist=false,bool pure=false)
    {
        int hits=0;
        foreach(int id in Query(p,radius))
        {
            if(id==owner.EntityId||!TryUnit(id,out var e)||!Battle.BattleParticipantSystem.IsEnemy(owner.BattleSlotId,e.BattleSlotId))continue;
            float d=Sq(e.Position,p);
            if(d>radius*radius)continue;
            bool inner=fist&&d<=Rules.CoreRadius*Rules.CoreRadius;
            var cause=DamageCause.NonVisual(owner.EntityId);
            bool direct=pure||fist&&!inner;
            Battle.CombatSystem.ApplyNonHitDamage(e.DamageModelId,inner?Rules.CoreHit:damage,10,direct?1:0,
                direct?DamageFlags.NotShieldable:DamageFlags.InvulnerabilitySaveAsDamageReduction,ref cause);
            hits++;
            if(fist&&Live(e)&&Battle.CombatSystem.GetDamageModel(e.DamageModelId).CurrentHealth>0)
                Stagger(e,inner?Rules.CoreStun:Rules.Stun);
        }
        return hits;
    }
    static void Recall(Unit u,State s)
    {
        var e=s.Engine;
        float distance=MathF.Sqrt(Sq(s.Target,u.Position));
        e.BringBack(tick,hz,distance);
        s.Held.Clear();s.Swept.Clear();s.Previous=s.Target;
        foreach(int id in Query(s.Target,Rules.Grip))
        {
            if(id==u.EntityId||!TryUnit(id,out var a)||Sq(s.Target,a.Position)>Rules.Grip*Rules.Grip)continue;
            s.Held.Add(id);pushes.Remove(id);
        }
        Plugin.Msg.LogInfo($"Recall {u.EntityId} tick={tick} held={s.Held.Count}");
    }
    static void Cable(Unit u,State s)
    {
        var e=s.Engine;
        float phase=Rules.Ease(tick,e.Recall,e.Return);
        V home=u.Position,dir=Direction(s.Target,home);
        float dist=MathF.Sqrt(Sq(s.Target,home));
        V next=Lerp(s.Target,Plus(home,dir,-Math.Min(5,dist)),phase),prev=s.Previous;
        foreach(int id in s.Held)
        {
            if(!TryUnit(id,out var a))continue;
            float len=MathF.Sqrt(Sq(a.Position,home));
            if(len<=6||Sq(a.Position,prev)>64)continue;
            float step=Math.Min(Math.Min(3.75f,60f/hz),Math.Min(len-6,MathF.Sqrt(Sq(prev,next))));
            if(step>.001f)Step(a,Direction(a.Position,home),step);
        }
        V center=Lerp(prev,next,.5f);
        foreach(int id in Query(center,Rules.Grip+MathF.Sqrt(Sq(prev,next))*.5f))
        {
            if(id==u.EntityId||s.Held.Contains(id)||s.Swept.Contains(id)||!TryUnit(id,out var v))continue;
            var p=v.Position;
            if(Rules.Segment(p.X,p.Y,prev.X,prev.Y,next.X,next.Y)>Rules.Grip*Rules.Grip)continue;
            s.Swept.Add(id);
            float sign=(p.X-center.X)*dir.Y-(p.Y-center.Y)*dir.X<0?-1:1;
            pushes[id]=(new V(dir.Y*sign,-dir.X*sign),Math.Max(1,hz/2));
        }
        s.Previous=next;
        if(tick<e.Return)return;
        var c=Battle.CombatSystem;
        c.FillAllWeaponIdsInto(u.EntityId,WeaponIterationMode.IncludeMembers,weapons,true);
        foreach(var w in s.Claw)if(weapons.Contains(w))c.EnableWeapon(w);
        s.Claw.Clear();s.Held.Clear();s.Swept.Clear();e.Dock();
        s.Play(29,tick,hz);
    }
    static void Launch(Unit u,State s,V where)
    {
        var c=Battle.CombatSystem;
        weapons??=new();s.Claw.Clear();
        c.FillWeaponModelIds(u.EntityId,WeaponIterationMode.IncludeMembers,CombatInteractionType.Melee,weapons,true);
        for(int i=0;i<weapons.Count;i++)if(c.IsWeaponEnabled(weapons[i]))s.Claw.Add(weapons[i]);
        foreach(var w in s.Claw)c.DisableWeapon(w);
        s.Target=where;s.Start=u.Position;
        s.Engine.Fire(tick,hz,MathF.Sqrt(Sq(s.Start,where)));
        s.Play(31,tick,Math.Max(1,hz/2));
        Plugin.Msg.LogInfo($"Fist {u.EntityId} tick={tick} melee={s.Claw.Count} target={where}");
    }
    static void Fly(Unit u,State s)
    {
        var e=s.Engine;
        if(!e.Out)return;
        if(tick==e.Land)
        {
            int count=Hit(u,s.Target,Rules.FistRadius,Rules.Shock,true);
            Plugin.Msg.LogInfo($"Impact {u.EntityId} tick={tick} hit={count}");
        }
        if(e.Returning)Cable(u,s);
    }
}
