using KingArt.UI.DataBindingItems.InGameHud;

namespace Kommandos;
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class UnitText
{
    internal const string Title="特战小子";
    static bool Prefix(string __0,ref string __result)
    {
        if(__0==null||!__0.Contains("ork_kommando_",StringComparison.Ordinal))return true;
        foreach(var tier in Expansions.Tiers)
        {
            if(!__0.Contains(tier.Key,StringComparison.Ordinal))continue;
            __result=__0.Contains("desc",StringComparison.Ordinal)||__0.EndsWith("_text",StringComparison.Ordinal)||
                __0.EndsWith("_content",StringComparison.Ordinal)?
                $"小队达到 {tier.Level} 级可购买。为本队增加 1 名特战小子。两次扩编后满编 3 人。":tier.Title;
            return false;
        }
        if(__0.Contains(Shotgun,StringComparison.Ordinal))__result="特制双管霰弹枪";
        else if(__0.Contains(Blade,StringComparison.Ordinal))__result="枪下锯刃";
        else if(__0.EndsWith("_role",StringComparison.Ordinal))__result="隐蔽突击步兵";
        else if(__0.Contains("desc",StringComparison.Ordinal))
            __result="初始 1 人，3 级和 6 级各可扩编 1 人。隐蔽接敌，停稳后用双管霰弹枪扫射，近战使用锯刃。";
        else __result=Title;
        return false;
    }
}
[HarmonyPatch(typeof(ProductionModuleViewModel),nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class Menu
{
    static void Postfix(ProductionModuleViewModel __instance)
    {
        if(!Factory.Active||__instance._selectedStructureData?.Identifier!=Yard)return;
        var list=__instance.ProductionUnits;
        for(int i=0;i<list.Count;i++)
        {
            var item=list[i].TryCast<ProductionUnitsViewModel>();
            if(item!=null && (item.Identifier==UnitKey||item.ProductionOptionActor?.Identifier==UnitKey))
                item.Title=item.ToolTipTitle=item._tooltipTitle=UnitText.Title;
        }
    }
}
