using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
namespace GreatUncleanOne;

internal static class Panel {
 const string Breath="upg_c30_greatuncleanone_bile",Fever="upg_c30_greatuncleanone_rot",Gift="upg_c30_greatuncleanone_burst";
 static readonly string[] order={Breath,Fever,Gift};
 internal static bool Ready;
 internal static bool Explain(string key,out string title,out string body){
  title=body=null;
  if(key==null||!key.Contains(VehicleKey,StringComparison.Ordinal))return false;
  if(key.Contains("_bile")){
   title="腐蚀吐息";
   body="指定方向，向前方 32 范围、60 度扇区喷吐腐液。命中敌方部队最多 5 次，每次造成 95 点基础伤害。冷却 24 秒。";
  }else if(key.Contains("_rot")){
   title="纳垢腐疫";
   body="每秒对 9 范围内的敌方部队造成 18 点基础伤害。瘟疫剑挥砍时，主目标周围 5 范围内的其他前方敌军额外受到 180 点基础伤害。";
  }else if(key.Contains("_burst")){
   title="腐败馈赠";
   body="阵亡时爆发一次，在 13 范围内对敌方部队造成 380 点基础伤害，并为己方和友军部队各恢复最多 350 点生命。";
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
 static MultiStepAbilityData BreathSkill(WeaponSharedData sword,string icon){
  var template=AbstractAbilityData.DataByName["abi_nec_deathmark_teleportjump"].Cast<MultiStepAbilityData>();
  var a=U.Instantiate(template);
  if(a.SimulationData.Pointer==template.SimulationData.Pointer)throw new InvalidOperationException("Shared skill");
  Label(a,Bile,icon);
  a.AbilityTag=AbilityTag.DamageDealing;
  a.RegisterOnMessageActions=new();a.ExecutionConditions=new();a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();
  a.OnStartExecutionActions=new();a.ExecutingAbilityActions=new();a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();
  a.OnStartSfxAssignment=null;a.OnStopSfxAssignment=null;a.ShoutIdentifiers=new();
  a.VisualPuppetMovementStyle=VisualPuppetMovementStyle.None;
  a.LegalizeType=AbilityLegalizeType.AnyWorld;
  a.HasSpecialIndicator=false;a.HasSpecialCursors=false;
  a.DisplayExecutingGroundIndicator=false;
  a.WeaponsToDisable=new();a.WeaponsToDisable.Add(sword);
  var sim=a.SimulationData;
  sim._skirmishOverrides=new SkirmishOverrideCollection();
  sim._cooldown=24;sim.CooldownRandomness=0;sim._range=PlagueRules.Range;
  sim.HaltBeforeExecuting=true;sim.BlockingDuration=PlagueRules.CastSeconds;sim.RotateTowardsTargetPosition=true;
  sim.BlockingType=AbilityBlockingType.BlockOtherAbilities;
  sim.TargetType=AbilityTargetType.Free;
  // A single stationary step. No displacement or actions from the source ability.
  a.Steps=new();
  var step=new MultiStepAbilityStepData{Name="Corrosive Breath",Conditions=new(),Actions=new(),ConditionalAnimations=new(),
    AlwaysUseFallbackDuration=true,FallbackDuration=PlagueRules.CastSeconds,ActionsDelay=0};
  a.Steps._list.Add(step);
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
 internal static void Configure(UpgradeSlotsData data,Faction faction,WeaponSharedData sword){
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
    sim.SlotTag=id==Breath?"DefaultAbility":id==Fever?"weapon":"trait";sim.Removable=false;sim._upgradeTime=1;
    sim._cachedCombinedUpgradeCosts=null;sim._upgradeCost=Array.Empty<ResourceCost>();
    up._Icon_k__BackingField=id==Breath?Portrait.Breath:id==Fever?Portrait.Rot:Portrait.Burst;
    var spell=id==Breath?BreathSkill(sword,up.Icon):Passive(id,up.Icon);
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
   if(!Factory.Active||tip==null||!Explain(__instance.Identifier,out var title,out var desc))return;
   tip.Title=title;tip.Description=desc;tip.HasDescription=true;
  }
 }
}
