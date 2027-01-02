using Assets.Code.Data.EntityOrders;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
using TypeReference=Rotorz.Games.Reflection.TypeReference;

namespace Bloodthirster;

// Build one private, factionless archetype. A battle that does not explicitly
// place it incurs no actor, population, tech, production or hero changes.
internal static class Factory
{
    internal const string Driver="unit_ork_deffdread_melee";
    internal const int Health=10000, Armor=6, Dps=150;
    internal const float Speed=3f;
    internal static volatile bool Active;
    internal static int[] Seats=Array.Empty<int>();
    static UnitData registered;
    static bool broken;
    internal static bool Ours(string key)=>key==VehicleKey;
    internal static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        foreach(var entry in data._list)if(entry?.TryCast<T>() is T value)yield return value;
    }

    static WeaponSharedData Melee(WeaponSharedData source)
    {
        var w=U.Instantiate(source);
        if(w.SimulationData.Pointer==source.SimulationData.Pointer)throw new InvalidDataException("Shared melee data");
        w.name=w._identifier=Claws;
        w._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._cachedCombinedDamageEfficiency=null;
        w.DamageEfficiencies=new();
        void Add(Tag tag,float value)=>w.DamageEfficiencies.Add(new DamageEfficiencyEntry(tag,value));
        Add(Tag.LightInfantry,1);Add(Tag.Infantry,1);Add(Tag.HeavyInfantry,1);
        Add(Tag.LightVehicle,1);Add(Tag.Vehicle,.9f);Add(Tag.HeavyVehicle,.8f);
        Add(Tag.Hero,1);Add(Tag.Monster,1);Add(Tag.Structure,.75f);
        w.Damage=Dps*60;w.DamagePerMinute=true;w.ArmorPenetration=9;
        w.AttackConeAngle=120;w.CooldownDurationRandomness=0;
        w.Register();
        return w;
    }

    // The move consists of anticipation, traversal and recovery. The fire
    // cast uses a single non-moving step and a position target.
    static MultiStepAbilityData Spell(bool jump)
    {
        var template=AbstractAbilityData.DataByName["abi_nec_deathmark_teleportjump"].Cast<MultiStepAbilityData>();
        var a=U.Instantiate(template);
        if(a.SimulationData.Pointer==template.SimulationData.Pointer || a.Steps._list.Count!=3 ||
            a.Steps._list[0].Pointer==template.Steps._list[0].Pointer)throw new InvalidDataException("Ability template");
        string id=jump?Leap:Fire;
        a.name=a._identifier=id;
        a._Icon_k__BackingField=jump?"Bloodthirster_Leap":"Bloodthirster_Fire";
        a.ToolTipLocaKeyNameOverride=id+"_name";a.ToolTipLocaKeyDescriptionOverride=id+"_description";
        a.DoNotAppendToolTipFormat=true;
        a.OnRegisterAbilityActions=new();a.OnRemoveAbilityActions=new();a.OnStartExecutionActions=new();
        a.OnCancelExecutionActions=new();a.OnFinishExecutionActions=new();a.ExecutingAbilityActions=new();
        a.RegisterOnMessageActions=new();a.ExecutionConditions=new();a.ShoutIdentifiers=new();
        a.OnStartSfxAssignment=null;a.OnStopSfxAssignment=null;a.AudioEffectPrefab=null;a.AutoAbilityInfo=null;
        a.WeaponsToDisable=new();
        a.AbilityTag=jump?AbilityTag.MovementAbility:AbilityTag.DamageDealing;
        a.HasSpecialIndicator=true;a.IndicatorType=jump?AbilityIndicatorType.RocketJump:AbilityIndicatorType.BaseAOE;
        a.VisualAOERange=jump?Rules.LandingRadius:Rules.FireRadius;
        a.LegalizeType=jump?AbilityLegalizeType.RaycastHighObstacles:AbilityLegalizeType.AnyLegal;
        var sim=a.SimulationData;
        sim._skirmishOverrides=new SkirmishOverrideCollection();
        sim._cooldown=jump?24:15;sim.CooldownRandomness=0;sim._range=jump?45:48;
        sim.IsAllowedInCodiWhileExecuting=true;sim.DelayBetweenMembers=0;
        sim.HaltBeforeExecuting=true;sim.BlockingDuration=jump?3.8f:Rules.CastSeconds;sim.RotateTowardsTargetPosition=true;
        sim.CancellableDuringExecution=false;
        for(int i=0;i<3;i++)
        {
            var step=a.Steps._list[i];
            step.AnimationClip=null;step.AlwaysUseFallbackDuration=true;step.Actions=new();step.Conditions=new();
            step.ConditionalAnimations=new();step.OnStepStartSfxAssignment=null;step.PlayableAsset=null;
            step.FallbackDuration=jump?(i==0?1f:i==1?1f:2f):Rules.CastSeconds;step.ActionsDelay=0;
            if(i==1)
            {
                var move=step.Cast<MoveAbilityStepData>();
                move.Teleport=false;move.MoveSpeed=Rules.JumpSpeed;
            }
        }
        if(!jump){a.Steps._list.RemoveAt(2);a.Steps._list.RemoveAt(1);}
        a.Register();
        return a;
    }
    static void Commands(UnitData u,UIEntityData ui,MultiStepAbilityData jump,MultiStepAbilityData fire)
    {
        var link=Find<AbilityLinkData>(u.UnitySystemData).Single();
        var other=link.MemberwiseClone().Cast<AbilityLinkData>();
        other.SimulationData=link.SimulationData.MemberwiseClone().Cast<AbilityLinkSimulationData>();
        link.Id="812a88ed-e3e4-43bb-bbd6-164404e54f57";link.Ability=jump;
        other.Id="5969378c-ec3b-4713-b199-3643cc8b0882";other.Ability=fire;
        u.UnitySystemData._list.Add(other.Cast<IAbstractSystemData>());
        // Replace only the two orders on this private clone. Never open a
        // command slot on a factory, HQ, player loadout, or an existing unit.
        int count=0;
        foreach(var cell in ui.GridElementsNew._list)
        foreach(var raw in cell.Orders._list)
        {
            var cmd=raw.TryCast<ExecuteAbilityOrder>();
            if(cmd==null)continue;
            var spell=count++==0?jump:fire;
            cmd.Ability=spell;cmd.Icon=spell.Icon;
        }
        if(count!=2)throw new InvalidDataException("Command layout");
    }
    static void Define()
    {
        // The native ground controller supplies steering, height sampling,
        // pathfinding and targeting. Its meshes are never used as source art.
        var src=UnitData.DataByName[Driver];var driver=src.Vehicles[0].Vehicle;
        var u=U.Instantiate(src);var v=U.Instantiate(driver);
        var s=u.SimulationData;var vs=v.SimulationData;
        if(s.Pointer==src.SimulationData.Pointer||vs.Pointer==driver.SimulationData.Pointer||
           u.Vehicles[0].Pointer==src.Vehicles[0].Pointer||u.UnitySystemData.Pointer==src.UnitySystemData.Pointer||
           v.UnitySystemData.Pointer==driver.UnitySystemData.Pointer)throw new InvalidDataException("Unit clone");
        foreach(var item in u.UnitySystemData._list)
            foreach(var x in src.UnitySystemData._list)if(x.Pointer==item.Pointer)throw new InvalidDataException("Shared system");
        v.name=v._identifier=VehicleKey;v.BaseVehicleIdentifier="";
        v.ShowInArmyPainter=false;v.IsHero=false;v.Shouts=null;v.SFXAssignment=null;
        v.DestructionSetData=null;v.DeathExplosionData=null;
        vs.DestructionSetIdentifier="";vs.DeathExplosionIdentifier="";
        v.CodiConfig=null;v.AlternativeCodiConfig=null;v.TankCodiConfig=null;
        vs._skirmishOverrides=new SkirmishOverrideCollection();
        vs.BodyLength=5.25f;vs.BodyWidth=6.35f;vs.BodyMass=32;vs.BodyToSpacing=2.5f;
        vs.MotionSpeed=Speed;vs.RotationSpeed=90;vs._maxHealth=Health;vs._armourOfContempt=0;
        v.HoveredWidth=9;v.HoveredHeight=10.7f;v.VerticalHitPositionOffset=5.5f;
        v.FallbackColliderCenter=new Vector3(0,5,0);v.FallbackColliderSize=new Vector3(7,10,6);
        v.UIBalancingData=new UIBalancingData{
            LightInfantryMinDamage=Dps,LightInfantryMaxDamage=Dps,
            HeavyInfantryMinDamage=Dps,HeavyInfantryMaxDamage=Dps,
            VehicleMinDamage=120,VehicleMaxDamage=Dps,StructureMinDamage=112,StructureMaxDamage=113};
        var mounts=Find<WeaponData>(v.UnitySystemData).ToArray();
        if(mounts.Length!=3 || mounts.Any(m=>Find<WeaponData>(driver.UnitySystemData).Any(x=>x.Pointer==m.Pointer)))
            throw new InvalidDataException("Weapon clone");
        var main=mounts.Single(m=>m.Name=="Saw L");
        foreach(var m in mounts)if(m.Pointer!=main.Pointer)v.UnitySystemData._list.Remove(m.Cast<IAbstractSystemData>());
        main.SimulationData.AimLeftAngle=main.SimulationData.AimRightAngle=180;
        main.WeaponSharedData=Melee(main.WeaponSharedData);main.SimulationData.Enabled=true;

        u.name=u._identifier=UnitKey;u.BaseUnitIdentifier="";
        u.Vehicles[0].Vehicle=v;u.Vehicles[0].Amount=1;
        u._DisplayName_k__BackingField="Bloodthirster";
        u.ShoutIdentifier="";u.ShoutTags=new();u.AiTags=new();u.SpawnlordTags=new();u.GameplayTags=new();
        foreach(string tag in new[]{"Type_Monster","Flag_Biological","Role_AllRounder"})
            u.GameplayTags.Add(new TypeReference("KingArt.BattleLib.Public.Tag+"+tag+", KingArt.BattleLib.Public"));
        u.VeterancyData=u.VeterancyDataSkirmish=null;
        s._skirmishOverrides=new SkirmishOverrideCollection();
        s.Faction=Faction.Neutral;s.IsHeroUnit=false;s.Repairable=false;s.CanBeMeleeBound=false;
        s._armor=Armor;s._invulnerabilitySave=0;s._rangedCombatRange=0;s.VisionRange=70;
        s.MeleeCombatRange=8;s.RelativeAttackRange=-4;s.RetreatSpeed=Speed;
        s.DefaultStyle=CombatStyle.Melee;s.IsMeleeSpecialist=true;s._rating=s.RatingForSkirmish=30;
        s._requisitionUpkeep=s._powerUpkeep=s._dominionUpkeep=0;
        var combat=Find<KingArt.Data.CombatData>(u.UnitySystemData).Single().SimulationData;
        combat.Tag=Tag.Monster;combat.Size=DamageModel.ModelSize.Big;
        var pop=Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
        pop._amount=0;pop._skirmishOverrides=new SkirmishOverrideCollection();
        Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots=new UpgradeSlotList();
        var ui=Find<UIEntityData>(u.UnitySystemData).Single();
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=UnitKey;
        ui.LocaKeyProfileOverride=UnitKey;ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
        ui.SubFactionOverrides=new();ui.HealthBarVerticalOffset=12.6f;ui.MarkerVerticalOffset=13;
        ui.CardIdentifier=ui.CardSquareIdentifier=Portrait.Card;ui.CutOutImageIdentifier=Portrait.Cutout;
        var jump=Spell(true);var fire=Spell(false);
        Commands(u,ui,jump,fire);
        v.Register();u.Register();
        if(!UnitSimulationData.HasEntry(UnitKey)||s.GetMaxHealth()!=Health||s.Vehicles[0].VehicleDataIdentifier!=VehicleKey||
           s.Faction!=Faction.Neutral||u.Faction!=Faction.Neutral||s.IsHeroUnit||s.Repairable||v.ShowInArmyPainter||
           WeaponSimulationData.AllEntries(VehicleKey).Count!=1||src.Vehicles[0].Vehicle.Identifier==VehicleKey||
           src.Faction==Faction.Neutral||Find<AbilityLinkData>(src.UnitySystemData).Single().Ability.Identifier==Leap||
           driver.SimulationData.MaxHealth!=4000)throw new InvalidDataException("Neutral registration validation");
        registered=u;
        Info($"Registered {UnitKey} faction={u.Faction} HP={s.GetMaxHealth()} armour={s.Armor} tag={s.DetermineDamageModelTag()} weapon={Claws} entries=1");
    }
    internal static void Start(int[] seats)
    {
        if(broken)throw new InvalidOperationException("A previous registration failed");
        try{
            if(!UnitSimulationData.HasEntry(UnitKey))Define();
            else if(registered==null || UnitData.DataByName[UnitKey].Pointer!=registered.Pointer || registered.Faction!=Faction.Neutral)
                throw new InvalidDataException("Duplicate or changed unit "+UnitKey);
            Seats=seats;Active=true;
        }catch{broken=true;throw;}
    }
    internal static void Stop()
    {
        Active=false;Seats=Array.Empty<int>();Simulation.Clear();Fleet.Clear();Portrait.Clear();
    }
}
