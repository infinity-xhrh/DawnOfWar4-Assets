using KingArt.UI.DataBindingItems.InGameHud;

namespace PlagueMarines;
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class UnitText
{
    internal const string Title="瘟疫战士";
    static bool Prefix(string __0,ref string __result)
    {
        if(__0==null||!__0.Contains("c30_plaguemarines_",StringComparison.Ordinal))return true;
        if(__0.Contains(Bolter,StringComparison.Ordinal))__result="瘟疫爆弹枪";
        else if(__0.Contains(Launcher,StringComparison.Ordinal))__result="瘟疫导弹发射器";
        else if(__0.Contains(Fist,StringComparison.Ordinal))__result="装甲铁拳";
        else if(__0.EndsWith("_role",StringComparison.Ordinal))__result="重装步兵 · 反载具";
        else if(__0.Contains("desc",StringComparison.Ordinal))
            __result="3 名爆弹枪手，1 名导弹手。缓慢再生，减速近身步兵和导弹命中的载具。阵亡时伤敌并治疗附近友军步兵。";
        else __result=Title;
        return false;
    }
}
