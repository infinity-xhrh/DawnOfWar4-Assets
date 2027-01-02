global using BepInEx;
global using HarmonyLib;
global using KingArt.GameCore;
global using KingArt.GameLib;
global using KingArt.BattleLib.Config;
global using KingArt.BattleLib;
global using KingArt.BattleLib.Data;
global using KingArt.BattleLib.Combat;
global using KingArt.Data;
global using Assets.Code;
global using UnityEngine;
global using U=UnityEngine.Object;
global using Updater=KingArt.GameCore.Internal.ApplicationUpdater.ApplicationUpdateBehaviour;
global using static KillaKans.Plugin;
using BepInEx.Unity.IL2CPP;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using Assets.Code.Data.EntityOrders;
using KingArt.UI.DataBindingItems.InGameHud;

namespace KillaKans;
[BepInPlugin("local.orks.killakans","Killa Kans","1.3.10")]
public sealed class Plugin:BasePlugin {
 public static Func<BattleSetup,bool> FriendBattle { private get; set; }
 internal static bool Approved(BattleSetup setup)=>FriendBattle?.Invoke(setup)==true;
 internal const string UnitKey="unit_ork_killakans_default",Yard="bdg_ork_production3_s1",Stock="unit_ork_deffdread_bigshoota_default",
  Prefix="ork_killakan_",Item="upg_ork_killakans_",Wpn="wpn_ork_killakan_";
 internal static readonly string[] Names={"Dakka","Rokkit","Shokk","Saw","Skorcha","Pair"};
 internal static readonly string[] Labels={"罐头爆破枪·哒咔","火箭发射器","震荡枪","杀戮锯","喷火器","再来两罐！"};
 internal static readonly string[] Hints={
 "一台杀戮罐装备连发爆破枪。适合在中远距离扫射轻步兵。",
 "一台杀戮罐换装火箭发射器，以爆炸弹头打击载具和密集目标。",
 "一台杀戮罐换装震荡枪。蓄能后发射高穿甲脉冲，适合对付重步兵。",
 "一台杀戮罐卸下远程武器，改用高穿甲杀戮锯。命令小队贴近敌人再开锯。",
 "一台杀戮罐换装近距离喷火器，适合烧穿扎堆的步兵。需靠近目标。",
 "一次增加两台装备罐头爆破枪的杀戮罐。满编四台，全队保留两个独立换装位。"};
 internal static readonly string[] Gear=Names.Select(n=>Item+n.ToLowerInvariant()).ToArray();
 internal static string Folder=>Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
 internal static BepInEx.Logging.ManualLogSource Msg;
 internal static void Info(object o)=>Msg.LogInfo(o);
 public override void Load(){
  Msg=Log;new Harmony("local.orks.killakans").PatchAll(typeof(Plugin).Assembly);
  Info("Killa Kans ready. Private matches require Coop Gate Compat 2.2.10.");
 }
}
internal static class Factory {
 const int KanHealth=2100, InitialSize=2, Range=50;
 static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase{
  foreach(var item in data._list)if(item?.TryCast<T>() is T obj)yield return obj;
 }
 static UnitData unit;
 static StructureData yard;
 static UnitBuildOptionData build;
 internal static volatile bool Active;
 static bool failed;
 static BattleSlotId[] slots;
 static bool ready;
 internal static bool Ours(string name)=>name!=null&&name.StartsWith(Prefix,StringComparison.Ordinal);
 static ResourceCost[] Cost(int r,int p,int w=0){
  var arr=new List<ResourceCost>{new(ResourceType.Requisition,r)};
  if(p>0)arr.Add(new(ResourceType.Power,p));
  if(w>0)arr.Add(new(ResourceType.Waaagh,w));
  return arr.ToArray();
 }
 static WeaponSharedData Gun(WeaponData mount,string key,int damage,int ap,float range=-1){
  string id=Wpn+key;
  if(WeaponSharedData.TryGetData(id,out var known))return known;
  var src=mount.WeaponSharedData;
  var gun=U.Instantiate(src);
  if(gun.SimulationData.Pointer==src.SimulationData.Pointer)throw new Exception("Shared weapon");
  gun.name=gun._identifier=id;
  gun._skirmishOverrides=new SkirmishOverrideCollection();
  gun.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  gun.Damage=damage;gun.ArmorPenetration=ap;
  if(key=="rokkit"){
   // These are Deff Dread display rockets, separate from the actual projectiles.
   gun.HideBarrelMeshes=false;gun.HideBarrelMesh=new();
   var round=U.Instantiate(src.Projectile);
   if(round.SimulationData.Pointer==src.Projectile.SimulationData.Pointer)throw new Exception("Shared projectile");
   round._identifier=round.name="prjctl_ork_killakan_rokkit";
   round.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
   round.SimulationData._blastDamage=24;
   round.Register();gun.Projectile=round;
   Info($"Rokkit blast={round.SimulationData.BlastDamage}, base={src.Projectile.SimulationData.BlastDamage}");
  }
  // The native flamer uses cone blast damage instead of a direct hit.
  if(key=="skorcha")gun.AreaBlastDamage=2050;
  if(range>0){gun.MaxRange=range;gun.CombatRangeOverride=range;}
  gun.Register();
  Info($"{id} dmg={gun.SimulationData.Damage} dpm={gun.SimulationData.DamagePerMinute} AP={gun.SimulationData.ArmorPenetration} max={gun.SimulationData.MaxRange}");
  return gun;
 }
 static VehicleData MakeVehicle(int i){
  var src=UnitData.DataByName[i==0?Stock:"unit_ork_deffdread_"+new[]{"","rokkit","megablasta","melee","skorcha"}[i]].Vehicles[0].Vehicle;
  var v=U.Instantiate(src);
  if(v.SimulationData.Pointer==src.SimulationData.Pointer||v.UnitySystemData.Pointer==src.UnitySystemData.Pointer)throw new Exception("Shallow vehicle");
  v.name=v._identifier=Prefix+Names[i].ToLowerInvariant();
  if(i==1){
   // Only the unarmed sockets are needed. The original rocket prefab instantiates
   // four additional meshes and includes them in its selection outline.
   var rig=UnitData.DataByName[Stock].Vehicles[0].Vehicle;
   v.PuppetPrefab=rig.PuppetPrefab;
   v.VFXConfigurations=rig.VFXConfigurations;
  }
  v.BaseVehicleIdentifier=i==0?"":Prefix+"dakka";
  var s=v.SimulationData;s._skirmishOverrides=new SkirmishOverrideCollection();
  s.BodyLength=3.12f;s.BodyWidth=3.5f;s.BodyToSpacing=1.45f;s.BodyMass=10;
  s.MotionSpeed=5.5f;s.RotationSpeed=110;s._maxHealth=KanHealth;
  v.HoveredWidth=4.4f;v.HoveredHeight=4.2f;v.VerticalHitPositionOffset=1.83f;
  v.FallbackColliderCenter=new Vector3(0,1.72f,0);v.FallbackColliderSize=new Vector3(3.88f,3.44f,3.2f);
  var readout=new UIBalancingData();
  int[] targets=i switch{
   0=>new[]{45,36,19,15},1=>new[]{11,23,52,52},2=>new[]{50,50,43,32},
   3=>new[]{100,100,100,86},_=>new[]{75,53,21,25}
  };
  readout.LightInfantryMinDamage=readout.LightInfantryMaxDamage=targets[0];
  readout.HeavyInfantryMinDamage=readout.HeavyInfantryMaxDamage=targets[1];
  readout.VehicleMinDamage=readout.VehicleMaxDamage=targets[2];
  readout.StructureMinDamage=readout.StructureMaxDamage=targets[3];
  v.UIBalancingData=readout;
  foreach(var w in Find<WeaponData>(v.UnitySystemData).ToArray()){
   if(w.Name=="CoDi Melee DPS"){w.WeaponSharedData=Gun(w,"klaw",2520,6);continue;}
   if(!w.Name.EndsWith(" L",StringComparison.Ordinal)){v.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>());continue;}
   var o=w.WeaponSharedData;
   w.WeaponSharedData=i switch{
    0=>Gun(w,"dakka",2700,5,Range),
    1=>Gun(w,"rokkit",0,o.ArmorPenetration,Range),
    2=>Gun(w,"shokk",64,8,42),
    3=>Gun(w,"saw",6000,8),
    _=>Gun(w,"skorcha",0,o.ArmorPenetration,26)
   };
   w.SimulationData.AimLeftAngle=w.SimulationData.AimRightAngle=i==3?180:42;
   w.SimulationData.Enabled=true;
  }
  v.Register();
  if(!VehicleSimulationData.HasEntry(v.Identifier)||WeaponSimulationData.AllEntries(v.Identifier).Count!=(i==3?1:2))throw new Exception("Missing weapons "+v.Identifier);
  return v;
 }
 static void Fit(UpgradeSlotsData slotsData,VehicleData[] vehicles,Faction faction){
  var upgrades=new UpgradeData[6];
  for(int i=0;i<6;i++){
   bool add=i==5;
   var template=UpgradeData.DataByName["upg_adm_kastelan_"+(add?"moremodels":i==0?"incencomb":"hyvphosphor_3")];
   var u=upgrades[i]=U.Instantiate(template);
   if(u.SimulationData.Pointer==template.SimulationData.Pointer||u.UpgradeEffects._list[0].Pointer==template.UpgradeEffects._list[0].Pointer)throw new Exception("Shared upgrade");
   u._identifier=u.name=Gear[i];u.DisplayName=Labels[i];
   u.LocaKeyNameOverride=u.LocaKeyDescriptionOverride=Gear[i];
   u.AlternativeLocaKeyName=u.AlternativeLocaKeyDescription="";
   u.InterchangeableWithUpgrades=new();u.TransferableFromUpgrades=new();
   u.PauseUpgradeConditions=new();u.RevertEffects=new();u.HideIfConditionsFail=false;
   u.VisualBalancingModifiers=new UIBalancingModifierData();
   var s=u.SimulationData;s.Faction=faction;s._skirmishOverrides=new SkirmishOverrideCollection();
   s._cachedCombinedUpgradeCosts=null;
   s._upgradeTime=add?16:i==0?4:8;
   s._upgradeCost=i switch{0=>Cost(15,0),1=>Cost(50,12),2=>Cost(55,15),3=>Cost(55,10),4=>Cost(40,8),_=>Cost(255,25,16)};
   if(add){
    var a=u.UpgradeEffects._list[0].Cast<AddVehicleToUnitActionConfigData>();
    a.VehicleData=vehicles[0];a.SimulationData.Amount=2;
    u._Icon_k__BackingField=UpgradeData.DataByName["upg_ork_deffkopta_moremodels"].Icon;
   }else{
    u.UpgradeEffects._list[0].Cast<ReplaceVehicleInUnitActionConfigData>().Vehicle=vehicles[i];
    u._Icon_k__BackingField=i==0?"KillaKan_Dakka":UpgradeData.DataByName["upg_ork_deffdread_"+new[]{"","rokkit","megablasta","melee","skorcha"}[i]].Icon;
   }
  }
  for(int i=0;i<5;i++)for(int j=0;j<5;j++)if(i!=j)upgrades[i].InterchangeableWithUpgrades.Add(upgrades[j]);
  foreach(var u in upgrades)u.Register();
  var list=new UpgradeSlotList();
  for(int n=0;n<3;n++){
   bool add=n==2;
   var slot=new UpgradeSlotData{SlotTag=add?"moremodels":"equipment",SlotType=UpgradeSlotType.Single,IgnoreUpgradeActions=!add,AvailableUpgradeOptions=new()};
   if(!add)slot.PreInstalledUpgradeData=upgrades[0];
   foreach(var k in add?new[]{5}:new[]{1,2,3,4,0}){
    slot.AvailableUpgradeOptions._list.Add(new SlotUpgradeOptionData{Upgrade=upgrades[k],UpgradeConditions=new(),SimulationData=new()});
   }
   list._list.Add(slot);
  }
  slotsData.UpgradeSlots=list;
 }
 internal const string Reinforce="abi_ork_general_unit_reinforcement_slow";
 // Both walkers already have the Ork passive ability link. Only the T order
 // and the repairable flag differ. Registration builds the simulation order.
 static void ConfigureReinforcement(UnitData u,UIEntityData ui){
  var copter=UnitData.DataByName["unit_ork_deffkopta_rokkit_default"];
  UIEntityData Panel(UnitData unit)=>Find<UIEntityData>(unit.UnitySystemData).Single();
  ExecuteAbilityOrder Aid(UIEntityData panel){
   foreach(var cell in panel.GridElementsNew._list)
    foreach(var item in cell.Orders._list)
     if(item.TryCast<ExecuteAbilityOrder>() is {} order && order.Icon?.EndsWith("Reinforcement",StringComparison.Ordinal)==true)return order;
   throw new InvalidDataException("Missing reinforcement order");
  }
  var from=Panel(copter);
  var native=Aid(from);
  var command=Aid(ui);
  if(command.Pointer==Aid(Panel(UnitData.DataByName[Stock])).Pointer||native.Ability.Identifier!=Reinforce)
   throw new InvalidDataException("Unexpected reinforcement template");
  u.SimulationData.Repairable=false;
  ui.HealthBarType=from.HealthBarType;
  command.Icon=native.Icon;
  command.Ability=native.Ability;
  Info("Squad order "+command.Ability.Identifier);
 }
 static void Define(){
  var src=UnitData.DataByName[Stock];var u=U.Instantiate(src);var s=u.SimulationData;
  if(s.Pointer==src.SimulationData.Pointer||u.Vehicles[0].Pointer==src.Vehicles[0].Pointer||u.UnitySystemData.Pointer==src.UnitySystemData.Pointer)throw new Exception("Shallow unit");
  u.name=u._identifier=UnitKey;
  var vehicles=Enumerable.Range(0,5).Select(MakeVehicle).ToArray();
  u.Vehicles[0].Vehicle=vehicles[0];u.Vehicles[0].Amount=InitialSize;
  s._skirmishOverrides=new SkirmishOverrideCollection();s._armor=4;s._invulnerabilitySave=1f/6;
  s._rangedCombatRange=Range;s.MeleeCombatRange=4.5f;s.RelativeAttackRange=-4;
  s.DefaultStyle=CombatStyle.Ranged;s.IsMeleeSpecialist=false;
  s.RetreatSpeed=5.5f;s._rating=11;s.RatingForSkirmish=11;s._requisitionUpkeep=32;s._firstDeathHealthPercent=50;
  Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData._amount=6;
  Fit(Find<UpgradeSlotsData>(u.UnitySystemData).Single(),vehicles,s.Faction);
  var ui=Find<UIEntityData>(u.UnitySystemData).Single();
  ConfigureReinforcement(u,ui);
  ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
  ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
  ui.SubFactionOverrides?.Clear();ui.HealthBarVerticalOffset=4.15f;
  ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
  u.Register();
  if(!UnitSimulationData.HasEntry(UnitKey)||s.Vehicles[0].VehicleDataIdentifier!=vehicles[0].Identifier||s.GetMaxHealth()!=InitialSize*KanHealth||src.Vehicles[0].Amount!=1)throw new Exception("Squad registration error "+s.GetMaxHealth());
  Info($"{UnitKey} HP={s.GetMaxHealth()} armor={s.Armor} save={s.InvulnerabilitySave} slots=2+1");
  unit=u;
 }
 [HarmonyPatch(typeof(Game),"SetupBattle")]
 static class Start{
  [HarmonyPriority(Priority.Last)]
  static void Prefix(BattleSetup __4,bool __5){
   Stop();
   if(failed||__4==null)return;
   try{
    bool network=__5||(__4.ScenarioModes&ScenarioModes.Multiplayer)!=0;
    if(network?!Approved(__4):__4.ScenarioModes!=(ScenarioModes.Singleplayer|ScenarioModes.Skirmish))return;
    var side=new List<BattleSlotId>();
    foreach(var sl in __4.Slots)if(sl.ChosenFaction==Faction.Ork)side.Add(sl.BattleSlotId);
    if(side.Count==0)return;
    slots=side.Distinct().OrderBy(x=>(int)x).ToArray();ready=false;
    Info($"Kans network={network} Ork slots={string.Join(",",slots)}");
    if(unit==null)Define();
    yard=StructureData.DataByName[Yard];
    var src=Find<UnitBuildOptionData>(yard.UnitySystemData).Single(b=>b.UnitIdentifier==Stock);
    var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
    var sim=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();b.SimulationData=sim;
    b.Id="190b3c7c-64d7-42cc-b9cb-11a4601cdc97";b.Unit=unit;sim.UnitIdentifier=UnitKey;
    sim._skirmishOverrides=new SkirmishOverrideCollection();
    sim._buildTime=18;sim._cachedCombinedBuildCost=null;sim._buildCost=Cost(285,30,20);
    int n=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
    build=b;Active=true;
    yard.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
    b.Register(yard.SimulationData.SystemData,Yard);sim.SpawnsBuildingInsteadOfUnit=false;
    if(UnitBuildOptionSimulationData.AllEntries(Yard).Count==n)sim.Register(Yard);
    if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=n+1||b.UnitIdentifier!=UnitKey||src.UnitIdentifier!=Stock)throw new Exception("Production mismatch");
    Info($"Scrap yard {n} -> {n+1}, build={sim.BuildTime}s");
   }catch(Exception e){failed=true;Msg.LogError(e);Stop();}
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
 static class Options{
  static void Postfix(){
   if(!Active||ready||Battle.UpgradeSystem==null)return;
   ready=true;
   try{
    foreach(var side in slots)foreach(var id in Gear)Battle.UpgradeSystem.SetUpgradeOptionStatus(side,id,UpgradeOptionModel.UpgradeOptionStatus.Visible,UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
    Info("Registered weapons and expansion for Ork slots "+slots.Length);
   }catch(Exception e){Msg.LogError(e);}
  }
 }
 internal static void Stop(){
  if(!Active)return;
  Active=false;ready=false;
  try{
   yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
   yard.SimulationData.SystemData.Remove(build.SimulationData);
   UnitBuildOptionSimulationData.DataByOwner.Remove(Yard,build.SimulationData);
   UnitBuildOptionData.DataByIdentifier.Remove(Yard,build);
   Info("Restored yard options "+UnitBuildOptionSimulationData.AllEntries(Yard).Count);
  }catch(Exception e){Msg.LogError(e);}
  build=null;yard=null;Menu.button=null;Fleet.Clear();
 }
 [HarmonyPatch(typeof(Game),nameof(Game.UnloadBattle))]
 static class End{static void Prefix()=>Stop();}
 [HarmonyPatch(typeof(KingArt.Application.ServiceGame),nameof(KingArt.Application.ServiceGame.CleanUp))]
 static class Cleanup{static void Prefix()=>Stop();}
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text {
 static bool Prefix(string __0,ref string __result){
  if(__0==null||!__0.Contains("ork_killakan",StringComparison.Ordinal))return true;
  if(__0.Contains(UnitKey)){
   __result=__0.EndsWith("_role")?"轻型步行载具 · 火力支援":__0.Contains("desc")?
    "两台屁精步行机甲，可扩编至四台。两台能独立换装。脱战自动回血，阵亡机甲需付费补员。":"杀戮罐";
   return false;
  }
  if(__0.Contains(Wpn+"klaw")){__result="罐头动力爪";return false;}
  for(int i=0;i<6;i++)if(__0.Contains(Gear[i])||__0.Contains(Wpn+Names[i].ToLowerInvariant())){
   __result=__0.Contains("desc")||__0.EndsWith("_text")||__0.EndsWith("_content")?Hints[i]:Labels[i];return false;
  }
  return true;
 }
}
[HarmonyPatch(typeof(ProductionModuleViewModel),nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class Menu{
 internal static ProductionUnitsViewModel button;
 static void Postfix(ProductionModuleViewModel __instance){
  if(!Factory.Active||__instance._selectedStructureData?.Identifier!=Yard)return;
  var list=__instance.ProductionUnits;
  for(int i=0;i<list.Count;i++){
   var b=list[i].TryCast<ProductionUnitsViewModel>();
   if(b==null||(b.Identifier!=UnitKey&&b.ProductionOptionActor?.Identifier!=UnitKey))continue;
   b.Title=b.ToolTipTitle=b._tooltipTitle="杀戮罐";
   if(button?.Pointer!=b.Pointer)Info($"Yard button {i+1}/{list.Count}, valid={b._validUnit}, locked={b.IsLocked}");
   button=b;
  }
 }
}
