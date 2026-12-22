using KingArt.BattleLib.Actors;
using KingArt.UI.DataBindingItems.InGameHud;
namespace KillaKans;

// The HUD binds a maximum of four separate choices per column. The fitted
// weapon already has its own button, and stays registered for later refitting.
[HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"GetValidUpgradeOptions")]
static class Loadout {
 static void Postfix(SingleUpgradeSlotItemViewModel __instance,Il2CppSystem.Collections.Generic.List<UpgradeOptionActor> __0){
  if(!Factory.Active||__0==null||__0.Count==0||__0[0]?.Identifier?.StartsWith(Item,StringComparison.Ordinal)!=true||__instance.SlotTag!="equipment")return;
  var id=__instance.UpgradeSlotActor?.SlottedUpgrade;
  if(string.IsNullOrEmpty(id))id=__instance.Identifier;
  if(string.IsNullOrEmpty(id))id=Gear[0];
  for(int i=__0.Count-1;i>=0;i--)if(__0[i]?.Identifier==id)__0.RemoveAt(i);
#if DEBUG
  Info("HUD filtered "+id+" count="+__0.Count);
#endif
 }
}
