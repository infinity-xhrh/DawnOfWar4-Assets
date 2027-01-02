using KingArt.Ui.Public.MVVM;
using HarmonyLib;
namespace UnitFoundry;

[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait {
 internal const string Ability="Wazmakka_Ability_";
 internal const string Card="UnitFoundry_Wazmakka_Portrait",Cutout="UnitFoundry_Wazmakka_Bust";
 static bool Prefix(ImageBinding __instance,string __0){
  var name=__0 switch {Card=>"portrait",Cutout=>"bust",_=>null};
  if(name==null&&__0!=null&&__0.StartsWith(Ability,StringComparison.Ordinal))
   name=__0.Substring(Ability.Length);
  return name==null||UnitStreaming.CardImages.Bind(__instance,__0,name);
 }
}

[HarmonyPatch(typeof(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel),"RefreshSelection")]
static class CardPicture {

 static void Postfix(KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel __instance){

  if(!Forge.Active||__instance._entityIdentifier!=Forge.M)return;

  try{

   __instance.PortraitData=null;
   __instance.ShowCutOutImage=false;
  }catch(Exception e){Plugin.Msg.LogWarning(e);}
 }
}
