using Assets.Code;
using Assets.Code.Data.EntityOrders;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Resources;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Combat;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Upgrades;
using KingArt.Data;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
using U=UnityEngine.Object;

namespace UnitFoundry;

internal static class Panel
{
    internal const string Prefix="ork_morkanaut_waz_";
    internal const string Reinforce="abi_ork_general_reinforcement_area_small",Grot="unit_ork_gretchin_blasta_default",Aid="abi_ork_gretchin_repair";
    internal static int GrotPopulation {get;private set;}
    static readonly string[] tags={"DefaultAbility","ability3","ability4","weapon","equipment","trait"};
    static readonly string[] items=Rules.Key.Select(x=>"upg_"+Prefix+x).ToArray();
    internal static readonly string[] SpecialWeapons={
        "abi_adm_knightcastellan_plasmadecimator_supercharged_attack","abi_adm_knightcastellan_shieldbreakermissile"
    };
    internal static readonly AbilityType[] SpecialTypes=new AbilityType[SpecialWeapons.Length];
    internal static readonly string[] Abilities=Rules.Key.Select(x=>"abi_"+Prefix+x).ToArray();
    static readonly string[] descriptions={
        "朝 60 范围内的地点发射铁拳。半径 4 内造成 2000 点穿甲伤害并击晕 5 秒，外圈至 10 造成 100 点伤害并击晕 2 秒。离手期间不能近战，落地后使用「回收火箭铁拳」取回。冷却 45 秒。",
        "把落点 4 范围内的单位拉回，沿途击退其他单位，友军也会受影响。铁拳归位后恢复近战。",
        "额外展开 4500 点力场，吸收射击，持续最多 15 秒。每秒对 15 范围内的敌人造成 125 点穿甲伤害。主炮改用大爆炸。移速降低 1 点，持续 15 秒。冷却 60 秒。原有移动虚空盾保持独立。",
        "仅在特制力场开启时可用。射程 50，消耗 1500 点特制力场（不足时耗尽），落点 6 范围造成 500 点穿甲伤害。生成 1500 点小力场，最多 15 秒，每秒对 10 范围内敌军造成 150 点纯粹伤害。",
        "消耗 1 次充能，呼叫一队屁精维修毛哥。小队可另行指挥。每 45 秒恢复 1 次，最多 4 次。冷却 10 秒。",
        "指定 7 范围内的载具废料，补充 1 次屁精充能。每份只能捡一次，满 4 次时无法捡拾。冷却 1 秒。"
    };
    internal static bool Explain(string key,int owner,out string title,out string body)
    {
        title=body=null;
        if(key==null||!key.Contains(Prefix,StringComparison.Ordinal))return false;
        int i=Array.FindIndex(Rules.Key,x=>key.Contains(Prefix+x,StringComparison.Ordinal));
        if(i<0)return false;
        title=Rules.Label[i];body=descriptions[i];
        if(i==4&&GrotPopulation>0)body=$"需要 {GrotPopulation} 空余人口。"+body;
        if(owner>=0)
        {
            var frame=Skills.View(owner);
            if(i is 4 or 5)body=$"维修充能 {frame.Crew}/4\n"+body;
            if(i is 2 or 3)body=$"特制力场 {frame.HP}/4500　移动虚空盾上限 10000\n"+body;
        }
        return true;
    }
    internal static void Validate()
    {
        if(!UnitData.DataByName.ContainsKey(Grot) || !AbstractAbilityData.TryGetData(Aid,out var aid) || aid.Type!=AbilityType.Aid ||
           !AbstractAbilityData.TryGetData(Reinforce,out var buff)||buff.Type!=AbilityType.Buff)
            throw new InvalidDataException("Missing Ork repair or reinforcement ability");
        if(!ShieldedAreaData.DataByName.ContainsKey("shi_adm_shieldlarge_data"))
            throw new InvalidDataException("Missing native shield");
        for(int i=0;i<SpecialWeapons.Length;i++)
        {
            if(!AbstractAbilityData.TryGetData(SpecialWeapons[i],out var a))
                throw new InvalidDataException("Missing weapon command "+SpecialWeapons[i]);
            SpecialTypes[i]=a.Type;
        }
        Salvage.Bind();
    }
    static MultiStepAbilityData Spell(int i,string icon)
    {
        var id=Abilities[i];
        var source=AbstractAbilityData.DataByName["abi_nec_deathmark_teleportjump"].Cast<MultiStepAbilityData>();
        var a=U.Instantiate(source);var s=a.SimulationData;
        if(s.Pointer==source.SimulationData.Pointer)throw new InvalidOperationException("Shared Mork ability");
        a.name=a._identifier=id;a._Icon_k__BackingField=icon;
        a.ToolTipLocaKeyNameOverride=id+"_name";a.ToolTipLocaKeyDescriptionOverride=id+"_description";
        a.DoNotAppendToolTipFormat=true;a.HasSpecialIndicator=a.HasSpecialCursors=false;
        a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();a.OnStartExecutionActions=new();
        a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();a.ExecutingAbilityActions=new();
        a.RegisterOnMessageActions=new();a.ExecutionConditions=new();a.WeaponsToDisable=new();
        a.AutoAbilityInfo=null;a.ShoutIdentifiers=new();
        a.OnStartSfxAssignment=a.OnStopSfxAssignment=null;
        a.VisualPuppetMovementStyle=VisualPuppetMovementStyle.None;
        a.LegalizeType=AbilityLegalizeType.AnyWorld;
        a.DisplayExecutingGroundIndicator=false;
        if(i is (int)Skill.Fist or (int)Skill.Blast or (int)Skill.Loot)
        {
            a.HasSpecialIndicator=true;
            a.IndicatorType=AbilityIndicatorType.BaseAOE;
            a.VisualAOERange=i==(int)Skill.Fist?Rules.FistRadius:i==(int)Skill.Blast?Rules.BlastRadius:5;
        }
        s._skirmishOverrides=new SkirmishOverrideCollection();
        s.Execution=AbilityExecution.Active;s.Prominence=AbilityProminence.Foreground;
        bool targeted=Rules.Range[i]>0;
        a.AbilityTag=i==4?AbilityTag.UnitSpawning:i is 2 or 5?AbilityTag.Buff:AbilityTag.DamageDealing;
        s.TargetType=targeted?AbilityTargetType.Free:AbilityTargetType.Self;
        s._range=Rules.Range[i];s._cooldown=Rules.Cooldown[i];s.CooldownRandomness=0;
        s.BlockingDuration=Rules.Duration[i];s.BlockingType=AbilityBlockingType.BlockOtherAbilities;
        s.HaltBeforeExecuting=targeted;s.RotateTowardsTargetPosition=false;s.IsAllowedInCodiWhileExecuting=true;
        s.GroundTargetingApplicationTarget=MultiStepGroundTargetingApplicationTarget.OwnerBattleSlot;
        a.Steps=new();
        a.Steps._list.Add(new MultiStepAbilityStepData{Name=Rules.Key[i],Conditions=new(),Actions=new(),
            ConditionalAnimations=new(),AlwaysUseFallbackDuration=true,FallbackDuration=Rules.Duration[i],ActionsDelay=0});
        a.Register();
        return a;
    }
    internal static void Configure(UnitData unit,UpgradeSlotsData slots,UpgradeSlotsData original)
    {
        var icons=Rules.Key.Select(k=>Portrait.Ability+k).ToArray();
        slots.UpgradeSlots=new UpgradeSlotList();
        for(int i=0;i<items.Length;i++)
        {
            string id=items[i];
            Plugin.Msg.LogInfo("Setting up Mork slot "+id);
            if(!UpgradeData.TryGetData(id,out var up))
            {
                var template=UpgradeData.DataByName["upg_nec_chronomancuniq_timefreeze_bubble"];
                up=U.Instantiate(template);var sim=up.SimulationData;
                if(sim.Pointer==template.SimulationData.Pointer||up.UpgradeEffects._list[0].Pointer==template.UpgradeEffects._list[0].Pointer)
                    throw new InvalidOperationException("Shared Mork slot");
                up._identifier=up.name=id;up.LocaKeyNameOverride=up.LocaKeyDescriptionOverride=id;
                up.DisplayName=id;up.HideIfConditionsFail=false;up.TransferableFromUpgrades=new();up.InterchangeableWithUpgrades=new();
                up.RevertEffects=new();up.PauseUpgradeConditions=new();up._Icon_k__BackingField=icons[i];
                sim.Faction=unit.SimulationData.Faction;sim._skirmishOverrides=new SkirmishOverrideCollection();
                sim.SlotTag=tags[i];sim.Removable=false;sim._upgradeTime=1;
                sim._cachedCombinedUpgradeCosts=null;sim._upgradeCost=Array.Empty<ResourceCost>();
                up.UpgradeEffects._list[0].Cast<AssignAbilityActionConfigData>().Ability=Spell(i,icons[i]);
                up.Register();
            }
            slots.UpgradeSlots._list.Add(new UpgradeSlotData{SlotTag=tags[i],SlotType=UpgradeSlotType.Single,
                AvailableUpgradeOptions=new(),PreInstalledUpgradeData=up});
        }
        // Preserve the two installed Castellan fire orders as well as the
        // pre-existing repair and retreat grid. Only the clone receives slots.
        var legacy=original.UpgradeSlots._list;
        if(legacy.Count!=2||legacy[0].PreInstalledUpgradeData?.Identifier!=ExtraRow.Plasma||
            legacy[1].PreInstalledUpgradeData?.Identifier!=ExtraRow.Missile)
            throw new InvalidDataException("Wrong legacy Mork weapons");
        for(int n=0;n<legacy.Count;n++)slots.UpgradeSlots._list.Add(legacy[n]);
        // Use the native Ork reinforcement volume. The existing retreat link stays untouched.
        Plugin.Msg.LogInfo("Linking Ork reinforcement area");
        var link=new AbilityLinkData{Id="f4cecad6-74b4-4c2a-ba5a-74eaf0dd20c4",SimulationData=new AbilityLinkSimulationData(),
            Ability=AbstractAbilityData.DataByName[Reinforce]};
        unit.UnitySystemData._list.Add(link.Cast<IAbstractSystemData>());
    }
    internal static void Enable(Battle battle)
    {
        var costs=PopulationCostSimulationData.AllEntries(Grot);
        GrotPopulation=costs.Count==0?0:costs[0].Amount;
        var order=new SortedSet<int>();
        foreach(var slot in battle._battleSetup.Slots)
            if(slot!=null&&slot.ChosenFaction==Faction.Ork)order.Add((int)slot.BattleSlotId);
        foreach(int n in order)foreach(var id in items)
            Battle.UpgradeSystem.SetUpgradeOptionStatus((BattleSlotId)n,id,UpgradeOptionModel.UpgradeOptionStatus.Visible,
                UpgradeOptionModel.UpgradeOptionLockedReason.TemporarilyLocked);
    }
    [HarmonyPatch(typeof(SingleUpgradeSlotItemViewModel),"UpdateToolTip")]
    static class Tooltip
    {
        static void Postfix(SingleUpgradeSlotItemViewModel __instance)
        {
            var tip=__instance._tooltip;
            if(!Forge.Active||tip==null||!Explain(__instance.Identifier,__instance.EntityId,out var title,out var desc))return;
            tip.Title=title;tip.Description=desc;tip.HasDescription=true;
        }
    }
}
