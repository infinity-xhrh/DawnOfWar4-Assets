using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
using Burst=KingArt.BattleLib.Data.WeaponSharedSimulationData.BurstIntervalEntry;
namespace Kommandos;

internal static class Factory
{
    internal const int Health=2500, Armor=4, Range=32, Seconds=22, Population=5;
    internal const float Cycle=2f, Direct=84f, BlastPerMember=14f, BladePerMinute=3300f;
    internal static volatile bool Active;
    static UnitData unit;
    static StructureData yard;
    static UnitBuildOptionData build;
    static bool broken;

    static IEnumerable<T> Parts<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        foreach(var raw in data._list)if(raw?.TryCast<T>() is T o)yield return o;
    }

    static WeaponSharedData NewWeapon(string template,string key)
    {
        var original=WeaponSharedData.DataByName[template];
        var x=U.Instantiate(original);
        if(x.SimulationData.Pointer==original.SimulationData.Pointer)throw new InvalidDataException("Shared weapon");
        x._identifier=x.name=key;
        x._skirmishOverrides=new SkirmishOverrideCollection();
        x.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        x.SimulationData._cachedCombinedDamageEfficiency=null;
        x.DamageEfficiencies=new();
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.LightInfantry,1.12f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Infantry,1f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.HeavyInfantry,.72f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.LightVehicle,.32f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Vehicle,.18f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.HeavyVehicle,.1f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Monster,.6f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Hero,.72f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Structure,.24f));
        return x;
    }

    // Damage and cone intersection are owned entirely by the native combat
    // simulation. The visual pose never controls a shot or picks a recipient.
    static WeaponSharedData SpeshulShoota()
    {
        if(WeaponSharedData.TryGetData(Shotgun,out var existing))return existing;
        var gun=NewWeapon("wpn_ork_mekboy_kustommegaslugga",Shotgun);
        var fx=WeaponSharedData.DataByName["wpn_ork_shootaboy_shoota"];
        gun.Extensions=WeaponExtensionType.Oriented|WeaponExtensionType.Range|WeaponExtensionType.LineOfSight|
            WeaponExtensionType.SimpleDamage|WeaponExtensionType.AreaOfEffect|
            WeaponExtensionType.DamageEfficiency|WeaponExtensionType.BurstInterval;
        gun.MainWeapon=true;
        gun.VisualWeapon=fx.VisualWeapon;
        gun.SFXAssignment=fx.SFXAssignment;
        gun.EnablingState=CombatState.Standing;
        gun.DisabledInCombatStyle=CombatStyle.Melee;
        gun.MaxRange=Range;gun.CombatRangeOverride=-1;gun.OptimalRange=19;
        gun.AttackConeAngle=90;gun.RotateWhileShooting=true;
        // A primary hit and a single simultaneous scatter cone. Only the
        // primary target receives direct damage, regardless of squad size.
        gun.Damage=Direct;gun.DamagePerMinute=false;gun.ArmorPenetration=4;
        gun.AreaDamageShape=CombatAreaOfEffect.ShapeType.Cone;
        gun.AreaDamageRadius=Range+2;gun.AreaDamageConeAngle=42;
        // IV converts a cone's per-minute value to damage per simulation tick,
        // even for non-DPM weapons. This one emits a single tick per shot.
        gun.AreaBlastDamage=BlastPerMember*SimulationConversionUtil.SecondsToTicks(60);
        gun.LimitAreaRadiusToTarget=false;
        gun.AreaDamageTarget=CombatAreaOfEffect.AffiliationType.Enemies;
        gun.ChargeDuration=0;gun.CooldownDuration=Cycle;gun.CooldownDurationRandomness=0;
        var pattern=gun.BurstIntervalV2;
        if(pattern.Count!=2)throw new InvalidDataException("Unexpected shot pattern");
        gun.BurstIntervalV2=new();
        gun.BurstIntervalV2.Add(new Burst{Type=pattern[0].Type,Min=0,Max=0,Barrels="0",SFXCollectionIndex=0});
        gun.BurstIntervalV2.Add(new Burst{Type=pattern[1].Type,Min=Cycle,Max=Cycle,Barrels="",SFXCollectionIndex=0});
        gun.RandomizeBurstEntryOnReset=false;
        gun.Register();
        var d=gun.SimulationData;
        Info($"Speshul Shoota {d.AreaDamageShape} {d.AreaDamageTarget} direct={d.Damage} base pellet={BlastPerMember} raw={d.AreaBlastDamage} radius={d.AreaDamageRadius} angle={d.AreaDamageConeAngle} range={d.MaxRange}");
        if(d.AreaOfEffect==null || d.AreaDamageShape!=CombatAreaOfEffect.ShapeType.Cone ||
            d.AreaDamageTarget!=CombatAreaOfEffect.AffiliationType.Enemies || d.MaxRange!=Range || d.Damage!=Direct)
            throw new InvalidDataException("Shotgun data");
        // Keep the cone strictly splash-only. Direct damage belongs to
        // SimpleDamage, which applies the same armour checks as native guns.
        d.AreaOfEffect._impactDamage=0;
        return gun;
    }

    static WeaponSharedData Bayonet()
    {
        if(WeaponSharedData.TryGetData(Blade,out var existing))return existing;
        var knife=NewWeapon("wpn_ork_shootaboy_choppa",Blade);
        knife.Damage=BladePerMinute;knife.ArmorPenetration=4;knife.DamagePerMinute=true;
        knife.Register();
        return knife;
    }

    static void Define()
    {
        var stock=UnitData.DataByName[Stock];
        var boy=stock.Models[0].Model;
        var u=U.Instantiate(stock);
        var m=U.Instantiate(boy);
        var s=u.SimulationData;
        if(s.Pointer==stock.SimulationData.Pointer || u.Models[0].Pointer==stock.Models[0].Pointer ||
           m.SimulationData.Pointer==boy.SimulationData.Pointer || m.UnitySystemData.Pointer==boy.UnitySystemData.Pointer ||
           u.UnitySystemData.Pointer==stock.UnitySystemData.Pointer)
            throw new InvalidDataException("Shared infantry data");
        m._identifier=m.name=Boy;
        m.ShowInArmyPainter=false;
        m.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        m.SimulationData._maxHealth=Health;
        m.SimulationData.BodyRadius=.95f;
        m.SimulationData.BodyMass=5;
        m.HoveredWidth=m.HoveredLenght=3.8f;
        var weapons=Parts<WeaponData>(m.UnitySystemData).ToArray();
        if(weapons.Length!=3 || Parts<WeaponData>(boy.UnitySystemData).Any(x=>weapons.Any(y=>y.Pointer==x.Pointer)))
            throw new InvalidDataException("Unexpected Ork weapons");
        var main=weapons.Single(x=>x.Name=="Shoota");
        var melee=weapons.Single(x=>x.Name=="Choppa");
        m.UnitySystemData._list.Remove(weapons.Single(x=>x.Name=="Shoota Moving").Cast<IAbstractSystemData>());
        main.WeaponSharedData=SpeshulShoota();
        main.VisualRangeWeapon=main.WeaponSharedData.VisualWeapon;
        melee.WeaponSharedData=Bayonet();
        main.CanBeSharedWithOtherMembers=melee.CanBeSharedWithOtherMembers=false;
        // IV sums these per-model ratings as the squad gains members.
        m.UIBalancingData=new UIBalancingData{
            LightInfantryMinDamage=150,LightInfantryMaxDamage=190,HeavyInfantryMinDamage=95,HeavyInfantryMaxDamage=130,
            VehicleMinDamage=25,VehicleMaxDamage=45,StructureMinDamage=30,StructureMaxDamage=50};

        u._identifier=u.name=UnitKey;
        u.Models[0].Model=m;u.Models[0].Amount=1;
        // StructureTransitSystem looks this up at queue completion. Retain
        // the actual exit archetype separately from the new unit identifier.
        u.BaseUnitIdentifier=stock.BaseUnitIdentifier;
        CheckExit(u);
        u.GameplayTags=new();u.SpawnlordTags=new();
        var advanced=UnitData.DataByName["unit_ork_flashgitz_snazzgun_default"];
        foreach(var tag in advanced.GameplayTags)
            if(tag.classRef.Contains("+Phase_Mid,") || tag.classRef.Contains("+Set_AdvancedBoyUnits,"))u.GameplayTags.Add(tag);
        foreach(var tag in stock.GameplayTags)
            if(tag.classRef.Contains("+Type_Infantry,") || tag.classRef.Contains("+Role_AntiInfantry,") ||
               tag.classRef.Contains("+Flag_Biological,"))u.GameplayTags.Add(tag);
        if(u.GameplayTags.Count!=5)throw new InvalidDataException("Unexpected Ork tags");
        s._rangedCombatRange=Range;s.RelativeAttackRange=-3;s._armor=Armor;
        s._firstDeathHealthPercent=50;s.VisionRange=82;
        s.DefaultStyle=CombatStyle.Ranged;s.IsMeleeSpecialist=true;
        s._rating=9;s.RatingForSkirmish=9;s._requisitionUpkeep=24;

        // Native distance-based infiltration, same system as IV's Infiltrators.
        var combat=Parts<KingArt.Data.CombatData>(u.UnitySystemData).Single().SimulationData;
        var pop=Parts<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
        var skills=Parts<UpgradeSlotsData>(u.UnitySystemData).Single();
        var ui=Parts<UIEntityData>(u.UnitySystemData).Single();
        if(combat.Pointer==Parts<KingArt.Data.CombatData>(stock.UnitySystemData).Single().SimulationData.Pointer ||
           pop.Pointer==Parts<PopulationCostOptionData>(stock.UnitySystemData).Single().SimulationData.Pointer ||
           skills.Pointer==Parts<UpgradeSlotsData>(stock.UnitySystemData).Single().Pointer ||
           ui.Pointer==Parts<UIEntityData>(stock.UnitySystemData).Single().Pointer)
            throw new InvalidDataException("Shared systems");
        combat.InvisibleRange=36;combat.ConcealedRange=16;combat.ConcealedIncomingDamageModifier=-.3f;
        pop._amount=Population;pop._skirmishOverrides=new SkirmishOverrideCollection();
        Expansions.Configure(skills,Parts<UpgradeSlotsData>(stock.UnitySystemData).Single());
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
        ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
        ui.SubFactionOverrides?.Clear();
        ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
        m.Register();u.Register();
        if(!UnitSimulationData.HasEntry(UnitKey) || s.GetMaxHealth()!=Health || s.GetDefaultModelIdentifier()!=Boy ||
           WeaponSimulationData.AllEntries(Boy).Count!=2 || stock.Models[0].Amount!=10 ||
           boy.SimulationData.MaxHealth!=120 || Parts<KingArt.Data.CombatData>(stock.UnitySystemData).Single().SimulationData.InvisibleRange!=-1)
            throw new InvalidDataException("Kommando registration failed");
        Info($"Registered {UnitKey} model={s.GetDefaultModelIdentifier()} hp={s.GetMaxHealth()} camouflage={combat.InvisibleRange}/{combat.ConcealedRange}");
        unit=u;
    }

    static void CheckExit(UnitData u)
    {
        string key=u.BaseUnitIdentifier;
        if(string.IsNullOrEmpty(key) || !UnitData.DataByName.TryGetValue(key,out var template) ||
           template==null || template.Models==null || template.Models.Count==0 || template.Models[0]?.Model==null)
            throw new InvalidDataException("Unresolved infantry exit "+key);
    }

    internal static void Start(int[] seats)
    {
        if(broken||seats.Length==0)return;
        try
        {
            if(unit==null||!UnitSimulationData.HasEntry(UnitKey))Define();else CheckExit(unit);
            yard=StructureData.DataByName[Yard];
            var src=Parts<UnitBuildOptionData>(yard.UnitySystemData).Single(x=>x.UnitIdentifier==Stock);
            if(Parts<UnitBuildOptionData>(yard.UnitySystemData).Any(x=>x.UnitIdentifier==UnitKey))
                throw new InvalidDataException("Duplicate Kommando option");
            var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
            var sim=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
            b.SimulationData=sim;b.Id="0c8fff6a-e3ce-4aed-bd96-eefa64cb5671";b.Unit=unit;sim.UnitIdentifier=UnitKey;
            b.Conditions=new ConditionDataList();b.AlwaysHide=false;b.HideIfConditionsFail=false;
            sim._skirmishOverrides=new SkirmishOverrideCollection();
            sim._buildTime=Seconds;sim._cachedCombinedBuildCost=null;
            sim._buildCost=new ResourceCost[]{new(ResourceType.Requisition,260),new(ResourceType.Power,25),new(ResourceType.Waaagh,10)};
            sim.SpawnsBuildingInsteadOfUnit=false;
            int n=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
            build=b;yard.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
            b.Register(yard.SimulationData.SystemData,Yard);
            if(UnitBuildOptionSimulationData.AllEntries(Yard).Count==n)sim.Register(Yard);
            if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=n+1 || b.UnitIdentifier!=UnitKey ||
               src.UnitIdentifier!=Stock || sim.BuildTime!=Seconds || sim.BuildCost.Length!=3)
                throw new InvalidDataException("Barracks registration failed");
            Expansions.Begin(seats);
            Active=true;
            Info($"Barracks {n} -> {n+1} for Orks {string.Join(",",seats)}");
        }
        catch{broken=true;Stop();throw;}
    }

    internal static void Stop()
    {
        Active=false;
        Expansions.Clear();
        try
        {
            if(build==null)return;
            yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
            yard.SimulationData.SystemData.Remove(build.SimulationData);
            UnitBuildOptionSimulationData.DataByOwner.Remove(Yard,build.SimulationData);
            UnitBuildOptionData.DataByIdentifier.Remove(Yard,build);
            Info("Restored barracks "+UnitBuildOptionSimulationData.AllEntries(Yard).Count);
        }
        catch(Exception e){broken=true;Msg.LogError(e);}
        finally{build=null;yard=null;Fleet.Clear();Portrait.Clear();}
    }
}
