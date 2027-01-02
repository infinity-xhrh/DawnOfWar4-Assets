using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
namespace Tankbustas;

static class Factory {
 internal const int BoyHealth=200, InitialSize=6, Range=52, RocketAP=9;
 internal static readonly string[] Expansions={"upg_ork_tankbustas_moremodels_1","upg_ork_tankbustas_moremodels_2"};
 internal static string ExpansionName(int tier)=>tier==0?"坦爆小子扩编 I":"坦爆小子扩编 II";
 internal static volatile bool Active;
 static UnitData mob;
 static StructureData yard;
 static UnitBuildOptionData build;
 static bool broken;
 static int[] orkSeats=Array.Empty<int>();
 static bool optionsReady;
 static IEnumerable<T> Parts<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase {
  foreach(var raw in data._list)if(raw?.TryCast<T>() is T o)yield return o;
 }
 static WeaponSharedData Launcher(){
  if(WeaponSharedData.TryGetData(Rokkit,out var existing))return existing;
  var src=WeaponSharedData.DataByName["wpn_ork_meganob_rokkitlauncha"];
  var gun=U.Instantiate(src);
  var shell=U.Instantiate(src.Projectile);
  var ps=shell.SimulationData;
  if(gun.SimulationData.Pointer==src.SimulationData.Pointer||ps.Pointer==src.Projectile.SimulationData.Pointer)throw new InvalidDataException("Shared rokkit");
  shell._identifier=shell.name="prjctl_ork_tankbusta_rokkit";
  ps._skirmishOverrides=new SkirmishOverrideCollection();
  // Focus the increase on the vehicle struck. Retain the small anti-infantry splash.
  ps._impactDamage=64;ps._blastDamage=9;ps._armorPenetration=RocketAP;ps.ImpactRadius=2.4f;
  ps._damageEfficiencies=new();ps._cachedCombinedDamageEfficiencies=null;
  void Against(Tag type,float factor)=>ps._damageEfficiencies.Add(new DamageEfficiencyEntry(type,factor));
  Against(Tag.LightInfantry,.22f);Against(Tag.Infantry,.28f);Against(Tag.HeavyInfantry,.52f);
  Against(Tag.LightVehicle,1.1f);Against(Tag.Vehicle,1.2f);Against(Tag.HeavyVehicle,1.25f);
  Against(Tag.Monster,.9f);Against(Tag.Hero,.5f);Against(Tag.Structure,.7f);
  shell.Register();
  gun._identifier=gun.name=Rokkit;
  gun._skirmishOverrides=new SkirmishOverrideCollection();
  gun.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  gun.Projectile=shell;gun.MainWeapon=true;gun.ArmorPenetration=RocketAP;
  gun.MaxRange=gun.CombatRangeOverride=Range;gun.AttackConeAngle=90;
  // The native launcher uses BurstIntervalV2 for the sustained rate of fire.
  // A single fixed delay keeps the full recoil / reload clip between volleys.
  gun.CooldownDuration=3.125f;gun.ChargeDuration=.65f;
  var pulse=gun.BurstIntervalV2[0];
  if(pulse.Pointer==src.BurstIntervalV2[0].Pointer)throw new InvalidDataException("Shared burst interval");
  pulse.Min=pulse.Max=3.125f;
  gun.HideBarrelMeshes=false;gun.HideBarrelMesh=new();
  gun.Register();
  Info($"Rokkit {shell.Identifier} impact={ps.ImpactDamage} blast={ps.BlastDamage} AP={ps.ArmorPenetration} efficiencies={ps.DamageEfficiencies.Count} range={gun.SimulationData.MaxRange}");
  return gun;
 }
 // Preserve the native veterancy checks and slot tags from the private Shoota
 // clone. Each single-use upgrade adds this unit's default rocket infantry.
 static void ConfigureExpansions(UnitData unit,UnitData stock){
  static UpgradeSlotData Find(UpgradeSlotsData owner,string name){
   foreach(var entry in owner.UpgradeSlots._list)if(entry.SlotTag==name)return entry;
   throw new InvalidDataException("Missing Ork expansion slot "+name);
  }
  static T Only<T>(Il2CppSystem.Collections.Generic.List<T> entries){
   if(entries.Count!=1)throw new InvalidDataException("Unexpected expansion data");
   return entries[0];
  }
  var data=Parts<UpgradeSlotsData>(unit.UnitySystemData).Single();
  var original=Parts<UpgradeSlotsData>(stock.UnitySystemData).Single();
  if(data.Pointer==original.Pointer)throw new InvalidDataException("Shared upgrade slots");
  var slots=new UpgradeSlotList();
  for(int tier=0;tier<2;tier++){
   var tag=tier==0?"moremodels":"moremodels2";
   var slot=Find(data,tag);
   var source=Find(original,tag);
   var option=Only(slot.AvailableUpgradeOptions._list);
   var stockOption=Only(source.AvailableUpgradeOptions._list);
   var level=Only(option.UpgradeConditions._list).Cast<HasVeterancyLevelConditonData>().SimulationData.Level;
   if(option.Pointer==stockOption.Pointer||slot.SlotType!=UpgradeSlotType.Single||slot.IgnoreUpgradeActions||
      level!=(tier+1)*3||option.Upgrade.Identifier!="upg_ork_shootaboy_"+tag)
    throw new InvalidDataException("Unexpected Ork expansion slot "+tag);
   var key=Expansions[tier];
   if(!UpgradeData.DataByName.TryGetValue(key,out var upgrade)){
    var template=option.Upgrade;
    upgrade=U.Instantiate(template);
    var sim=upgrade.SimulationData;
    var add=Only(upgrade.UpgradeEffects._list).Cast<AddDefaultModelToUnitActionConfigData>();
    var old=Only(template.UpgradeEffects._list).Cast<AddDefaultModelToUnitActionConfigData>();
    if(sim.Pointer==template.SimulationData.Pointer||add.Pointer==old.Pointer||add.SimulationData.Pointer==old.SimulationData.Pointer)
     throw new InvalidDataException("Shared Ork expansion action");
    upgrade.name=upgrade._identifier=key;
    upgrade.DisplayName=ExpansionName(tier);
    upgrade.LocaKeyNameOverride=upgrade.LocaKeyDescriptionOverride=key;
    sim._skirmishOverrides=new SkirmishOverrideCollection();
    sim._upgradeTime=10;
    sim._cachedCombinedUpgradeCosts=null;
    sim._upgradeCost=new ResourceCost[]{new(ResourceType.Requisition,90)};
    sim.RatingForSkirmishMultiplier=tier==0?8f/6f:10f/8f;
    add.Id=tier==0?"e80bdae9-78b3-46cd-aa67-331754c2578f":"7fd24cd8-72b6-45ca-90f1-af3fa4585227";
    add.SimulationData.Amount=2;
    upgrade.Register();
   }
   if(upgrade.SimulationData.SlotTag!=tag||
      Only(upgrade.UpgradeEffects._list).Cast<AddDefaultModelToUnitActionConfigData>().SimulationData.Amount!=2)
    throw new InvalidDataException("Invalid expansion "+key);
   option.Upgrade=upgrade;
   slots._list.Add(slot);
   Info($"Expansion {key} at level {level} adds 2");
  }
  data.UpgradeSlots=slots;
 }
 static void Define(){
  var stock=UnitData.DataByName[Stock];var boy=stock.Models[0].Model;
  var u=U.Instantiate(stock);var m=U.Instantiate(boy);
  var s=u.SimulationData;
  if(s.Pointer==stock.SimulationData.Pointer||u.Models[0].Pointer==stock.Models[0].Pointer||
     m.SimulationData.Pointer==boy.SimulationData.Pointer||m.UnitySystemData.Pointer==boy.UnitySystemData.Pointer||
     u.UnitySystemData.Pointer==stock.UnitySystemData.Pointer)throw new InvalidDataException("Shallow mob copy");
  m.name=m._identifier=Boy;
  m.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  m.SimulationData._maxHealth=BoyHealth;
  m.ShowInArmyPainter=false;
  var mounts=Parts<WeaponData>(m.UnitySystemData).ToArray();
  if(mounts.Length!=3||Parts<WeaponData>(boy.UnitySystemData).Any(x=>mounts.Any(y=>y.Pointer==x.Pointer)))throw new InvalidDataException("Unexpected weapon mount");
  var main=mounts.Single(x=>x.Name=="Shoota");
  var moving=mounts.Single(x=>x.Name=="Shoota Moving");
  m.UnitySystemData._list.Remove(moving.Cast<IAbstractSystemData>());
  main.WeaponSharedData=Launcher();main.VisualRangeWeapon=main.WeaponSharedData.VisualWeapon;
  main.CanBeSharedWithOtherMembers=false;
  m.UIBalancingData=new UIBalancingData{
   LightInfantryMinDamage=4,LightInfantryMaxDamage=6,HeavyInfantryMinDamage=8,HeavyInfantryMaxDamage=12,
   VehicleMinDamage=21,VehicleMaxDamage=26,StructureMinDamage=12,StructureMaxDamage=15};
  u._identifier=u.name=UnitKey;u.Models[0].Model=m;u.Models[0].Amount=InitialSize;
  // The Shoota Boy carries skirmish starter tags. Preserve the game's scripted
  // starting army and register this mob only as a production option.
  // StructureTransitSystem resolves the base through UnitData.DataByName when
  // the queue reaches zero. This is a reference to the stock exit template,
  // independent of this squad's own ID, membership, armament and spawn tags.
  u.BaseUnitIdentifier=stock.BaseUnitIdentifier;
  CheckExit(u);
  var heavy=UnitData.DataByName["unit_ork_flashgitz_snazzgun_default"];
  u.GameplayTags=new();u.SpawnlordTags=new();
  foreach(var tag in heavy.GameplayTags)if(!tag.classRef.Contains("Set_EarlyShootas"))u.GameplayTags.Add(tag);
  s._rangedCombatRange=Range;s.RelativeAttackRange=-5;s._armor=2;s._firstDeathHealthPercent=83.33f;
  s.DefaultStyle=CombatStyle.Ranged;s.IsMeleeSpecialist=false;
  s._rating=6;s.RatingForSkirmish=6;s._requisitionUpkeep=26;
  var pop=Parts<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
  pop._amount=6;pop._skirmishOverrides=new SkirmishOverrideCollection();
  ConfigureExpansions(u,stock);
  var ui=Parts<UIEntityData>(u.UnitySystemData).Single();
  ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
  ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
  ui.SubFactionOverrides?.Clear();
  ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
  m.Register();u.Register();
  Info($"Mob {UnitKey} hp={s.GetMaxHealth()} model={s.GetDefaultModelIdentifier()} weapons={WeaponSimulationData.AllEntries(Boy).Count}");
  if(!UnitSimulationData.HasEntry(UnitKey)||s.GetMaxHealth()!=BoyHealth*InitialSize||s.Armor!=2||s.RangedCombatRange!=Range||s.GetDefaultModelIdentifier()!=Boy||
     WeaponSimulationData.AllEntries(Boy).Count!=2||stock.Models[0].Amount!=10||boy.SimulationData.MaxHealth!=120)
   throw new InvalidDataException("Tankbusta registration failed");
  mob=u;
 }
 static void CheckExit(UnitData unit){
  var key=unit.BaseUnitIdentifier;
  if(string.IsNullOrEmpty(key)||!UnitData.DataByName.TryGetValue(key,out var template)||
     template==null||template.Models==null||template.Models.Count==0||template.Models[0]?.Model==null)
   throw new InvalidDataException("Unresolved infantry exit template "+key);
  Info($"Exit template {key} -> {template.Models[0].Model.Identifier}");
 }
 // The simulation creates its per-seat upgrade catalog after SetupBattle.
 // Supply both options once, in the same order on every peer.
 [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
 static class EnableExpansions {
  static void Postfix(){
   if(!Active||optionsReady||Battle.UpgradeSystem==null)return;
   optionsReady=true;
   foreach(int seat in orkSeats)foreach(string key in Expansions)
    Battle.UpgradeSystem.SetUpgradeOptionStatus((BattleSlotId)seat,key,UpgradeOptionModel.UpgradeOptionStatus.Visible,UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
   Info("Expansion options enabled for Ork slots "+string.Join(",",orkSeats));
  }
 }
 internal static void Start(int[] seats){
  if(broken)return;
  try{
   if(mob==null||!UnitSimulationData.HasEntry(UnitKey))Define();else CheckExit(mob);
   yard=StructureData.DataByName[Yard];
   var src=Parts<UnitBuildOptionData>(yard.UnitySystemData).Single(x=>x.UnitIdentifier==Stock);
   if(Parts<UnitBuildOptionData>(yard.UnitySystemData).Any(x=>x.UnitIdentifier==UnitKey))throw new InvalidDataException("Duplicate mob");
   var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
   var sim=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
   b.SimulationData=sim;b.Id="b6d8343a-cc48-4874-94be-3e63beb090b4";b.Unit=mob;sim.UnitIdentifier=UnitKey;
   b.Conditions=new ConditionDataList();b.AlwaysHide=false;b.HideIfConditionsFail=false;
   sim._skirmishOverrides=new SkirmishOverrideCollection();
   sim._buildTime=21;sim._cachedCombinedBuildCost=null;
   sim._buildCost=new ResourceCost[]{new(ResourceType.Requisition,270),new(ResourceType.Power,30),new(ResourceType.Waaagh,10)};
   sim.SpawnsBuildingInsteadOfUnit=false;
   int n=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
   build=b;yard.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
   b.Register(yard.SimulationData.SystemData,Yard);
   if(UnitBuildOptionSimulationData.AllEntries(Yard).Count==n)sim.Register(Yard);
   if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=n+1||b.UnitIdentifier!=UnitKey||src.UnitIdentifier!=Stock||
      sim.BuildTime!=21||sim.BuildCost.Length!=3)throw new InvalidDataException("Barracks option failed");
   orkSeats=seats;optionsReady=false;
   Active=true;Info($"Barracks {Yard} production {n} -> {n+1}");
  }catch{broken=true;Stop();throw;}
 }
 internal static void Stop(){
  Active=false;optionsReady=false;orkSeats=Array.Empty<int>();
  if(build==null)return;
  try{
   yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
   yard.SimulationData.SystemData.Remove(build.SimulationData);
   UnitBuildOptionSimulationData.DataByOwner.Remove(Yard,build.SimulationData);
   UnitBuildOptionData.DataByIdentifier.Remove(Yard,build);
   Info("Restored barracks "+UnitBuildOptionSimulationData.AllEntries(Yard).Count);
  }catch(Exception e){broken=true;Msg.LogError(e);}
  finally{build=null;yard=null;Fleet.Clear();}
 }
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text {
 static bool Prefix(string __0,ref string __result){
  if(__0==null||!__0.Contains("ork_tankbusta",StringComparison.Ordinal))return true;
  for(int i=0;i<Factory.Expansions.Length;i++)if(__0.Contains(Factory.Expansions[i])){
   __result=__0.Contains("desc")||__0.EndsWith("_text")||__0.EndsWith("_content")?
    "增加 2 名携带火箭发射器的坦爆小子。两次扩编后，小队满编为 10 人。":Factory.ExpansionName(i);
   return false;
  }
  __result=__0.Contains(Rokkit)?"坦爆火箭发射器":__0.EndsWith("_role")?"反载具步兵":
   __0.Contains("desc")?"初始 6 人，3 级和 6 级各可扩编 2 人。停稳后齐射穿甲火箭，擅长摧毁载具，对散兵效果较差。近身时改用砍刀。":"坦爆小子";
  return false;
 }
}
[HarmonyPatch(typeof(ProductionModuleViewModel),nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class Menu{
 static void Postfix(ProductionModuleViewModel __instance){
  if(!Factory.Active||__instance._selectedStructureData?.Identifier!=Yard)return;
  var list=__instance.ProductionUnits;
  for(int i=0;i<list.Count;i++){
   var item=list[i].TryCast<ProductionUnitsViewModel>();
   if(item!=null&&(item.Identifier==UnitKey||item.ProductionOptionActor?.Identifier==UnitKey))
    item.Title=item.ToolTipTitle=item._tooltipTitle="坦爆小子";
  }
 }
}
