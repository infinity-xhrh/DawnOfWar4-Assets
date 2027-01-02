using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
namespace PlagueMarines;

internal static class Factory
{
    internal const int Health=350, Armor=4, Range=38, RocketRange=44, Seconds=36, Population=6;
    internal const int Requisition=500,Power=40, RocketAP=9;
    internal static int[] Seats=Array.Empty<int>();
    internal static volatile bool Active;
    static UnitData unit;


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
        x.Extensions|=WeaponExtensionType.DamageEfficiency;
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.LightInfantry,1.04f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Infantry,1f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.HeavyInfantry,.88f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.LightVehicle,.32f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Vehicle,.18f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.HeavyVehicle,.1f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Monster,.6f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Hero,.72f));
        x.DamageEfficiencies.Add(new DamageEfficiencyEntry(Tag.Structure,.24f));
        return x;
    }

 static WeaponSharedData MissileTube(){
  if(WeaponSharedData.TryGetData(Launcher,out var existing))return existing;
  var src=WeaponSharedData.DataByName["wpn_ork_meganob_rokkitlauncha"];
  var gun=U.Instantiate(src);
  var shell=U.Instantiate(src.Projectile);
  var ps=shell.SimulationData;
  if(gun.SimulationData.Pointer==src.SimulationData.Pointer||ps.Pointer==src.Projectile.SimulationData.Pointer)throw new InvalidDataException("Shared rokkit");
  shell._identifier=shell.name=Missile;
  ps._skirmishOverrides=new SkirmishOverrideCollection();
  // Focus the increase on the vehicle struck. Retain the small anti-infantry splash.
  ps._impactDamage=205;ps._blastDamage=16;ps._armorPenetration=RocketAP;ps.ImpactRadius=2.4f;
  ps._damageEfficiencies=new();ps._cachedCombinedDamageEfficiencies=null;
  void Against(Tag type,float factor)=>ps._damageEfficiencies.Add(new DamageEfficiencyEntry(type,factor));
  Against(Tag.LightInfantry,.22f);Against(Tag.Infantry,.28f);Against(Tag.HeavyInfantry,.52f);
  Against(Tag.LightVehicle,1.1f);Against(Tag.Vehicle,1.2f);Against(Tag.HeavyVehicle,1.25f);
  Against(Tag.Monster,.9f);Against(Tag.Hero,.5f);Against(Tag.Structure,.7f);
  shell.Register();
  gun._identifier=gun.name=Launcher;
  gun._skirmishOverrides=new SkirmishOverrideCollection();
  gun.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  gun.Projectile=shell;gun.MainWeapon=true;gun.ArmorPenetration=RocketAP;
  gun.EnablingState=CombatState.Standing;
  gun.DisabledInCombatStyle=CombatStyle.Melee;
  gun.MaxRange=gun.CombatRangeOverride=RocketRange;gun.AttackConeAngle=90;
  // The native launcher uses BurstIntervalV2 for the sustained rate of fire.
  // A single fixed delay keeps the full recoil / reload clip between volleys.
  gun.CooldownDuration=6f;gun.ChargeDuration=.45f;gun.CooldownDurationRandomness=0;
  var pulse=gun.BurstIntervalV2[0];
  if(pulse.Pointer==src.BurstIntervalV2[0].Pointer)throw new InvalidDataException("Shared burst interval");
  pulse.Min=pulse.Max=6f;
  gun.HideBarrelMeshes=false;gun.HideBarrelMesh=new();
  gun.Register();
  Info($"Launcher {shell.Identifier} impact={ps.ImpactDamage} blast={ps.BlastDamage} AP={ps.ArmorPenetration} efficiencies={ps.DamageEfficiencies.Count} range={gun.SimulationData.MaxRange}");
  return gun;
 }

    static WeaponSharedData Boltgun()
    {
        if(WeaponSharedData.TryGetData(Bolter,out var existing))return existing;
        var gun=NewWeapon("wpn_ork_shootaboy_shoota",Bolter);
        gun.EnablingState=CombatState.Standing|CombatState.Moving;
        gun.DisabledInCombatStyle=CombatStyle.Melee;
        gun.MainWeapon=true;gun.MaxRange=Range;gun.CombatRangeOverride=-1;gun.OptimalRange=26;
        gun.AttackConeAngle=130;gun.RotateWhileShooting=true;
        gun.Damage=930;gun.ArmorPenetration=3;gun.DamagePerMinute=true;
        gun.ChargeDuration=0;gun.CooldownDuration=0;gun.CooldownDurationRandomness=0;
        gun.Register();
        return gun;
    }

    static WeaponSharedData Gauntlet()
    {
        if(WeaponSharedData.TryGetData(Fist,out var existing))return existing;
        var hand=NewWeapon("wpn_ork_shootaboy_choppa",Fist);
        hand.Damage=710;hand.ArmorPenetration=3;hand.DamagePerMinute=true;
        hand.Register();
        return hand;
    }

    static ModelData Marine(ModelData boy,bool heavy)
    {
        var m=U.Instantiate(boy);
        if(m.SimulationData.Pointer==boy.SimulationData.Pointer || m.UnitySystemData.Pointer==boy.UnitySystemData.Pointer)
            throw new InvalidDataException("Shared infantry model");
        m._identifier=m.name=heavy?Gunner:Rifleman;
        m.ShowInArmyPainter=false;m.IsHero=false;m.Shouts=null;
        m.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        m.SimulationData._maxHealth=Health;
        m.SimulationData.BodyRadius=.85f;m.SimulationData.BodyMass=5;
        m.CombatSpeed=m.RunSpeed=3.5f;
        m.HoveredWidth=m.HoveredLenght=3.6f;
        var weapons=Parts<WeaponData>(m.UnitySystemData).ToArray();
        if(weapons.Length!=3 || Parts<WeaponData>(boy.UnitySystemData).Any(x=>weapons.Any(y=>y.Pointer==x.Pointer)))
            throw new InvalidDataException("Unexpected Ork weapons");
        var main=weapons.Single(x=>x.Name=="Shoota");
        var melee=weapons.Single(x=>x.Name=="Choppa");
        m.UnitySystemData._list.Remove(weapons.Single(x=>x.Name=="Shoota Moving").Cast<IAbstractSystemData>());
        main.WeaponSharedData=heavy?MissileTube():Boltgun();
        main.VisualRangeWeapon=main.WeaponSharedData.VisualWeapon;
        melee.WeaponSharedData=Gauntlet();
        main.CanBeSharedWithOtherMembers=melee.CanBeSharedWithOtherMembers=false;
        m.UIBalancingData=heavy?new UIBalancingData{
            LightInfantryMinDamage=10,LightInfantryMaxDamage=20,HeavyInfantryMinDamage=20,HeavyInfantryMaxDamage=30,
            VehicleMinDamage=70,VehicleMaxDamage=92,StructureMinDamage=40,StructureMaxDamage=56}
            :new UIBalancingData{
            LightInfantryMinDamage=28,LightInfantryMaxDamage=35,HeavyInfantryMinDamage=20,HeavyInfantryMaxDamage=28,
            VehicleMinDamage=4,VehicleMaxDamage=8,StructureMinDamage=5,StructureMaxDamage=10};
        m.Register();
        return m;
    }

    static void Define()
    {
        var stock=UnitData.DataByName[Stock];
        var boy=stock.Models[0].Model;
        var u=U.Instantiate(stock);
        var s=u.SimulationData;
        if(s.Pointer==stock.SimulationData.Pointer || u.Models[0].Pointer==stock.Models[0].Pointer ||
           u.UnitySystemData.Pointer==stock.UnitySystemData.Pointer)throw new InvalidDataException("Shared squad");
        u._identifier=u.name=UnitKey;
        u.Models[0].Model=Marine(boy,false);u.Models[0].Amount=3;
        u.Models.Add(new ModelAmount{Model=Marine(boy,true),Amount=1});
        u.BaseUnitIdentifier="";u._DisplayName_k__BackingField="Plague Marines";
        u.GameplayTags=new();u.SpawnlordTags=new();u.AiTags=new();u.ShoutTags=new();u.ShoutIdentifier="";
        u.VeterancyData=u.VeterancyDataSkirmish=null;
        s.Faction=KingArt.BattleLib.Config.Faction.Neutral;s.IsHeroUnit=false;
        s._skirmishOverrides=new SkirmishOverrideCollection();
        foreach(string tag in new[]{"Type_HeavyInfantry","Flag_Biological","Phase_Mid","Role_AntiVehicle"})
            u.GameplayTags.Add(new Rotorz.Games.Reflection.TypeReference("KingArt.BattleLib.Public.Tag+"+tag+", KingArt.BattleLib.Public"));
        s._rangedCombatRange=Range;s.RelativeAttackRange=-3;s._armor=Armor;
        s._firstDeathHealthPercent=75;s.VisionRange=70;s.RetreatSpeed=6;
        s.DefaultStyle=CombatStyle.Ranged;s.IsMeleeSpecialist=false;
        s._rating=10;s.RatingForSkirmish=10;s._requisitionUpkeep=22;
        var combat=Parts<KingArt.Data.CombatData>(u.UnitySystemData).Single().SimulationData;
        var pop=Parts<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
        var skills=Parts<UpgradeSlotsData>(u.UnitySystemData).Single();
        var ui=Parts<UIEntityData>(u.UnitySystemData).Single();
        if(combat.Pointer==Parts<KingArt.Data.CombatData>(stock.UnitySystemData).Single().SimulationData.Pointer ||
           pop.Pointer==Parts<PopulationCostOptionData>(stock.UnitySystemData).Single().SimulationData.Pointer ||
           skills.Pointer==Parts<UpgradeSlotsData>(stock.UnitySystemData).Single().Pointer ||
           ui.Pointer==Parts<UIEntityData>(stock.UnitySystemData).Single().Pointer)
            throw new InvalidDataException("Shared systems");
        combat.Tag=Tag.HeavyInfantry;
        pop._amount=Population;pop._skirmishOverrides=new SkirmishOverrideCollection();
        skills.UpgradeSlots=new UpgradeSlotList();
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
        ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
        ui.SubFactionOverrides?.Clear();
        ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
        u.Register();
        if(!UnitSimulationData.HasEntry(UnitKey) || s.GetMaxHealth()!=Health*4 || s.GetDefaultModelIdentifier()!=Rifleman ||
           WeaponSimulationData.AllEntries(Rifleman).Count!=2 || WeaponSimulationData.AllEntries(Gunner).Count!=2 ||
           stock.Models.Count!=1 || stock.Models[0].Amount!=10 ||
           boy.SimulationData.MaxHealth!=120 || Parts<KingArt.Data.CombatData>(stock.UnitySystemData).Single().SimulationData.InvisibleRange!=-1)
            throw new InvalidDataException("Plague Marine registration failed");
        Info($"Registered {UnitKey} model={s.GetDefaultModelIdentifier()} hp={s.GetMaxHealth()} tag={combat.Tag} loadout=3+1");
        unit=u;
    }

 internal static void Start(){
    if(broken)throw new InvalidDataException("Cannot register a failed definition");
    try{
        int before=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
        if(unit==null||!UnitSimulationData.HasEntry(UnitKey))Define();
        if(unit.Faction!=KingArt.BattleLib.Config.Faction.Neutral||!string.IsNullOrEmpty(unit.BaseUnitIdentifier)
          ||UnitBuildOptionSimulationData.AllEntries(Yard).Count!=before)
            throw new InvalidDataException("Invalid enemy definition "+UnitKey);
        foreach(var item in UnitBuildOptionSimulationData.AllEntries(Yard))
            if(item.UnitIdentifier==UnitKey)throw new InvalidDataException("Unexpected production "+UnitKey);
        Simulation.Define();
        Seats=new[]{5};Active=true;
        Info($"Chaos30 reserve {UnitKey} slot=5 yard={Yard} before={before} after={UnitBuildOptionSimulationData.AllEntries(Yard).Count}");
    }catch{broken=true;Stop();throw;}
 }
 internal static void Stop(){
    Active=false;
    Seats=Array.Empty<int>();Simulation.Clear();Fleet.Clear();Portrait.Clear();
 }
}
