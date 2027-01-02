using KingArt.UI.DataBindingItems.InGameHud;
namespace GreatUncleanOne;
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text {
 static bool Prefix(string __0,ref string __result){
  if(__0==null||!__0.Contains(VehicleKey,StringComparison.Ordinal))return true;
  bool desc=__0.Contains("desc")||__0.EndsWith("_content")||__0.EndsWith("_text");
  if(Panel.Explain(__0,out var name,out var text)){__result=desc?text:name;return false;}
  __result=__0.Contains(Sword)?"瘟疫剑":__0.EndsWith("_role")?"纳垢大魔 · 重型近战":desc?
   "持瘟疫剑的巨型恶魔。用腐蚀吐息打击密集部队，近身散播腐疫。阵亡时伤害周围敌军并治疗友军。":NameZh;
  return false;
 }
}
