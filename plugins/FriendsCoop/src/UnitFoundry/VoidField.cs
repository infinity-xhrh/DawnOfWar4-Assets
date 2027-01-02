using UnityEngine;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Spatial;
using KingArt.BattleLib.Entities;
using KingArt.Data;
using KingArt.Utils.Geometry;
using Assets.Code.Entities.Shielding;
using Vectrics;
using U = UnityEngine.Object;

namespace UnitFoundry;

internal static class VoidField
{
    internal const string Key = "shi_ork_morkanaut_mobile_10000";
    const int Capacity = 10000;
    internal const float Radius = 40f;
    static ShieldedAreaData source;
    static readonly System.Collections.Concurrent.ConcurrentDictionary<int,ShieldedAreaId> owners=new();
    internal static bool GetId(int owner,out ShieldedAreaId id)=>owners.TryGetValue(owner,out id);
    static readonly System.Collections.Concurrent.ConcurrentQueue<int> requests = new();
    static readonly Dictionary<int,int> pending = new();
    static readonly List<int> ownerOrder=new();
    static int previousTick=int.MinValue;
    static bool announced;
    static bool failed;
    internal static void Register()
    {
        if (source != null) return;
        var original = ShieldedAreaData.DataByName["shi_adm_shieldlarge_data"];
        var shield = U.Instantiate(original);
        if (shield.SimulationData.Pointer == original.SimulationData.Pointer)
            throw new InvalidOperationException("Shield stats must be private to Morkanauts");
        shield.name = Key;
        shield._identifier = Key;
        var stats = shield.SimulationData;
        stats.MaxHealth = Capacity;
        stats.Damageable = true;
        stats.BlockUnits = false;
        stats.Radius = Radius;
        shield.Register();
        source = shield;
        Plugin.Msg.LogInfo($"Mobile shield {stats.Identifier} HP {stats.MaxHealth}, radius {stats.Radius}, delay {stats.RecoveryDelaySeconds}, regeneration {stats.RecoveryPerSecond}, restart {stats.ReactivationHealthRatio}.");
    }

    internal static void Reset()
    {
        try{CleanShield.Clear();}catch(Exception e){Plugin.Msg.LogWarning("Shield view cleanup: "+e);}
        ownerOrder.Clear();
        requests.Clear();
        pending.Clear();
        owners.Clear();
        previousTick = int.MinValue;
        failed = announced = false;
    }

    internal static void Request(int id)
    {
        if(Forge.Active && id>0)requests.Enqueue(id);
    }
    internal static void Spawned(Unit unit)
    {
        if(Forge.Active && (unit.Identifier==Forge.M || unit.OriginalIdentifier==Forge.M))Request(unit.EntityId);
    }
    static bool Owns(Unit unit) => !unit.IsMarkedForDelayedDeath &&
        (unit.Identifier==Forge.M || unit.OriginalIdentifier==Forge.M);

    // Only simulation events enqueue owners. Use the simulation tick parameter, never rendering frames.
    internal static void Tick(Battle battle,int tick)
    {
        if(!Forge.Active || failed || battle==null || tick==previousTick)return;
        try
        {
            previousTick=tick;
            var units=battle._unitSystem;
            var system=battle._combatSystem?.Shielding;
            if(units==null || system==null)return;
            if(!announced){
                announced=true;
                Plugin.Msg.LogInfo($"Shield simulation online at tick {tick}.");
            }
            // Recover missed native spawn hooks / loaded entities from the simulation alone.
            if(tick%90==1 && battle._battleSetup?.Slots!=null)
            {
                var seats=new SortedSet<int>();
                foreach(var s in battle._battleSetup.Slots)if(s!=null)seats.Add((int)s.BattleSlotId);
                foreach(int n in seats)
                {
                    var seat=(KingArt.BattleLib.Factions.BattleSlotId)n;
                    if(units.GetUnitCountForBattleSlotWithIdentifier(seat,Forge.M)<=0)continue;
                    if(!units.TryGetUnitsForBattleSlot(seat,out var list) || list==null)continue;
                    for(int i=0;i<list.Count;i++){
                        var unit=units.GetUnit(list[i]);
                        if(unit!=null && Owns(unit) && !owners.ContainsKey(unit.EntityId))Request(unit.EntityId);
                    }
                }
            }
            while(requests.TryDequeue(out var id))
                if(!owners.ContainsKey(id))pending.TryAdd(id,90);
            if(pending.Count>0)foreach(int id in pending.Keys.OrderBy(x=>x).ToArray())
            {
                if(!units.TryGetUnit(id,out Unit owner) || !Owns(owner))
                {
                    if(pending[id]==90)Plugin.Msg.LogWarning($"Shield waiting for owner {id}: {owner?.Identifier} / {owner?.OriginalIdentifier}");
                    if(--pending[id]<=0)pending.Remove(id);
                    continue;
                }
                Skills.Join(id);
                var key=ShieldedAreaId.Invalid;
                if(system._shieldedAreasByOwnerId.TryGetValue(id,out var existing))
                    foreach(var other in existing)
                        if(system._shieldedAreas.TryGetActive(other,out var a) && a.DataIdentifier==Key)
                        {key=other;break;}
                if(key==ShieldedAreaId.Invalid)
                    key=system.RegisterShieldedArea(owner.Position,Key,id);
                if(key==ShieldedAreaId.Invalid || !system._shieldedAreas.TryGetActive(key,out var active)){
                    if(pending[id]==90)Plugin.Msg.LogWarning($"Shield registration unavailable for {id} at {tick}");
                    if(--pending[id]<=0)pending.Remove(id);
                    continue;
                }
                owners[id]=key;
                pending.Remove(id);
                Plugin.Msg.LogInfo($"Shield linked to unit {id} at tick {tick}, active={active.Active}, HP {active.DamageModel?.CurrentHealth}/{active.DamageModel?.MaxHealth}, area {(int)key}, radius {active.Radius}.");
            }
            if(owners.Count==0)return;
            ownerOrder.Clear();
            ownerOrder.AddRange(owners.Keys);
            ownerOrder.Sort();
            foreach(int ownerId in ownerOrder)
            {
                var areaId=owners[ownerId];
                if(!system._shieldedAreas.TryGetActive(areaId,out var area) ||
                   area.OwnerEntityId!=ownerId || area.DataIdentifier!=Key){
                    owners.TryRemove(ownerId,out _);continue;
                }
                if(!units.TryGetUnit(ownerId,out Unit owner) || !Owns(owner)){
                    system.UnRegisterShieldedArea(areaId);owners.TryRemove(ownerId,out _);continue;
                }
                var center=owner.Position;
                var position=area.Position;
                if(position.X!=center.X || position.Y!=center.Y)area.Position=center;
                var spatial=battle._spatialSystem;
                if(spatial!=null && spatial.TryGetSpatialState(area.EntityId,out SpatialModelId model,out Vector2D previous,out float radius) &&
                   (previous.X!=center.X || previous.Y!=center.Y))
                    spatial.SetPosition(model,center);
            }
        }
        catch(Exception ex){
            failed=true;
            Plugin.Msg.LogError("Mobile shield simulation failure: "+ex);
        }
    }
}

[HarmonyPatch(typeof(KingArt.BattleLib.Combat.UnitSystem),nameof(KingArt.BattleLib.Combat.UnitSystem.CreateVehicle))]
static class MorkVehicleBirth
{
    static void Postfix(KingArt.BattleLib.Entities.Vehicle __result)
    {
        if(Forge.Active && __result!=null && __result.Identifier==Forge.V)
            VoidField.Request(__result.UnitEntityId);
    }
}
[HarmonyPatch(typeof(Unit),nameof(Unit.FinishedSpawning))]
static class MorkShieldBirth
{
    static void Postfix(Unit __instance) => VoidField.Spawned(__instance);
}
[HarmonyPatch(typeof(Unit),nameof(Unit.FinishDeserialization))]
static class MorkShieldRestore
{
    static void Postfix(Unit __instance) => VoidField.Spawned(__instance);
}
[HarmonyPatch(typeof(Battle),nameof(Battle.ComputeTick))]
static class MorkShieldAdvance
{
    static void Prefix(Battle __instance,int __0)
    {
        if(!Forge.Active)return;
        VoidField.Tick(__instance,__0);
        Skills.Tick(__instance,__0);
    }
}

[HarmonyPatch(typeof(ShieldingSystemService), nameof(ShieldingSystemService.Update))]
static class MorkShieldView
{
    static void Prefix(ShieldingSystemService __instance)
    {
        if(!Forge.Active || __instance._shieldedAreas==null)return;
        foreach(var rig in Hangar.ActiveModels)
        {
            if(!rig.TryCenter(out var center))continue;
            var frame=Skills.View(rig.Owner);
            if(frame.HP>0 && __instance._shieldedAreas.TryGetValue((ShieldedAreaId)frame.FX.Main,out var kff) &&
               kff._shieldActor!=null && kff.OwnerEntityId==rig.Owner && kff._shieldActor.DataIdentifier==Fields.Main){
                kff.Position=center;
                if(kff.TargetProvider!=null)kff.TargetProvider._sphere=new Sphere(center,kff.Radius);
                if(kff._pooledEffect!=null)kff._pooledEffect.transform.position=center;
            }
            if(!VoidField.GetId(rig.Owner,out var id) ||
               !__instance._shieldedAreas.TryGetValue(id,out var view) || view._shieldActor==null ||
               view._shieldActor.DataIdentifier!=VoidField.Key) continue;
            view.Position=center;
            if(view.TargetProvider!=null)view.TargetProvider._sphere=new Sphere(center,view.Radius);
            // Pooled effect placement runs once after the native view update.
        }
    }
    static void Postfix(ShieldingSystemService __instance)
    {
        Registry.Tick("shield service");
        if(!Forge.Active || __instance._shieldedAreas==null)return;
        foreach(var rig in Hangar.ActiveModels)
        {
            if(!rig.TryCenter(out var center))continue;
            var frame=Skills.View(rig.Owner);
            if(frame.HP>0 && __instance._shieldedAreas.TryGetValue((ShieldedAreaId)frame.FX.Main,out var kff) &&
               kff._shieldActor!=null && kff.OwnerEntityId==rig.Owner && kff._shieldActor.DataIdentifier==Fields.Main){
                kff.Position=center;
                if(kff.TargetProvider!=null)kff.TargetProvider._sphere=new Sphere(center,kff.Radius);
                if(kff._pooledEffect!=null)kff._pooledEffect.transform.position=center;
            }
            if(!VoidField.GetId(rig.Owner,out var id) ||
               !__instance._shieldedAreas.TryGetValue(id,out var view) || view._shieldActor==null ||
               view._shieldActor.DataIdentifier!=VoidField.Key) continue;
            CleanShield.Sync(view,center);
        }
    }
}
