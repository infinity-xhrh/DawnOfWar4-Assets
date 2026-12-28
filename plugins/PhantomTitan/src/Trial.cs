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
namespace PhantomTitan;
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial{
 static readonly string flag=Path.Combine(Folder,"trial.once");
 static bool on=File.Exists(flag);
 static string id;
 static int stage,frame,wait,tick,foe=-1,actor=-1,photos;
 static float at;
 static GameSetupService setup;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static ProductionUnitsViewModel button;
 static V site;
 static void Capture(string label){
  ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","PhantomTitan",id+"-"+label+".png"));
  Info("Photo "+label);
 }
 static void Finish(string reason){on=false;Info("Test ended "+reason);Application.Quit();}
 [HarmonyPatch(typeof(ProductionUnitsViewModel),"Update")]
 static class FindButton{
  static void Postfix(ProductionUnitsViewModel __instance){
   if(on&&__instance.ProductionOptionActor?.Identifier==UnitKey&&__instance.Identifier==UnitKey)button=__instance;
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),"RemoveResourceInternal")]
 static class Debits{
  static void Prefix(ResourceType __1,ResourceChangeReason __2,float __3,int __4){
   if(on&&__3>=200)Info($"PAID {__1} {__3} {__2} entity={__4}");
  }
 }
 static Squad Find(string key,int owner){
  foreach(var eid in Battle.UnitSystem.GetUnitIds()){
   var u=Battle.UnitSystem.GetUnit(eid);
   if(u.Identifier==key&&(owner<0||(int)u.BattleSlotId==owner))return u;
  }
  return null;
 }
 static void Postfix(){
  if(!on)return;
  try{
   if(frame==0){id=File.ReadAllText(flag).Trim();File.Move(flag,Path.Combine(Folder,"trial.done"),true);Application.runInBackground=true;}
   if(frame++%900==0)Info($"Trial {id} frame={frame} stage={stage} tick={tick}");
   if(frame>52000){Finish("timeout");return;}
   if(stage==0){
    if(frame%60!=0)return;
    var game=ServiceLocator.GetService<Game>();
    if(game==null)return;
    if(game.IsGameRunning){on=false;return;}
    if(game.State.ToString()!="Offline"||ServiceLocator.GetService<IApplicationStateHandler>()?.CurrentState!=ApplicationState.MainMenu||
     ServiceLocator.GetService<IApplicationSequenceService>()?.IsDone!=true||ServiceLocator.GetService<ILoadingManager>()?.IsLoading!=false)return;
    var config=ServiceLocator.GetService<KingArt.Serialization.IConfigService>();
    if(config==null||!config.TryGetScenarioConfig("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",out var scene,false)){if(frame>4400)Finish("map unavailable");return;}
    stage=1;setup=ServiceLocator.GetService<GameSetupService>();
    task=setup.SetupGame(GameSetupType.Skirmish,scene,"",false,null,-1,null,GameDifficulty.Normal);
   }
   if(stage==1&&task.IsCompleted){
    if(!task.Result){Finish("setup failure");return;}
    foreach(var seat in setup.CurrentSetup.SetupSlots)if(seat.IsOccupiedByLocalPlayer)seat.SwitchFaction(Faction.SpaceMarine);
    Info("Singleplayer setup done");stage=2;
   }
   if(stage==2&&++wait>90){stage=3;setup.StartSinglePlayerGameAsync(GameDifficulty.Normal);}
   if(stage<3)return;
   var g=ServiceLocator.GetService<Game>();
   if(!g.IsBattleRunning||g.IsMultiplayerGame||g._battle.CurrentTick<20)return;
   if(!Factory.Active){Finish("no factory");return;}
   var side=g.LocalPlayerBattleSlotId;
   var cam=ServiceLocator.GetService<ICameraManager>();
   tick++;
   if(tick==1){
    var hqs=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetHqEntitiesOfBattleSlot(side,hqs);
    var h=hqs[0];Battle.StructureSystem.IsStructure(h,out var sid);site=Battle.StructureSystem.GetStructurePosition(sid);
    Info($"HQ {h} {site} slot {side}");
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,h,side);
    cam.MoveTo(new Vector3(site.X,0,-site.Y));
    if(Battle.ProductionSystem.IsProductionProvider(h,out var pid)){
     var opts=new Il2CppSystem.Collections.Generic.List<ProductionOptionId>();Battle.ProductionSystem.GetAvailableProductionOptionsFill(pid,opts);
     foreach(var oid in opts){var m=Battle.ProductionSystem.GetProductionOption(oid);
      Info($"HQ option {m.Identifier} {m.BuildTime} {m.Status} pop={m.PopulationCost}");}
    }
   }
   if(tick==48){
    Info($"low funds: {button?.Title} missing={button?.IsMissingResources}");
    foreach(var res in new[]{ResourceType.Requisition,ResourceType.Power})Battle.ResourceSystem.SetResource(side,res,ResourceChangeReason.Scripting,2400);
   }
   if(tick==95)Capture("hq");
   if(tick==115){
    Info($"button {button?.Title} active={button?.IsInteractable} locked={button?.IsLocked} missing={button?.IsMissingResources}");
    if(button==null){Finish("no button");return;}
    button.ProduceUnit();at=Time.time;
   }
   if(tick==161){
    int n=Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(side,UnitKey);
    Info($"queued {n}");Capture("queue");
    if(n<1){Finish("not queued");return;}
    stage=4;
   }
   if(stage<4)return;
   if(stage==4){
    if(Time.time-at>95){Finish("not produced");return;}
    if(tick%10!=0)return;
    var u=Find(UnitKey,(int)side);if(u==null)return;
    actor=u.EntityId;Info($"PRODUCED {actor} after {Time.time-at}s HP={Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth} at={u.Position}");
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);
    cam.RotateYToEuler(121);at=Time.time;stage=5;
   }
   if(!Battle.UnitSystem.TryGetUnit(actor,out Squad titan)){Finish("lost");return;}
   var p=titan.Position;float t=Time.time-at;
   if(tick%8==0){
    if(t>5)cam.RotateYToEuler(147);
    cam.MoveTo(new Vector3(p.X+(t>5?4.8f:7.6f),0,-p.Y-(t>5?7.1f:4.4f)));
    cam.SetZoomRaw(t<4?.7f:t<12?.73f:t<21?.69f:.93f);
   }
   if(stage==5&&t>2.8f){Capture("idle");stage++;}
   if(stage==6&&t>4){g.Move(new V(site.X-40,site.Y-54),new V(-.43f,-.903f),-1,false);stage++;}
   if(stage==7&&t>7){Capture("walk");stage++;}
   if(stage==8&&t>11){
    Capture("walk2");
    g.SpawnUnit("unit_ork_deffdread_bigshoota_default",(BattleSlotId)2,0,new V(p.X-21,p.Y-33),0,1,EntitySpawnedSource.Production,1);
    stage++;
   }
   if(stage==9&&t>11.6f&&Find("unit_ork_deffdread_bigshoota_default",2) is {} target){
    foe=target.EntityId;Info($"Attack {foe} at {target.Position} HP={Battle.CombatSystem.GetDamageModel(target.DamageModelId).CurrentHealth}");
    g.Attack(foe,false);stage++;
   }
   if(t>12.5f+photos*1.27f&&photos<16){
    if(foe>0&&Battle.UnitSystem.TryGetUnit(foe,out Squad enemy))
     Info($"enemy HP={Battle.CombatSystem.GetDamageModel(enemy.DamageModelId).CurrentHealth} Titan {p}");
    Capture("battle"+photos++);
   }
   if(stage==10&&t>21){
    g.SpawnUnit("unit_ork_choppaboy_choppa_default",(BattleSlotId)2,0,new V(p.X-2,p.Y-5),0,1,EntitySpawnedSource.Production,1);stage++;
   }
   if(stage==11&&t>21.45f){g.ChangeCombatStyle(CombatStyle.Melee);stage++;}
   if(stage==12&&t>22){
    foreach(var eid in Battle.UnitSystem.GetUnitIds()){
     var u=Battle.UnitSystem.GetUnit(eid);
     if((int)u.BattleSlotId==2&&u.Identifier=="unit_ork_choppaboy_choppa_default"&&Math.Abs(u.Position.X-p.X)<16&&Math.Abs(u.Position.Y-p.Y)<16){
      foe=u.EntityId;g.Attack(foe,false);Info("Melee vs "+foe);stage++;break;
     }
    }
   }
   if(t>34)Finish("complete");
  }catch(Exception ex){Msg.LogError("Trial "+ex);Finish("error");}
 }
}
#endif
