using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
namespace Solaria;

internal static class Panel {
 const string Sweep="upg_spm_solaria_barrage",Missiles="upg_spm_solaria_ironstorm",Core="upg_spm_solaria_heat";
 static readonly string[] order={Sweep,Missiles,Core};
 internal static bool Ready;
 internal static bool Explain(string key,int entity,out string title,out string body){
  title=body=null;
  if(key==null||!key.Contains(VehicleKey,StringComparison.Ordinal))return false;
  if(key.Contains("_barrage")){
   title="转管炮扫射";
   body="指定方向，扫射前方 40 范围内的 90 度扇区，持续 4 秒。过热时还会向周围 10 范围内的敌军排放高温蒸汽。冷却 30 秒。";
  }else if(key.Contains("_ironstorm")){
   title="铁风暴导弹";
   body="向 65 范围内的指定地点连射六枚导弹。每枚爆炸半径为 7。过热时在落点留下持续 5 秒的燃烧区。冷却 45 秒。";
  }else if(key.Contains("_heat")){
   var p=Simulation.View(entity);title=p.Hot?"过热 · 火力强化":"过热";
   body=(entity<0?"":$"热量 {p.Heat}/100   "+(p.Hot?$"过热剩余 {p.Remaining:F1} 秒":"")+"\n")+
    "持续射击积累热量，停火后逐渐冷却。满热后 10 秒内转管炮伤害提高 25%，同时强化扫射与铁风暴导弹。";
  }
  return title!=null;
 }
 static void Label(AbstractAbilityData a,string key,string icon){
  a.name=a._identifier=key;
  a._Icon_k__BackingField=icon;
  a.ToolTipLocaKeyNameOverride=key+"_name";a.ToolTipLocaKeyDescriptionOverride=key+"_description";
  a.DoNotAppendToolTipFormat=true;
  a.AutoAbilityInfo=null;
 }
 static MultiStepAbilityData SweepSkill(WeaponSharedData right,WeaponSharedData left,string icon){
  var template=AbstractAbilityData.DataByName["abi_nec_deathmark_teleportjump"].Cast<MultiStepAbilityData>();
  var a=U.Instantiate(template);
  if(a.SimulationData.Pointer==template.SimulationData.Pointer)throw new InvalidOperationException("Shared skill");
  Label(a,Barrage,icon);
  a.AbilityTag=AbilityTag.DamageDealing;
  a.RegisterOnMessageActions=new();a.ExecutionConditions=new();a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();
  a.OnStartExecutionActions=new();a.ExecutingAbilityActions=new();a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();
  a.OnStartSfxAssignment=null;a.OnStopSfxAssignment=null;a.ShoutIdentifiers=new();
  a.VisualPuppetMovementStyle=VisualPuppetMovementStyle.None;
  a.LegalizeType=AbilityLegalizeType.AnyWorld;
  a.HasSpecialIndicator=false;a.HasSpecialCursors=false;
  a.DisplayExecutingGroundIndicator=false;
  a.WeaponsToDisable=new();a.WeaponsToDisable.Add(right);a.WeaponsToDisable.Add(left);
  var sim=a.SimulationData;
  sim._skirmishOverrides=new SkirmishOverrideCollection();
  sim._cooldown=30;sim.CooldownRandomness=0;sim._range=40;
  sim.HaltBeforeExecuting=true;sim.BlockingDuration=6;sim.RotateTowardsTargetPosition=true;
  sim.BlockingType=AbilityBlockingType.BlockOtherAbilities;
  sim.TargetType=AbilityTargetType.Free;
  // A single stationary step. No displacement or actions from the source ability.
  a.Steps=new();
  var step=new MultiStepAbilityStepData{Name="Sweep",Conditions=new(),Actions=new(),ConditionalAnimations=new(),
    AlwaysUseFallbackDuration=true,FallbackDuration=6f,ActionsDelay=0};
  a.Steps._list.Add(step);
  a.Register();return a;
 }
 static TriggerWeaponAbilityData Salvo(WeaponSharedData missiles,string icon,WeaponSharedData right,WeaponSharedData left){
  var template=AbstractAbilityData.DataByName["abi_spm_dreadnought_rocketlauncher_attack"].Cast<TriggerWeaponAbilityData>();
  var a=U.Instantiate(template);
  if(a.SimulationData.Pointer==template.SimulationData.Pointer)throw new InvalidOperationException("Shared launcher");
  Label(a,Ironstorm,icon);
  a.Weapon=missiles;
  a.WeaponsToDisable=new();a.WeaponsToDisable.Add(right);a.WeaponsToDisable.Add(left);
  a.WeaponEnableDelay=0;
  var sim=a.SimulationData;
  sim._skirmishOverrides=new SkirmishOverrideCollection();
  sim._cooldown=45;sim.CooldownRandomness=0;sim.BlockingDuration=4;
  sim.HaltBeforeTriggering=true;sim.TargetType=AbilityTargetType.Free;
  a.Register();return a;
 }
 static MultiStepAbilityData Passive(string item,string icon){
  var id=item.Replace("upg_","abi_");
  if(AbstractAbilityData.TryGetData(id,out var found))return found.Cast<MultiStepAbilityData>();
  var template=AbstractAbilityData.DataByName["abi_nec_skorpekhlduniq_attacker_debuff"].Cast<MultiStepAbilityData>();
  var a=U.Instantiate(template);var s=a.SimulationData;
  if(s.Pointer==template.SimulationData.Pointer)throw new InvalidOperationException("Shared passive");
  a.name=a._identifier=id;a._Icon_k__BackingField=icon;
  a.ToolTipLocaKeyNameOverride=id+"_name";a.ToolTipLocaKeyDescriptionOverride=id+"_description";a.DoNotAppendToolTipFormat=true;
  a.RegisterOnMessageActions=new();a.ExecutionConditions=new();a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();
  a.OnStartExecutionActions=new();a.ExecutingAbilityActions=new();a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();
  a.AutoAbilityInfo=null;a.AbilityTag=AbilityTag.Buff;a.Steps=new();
  s.Execution=AbilityExecution.Passive;s.TargetType=AbilityTargetType.Self;s.Prominence=AbilityProminence.Background;
  s._skirmishOverrides=new SkirmishOverrideCollection();s._cooldown=s.CooldownRandomness=s._activeDuration=s._range=0;
  s.RotateTowardsTargetPosition=s.HaltBeforeExecuting=false;
  a.Register();return a;
 }
 internal static void Configure(UpgradeSlotsData data,Faction faction,WeaponSharedData right,WeaponSharedData left,WeaponSharedData missiles){
  var slots=new UpgradeSlotList();
  foreach(string id in order){
   if(!UpgradeData.TryGetData(id,out var up)){
    var src=UpgradeData.DataByName["upg_nec_chronomancuniq_timefreeze_bubble"];
    up=U.Instantiate(src);var sim=up.SimulationData;
    if(sim.Pointer==src.SimulationData.Pointer||up.UpgradeEffects._list[0].Pointer==src.UpgradeEffects._list[0].Pointer)
     throw new InvalidOperationException("Shared slot");
    up.name=up._identifier=id;up.LocaKeyNameOverride=up.LocaKeyDescriptionOverride=id;
    up.DisplayName=id;up.HideIfConditionsFail=false;up.TransferableFromUpgrades=new();up.InterchangeableWithUpgrades=new();
    up.RevertEffects=new();up.PauseUpgradeConditions=new();
    sim.Faction=faction;sim._skirmishOverrides=new SkirmishOverrideCollection();
    sim.SlotTag=id==Sweep?"DefaultAbility":id==Missiles?"ability1":"trait";sim.Removable=false;sim._upgradeTime=1;
    sim._cachedCombinedUpgradeCosts=null;sim._upgradeCost=Array.Empty<ResourceCost>();
    up._Icon_k__BackingField=UpgradeData.DataByName[id==Sweep?"upg_spm_dreadnoughtrdm_onsgatling":
      id==Missiles?"upg_adm_skorpius_disruptormissile_ability":"upg_spm_dreadnoughtrdm_plasmainci_abi"].Icon;
    AbstractAbilityData spell=id==Sweep?SweepSkill(right,left,up.Icon):id==Missiles?Salvo(missiles,up.Icon,right,left):Passive(id,up.Icon);
    up.UpgradeEffects._list[0].Cast<AssignAbilityActionConfigData>().Ability=spell;
    up.Register();
   }
   slots._list.Add(new UpgradeSlotData{SlotTag=up.SimulationData.SlotTag,SlotType=UpgradeSlotType.Single,
    AvailableUpgradeOptions=new(),PreInstalledUpgradeData=up});
  }
  data.UpgradeSlots=slots;
 }
 [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
 static class Options{
  static void Postfix(){
   if(!Factory.Active||Ready||Battle.UpgradeSystem==null)return;
   Ready=true;
   foreach(int n in Factory.Seats)foreach(string id in order)
    Battle.UpgradeSystem.SetUpgradeOptionStatus((BattleSlotId)n,id,UpgradeOptionModel.UpgradeOptionStatus.Visible,UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
  }
 }
 [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"UpdateToolTip")]
 static class Tooltip{
  static void Postfix(SingleUpgradeSlotItemViewModel __instance){
   var tip=__instance._tooltip;
   if(!Factory.Active||tip==null||!Explain(__instance.Identifier,__instance.EntityId,out var title,out var desc))return;
   tip.Title=title;tip.Description=desc;tip.HasDescription=true;
  }
 }
}
