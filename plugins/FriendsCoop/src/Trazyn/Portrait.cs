using KingArt.Ui.Public.MVVM;
namespace Solemnace;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="Solemnace_Trazyn_Portrait",Cutout="Solemnace_Trazyn_Bust";
 static UIEntityData ui;
 static string normal,square,cut;
 internal static void Remember(UIEntityData item){
  ui=item;normal=ui.CardIdentifier;square=ui.CardSquareIdentifier;cut=ui.CutOutImageIdentifier;
 }
 internal static void Bind(){
  if(ui==null||UnitStreaming.CardImages.Get("portrait")==null||UnitStreaming.CardImages.Get("bust")==null)return;
  ui.CardIdentifier=ui.CardSquareIdentifier=Card;ui.CutOutImageIdentifier=Cutout;
 }
 internal static void Restore(){
  CardPicture.selected=null;
  if(ui==null)return;
  ui.CardIdentifier=normal;ui.CardSquareIdentifier=square;ui.CutOutImageIdentifier=cut;
 }
 static bool Prefix(ImageBinding __instance,string __0){
  var name=__0 switch {Card=>"portrait",Cutout=>"bust",_=>null};
  return name==null||UnitStreaming.CardImages.Bind(__instance,__0,name);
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
