using KingArt.BattleLib.Messages.Public;
using KingArt.UI.DynamicElements.HealthBars;
namespace Tankbustas;

// At full health both sides of the fraction change together on expansion.
// Wake up the native health display even when the filled percentage stays 100%.
[HarmonyPatch(typeof(UnitHealthBarViewModel),nameof(UnitHealthBarViewModel.HandleUpgradeFinishedMessageFromManager))]
static class ExpansionHealth {
 static void Postfix(UnitHealthBarViewModel __instance,RelayMessage<UpgradeFinishedMessage> __0){
  if(!Factory.Active)return;
  var message=__0?.RelayedMessage;
  if(message==null||message.UpgradingEntityId!=__instance.EntityId||
     Array.IndexOf(Factory.Expansions,message.UpgradeIdentifier)<0)return;
  __instance._healthDirtyDuration=Math.Max(__instance._healthDirtyDuration,.5f);
  __instance.UpdateHealthProgress();
#if DEBUG
  Info($"Expansion health refresh {message.UpgradingEntityId} {message.UpgradeIdentifier} text={__instance.HealthAmountText}");
#endif
 }
}
