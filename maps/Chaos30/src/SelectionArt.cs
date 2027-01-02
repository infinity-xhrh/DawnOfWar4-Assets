using System;
using HarmonyLib;
using KingArt.Data;
using Panel=KingArt.UI.DataBindingItems.InGameHud.InfoCard.InfoCardViewModel;
namespace ChaosGuard;

// The command panel normally prefers a native, animated portrait. Its model
// belongs to the movement source, even when the unit's own full card is set.
// Resolve the squad at each binding, never by local faction, unit slot or name.
internal static class SelectionArt {
    private static int warnings;
    private static bool Registered(string? id){
        if(string.IsNullOrEmpty(id)||!Readiness.Armed)return false;
        foreach(var row in BattleBook.Balance)if(row.Unit==id)return true;
        return false;
    }
    private static string Cutout(string id){
        if(UnitData.DataByName.TryGetValue(id,out var unit)&&unit!=null){
            foreach(var item in unit.UnitySystemData._list){
                var ui=item?.TryCast<UIEntityData>();
                if(ui==null)continue;
                var key=ui.CutOutImageIdentifier;
                if(!string.IsNullOrEmpty(key)&&
                    (key.StartsWith("NRV_full_",StringComparison.Ordinal)||
                     key.StartsWith("SkavenUnits_",StringComparison.Ordinal)||
                     key.StartsWith("KU_",StringComparison.Ordinal)||
                     key=="GUO_C30_Full"||key=="PlagueMarines_C30_Bust"||key=="Bloodthirster_Khorne_Bust"))return key;
            }
        }
        return "";
    }
    private static bool Set(Panel panel){
        if(!Readiness.Armed)return false;
        try{
            string id=panel._entityIdentifier;
            if(!Registered(id)){SelectionPicture.Notify(panel,"");return false;}
            SelectionPicture.Notify(panel,id);
            // Only the original 3D preview is replaced. The native name, health,
            // orders, ranks, description and selection all keep their own bindings.
            if(panel.PortraitData!=null)panel.PortraitData=null;
            string key=Cutout(id);
            if(panel.CutOutImage!=key)panel.CutOutImage=key;
            bool show=key.Length!=0;
            if(panel.ShowCutOutImage!=show)panel.ShowCutOutImage=show;
            if(!show&&warnings++<3)DraftPlugin.Warn("C30 portrait key unavailable "+id);
            return true;
        }catch(Exception e){
            if(warnings++<3)DraftPlugin.Warn("C30 portrait selection: "+e.Message);
            return false;
        }
    }
    private static bool BeforePortrait(Panel __instance)=>!Set(__instance);
    // Some unit modules clear the cutout at the end of selection. Finish last.
    private static void AfterSelection(Panel __instance)=>Set(__instance);
    // Only the selected card uses a short brief. Native tooltips and the
    // registered descriptions continue to provide the full weapon details.
    internal static string Brief(string id){
        string detail=id switch{
            "unit_skv_pusbags_default"=>"轻装鼠群，近身缠斗",
            "unit_skv_clanrat_spears_default"=>"长矛拦截，掩护后排",
            "unit_skv_warlord_default"=>"剑盾近战，牵制前排",
            "unit_skv_rat_ogres_default"=>"利爪突击，撕开阵线",
            "unit_skv_ratling_guns_default"=>"两挺转管枪，射程 51",
            "unit_skv_stormfiend_ratling_default"=>"穿甲机炮，射程 47",
            "unit_skv_stormfiend_warpfire_default"=>"扇形喷火，射程 21",
            "unit_skv_skreech_default"=>"左路首领，长戟破甲",
            "unit_nrv_nurglings"=>"结群撕咬，拖住步兵",
            "unit_nrv_plaguebearers"=>"瘟疫剑近战，缓慢推进",
            "unit_nrv_beast"=>"触须扑击，近战穿甲 4",
            "unit_nrv_grinder"=>"腐蚀炮，射程 54",
            "unit_nrv_chosen"=>"斧盾重甲，正面推进",
            "unit_c30_plaguemarines_default"=>"爆弹枪与发射器齐射",
            "unit_c30_greatuncleanone_default"=>"瘟疫剑，近战穿甲 10",
            "unit_nrv_kugath"=>"中路首领，投掷射程 65",
            "unit_neutral_bloodletters_default"=>"狱火魔剑，近战穿甲 6",
            "unit_neutral_khorne_chosen_default"=>"重甲步兵，战斧穿甲 5",
            "unit_neutral_bloodthirster_default"=>"大魔强攻，近战穿甲 9",
            "unit_neutral_skarbrand_default"=>"右路首领，双斧穿甲 9",
            _=>""
        };
        if(detail.Length>0)foreach(var row in BattleBook.Balance)if(row.Unit==id){
            string health=row.Goal>0?$"终局生命 {row.Goal}":$"全队基础生命 {row.Health*row.Members}";
            return detail+"\n"+health;
        }
        return "";
    }
    internal static void Install(Harmony h){
        h.Patch(AccessTools.Method(typeof(Panel),"RefreshPortraitData"),
            prefix:new HarmonyMethod(typeof(SelectionArt),nameof(BeforePortrait)){priority=Priority.First+50});
        h.Patch(AccessTools.Method(typeof(Panel),"RefreshSelection"),
            postfix:new HarmonyMethod(typeof(SelectionArt),nameof(AfterSelection)){priority=Priority.Last-100});
        SelectionPicture.Install(h);
    }
}
