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
 internal static int Tick=>Vault.game._battle.CurrentTick;
 internal static void Reset(){
  online=collector=host=optionsReady=false;owner=-1;
 }
 internal static Unit Find(){
  var us=Battle.UnitSystem;
  if(us==null||!us.TryGetUnitsForBattleSlot(side,out var ids))return null;
  foreach(var id in ids){
   if(us.GetUnitIdentifier(id)!=Lord)continue;
   var u=us.GetUnit(id);
   if(u!=null&&!u.IsMarkedForDelayedDeath&&Battle.CombatSystem.TryGetDamageModel(u.DamageModelId,out var dm)&&dm.Enabled&&dm.CurrentHealth>0)return u;
  }
  return null;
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
   if(!host||!online||__0<=0||__instance.EntityId!=owner)return;
   try{
    if(!Battle.UnitSystem.TryGetUnit(owner,out Unit source)||source.Identifier!=Lord||source.BattleSlotId!=side)return;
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
   }catch(Exception e){host=false;log.LogError(e);}
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
 static class Sim {
  static void Postfix(ResourceSystem __instance){
   if(!online||!Vault.Active)return;
   try{
    if(!optionsReady){
     if(Battle.UpgradeSystem==null)return;
     Ready.RegisterOptions();optionsReady=true;
    }
    var u=Find();owner=u?.EntityId??-1;
    var system=Battle.AbilitySystem;
    host=u!=null&&system.HasAbility(KingArt.BattleLib.Abilities.AbilityType.MultiStep,owner,Wargear.HostId,out _,true);
    collector=u!=null&&system.HasAbility(KingArt.BattleLib.Abilities.AbilityType.MultiStep,owner,Wargear.CollectorId,out _,true);
   }catch(Exception e){online=false;log.LogError(e);}
  }
 }
 [HarmonyPatch(typeof(Updater),nameof(Updater.Update))]
 static class Ready {
  static void Postfix(){
   var g=Vault.game;if(g==null||!g.IsBattleRunning||g.IsMultiplayerGame||online)return;
   try{
    if(g._battle.CurrentTick<4)return;
    side=g.LocalPlayerBattleSlotId;online=true;Portrait.Bind();
   }catch(Exception e){log.LogError(e);}
  }
  // The skirmish slot uses an explicit upgrade whitelist, so custom upgrades are
  // unknown to UpgradeSystem until their option models exist for this slot.
  internal static void RegisterOptions(){
   var system=Battle.UpgradeSystem;
   if(system==null)return;
   foreach(var id in new[]{Wargear.StaffItem,Wargear.Protection,Wargear.Gallery,Wargear.Surrogate})
    system.SetUpgradeOptionStatus(side,id,UpgradeOptionModel.UpgradeOptionStatus.Visible,UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
   Info("Registered wargear options for battle slot "+side);
  }
 }
}
