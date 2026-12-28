using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
namespace MadDread;

internal static class Panel {
 internal const string Dig="upg_ork_maddread_tunnel",Sweep="upg_ork_maddread_cleave",Fury="upg_ork_maddread_rampage";
 static readonly string[] order={Dig,Sweep,Fury};
 internal static bool Ready;
 internal static bool Explain(string key,int entity,out string title,out string body){
  title=body=null;
  if(key==null||!key.Contains("ork_maddread"))return false;
  if(key.Contains("_tunnel")){
   title="隧道";body="选择 75 范围内可抵达的地面。破土时击退 10 范围内的敌军，造成 70 伤害。右键移动到任一洞口可穿行，友军也可使用。持续 25 秒，冷却 30 秒。";
  }else if(key.Contains("_cleave")){
   title="劈斩与暴击";body="双钻头配合动力爪扫击前方敌军。每第六次挥击造成范围暴击。经过载具废料可恢复 300 点生命。";
  }else if(key.Contains("_rampage")){
   var p=Simulation.View(entity);title="暴怒";
   body=p.Rage?$"剩余护盾 {p.Shield:F0} / 1250    怒气 {p.Fury:F0} / 1000\n造成伤害可积攒怒气，满怒恢复 1375 点生命。":"濒死时获得 1250 点护盾，造成的伤害有 60% 转为怒气。攒满 1000 怒气恢复 1375 点生命，护盾先破则阵亡。暴怒中不能拾取废料。";
  }
  return title!=null;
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
 internal static void Configure(UpgradeSlotsData data,MultiStepAbilityData active,Faction faction){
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
    sim.SlotTag=id==Dig?"DefaultAbility":id==Sweep?"weapon":"trait";sim.Removable=false;sim._upgradeTime=1;
    sim._cachedCombinedUpgradeCosts=null;sim._upgradeCost=Array.Empty<ResourceCost>();
    up._Icon_k__BackingField=id==Dig?active.Icon:id==Sweep?UpgradeData.DataByName["upg_ork_deffdread_melee"].Icon:AbstractAbilityData.DataByName["abi_ork_bbossuniq_battlecry"].Icon;
    var spell=id==Dig?active:Passive(id,up.Icon);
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

