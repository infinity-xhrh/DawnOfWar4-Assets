using HarmonyLib;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.UI.DataBindingItems.InGameHud.Upgrades;
using KingArt.BattleLib.Actors;
namespace UnitFoundry;

// Use the HUD's second section for the three commands beyond the first row.
// No substitute hotkeys, per-frame polling for keyboard state or direct casts.
internal static class ExtraRow
{
    internal const string Plasma="upg_adm_knightcastellan_plasmadecimator_supercharged";
    internal const string Missile="upg_adm_knightcastellan_shieldbreakermissile";
    const string Root="upg_"+Panel.Prefix;
    static readonly string[] more={Root+"loot",Plasma,Missile};
    static readonly string[] charges={"0","1","2","3","4"};
    static UpgradeModuleViewModel bound;
    static SingleUpgradeSlotItemViewModel pending;
    static int owner=-1;
    static bool failed;
    internal static void Reset(){pending=null;bound=null;owner=-1;failed=false;}
    // Wait until the native section finishes walking its current children.
    // SetSlot uses the game's own view pool and keeps the original slot actors.
    internal static void Pump()
    {
        var first=pending;
        pending=null;
        if(failed||first==null)return;
        try
        {
            if(first.Identifier==Root+"fist"&&first.IsVisible&&first.IsInitialized)Attach(first);
        }
        catch(Exception ex){failed=true;Plugin.Msg.LogWarning("Mork HUD: "+ex);}
    }
    static void Attach(SingleUpgradeSlotItemViewModel first)
    {
        var page=first._upgradeModule;
        if(page==null||page._mainEntityId!=first.EntityId||page._entityUpgradesActor==null||
           page.SecondaryUpgradeSection==null||page._entityUpgradesActorSecondary!=null)return;
        if(owner==first.EntityId&&bound?.Pointer==page.Pointer)return;
        var actor=page._entityUpgradesActor;
        var slots=new EntityUpgradeSlotActor[more.Length];
        foreach(var slot in actor.UpgradeSlots)
        {
            int i=Array.IndexOf(more,slot.SlottedUpgrade);
            if(i>=0)slots[i]=slot;
        }
        if(slots.Any(s=>s==null))return;
        bound=page;owner=first.EntityId;
        var second=page.SecondaryUpgradeSection;
        second.ClearActiveElements();
        int room=5;
        for(int i=0;i<slots.Length;i++)
        {
            // Native SetSlot returns false when there is room to continue.
            second.SetSlot(owner,actor,false,page.DisplayUpgradeOptionOverView,slots[i],5+i,more[i],null,ref room);
        }
        second.SortElements();
        second.HasUpgrades=true;
        page.HasUpgradesSecondary=true;
        Plugin.Msg.LogInfo($"Mork HUD {owner}: first {page.MainUpgradeSection.UpgradeSlotItems.Count} second {second.UpgradeSlotItems.Count}.");
    }
    [HarmonyPatch(typeof(UpgradeModuleViewModel),"RefreshSelection")]
    static class Release
    {
        static void Prefix(UpgradeModuleViewModel __instance)
        {
            pending=null;
            if(bound?.Pointer!=__instance.Pointer)return;
            bound=null;owner=-1;
            if(__instance._entityUpgradesActorSecondary!=null)return;
            __instance.SecondaryUpgradeSection?.ClearActiveElements();
            __instance.HasUpgradesSecondary=false;
        }
    }
    [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"Update")]
    static class Display
    {
        static void Postfix(SingleUpgradeSlotItemViewModel __instance)
        {
            if(!Forge.Active||failed)return;
            try
            {
                string key=__instance.Identifier;
                switch(key)
                {
                    case Root+"fist":
                        if(owner!=__instance.EntityId||bound==null)pending=__instance;
                        return;
                    case Root+"repair":
                    case Root+"blast":
                        var p=Skills.View(__instance.EntityId);
                        bool repair=key==Root+"repair";
                        int n=repair?p.Crew:(p.HP+Rules.Cost-1)/Rules.Cost;
                        if(!__instance.HasAdditionallyInfoText)__instance.HasAdditionallyInfoText=true;
                        if(__instance.AdditionallyInfoText!=charges[n])__instance.AdditionallyInfoText=charges[n];
                        return;
                }
            }
            catch(Exception e){failed=true;Plugin.Msg.LogWarning("Mork HUD: "+e);}
        }
    }
}
