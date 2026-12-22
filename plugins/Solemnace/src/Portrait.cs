using KingArt.Ui.Public.MVVM;
namespace Solemnace;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="Solemnace_Trazyn_Portrait",Cutout="Solemnace_Trazyn_Bust";
 static Sprite face,bust;
 static UIEntityData ui;
 static string normal,square,cut;
 internal static void Remember(UIEntityData item){
  ui=item;normal=ui.CardIdentifier;square=ui.CardSquareIdentifier;cut=ui.CutOutImageIdentifier;
 }
 internal static void Bind(){
  if(ui==null||!Load())return;
  ui.CardIdentifier=ui.CardSquareIdentifier=Card;ui.CutOutImageIdentifier=Cutout;
 }
 internal static void Restore(){
  CardPicture.selected=null;
  if(ui==null)return;
  ui.CardIdentifier=normal;ui.CardSquareIdentifier=square;ui.CutOutImageIdentifier=cut;
 }
 static Sprite Make(string name){
  var tex=new Texture2D(2,2){name=name,hideFlags=HideFlags.DontUnloadUnusedAsset};
  if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(Art.Folder,name+".png")),true))throw new InvalidDataException(name);
  var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
  sprite.name="Solemnace "+name;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;return sprite;
 }
 internal static bool Load(){
  try{
   if(face==null)face=Make("portrait");
   if(bust==null)bust=Make("bust");
   return face!=null&&bust!=null;
  }catch(Exception e){log.LogWarning(e);return false;}
 }
 static bool Prefix(ImageBinding __instance,string __0){
  if(__0!=Card&&__0!=Cutout)return true;
  try{
   if(!Load())return true;
   __instance._value=__0;__instance._imageDirty=false;
   __instance.AssignSprite(__0==Card?face:bust);
#if DEBUG
   Info("Portrait "+__0);
#endif
   return false;
  }catch(Exception e){log.LogWarning(e);return true;}
 }
}

[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture {
 internal static KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel selected;
 static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){
  selected=null;
  if(!Vault.Active||__instance._entityIdentifier!=Lord)return;
  selected=__instance;
  try{
#if DEBUG
   Info($"info portrait old={__instance.CutOutImage} cut={__instance.ShowCutOutImage} art={__instance.ShowArt} animated={__instance.PortraitData!=null}");
#endif
   __instance.PortraitData=null;
   __instance.ShowCutOutImage=false;
  }catch(Exception e){log.LogWarning(e);}
 }
}
