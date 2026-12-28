#if DEBUG
using KingArt.Application;
using KingArt.GameCore.ApplicationState;
using KingArt.GameCore.ApplicationSequences;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;
using KingArt.RTSCamera.Public;
using V=Vectrics.Vector2D;
using Squad=KingArt.BattleLib.Entities.Unit;
using Updater=KingArt.GameCore.Internal.ApplicationUpdater.ApplicationUpdateBehaviour;
namespace ImperialPaladin;

// Debug only. Place a fresh trial.once next to the DLL, e.g. S1 (desert),
// C1 (custom foundry), Sfast2 or Cfast2 (spawn directly, no production test).
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial {
 const string Desert="DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01";
 const string Foundry="HiveCity_Manufactorum_Custom_MidRich_4P";
 const string VehicleTarget="unit_ork_deffdread_bigshoota_default";
 const string InfantryTarget="unit_ork_choppaboy_choppa_default";
 static readonly string flag=Path.Combine(Folder,"trial.once");
 static volatile bool on=File.Exists(flag)&&(DateTime.UtcNow-File.GetLastWriteTimeUtc(flag)).TotalSeconds is >=0 and <120;
 static string id,map;
 static bool fast,owned,started;
 static int stage,frame,wait,tick,hq=-1,foe=-1,actor=-1,photos,lastTick=-1;
 static volatile bool paidReq,paidPower;
 static bool rangedHit,meleeHit,recordMetrics=true;
 static float at,begin;
 static GameSetupService setup;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static ProductionUnitsViewModel button;
 static BattleSlotId opponent;
 static V site,origin;
 static readonly HashSet<int> existing=new();
 static readonly HashSet<string> causes=new();

 static void Capture(string label){
  ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","ImperialPaladin",id+"-"+label+".png"));
  Info("Photo "+label);
 }
 static void Finish(string reason){
  on=false;
  Info($"Test ended {reason} stage={stage} fast={fast} payment={paidReq}/{paidPower} rangedHPDrop={rangedHit} meleeHPDrop={meleeHit}");
  if(owned)Application.Quit();
 }
 [HarmonyPatch(typeof(ProductionUnitsViewModel),"Update")]
 static class FindButton{
  static void Postfix(ProductionUnitsViewModel __instance){
   if(on&&stage==3&&__instance.ProductionOptionActor?.Identifier==UnitKey&&__instance.Identifier==UnitKey)button=__instance;
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),"RemoveResourceInternal")]
 static class Debits{
  static void Prefix(ResourceType __1,ResourceChangeReason __2,float __3,int __4){
   if(!on||hq<0||__4!=hq||__3<1)return;
   Info($"PAID {__1} {__3} {__2} entity={__4}");
   if(stage!=3||tick<115||fast||__2!=ResourceChangeReason.Production)return;
   if(__1==ResourceType.Requisition&&__3==1250)paidReq=true;
   if(__1==ResourceType.Power&&__3==225)paidPower=true;
  }
 }
 static Squad Find(string key,BattleSlotId owner){
  Squad result=null;
  foreach(var eid in Battle.UnitSystem.GetUnitIds()){
   var u=Battle.UnitSystem.GetUnit(eid);
   if(u.Identifier==key&&u.BattleSlotId==owner&&!existing.Contains(u.EntityId)&&
      (result==null||u.EntityId<result.EntityId))result=u;
  }
  return result;
 }
 static void SpawnTarget(Game g,string key,V pos){
  existing.Clear();
  foreach(var eid in Battle.UnitSystem.GetUnitIds())existing.Add(Battle.UnitSystem.GetUnit(eid).EntityId);
  g.SpawnUnit(key,opponent,0,pos,0,1,EntitySpawnedSource.Production,1);
  Info($"Spawn target {key} slot={opponent} at {pos}");
 }
 static float initialHp;
 static void Attack(Game g,Squad target,string kind){
  foe=target.EntityId;
  initialHp=Battle.CombatSystem.GetDamageModel(target.DamageModelId).CurrentHealth;
  Info($"{kind} vs {foe} at {target.Position} HP={initialHp}");
  g.Attack(foe,false);
 }
 // The defender can take allied damage. Record actual sources where the
 // engine exposes them, and report raw HP changes separately.
 static void Observe(Squad unit,int simTick){
  if(simTick==lastTick||foe<0)return;
  lastTick=simTick;
  if(!Battle.UnitSystem.TryGetUnit(foe,out Squad target))return;
  var dm=Battle.CombatSystem.GetDamageModel(target.DamageModelId);
  if(dm.CurrentHealth<initialHp){
   if(stage==10)rangedHit=true;
   if(stage==13)meleeHit=true;
  }
  if(!recordMetrics)return;
  try{
  if(dm.MetricsId==DamageMetricsId.Invalid)return;
  var metrics=Battle.CombatSystem.GetDamageMetrics(dm.MetricsId);
  if(metrics==null||!metrics.TakenDamageThisTick)return;
  var hit=metrics.LastDamageCause;
  if(hit==null)return;
  string key=$"{hit.AttackerEntityId} -> {foe} type={hit.Type} weapon={hit.WeaponIdentifier} source={hit.SourceWeaponIdentifier}";
  if(causes.Add(key))Info($"HIT {key} tick={simTick} HP={dm.CurrentHealth} Paladin={unit.EntityId}");
  }catch(Exception ex){recordMetrics=false;Msg.LogWarning("Metrics unavailable: "+ex.Message);}
 }
 static void CheckHQ(Game g,BattleSlotId side,ICameraManager cam){
  var ids=new Il2CppSystem.Collections.Generic.List<int>();
  Battle.StructureSystem.GetHqEntitiesOfBattleSlot(side,ids);
  if(ids.Count==0||!Battle.StructureSystem.IsStructure(hq=ids[0],out var sid))throw new Exception("HQ unavailable");
  site=Battle.StructureSystem.GetStructurePosition(sid);
  opponent=(BattleSlotId)2;
  if(!Battle.BattleParticipantSystem.IsEnemy(side,opponent)){
   if(map!=Foundry)throw new Exception("Missing skirmish opponent");
   opponent=(BattleSlotId)3;
   if(!Battle.BattleParticipantSystem.IsEnemy(side,opponent))opponent=(BattleSlotId)4;
   if(!Battle.BattleParticipantSystem.IsEnemy(side,opponent))throw new Exception("Missing foundry opponent");
  }
  Info($"HQ {hq} {site} slot {side} enemy={opponent}");
  g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,hq,side);
  cam.MoveTo(new Vector3(site.X,0,-site.Y));
  if(!Battle.ProductionSystem.IsProductionProvider(hq,out var pid))throw new Exception("No production at HQ");
  var opts=new Il2CppSystem.Collections.Generic.List<ProductionOptionId>();
  Battle.ProductionSystem.GetAvailableProductionOptionsFill(pid,opts);
  int ours=0,native=0;
  foreach(var oid in opts){
   var m=Battle.ProductionSystem.GetProductionOption(oid);
   Info($"HQ option {m.Identifier} {m.BuildTime} ticks {m.Status} pop={m.PopulationCost}");
   if(m.Identifier==NativeOption)native++;
   if(m.Identifier!=UnitKey)continue;
   ours++;
   if(m.PopulationCost!=22||m.BuildTime!=SimulationConversionUtil.SecondsToTicks(55))
    Msg.LogError("Unexpected Paladin population/build time");
  }
  if(ours!=1||native!=1)throw new Exception($"Missing or duplicate production options Paladin={ours} native={native}");
 }
 static void Setup(){
  if(stage==0){
   if(frame%60!=0)return;
   var game=ServiceLocator.GetService<Game>();
   if(game==null)return;
   if(game.IsGameRunning){on=false;return;}
   if(game.State.ToString()!="Offline"||ServiceLocator.GetService<IApplicationStateHandler>()?.CurrentState!=ApplicationState.MainMenu||
      ServiceLocator.GetService<IApplicationSequenceService>()?.IsDone!=true||ServiceLocator.GetService<ILoadingManager>()?.IsLoading!=false)return;
   var config=ServiceLocator.GetService<KingArt.Serialization.IConfigService>();
   owned=true;
   if(config==null||!config.TryGetScenarioConfig(map,out var scene,false)){if(Time.realtimeSinceStartup-begin>100)Finish("map unavailable");return;}
   stage=1;setup=ServiceLocator.GetService<GameSetupService>();
   task=setup.SetupGame(GameSetupType.Skirmish,scene,"",false,null,-1,null,GameDifficulty.Normal);
  }
  if(stage==1&&task.IsCompleted){
   if(!task.Result){Finish("setup failure");return;}
   if(setup.CurrentSetup.SetupType!=GameSetupType.Skirmish||setup.CurrentSetup.IsMultiplayer){owned=false;on=false;return;}
   foreach(var seat in setup.CurrentSetup.SetupSlots)if(seat.IsOccupiedByLocalPlayer)seat.SwitchFaction(Faction.SpaceMarine);
   Info("Singleplayer setup done "+map);stage=2;
  }
  if(stage==2&&++wait>90){
   if(setup.CurrentSetup?.SetupType!=GameSetupType.Skirmish||setup.CurrentSetup.IsMultiplayer){owned=false;on=false;return;}
   stage=3;setup.StartSinglePlayerGameAsync(GameDifficulty.Normal);
  }
 }
 static void Postfix(){
  if(!on)return;
  try{
   if(frame==0){
    id=File.ReadAllText(flag).Trim();
    if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[SC](?:fast)?[0-9]{0,5}$")){on=false;Info("Invalid trial.once");return;}
    map=id[0]=='C'?Foundry:Desert;fast=id.Contains("fast");
    File.Move(flag,Path.Combine(Folder,"trial.done"),true);
    Application.runInBackground=true;begin=Time.realtimeSinceStartup;
   }
   if(frame++%900==0)Info($"Trial {id} frame={frame} stage={stage} tick={tick}");
   if(Time.realtimeSinceStartup-begin>620){Finish("timeout");return;}
   if(stage<3){Setup();return;}
   var g=ServiceLocator.GetService<Game>();
   if(!g.IsBattleRunning){if(started)Finish("battle interrupted");return;}
   if(g.IsMultiplayerGame){owned=false;on=false;return;}
   if(g._battle.CurrentTick<20)return;
   started=true;
   if(!Factory.Active){Finish("no factory");return;}
   var side=g.LocalPlayerBattleSlotId;
   var cam=ServiceLocator.GetService<ICameraManager>();
   tick++;
   if(tick==1)CheckHQ(g,side,cam);
   if(tick==48){
    Info($"low funds: {button?.Title} missing={button?.IsMissingResources}");
    foreach(var res in new[]{ResourceType.Requisition,ResourceType.Power})Battle.ResourceSystem.SetResource(side,res,ResourceChangeReason.Scripting,2400);
   }
   if(tick==95)Capture("hq");
   if(tick==115){
    Info($"button {button?.Title} active={button?.IsInteractable} locked={button?.IsLocked} missing={button?.IsMissingResources}");
    if(Find(UnitKey,side)!=null){Finish("unexpected starting Paladin");return;}
    at=Time.time;
    if(fast){
     Info("FAST direct spawn: production skipped");
     g.SpawnUnit(UnitKey,side,0,new V(site.X-18,site.Y-16),0,1,EntitySpawnedSource.Production,1);stage=4;
    }else{
     if(button?.IsInteractable!=true){Finish("no active button");return;}
     button.ProduceUnit();
    }
   }
   if(!fast&&tick==161){
    int n=Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(side,UnitKey);
    Info($"queued {n} payment={paidReq}/{paidPower}");Capture("queue");
    if(n!=1){Finish("wrong queue count");return;}
    if(!paidReq||!paidPower)Msg.LogError("Expected 1250 requisition and 225 power debits not observed");
    stage=4;
   }
   if(stage<4)return;
   if(stage==4){
    if(Time.time-at>(fast?10:100)){Finish("not produced");return;}
    if(tick%10!=0)return;
    var u=Find(UnitKey,side);if(u==null)return;
    actor=u.EntityId;var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
    Info($"{(fast?"SPAWNED":"PRODUCED")} {actor} after {Time.time-at}s HP={dm.CurrentHealth}/{dm.MaxHealth} armor={dm.Armor} at={u.Position} range={u.AttackRange}/{u.MeleeRange}");
    if(dm.MaxHealth!=13500)Msg.LogError("Unexpected max HP");
    foreach(var member in u.Members)Info($"Member {member.Identifier} #{member.EntityId}");
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);
    cam.RotateYToEuler(121);at=Time.time;stage=5;
   }
   if(!Battle.UnitSystem.TryGetUnit(actor,out Squad unit)){Finish("lost");return;}
   var p=unit.Position;float t=Time.time-at;
   if(tick%6==0){
    if(t>5)cam.RotateYToEuler(147);
    cam.MoveTo(new Vector3(p.X+(t>5?3.6f:5.6f),0,-p.Y-(t>5?5.3f:3.2f)));
    cam.SetZoomRaw(t<4?.60f:t<8?.70f:t<12?.83f:t<21?.69f:t<27?.78f:.55f);
   }
   if(stage==5&&t>1.1f){Battle.OrderSystem.AddHaltOrder(actor);stage++;}
   if(stage==6&&t>3){origin=p;Capture("idle");stage++;}
   if(stage==7&&t>4){g.Move(new V(site.X-40,site.Y-54),new V(-.43f,-.903f),-1,false);stage++;}
   if(stage==8&&t>7){Info($"Move {origin} -> {p}");Capture("walk");stage++;}
   if(stage==9&&t>11){
    Capture("walk2");
    SpawnTarget(g,VehicleTarget,map==Foundry?new V(p.X+13,p.Y-28):new V(p.X-21,p.Y-33));
    stage=90;
   }
   if(stage==90&&t>11.6f&&Find(VehicleTarget,opponent) is {} target){Attack(g,target,"Ranged");stage=10;}
   if(stage==90&&t>17){Finish("ranged target missing");return;}
   if(stage==10&&t>21){
    foe=-1;
    SpawnTarget(g,InfantryTarget,new V(p.X-2,p.Y-5));stage++;
   }
   if(stage==11&&t>21.45f){g.ChangeCombatStyle(CombatStyle.Melee);stage++;}
   if(stage==12&&t>22&&Find(InfantryTarget,opponent) is {} victim){Attack(g,victim,"Melee");stage++;}
   if(stage==12&&t>27){Finish("melee target missing");return;}
   Observe(unit,g._battle.CurrentTick);
   if(t>12.5f+photos*1.27f&&photos<16){
    if(foe>0&&Battle.UnitSystem.TryGetUnit(foe,out Squad enemy))
     Info($"enemy {foe} HP={Battle.CombatSystem.GetDamageModel(enemy.DamageModelId).CurrentHealth} Paladin {p}");
    Capture("battle"+photos++);
   }
   if(t>34)Finish(rangedHit&&meleeHit?"complete":"missing target HP drop");
  }catch(Exception ex){Msg.LogError("Trial "+ex);Finish("error");}
 }
}
#endif



