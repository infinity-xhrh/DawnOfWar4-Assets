using KingArt.Ui.Public.MVVM;
namespace Kommandos;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Card="Kommandos_Ork_Portrait",Cutout="Kommandos_Ork_Bust";
 internal static void Clear()=>UnitStreaming.CardImages.Clear();
 static bool Prefix(ImageBinding __instance,string __0){
  var name=__0 switch {Card=>"portrait",Cutout=>"bust",_=>null};
  return name==null||UnitStreaming.CardImages.Bind(__instance,__0,name);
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
