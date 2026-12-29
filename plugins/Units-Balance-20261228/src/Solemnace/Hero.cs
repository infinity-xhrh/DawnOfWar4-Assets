using Assets.Code.GameSetup;
using KingArt.BattleLib.Data.Overrides;
using KingArt.UI.ViewModels;
using Heroes=Il2CppSystem.Collections.Generic.List<string>;
namespace Solemnace;
internal static class Vault {
 internal static UnitData hero;
 internal static Game game;
 internal static bool Active=>game!=null;
 internal static bool Make(){
  if(hero!=null)return true;
  if(!UnitData.DataByName.ContainsKey(Source))return false;
  var parent=UnitData.DataByName[Source];var unit=U.Instantiate(parent);
  var src=parent.Vehicles[0].Vehicle;
  var body=U.Instantiate(src);
  if(unit.Vehicles[0].Pointer==parent.Vehicles[0].Pointer || unit.SimulationData.Pointer==parent.SimulationData.Pointer || body.SimulationData.Pointer==src.SimulationData.Pointer)throw new Exception("shared data");
  unit.name=unit._identifier=Lord;body.name=body._identifier=Body;unit.Vehicles[0].Vehicle=body;
  var ui=Parts<UIEntityData>(unit.UnitySystemData).Single();
  ui.LocaKeyNameOverride=ui.LocaKeyRoleOverride=ui.LocaKeyDescriptionOverride=Lord;
  ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
  Portrait.Remember(ui);
  var s=unit.SimulationData;
  s._skirmishOverrides=new SkirmishOverrideCollection();
  s._invulnerabilitySave=.5f;s._rangedCombatRange=0;s.DefaultStyle=UnitData.DataByName[Guard].SimulationData.DefaultStyle;
  s.IsMeleeSpecialist=true;
  body.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  var all=Parts<WeaponData>(body.UnitySystemData).ToList();
  foreach(var w in all){
   var k=w.WeaponSharedData;var d=k.SimulationData;
   Info($"prototype {k.Identifier} type={d.Type} enabled={w.SimulationData.Enabled} dmg={d.Damage} dpm={d.DamagePerMinute} cd={d.CooldownDuration} {d.ShootDuration}");
  }
  foreach(var a in Parts<AbilityLinkData>(body.UnitySystemData))Info("link "+a.Ability?.Identifier);
  var staff=all.Single(w=>w.WeaponSharedData.Identifier.EndsWith("_aeonstave_melee"));
  var weapon=U.Instantiate(staff.WeaponSharedData);
  weapon.name=weapon._identifier=Staff;
  weapon.MainWeapon=true;weapon.Damage=BaseDps*60;weapon.DamagePerMinute=true;
  weapon._skirmishOverrides=new SkirmishOverrideCollection();
  weapon.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
  weapon.Register();
  staff.Name="无情湮灭杖";staff.WeaponSharedData=weapon;staff.SimulationData.Enabled=true;
  foreach(var w in all)if(w.Pointer!=staff.Pointer)body.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>());
  foreach(var a in Parts<AbilityLinkData>(body.UnitySystemData).ToList())body.UnitySystemData._list.Remove(a.Cast<IAbstractSystemData>());
  Wargear.Configure(Parts<UpgradeSlotsData>(unit.UnitySystemData).Single());
  body.Register();unit.Register();
  Info($"registered {unit.Identifier} {s.IsHeroUnit} stats {s.GetMaxHealth()} {s.Armor} save={s.InvulnerabilitySave} style={s.DefaultStyle} range={s.RangedCombatRange} vehicle={s.Vehicles[0].VehicleDataIdentifier} attack={staff.SimulationData.WeaponSharedIdentifier} DPM={weapon.SimulationData.Damage} original={parent.SimulationData.InvulnerabilitySave}");
  if(!weapon.SimulationData.DamagePerMinute||weapon.SimulationData.Damage!=BaseDps*60||!UnitSimulationData.HasEntry(Lord)||!VehicleSimulationData.HasEntry(Body)||s.Vehicles[0].VehicleDataIdentifier!=Body||staff.SimulationData.WeaponSharedIdentifier!=Staff||parent.Vehicles[0].Vehicle.Identifier!=src.Identifier)throw new Exception("Registration mismatch");
  hero=unit;return true;
 }
 internal static bool Local(GameSetupConfig config)=>config!=null && !config.IsMultiplayer && config.SetupType==GameSetupType.Skirmish && Allowed(config.Scenario);
 internal static bool CanChoose(GameSetupConfig config)=>Local(config)||PrivateRoom(config);
 // Every skirmish map is eligible. Map names no longer decide: the shared
 // Coop Gate checks the battle mode and the non-ranked lobby for multiplayer,
 // and a solo skirmish is always the player's own game.
 static bool Allowed(ScenarioConfig scenario)=>!string.IsNullOrEmpty(scenario?.Identifier);
 [HarmonyPatch(typeof(GameSetupService),nameof(GameSetupService.SetupGame))]
 static class Init {
  static void Prefix(GameSetupType __0,ScenarioConfig __1){
   try{Keys.local=null;if(__0==GameSetupType.Skirmish&&Allowed(__1))Make();}catch(Exception e){log.LogError(e);}
  }
 }
 [HarmonyPatch(typeof(ScenarioSetupViewModel),"GetFactionsAvailableHeroes")]
 static class Menu {
  static void Postfix(ref Heroes __result){
   try{
    if(__result==null||!__result.Contains(Source)||__result.Contains(Lord)||!CanChoose(ServiceLocator.GetService<GameSetupService>()?.CurrentSetup)||!Make())return;
    var more=new Heroes();foreach(var v in __result)more.Add(v);more.Add(Lord);__result=more;
    Info("Third commander available.");
   }catch(Exception e){log.LogError(e);}
  }
 }
 [HarmonyPatch(typeof(Game),"SetupBattle")]
 static class Start {
  static void Prefix(Game __instance,ScenarioConfig __1,BattleSetup __4,bool __5){
   var local=Keys.local;
   Cleanup();
   try{
    if(__4==null)return;
    var mask=__4.ScenarioModes;
    bool network=__5||(mask&ScenarioModes.Multiplayer)!=0;
    if(network ? !Approved(__4) : mask!=(ScenarioModes.Skirmish|ScenarioModes.Singleplayer)||!Allowed(__1))return;
    var selected=new List<KingArt.BattleLib.Factions.BattleSlotId>();
    foreach(var sl in __4.Slots){
     if(sl.ChosenFaction!=Faction.Necron||sl.ChosenHeroIdentifiers==null)continue;
     Info($"deployment slot={sl.BattleSlotId} network={network} type={sl.AIType}");
     if(!network&&local.HasValue&&sl.BattleSlotId!=local.Value)continue;
     foreach(var h in sl.ChosenHeroIdentifiers)Info("battle commander "+h);
     if(sl.ChosenHeroIdentifiers.Contains(Lord))selected.Add(sl.BattleSlotId);
    }
    if(selected.Count==0||!Make())return;
    Recruitment.Install();
    Relics.SetSlots(selected);
    game=__instance;
    Info($"Solemnace attached network={network} selected={selected.Count}");
   }catch(Exception e){Cleanup();log.LogError(e);}
  }
 }
 static void Cleanup(){
  game=null;Relics.Reset();Keys.lobby=null;Keys.local=null;Keys.pressed=false;
  Recruitment.Detach();Portrait.Restore();Show.Clear();
 }
 [HarmonyPatch(typeof(Game),nameof(Game.UnloadBattle))]
 static class Exit {static void Prefix()=>Cleanup();}
 [HarmonyPatch(typeof(KingArt.Application.ServiceGame),nameof(KingArt.Application.ServiceGame.CleanUp))]
 static class ClearSession {static void Prefix()=>Cleanup();}
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Language {
 static bool Prefix(string __0,ref string __result){
  if(__0==null)return true;
  if(Wargear.Translate(__0,ref __result))return false;
  if(__0.StartsWith(Staff,StringComparison.Ordinal)){__result="无情湮灭杖";return false;}
  if(!__0.StartsWith(Lord,StringComparison.Ordinal))return true;
  __result=__0 switch {
   Lord+"_description"=>$"无情湮灭杖 · 近战 {BaseDps} DPS\n4+ 特殊保护\n远古收集者 / 替身宿主",
   Lord+"_role"=>"太空死灵 · 近战指挥官",
   _=>"无尽者塔拉辛"
  };return false;
 }
}
