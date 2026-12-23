#if DEBUG
using KingArt.Application;
using KingArt.GameCore.ApplicationState;
using KingArt.GameCore.ApplicationSequences;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Public.Combat;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;
using KingArt.RTSCamera.Public;
using V=Vectrics.Vector2D;
using Squad=KingArt.BattleLib.Entities.Unit;
namespace KillaKans;
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial {
 static bool on=File.Exists(Path.Combine(Folder,"test.once"));
 static int step,count,wait,f,stage;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static GameSetupService setup;
 static V site;

 static BattleSlotId side;
 static readonly Dictionary<int,SingleUpgradeSlotItemViewModel> ui=new();
 static readonly List<int> squads=new();
 static readonly HashSet<int> seen=new();
 static float at;
 static int enemy=-1,shot;
 static float nextDump;
 static void Hurt(int idx,float amount){
  var u=Get(idx);
  var cause=DamageCause.NonVisual(-1);
  var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
  float applied=Battle.CombatSystem.ApplyNonHitDamage(u.DamageModelId,amount,20,1,0,ref cause);
  Info($"Damage {u.EntityId} applied={applied} hp={dm.CurrentHealth} deaths={dm.GetFittingMemberCountForCurrentHealth()}");
 }
 static void Pay(Game g,int idx){
  var u=Get(idx);
  Info($"ORDER reinforcement #{u.EntityId} at {u.Position} funds {Battle.ResourceSystem.GetResource(side,ResourceType.Requisition)}");
  g.UseAbility(AbilityType.Aid,Factory.Reinforce,u.EntityId,u.Position,new V(1,0),false,false);
 }
 [HarmonyPatch(typeof(ResourceSystem),"RemoveResourceInternal")]
 static class Payment{
  static void Prefix(ResourceType __1,ResourceChangeReason __2,float __3,int __4){
   if(on&&__3>=1&&(__4>0&&squads.Contains(__4)||__2.ToString().Contains("Reinfor")))Info($"PAID {__1} {__3} {__2} entity={__4}");
  }
 }
 static void Capture(string file)=>ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","KillaKans","test-"+file+".png"));
 static void Quit(){on=false;Info("Local trial finished");Application.Quit();}
 static Squad Get(int i){
  if(squads.Count<=i)return null;
  foreach(var uid in Battle.UnitSystem.GetUnitIds()){
   var u=Battle.UnitSystem.GetUnit(uid);if(u.EntityId==squads[i])return u;
  }
  return null;
 }
 static void Dump(int i,string msg){
  var u=Get(i);if(u==null)return;
  string state="",gear="";
  foreach(var m in u.Members)state+=" "+m.Identifier;
  foreach(var s in Battle.UpgradeSystem.GetUpgradeSlots(u.EntityId))gear+=" "+s._installedUpgradeIdentifier+"/"+s.SlotState+"/"+s.UpgradeOptions.Count;
  Info($"CHECK {msg} #{u.EntityId} ({u.MemberCount}/{u.MaxMemberCount}) hp={Battle.CombatSystem.GetDamageModel(u.DamageModelId).CurrentHealth} {state} GEAR{gear}");
 }
 static void Buy(Game g,int i,int slot,int gear){
  if(Get(i) is not {} u)return;
  if(!Battle.UpgradeSystem.TryGetUpgradeOption(side,Gear[gear],out var opt)){Info("MISSING "+gear);return;}
  Info($"Buy {i} slot={slot} {Gear[gear]} status={opt.Status} oid={opt.ModelId}");
  if(slot==2)g.StartUpgrade(u.EntityId,side,opt.ModelId,slot);
  else g.ReplaceUpgrade(u.EntityId,side,opt.ModelId,slot);
 }
 static void Select(Game g,int i){
  if(Get(i) is not {} u)return;
  g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,u.EntityId,side);
  var camera=ServiceLocator.GetService<ICameraManager>();
  camera.MoveTo(new Vector3(u.Position.X,0,-u.Position.Y));camera.SetZoomRaw(.31f);camera.RotateYToEuler(142);
 }
 [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"Update")]
 static class Grab {
  static void Postfix(SingleUpgradeSlotItemViewModel __instance){
   if(!on||!squads.Contains(__instance.EntityId))return;
   if(__instance.SlotTag=="equipment"&&__instance.SlotId==0)ui[__instance.EntityId]=__instance;
   if(seen.Add(__instance.Pointer.GetHashCode()))Info($"View {__instance.EntityId} {__instance.SlotTag} {__instance.Identifier} clickable={__instance.IsInteractable}");
  }
 }
 static void Postfix(){
  if(!on)return;
  try{
   if(count==0)File.Move(Path.Combine(Folder,"test.once"),Path.Combine(Folder,"test.done"),true); if(count%600==0)Info($"Trial {count} step={step} f={f} stage={stage}");
   if(count++>22000){Quit();return;}
   if(step==0){
    // The game can report Offline while the main menu and profile are still
    // initializing. Never race that sequence or take over an existing match.
    var game=ServiceLocator.GetService<Game>();
    if(count>8500||game?.IsGameRunning==true){on=false;return;}
    if(count%60!=0||game==null||game.State.ToString()!="Offline"||
       ServiceLocator.GetService<IApplicationStateHandler>()?.CurrentState!=ApplicationState.MainMenu||
       ServiceLocator.GetService<IApplicationSequenceService>()?.IsDone!=true||
       ServiceLocator.GetService<ILoadingManager>()?.IsLoading!=false)return;
    var config=ServiceLocator.GetService<KingArt.Serialization.IConfigService>();
    if(config==null||!config.TryGetScenarioConfig("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",out var scene,false))return;
    if(!UnitData.DataByName.ContainsKey(Stock)||StructureData.DataByName.Count==0)return;
    step=1;setup=ServiceLocator.GetService<GameSetupService>();
    task=setup.SetupGame(GameSetupType.Skirmish,scene,"",false,null,-1,null,GameDifficulty.Normal);
   }
   if(step==1&&task.IsCompleted){
    if(!task.Result){on=false;return;}
    Info("setup "+task.Result);step=3;
    foreach(var item in setup.CurrentSetup.SetupSlots)if(item.IsOccupiedByLocalPlayer)item.SwitchFaction(Faction.Ork);
   }
   if(step==3&&++wait>90){step=2;setup.StartSinglePlayerGameAsync(GameDifficulty.Normal);}
   if(step!=2)return;
   var g=ServiceLocator.GetService<Game>();
   if(!g.IsBattleRunning||g.IsMultiplayerGame||g._battle.CurrentTick<20)return;
   if(!Factory.Active){Info("Missing plugin");Quit();return;}
   f++;side=g.LocalPlayerBattleSlotId;
   if(f==1){
    var hqs=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetHqEntitiesOfBattleSlot(side,hqs);
    Battle.StructureSystem.IsStructure(hqs[0],out var hq);var p=Battle.StructureSystem.GetStructurePosition(hq);
    site=new V(p.X-28,p.Y-10);
    Info($"HQ {p}, site {site}, slot {side}");
    g.SpawnStructure(Yard,side,KingArt.BattleLib.Systems.StructurePhaseSpawnOption.FinishedStructure,site,0);
    foreach(var res in new[]{ResourceType.Power,ResourceType.Requisition,ResourceType.Waaagh})Battle.ResourceSystem.SetResource(side,res,ResourceChangeReason.Scripting,1800);
   }
   if(f==50){
    // First squad is under the HQ reinforcement aura. Keep the combat trial
    // outside its radius so hostile fire cannot interrupt the first test.
    g.SpawnUnit(UnitKey,side,0,new V(site.X+21,site.Y-2),0,1,EntitySpawnedSource.Production,1);
    g.SpawnUnit(UnitKey,side,0,new V(site.X-33,site.Y-42),0,1,EntitySpawnedSource.Production,1);
   }
   if(f%10==0)foreach(var uid in Battle.UnitSystem.GetUnitIds()){
    var u=Battle.UnitSystem.GetUnit(uid);if(u.Identifier==UnitKey&&!squads.Contains(u.EntityId)){squads.Add(u.EntityId);Dump(squads.Count-1,"born");}
   }
   if(f==112){
    if(squads.Count!=2){Info("Missing squad");Quit();return;}
    if(Get(0).Position.X<Get(1).Position.X)squads.Reverse();
    Select(g,0);Buy(g,0,2,5);Buy(g,1,0,3);at=Time.time;
   }
   if(f<113)return;
   float t=Time.time-at;
   if(t>=nextDump){
    nextDump=t+2;
    for(int i=0;i<2;i++)if(Get(i) is {} u){
     var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
     Info($"REC {t:F1} #{u.EntityId} {u.MemberCount}/{u.MaxMemberCount} {dm.CurrentHealth}/{dm.GetMaxHealthWithCurrentMembers()} req={Battle.ResourceSystem.GetResource(side,ResourceType.Requisition)}");
    }
   }
   if(t>9&&stage==0){
    stage++;Select(g,1);var pos=Get(1).Position;
    g.SpawnUnit("unit_ork_choppaboy_choppa_default",(BattleSlotId)2,0,new V(pos.X-5,pos.Y-2),0,1,EntitySpawnedSource.Production,1);
   }
   if(t>9.5f&&stage==1){stage++;g.ChangeCombatStyle(CombatStyle.Melee);}
   if(t>10&&stage==2){
    foreach(var uid in Battle.UnitSystem.GetUnitIds()){
     var foe=Battle.UnitSystem.GetUnit(uid);
     if(foe.Identifier=="unit_ork_choppaboy_choppa_default"&&foe.BattleSlotId!=side&&Math.Abs(foe.Position.X-Get(1).Position.X)<18){
      stage++;enemy=foe.EntityId;g.Attack(enemy,false);Info($"ATTACK {enemy}");break;
     }
    }
   }
   if(t>10&&Get(1) is {} warrior){
    var cam=ServiceLocator.GetService<ICameraManager>();
    cam.MoveTo(new Vector3(warrior.Position.X,0,-warrior.Position.Y));cam.SetZoomRaw(.38f);
    if(t>11+shot*.37f&&shot<12){shot++;Capture("strike"+shot);}
   }
   if(t>20)Quit();
  }catch(Exception ex){Msg.LogError("Trial error "+ex);Quit();}
 }
}
#endif





