using Assets.Code.Data.EntityOrders;
using KingArt.BattleLib.Data.Overrides;
using KingArt.ListWrapper;
namespace MadDread;

internal static partial class Factory {
 static void InstallTunnel(UnitData u,UIEntityData ui){
  var template=AbstractAbilityData.DataByName["abi_nec_deathmark_teleportjump"].Cast<MultiStepAbilityData>();
  var a=U.Instantiate(template);
  if(a.SimulationData.Pointer==template.SimulationData.Pointer||a.Steps._list[0].Pointer==template.Steps._list[0].Pointer)
   throw new InvalidOperationException("Shared ability");
  a.name=a._identifier=Tunnel;
  a.ToolTipLocaKeyNameOverride=Tunnel+"_name";a.ToolTipLocaKeyDescriptionOverride=Tunnel+"_description";
  a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();a.OnStartExecutionActions=new();
  a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();a.ExecutingAbilityActions=new();
  a.RegisterOnMessageActions=new();a.ExecutionConditions=new();
  a.OnStartSfxAssignment=null;a.OnStopSfxAssignment=null;
  var sim=a.SimulationData;
  sim._skirmishOverrides=new SkirmishOverrideCollection();
  sim._cooldown=30;sim.CooldownRandomness=0;sim._range=75;sim.IsAllowedInCodiWhileExecuting=true;
  sim.HaltBeforeExecuting=true;sim.BlockingDuration=4.05f;sim.RotateTowardsTargetPosition=true;
  if(a.Steps._list.Count!=3)throw new Exception("Tunnel template changed");
  for(int i=0;i<3;i++){
   var step=a.Steps._list[i];
   step.AnimationClip=null;step.AlwaysUseFallbackDuration=true;step.Actions=new();step.Conditions=new();
   step.FallbackDuration=i==0?2.5f:i==2?1.53f:.03f;step.ActionsDelay=0;
   if(i==1&&!step.Cast<MoveAbilityStepData>().Teleport)throw new Exception("Teleport step missing");
  }
  a.Register();
  Panel.Configure(Find<UpgradeSlotsData>(u.UnitySystemData).Single(),a,u.SimulationData.Faction);
  Info($"Tunnel ready {a.Identifier}, range={sim.Range}, cd={sim.Cooldown}");
 }
}


