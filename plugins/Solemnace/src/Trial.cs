#if DEBUG
using KingArt.Application;
using KingArt.RTSCamera.Public;
namespace Solemnace;
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial {
 static bool enabled=File.Exists(Path.Combine(Paths.PluginPath,"Solemnace","trial.once"));
 static int step,count,playing;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static GameSetupService setup;
 static void Inspect(string name){
  var u=UnitData.DataByName[name];var s=u.SimulationData;
  Info($"{name} base={u.BaseUnitIdentifier} hp={s.GetMaxHealth()} armor={s.Armor} save={s.InvulnerabilitySave}/{s._invulnerabilitySave} style={s.DefaultStyle} range={s.RangedCombatRange} melee={s.MeleeCombatRange} count={u.Models.Count} hero={s.IsHeroUnit}");
  string names="";
  foreach(var a in u.UnitySystemData._list)names+=a.Cast<Il2CppSystem.Object>().GetIl2CppType().Name+" ";
  Info(names);
  foreach(var a in Parts<AbilityLinkData>(u.UnitySystemData))Info("link "+a.Ability?.Identifier);
  foreach(var m in u.Models){
   var b=m.Model;Info($"body {b.Identifier} HP={b.SimulationData.MaxHealth} hero={b.IsHero} meleeDPM={b.VisualMeleeDamagePerMinute}");
   foreach(var w in Parts<WeaponData>(b.UnitySystemData)){
    var k=w.WeaponSharedData;var d=k.SimulationData;
    Info($"  {k.Identifier} name={w.Name} type={d.Type} enabled={w.SimulationData.Enabled} dmg={d.Damage} dpm={d.DamagePerMinute} cd={d.CooldownDuration} {d.ShootDuration}");
   }
  }
 }
 public static void Postfix(){
  if(!enabled)return;
  if(count++==0)File.Delete(Path.Combine(Paths.PluginPath,"Solemnace","trial.once"));
  try{
   if(count%500==0)Info($"test {count} step {step}");
   if(count>12000){Quit();return;}
   if(step==0 && count>=1800 && count%60==0){
    var config=ServiceLocator.GetService<KingArt.Serialization.IConfigService>();
    if(config==null || !config.TryGetScenarioConfig("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",out var scene,false))return;
    step++;
    foreach(var n in new[]{Source,Guard,Warrior,"unit_nec_skorpekhlduniq_default"}){try{Inspect(n);}catch(Exception e){Info(e);}}
    foreach(var h in scene.FactionsAvailableHeroes[Faction.Necron])Info("choice "+h);
    setup=ServiceLocator.GetService<GameSetupService>();
    task=setup.SetupGame(GameSetupType.Skirmish,scene,"",false,null,-1,null,GameDifficulty.Normal);
   }
   if(step==1 && task.IsCompleted){
    step++;Info($"setup {task.Result}");
    foreach(var item in setup.CurrentSetup.SetupSlots){
     Info($"slot {item.IsOccupiedByLocalPlayer} {item.BattleSetup.ChosenFaction}");
     if(!item.IsOccupiedByLocalPlayer)continue;
     item.SwitchFaction(Faction.Necron);
     item.ChangeFactionHero(Source);
     foreach(var id in item.BattleSetup.ChosenHeroIdentifiers)Info("picked "+id);
    }
    setup.StartSinglePlayerGameAsync(GameDifficulty.Normal);
   }
   if(step==2){
    var g=ServiceLocator.GetService<Game>();
    if(!g.IsBattleRunning || g.IsMultiplayerGame)return;
    playing++;
    if(playing%180==0){
     var slot=g.LocalPlayerBattleSlotId;
     if(Battle.UnitSystem.TryGetUnitsForBattleSlot(slot,out var ids))foreach(var id in ids){
      var u=Battle.UnitSystem.GetUnit(id);
      var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
      Info($"unit {u.Identifier} #{u.EntityId} HP {dm.CurrentHealth} save {dm.SyncInvulnerabilitySave} pos={u.Position.X},{u.Position.Y}");
     }
    }
    if(playing==540)Quit();
   }
  }catch(Exception e){log.LogError(e);Quit();}
 }
 static void Quit(){enabled=false;Info("Test ended");Application.Quit();}
}
#endif


