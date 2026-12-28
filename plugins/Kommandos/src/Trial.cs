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
using SelectMode=KingArt.BattleLib.Control.Commands.SelectMode;
namespace Kommandos;

// Compiled into the offline test binary only. The one-shot token, local game
// and single-player checks must all pass before making any input.
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial
{
 const string Desert="DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01";
 const string Foundry="HiveCity_Manufactorum_Custom_MidRich_4P";
 const string Dummies="unit_ork_choppaboy_choppa_targetDummy";
 const string Solo="unit_ork_mekboy_standard_default";
 const string Choppa="unit_ork_choppaboy_choppa_default";
 const string Rockets="unit_ork_tankbustas_default";
 static readonly string flag=Path.Combine(Folder,"trial.once");
 internal static volatile bool on=File.Exists(flag)&&(DateTime.UtcNow-File.GetLastWriteTimeUtc(flag)).TotalSeconds is >=0 and <120;
 static string id,map;
 static bool owned,started,walked,followed,paidReq,paidPower,paidWaaagh;
 static int frame,tick,stage,wait,actor=-1,yard=-1,spawnTick,lastTick,hz,photo;
 static GameSetupService setup;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static ProductionUnitsViewModel button,stockButton;
 static BattleSlotId opponent;
 static V site,origin;
 static float begin,at;
 static readonly HashSet<int> before=new();
 static readonly int[] targets={-1,-1,-1,-1};
 static readonly float[] initial={-1,-1,-1,-1};
 static volatile bool hit,hit2,friendly=true;
 static bool meleeHit;
 static int impacts,stockAhead,bladeContacts,bladeRecords;
 static string lastWeapons;
 static float costMultiplier=float.NaN;
 static float meleeStart;
 static int meleeEnemy=-1;
 static int one=-1,oneTick=-1;
 static bool once;
 static float previousTotal=-1,previousHP=-1;
 static readonly HashSet<int> older=new();
 static readonly object reportLock=new();
 static readonly HashSet<int> impacted=new();
 static string lastVisibility;
 static void Capture(string label){
  ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","Kommandos","Checks",id+"-"+label+".png"));
  Info("Photo "+label);
 }
 static void Finish(string reason){
  on=false;
  lock(reportLock){
   hit=impacted.Contains(targets[0]);hit2=impacted.Contains(targets[1]);
   friendly=!impacted.Contains(targets[2]);
  }
  Info($"Test ended {reason} stage={stage} payment={paidReq}/{paidPower}/{paidWaaagh} walked={walked} hit={hit} hit2={hit2} friendlyOK={friendly} impacts={impacts} meleeHPDrop={meleeHit} bladeEvents={bladeContacts}/{bladeRecords} follower={followed}");
  if(owned)Application.Quit();
 }
 [HarmonyPatch(typeof(ProductionUnitsViewModel),"Update")]
 static class Buttons {
  static void Postfix(ProductionUnitsViewModel __instance){
   if(!on||stage!=3||__instance.ProductionOptionActor?.Identifier!=__instance.Identifier)return;
   if(__instance.Identifier==UnitKey)button=__instance;
   if(__instance.Identifier==Stock)stockButton=__instance;
  }
 }
 [HarmonyPatch(typeof(ResourceSystem),"RemoveResourceInternal")]
 static class Charged{
  static void Prefix(ResourceType __1,ResourceChangeReason __2,float __3,int __4){
   if(on&&__4==yard&&__3>=5)Info($"PAID tick={tick} {__1} {__3} {__2} entity={__4}");
  }
 }
 [HarmonyPatch(typeof(ProductionProgressModel),nameof(ProductionProgressModel.Setup))]
 static class Debits{
  static void Postfix(ProductionProgressModel __instance){
   if(!on||__instance.ProducerEntityId!=yard||yard<0)return;
   var payments=__instance.PaidResources;
   if(payments==null){Info($"No ledger on {__instance.UnitIdentifier}");return;}
   payments.TryGetResourceAmount(ResourceType.Requisition,out float req);
   payments.TryGetResourceAmount(ResourceType.Power,out float pow);
   payments.TryGetResourceAmount(ResourceType.Waaagh,out float wa);
   Info($"LEDGER {__instance.UnitIdentifier} producer={yard} paid={req}/{pow}/{wa} time={__instance.ProductionTime} ticks multiplier={__instance.ProductionTimeMultiplier}");
   if(__instance.UnitIdentifier==Stock)costMultiplier=req/160f;
   if(__instance.UnitIdentifier!=UnitKey)return;
   // The Ork faction can discount all infantry, including the reference unit.
   float rate=float.IsNaN(costMultiplier)?req/260f:costMultiplier;
   paidReq=rate>0&&Math.Abs(req-260*rate)<.001f;
   paidPower=rate>0&&Math.Abs(pow-25*rate)<.001f;
   paidWaaagh=rate>0&&Math.Abs(wa-10*rate)<.001f;
   Info($"PRICE req={req} power={pow} waaagh={wa} reference rate={costMultiplier} net rate={rate}");
  }
 }
 static void LastDamage(){
  if(meleeEnemy<0||!Battle.CombatSystem.TryGetDamageMetrics(meleeEnemy,out var m)||!m.TakenDamageThisTick)return;
  var d=m.LastDamageCause;
  if(d.AttackerEntityId!=actor&&d.AttackerEntityId!=actor+1)d=m.StrongestDamageCause;
  if(d.AttackerEntityId!=actor&&d.AttackerEntityId!=actor+1)return;
  if(d.WeaponIdentifier!=Blade&&d.SourceWeaponIdentifier!=Blade)return;
  if(++bladeContacts<=3)Info($"BLADE attacker={d.AttackerEntityId} target={meleeEnemy} weapon={d.WeaponIdentifier} type={d.Type} actual={d.ActualWeaponDamage}");
 }
 [HarmonyPatch(typeof(KingArt.BattleLib.Public.Combat.DamageMetrics),"AddOutgoingDamage")]
 static class Output{
  static void Prefix(KingArt.BattleLib.Public.Combat.DamageMetrics __instance,float __0){
   if(!on || actor<0 || __instance.EntityId!=actor || __0<4)return;
   Info($"OUTGOING actor={actor} amount={__0} tickNear={lastTick}");
  }
 }
 static void Weapons(Squad u,float t){
  var sys=Battle.CombatSystem;
  string Report(CombatInteractionType kind){
   var w=sys.GetWeapon(actor,WeaponIterationMode.IncludeMembers,kind);
   if((int)w<0)return kind+" absent";
   var m=sys.GetWeapon(w);
   var target=m.GetFirstAttackedEntityId(false);
   if(kind==CombatInteractionType.Melee && m.Identifier==Blade && target==meleeEnemy && target>=0 &&
      (m.State&WeaponState.Attacking)!=0)bladeRecords++;
   return $"{kind} {m.Identifier} enabled={m.Enabled} state={m.State} target={target}";
  }
  var state=$"actor={actor} change={Battle.UnitSystem.CanChangeCombatStyle(u.UnitId)} mode={sys.GetEntityState(actor)} "+Report(CombatInteractionType.Ranged)+" "+Report(CombatInteractionType.Melee);
  if(lastWeapons!=state){Info($"WEAPONS t={t:F1} {state}");lastWeapons=state;}
 }
 [HarmonyPatch(typeof(CombatSystem),"NotifyAreaEffectDamageDealt")]
 static class Pellet{
  static void Prefix(CombatAreaOfEffect __0,DamageModel __1,float __2,float __3){
   if(!on||actor<0||__0.SourceWeaponIdentifier!=Shotgun&&__0.OwnerEntityId!=actor&&__0.OwnerEntityId!=actor+1)return;
   var target=__1.EntityId;
   if(__3>0){
    lock(reportLock)impacted.Add(target);
    Interlocked.Increment(ref impacts);
    if(target==targets[0])hit=true;
    if(target==targets[1])hit2=true;
    if(target==targets[2])friendly=false;
   }
   Info($"IMPACT shot={__0.EntityId} by={__0.OwnerEntityId} wpn={__0.SourceWeaponIdentifier} filter={__0.DamageTargets} target={target} damage={__2}/{__3}");
  }
 }
 [HarmonyPatch(typeof(CombatSystem),"ProcessAreaOfEffectDamage")]
 static class Pellets{
  static void Prefix(CombatAreaOfEffect __0){
   if(!on||actor<0||__0.SourceWeaponIdentifier!=Shotgun&&__0.OwnerEntityId!=actor&&__0.OwnerEntityId!=actor+1)return;
   Info($"SHOT tick={__0.StartTick} #{__0.EntityId} owner={__0.OwnerEntityId} {__0.SourceWeaponIdentifier} filter={__0.DamageTargets} origin={__0.Position} dir={__0.Direction} dmg={__0.DirectHitDamage}/{__0.SplashDamage} cone={__0.ConeAngle}");
  }
 }
 static IEnumerable<Squad> All(){
  foreach(var eid in Battle.UnitSystem.GetUnitIds())yield return Battle.UnitSystem.GetUnit(eid);
 }
 static Squad Unit(int id)=>id>=0&&Battle.UnitSystem.TryGetUnit(id,out Squad u)?u:null;
 static float HP(int id)=>Unit(id) is {} u?Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth:0;
 static float Dist(V a,V b)=>MathF.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
 static int Pending(BattleSlotId s,string key)=>Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(s,key);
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
   foreach(var seat in setup.CurrentSetup.SetupSlots)if(seat.IsOccupiedByLocalPlayer)seat.SwitchFaction(Faction.Ork);
   Info("Singleplayer setup done "+map);stage=2;
  }
  if(stage==2&&++wait>90){
   if(setup.CurrentSetup?.SetupType!=GameSetupType.Skirmish||setup.CurrentSetup.IsMultiplayer){owned=false;on=false;return;}
   stage=3;setup.StartSinglePlayerGameAsync(GameDifficulty.Normal);
  }
 }
 static void Production(Game g,BattleSlotId side,ICameraManager cam){
  if(tick==1){
   var hqs=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetHqEntitiesOfBattleSlot(side,hqs);
   var h=hqs[0];Battle.StructureSystem.IsStructure(h,out var sid);site=Battle.StructureSystem.GetStructurePosition(sid);
   opponent=Enumerable.Range(1,map==Foundry?4:2).Select(x=>(BattleSlotId)x).First(x=>Battle.BattleParticipantSystem.IsEnemy(side,x));
   Info($"HQ {h} {site} slot {side} enemy={opponent}");
   site=new V(site.X-26,site.Y-12);
   g.SpawnStructure(Yard,side,KingArt.BattleLib.Systems.StructurePhaseSpawnOption.FinishedStructure,site,0);
   cam.MoveTo(new Vector3(site.X,0,-site.Y));
  }
  if(tick==42){
   if(All().Any(u=>u.Identifier==UnitKey))throw new Exception("Unexpected starting specialist");
   foreach(var u in All())before.Add(u.EntityId);
   Info("Native start "+All().FirstOrDefault(u=>u.BattleSlotId==side&&u.Identifier==Stock)?.MemberCount);
   var structures=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetStructuresEntityIds(structures);
   float nearest=float.MaxValue;
   foreach(var h in structures){
    if(!Battle.StructureSystem.IsStructure(h,out var sid)||Battle.StructureSystem.GetIdentifier(sid)!=Yard)continue;
    float d=Dist(Battle.StructureSystem.GetStructurePosition(sid),site);
    if(d<nearest){nearest=d;yard=h;}
   }
   if(yard<0||nearest>12||!Battle.ProductionSystem.IsProductionProvider(yard,out var pid))throw new Exception("Barracks missing");
   g.Select(SelectMode.Replace,yard,side);
   var opts=new Il2CppSystem.Collections.Generic.List<ProductionOptionId>();Battle.ProductionSystem.GetAvailableProductionOptionsFill(pid,opts);
   int ours=0,native=0,rockets=0;
   foreach(var oid in opts){
    var m=Battle.ProductionSystem.GetProductionOption(oid);
    string prices="";
    foreach(var c in m.BuildCosts)prices+=" "+c.ToString();
    Info($"Option {m.Identifier} {m.BuildTime} ticks {m.Status} pop={m.PopulationCost} cost={prices}");
    if(m.Identifier==Stock)native++;
    if(m.Identifier==Rockets)rockets++;
    if(m.Identifier!=UnitKey)continue;
    ours++;
    if(m.PopulationCost!=Factory.Population||m.BuildTime!=SimulationConversionUtil.SecondsToTicks(Factory.Seconds))throw new Exception("Production stats");
   }
   if(ours!=1||native!=1||rockets>1)throw new Exception("Wrong option count");
  }
  if(tick==65||tick==105){
   Info($"Low funds: {button?.Title} missing={button?.IsMissingResources}");
   foreach(var res in new[]{ResourceType.Requisition,ResourceType.Power,ResourceType.Waaagh})
    Battle.ResourceSystem.SetResource(side,res,ResourceChangeReason.Scripting,res==ResourceType.Waaagh?30:res==ResourceType.Power?400:1200);
  }
  if(tick==95)Capture("yard");
  if(tick==115){
   Info($"button {button?.Title} active={button?.IsInteractable} locked={button?.IsLocked} missing={button?.IsMissingResources}");
   if(button?.IsInteractable!=true||button.Title!=UnitText.Title){Finish("no button");return;}
   button.ProduceUnit();at=Time.time;
  }
  if(tick==143){
   if(stockButton==null){Finish("no stock button");return;}
   stockAhead=Pending(side,Stock);Info($"Queue follower {stockButton.Title} already in queue={stockAhead}");stockButton.ProduceUnit();
  }
  if(tick==180){
   Info($"queued {Pending(side,UnitKey)}, native={Pending(side,Stock)}");Capture("queue");
   if(Pending(side,UnitKey)!=1||Pending(side,Stock)<1){Finish("not queued");return;}
   stage=4;
  }
 }
 static void Postfix(){
  if(!on)return;
  try{
   if(frame==0){
    id=File.ReadAllText(flag).Trim();
    if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^[SC][0-9]{1,5}$")){on=false;return;}
    map=id[0]=='C'?Foundry:Desert;File.Move(flag,Path.Combine(Folder,"trial.done"),true);
    Application.runInBackground=true;begin=Time.realtimeSinceStartup;
   }
   if(frame++%1200==0)Info($"Trial {id} stage={stage} tick={tick}");
   if(Time.realtimeSinceStartup-begin>540){Finish("timeout");return;}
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
   if(stage==3){Production(g,side,cam);return;}
   int now=g._battle.CurrentTick;
   if(stage==4){
    if(Time.time-at>85){Finish("not produced");return;}
    if(tick%6!=0)return;
    var u=All().FirstOrDefault(x=>x.Identifier==UnitKey&&x.BattleSlotId==side);
    if(u==null||u.Position.X==0&&u.Position.Y==0)return;
    actor=u.EntityId;var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
    Info($"PRODUCED {actor} after {Time.time-at}s HP={dm.CurrentHealth}/{dm.MaxHealth} armor={dm.Armor} at={u.Position} range={u.AttackRange}/{u.MeleeRange} members={u.MemberCount}/{u.MaxMemberCount} visibilityStats={dm.HasVisibilityStats} range={dm._invisibleRange}/{dm._concealedRange}");
    foreach(var member in u.Members)Info($"Member {member.Identifier} #{member.EntityId}");
    if(dm.MaxHealth!=Factory.Health||dm.Armor!=Factory.Armor||u.AttackRange!=Factory.Range||u.MemberCount!=1||u.MaxMemberCount!=1)throw new Exception("Bad specialist");
    var ui=UnitData.DataByName[UnitKey].Models[0].Model.UIBalancingData;
    Info($"RATINGS light={ui.LightInfantryMinDamage}-{ui.LightInfantryMaxDamage} heavy={ui.HeavyInfantryMinDamage}-{ui.HeavyInfantryMaxDamage} vehicle={ui.VehicleMinDamage}-{ui.VehicleMaxDamage} structure={ui.StructureMinDamage}-{ui.StructureMaxDamage}");
    g.Select(SelectMode.Replace,actor,side);cam.RotateYToEuler(121);
    spawnTick=now;hz=SimulationConversionUtil.SecondsToTicks(1);stage=5;
   }
   if(!followed&&tick%8==0){
    var other=All().FirstOrDefault(x=>x.BattleSlotId==side&&x.Identifier==Stock&&x.EntityId>actor&&!before.Contains(x.EntityId));
    if(other!=null){
     Info($"FOLLOWER {other.EntityId} {other.MemberCount} members HP={HP(other.EntityId)} queues={Pending(side,UnitKey)}/{Pending(side,Stock)}");
     followed=other.MemberCount==10;
    }
   }
   var squad=Unit(actor);if(squad==null){Finish("lost actor");return;}
   var p=squad.Position;float t=(float)(now-spawnTick)/hz;
   var health=Battle.CombatSystem.GetDamageModel(squad.DamageModelId);
   if(now!=lastTick){
    lastTick=now;
    LastDamage();
    if(t>=10 && Battle.CombatSystem.TryGetDamageMetrics(actor,out var own)){
     var sum=own.Outgoing.AccumulatedAppliedDamage;
     if(sum!=previousTotal && t<30){
      Info($"DAMAGE tick={now} appliedThisTick={sum} solo={one} hp={HP(one)}");
      previousTotal=sum;
     }
    }
    if((now-spawnTick)%4==0)Weapons(squad,t);
    string v=health.Visibility.ToString();
    if(v!=lastVisibility){Info($"Stealth {t:F2} visibility={v} {health.Visibility}");lastVisibility=v;}
   }
   if(tick%5==0){
    bool wide=t>13&&t<18;
    cam.MoveTo(new Vector3(p.X+(wide?-5:0),0,-p.Y+(wide?8:0)));cam.SetZoomRaw(wide?.77f:t<4?.35f:.25f);
   }
   if(stage==5&&t>=4){origin=p;Capture("idle");stage++;}
   if(stage==6&&t>=5){
    var goal=Battle.NavigationSystem.LegalizePosition(new V(site.X-22,site.Y-36),Battle.UnitSystem.GetNavMeshType(squad.UnitId));
    g.Move(goal,new V(-.43f,-.903f),-1,false);stage++;
   }
   if(stage==7&&t>=7){Capture("walk");stage++;}
   if(stage==8&&t>=10){
    Info($"Moved {origin} -> {p} distance={Dist(origin,p):F2}");
    walked=Dist(origin,p)>2;Capture("stand");g.Halt();stage++;
   }
   if(stage>=9 && id.EndsWith("4")){
    if(!once&&t>=10.5f){
     once=true;
     foreach(var x in All())older.Add(x.EntityId);
     var pt=Battle.NavigationSystem.LegalizePosition(new V(p.X-9,p.Y-17),Battle.UnitSystem.GetNavMeshType(squad.UnitId));
     g.SpawnUnit(Solo,opponent,0,pt,0,1,EntitySpawnedSource.Production,1);
    }
    if(once&&one<0){
     var dummy=All().FirstOrDefault(x=>x.Identifier==Solo&&x.BattleSlotId==opponent&&!older.Contains(x.EntityId)&&HP(x.EntityId)>0);
     if(dummy!=null){
      one=dummy.EntityId;oneTick=now;
      var dm=Battle.CombatSystem.GetDamageModel(dummy.DamageModelId);
      Info($"SINGLE target={one} hp={HP(one)}/{dm.MaxHealth} armour={dm.Armor} count={dummy.MemberCount}");
      g.Select(SelectMode.Replace,actor,side);g.Attack(one,false);
     }
    }
    if(one>=0&&t<18&&now!=oneTick&&Battle.CombatSystem.TryGetDamageMetrics(one,out var data)){
     oneTick=now;var cause=data.StrongestDamageCause;
     var hp=HP(one);
     if(hp!=previousHP && (cause.AttackerEntityId==actor || cause.AttackerEntityId==actor+1 || hp<previousHP-10))
      Info($"SOLO hit tick={now} from={cause.AttackerEntityId} hp={hp} difference={previousHP-hp} wpn={cause.WeaponIdentifier} actual={cause.ActualWeaponDamage} type={cause.Type}");
     previousHP=hp;
    }
    if(t<18)return;
    t-=8;
   }
   if(stage==9&&t>=11){
    before.Clear();foreach(var sample in All())before.Add(sample.EntityId);
    void Spawn(int x,int y,BattleSlotId seat){
     var point=Battle.NavigationSystem.LegalizePosition(new V(p.X+x,p.Y+y),Battle.UnitSystem.GetNavMeshType(squad.UnitId));
     g.SpawnUnit(Dummies,seat,0,point,0,1,EntitySpawnedSource.Production,1);
    }
    Spawn(-8,-16,opponent);Spawn(-9,-21,opponent);Spawn(-6,-11,side);Spawn(22,-22,opponent);
    stage++;
   }
   if(stage==10&&t>=11.5f){
    var group=All().Where(x=>x.Identifier==Dummies&&!before.Contains(x.EntityId)).OrderBy(x=>x.EntityId).ToList();
    if(group.Count!=4){if(t>15)Finish("dummy missing");return;}
    for(int i=0;i<4;i++){
     var target=group[i];targets[i]=target.EntityId;initial[i]=HP(target.EntityId);
     Battle.OrderSystem.AddHaltOrder(target.EntityId);
     Info($"Target {i} #{target.EntityId} slot={target.BattleSlotId} at {target.Position} hp={initial[i]}");
    }
    if(group[2].BattleSlotId!=side)throw new Exception("target order");
    g.Select(SelectMode.Replace,actor,side);g.Attack(targets[0],false);stage++;
   }
   if(stage==11&&t>=11.7f+photo*.85f&&photo<14){
    var hp=targets.Select(HP).ToArray();
    Info($"Cone t={t:F2} pos={p} hp={health.CurrentHealth} targets={string.Join(",",hp)}");
    if(photo==0||photo==2||photo==5||photo==7||photo==10||photo==13)Capture("battle"+photo);
    photo++;
   }
   if(stage==11&&t>=24){
    before.Clear();foreach(var u in All())before.Add(u.EntityId);
    g.SpawnUnit(Choppa,opponent,0,new V(p.X-2,p.Y-5),0,1,EntitySpawnedSource.Production,1);
    g.Select(SelectMode.Replace,actor,side);g.ChangeCombatStyle(CombatStyle.Melee);stage++;
   }
   if(stage==12&&t>=24.5f){
    var u=All().FirstOrDefault(x=>x.Identifier==Choppa&&x.BattleSlotId==opponent&&!before.Contains(x.EntityId));
    if(u==null){if(t>27)Finish("missing melee target");return;}
    meleeEnemy=u.EntityId;meleeStart=HP(meleeEnemy);
    Info($"Melee vs {meleeEnemy} HP={meleeStart}");g.Attack(meleeEnemy,false);stage++;
   }
   if(stage==13&&t>=27){Capture("melee");stage++;}
   if(stage==14&&t>=30){
    Capture("melee2");meleeHit=HP(meleeEnemy)<meleeStart;
    Info($"Melee HP={HP(meleeEnemy)} self={health.CurrentHealth}, queue={Pending(side,UnitKey)}/{Pending(side,Stock)}");
    stage++;
   }
   if(t>=32&&followed)Finish("complete");else if(t>48)Finish("missing queue follower");
  }catch(Exception ex){Msg.LogError("Trial "+ex);Finish("error");}
 }
}
#endif
