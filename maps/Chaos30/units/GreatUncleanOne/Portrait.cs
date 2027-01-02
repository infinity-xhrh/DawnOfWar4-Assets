using KingArt.Ui.Public.MVVM;

namespace GreatUncleanOne;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="GUO_C30_Card",Cutout="GUO_C30_Full",Breath="GUO_C30_Breath",Rot="GUO_C30_Rot",Burst="GUO_C30_Burst";
 static readonly Dictionary<string,(Texture2D texture,Sprite sprite)> art=new();
 internal static void Free(){
  foreach(var pair in art.Values){
   if(pair.sprite!=null)U.Destroy(pair.sprite);
   if(pair.texture!=null)U.Destroy(pair.texture);
  }
  art.Clear();
 }
 static Sprite ImageFor(string name){
  if(art.TryGetValue(name,out var prev)&&prev.sprite!=null&&prev.texture!=null)return prev.sprite;
  var tex=new Texture2D(2,2){name="Great Unclean One "+name,hideFlags=HideFlags.DontUnloadUnusedAsset};
  try{
   if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(Folder,name+".png")),true))throw new InvalidDataException(name);
   var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
   sprite.name=tex.name;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;
   art[name]=(tex,sprite);
   return sprite;
  }catch{U.Destroy(tex);throw;}
 }
 static bool Prefix(ImageBinding __instance,string __0){
  if(!Factory.Active||__0==null||!__0.StartsWith("GUO_C30_",StringComparison.Ordinal))return true;
  string name=__0 switch {Card=>"portrait",Cutout=>"bust",Breath=>"bile",Rot=>"rot",Burst=>"burst",_=>null};
  if(name==null)return true;
  try{
   var sprite=ImageFor(name);
   __instance._value=__0;__instance._imageDirty=false;__instance.AssignSprite(sprite);return false;
  }catch(Exception e){Msg.LogWarning(e);return true;}
 }
}

[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture {
 static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){
  if(!Factory.Active||__instance._entityIdentifier!=UnitKey)return;
  __instance.PortraitData=null;
  __instance.ShowCutOutImage=true;
 }
}
