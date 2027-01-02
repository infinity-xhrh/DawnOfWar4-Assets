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
global using static MadDread.Plugin;
using BepInEx.Unity.IL2CPP;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;

namespace MadDread;
using KingArt.Application;
using Assets.Code.GameSetup;
using KingArt.OnlineServices.ClientApi.SignalR.Data;

[BepInPlugin(Id,"Mad Dread","1.1.10")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin:BasePlugin {
 internal const string Id="local.orks.maddread";
 internal const string UnitKey="unit_ork_maddread_default",VehicleKey="ork_maddread",
     Stock="unit_ork_deffdread_bigshoota_default",Yard="bdg_ork_production3_s1",
     Drill="wpn_ork_maddread_drills",Tunnel="abi_ork_maddread_tunnel";
 internal static string Folder=>Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
 internal static BepInEx.Logging.ManualLogSource Msg;
 internal static void Info(object item)=>Msg.LogInfo(item);
 static string starting;
 static bool Friends(GameSetupConfig cfg){
  if(cfg==null||cfg.SetupType!=GameSetupType.Multiplayer||cfg.IsRankedGame)return false;
  var s=cfg.Scenario;var lobby=cfg.KaosManager?.Lobby?.Settings;
  return s!=null&&lobby!=null&&Policy.Lobby(s.Identifier,(int)s.ScenarioType,cfg.IsMultiplayer,cfg.IsRankedGame,
      lobby.Type==LobbyType.Multiplayer && lobby.Visibility==LobbyVisibility.Private);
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
   foreach(var slot in __4.Slots)if(slot.ChosenFaction==Faction.Ork)seats.Add((int)slot.BattleSlotId);
   if(seats.Count==0)return;
   Info($"Ork slots {string.Join(",",seats)} on {__1.Identifier}");
#if DEBUG
   if(File.Exists(Path.Combine(Folder,"trial.done"))&&!__5&&modes==9){
    int start=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
    Factory.Start(seats.ToArray());Factory.Stop();
    if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=start)throw new Exception("Yard rollback failed");
    Info("Yard registration cycle clean");
   }
#endif
   Factory.Start(seats.ToArray());
  }catch(Exception e){Msg.LogError(e);Factory.Stop();}
 }
 static void End(){Factory.Stop();Forget();}
 public override void Load(){
  Msg=Log;
  if(!File.ReadAllText(Path.Combine(Paths.GameRootPath,"..","version.txt")).TrimStart().StartsWith("7153.120364.",StringComparison.Ordinal)){
   Msg.LogWarning("Mad Dread inactive: expected 7153.120364");return;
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
   Hook(typeof(Game),"SetupBattle",nameof(Prepare),Priority.Last-20);
   Info("Mad Dread 1.1.10 ready | skirmish + private lobbies");
  }catch(Exception e){Msg.LogError(e);h.UnpatchSelf();}
 }
}

internal static partial class Factory {
 internal static volatile bool Active;
 static UnitData dread;
 static StructureData yard;
 static UnitBuildOptionData build;
 static bool broken;
 internal static bool Ours(string id)=>id==VehicleKey;
 static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase {
  foreach(var raw in data._list)if(raw?.TryCast<T>() is T o)yield return o;
 }
 static WeaponSharedData Weapon(WeaponSharedData source,string key,int damage,int ap){
  if(WeaponSharedData.TryGetData(key,out var w))return w;
  w=U.Instantiate(source);
  if(w.SimulationData.Pointer==source.SimulationData.Pointer)throw new InvalidOperationException("Shared weapon data");
  w._identifier=w.name=key;
  w._skirmishOverrides=new SkirmishOverrideCollection();
  w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  w.Damage=damage;w.ArmorPenetration=ap;
  w.Register();
  return w;
 }
 const int Health=6500, DrillDps=170;
 static void Define(){
  var src=UnitData.DataByName[Stock];var donor=UnitData.DataByName["unit_ork_deffdread_melee"].Vehicles[0].Vehicle;
  var u=U.Instantiate(src);var v=U.Instantiate(donor);
  var s=u.SimulationData;var vs=v.SimulationData;
  if(s.Pointer==src.SimulationData.Pointer||vs.Pointer==donor.SimulationData.Pointer||
    u.Vehicles[0].Pointer==src.Vehicles[0].Pointer||u.UnitySystemData.Pointer==src.UnitySystemData.Pointer||
    v.UnitySystemData.Pointer==donor.UnitySystemData.Pointer)throw new Exception("Cloning failed");
  var sourceGuns=Find<WeaponData>(donor.UnitySystemData).ToDictionary(a=>a.Name);
  v.name=v._identifier=VehicleKey;v.BaseVehicleIdentifier="";
  vs._skirmishOverrides=new SkirmishOverrideCollection();
  vs.BodyLength=4.6f;vs.BodyWidth=5.25f;vs.BodyMass=28;vs.BodyToSpacing=2.3f;
  vs.MotionSpeed=6f;vs.RotationSpeed=112;vs._maxHealth=Health;
  v.HoveredWidth=7.8f;v.HoveredHeight=7;v.VerticalHitPositionOffset=3.3f;
  v.FallbackColliderCenter=new Vector3(0,3,0);v.FallbackColliderSize=new Vector3(5.6f,6,5);
  var panel=v.UIBalancingData=new UIBalancingData();
  panel.LightInfantryMinDamage=panel.LightInfantryMaxDamage=DrillDps;
  panel.HeavyInfantryMinDamage=panel.HeavyInfantryMaxDamage=DrillDps;
  panel.VehicleMinDamage=panel.VehicleMaxDamage=DrillDps;
  panel.StructureMinDamage=panel.StructureMaxDamage=DrillDps;
  foreach(var w in Find<WeaponData>(v.UnitySystemData).ToArray()){
   if(w.Pointer==sourceGuns[w.Name].Pointer)throw new Exception("Shared mount");
   if(w.Name!="Saw L"){v.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>());continue;}
   w.SimulationData.AimLeftAngle=w.SimulationData.AimRightAngle=180;w.WeaponSharedData=Weapon(w.WeaponSharedData,Drill,DrillDps*60,10);w.SimulationData.Enabled=true;
  }
  u.name=u._identifier=UnitKey;
  u.Vehicles[0].Vehicle=v;u.Vehicles[0].Amount=1;
  s._skirmishOverrides=new SkirmishOverrideCollection();s._armor=8;s._invulnerabilitySave=0;
  s._rangedCombatRange=7;s.VisionRange=70;s.MeleeCombatRange=7;s.RelativeAttackRange=-4;s.RetreatSpeed=6f;
  u.CombatStyleChange=UnitData.DataByName["unit_ork_deffdread_melee"].CombatStyleChange;s.DefaultStyle=CombatStyle.Melee;s.IsMeleeSpecialist=true;s._rating=22;s.RatingForSkirmish=22;s._requisitionUpkeep=55;
  var pop=Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
  pop._amount=14;pop._skirmishOverrides=new SkirmishOverrideCollection();
  Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots=new UpgradeSlotList();
  var ui=Find<UIEntityData>(u.UnitySystemData).Single();
  ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
  ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
  ui.SubFactionOverrides?.Clear();ui.HealthBarVerticalOffset=7.15f;
  ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
  InstallTunnel(u,ui);
  v.Register();u.Register();
  if(!UnitSimulationData.HasEntry(UnitKey)||s.GetMaxHealth()!=Health||s.Vehicles[0].VehicleDataIdentifier!=VehicleKey||
    WeaponSimulationData.AllEntries(VehicleKey).Count!=1||src.Vehicles[0].Vehicle.Identifier==VehicleKey)
   throw new Exception($"Registration HP={s.GetMaxHealth()} weapons={WeaponSimulationData.AllEntries(VehicleKey).Count}");
  dread=u;
  Info($"Mad Dread registered | {Health} HP, {DrillDps} melee DPS, 4 arms and tunnel");
 }
 internal static int[] Seats=Array.Empty<int>();
 internal static void Start(int[] seats){
  Seats=seats;
  if(broken)return;
  try{
   if(dread==null||!UnitSimulationData.HasEntry(UnitKey))Define();
   yard=StructureData.DataByName[Yard];
   var src=Find<UnitBuildOptionData>(yard.UnitySystemData).Single(x=>x.UnitIdentifier==Stock);
   if(Find<UnitBuildOptionData>(yard.UnitySystemData).Any(x=>x.UnitIdentifier==UnitKey))throw new Exception("Duplicate Mad Dread");
   var b=src.MemberwiseClone().Cast<UnitBuildOptionData>();
   var sim=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
   b.SimulationData=sim;b.Id="2b4ad3e8-6797-4d8e-ab71-8f58e7f0ca87";b.Unit=dread;sim.UnitIdentifier=UnitKey;
   // Inherit the vehicle yard technology requirements.
   sim._skirmishOverrides=new SkirmishOverrideCollection();
   sim._buildTime=36;sim._cachedCombinedBuildCost=null;
   sim._buildCost=new ResourceCost[]{new(ResourceType.Requisition,650),new(ResourceType.Power,110),new(ResourceType.Waaagh,50)};
   sim.SpawnsBuildingInsteadOfUnit=false;
   int n=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
   build=b;
   yard.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
   b.Register(yard.SimulationData.SystemData,Yard);
   if(UnitBuildOptionSimulationData.AllEntries(Yard).Count==n)sim.Register(Yard);
   if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=n+1||b.UnitIdentifier!=UnitKey||src.UnitIdentifier!=Stock||
      sim.BuildTime!=36||sim.BuildCost.Length!=3)throw new Exception("Yard option failed");
   Active=true;Info($"Yard {Yard} production {n} -> {n+1}");
  }catch{broken=true;Stop();throw;}
 }
 internal static void Stop(){
  Active=false;Panel.Ready=false;Simulation.Clear();Seats=Array.Empty<int>();
  if(build==null)return;
  try{
   yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
   yard.SimulationData.SystemData.Remove(build.SimulationData);
   UnitBuildOptionSimulationData.DataByOwner.Remove(Yard,build.SimulationData);
   UnitBuildOptionData.DataByIdentifier.Remove(Yard,build);
   Info("Restored Ork yard");
  }catch(Exception e){broken=true;Msg.LogError(e);}
  finally{build=null;yard=null;Fleet.Clear();}
 }
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text {
 static bool Prefix(string __0,ref string __result){
  if(__0==null||!__0.Contains("ork_maddread",StringComparison.Ordinal))return true;
  bool desc=__0.Contains("desc")||__0.EndsWith("_content")||__0.EndsWith("_text");
  if(Panel.Explain(__0,-1,out var name,out var text)){__result=desc?text:name;return false;}
  __result=__0.Contains(Drill)?"双钻头与动力爪":__0.EndsWith("_role")?"精英步行机甲 · 近战突击":desc?
   "四臂近战机甲。劈斩面前的敌人，每六击重创周围目标。踏过载具废料可回血。濒死时进入暴怒，护盾耗尽前靠造成伤害攒满怒气即可恢复。":"疯狂机甲";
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
    item.Title=item.ToolTipTitle=item._tooltipTitle="疯狂机甲";
  }
 }
}
