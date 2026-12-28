using KingArt.BattleLib.Data.Conditions;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using KingArt.UI.DynamicElements.HealthBars;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SimList=Il2CppSystem.Collections.Generic.List<KingArt.BattleLib.Data.UpgradeOptionSimulationData>;

namespace HuaCoop;

internal static class Bladeguard {
    internal const string Key="unit_spm_bladeguard_default";
    const string ModelAction="upg_ork_shootaboy_moremodels";
    static UpgradeSlotsData owner;
    static UpgradeSlotList priorUI,addedUI;
    static Il2CppReferenceArray<UpgradeSlotSimulationData> priorSim,addedSim;
    static UnitData unit;
    static int[] seats=Array.Empty<int>();
    static bool temporary,visible;

    static AddDefaultModelToUnitActionConfigData Addition(UpgradeData d){
        if(d.UpgradeEffects?._list?.Count!=1)throw new InvalidDataException("扩编动作模板数量异常");
        return d.UpgradeEffects._list[0].Cast<AddDefaultModelToUnitActionConfigData>();
    }
    static UpgradeData Define(Tier t){
        if(!UpgradeData.DataByName.TryGetValue(t.Key,out var up)){
            var source=UpgradeData.DataByName[ModelAction];
            up=U.Instantiate(source);
            var sim=up.SimulationData;
            var add=Addition(up);var old=Addition(source);
            if(sim.Pointer==source.SimulationData.Pointer||add.Pointer==old.Pointer||add.SimulationData.Pointer==old.SimulationData.Pointer)
                throw new InvalidDataException("Shared expansion action");
            up.name=up._identifier=t.Key;up.DisplayName=t.Title;
            up.LocaKeyNameOverride=t.Key+"_name";up.LocaKeyDescriptionOverride=t.Key+"_desc";
            up.HideIfConditionsFail=false;
            sim.Faction=Faction.SpaceMarine;sim.SlotTag=t.Tag;sim.Removable=false;
            sim._skirmishOverrides=new SkirmishOverrideCollection();
            sim._upgradeTime=t.Seconds;sim._cachedCombinedUpgradeCosts=null;
            sim._upgradeCost=new ResourceCost[]{new(ResourceType.Requisition,t.Req),new(ResourceType.Power,t.Power)};
            sim.RatingForSkirmishAddition=t.Added*6;sim.RatingForSkirmishMultiplier=1f;
            add.Id=t.ActionId;add.SimulationData.Amount=t.Added;
            up.Register();
        }
        var data=up.SimulationData;
        if(data.Faction!=Faction.SpaceMarine||data.SlotTag!=t.Tag||data.UpgradeTime!=t.Seconds||
           data.UpgradeCost.Length!=2||Addition(up).SimulationData.Amount!=t.Added||
           Addition(up).Id!=t.ActionId||data.Removable)throw new InvalidDataException("Invalid upgrade "+t.Key);
        return up;
    }

    static UpgradeSlotData Make(Tier t,out UpgradeSlotSimulationData sim) {
        var gate=new HasVeterancyLevelConditionSimulationData{Level=t.Rank,CheckExactLevel=false,
            UniqueId=t.ConditionId,Inverse=false,ValidateTargetInstead=false};
        var rule=new HasVeterancyLevelConditonData{Id=t.ConditionId,SimulationData=gate,DisplayInToolTip=true};
        var conditions=new ConditionDataList();conditions._list.Add(rule);
        var model=new UpgradeOptionSimulationData{UpgradeDataIdentifier=t.Key,Conditions=new AbstractConditionData[]{gate}};
        var entry=new SlotUpgradeOptionData{Upgrade=Define(t),UpgradeConditions=conditions,SimulationData=model};
        var list=new UpgradeOptionList();list._list.Add(entry);
        var choices=new SimList();choices.Add(model);
        sim=new UpgradeSlotSimulationData{SlotTag=t.Tag,SlotType=UpgradeSlotType.Single,AvailableUpgradeOptions=choices,
            IgnoreUpgradeActions=false,PreInstalledUpgradeIdentifier=string.Empty};
        return new UpgradeSlotData{SlotTag=t.Tag,SlotType=UpgradeSlotType.Single,AvailableUpgradeOptions=list,
            IgnoreUpgradeActions=false,PreInstalledUpgradeData=null};
    }
    internal static void Begin(int[] playerSeats){
        unit=UnitData.DataByName[Key];
        if(unit?.SimulationData?.SystemData==null||unit.UnitySystemData?._list==null)
            throw new InvalidDataException("Missing Bladeguard definition");
        foreach(var item in unit.UnitySystemData._list){
            var block=item?.TryCast<UpgradeSlotsData>();
            if(block==null)continue;
            if(owner!=null)throw new InvalidDataException("Multiple upgrade blocks on "+Key);
            owner=block;
        }
        temporary=owner==null;
        if(temporary){
            if(UpgradeSlotsSimulationData.AllEntries(Key).Count!=0)throw new InvalidDataException("Unpaired upgrade block");
            owner=new UpgradeSlotsData{Id="3358764b-c6aa-46f9-a7ad-90d00f445500",SimulationData=new UpgradeSlotsSimulationData()};
        }
        priorUI=owner.UpgradeSlots;priorSim=owner.SimulationData.UpgradeSlots;
        int count=priorUI?._list?.Count??0;
        if(count!=(priorSim?.Length??0))throw new InvalidDataException("Bladeguard upgrade slot count mismatch");
        var ui=new UpgradeSlotList();
        var sim=new UpgradeSlotSimulationData[count+Tier.All.Length];
        for(int i=0;i<count;i++){
            var slot=priorUI._list[i];
            if(Tier.All.Any(t=>t.Tag==slot.SlotTag))throw new InvalidDataException("Duplicate "+slot.SlotTag);
            ui._list.Add(slot);sim[i]=priorSim[i];
        }
        for(int i=0;i<Tier.All.Length;i++)ui._list.Add(Make(Tier.All[i],out sim[count+i]));
        addedUI=ui;addedSim=sim;
        owner.UpgradeSlots=addedUI;
        owner.SimulationData.UpgradeSlots=addedSim;
        if(temporary){
            unit.UnitySystemData._list.Add(owner.Cast<IAbstractSystemData>());
            owner.Register(unit.SimulationData.SystemData,Key);
            if(UpgradeSlotsSimulationData.AllEntries(Key).Count==0)owner.SimulationData.Register(Key);
            addedSim=owner.SimulationData.UpgradeSlots;
        }
        if(addedSim==null||addedSim.Length!=count+3)throw new InvalidDataException("Bladeguard slots not registered");
        for(int i=0;i<3;i++){
            var t=Tier.All[i];var slot=addedSim[count+i];var option=slot.AvailableUpgradeOptions[0];
            var gate=option.Conditions[0].Cast<HasVeterancyLevelConditionSimulationData>();
            if(slot.SlotTag!=t.Tag||option.UpgradeDataIdentifier!=t.Key||gate.Level!=t.Rank||gate.CheckExactLevel||gate.Inverse)
                throw new InvalidDataException("Bad level gate "+t.Key);
        }
        seats=playerSeats;
        Plugin.Msg.LogInfo("剑卫老兵独立扩编 3/5/7 级，保留原升级槽 "+count+" 个");
    }
    internal static void End(){
        visible=false;seats=Array.Empty<int>();
        try{
            if(owner==null||addedUI==null)return;
            if(temporary){
                unit.UnitySystemData._list.Remove(owner.Cast<IAbstractSystemData>());
                unit.SimulationData.SystemData.Remove(owner.SimulationData);
                UpgradeSlotsData.DataByIdentifier.Remove(Key,owner);
                UpgradeSlotsSimulationData.DataByOwner.Remove(Key,owner.SimulationData);
            }else{
                if(owner.UpgradeSlots?.Pointer==addedUI.Pointer)owner.UpgradeSlots=priorUI;
                if(owner.SimulationData.UpgradeSlots?.Pointer==addedSim?.Pointer)owner.SimulationData.UpgradeSlots=priorSim;
            }
        }finally{unit=null;owner=null;priorUI=addedUI=null;priorSim=addedSim=null;temporary=false;}
    }
    [HarmonyPatch(typeof(ResourceSystem),nameof(ResourceSystem.Plan))]
    static class Available {
        [HarmonyPriority(Priority.Last-120)]
        static void Postfix(){
            if(visible||seats.Length==0||Battle.UpgradeSystem==null)return;
            visible=true;
            try{
                foreach(int id in seats)foreach(var t in Tier.All)
                    Battle.UpgradeSystem.SetUpgradeOptionStatus((BattleSlotId)id,t.Key,UpgradeOptionModel.UpgradeOptionStatus.Visible,
                        UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
            }catch(Exception e){Plugin.Msg.LogError("剑卫扩编启用失败，请核对版本 "+e);}
        }
    }
    [HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
    static class Labels {
        static bool Prefix(string __0,ref string __result){
            if(__0==null||!__0.Contains("hua_bladeguard_",StringComparison.Ordinal))return true;
            foreach(var t in Tier.All)if(__0.Contains(t.Key,StringComparison.Ordinal)){
                __result=__0.Contains("desc")||__0.EndsWith("_text")||__0.EndsWith("_content")?t.Body:t.Title;return false;
            }
            return true;
        }
    }
    [HarmonyPatch(typeof(UnitHealthBarViewModel),nameof(UnitHealthBarViewModel.HandleUpgradeFinishedMessageFromManager))]
    static class Health {
        static void Postfix(UnitHealthBarViewModel __instance,RelayMessage<UpgradeFinishedMessage> __0){
            if(!visible)return;
            var m=__0?.RelayedMessage;
            if(m==null||m.UpgradingEntityId!=__instance.EntityId)return;
            foreach(var t in Tier.All)if(m.UpgradeIdentifier==t.Key){
                __instance._healthDirtyDuration=Math.Max(.5f,__instance._healthDirtyDuration);
                __instance.UpdateHealthProgress();break;
            }
        }
    }
}
