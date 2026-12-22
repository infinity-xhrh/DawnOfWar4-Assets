#if DEBUG
using KingArt.Application;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Production;
using KingArt.RTSCamera.Public;
using V=Vectrics.Vector2D;
namespace Solemnace;

// Local end-to-end verification for the skirmish build. Active only with a
// one-shot trial.once marker in the plugin directory. Not present in Release.
[HarmonyPatch(typeof(Updater),"Update")]
static class Trial {
 static readonly string Dir=Path.Combine(Paths.PluginPath,"Solemnace");
 static bool enabled=File.Exists(Path.Combine(Dir,"trial.once"));
 static SingleUpgradeSlotItemViewModel gallery,host;
 static ProductionUnitsViewModel trazynButton;
 static readonly HashSet<string> seenViews=new(),seenButtons=new();
 static int step,count,playing,lobbyWait,stage,spawnedAt,buyAt,castAt,hostBuyAt,warriorAt,transferAt,readyAt;
 static int openAt;
 static V expected;
 static int battleAt,enemy=-1,photos,march,duel;
 static float lastPicture;
 internal static void Pose(int id,float weight,float phase,int combo,float hit,Vector3 where,float dt){
  if(!enabled||stage!=20)return;
  if(weight>.8f)march++;
  if(hit>.8f)duel++;
  if(playing%45==0)Info($"pose {playing} stride={weight:F2} strike={hit:F2} phase={phase:F3} combo={combo} pos={where} dt={dt:F4}");
  if(hit>.85f&&combo<2&&Time.time-lastPicture>.32f&&photos<9){
   lastPicture=Time.time;Info($"image {photos} phase={phase:F2} combo={combo}");Capture("clash"+(photos++).ToString("D2"));
  }
 }
 static BinaryWriter poses;
 internal static void Trace(Dictionary<string,Transform> parts,Transform root){
  if(!enabled||stage!=20)return;
  if(poses==null){
   poses=new BinaryWriter(File.Create(Path.Combine(Paths.GameRootPath,"..","Trazyn","movement.bin")));
   poses.Write(parts.Count);
   foreach(var part in parts)poses.Write(part.Key);
  }
  poses.Write(Time.time);poses.Write(playing-battleAt);
  void Position(Vector3 p){poses.Write(p.x);poses.Write(p.y);poses.Write(p.z);}
  void Rotation(Quaternion q){poses.Write(q.x);poses.Write(q.y);poses.Write(q.z);poses.Write(q.w);}
  Position(root.position);Rotation(root.rotation);Position(parts["Pelvis"].localPosition);
  foreach(var part in parts)Rotation(part.Value.localRotation);
  poses.Write(parts["Mantle"].localScale.y);poses.Write(parts["Apron"].localScale.y);
 }
 static void Exercise(Game g){
  if(Relics.Find() is not {} hero){Info("FAIL missing hero");Quit();return;}
  var camera=ServiceLocator.GetService<ICameraManager>();
  var a=hero.Position;int f=playing-battleAt;
  if(f==1){
   SelectHero(g);
   gallery._upgradeModule.DisplayUpgradeOptionOverView=false;
   Info($"cooldown {gallery.AbilityActor?.CurrentCooldown} max={gallery.AbilityActor?.MaxCooldown} clickable={gallery.IsInteractable}");
   g.UseAbility(AbilityType.MultiStep,Wargear.CollectorId,-1,new V(a.X+9,a.Y+9),new V(1,0),false,false);
  }
  if(f==36){
   int guards=0;foreach(var uid in Battle.UnitSystem.GetUnitIds())if(Battle.UnitSystem.GetUnit(uid)?.Identifier==Guard)guards++;
   Info($"guard count after repeat={guards}");
   g.Move(new V(a.X-41,a.Y-12),new V(-1,0),0,false);
  }
  if(f>25&&f%2==0){
   camera.MoveTo(new Vector3(a.X,0,-a.Y));camera.SetZoomRaw(f<250?.19f:.245f);
  }
  if(f==32)camera.RotateYToEuler(150);
  if(f==120||f==156||f==760||f==825||f==854||f==882)Capture("march"+f);
  if(f==225)g.SpawnUnit("unit_ork_shootaboy_shoota_default",(BattleSlotId)2,0,new V(a.X-4,a.Y-2),0,1,KingArt.BattleLib.Messages.Public.EntitySpawnedSource.Production,1);
  if(f>=248&&enemy<0){
   foreach(var i in Battle.UnitSystem.GetUnitIds()){
    var foe=Battle.UnitSystem.GetUnit(i);
    if(foe==null||!foe.Identifier.StartsWith("unit_ork_shootaboy")||Math.Abs(foe.Position.X-a.X)>45)continue;
    enemy=foe.EntityId;g.Attack(enemy,false);Info($"melee order {enemy} pos={foe.Position} from={a}");break;
   }
  }
  if(f%60==0&&enemy>=0&&Battle.UnitSystem.TryGetUnit(enemy,out KingArt.BattleLib.Entities.Unit target)){
   var dm=Battle.CombatSystem.GetDamageModel(target.DamageModelId);
   Info($"melee frame={f} tick={Relics.Tick} enemyhp={dm.CurrentHealth} targetCount={hero.SyncAttackTargets.Count} enemyPos={target.Position} heroPos={a}");
  }
  if(f==480||f==570||f==660)Capture("combat"+f);
  if(f==780&&Battle.UnitSystem.TryGetUnitsForBattleSlot(g.LocalPlayerBattleSlotId,out var ids)){
   foreach(var id in ids)if(Battle.UnitSystem.GetUnitIdentifier(id).StartsWith("unit_nec_warrior_"))g.RemoveUnit(Battle.UnitSystem.GetUnit(id).EntityId);
  }
  if(f==830)g.SpawnUnit(Warrior,g.LocalPlayerBattleSlotId,0,new V(400,-22),0,1,KingArt.BattleLib.Messages.Public.EntitySpawnedSource.Production,1);
  if(f>=932){
   float paid=0;var dm=Battle.CombatSystem.GetDamageModel(hero.DamageModelId);
   float before=dm.CurrentHealth;bool near=Relics.Nearest(hero)!=null;
   dm.DoDamageToHealth(60,ref paid,0);
   Info($"outside near={near} hpLoss={before-dm.CurrentHealth} paid={paid}");
   Info($"motion march={march} duel={duel} photos={photos}");Quit();
  }
 }
 static int spawnWait;
 static bool transferOk;
 static Il2CppSystem.Threading.Tasks.Task<bool> task;
 static GameSetupService setup;

 static void Capture(string file)=>ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath,"..","Trazyn","trial-"+file+".png"));
 static void Snap(Game g,string tag){
  var slot=g.LocalPlayerBattleSlotId;
  Info($"snap {tag} tick={g._battle.CurrentTick} dom={Battle.ResourceSystem.GetResource(slot,ResourceType.Dominion)} inprod={Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(slot,Lord)} trazyn={(Relics.Find()!=null)} online={Relics.online} owner={Relics.owner}");
 }
 static bool Has(int entityId,string id)=>Battle.AbilitySystem.HasAbility(AbilityType.MultiStep,entityId,id,out _,true);
 static bool AnyLychguard(){
  if(!Battle.UnitSystem.TryGetUnitsForBattleSlot(Relics.side,out var ids))return false;
  foreach(var id in ids){
   var u=Battle.UnitSystem.GetUnit(id);if(u==null||u.Identifier!=Guard)continue;
   float dx=u.Position.X-expected.X,dy=u.Position.Y-expected.Y;
   if(dx*dx+dy*dy>64)continue;
   var dm=Battle.CombatSystem.GetDamageModel(u.DamageModelId);
   Info($"lychguard #{u.EntityId} pos={u.Position} expected={expected} error={MathF.Sqrt(dx*dx+dy*dy):F3} hp={dm.CurrentHealth}");
   return dm.CurrentHealth>0;
  }
  return false;
 }
 static bool Selected(int id){
  try{var s=ServiceLocator.GetService<KingArt.Selection.ISelectionManager>();return s!=null&&s.IsSelected(id);}catch(Exception e){Info("Selected "+e.Message);return false;}
 }
 static void CastAt(Game g,string tag,float dx,float dy){
  if(Relics.Find() is not {} c){Info($"cast {tag} no caster");return;}
  var p=new V(c.Position.X+dx,c.Position.Y+dy);
  Info($"cast {tag} at {p} from {c.Position} selected={Selected(c.EntityId)} tick={g._battle.CurrentTick}");
  g.UseAbility(AbilityType.MultiStep,Wargear.CollectorId,0,p,new V(1,0),false,false);
  castAt=playing;
 }
 static void ConfirmTarget(Game g){
  try{
   var bm=ServiceLocator.GetService<KingArt.Battle.IBattleManager>();
   var bi=bm?.BattleInput?.TryCast<KingArt.Input.InputModes.BattleInput>();
   var mode=bi?.CurrentInputMode;
   Info($"input mode={mode?.GetType().FullName}");
   try{
    var k=Il2CppInterop.Runtime.IL2CPP.il2cpp_object_get_class(mode.Pointer);
    var nm=System.Runtime.InteropServices.Marshal.PtrToStringAnsi(Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_name(k));
    Info($"input mode class={nm}");
   }catch(Exception ee){Info("mode class err "+ee.Message);}
   var pos=default(KingArt.Input.InputModes.AbilityTargetPositionInputMode);
   var ent=default(KingArt.Input.InputModes.AbilityTargetInputMode);
   if(bi!=null){
    try{Info($"TryGet pos={bi.TryGetInputMode<KingArt.Input.InputModes.AbilityTargetPositionInputMode>(out pos)}");}catch(Exception ee){Info("TryGet pos err "+ee.Message);}
    try{Info($"TryGet ent={bi.TryGetInputMode<KingArt.Input.InputModes.AbilityTargetInputMode>(out ent)}");}catch(Exception ee){Info("TryGet ent err "+ee.Message);}
   }
   if(Relics.Find() is not {} t){Info("no caster");return;}
   expected=new V(t.Position.X-90,t.Position.Y-40);
   if(pos!=null){
    var tp=new V(t.Position.X-90,t.Position.Y-40);
    Info($"confirm position mode pos={tp}");
    pos.ExecuteAbility(tp,new V(1,0));
    Info("target confirm invoked (pos)");
    return;
   }
   if(ent!=null){
    var wp=new Vector3(t.Position.X-90,0f,-(t.Position.Y-40));
    ent._position=wp;ent._isPositionLegal=true;
    var mi=AccessTools.Method(typeof(KingArt.Input.InputModes.AbilityTargetInputMode),"ExecuteAbility",new Type[]{typeof(Vector3),typeof(Vector3)});
    Info($"confirm entity mode wp={wp} mi={mi}");
    mi?.Invoke(ent,new object[]{wp,new Vector3(1,0,0)});
    Info("target confirm invoked (ent)");
    return;
   }
   Info("no aim mode");
  }catch(Exception e){Info("confirm err "+e);}
 }
 static void SelectHq(Game g){
  var slot=g.LocalPlayerBattleSlotId;var hqs=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetHqEntitiesOfBattleSlot(slot,hqs);
  if(hqs.Count==0){Info("no HQ");return;}
  var eid=hqs[0];Battle.StructureSystem.IsStructure(eid,out var sid);var id=Battle.StructureSystem.GetIdentifier(sid);var p=Battle.StructureSystem.GetStructurePosition(sid);
  Info($"select hq #{eid} {id} pos={p}");
  ServiceLocator.GetService<ICameraManager>().MoveTo(new Vector3(p.X,0,-p.Y));
  g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,eid,slot);
 }
 static void SelectHero(Game g){
  if(Relics.Find() is not {} h)return;
  var slot=g.LocalPlayerBattleSlotId;
  ServiceLocator.GetService<ICameraManager>().MoveTo(new Vector3(h.Position.X,0,-h.Position.Y));
  g.Select(KingArt.BattleLib.Control.Commands.SelectMode.Replace,h.EntityId,slot);
  Info($"select trazyn #{h.EntityId} pos={h.Position} selected={Selected(h.EntityId)} tick={g._battle.CurrentTick}");
 }
 static void SetDom(Game g,float amount)=>Battle.ResourceSystem.SetResource(g.LocalPlayerBattleSlotId,ResourceType.Dominion,KingArt.BattleLib.Messages.Public.ResourceChangeReason.Scripting,amount);
 static void LogButton(string tag){
  if(trazynButton==null){Info($"button {tag} null");return;}
  var a=trazynButton.ProductionOptionActor;
  Info($"button {tag} ident={trazynButton.Identifier} actor={(a!=null?a.Identifier:"null")} actorOid={(a!=null?a.ProductionOptionModelId.ToString():"-")} orderOid={orderId} clickable={trazynButton.IsInteractable} missing={trazynButton.IsMissingResources} unavail={trazynButton.IsUnavailable} anyUnavail={trazynButton.IsAnyUnavailable} locked={trazynButton.IsLocked}");
 }
 static void OpenGear(Game g){
  var btn=trazynButton;
  if(btn!=null)btn.ProduceUnit();
  else throw new InvalidOperationException("No HUD production option");
 }
 static int FirstHq(Game g){
  var hqs=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetHqEntitiesOfBattleSlot(g.LocalPlayerBattleSlotId,hqs);
  return hqs.Count>0?hqs[0]:-1;
 }
 static ProductionOptionId orderId;
 static void DumpHq(Game g,string tag){
  try{
   var slot=g.LocalPlayerBattleSlotId;var hqs=new Il2CppSystem.Collections.Generic.List<int>();Battle.StructureSystem.GetHqEntitiesOfBattleSlot(slot,hqs);
   if(hqs.Count==0){Info($"hq {tag} none");return;}
   var eid=hqs[0];Battle.StructureSystem.IsStructure(eid,out var sid);var id=Battle.StructureSystem.GetIdentifier(sid);
   Info($"hq {tag} #{eid} {id}");
   if(!Battle.ProductionSystem.IsProductionProvider(eid,out var pid)){Info($"hq {tag} not producer");return;}
   var opts=new Il2CppSystem.Collections.Generic.List<ProductionOptionId>();Battle.ProductionSystem.GetAvailableProductionOptionsFill(pid,opts);
   Info($"hq {tag} optcount={opts.Count}");
   foreach(var oid in opts){
    var m=Battle.ProductionSystem.GetProductionOption(oid);string costs="";if(m.BuildCosts!=null)foreach(var c in m.BuildCosts)costs+=c.ToString()+" ";
    Info($"hq {tag} opt {m.Identifier} oid={oid} cost=[{costs.Trim()}] time={m.BuildTime} status={m.Status} limited={m.IsLimitedUnit} pop={m.PopulationCost}");
    if(m.Identifier==Lord)orderId=oid;
   }
  }catch(Exception e){Info("DumpHq "+e.Message);}
 }
 static void LogGear(Game g,string tag){
  try{
   if(Relics.Find() is not {} t){Info($"gear {tag} no trazyn");return;}
   Info($"gear {tag} entity={t.EntityId} owner={Relics.owner} online={Relics.online}");
   var gs=Battle.UpgradeSystem.GetUpgradeSlots(t.EntityId);
   foreach(var s in gs){
    Info($"gear {tag} tag={s.SlotTag} state={s.SlotState} installed={s._installedUpgradeIdentifier} waspre={s._wasPreInstalled} slotted={s.SlottedUpgrade} options={s.UpgradeOptions?.Count}");
    if(s.UpgradeOptions!=null)foreach(var oid in s.UpgradeOptions){
     var m=Battle.UpgradeSystem.GetUpgradeOption(g.LocalPlayerBattleSlotId,oid);
     string costs="";if(m.UpgradeCost!=null)foreach(var c in m.UpgradeCost)costs+=c.ToString()+" ";
     Info($"gear {tag}  opt {m.Identifier} status={m.Status} locked={m.LockedReason} cost=[{costs.Trim()}]");
    }
   }
   Info($"gear {tag} abilities host={Has(t.EntityId,Wargear.HostId)} collector={Has(t.EntityId,Wargear.CollectorId)} relics={Relics.collector}/{Relics.host}");
  }catch(Exception e){Info("LogGear "+e);}
 }
 static void LogView(string name,SingleUpgradeSlotItemViewModel s){
  if(s==null){Info($"view {name} null");return;}
  Info($"view {name} tag={s.SlotTag} entity={s.EntityId} active={s.ActiveSubSlots} clickable={s.IsInteractable} item={s.Identifier} ability={s._abilityIdentifier} open={s._upgradeModule.DisplayUpgradeOptionOverView}");
  for(int i=0;i<s.ActiveSubSlots;i++){
   var o=s.ActiveUpgradeSlots[i];
   Info($"view {name} option {i} {o.UpgradeIdentifier} interact={o.IsInteractable} missing={o.IsMissingResources} title={o._tooltipTitle} desc={o._tooltipDescription} why={o._currentUnavailableReason}");
  }
 }
 static void LogViews(string tag){
  Info($"views {tag} gallery={(gallery!=null)} host={(host!=null)} seen=[{string.Join(",",seenViews)}]");
  LogView("gallery",gallery);LogView("host",host);
 }
 static void Buy(SingleUpgradeSlotItemViewModel slot,string tag){
  if(slot==null||slot.ActiveSubSlots<1){Info($"buy {tag} no subslots");return;}
  var opt=slot.ActiveUpgradeSlots[0];
  Info($"buy {tag} {opt.UpgradeIdentifier} interact={opt.IsInteractable} missing={opt.IsMissingResources}");
  opt.Execute();
 }
 static void Quit(){poses?.Dispose();enabled=false;Info("Test ended");Application.Quit();}

 [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"Update")]
 static class Grab {
  static void Postfix(SingleUpgradeSlotItemViewModel __instance){
   if(!enabled||Relics.owner<0||__instance.EntityId!=Relics.owner)return;
   if(__instance.SlotTag=="equipment")gallery=__instance;
   if(__instance.SlotTag=="trait")host=__instance;
   var k=__instance.EntityId+":"+__instance.SlotTag;
   if(seenViews.Add(k))Info($"captured view {__instance.SlotTag} entity={__instance.EntityId} id={__instance.Identifier} active={__instance.ActiveSubSlots} clickable={__instance.IsInteractable}");
  }
 }
 [HarmonyPatch(typeof(ProductionUnitsViewModel),"Update")]
 static class ButtonGrab {
  static void Postfix(ProductionUnitsViewModel __instance){
   if(!enabled)return;
   var id=__instance.Identifier??"null";
   var a=__instance.ProductionOptionActor;
   if(seenButtons.Add(id))Info($"captured button {id} actor={(a!=null?a.Identifier:"null")} actorOid={(a!=null?a.ProductionOptionModelId.ToString():"-")} clickable={__instance.IsInteractable}");
   if(id==Lord&&a!=null&&a.Identifier==Lord)trazynButton=__instance;
  }
 }
 [HarmonyPatch(typeof(ProductionUnitsViewModel),"ProduceUnit")]
 static class WatchProduceUnit {
  static void Prefix(ProductionUnitsViewModel __instance){
   if(!enabled)return;
   var a=__instance.ProductionOptionActor;
   Info($"ProduceUnit called ident={__instance.Identifier} actor={(a!=null?a.Identifier:"null")} actorOid={(a!=null?a.ProductionOptionModelId.ToString():"-")}");
  }
 }
 [HarmonyPatch(typeof(ProductionModuleViewModel),"ProduceUnit")]
 static class WatchModuleProduce {
  static void Prefix(ProductionOptionId __0){
   if(!enabled)return;
   try{Info($"ModuleProduceUnit oid={__0} ident={KingArt.BattleLib.Battle.ProductionSystem.GetProductionOption(__0).Identifier}");}catch(Exception e){Info("ModuleProduce log "+e.Message);}
  }
 }
 [HarmonyPatch(typeof(KingArt.GameLib.Game),"UseAbility",new Type[]{typeof(AbilityType),typeof(string),typeof(int),typeof(V),typeof(V),typeof(bool),typeof(bool)})]
 static class WatchUseAbility {
  static void Prefix(AbilityType __0,string __1,int __2,V __3){
   if(!enabled)return;
   Info($"Game.UseAbility type={__0} id={__1} target={__2} pos={__3}");
  }
 }
 public static void Postfix(){
  if(!enabled)return;
  if(count==0){var p=Path.Combine(Dir,"trial.once");if(File.Exists(p))File.Delete(p);Info("trial start");}
  try{
   if(count%500==0)Info($"trial {count} step {step} stage {stage} playing {playing}");
   if(count++>19000){Info("trial timeout");Quit();return;}
   if(step==0&&count>=1680&&count%60==0){
    var config=ServiceLocator.GetService<KingArt.Serialization.IConfigService>();
    if(config==null||!config.TryGetScenarioConfig("DesertWasteland_BarrenFrontline_BarrenFrontline_Skirmish_2p_01",out var scene,false))return;
    if(!UnitData.DataByName.ContainsKey(Source)||StructureData.DataByName.Count==0)return;
    step=1;
    setup=ServiceLocator.GetService<GameSetupService>();
    task=setup.SetupGame(GameSetupType.Skirmish,scene,"",false,null,-1,null,GameDifficulty.Normal);
   }
   if(step==1&&task.IsCompleted){
    step=3;Info($"setup {task.Result}");
    foreach(var item in setup.CurrentSetup.SetupSlots){
     if(!item.IsOccupiedByLocalPlayer)continue;
     item.SwitchFaction(Faction.Necron);
     if(!Vault.Make())throw new Exception("no data");
     foreach(var id in item.BattleSetup.ChosenHeroIdentifiers)Info("picked "+id);
    }
   }
   if(step==3){
    if(lobbyWait==35&&Keys.lobby!=null)Keys.pressed=true;
    if(++lobbyWait==65){
     Info($"setup recognized={Keys.lobby!=null} selected="+setup.LocalSetupSlot.BattleSetup.ChosenHeroIdentifiers.Contains(Lord));
     Capture("lobby");
    }
    if(lobbyWait<88)return;
    if(!setup.LocalSetupSlot.BattleSetup.ChosenHeroIdentifiers.Contains(Lord)){Info("fallback hero");setup.LocalSetupSlot.ChangeFactionHero(Lord);}
    step=2;
    setup.StartSinglePlayerGameAsync(GameDifficulty.Normal);
   }
   if(step==2){
    var g=ServiceLocator.GetService<Game>();
    if(!g.IsBattleRunning||g.IsMultiplayerGame)return;
    if(g._battle.CurrentTick<20)return;
    playing++;
    if(stage==20){Exercise(g);return;}
    if(playing==1){
     Snap(g,"start");DumpHq(g,"start");
     if(Relics.Find()!=null)Info("FAIL commander already present before production");
     stage=1;
    }
    if(stage==1&&playing>=5){SelectHq(g);stage=2;}
    if(stage==2&&playing>=32){
     SetDom(g,49);DumpHq(g,"at49");LogButton("at49");stage=3;
    }
    if(stage==3&&playing>=48){
     LogButton("attempt49");
     if(trazynButton!=null&&!trazynButton.IsAnyUnavailable&&!trazynButton.IsMissingResources)OpenGear(g);
     else Info("49 click blocked by UI");
     stage=4;
    }
    if(stage==4&&playing>=75){
     Snap(g,"after49");Info($"order49 blocked={(Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(g.LocalPlayerBattleSlotId,Lord)==0)}");
     SetDom(g,50);stage=5;
    }
    if(stage==5&&playing>=95){
     LogButton("at50");Capture("hq50");OpenGear(g);stage=6;spawnWait=playing;
    }
    if(stage==6&&playing>=125){
     Snap(g,"after50");DumpHq(g,"after50");
     if(Battle.ProductionSystem.GetUnitInProductionCountForBattleSlotWithIdentifier(g.LocalPlayerBattleSlotId,Lord)>0){Info("production ordered");stage=7;}
     else{Info("FAIL production did not start");Quit();return;}
    }
    if(stage==7){
     var t=Relics.Find();
     if(t!=null){
      spawnedAt=playing;Info($"PRODUCED trazyn #{t.EntityId} pos={t.Position} tick={g._battle.CurrentTick}");
      Snap(g,"spawned");stage=81;
     }else if(playing%120==0)Snap(g,"waiting");
     else if(playing>spawnWait+2800){Info("FAIL no trazyn after production");Quit();}
    }
    if(stage==81&&playing>=spawnedAt+8){SelectHero(g);Capture("spawn");stage=8;}
    if(stage==8&&playing>=spawnedAt+40){
     LogGear(g,"spawn");LogViews("spawn");Capture("panel");stage=9;
    }
    if(stage==9){
     if(gallery!=null&&host!=null){
      Snap(g,"poor");LogViews("poor");SetDom(g,100);Snap(g,"set100");stage=91;
     }else if(playing>=spawnedAt+120){Info("FAIL missing upgrade views");Quit();}
    }
    if(stage==91&&playing>=spawnedAt+75){
     Snap(g,"beforeGallery");LogViews("beforeOpen");gallery.Execute();openAt=playing;stage=10;
    }
    if(stage==10&&playing==openAt+10&&gallery.ActiveSubSlots>0){
     var opt=gallery.ActiveUpgradeSlots[0];
     opt.OnHovered(true);opt.UpdateToolTip(true);
     Info($"gallery tooltip title={opt._tooltip.Title} description={opt._tooltip.Description}");
    }
    if(stage==10&&playing==openAt+20)Capture("tooltip");
    if(stage==10){
     if(gallery!=null&&gallery._upgradeModule.DisplayUpgradeOptionOverView&&gallery.ActiveSubSlots>0&&playing>=openAt+30){
      LogViews("galleryOpen");Snap(g,"galleryOpen");Capture("gallery-open");gallery.ActiveUpgradeSlots[0].OnHovered(false);Buy(gallery,"gallery");stage=11;buyAt=playing;
     }else if(playing>=spawnedAt+260){Info("FAIL gallery did not open");Quit();}
    }
    if(stage==11){
     if(playing==buyAt+25){LogGear(g,"galleryBought");Snap(g,"galleryBought");}
     if(playing>=buyAt+140){
      LogGear(g,"afterGallery");
      if(Relics.Find() is {} t&&Has(t.EntityId,Wargear.CollectorId)){Info("collector unlocked");readyAt=playing;stage=121;}
      else if(playing>=buyAt+320){Info("FAIL collector not unlocked");Quit();}
     }
    }
    if(stage==121&&playing>=readyAt+35){if(gallery!=null)gallery._upgradeModule.DisplayUpgradeOptionOverView=false;SelectHero(g);Info("closed upgrade overview");stage=122;}
    if(stage==122&&playing>=readyAt+110){
     Info($"before ability cast ability={gallery?._abilityIdentifier} selected={Relics.Find() is {} hq&&Selected(hq.EntityId)} open={gallery?._upgradeModule.DisplayUpgradeOptionOverView}");
     Info($"targeting before Execute={gallery?.IsTargeting()}");
     gallery?.Execute();Info("cast via wargear slot icon");castAt=playing;stage=13;
    }
    if(stage==13&&playing>=castAt+30){
     try{Info($"targeting after Execute={gallery?.IsTargeting()}");}catch(Exception e){Info("targeting check "+e.Message);}
     Info("AWAITING CAST CLICK");stage=131;
    }
    if(stage==131){
     if(playing==castAt+35)ConfirmTarget(g);
     if(AnyLychguard()){Info($"collector cast result=True after {playing-castAt} frames");stage=130;}
     else if(playing>=castAt+1800){Info("collector cast result=False");stage=130;}
    }
    if(stage==130&&playing>castAt+80){
     Snap(g,"afterCast");
     SetDom(g,100);
     try{Info($"after icon cast targeting={gallery?.IsTargeting()} clickable={gallery?.IsInteractable}");}catch(Exception e){Info("targeting log "+e.Message);}
     LogViews("afterCast");Capture("after-cast");
     if(host!=null&&host._upgradeModule.DisplayUpgradeOptionOverView&&host.ActiveSubSlots>0){
      Capture("host-open");host.ActiveUpgradeSlots[0].OnHovered(false);LogViews("hostOpen");Buy(host,"host");stage=15;warriorAt=playing;
     }else{host?.Execute();hostBuyAt=playing;stage=14;}
    }
    if(stage==14&&playing==hostBuyAt+12&&host.ActiveSubSlots>0){
     var opt=host.ActiveUpgradeSlots[0];
     opt.OnHovered(true);opt.UpdateToolTip(true);
     Info($"host tooltip title={opt._tooltip.Title} description={opt._tooltip.Description}");
    }
    if(stage==14&&playing==hostBuyAt+20)Capture("host-tooltip");
    if(stage==14){
     if(host!=null&&host._upgradeModule.DisplayUpgradeOptionOverView&&host.ActiveSubSlots>0&&playing>=hostBuyAt+25){
      LogViews("hostOpen");Buy(host,"host");stage=15;warriorAt=playing;
     }else if(playing>=hostBuyAt+180){Info($"FAIL host menu open={host?.ActiveSubSlots}");Quit();}
    }
    if(stage==15){
     if(playing==warriorAt+25)Snap(g,"hostBought");
     if(playing>=warriorAt+140){
      LogGear(g,"afterHost");
      if(Relics.Find() is {} t&&Has(t.EntityId,Wargear.HostId)){
       var w=Battle.UnitSystem.TryGetUnitsForBattleSlot(g.LocalPlayerBattleSlotId,out var ids);
       Info($"host unlocked; warrior spawn at {new V(t.Position.X+8,t.Position.Y-5)}");
       g.SpawnUnit(Warrior,g.LocalPlayerBattleSlotId,0,new V(t.Position.X+8,t.Position.Y-5),0,1,KingArt.BattleLib.Messages.Public.EntitySpawnedSource.Production,1);
       transferAt=playing;stage=16;
      }else if(playing>=warriorAt+420){Info("FAIL host not unlocked");Quit();}
     }
    }
    if(stage==16&&playing>=transferAt+60){
     if(Relics.Find() is {} t){
      var dm=Battle.CombatSystem.GetDamageModel(t.DamageModelId);float paid=0;var near=Relics.Nearest(t);
      Info($"transfer before hero={dm.CurrentHealth} near={near?.CurrentHealth}");
      if(near!=null){dm.DoDamageToHealth(60,ref paid,0);Info($"transfer after hero={dm.CurrentHealth} near={near.CurrentHealth}");transferOk=dm.CurrentHealth==2000f&&Math.Abs(near.CurrentHealth-2040f)<1f;}
      Info($"transfer result={transferOk}");
      if(near!=null){float tiny=0;dm.DoDamageToHealth(.045937497f,ref tiny,0);Info($"fractional heroPaid={tiny}");}
      Snap(g,"afterHost");LogGear(g,"final");Capture("final");
     }
     stage=20;battleAt=playing;
    }
   }
  }catch(Exception e){log.LogError(e);Quit();}
 }
}
#endif
