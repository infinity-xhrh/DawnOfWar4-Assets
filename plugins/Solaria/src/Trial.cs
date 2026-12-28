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
namespace Solaria;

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
 static int stage,frame,wait,tick,hq=-1,foe=-1,actor=-1,lastTick=-1,missiles,barrelMask,spawnTick,stageTick,logTick;
 static volatile bool paidReq,paidPower;
 static bool rangedHit,meleeHit,walked,overheat,bothGuns,ironActive,sweepActive,switched;
 static int hz;
 static V ground;
 static readonly HashSet<string> images=new();
 static float at,begin;
 static GameSetupService setup;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static ProductionUnitsViewModel button;
 static BattleSlotId opponent;
 static V site,origin;
 static readonly HashSet<int> existing=new();
 static readonly HashSet<string> causes=new();

 static void Capture(string label){
  if(!images.Add(label))return;
  ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","Solaria",id+"-"+label+".png"));
  Info("Photo "+label);
 }
 static void Finish(string reason){
  on=false;
  Info($"Test ended {reason} stage={stage} fast={fast} payment={paidReq}/{paidPower} walk={walked} dual={bothGuns} rangedHPDrop={rangedHit} hot={overheat} Ironstorm={ironActive} missiles={missiles} barrels=0x{barrelMask:X} Barrage={sweepActive} meleeStyle={switched} meleeHPDrop={meleeHit}");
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
   if(__1==ResourceType.Requisition&&__3==Factory.Requisition)paidReq=true;
   if(__1==ResourceType.Power&&__3==Factory.Power)paidPower=true;
  }
 }
 // Pin the non-generic overload. Only observe its actual projectile creations.
 [HarmonyPatch]
 static class Salvo {
  static System.Reflection.MethodBase TargetMethod()=>
   typeof(Assets.Code.Gameplay.Projectiles.ProjectileSystem).GetMethods()
    .Single(m=>m.Name=="CreateProjectile"&&!m.IsGenericMethod&&m.GetParameters().Length==13);
  static void Postfix(int __0,string __2,int __4,int __6,V __8,string __12){
   if(!on||actor<0||(__2!="prjctl_spm_solaria_ironstorm"&&__12!=Pod))return;
   int count=System.Threading.Interlocked.Increment(ref missiles);
   if(__6 is >=0 and <6)System.Threading.Interlocked.Or(ref barrelMask,1<<__6);
   Info($"MISSILE {count} entity={__0} owner={__4} barrel={__6} target={__8} weapon={__12}");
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
  g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,g.LocalPlayerBattleSlotId);
  foe=target.EntityId;
  initialHp=Battle.CombatSystem.GetDamageModel(target.DamageModelId).CurrentHealth;
  Info($"{kind} vs {foe} at {target.Position} HP={initialHp}");
  g.Attack(foe,false);
 }
 // The defender can take allied damage. Record actual sources where the
 // engine exposes them, and report raw HP changes separately.
 static void Observe(Squad unit,int simTick){
  if(simTick==lastTick)return;
  lastTick=simTick;
  if(foe<0)return;
  if(!Battle.UnitSystem.TryGetUnit(foe,out Squad target))return;
  var dm=Battle.CombatSystem.GetDamageModel(target.DamageModelId);
  if(dm.CurrentHealth<initialHp){
   if(stage==10)rangedHit=true;
   if(stage==14&&switched)meleeHit=true;
  }
  if(dm.MetricsId==DamageMetricsId.Invalid)return;
  var metrics=Battle.CombatSystem.GetDamageMetrics(dm.MetricsId);
  if(metrics==null||!metrics.TakenDamageThisTick)return;
  var hit=metrics.LastDamageCause;
  if(hit==null)return;
  string key=$"{hit.AttackerEntityId} -> {foe} type={hit.Type} weapon={hit.WeaponIdentifier} source={hit.SourceWeaponIdentifier}";
  if(causes.Add(key))Info($"HIT {key} tick={simTick} HP={dm.CurrentHealth} Solaria={unit.EntityId}");
 }
 static WeaponState ReadWeapon(string key){
  var system=Battle.CombatSystem;
  var wid=system.GetWeapon(actor,WeaponIterationMode.IncludeMembers,key);
  return wid==WeaponModelId.Invalid?WeaponState.None:system.GetWeaponState(wid);
 }
 static string Skill(AbilityType type,string key,ref bool observed){
  var abilities=Battle.AbilitySystem;
  if(!abilities.HasAbility(type,actor,key,out var aid,false)||!abilities.TryGetAbility(type,aid,out var ab))return "missing";
  if(ab.State is AbilityState.Executing or AbilityState.Cooldown)observed=true;
  return $"{ab.State} progress={ab.CurrentProgress:F2} cooldown={ab.CurrentCooldown:F2} target={ab.TargetPosition}";
 }
 static float Distance(V a,V b){
  var x=a.X-b.X;var y=a.Y-b.Y;
  return MathF.Sqrt(x*x+y*y);
 }
 static V Towards(V a,V b){
  float d=Distance(a,b);
  return d>.01f?new V((b.X-a.X)/d,(b.Y-a.Y)/d):new V(0,-1);
 }
 static V TargetPoint(Squad unit){
  var q=ground;
  if(foe>=0&&Battle.UnitSystem.TryGetUnit(foe,out Squad e)&&e.IsActive)q=e.Position;
  float d=Distance(unit.Position,q);
  if(d>=8&&d<=35)return q;
  V dir=Towards(unit.Position,q);
  return new V(unit.Position.X+dir.X*26,unit.Position.Y+dir.Y*26);
 }
 static void Use(Game game,Squad u,AbilityType type,string skill){
  game.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,game.LocalPlayerBattleSlotId);
  var p=TargetPoint(u);
  Info($"USE {skill} {type} available={Battle.AbilitySystem.HasAbility(type,actor,skill,out _,false)} point={p} distance={Distance(u.Position,p):F1} {Simulation.View(actor)}");
  game.UseAbility(type,skill,-1,p,Towards(u.Position,p),false,false);
 }
 static void Inspect(Squad unit,int simTick){
  if(simTick==lastTick)return;
  var l=ReadWeapon(Left);var r=ReadWeapon(Right);
  if(stage==10&&(l&WeaponState.Attacking)!=0&&(r&WeaponState.Attacking)!=0)bothGuns=true;
  if(Battle.BehaviourSystem.TryGetCurrentCombatStyle(actor,out var style)&&style==CombatStyle.Melee&&stage>=13)switched=true;
  var view=Simulation.View(actor);
  if(!overheat&&view.Hot){
   overheat=true;Capture("overheat");Info($"OVERHEAT at tick={simTick} {view}");
  }
  Observe(unit,simTick);
  if(simTick<logTick)return;
  logTick=simTick+Math.Max(1,hz/2);
  float hp=-1;
  if(foe>=0&&Battle.UnitSystem.TryGetUnit(foe,out Squad target))
    hp=Battle.CombatSystem.GetDamageModel(target.DamageModelId).CurrentHealth;
  var iron=Skill(AbilityType.TriggerWeapon,Ironstorm,ref ironActive);
  var sweep=Skill(AbilityType.MultiStep,Barrage,ref sweepActive);
  Info($"Status tick={simTick} stage={stage} Solaria {unit.Position} style={style} L={l} R={r} Pod={ReadWeapon(Pod)} foe={foe} HP={hp:F1} {view} Ironstorm={iron} Barrage={sweep}");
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
   if(m.PopulationCost!=Factory.Population||m.BuildTime!=SimulationConversionUtil.SecondsToTicks(Factory.BuildSeconds))
    Msg.LogError("Unexpected Solaria population/build time");
  }
  if(ours!=1||native!=1)throw new Exception($"Missing or duplicate production options Solaria={ours} native={native}");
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
    if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[SC](?:fast)?[0-9]{1,5}$")){on=false;Info("Invalid trial.once");return;}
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
    if(Find(UnitKey,side)!=null){Finish("unexpected starting Solaria");return;}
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
    if(!paidReq||!paidPower)Msg.LogError("Expected Solaria requisition and power debits not observed");
    stage=4;
   }
   if(stage<4)return;
   if(stage==4){
    if(Time.time-at>(fast?10:100)){Finish("not produced");return;}
    if(tick%10!=0)return;
    var u=Find(UnitKey,side);if(u==null)return;
    actor=u.EntityId;var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
    Info($"{(fast?"SPAWNED":"PRODUCED")} {actor} after {Time.time-at}s HP={dm.CurrentHealth}/{dm.MaxHealth} armor={dm.Armor} at={u.Position} range={u.AttackRange}/{u.MeleeRange}");
    if(dm.MaxHealth!=Factory.Health)Msg.LogError("Unexpected max HP");
    foreach(var member in u.Members)Info($"Member {member.Identifier} #{member.EntityId}");
    g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);
    cam.RotateYToEuler(121);spawnTick=stageTick=g._battle.CurrentTick;
    hz=SimulationConversionUtil.SecondsToTicks(1);
    stage=5;
   }
   if(!Battle.UnitSystem.TryGetUnit(actor,out Squad unit)){Finish("lost");return;}
   int simTick=g._battle.CurrentTick;
   float t=(float)(simTick-spawnTick)/hz, age=(float)(simTick-stageTick)/hz;
   void Next(int n){stage=n;stageTick=simTick;logTick=0;}
   var p=unit.Position;
   Inspect(unit,simTick);
   if(tick%6==0){
    bool wide=stage==11&&age>1.8f||stage==12&&age<3.5f;
    float x=p.X+(t>5?3.8f:5.8f),y=p.Y+(t>5?5.6f:3.4f);
    if(t>5)cam.RotateYToEuler(147);
    if(wide){
     var q=TargetPoint(unit);
     x+=(q.X-p.X)*.4f;y+=(q.Y-p.Y)*.4f;
    }
    cam.MoveTo(new Vector3(x,0,-y));
    cam.SetZoomRaw(wide?.88f:t<4?.64f:t<6?.72f:t<8?.83f:stage==14?.65f:.71f);
   }
   // Drive each phase with elapsed battle ticks. The debug driver never
   // advances the game clock, changes damage or grants an ability directly.
   switch(stage){
    case 5 when t>=1:
     Battle.OrderSystem.AddHaltOrder(actor);Next(6);break;
    case 6 when t>=2.3f:
     origin=p;Capture("idle");Next(7);break;
    case 7 when t>=2.8f:
     g.Move(new V(site.X-40,site.Y-54),new V(-.43f,-.903f),-1,false);Next(8);break;
    case 8 when t>=4.8f:
     Capture("walk");Next(9);break;
    case 9 when t>=7:
     Capture("walk2");walked=Distance(origin,p)>2;
     Info($"Move {origin} -> {p} traveled={Distance(origin,p):F2}");
     Battle.OrderSystem.AddHaltOrder(actor);
     var aim=map==Foundry?new V(p.X+12,p.Y-25):new V(p.X-16,p.Y-24);
     ground=Battle.NavigationSystem.LegalizePosition(aim,Battle.UnitSystem.GetNavMeshType(unit.UnitId));
     SpawnTarget(g,VehicleTarget,ground);Next(90);break;
    case 90:
     if(age>=.35f&&Find(VehicleTarget,opponent) is {} target){
      Battle.OrderSystem.AddHaltOrder(target.EntityId);
      Attack(g,target,"Ranged");Next(10);
     }else if(age>5)Finish("ranged target missing");
     break;
    case 10:
     if(age>=1.9f)Capture("avenger");
     if(age>=5.8f)Capture("sustained");
     if((age>=2&&Simulation.View(actor).Hot)||age>=14){
      if(!overheat)Msg.LogWarning("No overheat within 14 seconds, testing skills anyway");
      Use(g,unit,AbilityType.TriggerWeapon,Ironstorm);Next(11);
     }
     break;
    case 11:
     if(age>=.85f)Capture("launcher");
     if(age>=1.5f)Capture("missiles");
     if(age>=2.35f)Capture("salvo");
     if(age>=3.4f)Capture("impact");
     if(age>=3.7f){
      // A second target near the aim line shows the sweep on a group.
      V q=TargetPoint(unit);
      SpawnTarget(g,InfantryTarget,new V(q.X+5,q.Y+1));Next(91);
     }
     break;
    case 91 when age>=.65f:
     Use(g,unit,AbilityType.MultiStep,Barrage);Next(12);break;
    case 12:
     if(age>=.85f)Capture("barrage");
     if(age>=2.4f)Capture("sweep");
     if(age>=4.4f)Capture("sweep-close");
     if(age>=6.6f){
      foe=-1;g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,actor,side);g.ChangeCombatStyle(CombatStyle.Melee);
      SpawnTarget(g,InfantryTarget,new V(p.X-3,p.Y-7));Next(13);
     }
     break;
    case 13:
     if(age>=.45f&&Find(InfantryTarget,opponent) is {} victim){
      Attack(g,victim,"Melee");Next(14);
     }else if(age>=5)Finish("melee target missing");
     break;
    case 14:
     if(age>=1.7f)Capture("melee");
     if(age>=3.4f)Capture("bash");
     if(age>=5.6f){
      bool ok=(fast||paidReq&&paidPower)&&walked&&bothGuns&&rangedHit&&overheat&&ironActive&&
       missiles==6&&barrelMask==63&&sweepActive&&switched&&meleeHit;
      Finish(ok?"complete":"review measurements");
     }
     break;
   }
  }catch(Exception ex){Msg.LogError("Trial "+ex);Finish("error");}
 }
}
#endif
