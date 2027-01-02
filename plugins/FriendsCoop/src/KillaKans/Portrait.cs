using KingArt.Ui.Public.MVVM;
namespace KillaKans;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="KillaKans_Walker_Portrait",Cutout="KillaKans_Walker_Bust";
 static bool Prefix(ImageBinding __instance,string __0){
  var name=__0 switch {Card=>"portrait",Cutout=>"bust","KillaKan_Dakka"=>"portrait",_=>null};
  return name==null||UnitStreaming.CardImages.Bind(__instance,__0,name);
 }
}

[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture {

 static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){

  if(!Factory.Active||__instance._entityIdentifier!=UnitKey)return;

  try{
#if DEBUG
   Info($"info portrait old={__instance.CutOutImage} cut={__instance.ShowCutOutImage} art={__instance.ShowArt} animated={__instance.PortraitData!=null}");
#endif
   __instance.PortraitData=null;
   __instance.ShowCutOutImage=false;
  }catch(Exception e){Msg.LogWarning(e);}
 }
}
