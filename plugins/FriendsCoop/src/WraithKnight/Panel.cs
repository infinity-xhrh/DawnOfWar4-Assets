using KingArt.Input;

using KingArt.Input.InputModes;
using KingArt.Selection;
using UnityEngine.InputSystem;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.UI.DataBindingItems.InGameHud.Upgrades;
using KingArt.UI.ViewModels;
using Slot=KingArt.UI.DataBindingItems.InGameHud.SingleUpgradeSlotItemViewModel;
using Grid=Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.InGameHud.UnitActionGridModuleViewModel;
namespace WraithKnight;

// Only the command preselection and the world reticle are custom.
// The game owns the skill row, button widgets, bindings and tooltips.
static class Panel{
 static readonly string[] icons={Portrait.SkillQ,Portrait.SkillW,Portrait.SkillE,Portrait.Gate,Portrait.Guide};
 static readonly string[] titles={"跃击","聚焦光束","扭曲裂隙","遁入网道","幽冥引路"};
 static readonly string[] detail={
  "跃向目标区域，落地后沿前进方向滑行。若前方有敌人，左右炮依次追射。",
  "蓄力后向指定方向照射双束幽冥能量，持续伤害直线上的敌人。",
  "向指定位置发射裂隙弹。展开的裂隙将步兵拉向中心并减速载具。",
  "撤离战场并保留生命与技能冷却。按 Alt + J 后左键指定返场地点，右键取消。开门约 4.75 秒后抵达。",
  "行走和跃击留下宽 20 的灵能轨迹，持续 6 秒。自己和友军在轨迹上移速提高 25%，移动中受到的远程伤害降低 30%。离开后保留 3 秒，重复经过只刷新时间。"};
 static readonly int[] times={45,60,40};
 static readonly Slot[] buttons=new Slot[5];
 static readonly BaseInteractableViewModel[] prior=new BaseInteractableViewModel[5];
 static UpgradeSlotSection section;
 static bool altLast;
 static int recall=-1,recallSide=-1;
 internal static bool ReturnPoint(out Vector3 p){p=ground;return hold==5&&valid;}
 static string Title(int i)=>titles[i];
 static string Text(int i)=>detail[i];
 static int selected=-1,hold,owner=-1,changing=-1,lastTick=-1,armedAt,staleFrames;
 static string lastBlock="";
 static void Block(string reason){
  if(lastBlock!=reason){lastBlock=reason;Info("WK skill bar waiting: "+reason);}
 }
 internal static void Nudge(){lastTick=-1;}
 static Vector3 ground;
 static bool valid,failed,consumeLeft;
 static readonly HashSet<int> close=new();
 internal static bool Selected(int id)=>id==selected;
 internal static int Aim(int id,out Vector3 p){p=ground;return id==selected&&valid&&hold<=3?hold:0;}
 internal static void Stance(Game g,int id){
  bool melee=!close.Remove(id);if(melee)close.Add(id);
  g.ChangeCombatStyle(melee?CombatStyle.Melee:CombatStyle.Ranged);
 }
 static void Cancel(){recall=-1;hold=0;valid=false;lastTick=-1;}
 internal static void Reset(){
  Detach();altLast=false;selected=-1;changing=-1;staleFrames=0;lastBlock="";failed=consumeLeft=false;close.Clear();Cancel();
 }
 internal static bool Owns(IntPtr ptr){
  if(ptr==IntPtr.Zero||section==null)return false;
  foreach(var slot in buttons)if(slot?.Pointer==ptr)return true;
  return false;
 }
 internal static int Index(Slot slot){
  if(slot==null)return -1;
  for(int j=0;j<5;j++)if(buttons[j]?.Pointer==slot.Pointer)return j;
  return -1;
 }
 internal static void Detach(){
  Cancel();var sec=section;section=null;owner=-1;changing=-1;staleFrames=0;
  if(sec==null)return;
  for(int i=4;i>=0;i--){
   var slot=buttons[i];if(slot==null)continue;
   try{
    if(i!=4)slot.UnregisterInputAction();
    if(slot.IsHovered)sec._tooltip.HideToolTip(false);
    var list=sec.UpgradeSlotItems;
    if(list!=null&&list.Count>i&&list[i]?.Pointer==slot.Pointer){
     if(prior[i]!=null&&prior[i].Pointer!=IntPtr.Zero)list[i]=prior[i];else list.RemoveAt(i);
    }
   }catch(Exception e){Msg.LogWarning("Slot cleanup "+e.Message);}
   buttons[i]=null;prior[i]=null;
  }
 }
 internal static void Release(UpgradeSlotSection sec){if(section!=null&&sec.Pointer==section.Pointer)Detach();}

 internal static void UpdateBar(Grid grid){
  if(!Factory.Active||failed||grid==null)return;
  try{
   int id=grid._mainSelectionEntityId;
   var module=grid.UpgradeModule;var sec=module?.MainUpgradeSection;

   if(section!=null&&(sec?.Pointer!=section.Pointer||owner!=id||selected!=id))Detach();
   Skills.Status.TryGetValue(id,out var s);
   if(id<0||id!=selected||sec==null||s==null){
    if(selected>=0&&selected!=id)Block($"gridId={id} selected={selected} secNull={sec==null}");
    return;
   }
   var list=sec.UpgradeSlotItems;
   if(list==null){Block($"listNull id={id}");return;}
   const int first=0,limit=5;
   if(section!=null&&(list.Count<limit||list[first]?.Pointer!=buttons[first]?.Pointer))Detach();
   if(section==null){
    if(changing!=id){changing=id;staleFrames=0;return;}

    if(sec._setEntity>0&&sec._setEntity!=id){
     if(module._mainEntityId!=id||++staleFrames<4){Block($"staleSetEntity={sec._setEntity} module={module._mainEntityId} id={id} f={staleFrames}");return;}
     Info($"WK overriding stale UpgradeSlotSection._setEntity={sec._setEntity} for selected {id}");
    }else staleFrames=0;
    for(int j=first;j<limit&&j<list.Count;j++){
     var other=list[j]?.TryCast<UpgradeSlotItemViewModel>();
     if(other!=null&&other.EntityId==id&&other.IsVisible&&!other.IsEmpty&&!string.IsNullOrEmpty(other.Identifier)){Block($"slot[{j}] occupied by {other.Identifier}");return;}
     if(other==null&&list[j]!=null&&list[j].IsVisible&&list[j].GetIl2CppType().Name!="EmptyInteractableViewModel"){Block($"slot[{j}] type={list[j].GetIl2CppType().Name}");return;}
     if(other!=null&&other.EntityId!=id&&!other.IsEmpty&&!string.IsNullOrEmpty(other.Identifier))
      Info($"WK replacing stale slot[{j}] {other.Identifier} (entity={other.EntityId}, selected={id}, vis={other.IsVisible})");
    }
    section=sec;owner=id;lastBlock="";staleFrames=0;
    for(int j=first;j<limit;j++){
     var item=buttons[j]=new Slot(module,sec._tooltip,false,false);
     var action=j==4?"":UpgradeSlotSection.GetOrderSlotInput(j);
     item._EntityId_k__BackingField=id;
     item._Identifier_k__BackingField=icons[j];
     item._InputLayer_k__BackingField=sec._inputLayer;
     item._InputAction_k__BackingField=action;
     item._EntityUpgradesActor_k__BackingField=module._entityUpgradesActor;
     item._IsInitialized_k__BackingField=true;
     if(j!=4)item._ControlsInfo_k__BackingField=new ControlsInfoViewModel(action);
     item.IsVisible=true;item.IsEmpty=false;item.IsBlocking=false;
     item.IsAbility=true;item.AbilityIdentifier=icons[j];
     item.Icon=icons[j];item.ImageIcon=icons[j];item.AbilityIcon=icons[j];
     item.IsPassive=j==4;item.IsInteractable=j!=4;item.HasAvailableOptions=false;
     item.ToolTipTitle=item._tooltipTitle=Title(j);
     item.ToolTipContent=item._tooltipDescription=Text(j);
     item._hasTooltip=true;
     if(j<list.Count){prior[j]=list[j];list[j]=item;}else list.Add(item);
     if(j!=4)item.RegisterInputAction();

    }
    sec.HasUpgrades=true;module.HasAnyUpgrades=true;
    Info("WK native skill row ready");
   }
   if(!sec.HasUpgrades)sec.HasUpgrades=true;
   if(!module.HasAnyUpgrades)module.HasAnyUpgrades=true;
   for(int j=0;j<5;j++)if(buttons[j]!=null&&!buttons[j].IsVisible)buttons[j].IsVisible=true;
   if(lastTick==s.Tick)return;
   bool canLeave=s.Mode==0&&!Webway.Busy(owner);
   buttons[3].IsInteractable=canLeave;buttons[3].IsUnavailable=!canLeave;
   lastTick=s.Tick;
   for(int j=0;j<3;j++){
    var slot=buttons[j];int ticks=s.Remain(j+1);
    bool locked=ticks>0||s.Mode!=0;
    slot.IsUnavailable=locked;slot.IsInteractable=!locked;
    slot.IsSelected=hold==j+1;slot.IsPending=hold==j+1;
    slot.IsActive=s.Mode==j+1;
    slot.Progress=ticks/(16f*times[j]);slot.HasProgress=ticks>0;
    slot.HasCooldown=ticks>0;slot.Timer=ticks>0?((ticks+15)/16).ToString():"";
    slot.HasTimer=ticks>0;
   }
  }catch(Exception ex){failed=true;Msg.LogError("WK slot attach "+ex);Detach();}
 }
 internal static void Hover(int j,bool over){
  if(section==null)return;
  if(!over){section._tooltip.HideToolTip(false);return;}
  section._tooltip.ShowToolTip(Title(j),Text(j)+(j<3?"\n左键指定位置，右键取消。":""),null,0f,0f,
    j==4?"被动 · 不叠加":j==3?"网道 · 撤离":"冷却 "+times[j]+" 秒",icons[j],null,null,null,false,null,null);
 }
 static void Return(){
  if(hold==5){Cancel();return;}
  var g=ServiceLocator.GetService<Game>();
  if(g==null||!Factory.Active||!g.IsBattleRunning)return;
  var side=(int)g.LocalPlayerBattleSlotId;
  int id=Webway.First(side);if(id<0)return;
  Cancel();recall=id;recallSide=side;hold=5;armedAt=Time.frameCount;lastTick=-1;
  Info($"WEBWAY aim {id}");
 }
 internal static void Arm(int j){
  if(j==4)return;
  if(j==3){
   if(owner<0||owner!=selected)return;
   var keys=Keyboard.current;
   if(keys!=null&&(keys.leftAltKey.isPressed||keys.rightAltKey.isPressed))return;
   if(Skills.Status.TryGetValue(owner,out var wk)&&wk.Mode==0&&!Webway.Busy(owner)){
    Cancel();Info($"WK board request {owner} frame={Time.frameCount}");Webway.Order(owner,wk.Side,false,default);
   }
   return;
  }
  if(j<0||owner!=selected||!Skills.Status.TryGetValue(selected,out var s)||s.Mode!=0||s.Remain(j+1)!=0)return;
  if(hold==j+1){Cancel();return;}
  hold=j+1;lastTick=-1;armedAt=Time.frameCount;valid=false;

 }
 static bool Pick(){
  var ps=ServiceLocator.GetService<IPickingSystem>();
  return ps!=null&&ps.TryGetPickedWorldPosition(out ground);
 }
 static void Commit(Vector3 point){
  if(hold==5){Webway.Order(recall,recallSide,true,point);Cancel();return;}
  if(hold!=0&&owner==selected&&Skills.Status.TryGetValue(selected,out var s)&&s.Mode==0&&s.Remain(hold)==0)
   Skills.Queue(selected,s.Side,hold,point);
  Cancel();
 }
 internal static bool Left(bool down,bool handled){
  if(!down&&consumeLeft){consumeLeft=false;return true;}
  if(hold==0||!down||handled||Time.frameCount==armedAt)return false;

  if(UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject()==true)return false;
  consumeLeft=true;
  if(Pick())Commit(ground);
  return true;
 }
 internal static bool Right(bool down){
  if(hold==0)return false;
  if(down)Cancel();
  return true;
 }
 static bool rLast;
 internal static void Tick(){
  if(!Factory.Active)return;
  var g=ServiceLocator.GetService<Game>();var sel=ServiceLocator.GetService<ISelectionManager>();
  int id=-1;
  if(sel!=null&&g!=null&&g.IsBattleRunning){
   foreach(var kv in Skills.Status)
    if(kv.Value.Side==(int)g.LocalPlayerBattleSlotId&&sel.IsSelected(kv.Key)&&(id<0||kv.Key<id))id=kv.Key;
  }
  if(id!=selected){Cancel();selected=id;changing=-1;staleFrames=0;lastBlock="";rLast=false;if(id<0)Detach();}
  var keys=Keyboard.current;
  bool combo=Application.isFocused&&keys!=null&&(keys.leftAltKey.isPressed||keys.rightAltKey.isPressed)&&keys.jKey.isPressed;
  if(combo&&!altLast&&g!=null&&g.IsBattleRunning)Return();
  altLast=combo;
  if(id<0&&hold!=5)return;

  var kb=Keyboard.current;
  if(!Application.isFocused){Cancel();consumeLeft=false;return;}
  if(kb!=null){
   if(kb.escapeKey.isPressed){Cancel();return;}
   bool r=(kb.leftAltKey.isPressed||kb.rightAltKey.isPressed)&&kb.rKey.isPressed;
   if(id>=0&&r&&!rLast&&hold==0&&sel.CurrentlySelectedEntities.Count==1)Stance(g,id);rLast=r;
  }
  if(hold!=0)valid=Pick();
 }

}

[HarmonyPatch(typeof(Grid),"Update")]
static class BindRow{
 static void Postfix(Grid __instance)=>Panel.UpdateBar(__instance);
}
[HarmonyPatch(typeof(UpgradeSlotSection),"ClearActiveElements")]
static class UnbindRow{
 static void Prefix(UpgradeSlotSection __instance)=>Panel.Release(__instance);
}
[HarmonyPatch(typeof(UpgradeModuleViewModel),"OnMainUpgradeSlotUpdated")]
static class NudgeUpgradeModule{
 static void Postfix()=>Panel.Nudge();
}
[HarmonyPatch(typeof(UpgradeSlotSection),"RefreshSlots")]
static class NudgeUpgradeSection{
 static void Postfix()=>Panel.Nudge();
}
[HarmonyPatch(typeof(Slot),"Execute")]
static class RunAbility{
 static bool Prefix(Slot __instance){
  int i=Panel.Index(__instance);if(i<0)return true;
  Panel.Arm(i);return false;
 }
}
[HarmonyPatch(typeof(Slot),"AlternativeExecute")]
static class AltClick{
 static bool Prefix(Slot __instance){if(Panel.Index(__instance)<0)return true;Panel.Right(true);return false;}
}
[HarmonyPatch(typeof(Slot),"OnHovered")]
static class HoverAbility{
 static bool Prefix(Slot __instance,bool __0){
  int i=Panel.Index(__instance);if(i<0)return true;
  try{__instance._isHovered=__0;Panel.Hover(i,__0);}catch(Exception ex){Msg.LogWarning("WK tooltip "+ex.Message);}
  return false;
 }
}
[HarmonyPatch(typeof(Slot),"Update")]
static class RefreshSkill{static bool Prefix(Slot __instance)=>Panel.Index(__instance)<0;}
[HarmonyPatch(typeof(Slot),"HandleState")]
static class RefreshAbility{static bool Prefix(Slot __instance)=>Panel.Index(__instance)<0;}
[HarmonyPatch(typeof(Slot),"HandleHotkeyPressed")]
static class HotAbility{
 internal static bool Prefix(Slot __instance,bool __0,bool __1,ref bool __result){
  int i=Panel.Index(__instance);if(i<0)return true;
  if(__0&&!__1)Panel.Arm(i);__result=!__1;return false;
 }
}
[HarmonyPatch(typeof(Slot),"OnHotKeyPressed")]
static class ShortcutAbility{
 static bool Prefix(Slot __instance,bool __0,bool __1,ref bool __result)=>HotAbility.Prefix(__instance,__0,__1,ref __result);
}
[HarmonyPatch(typeof(UnitSelectionInputMode),"LeftMouseButton")]
static class WorldClick{
 static bool Prefix(bool __0,bool __1,ref bool __result){
  if(!Panel.Left(__0,__1))return true;__result=true;return false;
 }
}
[HarmonyPatch(typeof(UnitMovementInputMode),"RightMouseButton")]
static class WorldCancel{
 static bool Prefix(bool __0,ref bool __result){
  if(!Panel.Right(__0))return true;__result=true;return false;
 }
}


// Reuse the standard hover state when a pooled widget requests a weapon hover
// property on the five single-cell slots. Do not change stock upgrade items.
[HarmonyPatch(typeof(KingArt.Ui.Public.MVVM.AbstractBinding),"GetPropertyCached")]
static class SingleSlotHover {
 static void Prefix(Il2CppSystem.Object __0,ref string __1){
  if(__1=="IsWeaponHovered"&&__0!=null&&Panel.Owns(__0.Pointer))__1="IsHovered";
 }
}
