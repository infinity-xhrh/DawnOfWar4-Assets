using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud.InfoCard;
using KingArt.UI.DynamicElements.HealthBars;

namespace Kommandos;

// The game's Single slots remember purchases per squad and run their own
// veterancy, payment, timing and reinforcement logic on the simulation clock.
internal static class Expansions
{
    internal const int Cost=90, Seconds=10;
    internal readonly record struct Tier(string Key,string Slot,int Level,string Title,string ActionId);
    internal static readonly Tier[] Tiers={
        new("upg_ork_kommando_moremodels_1","moremodels",3,"特战小子扩编 I","b92b4271-b9ef-4b69-80a0-b956da63034d"),
        new("upg_ork_kommando_moremodels_2","moremodels2",6,"特战小子扩编 II","180b51b1-b98d-4319-a379-c7e0503c95a9")
    };

    static T Only<T>(Il2CppSystem.Collections.Generic.List<T> list)
    {
        if(list.Count!=1)throw new InvalidDataException("Expected one Ork upgrade entry");
        return list[0];
    }

    static UpgradeSlotData Find(UpgradeSlotsData owner,string tag)
    {
        foreach(var slot in owner.UpgradeSlots._list)if(slot.SlotTag==tag)return slot;
        throw new InvalidDataException("Missing Ork slot "+tag);
    }

    static AddDefaultModelToUnitActionConfigData Addition(UpgradeData data)=>
        Only(data.UpgradeEffects._list).Cast<AddDefaultModelToUnitActionConfigData>();

    static UpgradeData Define(UpgradeData template,Tier tier,int index)
    {
        if(!UpgradeData.DataByName.TryGetValue(tier.Key,out var upgrade))
        {
            upgrade=U.Instantiate(template);
            var sim=upgrade.SimulationData;
            var add=Addition(upgrade);
            var original=Addition(template);
            if(sim.Pointer==template.SimulationData.Pointer || add.Pointer==original.Pointer ||
               add.SimulationData.Pointer==original.SimulationData.Pointer)
                throw new InvalidDataException("Shared Ork expansion data");
            upgrade.name=upgrade._identifier=tier.Key;
            upgrade.DisplayName=tier.Title;
            upgrade.LocaKeyNameOverride=upgrade.LocaKeyDescriptionOverride=tier.Key;
            sim._skirmishOverrides=new SkirmishOverrideCollection();
            sim._upgradeTime=Seconds;
            sim._cachedCombinedUpgradeCosts=null;
            sim._upgradeCost=new ResourceCost[]{new(ResourceType.Requisition,Cost)};
            sim.RatingForSkirmishAddition=0;
            sim.RatingForSkirmishMultiplier=index==0?2f:1.5f;
            add.Id=tier.ActionId;
            add.SimulationData.Amount=1;
            upgrade.Register();
        }
        if(upgrade.SimulationData.SlotTag!=tier.Slot || Addition(upgrade).SimulationData.Amount!=1 ||
           upgrade.SimulationData.UpgradeTime!=Seconds || upgrade.SimulationData.UpgradeCost.Length!=1)
            throw new InvalidDataException("Bad expansion definition "+tier.Key);
        return upgrade;
    }

    internal static void Configure(UpgradeSlotsData personal,UpgradeSlotsData original)
    {
        // Retain only the two native veterancy gates from the private clone.
        // Each action adds the receiving squad's default Kommando model.
        var slots=new UpgradeSlotList();
        for(int i=0;i<Tiers.Length;i++)
        {
            var tier=Tiers[i];
            var slot=Find(personal,tier.Slot);
            var stock=Find(original,tier.Slot);
            var option=Only(slot.AvailableUpgradeOptions._list);
            var stockOption=Only(stock.AvailableUpgradeOptions._list);
            var level=Only(option.UpgradeConditions._list).Cast<HasVeterancyLevelConditonData>().SimulationData.Level;
            if(slot.Pointer==stock.Pointer || option.Pointer==stockOption.Pointer ||
               slot.SlotType!=UpgradeSlotType.Single || slot.IgnoreUpgradeActions ||
               level!=tier.Level || option.Upgrade.Identifier!="upg_ork_shootaboy_"+tier.Slot)
                throw new InvalidDataException("Unexpected expansion template "+tier.Slot);
            option.Upgrade=Define(option.Upgrade,tier,i);
            if(stockOption.Upgrade.Identifier!="upg_ork_shootaboy_"+tier.Slot)
                throw new InvalidDataException("Shared upgrade option "+tier.Slot);
            slots._list.Add(slot);
            Info($"Expansion {tier.Key} level={level} adds=1 cost={Cost} seconds={Seconds}");
        }
        personal.UpgradeSlots=slots;
    }

    static int[] seats=Array.Empty<int>();
    static bool ready;
    internal static void Begin(int[] sortedOrks){seats=sortedOrks;ready=false;}
    internal static void Clear(){seats=Array.Empty<int>();ready=false;}

    // The per-seat catalog first exists after SetupBattle. Use the same
    // ordered seats as production on both host and clients.
    [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
    static class Enable
    {
        [HarmonyPriority(Priority.Last-60)]
        static void Postfix()
        {
            if(!Factory.Active || ready || Battle.UpgradeSystem==null)return;
            foreach(int seat in seats)
                foreach(var tier in Tiers)
                    Battle.UpgradeSystem.SetUpgradeOptionStatus((BattleSlotId)seat,tier.Key,
                        UpgradeOptionModel.UpgradeOptionStatus.Visible,
                        UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
            ready=true;
            Info("Expansions available to Ork slots "+string.Join(",",seats));
        }
    }

    // Full health remains 100% both when a member joins and when the unit
    // ranks up. Refresh absolute numbers even if the ratio did not change.
    static void UpdateHealth(UnitHealthBarViewModel bar)
    {
        bar._healthDirtyDuration=Math.Max(bar._healthDirtyDuration,.5f);
        bar.UpdateHealthProgress();
    }

    // The displayed rank chevrons change less often than the actual level.
    // Compare the selected card with its presentation actor only. Never read
    // or write a simulation object from the UI.
    [HarmonyPatch(typeof(InfoCardViewModel),nameof(InfoCardViewModel.Update))]
    static class SelectedHealth
    {
        static void Postfix(InfoCardViewModel __instance)
        {
            if(!Factory.Active || __instance._entityIdentifier!=UnitKey)return;
            var bar=__instance.UnitHealthBarViewModel;
            int selected=__instance._mainSelectionEntityId;
            if(bar==null || selected<0 || bar.EntityId!=selected)return;
            var visuals=__instance.CombatSystemService;
            if(visuals==null || !visuals.HasDamageModel(selected,out var id))return;
            float max=visuals.GetMaxHealth(id);
            if(max>0 && Math.Abs(max-bar._prevMaxHealth)>.01f)UpdateHealth(bar);
        }
    }

    [HarmonyPatch(typeof(UnitHealthBarViewModel),nameof(UnitHealthBarViewModel.HandleUpgradeFinishedMessageFromManager))]
    static class Refresh
    {
        static void Postfix(UnitHealthBarViewModel __instance,RelayMessage<UpgradeFinishedMessage> __0)
        {
            if(!Factory.Active)return;
            var message=__0?.RelayedMessage;
            if(message==null || message.UpgradingEntityId!=__instance.EntityId)return;
            foreach(var tier in Tiers)
                if(message.UpgradeIdentifier==tier.Key)
                {
                    UpdateHealth(__instance);
                    return;
                }
        }
    }
}
