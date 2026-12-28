#if DEBUG
using KingArt.Application;
using KingArt.BattleLib.Abilities;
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
namespace MadDread;
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial{
 static readonly string flag=Path.Combine(Folder,"trial.once");
 static bool on=File.Exists(flag)&&(DateTime.UtcNow-File.GetLastWriteTimeUtc(flag)).TotalSeconds<120;
 static string id;
 internal static int passenger=-1;
 static int stage,frame,wait,tick,foe=-1,actor=-1,photos;
 static float at;
 static GameSetupService setup;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static ProductionUnitsViewModel button;
 static V site;
 static void Capture(string label){
  ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","MadDread",id+"-"+label+".png"));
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
    site=new V(site.X-28,site.Y-10);
    Info($"Building yard {site}");
    g.SpawnStructure(Yard,side,KingArt.BattleLib.Systems.StructurePhaseSpawnOption.FinishedStructure,site,0);
    foreach(var res in new[]{ResourceType.Power,ResourceType.Requisition,ResourceType.Waaagh})Battle.ResourceSystem.SetResource(side,res,ResourceChangeReason.Scripting,2000);
   }
   if(tick==40){
    var ids=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetBattleSlotStructuresEntityIds(side,ids);
    foreach(var building in ids)
     if(Battle.StructureSystem.IsStructure(building,out var key)&&Battle.StructureSystem.GetIdentifier(key)==Yard)
      g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,building,side);
    cam.MoveTo(new Vector3(site.X,0,-site.Y));
   }
   if(tick==100)Capture("yard");
   if(tick==128){
    Info($"Yard option {button?.Title}, locked {button?.IsLocked}, active {button?.IsInteractable}");
    if(id.StartsWith("prod")){if(button?.IsInteractable!=true){Finish("button missing");return;}button.ProduceUnit();}
    else g.SpawnUnit(UnitKey,side,0,new V(site.X-26,site.Y-30),0,1,EntitySpawnedSource.Production,1);
    at=Time.time;stage=4;
   }
   if(tick==190)Capture("queue");
   if(stage<4)return;
   if(stage==4){
    if(Time.time-at>54){Finish("not produced");return;}
    if(tick%10!=0)return;
    var u=Find(UnitKey,(int)side);if(u==null)return;
    actor=u.EntityId;Info($"PRODUCED {actor} after {Time.time-at}s HP={Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth} at={u.Position}");
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);
    cam.RotateYToEuler(121);at=Time.time;stage=5;
   }
   if(!Battle.UnitSystem.TryGetUnit(actor,out Squad titan)){
    if(stage==20){Info("Shield break confirmed");Finish("completed");}else Finish("lost");
    return;
   }
   var p=titan.Position;float t=Time.time-at;
   if(tick%8==0){
    if(t>5)cam.RotateYToEuler(147);
    cam.MoveTo(new Vector3(p.X,0,-p.Y));
    cam.SetZoomRaw(t<4?.48f:t<12?.56f:t<21?.53f:.84f);
   }
   if(stage==5&&t>1.7f){Capture("idle");stage++;}
   if(stage==6&&t>2.2f){g.Move(new V(p.X-14,p.Y-12),new V(-.7f,-.7f),-1,false);stage++;}
   if(stage==7&&t>3.6f){Capture("walk");stage++;}
   if(stage==8&&t>6){
    goal=Battle.NavigationSystem.LegalizePosition(new V(p.X+5,p.Y-25),Battle.UnitSystem.GetNavMeshType(titan.UnitId));origin=p;
    g.SpawnUnit(Stock,(BattleSlotId)2,0,new V(goal.X-3,goal.Y-2),0,1,EntitySpawnedSource.Production,1);
    g.SpawnUnit("unit_ork_choppaboy_choppa_default",side,0,new V(p.X+10,p.Y+4),0,1,EntitySpawnedSource.Production,1);
    g.UseAbility(AbilityType.MultiStep,Tunnel,-1,goal,new V(-.8f,-.6f),false,false);stage++;Info($"Dig {p} to {goal}");
   }
   if(tick%25==0){
    var model=Battle.CombatSystem.GetDamageModel(titan.DamageModelId);
    if(model.MetricsId!=DamageMetricsId.Invalid){
     var damage=Battle.CombatSystem.GetDamageMetrics(model.MetricsId).Outgoing;
     Info($"Damage tick={damage.AppliedDamagePerTick} total={damage.AccumulatedAppliedDamage} dps={damage.AppliedDamagePerSecond} scrap={Simulation.SalvageSites.Length}");
    }
    string status="none";
    if(Battle.AbilitySystem.HasAbility(AbilityType.MultiStep,actor,Tunnel,out var aid,false)&&Battle.AbilitySystem.TryGetAbility(AbilityType.MultiStep,aid,out var ab))
      status=$"{ab.State} {ab.CurrentProgress} {ab.CurrentCooldown} {ab.TargetPosition}";
    Info($"Status {t:F1} tick={g._battle.CurrentTick} {p} {status}, hp={Battle.CombatSystem.GetDamageModel(titan.DamageModelId).CurrentHealth}, {Simulation.View(actor)}");
    if(foe>0&&t<30&&Battle.UnitSystem.TryGetUnit(foe,out Squad enemy)){
     var q=enemy.Position;
     Info($"Foe {foe} HP={Battle.CombatSystem.GetDamageModel(enemy.DamageModelId).CurrentHealth} {q}");
     if(Math.Abs(p.X-q.X)>7||Math.Abs(p.Y-q.Y)>7){
      Battle.OrderSystem.AddHaltOrder(foe);
      Battle.UnitSystem.Teleport(enemy.UnitId,Battle.NavigationSystem.LegalizePosition(new V(p.X-4,p.Y-2),Battle.UnitSystem.GetNavMeshType(enemy.UnitId)),new V(.8f,.6f));
     }
    }
   }
   if(t>6.8f+photos*.84f&&photos<7)Capture("dig"+photos++);
   if(stage==9&&t>10.7f){
    if(Find(Stock,2) is {} target){foe=target.EntityId;g.Attack(foe,false);}
    if(Simulation.Holes.Length>0)origin=Simulation.Holes[0].From;
    g.SpawnUnit("unit_ork_choppaboy_choppa_default",side,0,new V(origin.X+5,origin.Y+2),0,1,EntitySpawnedSource.Production,1);
    stage++;
   }
   if(stage==10&&t>12.1f){
    foreach(var uid in Battle.UnitSystem.GetUnitIds()){
     var ally=Battle.UnitSystem.GetUnit(uid);
     if(ally.Identifier=="unit_ork_choppaboy_choppa_default"&&ally.BattleSlotId==side&&Math.Abs(ally.Position.X-origin.X)<14&&Math.Abs(ally.Position.Y-origin.Y)<14){
      passenger=ally.EntityId;g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,ally.EntityId,side);g.Move(origin,new V(-1,0),-1,false);
      Info($"Tunnel user {ally.EntityId} from {ally.Position} to {origin}");break;
     }
    }
    stage++;
   }
   if(stage==11&&t>14){
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);
    var cause=KingArt.BattleLib.Public.Combat.DamageCause.NonVisual(-1);
    Battle.CombatSystem.ApplyNonHitDamage(titan.DamageModelId,14000,25,1,0,ref cause);
    Battle.CombatSystem.ApplyNonHitDamage(titan.DamageModelId,150,25,1,0,ref cause);
    stage++;
   }
   if(stage>=12&&t>16&&photos<8){Capture("rage");photos++;}
   if(t>22&&photos<9){Capture("fight");photos++;}
   if(stage==12&&t>17){
    if(Battle.UnitSystem.TryGetUnit(foe,out Squad target)){
     Info($"Victim hp={Battle.CombatSystem.GetDamageModel(target.DamageModelId).CurrentHealth}");
     g.Attack(foe,false);
    }
    stage++;
   }
   if(stage==13&&t>23){
    g.SpawnUnit(Stock,(BattleSlotId)2,0,new V(p.X-5,p.Y-2),0,1,EntitySpawnedSource.Production,1);
    stage++;
   }
   if(stage==14&&t>26){
    stage++;
    Squad victim=null;
    foreach(var eid in Battle.UnitSystem.GetUnitIds()){
     var v=Battle.UnitSystem.GetUnit(eid);
     if(v.Identifier==Stock&&(int)v.BattleSlotId==2&&(victim==null||v.EntityId>victim.EntityId))victim=v;
    }
    if(victim!=null&&Simulation.View(actor).Rage){
     var sample=KingArt.BattleLib.Public.Combat.DamageCause.NonVisual(actor);
     Info("Inject test hit (damage credit)");
     Battle.CombatSystem.ApplyNonHitDamage(victim.DamageModelId,2900,25,1,0,ref sample);
    }
   }
   if(stage==15&&t>30){
    if(Find(Stock,2) is {} wreck){
     var sample=KingArt.BattleLib.Public.Combat.DamageCause.NonVisual(-1);
     Battle.CombatSystem.ApplyNonHitDamage(wreck.DamageModelId,17000,25,1,0,ref sample);
     Info($"Scrap test at {wreck.Position} walker {p}");
    }
    stage++;
   }
   if(stage==16&&t>30.3f&&Simulation.SalvageSites.Length>0){
    var scrap=Simulation.SalvageSites.Last();
    Info($"Visiting wreck {scrap.Id} at {scrap.Point}");
    Battle.OrderSystem.AddHaltOrder(actor);Battle.UnitSystem.Teleport(titan.UnitId,scrap.Point,new V(1,0));stage++;
   }
   if(stage>=16&&t>32&&photos==9){Capture("recovery");photos++;}
   if(stage>=16&&t>34.5f&&photos==10){
    Info("Remaining holes "+Simulation.Holes.Length);
    Capture("final");photos++;
   }
   if(t>40&&stage<19){
    var lethal=KingArt.BattleLib.Public.Combat.DamageCause.NonVisual(-1);
    Battle.CombatSystem.ApplyNonHitDamage(titan.DamageModelId,14000,25,1,0,ref lethal);
    stage=19;
   }
   if(t>41&&stage==19){
    var fatal=KingArt.BattleLib.Public.Combat.DamageCause.NonVisual(-1);
    Info("Second shield "+Simulation.View(actor));
    Battle.CombatSystem.ApplyNonHitDamage(titan.DamageModelId,2400,25,1,0,ref fatal);
    Info("After shield break HP="+Battle.CombatSystem.GetDamageModel(titan.DamageModelId).CurrentHealth);
    stage=20;
   }
   if(t>47)Finish("timeout after shield break");
  }catch(Exception ex){Msg.LogError("Trial error "+ex);Finish("exception");}
 }
 static V origin,goal;
}
#endif

