using KingArt.BattleLib;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Combat;
using KingArt.BattleLib.Public.Stats;
using KingArt.BattleLib.Data.Overrides;
using KingArt.Code.Data;
using Buff=Assets.Code.Data.Buff.ComponentBasedBuffData;
using KingArt.BattleLib.Spatial;
using KingArt.Data;
using V=Vectrics.Vector2D;
using U=UnityEngine.Object;
namespace UnitFoundry;

// ShieldedAreaId is unique per dome. An owner may have a permanent void shield,
// a Kustom Force Field and several stationary bubbles at the same time.
internal sealed class Fields
{
    internal const string Main="shi_ork_morkanaut_kustom_4500",Small="shi_ork_morkanaut_blast_1500";
    static ShieldedAreaData large,mini;
    static ShieldedAreaData Make(string key,int hp,float radius)
    {
        var original=ShieldedAreaData.DataByName["shi_adm_shieldlarge_data"];
        var data=U.Instantiate(original);
        var stats=data.SimulationData;
        if(stats.Pointer==original.SimulationData.Pointer)throw new InvalidDataException("Shared KFF");
        data.name=data._identifier=key;
        stats.MaxHealth=hp;stats.Radius=radius;
        stats.Damageable=true;stats.BlockUnits=false;
        stats.RecoveryPerSecond=0;stats.RecoveryDelaySeconds=Rules.FieldSeconds+1;
        data.Register();
        return data;
    }
    // The movement modifier is timed separately from KFF health. Spending all
    // three charges restores normal shooting immediately, without cancelling the slow.
    const string SpeedKey="buff_ork_morkanaut_kustom_generator";
    StatsHandle speed;
    WeaponModelId gun=WeaponModelId.Invalid;
    int speedUntil=-1;
    static void RegisterSpeed()
    {
        if(Buff.DataByName.ContainsKey(SpeedKey))return;
        var native=Buff.DataByName["buff_generic_retreat_speed"];
        var data=U.Instantiate(native);
        if(data.Components.Pointer==native.Components.Pointer)throw new InvalidDataException("Shared speed modifier");
        data._identifier=data.name=SpeedKey;
        int idx=0;
        foreach(var item in data.Components._list)
        {
            if(item.Pointer==native.Components._list[idx++].Pointer)throw new InvalidDataException("Shared speed entry");
            if(item.TryCast<BuffModifierComponentData>() is not {} mod)continue;
            mod._skirmishOverrides=new SkirmishOverrideCollection();
            mod._multiplicativeModifier=mod._relativeModifier=0;
            mod._absoluteModifier=-1;
            data.Register();
            if(!Buff.DataByName.ContainsKey(SpeedKey))throw new InvalidDataException("No KFF speed modifier");
            return;
        }
        throw new InvalidDataException("Missing motion speed component");
    }
    void RestoreSpeed()
    {
        if(speedUntil<0)return;
        speedUntil=-1;
        if(Battle.Stats.IsAlive(ref speed))Battle.BuffSystem.RemoveComponentBasedBuff(speed);
    }
    internal static void Register()
    {
        RegisterSpeed();
        if(large==null)large=Make(Main,Rules.MainHP,Rules.MainRadius);
        if(mini==null)mini=Make(Small,Rules.MiniHP,Rules.SmallRadius);
    }
    sealed class Dome
    {
        internal ShieldedAreaId Id;
        internal V Center;
        internal int Until,Pulse;
    }
    readonly List<Dome> bubbles=new();
    ShieldedAreaId main=ShieldedAreaId.Invalid;
    internal int Mobile=>(int)main;
    internal Skills.Bubble View(int index,int tick,int hz)
    {
        if(index>=bubbles.Count)return default;
        var d=bubbles[index];
        int born=d.Until-Rules.FieldSeconds*hz;
        return new(born,(tick-born)/(float)hz,d.Center.X,d.Center.Y);
    }
    readonly int owner;
    readonly Engine engine;
    internal Fields(int unit,Engine rules){owner=unit;engine=rules;}
    static bool Exists(ShieldedAreaId id,int owner,string key,out ShieldedArea area)
    {
        area=null;
        return id!=ShieldedAreaId.Invalid&&Battle.CombatSystem.Shielding._shieldedAreas.TryGetActive(id,out area)
            &&area.OwnerEntityId==owner&&area.DataIdentifier==key;
    }
    void Remove(ShieldedAreaId id,string key)
    {
        if(Exists(id,owner,key,out _))Battle.CombatSystem.Shielding.UnRegisterShieldedArea(id);
    }
    void Lower()
    {
        if(gun!=WeaponModelId.Invalid)
        {
            var combat=Battle.CombatSystem;
            if(Battle.UnitSystem.TryGetUnit(owner,out Unit u)&&u.IsActive&&!u.IsMarkedForDelayedDeath&&u.MemberCount>0&&
               combat.GetWeapon(owner,WeaponIterationMode.IncludeMembers,Forge.Cannon)==gun)
                combat.EnableWeapon(gun);
            gun=WeaponModelId.Invalid;
        }
        Remove(main,Main);
        engine.Drop();main=ShieldedAreaId.Invalid;
    }
    internal void Clear()
    {
        Lower();RestoreSpeed();
        foreach(var b in bubbles)Remove(b.Id,Small);
        bubbles.Clear();
    }
    internal void Raise(V p,int t,int hz)
    {
        if(main!=ShieldedAreaId.Invalid)return;
        main=Battle.CombatSystem.Shielding.RegisterShieldedArea(p,Main,owner);
        if(!Exists(main,owner,Main,out var a)){Lower();return;}
        engine.Raise(t,hz);
        RestoreSpeed();
        var effect=Battle.BuffSystem.AddComponentBasedBuff(owner,SpeedKey);
        if(effect.IsSome){speed=effect.ValueOrError();speedUntil=engine.Until;}
        var combat=Battle.CombatSystem;
        var mainGun=combat.GetWeapon(owner,WeaponIterationMode.IncludeMembers,Forge.Cannon);
        if(mainGun!=WeaponModelId.Invalid&&combat.IsWeaponEnabled(mainGun))
        {
            gun=mainGun;combat.DisableWeapon(gun);
        }
        Plugin.Msg.LogInfo($"KFF {owner} tick={t} area={(int)main} shield={a.DamageModel?.CurrentHealth} speedUntil={speedUntil} gun={(int)gun}");
    }
    internal bool Spend()
    {
        if(!Exists(main,owner,Main,out var a)||!a.Active||a.DamageModel.CurrentHealth<=0){Lower();return false;}
        engine.ReadShield((int)MathF.Ceiling(a.DamageModel.CurrentHealth));
        if(!engine.Spend())return false;
        if(!engine.Shield)Lower();
        else Battle.CombatSystem.SetHealthRatio(a.DamageModelId,(a.DamageModel.CurrentHealth-Rules.Cost)/Rules.MainHP);
        return true;
    }
    internal void Impact(Unit source,V target,int t,int hz)
    {
        int hits=Skills.Hit(source,target,Rules.BlastRadius,Rules.Blast);
        var id=Battle.CombatSystem.Shielding.RegisterShieldedArea(target,Small,owner);
        if(!Exists(id,owner,Small,out var a))return;
        bubbles.Add(new Dome {Id=id,Center=target,Until=t+Rules.FieldSeconds*hz,Pulse=t+hz});
        Plugin.Msg.LogInfo($"Blast {owner} tick={t} hits={hits} area={(int)id} hp={a.DamageModel?.CurrentHealth}");
    }
    internal void Tick(Unit u,int t,int hz)
    {
        if(speedUntil>=0&&t>=speedUntil)RestoreSpeed();
        if(main!=ShieldedAreaId.Invalid)
        {
            if(!Exists(main,owner,Main,out var a)||!a.Active||a.DamageModel.CurrentHealth<=0)Lower();
            else
            {
                engine.ReadShield((int)MathF.Ceiling(a.DamageModel.CurrentHealth));
                var p=u.Position;
                if(p.X!=a.Position.X||p.Y!=a.Position.Y)
                {
                    a.Position=p;
                    var spatial=Battle.SpatialSystem;
                    if(spatial.TryGetSpatialState(a.EntityId,out SpatialModelId id,out V before,out float radius)
                        &&(before.X!=p.X||before.Y!=p.Y))spatial.SetPosition(id,p);
                }
                if(engine.PulseDue(t,hz))
                {
                    int count=Skills.Hit(u,p,Rules.MainRadius,Rules.Pulse);
                    if(count>0)Plugin.Msg.LogDebug($"KFF pulse {owner} tick={t} hits={count}");
                }
                if(t>=engine.Until)Lower();
            }
        }
        for(int i=0;i<bubbles.Count;)
        {
            var b=bubbles[i];
            bool up=Exists(b.Id,owner,Small,out var a)&&a.Active&&a.DamageModel.CurrentHealth>0;
            if(up&&t>=b.Pulse&&t<=b.Until)
            {
                b.Pulse+=hz;
                Skills.Hit(u,b.Center,Rules.SmallRadius,Rules.SmallPulse,pure:true);
            }
            if(up&&t<b.Until){i++;continue;}
            Remove(b.Id,Small);bubbles.RemoveAt(i);
        }
    }
}
