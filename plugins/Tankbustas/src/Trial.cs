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
namespace Tankbustas;
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial{
 static readonly string flag=Path.Combine(Folder,"trial.once");
 internal static bool on=File.Exists(flag)&&(DateTime.UtcNow-File.GetLastWriteTimeUtc(flag)).TotalMinutes<5;
 static string id;
 static int stage,frame,wait,tick,foe=-1,actor=-1,photos;
 static float at;
 static GameSetupService setup;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static ProductionUnitsViewModel button,stockButton;
 static int nativeStart,other;
 static bool completed;
 static readonly SingleUpgradeSlotItemViewModel[] slots=new SingleUpgradeSlotItemViewModel[2];
 static readonly UpgradeItemViewModel[] items=new UpgradeItemViewModel[2];
 static KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel card;
 [HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"Update")]
 static class SelectionCard{
  static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){
   if(on&&actor>=0&&__instance._mainSelectionEntityId==actor)card=__instance;
  }
 }
 [HarmonyPatch(typeof(UpgradeItemViewModel),"Update")]
 static class ExpansionChoice{
  static void Postfix(UpgradeItemViewModel __instance){
   if(!on||actor<0||__instance._entityId!=actor)return;
   int tier=Array.IndexOf(Factory.Expansions,__instance.UpgradeIdentifier);
   if(tier>=0)items[tier]=__instance;
  }
 }
 [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"Update")]
 static class ExpansionButton{
  static void Postfix(SingleUpgradeSlotItemViewModel __instance){
   if(!on||actor<0||__instance.EntityId!=actor)return;
   int index=__instance.SlotTag switch {"moremodels"=>0,"moremodels2"=>1,_=>-1};
   if(index>=0)slots[index]=__instance;
  }
 }
 static void Inspect(Squad squad,int expected,int active){
  Battle.VeterancySystem.TryGetLevel(squad.VeterancyId,out int level,out int max);
  int rokkits=0;foreach(var member in squad.Members)if(member.Identifier==Boy)rokkits++;
  var health=Battle.CombatSystem.GetDamageModel(squad.DamageModelId);
  var bar=card?.UnitHealthBarViewModel;
  Info($"HUD actor={card?._mainSelectionEntityId} key={card?._entityIdentifier} count={card?.UnitCountText} size={card?._prevMaxMemberCount} hp={bar?.HealthAmountText} cached={bar?._prevHealth}/{bar?._prevMaxHealth} id={bar?.EntityId} visual={card?.CombatSystemService.GetHealth(card._damageModelActorId)}/{card?.CombatSystemService.GetMaxHealth(card._damageModelActorId)}");
  Info($"EXPAND actor={actor} level={level}/{max} members={squad.MemberCount}/{squad.MaxMemberCount} rokkits={rokkits} hp={health.CurrentHealth}/{health.GetMaxHealthWithCurrentMembers()}");
  int n=0;foreach(var s in Battle.UpgradeSystem.GetUpgradeSlots(actor)){
   Info($"Slot {n} installed={s._installedUpgradeIdentifier} state={s.SlotState} options={s.UpgradeOptions.Count}");
   n++;
  }
  if(n!=2||squad.MemberCount!=expected||squad.MaxMemberCount!=expected||rokkits!=expected)throw new Exception("Unexpected squad or expansion slots");
  for(int i=0;i<2;i++){
   var item=items[i];var slot=slots[i];
   Info($"EXPAND UI {i} id={item?.UpgradeIdentifier} entity={item?._entityId} active={item?.IsInteractable} reason={item?._currentUnavailableReason} open={item?.UpgradeMenuVisible} available={slot?.HasAvailableOptions} title={item?._tooltipTitle} desc={item?._localizedTooltipDescription}");
   // Locked cards can still be interacted with to open the menu/tooltip.
   if(slot==null||item==null||item._entityId!=actor||slot.HasAvailableOptions!=(i==active))
    throw new Exception("Incorrect upgrade availability at tier "+(i+1));
  }
 }
 static void ExpansionRun(Squad squad,float t,ICameraManager cam){
  var p=squad.Position;
  if(tick%5==0){cam.MoveTo(new Vector3(p.X,0,-p.Y));cam.SetZoomRaw(.36f);}
  void Level(int target){
   Battle.VeterancySystem.SetToLevel(actor,target);stage++;at=Time.time;
  }
  void Buy(int i){
   var key=Factory.Expansions[i];
   if(items[i]?._entityId==actor&&items[i].UpgradeIdentifier==key){
    Info("Execute "+key);items[i].Execute();
   }else if(Battle.UpgradeSystem.TryGetUpgradeOption(squad.BattleSlotId,key,out var opt)){
    Info($"Test via command {key} status={opt.Status}");
    ServiceLocator.GetService<Game>().StartUpgrade(actor,squad.BattleSlotId,opt.ModelId,i);
   }else throw new Exception("No upgrade "+key);
   stage++;at=Time.time;
  }
  if(t>38){Finish("stalled at "+stage);return;}
  if(t>.65f&&(stage==6||stage==7||stage==10||stage==11)&&!opened){
   int i=stage>=10?1:0;
   if(items[i]?.UpgradeMenuVisible!=true)slots[i]?.Execute();
   opened=true;
  }
  if(t<1.7f)return;
  opened=false;
  switch(stage){
   case 5:
    ServiceLocator.GetService<Game>().Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,squad.BattleSlotId);
    Battle.ResourceSystem.SetResource(squad.BattleSlotId,ResourceType.Requisition,ResourceChangeReason.Scripting,1200);
    Level(2);break;
   case 6:Inspect(squad,6,-1);Capture("six");Level(3);break;
   case 7:Inspect(squad,6,0);Capture("first");Buy(0);break;
   case 8:
    if(squad.MemberCount==8){stage++;at=Time.time;}break;
   case 9:Inspect(squad,8,-1);Capture("eight");Level(5);break;
   case 10:Inspect(squad,8,-1);Level(6);break;
   case 11:Inspect(squad,8,1);Capture("second");Buy(1);break;
   case 12:if(squad.MemberCount==10){stage++;at=Time.time;}break;
   case 13:Inspect(squad,10,-1);Capture("ten");stage++;at=Time.time;break;
   case 14:
    if(!completed)break;
    Inspect(squad,10,-1);
    ServiceLocator.GetService<Game>().SpawnUnit(UnitKey,squad.BattleSlotId,0,new V(site.X-26,site.Y-25),0,1,EntitySpawnedSource.Production,1);
    stage++;at=Time.time;break;
   case 15:
    foreach(var uid in Battle.UnitSystem.GetUnitIds()){
     var fresh=Battle.UnitSystem.GetUnit(uid);
     if(fresh.EntityId==actor||fresh.Identifier!=UnitKey||fresh.BattleSlotId!=squad.BattleSlotId)continue;
     Info($"New independent squad {fresh.EntityId} members={fresh.MemberCount}/{fresh.MaxMemberCount}");
     if(fresh.MemberCount!=6||fresh.MaxMemberCount!=6)throw new Exception("Shared size");
     ServiceLocator.GetService<Game>().Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,fresh.EntityId,squad.BattleSlotId);
     stage++;at=Time.time;break;
    }
    break;
   case 16:
    ServiceLocator.GetService<Game>().Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,squad.BattleSlotId);
    stage++;at=Time.time;break;
   case 17:Inspect(squad,10,-1);Capture("reselected");stage++;at=Time.time;break;
   case 18:Finish("expansions complete");break;
  }
 }
 static bool opened;
 static int Pending(BattleSlotId side,string key)=>Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(side,key);
 static void CheckNext(BattleSlotId side){
  if(completed||actor<0)return;
  foreach(var uid in Battle.UnitSystem.GetUnitIds()){
   var u=Battle.UnitSystem.GetUnit(uid);
   if(u.BattleSlotId!=side||u.Identifier!=Stock||u.EntityId<=actor||u.EntityId==nativeStart)continue;
   other=u.EntityId;completed=true;
   Info($"FOLLOWER {other} after {actor}, HP={Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth} members={u.MemberCount} queues T={Pending(side,UnitKey)} stock={Pending(side,Stock)}");
   Capture("next");break;
  }
 }
 static V site;
 static void Capture(string label){
  ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","Tankbustas",id+"-"+label+".png"));
  Info("Photo "+label);
 }
 static void Finish(string reason){on=false;Info("Test ended "+reason);Application.Quit();}
 [HarmonyPatch(typeof(ProductionUnitsViewModel),"Update")]
 static class FindButton{
  static void Postfix(ProductionUnitsViewModel __instance){
   if(on&&__instance.ProductionOptionActor?.Identifier==UnitKey&&__instance.Identifier==UnitKey)button=__instance;
   if(on&&__instance.ProductionOptionActor?.Identifier==Stock&&__instance.Identifier==Stock)stockButton=__instance;
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),"RemoveResourceInternal")]
 static class Debits{
  static void Prefix(ResourceType __1,ResourceChangeReason __2,float __3,int __4){
   if(on&&__3>=10)Info($"PAID {__1} {__3} {__2} entity={__4}");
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
    foreach(var seat in setup.CurrentSetup.SetupSlots)if(seat.IsOccupiedByLocalPlayer)seat.SwitchFaction(Faction.Ork);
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

    site=new V(site.X-26,site.Y-12);
    g.SpawnStructure(Yard,side,KingArt.BattleLib.Systems.StructurePhaseSpawnOption.FinishedStructure,site,0);
    cam.MoveTo(new Vector3(site.X,0,-site.Y));
   }
   if(tick==40){if(Find(UnitKey,-1)!=null){Finish("Unexpected start squad");return;}nativeStart=Find(Stock,(int)side)?.EntityId??-1;Info("Native start "+Find(Stock,(int)side)?.MemberCount);
    var structures=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetStructuresEntityIds(structures);
    foreach(var h in structures){
     if(!Battle.StructureSystem.IsStructure(h,out var sid)||Battle.StructureSystem.GetIdentifier(sid)!=Yard)continue;
     Info("Barracks "+h);g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,h,side);
     if(!Battle.ProductionSystem.IsProductionProvider(h,out var pid))continue;
     var opts=new Il2CppSystem.Collections.Generic.List<ProductionOptionId>();Battle.ProductionSystem.GetAvailableProductionOptionsFill(pid,opts);
     foreach(var oid in opts){var m=Battle.ProductionSystem.GetProductionOption(oid);
      Info($"Option {m.Identifier} {m.BuildTime} {m.Status} pop={m.PopulationCost}");}
     break;
    }
   }
   if(tick==65||tick==105){
    Info($"low funds: {button?.Title} missing={button?.IsMissingResources}");
    foreach(var res in new[]{ResourceType.Requisition,ResourceType.Power,ResourceType.Waaagh})Battle.ResourceSystem.SetResource(side,res,ResourceChangeReason.Scripting,res==ResourceType.Waaagh?120:res==ResourceType.Power?400:1200);
   }
   if(tick==95)Capture("yard");
   if(tick==115){
    Info($"button {button?.Title} active={button?.IsInteractable} locked={button?.IsLocked} missing={button?.IsMissingResources}");
    if(button==null){Finish("no button");return;}
    button.ProduceUnit();at=Time.time;
   }
   if(tick==143){
    if(stockButton==null){Finish("no stock button");return;}
    Info($"Queue follower {stockButton.Title}");stockButton.ProduceUnit();
   }
   if(tick==180){
    int n=Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(side,UnitKey);
    Info($"queued {n}, native={Pending(side,Stock)}");Capture("queue");
    if(n<1){Finish("not queued");return;}
    stage=4;
   }
   if(stage<4)return;
   if(stage==4){
    if(Time.time-at>90){Finish("not produced");return;}
    if(tick%10!=0)return;
    var u=Find(UnitKey,(int)side);if(u==null)return;
    if(u.Position.X==0&&u.Position.Y==0)return;
    actor=u.EntityId;Info($"PRODUCED {actor} after {Time.time-at}s HP={Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth} at={u.Position}");
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);
    cam.RotateYToEuler(121);at=Time.time;stage=5;
   }
   if(tick%10==0)CheckNext(side); 
   if(!Battle.UnitSystem.TryGetUnit(actor,out Squad squad)){Finish("lost");return;}
   var p=squad.Position;float t=Time.time-at;
   if(id.StartsWith("U",StringComparison.Ordinal)){ExpansionRun(squad,t,cam);return;}

   if(tick%4==0){
    cam.MoveTo(new Vector3(p.X,0,-p.Y));cam.SetZoomRaw(t<4?.38f:t<11?.27f:t<16?.26f:t<21?.72f:.28f);
   }
   if(stage==5&&t>6){Info($"Mob count {squad.MemberCount}/{squad.MaxMemberCount} at {p}");Capture("idle");stage++;}
   if(stage==6&&t>7){g.Move(new V(site.X-21,site.Y-34),new V(-.43f,-.903f),-1,false);stage++;}
   if(stage==7&&t>9){Capture("walk");stage++;}
   if(stage==8&&t>11){
    Capture("stand");
    g.SpawnUnit("unit_ork_deffdread_bigshoota_default",(BattleSlotId)2,0,new V(p.X-18,p.Y-30),0,1,EntitySpawnedSource.Production,1);
    stage++;
   }
   if(stage==9&&t>11.6f&&Find("unit_ork_deffdread_bigshoota_default",2) is {} target){
    foe=target.EntityId;Info($"Attack {foe} at {target.Position} HP={Battle.CombatSystem.GetDamageModel(target.DamageModelId).CurrentHealth}");
    g.Attack(foe,false);stage++;
   }
   if(t>11.8f+photos*.94f&&photos<13){
    if(foe>0&&Battle.UnitSystem.TryGetUnit(foe,out Squad enemy))
     Info($"enemy HP={Battle.CombatSystem.GetDamageModel(enemy.DamageModelId).CurrentHealth} Squad {p} members={squad.MemberCount}");
    Capture("battle"+photos++);
   }
   if(stage==10&&t>24){
    g.SpawnUnit("unit_ork_choppaboy_choppa_default",(BattleSlotId)2,0,new V(p.X-2,p.Y-5),0,1,EntitySpawnedSource.Production,1);stage++;
   }
   if(stage==11&&t>24.45f){g.ChangeCombatStyle(CombatStyle.Melee);stage++;}
   if(stage==12&&t>25){
    foreach(var eid in Battle.UnitSystem.GetUnitIds()){
     var u=Battle.UnitSystem.GetUnit(eid);
     if((int)u.BattleSlotId==2&&u.Identifier=="unit_ork_choppaboy_choppa_default"&&Math.Abs(u.Position.X-p.X)<16&&Math.Abs(u.Position.Y-p.Y)<16){
      foe=u.EntityId;g.Attack(foe,false);Info("Melee vs "+foe);stage++;break;
     }
    }
   }
   if(stage==13&&t>27){Capture("melee");stage++;}
   if(t>29&&completed)Finish("complete");else if(t>55)Finish("missing follower");
  }catch(Exception ex){Msg.LogError("Trial "+ex);Finish("error");}
 }
}
#endif



