namespace Bloodthirster;

[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class UnitText
{
    static bool Prefix(string __0,ref string __result)
    {
        if(__0==null||!__0.Contains("neutral_bloodthirster",StringComparison.Ordinal))return true;
        bool desc=__0.Contains("desc",StringComparison.Ordinal)||__0.EndsWith("_text",StringComparison.Ordinal)||
                  __0.EndsWith("_content",StringComparison.Ordinal);
        if(__0.Contains(Leap,StringComparison.Ordinal))__result=desc?
            "跃向 45 范围内的指定地面。落地重击对 9 范围内的敌方单位造成 325 点基础伤害。冷却 24 秒。":"裂地跃击";
        else if(__0.Contains(Fire,StringComparison.Ordinal))__result=desc?
            "向 48 范围内的指定位置连续投出三发火球。每发对 6.5 范围内的敌方单位造成 195 点基础伤害。冷却 15 秒。":"地狱火连射";
        else if(__0.Contains(Claws,StringComparison.Ordinal))__result="撕裂巨爪";
        else if(__0.EndsWith("_role",StringComparison.Ordinal))__result="大型恶魔 · 近战";
        else __result=desc?"以巨爪横扫前方敌军，每第三击用尾刃扫击周围敌人。可展翼跃击或连续投掷火球。":"恐虐大魔";
        return false;
    }
}
