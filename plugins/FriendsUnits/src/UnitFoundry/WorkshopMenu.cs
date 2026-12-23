using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Factions;
using KingArt.GameLib;
using KingArt.UI.DataBindingItems.InGameHud;
using System.Collections.Concurrent;

namespace UnitFoundry;

// Keep the native producer, resource checks, requirements, queue and refund logic.
[HarmonyPatch(typeof(ProductionSystem),nameof(ProductionSystem.RegisterProducer))]
static class WorkshopProduction
{
    static void Postfix(ProductionSystem __instance,int __0,string __1,BattleSlotId __2,UnitBuildOptionSimulationData __3)
    {
        if(!Forge.Active || __3==null || __3.UnitIdentifier!=Forge.M)return;
        try
        {
            var ps=__instance;
            if(!ps.IsProductionProvider(__0,out var provider) ||
               !ps.TryGetProductionOptionModelId(provider,Forge.M,out var option)){
                Plugin.Msg.LogWarning($"HQ {__0} did not create a Mork production option.");
                return;
            }
            var model=ps.GetProductionOption(option);
            if(model.Status==ProductionOptionModel.ProductionOptionStatus.Hidden)
                ps.SetProductionOptionStatus(Forge.M,__2,ProductionOptionModel.ProductionOptionStatus.Visible,ProductionOptionModel.ProductionOptionLockedReason.TemporarilyLocked);
            Plugin.Msg.LogInfo($"Mork producer {__0} {__1} side {(int)__2} model {(int)option} {model.Identifier} {model.Status} structure {model.SpawnsBuildingInsteadOfUnit} costs {model.BuildCosts.Count}");
            WorkshopMenu.Track(__0,__2,option);
        }
        catch(Exception e){Plugin.Msg.LogError(e);}
    }
}

[HarmonyPatch(typeof(ProductionModuleViewModel), nameof(ProductionModuleViewModel.UpdateInfo))]
static class ProductionFrame
{
    static void Postfix() => Registry.Tick("production interface");
}
[HarmonyPatch(typeof(ProductionModuleViewModel), nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class WorkshopSelection
{
    static void Postfix(ProductionModuleViewModel __instance)
    {
        if(!Forge.Active)return;
        try{WorkshopMenu.Refresh(__instance);}
        catch(Exception e){Plugin.Msg.LogWarning("HQ production menu: "+e);}
    }
}

internal static class WorkshopMenu
{
    static Game current;
    static ProductionModuleViewModel menu;
    static readonly ConcurrentDictionary<int,(BattleSlotId side,ProductionOptionId option)> options=new();
    static int reported;
    internal static void Track(int id,BattleSlotId side,ProductionOptionId option)=>options[id]=(side,option);
    internal static void Setup(Game game){current=game;}
    internal static void Reset(){current=null;menu=null;options.Clear();reported=0;}
    internal static void Refresh(ProductionModuleViewModel vm)
    {
        menu=vm;
        if(vm._selectedStructureData==null || vm._selectedStructureData.Identifier!=Forge.H)return;
        var id=vm._currentlySelectedStructureEntityId;
        var items=vm.ProductionUnits;
        bool found=false;
        for(int i=0;i<items.Count;i++){
            var button=items[i].TryCast<ProductionUnitsViewModel>();
            if(button==null || (button.Identifier!=Forge.M && button.ProductionOptionActor?.Identifier!=Forge.M))continue;
            found=true;
            button.Title="毛哥机甲";
            button.ToolTipTitle="毛哥机甲";
            button._tooltipTitle="毛哥机甲";
            button.ButtonText="F8";
            button.IsVisible=true;
            if(reported!=id)Plugin.Msg.LogInfo($"HQ {id} Mork button {i+1}/{items.Count}, valid={button._validUnit}, locked={button.IsLocked}, action={button._inputAction}");
        }
        if(!found && reported!=id)Plugin.Msg.LogWarning($"HQ {id} menu has {items.Count} options, no Mork button");
        reported=id;
    }
    internal static void Update()
    {
        if(!Forge.Active || current==null || menu==null || !Application.isFocused)return;
        var keyboard=Keyboard.current;
        if(keyboard==null || !keyboard.f8Key.wasPressedThisFrame)return;
        try{
            if(!current.IsBattleRunning || !menu._allowProduction ||
               menu._selectedStructureData==null || menu._selectedStructureData.Identifier!=Forge.H)return;
            var id=menu._currentlySelectedStructureEntityId;
            if(!options.TryGetValue(id,out var picked) || picked.side!=current.LocalPlayerBattleSlotId)return;
            var actor=menu.FindProductionOption(picked.option);
            if(actor==null || actor.Identifier!=Forge.M || actor.Status!=ProductionOptionModel.ProductionOptionStatus.Visible)return;
            // Confirm the selected UI button is usable before sending the native order.
            var buttons=menu.ProductionUnits;
            bool usable=false;
            for(int i=0;i<buttons.Count;i++){
                var item=buttons[i].TryCast<ProductionUnitsViewModel>();
                if(item?.ProductionOptionActor?.Identifier!=Forge.M && item?.Identifier!=Forge.M)continue;
                usable=item.IsVisible && !item.IsLocked && item._validUnit;
                break;
            }
            if(!usable)return;
            menu.ProduceUnit(picked.option);
            Plugin.Msg.LogInfo($"Requested Mork production at HQ {id} via F8.");
        }catch(Exception e){Plugin.Msg.LogWarning(e);}
    }
}
