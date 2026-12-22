using Assets.Code.UI.com.kingart.dow.ui.Party;
using Assets.Code.GameSetup;
using UnityEngine.InputSystem;
using KingArt.Ui.Public.MVVM;
using static Solemnace.Relics;
namespace Solemnace;

// Keep the choice local to the human's scenario setup. The backing scene can
// be reused by multiplayer, so only extend it for the duration of a UI refresh.
[HarmonyPatch(typeof(PlayerSlotViewModel),"RefreshFactionHeroes")]
static class Choices {
 internal static bool Eligible(GameSetupSlot slot) =>slot!=null && slot.IsOccupiedByLocalPlayer&&
  slot.BattleSetup.ChosenFaction==Faction.Necron&&Vault.Local(slot.GameSetupService.CurrentSetup);
 static void Prefix(PlayerSlotViewModel __instance,ref Il2CppSystem.Collections.Generic.List<string> __state){
  try{
   var slot=__instance.AssignedSetupSlot;if(!Eligible(slot)||!Vault.Make())return;
   var scene=slot.GameSetupService.CurrentSetup.Scenario;
   if(!scene.FactionsAvailableHeroes.TryGetValue(Faction.Necron,out var ids)||!ids.Contains(Source)||ids.Contains(Lord))return;
   __state=ids;ids.Add(Lord);
  }catch(Exception e){log.LogWarning(e);}
 }
 static void Finalizer(Il2CppSystem.Collections.Generic.List<string> __state){
  if(__state!=null)__state.Remove(Lord);
 }
}
[HarmonyPatch(typeof(PlayerSlotViewModel),"OnFactionHeroChanged")]
static class Pick {
 static bool Prefix(PlayerSlotViewModel __instance, DropDownImageEntry __0){
  if(__0==null||!Choices.Eligible(__instance.AssignedSetupSlot))return true;
  if(__0.Text!=Lord&&__0.Text!="无尽者塔拉辛"&&__0.TooltipTitle!="无尽者塔拉辛")return true;
  __instance.AssignedSetupSlot.ChangeFactionHero(Lord);return false;
 }
}
[HarmonyPatch(typeof(Updater),nameof(Updater.Update))]
static class Keys {
 internal static GameSetupSlot lobby;
 internal static KingArt.BattleLib.Factions.BattleSlotId? local;
 internal static bool pressed;
 static bool warn;
 static void Postfix(){
  try{
   var k=Keyboard.current;
   if(!Vault.Active){
    if(Time.frameCount%15==0){
     lobby=null;
     if(Vault.hero==null)return;
     var setup=ServiceLocator.GetService<GameSetupService>();
     if(setup!=null&&Vault.Local(setup.CurrentSetup)&&!ServiceLocator.GetService<Game>().IsGameRunning&&Choices.Eligible(setup.LocalSetupSlot))lobby=setup.LocalSetupSlot;
    }
    if(lobby==null)pressed=false;
    else local=lobby.BattleSetup.BattleSlotId;
    if(lobby!=null&&(pressed||k!=null&&k.leftAltKey.isPressed&&k.tKey.wasPressedThisFrame&&Application.isFocused)){
     pressed=false;
     if(Choices.Eligible(lobby))lobby.ChangeFactionHero(Lord);
    }
    return;
   }
   lobby=null;
  }catch(Exception ex){if(!warn){warn=true;log.LogWarning(ex);}}
 }
}
[HarmonyPatch(typeof(Updater),"OnGUI")]
static class Cabinet {
 static bool failed;
 static Texture2D portrait;
 static GUIStyle label,block,face,bustStyle;
 static Font font;
 static Color brass=new(.87f,.71f,.43f,1),ice=new(.85f,.93f,.94f,1),glow=new(.45f,1,.67f,1),sea=new(.09f,.37f,.36f,1);
 static Color ink=new(.024f,.064f,.081f,.94f);
 static void Init(){
  if(label!=null&&portrait!=null&&font!=null)return;
  portrait=new Texture2D(2,2){hideFlags=HideFlags.DontUnloadUnusedAsset};
  ImageConversion.LoadImage(portrait,File.ReadAllBytes(Path.Combine(Art.Folder,"portrait.png")),true);
  font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",20);
  if(font!=null)font.hideFlags=HideFlags.DontUnloadUnusedAsset;
  label=new GUIStyle(){font=font,alignment=TextAnchor.MiddleLeft,wordWrap=false,richText=false};
  block=new GUIStyle();block.normal.background=Texture2D.whiteTexture;
  face=new GUIStyle();face.normal.background=portrait;
  var bust=new Texture2D(2,2){hideFlags=HideFlags.DontUnloadUnusedAsset};
  ImageConversion.LoadImage(bust,File.ReadAllBytes(Path.Combine(Art.Folder,"bust.png")),true);
  bustStyle=new GUIStyle();bustStyle.normal.background=bust;
  Info("Commander selection ready.");
 }
 static void Postfix(){
  var lobby=Keys.lobby;
  if(failed||lobby==null&&(!online||!Vault.Active))return;
  var original=GUI.color;
  try{
   Init();
   float scale=Math.Clamp(Screen.height/1080f,.78f,1.7f);
   float x=18*scale,y=Screen.height-196*scale;
   Rect R(float u,float v,float w,float h)=>new(x+u*scale,y+v*scale,w*scale,h*scale);
   void Fill(Rect r,Color c){GUI.color=c;GUI.Label(r,"",block);}
   void TextAt(int u,int v,string s,int size,Color color,int width=246){
    GUI.color=Color.white;label.normal.textColor=color;label.fontSize=Mathf.RoundToInt(size*scale);
    GUI.Label(R(u,v,width,size+10),s,label);
   }
   bool Click(Rect r){
    var e=Event.current;
    if(e.type!=EventType.MouseDown||e.button!=0||!r.Contains(e.mousePosition))return false;
    e.Use();return true;
   }
   bool setup=lobby!=null;
   var card=CardPicture.selected;
   if(!setup&&owner>=0&&card!=null&&card.ShowInfoCard&&card._entityIdentifier==Lord&&card._mainSelectionEntityId==owner&&Screen.width*9==Screen.height*16){
    float f=Screen.height/1080f;
    GUI.color=Color.white;GUI.Label(new Rect(Screen.width-136*f,Screen.height-392*f,112*f,136*f),"",bustStyle);
   }
   if(!setup)return;
   const int height=66;
   var panel=R(0,0,275,height);Fill(panel,ink);Fill(R(0,0,3,height),brass);Fill(R(3,0,272,1),sea);
   var im=R(10,7,52,52);GUI.color=Color.white;GUI.Label(im,"",face);
   TextAt(70,5,"无尽者塔拉辛",18,brass);
   bool selected=lobby.BattleSetup.ChosenHeroIdentifiers.Contains(Lord);
   TextAt(70,32,selected?"已选为指挥官":"点击选择   ·   Alt + T",14,selected?glow:ice);
   if(!selected&&Click(panel))Keys.pressed=true;
  }catch(Exception e){failed=true;log.LogError(e);}
  finally{GUI.color=original;}
 }
}
