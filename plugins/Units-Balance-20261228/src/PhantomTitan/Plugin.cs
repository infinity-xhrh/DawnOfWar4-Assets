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
global using static PhantomTitan.Plugin;
using BepInEx.Unity.IL2CPP;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;

namespace PhantomTitan;
using KingArt.Application;
using Assets.Code.GameSetup;
using KingArt.OnlineServices.ClientApi.SignalR.Data;

[BepInPlugin(Id,"Phantom Titan","1.3.0")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin:BasePlugin {
 internal const string Id="local.spm.phantomtitan";
 internal const string UnitKey="unit_spm_phantomtitan_default",VehicleKey="spm_phantomtitan",
     Stock="unit_spm_dreadnoughtrdm_onsgatling_default",HQ="bdg_spm_hq_s1",
     NativeOption="unit_spm_infiltrat_boltcarbine_default",Pulse="wpn_spm_phantomtitan_distortion",Lance="wpn_spm_phantomtitan_lance";
 internal static string Folder=>Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
 internal static BepInEx.Logging.ManualLogSource Msg;
 internal static void Info(object item)=>Msg.LogInfo(item);
 static string starting;
 static bool Friends(GameSetupConfig cfg){
  if(cfg==null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame)return false;
  var s=cfg.Scenario;var lobby=cfg.KaosManager?.Lobby?.Settings;
  return s!=null&&lobby!=null&&Policy.Lobby(s.Identifier,(int)s.ScenarioType,cfg.IsMultiplayer,cfg.IsRankedGame,
      lobby.Type==LobbyType.Multiplayer);
 }
 static void Capture(GameSetupService __instance){
  starting=null;
  try{var cfg=__instance.CurrentSetup;if(Friends(cfg))starting=cfg.Scenario.Identifier;}
  catch(Exception e){Msg.LogWarning(e);}
 }
 static void Forget()=>starting=null;
 static void Prepare(ScenarioConfig __1,BattlefieldConfig __2,BattleSetup __4,bool __5,bool __6){
  var confirmed=starting;Forget();
  try{
   Factory.Stop();
   if(__4==null)return;
   int modes=(int)__4.ScenarioModes;
   if(Policy.Network(modes,__5)){
    var cfg=ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
    if(cfg!=null&&(cfg.KaosManager?.Lobby?.Settings!=null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame||cfg.Scenario?.Identifier!=confirmed))
     confirmed=Friends(cfg)?cfg.Scenario.Identifier:null;
    if(__6)confirmed=null;
   }
   if(!Policy.Allowed(__1?.Identifier,__2?.Identifier,modes,__5,confirmed))return;
   var seats=new SortedSet<int>();
   foreach(var slot in __4.Slots)if(slot.ChosenFaction==Faction.SpaceMarine)seats.Add((int)slot.BattleSlotId);
   if(seats.Count==0)return;
   Info($"SPM slots {string.Join(",",seats)} on {__1.Identifier}");
   Factory.Start();
  }catch(Exception e){Msg.LogError(e);Factory.Stop();}
 }
 static void End(){Factory.Stop();Forget();}
 public override void Load(){
  Msg=Log;
  if(!File.ReadAllText(Path.Combine(Paths.GameRootPath,"..","version.txt")).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
   Msg.LogWarning("Phantom Titan inactive: expected 7153.120364");return;
  }
  var h=new Harmony(Id);
  try{
   h.PatchAll(typeof(Plugin).Assembly);
   void Hook(Type t,string name,string method,int order=Priority.Normal){
    var m=AccessTools.Method(t,name)??throw new MissingMethodException(name);
    h.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),method){priority=order});
   }
   Hook(typeof(GameSetupService),"SetupGame",nameof(Forget));
   Hook(typeof(GameSetupService),"OnGameStarted",nameof(Capture));
   Hook(typeof(GameSetupService),"OnGameStartedAsync",nameof(Capture));
   Hook(typeof(Game),"UnloadBattle",nameof(End));
   Hook(typeof(ServiceGame),"CleanUp",nameof(End));
   Hook(typeof(Game),"SetupBattle",nameof(Prepare),Priority.Last-10);
   Info("Phantom Titan 1.3.0 ready | skirmish + player lobbies");
  }catch(Exception e){Msg.LogError(e);h.UnpatchSelf();}
 }
}

internal static class Factory {
 internal static volatile bool Active;
 static UnitData titan;
 static StructureData yard;
 static UnitBuildOptionData build;
 static bool broken;
 internal static bool Ours(string id)=>id==VehicleKey;
 static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase {
  foreach(var raw in data._list)if(raw?.TryCast<T>() is T o)yield return o;
 }
 const int DistortionImpact=200, DistortionBlast=24;
 static WeaponSharedData Weapon(WeaponSharedData source,string key,int damage,int ap){
  if(WeaponSharedData.TryGetData(key,out var w))return w;
  w=U.Instantiate(source);
  if(w.SimulationData.Pointer==source.SimulationData.Pointer)throw new InvalidOperationException("Shared weapon data");
  w._identifier=w.name=key;
  w._skirmishOverrides=new SkirmishOverrideCollection();
  w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  w.Damage=damage;w.ArmorPenetration=ap;
  if(key==Pulse){
   // Only this mount fires a projectile. Leave the Castellan and Morkanaut
   // plasma rounds untouched and keep the lance on the native beam path.
   var round=U.Instantiate(source.Projectile);
   if(round.SimulationData.Pointer==source.Projectile.SimulationData.Pointer)throw new Exception("Shared plasma round");
   round.name=round._identifier="prjctl_spm_phantomtitan_distortion";
   var ps=round.SimulationData;
   ps._skirmishOverrides=new SkirmishOverrideCollection();
   ps._impactDamage=DistortionImpact;ps._blastDamage=DistortionBlast;
   round.Register();w.Projectile=round;
  }
  if(key!=Stomp){
   w.MaxRange=72;w.CombatRangeOverride=72;
   w.MainWeapon=key==Pulse;
   w.ChargeDuration=key==Pulse?.45f:.7f;
   w.CooldownDuration=key==Pulse?2.05f:2.7f;
  }
  w.Register();
  if(key==Pulse&&(w.SimulationData.ProjectileIdentifier!=w.Projectile.Identifier||
     w.Projectile.SimulationData.ImpactDamage!=DistortionImpact||w.Projectile.SimulationData.BlastDamage!=DistortionBlast))
   throw new Exception("Distortion round registration failed");
  return w;
 }
 internal const string Stomp="wpn_spm_phantomtitan_stomp";
 static void Define(){
  var src=UnitData.DataByName[Stock];var donor=src.Vehicles[0].Vehicle;
  var u=U.Instantiate(src);var v=U.Instantiate(donor);
  var s=u.SimulationData;var vs=v.SimulationData;
  if(s.Pointer==src.SimulationData.Pointer||vs.Pointer==donor.SimulationData.Pointer||
    u.Vehicles[0].Pointer==src.Vehicles[0].Pointer||u.UnitySystemData.Pointer==src.UnitySystemData.Pointer||
    v.UnitySystemData.Pointer==donor.UnitySystemData.Pointer)throw new Exception("Cloning failed");
  var sourceGuns=Find<WeaponData>(donor.UnitySystemData).ToDictionary(a=>a.Name);
  var knight=UnitData.DataByName["unit_adm_knightcastellan_standard_default"].Vehicles[0].Vehicle;
  var ammo=Find<WeaponData>(knight.UnitySystemData).ToList();
  v.name=v._identifier=VehicleKey;v.BaseVehicleIdentifier="";
  vs._skirmishOverrides=new SkirmishOverrideCollection();
  vs.BodyLength=5.3f;vs.BodyWidth=6.15f;vs.BodyMass=38;vs.BodyToSpacing=2.6f;
  vs.MotionSpeed=5.2f;vs.RotationSpeed=76;vs._maxHealth=15500;
  v.HoveredWidth=8.6f;v.HoveredHeight=15;v.VerticalHitPositionOffset=7.5f;
  v.FallbackColliderCenter=new Vector3(0,7,0);v.FallbackColliderSize=new Vector3(6.7f,14,5);
  var panel=v.UIBalancingData=new UIBalancingData();
  panel.LightInfantryMinDamage=panel.LightInfantryMaxDamage=78;
  panel.HeavyInfantryMinDamage=panel.HeavyInfantryMaxDamage=112;
  panel.VehicleMinDamage=panel.VehicleMaxDamage=195;
  panel.StructureMinDamage=panel.StructureMaxDamage=180;
  foreach(var w in Find<WeaponData>(v.UnitySystemData).ToArray()){
   var origin=sourceGuns[w.Name];
   if(w.Pointer==origin.Pointer||w.SimulationData.Pointer==origin.SimulationData.Pointer)throw new Exception("Shared mount");
   if(w.Name=="CoDi Melee DPS"){w.WeaponSharedData=Weapon(w.WeaponSharedData,Stomp,7200,9);continue;}
   bool pulse=w.Name=="Heavy Onslaught Gatling Cannon";
   if(!pulse&&w.Name!="Heavy Flamer"){v.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>());continue;}
   string template="wpn_adm_knightcastellan_"+(pulse?"plasmadecimator":"volcanoalance");
   var donorGun=ammo.First(e=>e.WeaponSharedData.Identifier==template);
   var gun=Weapon(donorGun.WeaponSharedData,pulse?Pulse:Lance,pulse?DistortionImpact:570,pulse?10:13);
   w.WeaponSharedData=gun;w.VisualRangeWeapon=gun.VisualWeapon??donorGun.VisualRangeWeapon;
   w.SimulationData.Enabled=true;
   w.SimulationData.AimLeftAngle=w.SimulationData.AimRightAngle=56;
   w.SimulationData.AimDownAngle=60;
   w.Name=pulse?"Phantom Distortion Cannon":"Phantom Pulsar";
  }
  if(Find<WeaponData>(v.UnitySystemData).Count()!=3)throw new InvalidDataException("Expected two cannons and melee");
  u.name=u._identifier=UnitKey;
  u.Vehicles[0].Vehicle=v;u.Vehicles[0].Amount=1;
  s._skirmishOverrides=new SkirmishOverrideCollection();s._armor=10;s._invulnerabilitySave=.25f;
  s._rangedCombatRange=72;s.VisionRange=82;s.MeleeCombatRange=8;s.RelativeAttackRange=-5;s.RetreatSpeed=5.2f;
  s.DefaultStyle=CombatStyle.Ranged;s._rating=36;s.RatingForSkirmish=36;s._requisitionUpkeep=92;
  var pop=Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
  pop._amount=24;pop._skirmishOverrides=new SkirmishOverrideCollection();
  Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots=new UpgradeSlotList();
  var ui=Find<UIEntityData>(u.UnitySystemData).Single();
  ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
  ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
  ui.SubFactionOverrides?.Clear();ui.HealthBarVerticalOffset=16.2f;
  ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
  v.Register();u.Register();
  if(!UnitSimulationData.HasEntry(UnitKey)||s.GetMaxHealth()!=15500||s.Vehicles[0].VehicleDataIdentifier!=VehicleKey||
    WeaponSimulationData.AllEntries(VehicleKey).Count!=3||src.Vehicles[0].Vehicle.Identifier==VehicleKey)
   throw new Exception("Phantom registration failed");
  titan=u;
  Info("Phantom registered | 15500 HP, distortion cannon, pulsar, stomp");
 }
 internal static void Start(){
  if(broken)return;
  try{
   if(titan==null||!UnitSimulationData.HasEntry(UnitKey))Define();
   yard=StructureData.DataByName[HQ];
   var src=Find<UnitBuildOptionData>(yard.UnitySystemData).Single(x=>x.UnitIdentifier==NativeOption);
   if(Find<UnitBuildOptionData>(yard.UnitySystemData).Any(x=>x.UnitIdentifier==UnitKey))throw new Exception("Duplicate Titan");
   var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
   var sim=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
   b.SimulationData=sim;b.Id="4adb0513-0fe4-42fa-bbf7-b33a4710ce18";b.Unit=titan;sim.UnitIdentifier=UnitKey;
   b.Conditions=new ConditionDataList();b.AlwaysHide=false;b.HideIfConditionsFail=false;
   sim._skirmishOverrides=new SkirmishOverrideCollection();
   sim._buildTime=60;sim._cachedCombinedBuildCost=null;
   sim._buildCost=new ResourceCost[]{new(ResourceType.Requisition,1500),new(ResourceType.Power,250)};
   sim.SpawnsBuildingInsteadOfUnit=false;
   int n=UnitBuildOptionSimulationData.AllEntries(HQ).Count;
   build=b;
   yard.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
   b.Register(yard.SimulationData.SystemData,HQ);
   if(UnitBuildOptionSimulationData.AllEntries(HQ).Count==n)sim.Register(HQ);
   if(UnitBuildOptionSimulationData.AllEntries(HQ).Count!=n+1||b.UnitIdentifier!=UnitKey||src.UnitIdentifier!=NativeOption||
      sim.BuildTime!=60||sim.BuildCost.Length!=2)throw new Exception("HQ option failed");
   Active=true;Info($"HQ {HQ} production {n} -> {n+1}");
  }catch{broken=true;Stop();throw;}
 }
 internal static void Stop(){
  Active=false;
  if(build==null)return;
  try{
   yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
   yard.SimulationData.SystemData.Remove(build.SimulationData);
   UnitBuildOptionSimulationData.DataByOwner.Remove(HQ,build.SimulationData);
   UnitBuildOptionData.DataByIdentifier.Remove(HQ,build);
   Info("Restored Space Marine HQ");
  }catch(Exception e){broken=true;Msg.LogError(e);}
  finally{build=null;yard=null;Fleet.Clear();}
 }
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text {
 static bool Prefix(string __0,ref string __result){
  if(__0==null||!__0.Contains("spm_phantomtitan",StringComparison.Ordinal))return true;
  __result=__0.Contains(Pulse)?"扭曲重炮":__0.Contains(Lance)?"脉冲光矛":__0.Contains(Factory.Stomp)?"泰坦践踏":
   __0.EndsWith("_role")?"灵族超重型步行机甲":__0.Contains("desc")?
   "灵族支援泰坦。扭曲重炮轰击密集阵线，脉冲光矛贯穿重甲。近身以践踏反击，具有 25% 特殊保护。":"灵族幻影泰坦";
  return false;
 }
}
[HarmonyPatch(typeof(ProductionModuleViewModel),nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class Menu{
 static void Postfix(ProductionModuleViewModel __instance){
  if(!Factory.Active||__instance._selectedStructureData?.Identifier!=HQ)return;
  var list=__instance.ProductionUnits;
  for(int i=0;i<list.Count;i++){
   var item=list[i].TryCast<ProductionUnitsViewModel>();
   if(item!=null&&(item.Identifier==UnitKey||item.ProductionOptionActor?.Identifier==UnitKey))
    item.Title=item.ToolTipTitle=item._tooltipTitle="灵族幻影泰坦";
  }
 }
}
