using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Public.Combat;
using KingArt.BattleLib.Upgrades;
using Unit=KingArt.BattleLib.Entities.Unit;
using V=Vectrics.Vector2D;
namespace Solemnace;

internal static class Relics {
 internal static volatile bool collector,host,online;
 static bool optionsReady;
 internal static volatile int owner=-1;
 internal static BattleSlotId side;
 static BattleSlotId[] slots=Array.Empty<BattleSlotId>();
 // Written and consumed only by the simulation. The HUD's owner and side
 // never select the units that can transfer damage.
 static readonly HashSet<int> carriers=new();
 internal static void SetSlots(IEnumerable<BattleSlotId> chosen){
  slots=chosen.Distinct().OrderBy(x=>(int)x).ToArray();
  Info("Trazyn slots="+string.Join(",",slots));
 }
 internal static int Tick=>Vault.game._battle.CurrentTick;
 internal static void Reset(){
  online=collector=host=optionsReady=false;owner=-1;
  carriers.Clear();slots=Array.Empty<BattleSlotId>();side=default;
 }
 internal static Unit Find()=>Find(side);
 static Unit Find(BattleSlotId slot){
  var us=Battle.UnitSystem;
  if(us==null||!us.TryGetUnitsForBattleSlot(slot,out var ids))return null;
  Unit best=null;
  foreach(var id in ids){
   if(us.GetUnitIdentifier(id)!=Lord)continue;
   var u=us.GetUnit(id);
   if(u!=null&&!u.IsMarkedForDelayedDeath&&Battle.CombatSystem.TryGetDamageModel(u.DamageModelId,out var dm)&&dm.Enabled&&dm.CurrentHealth>0&&
      (best==null||u.EntityId<best.EntityId))best=u;
  }
  return best;
 }
 internal static DamageModel Nearest(Unit source){
  var us=Battle.UnitSystem;float best=1600f;DamageModel result=null;
  if(!us.TryGetUnitsForBattleSlot(source.BattleSlotId,out var ids))return null;
  V p=source.Position;
  foreach(var id in ids){
   string s=us.GetUnitIdentifier(id);
   if(s==null||!s.StartsWith("unit_nec_warrior_",StringComparison.Ordinal)||s.Contains("targetDummy"))continue;
   var u=us.GetUnit(id);
   if(u==null||u.IsMarkedForDelayedDeath||u.BattleSlotId!=source.BattleSlotId)continue;
   V q=u.Position;float dx=q.X-p.X,dy=q.Y-p.Y,d=dx*dx+dy*dy;
   if(d>best||!Battle.CombatSystem.TryGetDamageModel(u.DamageModelId,out var dm)||!dm.Enabled||dm.CurrentHealth<=0)continue;
   if(d==best&&result!=null&&result.EntityId<u.EntityId)continue;
   best=d;result=dm;
  }
  return result;
 }
 [HarmonyPatch(typeof(DamageModel),"DoDamageToHealth")]
 static class Transfer {
  // Only the amount still payable after mitigation reaches this method.
  // Stay on the simulation thread. Never pass a managed DamageCause across a patch.
  static void Prefix(DamageModel __instance,ref float __0){
   if(!Vault.Active||__0<=0||!carriers.Contains(__instance.EntityId))return;
   try{
    if(!Battle.UnitSystem.TryGetUnit(__instance.EntityId,out Unit source)||source.Identifier!=Lord||!slots.Contains(source.BattleSlotId))return;
    for(int i=0;i<128 && __0>.00001f;i++){
     var recipient=Nearest(source);if(recipient==null)break;
     float hp=recipient.CurrentHealth,paid=0;
     float requested=MathF.Min(__0,hp);
     recipient.DoDamageToHealth(requested,ref paid,0);
     // Subtract the simulation's receipt. At 2100 HP subtracting two floats
     // can create a phantom residual on small continuous-damage ticks.
     float loss=hp-recipient.CurrentHealth;
     float applied=paid>0&&float.IsFinite(paid)?MathF.Min(paid,requested):MathF.Min(loss,requested);
     if(!(applied>0))break;
     __0=MathF.Max(0,__0-applied);
#if DEBUG
     Info($"host paid={paid} loss={loss} recipient={recipient.EntityId} remainder={__0}");
#endif
    }
   }catch(Exception e){log.LogError(e);}
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
 static class Sim {
  static void Postfix(ResourceSystem __instance){
   if(!Vault.Active)return;
   try{
    if(!optionsReady){
     if(Battle.UpgradeSystem==null)return;
     foreach(var slot in slots)RegisterOptions(slot);
     optionsReady=true;
    }
    carriers.Clear();
    var system=Battle.AbilitySystem;
    if(system==null)return;
    int local=-1;
    foreach(var slot in slots){
     var u=Find(slot);if(u==null)continue;
     int id=u.EntityId;
     if(system.HasAbility(KingArt.BattleLib.Abilities.AbilityType.MultiStep,id,Wargear.HostId,out _,true))carriers.Add(id);
     if(online&&slot==side)local=id;
    }
    owner=local;
#if DEBUG
    host=carriers.Contains(local);
    collector=local>=0&&system.HasAbility(KingArt.BattleLib.Abilities.AbilityType.MultiStep,local,Wargear.CollectorId,out _,true);
#endif
   }catch(Exception e){log.LogError(e);}
  }
 }
 [HarmonyPatch(typeof(Updater),nameof(Updater.Update))]
 static class Ready {
  static void Postfix(){
   var g=Vault.game;if(g==null||!g.IsBattleRunning||online)return;
   try{
    if(g._battle.CurrentTick<4)return;
    side=g.LocalPlayerBattleSlotId;online=true;Portrait.Bind();
   }catch(Exception e){log.LogError(e);}
  }
 }
 // Register on the simulation clock for every selected slot, including remote peers.
 static void RegisterOptions(BattleSlotId slot){
   var system=Battle.UpgradeSystem;
   if(system==null)return;
   foreach(var id in new[]{Wargear.StaffItem,Wargear.Protection,Wargear.Gallery,Wargear.Surrogate})
    system.SetUpgradeOptionStatus(slot,id,UpgradeOptionModel.UpgradeOptionStatus.Visible,UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
   Info("Registered wargear options for battle slot "+slot);
 }
}
