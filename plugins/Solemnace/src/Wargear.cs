using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Data.Actions;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Resources;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
namespace Solemnace;

internal static class Wargear {
 const string Prefix="upg_nec_trazyn_",Spell="abi_nec_trazyn_";
 internal const string StaffItem=Prefix+"obliterator",Protection=Prefix+"ward",Gallery=Prefix+"collector",Surrogate=Prefix+"host";
 internal const string CollectorId=Spell+"collector",HostId=Spell+"host",WardId=Spell+"ward";
 internal const int CostGallery=30,CostHost=40,Delay=120;
 const string Chrono="upg_nec_chronomancuniq_";
 static readonly (string id,string title,string desc)[] text={
  (StaffItem,"无情湮灭杖",$"近战武器。基础每秒伤害 {BaseDps}。"),
  (Protection,"特殊保护","常驻被动。塔拉辛具有 4+ 特殊保护。"),
  (Gallery,"远古收集者","选择地图上的可通行地面，传送一队巫妖卫士。无距离限制。冷却 120 秒，施放不消耗支配力。"),
  (Surrogate,"替身宿主","常驻被动。40 格内最近的己方死灵武士替塔拉辛承受全部生命伤害。附近没有武士时，塔拉辛正常受伤。")
 };
 internal static bool Translate(string key,ref string result){
  if(key.StartsWith("tooltip_abi_nec_trazyn_",StringComparison.Ordinal)||key.StartsWith("tooltip_upg_nec_trazyn_",StringComparison.Ordinal))key=key.Substring(8);
  if(key.StartsWith(Spell,StringComparison.Ordinal))key=Prefix+key.Substring(Spell.Length);
  if(!key.StartsWith(Prefix,StringComparison.Ordinal))return false;
  foreach(var (id,title,description) in text){
   if(!key.StartsWith(id,StringComparison.Ordinal)||(key.Length>id.Length&&key[id.Length]!='_'))continue;
   result=(key.Contains("desc",StringComparison.OrdinalIgnoreCase)||key.EndsWith("_text",StringComparison.Ordinal)||key.EndsWith("_content",StringComparison.Ordinal))?description:title;
   return true;
  }
  return false;
 }

 // Upgrade and installed-slot tooltips use different key conventions in the HUD.
 // Change only the custom title and body, keeping cost, requirements and time.
 static void Fill(ContextMenuTooltipViewModel tip,string key){
  if(tip==null||string.IsNullOrEmpty(key))return;
  foreach(var (id,title,desc) in text){
   if(id!=key)continue;
   tip.Title=title;
   tip.Description=desc;
   tip.HasDescription=true;
   return;
  }
 }
 [HarmonyPatch(typeof(UpgradeItemViewModel),"UpdateToolTip")]
 static class Offer {
  static void Postfix(UpgradeItemViewModel __instance){
   if(!Vault.Active||__instance._entityId!=Relics.owner||Relics.owner<0)return;
   Fill(__instance._tooltip,__instance.UpgradeIdentifier);
  }
 }
 [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"UpdateToolTip")]
 static class Equipped {
  static void Postfix(SingleUpgradeSlotItemViewModel __instance){
   if(!Vault.Active||__instance.EntityId!=Relics.owner||Relics.owner<0)return;
   Fill(__instance._tooltip,__instance.Identifier);
  }
 }
 // All three abilities use the game's own ability slots and UI. The two
 // passives have no action scripts. The save and health transfer run in combat.
 static MultiStepAbilityData Ability(string id,string icon){
  if(AbstractAbilityData.TryGetData(id,out var known))return known.Cast<MultiStepAbilityData>();
  bool summon=id==CollectorId;
  var template=AbstractAbilityData.DataByName[summon?"abi_nec_chronomancuniq_spawn_canoptek":"abi_nec_skorpekhlduniq_attacker_debuff"].Cast<MultiStepAbilityData>();
  var a=U.Instantiate(template);
  var s=a.SimulationData;
  if(s.Pointer==template.SimulationData.Pointer)throw new Exception("Shared ability data");
  a.name=a._identifier=id;
  a._Icon_k__BackingField=icon;
  a.ToolTipLocaKeyNameOverride=id+"_name";a.ToolTipLocaKeyDescriptionOverride=id+"_description";
  a.DoNotAppendToolTipFormat=true;
  a.RegisterOnMessageActions=new();a.ExecutionConditions=new();
  a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();
  a.OnStartExecutionActions=new();a.ExecutingAbilityActions=new();
  a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();
  a.AutoAbilityInfo=null;
  a.AbilityTag=summon?AbilityTag.UnitSpawning:AbilityTag.Buff;
  s.Execution=summon?AbilityExecution.Active:AbilityExecution.Passive;
  s.TargetType=summon?AbilityTargetType.Free:AbilityTargetType.Self;
  s.Prominence=summon?AbilityProminence.Foreground:AbilityProminence.Background;
  s._skirmishOverrides=new SkirmishOverrideCollection();
  s._cooldown=summon?Delay:0;s.CooldownRandomness=0;s._activeDuration=0;
  s._range=summon?-1:0;s.RotateTowardsTargetPosition=false;
  s.HaltBeforeExecuting=false;
  s.GroundTargetingApplicationTarget=MultiStepGroundTargetingApplicationTarget.OwnerBattleSlot;
  a.LegalizeType=AbilityLegalizeType.AnyLegal;
  if(summon){
   if(a.Steps.Count!=1||a.Steps._list[0].Pointer==template.Steps._list[0].Pointer)throw new InvalidOperationException("Invalid summon template");
   var step=a.Steps._list[0];
   var spawn=new SpawnUnitActionConfigData{
    UnitData=UnitData.DataByName[Guard],
    SimulationData=new SpawnUnitActionConfigSimulationData{
     SpawnedSource=EntitySpawnedSource.Ability,CombatStance=CombatStance.Defensive,
     LegalizePosition=true,SpawnFacingDirection=new Vectrics.Vector2D(1,0)
    }
   };
   step.Conditions=new();step.Actions=new();step.Actions._list.Add(spawn);
   step.ActionsDelay=0;step.TryTargetPositionIfNoTargetIsFound=true;
  }else a.Steps=new();
  a.Register();
  Info($"ability {a.Identifier} {s.Execution} {s.TargetType} range={s.Range} cd={s.Cooldown} {s.Steps.Count} steps {a.ToolTipLocaKeyName} {a.ToolTipLocaKeyDescription}");
  return a;
 }
 static UpgradeData Item(string id,string original,string tag,int cost,string spell=null){
  if(UpgradeData.TryGetData(id,out var existing))return existing;
  var src=UpgradeData.DataByName[Chrono+original];
  var up=U.Instantiate(src);
  var sim=up.SimulationData;
  if(sim.Pointer==src.SimulationData.Pointer)throw new Exception("Shared upgrade data");
  up._identifier=up.name=id;
  up.LocaKeyNameOverride=up.LocaKeyDescriptionOverride=id;
  up.DisplayName=id;up.HideIfConditionsFail=false;
  up.TransferableFromUpgrades=new();up.InterchangeableWithUpgrades=new();
  up.RevertEffects=new();up.PauseUpgradeConditions=new();
  sim._skirmishOverrides=new SkirmishOverrideCollection();
  sim.SlotTag=tag;sim.Removable=false;sim._upgradeTime=1;
  sim._cachedCombinedUpgradeCosts=null;
  sim._upgradeCost=cost==0?Array.Empty<ResourceCost>():new ResourceCost[]{new(ResourceType.Dominion,cost)};
  if(spell!=null){
   var effect=up.UpgradeEffects._list[0].Cast<AssignAbilityActionConfigData>();
   if(effect.Pointer==src.UpgradeEffects._list[0].Pointer)throw new Exception("Shared upgrade action");
   effect.Ability=Ability(spell,up.Icon);
  }
  up.Register();
  var fees=sim.UpgradeCost;
  if(cost>0&&(fees.Length!=1||fees[0].TypeOfResource!=ResourceType.Dominion||fees[0].Amount!=cost))throw new Exception("Incorrect Dominion cost");
  Info($"upgrade {id} slot={tag} cost={(cost>0?fees[0].ToString():"free")} name={up.LocaKeyName} desc={up.LocaKeyDescription}");
  return up;
 }
 internal static void Configure(UpgradeSlotsData data){
  var slots=new UpgradeSlotList();
  void Add(UpgradeData upgrade,bool preinstalled){
   var slot=new UpgradeSlotData{SlotTag=upgrade.SimulationData.SlotTag,SlotType=UpgradeSlotType.Single,AvailableUpgradeOptions=new()};
   if(preinstalled)slot.PreInstalledUpgradeData=upgrade;
   else slot.AvailableUpgradeOptions._list.Add(new SlotUpgradeOptionData{Upgrade=upgrade,UpgradeConditions=new(),SimulationData=new()});
   slots._list.Add(slot);
  }
  Add(Item(StaffItem,"weapon_default","weapon",0),true);
  Add(Item(Protection,"timefreeze_bubble","DefaultAbility",0,WardId),true);
  Add(Item(Gallery,"gateway","equipment",CostGallery,CollectorId),false);
  Add(Item(Surrogate,"emergencyholo","trait",CostHost,HostId),false);
  data.UpgradeSlots=slots;
 }
}
