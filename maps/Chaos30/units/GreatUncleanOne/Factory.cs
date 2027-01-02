using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using TypeReference=Rotorz.Games.Reflection.TypeReference;

namespace GreatUncleanOne;

internal static class Factory {
 internal static volatile bool Active;
 static UnitData daemon;


 static bool broken;
 internal static bool Ours(string id)=>id==VehicleKey;
 static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase {
  foreach(var raw in data._list)if(raw?.TryCast<T>() is T o)yield return o;
 }
 static WeaponSharedData Weapon(WeaponSharedData source,string key){
  if(WeaponSharedData.TryGetData(key,out var w))return w;
  w=U.Instantiate(source);
  if(w.SimulationData.Pointer==source.SimulationData.Pointer)throw new InvalidOperationException("Shared weapon data");
  w._identifier=w.name=key;
  w._skirmishOverrides=new SkirmishOverrideCollection();
  w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  // Keep the native melee mount for targeting, reach and the attack command.
  // Only Simulation.Slash applies damage, once at the blade's contact tick.
  w.Damage=0;w.DamagePerSec=0;w.AreaBlastDamage=0;
  w.ArmorPenetration=PlagueRules.SwordPen;
  w.Register();
  return w;
 }
 const int Health=9600, SwordDps=PlagueRules.SwordDps;
 static void Define(){
  var src=UnitData.DataByName[Stock];var donor=UnitData.DataByName["unit_ork_deffdread_melee"].Vehicles[0].Vehicle;
  var u=U.Instantiate(src);var v=U.Instantiate(donor);
  var s=u.SimulationData;var vs=v.SimulationData;
  if(s.Pointer==src.SimulationData.Pointer||vs.Pointer==donor.SimulationData.Pointer||
    u.Vehicles[0].Pointer==src.Vehicles[0].Pointer||u.UnitySystemData.Pointer==src.UnitySystemData.Pointer||
    v.UnitySystemData.Pointer==donor.UnitySystemData.Pointer)throw new Exception("Cloning failed");
  var sourceGuns=Find<WeaponData>(donor.UnitySystemData).ToDictionary(a=>a.Name);
  v.name=v._identifier=VehicleKey;v.BaseVehicleIdentifier="";
  // Keep walker navigation, discard the donor's vehicle explosion, burning wreck and voice.
  v.ShowInArmyPainter=false;v.Shouts=null;
  v.DestructionSetData=null;v.DeathExplosionData=null;
  vs.DestructionSetIdentifier="";vs.DeathExplosionIdentifier="";
  v.CodiConfig=null;v.AlternativeCodiConfig=null;v.TankCodiConfig=null;
  var beast=UnitData.DataByName["unit_ork_alphasquiguniq_default"].Vehicles[0].Vehicle;
  v.Material=beast.Material;v.AudioImpactMaterial=beast.AudioImpactMaterial;
  v.SFXAssignment=beast.SFXAssignment;
  vs._skirmishOverrides=new SkirmishOverrideCollection();
  vs.BodyLength=5.6f;vs.BodyWidth=6.4f;vs.BodyMass=38;vs.BodyToSpacing=2.75f;
  vs.MotionSpeed=4.25f;vs.RotationSpeed=80;vs._maxHealth=Health;
  v.HoveredWidth=8.5f;v.HoveredHeight=9;v.VerticalHitPositionOffset=4.0f;
  v.FallbackColliderCenter=new Vector3(0,4.1f,0);v.FallbackColliderSize=new Vector3(7,8.2f,6);
  var panel=v.UIBalancingData=new UIBalancingData();
  panel.LightInfantryMinDamage=panel.LightInfantryMaxDamage=SwordDps;
  panel.HeavyInfantryMinDamage=panel.HeavyInfantryMaxDamage=SwordDps;
  panel.VehicleMinDamage=panel.VehicleMaxDamage=SwordDps;
  panel.StructureMinDamage=panel.StructureMaxDamage=SwordDps;
  foreach(var w in Find<WeaponData>(v.UnitySystemData).ToArray()){
   if(w.Pointer==sourceGuns[w.Name].Pointer)throw new Exception("Shared mount");
   if(w.Name!="Saw L"){v.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>());continue;}
   w.SimulationData.AimLeftAngle=w.SimulationData.AimRightAngle=180;w.WeaponSharedData=Weapon(w.WeaponSharedData,Sword);w.SimulationData.Enabled=true;
  }
  u.name=u._identifier=UnitKey;u.BaseUnitIdentifier="";
  u.AiTags=new();u.VeterancyData=u.VeterancyDataSkirmish=null;
  s.Faction=Faction.Neutral;s.IsHeroUnit=false;
  u._DisplayName_k__BackingField="Great Unclean One";
  u.ShoutIdentifier="";u.ShoutTags=new();u.SpawnlordTags=new();u.GameplayTags=new();
  foreach(string tag in new[]{"Type_Monster","Flag_Biological","Phase_Late","Role_AllRounder"})
   u.GameplayTags.Add(new TypeReference("KingArt.BattleLib.Public.Tag+"+tag+", KingArt.BattleLib.Public"));
  var combat=Find<KingArt.Data.CombatData>(u.UnitySystemData).Single().SimulationData;
  combat.Tag=DamageModel.DamageModelTag.Monster;combat.Size=DamageModel.ModelSize.Big;
  s.Repairable=false;
  u.Vehicles[0].Vehicle=v;u.Vehicles[0].Amount=1;
  s._skirmishOverrides=new SkirmishOverrideCollection();s._armor=7;s._invulnerabilitySave=0;
  s._rangedCombatRange=7;s.VisionRange=70;s.MeleeCombatRange=7;s.RelativeAttackRange=-4;s.RetreatSpeed=4.25f;
  u.CombatStyleChange=UnitData.DataByName["unit_ork_deffdread_melee"].CombatStyleChange;s.DefaultStyle=CombatStyle.Melee;s.IsMeleeSpecialist=true;s._rating=30;s.RatingForSkirmish=30;s._requisitionUpkeep=70;
  var pop=Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
  pop._amount=18;pop._skirmishOverrides=new SkirmishOverrideCollection();
  Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots=new UpgradeSlotList();
  var ui=Find<UIEntityData>(u.UnitySystemData).Single();
  ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
  ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
  ui.SubFactionOverrides=new();ui.HealthBarVerticalOffset=9.9f;ui.MarkerVerticalOffset=10.25f;
  ui.LocaKeyProfileOverride=UnitKey;
  ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
  Panel.Configure(Find<UpgradeSlotsData>(u.UnitySystemData).Single(),s.Faction,Find<WeaponData>(v.UnitySystemData).Single().WeaponSharedData);
  v.Register();u.Register();
  if(!UnitSimulationData.HasEntry(UnitKey)||s.GetMaxHealth()!=Health||s.Vehicles[0].VehicleDataIdentifier!=VehicleKey||
    WeaponSimulationData.AllEntries(VehicleKey).Count!=1||src.Vehicles[0].Vehicle.Identifier==VehicleKey)
   throw new Exception($"Registration HP={s.GetMaxHealth()} weapons={WeaponSimulationData.AllEntries(VehicleKey).Count}");
  daemon=u;
  Info($"Great Unclean One registered | {Health} HP, {SwordDps} melee DPS, Plague Sword and Bile");
 }
 internal static int[] Seats=Array.Empty<int>();
 internal static void Start(){
    if(broken)throw new InvalidDataException("Cannot register a failed definition");
    try{
        int before=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
        if(daemon==null||!UnitSimulationData.HasEntry(UnitKey))Define();
        if(daemon.Faction!=KingArt.BattleLib.Config.Faction.Neutral||!string.IsNullOrEmpty(daemon.BaseUnitIdentifier)
          ||UnitBuildOptionSimulationData.AllEntries(Yard).Count!=before)
            throw new InvalidDataException("Invalid enemy definition "+UnitKey);
        foreach(var item in UnitBuildOptionSimulationData.AllEntries(Yard))
            if(item.UnitIdentifier==UnitKey)throw new InvalidDataException("Unexpected production "+UnitKey);

        Seats=new[]{5};Active=true;
        Info($"Chaos30 reserve {UnitKey} slot=5 yard={Yard} before={before} after={UnitBuildOptionSimulationData.AllEntries(Yard).Count}");
    }catch{broken=true;Stop();throw;}
 }
 internal static void Stop(){
    Active=false;Panel.Ready=false;
    Seats=Array.Empty<int>();Simulation.Clear();Fleet.Clear();Portrait.Free();
 }
}
