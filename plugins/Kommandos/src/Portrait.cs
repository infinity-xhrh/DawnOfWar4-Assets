using KingArt.Ui.Public.MVVM;
namespace Kommandos;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="Kommandos_Ork_Portrait",Cutout="Kommandos_Ork_Bust";
 static Sprite face,bust;
 internal static void Clear(){
  foreach(var sprite in new[]{face,bust})if(sprite!=null){
   var tex=sprite.texture;
   U.Destroy(sprite);
   if(tex!=null)U.Destroy(tex);
  }
  face=bust=null;
 }
 static Sprite Make(string name){
  var tex=new Texture2D(2,2){name=name,hideFlags=HideFlags.DontUnloadUnusedAsset};
  if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(Plugin.Folder,name+".png")),true))throw new InvalidDataException(name);
  var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
  sprite.name="Kommandos "+name;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;return sprite;
 }
 internal static bool Load(){
  try{
   if(face==null)face=Make("portrait");
   if(bust==null)bust=Make("bust");
   return face!=null&&bust!=null;
  }catch(Exception e){Msg.LogWarning(e);return false;}
 }
 static bool Prefix(ImageBinding __instance,string __0){
  if(__0!=Card&&__0!=Cutout)return true;
  try{
   if(!Load())return true;
   __instance._value=__0;__instance._imageDirty=false;
   __instance.AssignSprite(__0==Card?face:bust);

   return false;
  }catch(Exception e){Msg.LogWarning(e);return true;}
 }
}

[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture {

 static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){

  if(!Factory.Active||__instance._entityIdentifier!=UnitKey)return;

  try{

   __instance.PortraitData=null;
   __instance.ShowCutOutImage=false;
  }catch(Exception e){Msg.LogWarning(e);}
 }
}





