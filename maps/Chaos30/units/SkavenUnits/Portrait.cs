using KingArt.Ui.Public.MVVM;
using CardView=KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel;
namespace SkavenUnits;

// Both card and selected-unit portrait are generated from the same 3D actor.
// Bindings displayed during preload are revisited only if they still name this card.
[HarmonyPatch(typeof(ImageBinding),"OnPropertyChanged")]
static class Portrait
{
    static readonly List<(ImageBinding ui,Definition d)> pending=new();
    internal static void Clear()=>pending.Clear();
    internal static void Refresh(Definition d)
    {
        for(int i=pending.Count-1;i>=0;i--){
            var p=pending[i];
            if(p.d!=d)continue;
            pending.RemoveAt(i);
            try{if(p.ui!=null&&p.ui._value==d.Face)p.ui.AssignSprite(Garage.For(d).Icon);}
            catch(Exception e){Msg.LogDebug(e.Message);}
        }
    }
    static bool Prefix(ImageBinding __instance,string __0){
        if(!Factory.Active||__0==null||!__0.StartsWith("SkavenUnits_",StringComparison.Ordinal))return true;
        foreach(var d in Roster.All)if(__0==d.Face){
            try{
                var g=Garage.For(d);
                __instance._value=__0;__instance._imageDirty=false;
                if(g.Icon!=null)__instance.AssignSprite(g.Icon);
                else{
                    __instance.AssignSprite(null);
                    if(!g.Failed&&pending.Count<128&&!pending.Any(p=>p.ui.Pointer==__instance.Pointer&&p.d==d))
                        pending.Add((__instance,d));
                }
                return false;
            }catch(Exception e){Msg.LogDebug(e.Message);}
        }
        return true;
    }
}
[HarmonyPatch(typeof(CardView),"RefreshPortraitData")]
static class CardPicture
{
    static bool Prefix(CardView __instance){
        if(!Factory.Active)return true;
        var d=Roster.ByUnit(__instance._entityIdentifier);
        if(d==null)return true;
        __instance.PortraitData=null;__instance.CutOutImage=d.Face;__instance.ShowCutOutImage=true;return false;
    }
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class UnitText
{
    static bool Prefix(string __0,ref string __result){
        if(__0==null||!__0.Contains("_skv_",StringComparison.Ordinal))return true;
        foreach(var d in Roster.All){
            if(__0.Contains(d.Close,StringComparison.Ordinal)){__result=d.Hand;return false;}
            if(d.Shoots&&__0.Contains(d.Far,StringComparison.Ordinal)){__result=d.Gun;return false;}
            if(!__0.Contains(d.Unit,StringComparison.Ordinal)&&!__0.Contains(d.Model,StringComparison.Ordinal))continue;
            __result=__0.Contains("desc",StringComparison.Ordinal)||__0.EndsWith("_text",StringComparison.Ordinal)?
                d.Description+$" 总生命 {d.Total}，护甲 {d.Armor}，人口 {d.Pop}。"+(d.Shoots?$"射程 {d.Range}。":""):
                __0.EndsWith("_role",StringComparison.Ordinal)?d.Role:d.Title;
            return false;
        }
        return true;
    }
}
