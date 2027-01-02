using Assets.Code.Data.EntityOrders;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
using TypeReference=Rotorz.Games.Reflection.TypeReference;

namespace SkavenUnits;

// The stock infantry puppet is an engine host and a loading fallback only.
// UnitData, weapons, model, UX and simulation settings all belong to private copies.
internal static class Factory
{
    const string Stock="unit_ork_shootaboy_shoota_default";
    const string MeleeBase="wpn_ork_shootaboy_choppa",RifleBase="wpn_ork_shootaboy_shoota",FireBase="wpn_ork_choppaboy_burna";
    internal static volatile bool Active;
    static bool broken;
    static readonly UnitData[] defined=new UnitData[Roster.Count];
    internal static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        foreach(var raw in data._list)if(raw?.TryCast<T>() is T o)yield return o;
    }
    static void Private(SystemDataList src,SystemDataList dst)
    {
        if(src.Pointer==dst.Pointer||src._list.Pointer==dst._list.Pointer)throw new InvalidDataException("Shared component list");
        foreach(var x in src._list)foreach(var y in dst._list)
            if(x.Pointer==y.Pointer)throw new InvalidDataException("Shared component");
    }
    static Tag ArmorClass(Definition d)=>d.Body switch{
        Body.LightInfantry=>Tag.LightInfantry, Body.HeavyInfantry=>Tag.HeavyInfantry,
        Body.Monster=>Tag.Monster, _=>Tag.Infantry
    };
    internal static float Height(Definition d)=>d.Kind switch {
        Kind.Verminking=>8f,Kind.Warlord=>3.85f,Kind.Ogres=>4.9f,Kind.Cannons or Kind.Projectors=>5.8f,
        Kind.GunTeams=>3.05f,Kind.Spears=>2.9f,_=>2.65f
    };

    readonly record struct Efficiency(float Light,float Infantry,float Heavy,float Vehicle,float Monster,float Hero,float Building);
    static Efficiency Against(Definition d,bool far)=>d.Kind switch {
        Kind.Verminking=>new(.89f,1,1.06f,.89f,1.16f,1,.78f),
        Kind.Warlord=>new(1,1,.95f,.36f,.82f,.9f,.36f),
        Kind.Ogres=>new(1,1,.9f,.57f,.9f,.76f,.58f),
        Kind.Cannons when far=>new(1,1,.96f,.62f,.83f,.76f,.48f),
        Kind.Projectors when far=>new(1.18f,1,.72f,.19f,.55f,.53f,.30f),
        Kind.Cannons or Kind.Projectors=>new(1,1,.87f,.47f,.81f,.73f,.39f),
        Kind.GunTeams when far=>new(1.08f,1,.86f,.30f,.7f,.7f,.24f),
        Kind.Spears=>new(.86f,.88f,.8f,.46f,1.42f,.67f,.21f),
        _=>new(1.08f,1,.59f,.12f,.53f,.49f,.13f)
    };
    static UIBalancingData Stats(Definition d)
    {
        var e=Against(d,d.Shoots);
        float power=(d.Shoots?d.Ranged:d.Melee)/60f;
        int Low(float scale)=>(int)(power*scale);
        int High(float scale)=>(int)MathF.Ceiling(power*scale);
        return new UIBalancingData{
            LightInfantryMinDamage=Low(e.Light),LightInfantryMaxDamage=High(e.Light),
            HeavyInfantryMinDamage=Low(e.Heavy),HeavyInfantryMaxDamage=High(e.Heavy),
            VehicleMinDamage=Low(e.Vehicle*.76f),VehicleMaxDamage=High(Math.Min(1,e.Vehicle*1.4f)),
            StructureMinDamage=Low(e.Building),StructureMaxDamage=High(e.Building)
        };
    }
    static WeaponSharedData CreateWeapon(Definition d,bool far)
    {
        bool flame=far&&d.Flame;
        var original=WeaponSharedData.DataByName[!far?MeleeBase:flame?FireBase:RifleBase];
        var w=U.Instantiate(original);
        if(w.SimulationData.Pointer==original.SimulationData.Pointer)throw new InvalidDataException("Shared weapon");
        w._identifier=w.name=far?d.Far:d.Close;
        w._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._cachedCombinedDamageEfficiency=null;
        w.DamageEfficiencies=new();
        w.Extensions|=WeaponExtensionType.DamageEfficiency;
        var e=Against(d,far);
        void Add(Tag tag,float factor)=>w.DamageEfficiencies.Add(new DamageEfficiencyEntry(tag,factor));
        Add(Tag.LightInfantry,e.Light);Add(Tag.Infantry,e.Infantry);Add(Tag.HeavyInfantry,e.Heavy);
        Add(Tag.LightVehicle,Math.Min(1,e.Vehicle*1.4f));Add(Tag.Vehicle,e.Vehicle);Add(Tag.HeavyVehicle,e.Vehicle*.76f);
        Add(Tag.Monster,e.Monster);Add(Tag.Hero,e.Hero);Add(Tag.Structure,e.Building);
        w.MainWeapon=true;w.DamagePerMinute=!flame;
        w.Damage=far?(flame?0:d.Ranged):d.Melee;
        w.ArmorPenetration=far?d.RangedAP:d.MeleeAP;
        w.DisabledInCombatStyle=far?CombatStyle.Melee:CombatStyle.None;
        w.ChargeDuration=w.CooldownDuration=w.CooldownDurationRandomness=0;
        if(!far){
            // Let IV derive contact distance from the squad formation and the target footprint.
            w.MaxRange=w.CombatRangeOverride=-1;
            w.MovingDamageReduction=false;w.UsesShootIntoMeleeFightMultiplier=false;
            w.RangeBasedOnModelCenter=false;w.AttackConeAngle=160;
        }
        if(far){
            w.EnablingState=CombatState.Standing;w.MaxRange=d.Range;w.CombatRangeOverride=-1;
            w.OptimalRange=d.Range*.72f;w.AttackConeAngle=d.Kind==Kind.GunTeams?100:125;
            w.RotateWhileShooting=true;
        }
        if(far){
            // Keep native impact and targeting. Our flipbook takes over the muzzle on our private copy only.
            var visual=U.Instantiate(w.VisualWeapon);
            visual.name="Skaven | "+d.Id;
            visual.ShurikenWeaponEffectConfigs=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KingArt.VisualWeapon.WeaponEffectConfig>(0);
            visual.VFXGraphWeaponEffectConfigs=new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<KingArt.VisualWeapon.WeaponEffectConfig>(0);
            visual._shurikenWeaponEffectConfigs=null;visual._visualEffectWeaponEffects=null;
            w.VisualWeapon=visual;
        }
        if(flame){
            // An enemy-only constant cone. IV scales a native continuous cone per simulation tick.
            w.AreaDamageShape=CombatAreaOfEffect.ShapeType.Cone;
            w.AreaDamageTarget=CombatAreaOfEffect.AffiliationType.Enemies;
            w.AreaDamageConeAngle=Roster.ConeDegrees;w.AreaDamageRadius=d.Range;
            w.LimitAreaRadiusToTarget=false;w.AreaBlastDamage=d.Ranged;
        }
        w.Register();
        var sim=w.SimulationData;
        if(far&&sim.MaxRange!=d.Range)throw new InvalidDataException("Weapon range "+d.Far);
        if(flame&&(sim.AreaOfEffect==null||sim.AreaDamageShape!=CombatAreaOfEffect.ShapeType.Cone||
           sim.AreaDamageTarget!=CombatAreaOfEffect.AffiliationType.Enemies||sim.AreaBlastDamage!=d.Ranged))
            throw new InvalidDataException("Warpfire area");
        return w;
    }

    static void Footsteps(Definition d,ModelData stock,ModelData m)
    {
        // Keep the engine's own movement sound mixer and its single/crowd limits.
        // Do not borrow faction dialogue, pain calls, engine loops or death voices.
        m.Shouts=null;m.SFXAssignment=null;
        try{
            var silent=U.Instantiate(stock.Shouts);
            silent.name=d.Model+" | WH3 battle voices";
            silent.ShoutItems=new();silent.UnmanagedItems=new();silent._shoutLookupTable=new();
            m.Shouts=silent;
            Voices.Register(d,silent);
            // ModelData indexes the serialized _identifier, without the md_ file prefix.
            string model=d.Kind switch {
                Kind.Cannons or Kind.Projectors=>"ork_meganob_kustomshoota",
                Kind.Ogres or Kind.Verminking=>"ork_nob_standard",
                Kind.Spears or Kind.Pusbags or Kind.GunTeams=>"ork_gretchin_knife",
                _=>stock.Identifier
            };
            var sample=ModelData.DataByName.ContainsKey(model)?ModelData.DataByName[model]?.SFXAssignment:null;
            var move=U.Instantiate(sample??stock.SFXAssignment);
            move.name=d.Model+" | movement";
            move.DeathCollection=null;
            move.EngineCollectionSingle=move.EngineCollectionMany=null;
            move.EnterStructureSFX=move.InvulnerabilitySaveCollection=null;
            move.ExitReserveCollections=new();
            m.SFXAssignment=move;
        }catch(Exception e){Msg.LogWarning("Could not prepare footsteps "+d.Id+": "+e.Message);}
    }

    static ModelData Member(Definition d,ModelData stock)
    {
        var m=U.Instantiate(stock);var s=m.SimulationData;
        if(s.Pointer==stock.SimulationData.Pointer)throw new InvalidDataException("Shared model");
        Private(stock.UnitySystemData,m.UnitySystemData);
        m.name=m._identifier=d.Model;m.IsHero=false;m.ShowInArmyPainter=false;
        Footsteps(d,stock,m);m.ShootWhileCharging=false;
        // IV assigns participating members from the native combat director.
        // Keep both data references unchanged. Only the visible puppet is replaced.
        if(m.CombatDirectorConfig==null)throw new InvalidDataException("Melee contacts missing for "+d.Id);
        m.FallbackColliderHeight=Height(d)*.91f;m.FallbackColliderRadius=d.Radius;
        m.Corpses=new();m.FragmentsPrefabs=new();
        m.RunSpeed=m.CombatSpeed=d.Speed;m.ChargeSpeed=d.Speed*1.24f;
        m.MeleeAttackRange=d.Reach;m.ChargeAttackRange=Math.Max(d.Reach+2,10);
        m.HoveredWidth=m.HoveredLenght=2.15f+d.Radius*1.7f;m.VerticalHitPositionOffset=Height(d)*.49f;
        m.VisualMeleeDamagePerMinute=d.Melee;m.VisualRangedDamagePerMinute=d.Ranged;
        s._skirmishOverrides=new SkirmishOverrideCollection();s._maxHealth=d.Health;s._armourOfContempt=0;
        s.BodyRadius=d.Radius;s.BodyMass=d.Body==Body.Monster?15:Math.Max(2,d.Armor+2);
        m.UIBalancingData=Stats(d);
        var systems=m.UnitySystemData;
        var mounts=Find<WeaponData>(systems).ToArray();
        if(mounts.Length!=3)throw new InvalidDataException("Weapon template changed");
        var hand=mounts.Single(w=>w.Name=="Choppa");
        var barrel=mounts.Single(w=>w.Name=="Shoota");
        foreach(var x in mounts)
            if(x.Pointer!=hand.Pointer&&(!d.Shoots||x.Pointer!=barrel.Pointer))
                systems._list.Remove(x.Cast<IAbstractSystemData>());
        hand.SimulationData.Enabled=true;hand.CanBeSharedWithOtherMembers=false;
        hand.SimulationData.AimLeftAngle=hand.SimulationData.AimRightAngle=180;
        hand.WeaponSharedData=CreateWeapon(d,false);
        if(d.Shoots){
            barrel.SimulationData.Enabled=true;barrel.CanBeSharedWithOtherMembers=false;
            barrel.WeaponSharedData=CreateWeapon(d,true);
            // Use the existing socket on the stock skeleton. Once equipped, presentation
            // moves the socket to an animated barrel. Combat never follows a Transform.
            barrel.VisualRangeWeapon=barrel.WeaponSharedData.VisualWeapon;
        }
        m.Register();
        return m;
    }
    static void Configure(Definition d,UnitData u)
    {
        var s=u.SimulationData;
        u._identifier=u.name=d.Unit;u.BaseUnitIdentifier="";u._DisplayName_k__BackingField=d.Title;
        u.ShoutIdentifier="";u.ShoutTags=new();u.AiTags=new();u.SpawnlordTags=new();u.GameplayTags=new();
        string type=d.Body switch{ Body.Monster=>"Type_Monster",Body.HeavyInfantry=>"Type_HeavyInfantry",_=>"Type_Infantry" };
        foreach(string tag in new[]{type,"Flag_Biological",d.Kind is Kind.Pusbags or Kind.Projectors or Kind.GunTeams?"Role_AntiInfantry":"Role_AllRounder"})
            u.GameplayTags.Add(new TypeReference("KingArt.BattleLib.Public.Tag+"+tag+", KingArt.BattleLib.Public"));
        u.VeterancyData=u.VeterancyDataSkirmish=null;
        u.CombatStyleChange=d.Shoots?CombatStyleChange.Allowed:CombatStyleChange.Forbidden;
        s._skirmishOverrides=new SkirmishOverrideCollection();
        s.Faction=Faction.Neutral;s.IsHeroUnit=false;s.Repairable=false;s.CanBeMeleeBound=true;
        s._armor=d.Armor;s._invulnerabilitySave=0;s._rangedCombatRange=d.Range;s.VisionRange=70;
        s.MeleeCombatRange=d.Reach+1.35f;s.RelativeAttackRange=d.Shoots?-3:-4;
        s.RetreatSpeed=d.Speed*1.32f;s._firstDeathHealthPercent=100f*(d.Members-1)/d.Members;
        s.DefaultStyle=d.Shoots?CombatStyle.Ranged:CombatStyle.Melee;s.IsMeleeSpecialist=!d.Shoots;
        s._rating=s.RatingForSkirmish=d.Rating;
        s._requisitionUpkeep=s._powerUpkeep=s._dominionUpkeep=0;
        // No construction, production, upgrade, attachment, tech, or faction-specific abilities.
        var systems=u.UnitySystemData;
        for(int i=systems._list.Count-1;i>=0;i--){
            var raw=systems._list[i];
            if(raw.TryCast<KingArt.Data.CombatData>()==null&&raw.TryCast<PopulationCostOptionData>()==null&&
               raw.TryCast<UpgradeSlotsData>()==null&&raw.TryCast<UIEntityData>()==null)systems._list.RemoveAt(i);
        }
        var donor=UnitData.DataByName[Stock].UnitySystemData;
        var combat=Find<KingArt.Data.CombatData>(systems).Single().SimulationData;
        if(combat.Pointer==Find<KingArt.Data.CombatData>(donor).Single().SimulationData.Pointer)
            throw new InvalidDataException("Shared combat profile");
        combat.Tag=ArmorClass(d);
        if(d.Body==Body.Monster)combat.Size=DamageModel.ModelSize.Big;
        var pop=Find<PopulationCostOptionData>(systems).Single().SimulationData;
        if(pop.Pointer==Find<PopulationCostOptionData>(donor).Single().SimulationData.Pointer)
            throw new InvalidDataException("Shared population profile");
        pop._amount=d.Pop;pop._skirmishOverrides=new SkirmishOverrideCollection();
        Find<UpgradeSlotsData>(systems).Single().UpgradeSlots=new UpgradeSlotList();
        var ui=Find<UIEntityData>(systems).Single();
        var original=Find<UIEntityData>(donor).Single();
        if(ui.GridElementsNew.Pointer==original.GridElementsNew.Pointer||ui.GridElementsNew._list.Pointer==original.GridElementsNew._list.Pointer)
            throw new InvalidDataException("Shared order grid");
        for(int k=0;k<ui.GridElementsNew._list.Count;k++)
            if(ui.GridElementsNew._list[k].Orders._list.Pointer==original.GridElementsNew._list[k].Orders._list.Pointer)
                throw new InvalidDataException("Shared menu");
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=ui.LocaKeyProfileOverride=d.Unit;
        ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=ui._cachedLocaKeyProfileName=null;
        ui.SubFactionOverrides=new();ui.HealthBarVerticalOffset=Height(d);ui.MarkerVerticalOffset=Height(d)+.45f;
        ui.CardIdentifier=ui.CardSquareIdentifier=ui.CutOutImageIdentifier=d.Face;
        foreach(var cell in ui.GridElementsNew._list)for(int i=cell.Orders._list.Count-1;i>=0;i--)
            if(cell.Orders._list[i].TryCast<ExecuteAbilityOrder>()!=null)cell.Orders._list.RemoveAt(i);
    }


    static void Define(Definition d)
    {
        var src=UnitData.DataByName[Stock];var u=U.Instantiate(src);
        if(u.SimulationData.Pointer==src.SimulationData.Pointer||src.Models[0].Pointer==u.Models[0].Pointer)
            throw new InvalidDataException("Unit sharing");
        Private(src.UnitySystemData,u.UnitySystemData);
        Configure(d,u);
        u.Models[0].Model=Member(d,src.Models[0].Model);u.Models[0].Amount=d.Members;
        u.Register();
        defined[d.Index]=u;
        if(src.Faction!=Faction.Ork||src.Models.Count!=1||src.Models[0].Amount!=10||
           src.Models[0].Model.SimulationData.MaxHealth!=120||Find<WeaponData>(src.Models[0].Model.UnitySystemData).Count()!=3)
            throw new InvalidDataException("Donor integrity");
        Check(d);
        Info($"Registered {d.Unit} faction={u.Faction} squad={d.Members} HP={u.SimulationData.GetMaxHealth()} armor={d.Armor} tag={Find<KingArt.Data.CombatData>(u.UnitySystemData).Single().SimulationData.Tag} loadout={d.Close} { (d.Shoots?d.Far:"") }");
    }
    internal static void Check(Definition d)
    {
        var u=defined[d.Index];
        if(u==null||!UnitSimulationData.HasEntry(d.Unit)||UnitData.DataByName[d.Unit].Pointer!=u.Pointer)
            throw new InvalidDataException("Name collision "+d.Unit);
        var s=u.SimulationData;
        if(u.Faction!=Faction.Neutral||s.Faction!=Faction.Neutral||s.IsHeroUnit||s.Repairable||
            u.AiTags.Count!=0||u.SpawnlordTags.Count!=0||!string.IsNullOrEmpty(u.BaseUnitIdentifier)||
            s.GetMaxHealth()!=d.Total||WeaponSimulationData.AllEntries(d.Model).Count!=(d.Shoots?2:1)||
            s.GetDefaultModelIdentifier()!=d.Model||u.Models[0].Model.ShowInArmyPainter||u.Models[0].Model.CombatDirectorConfig==null||
            s.Armor!=d.Armor||u.UnitySystemData._list.Count!=4||s.DefaultStyle!=(d.Shoots?CombatStyle.Ranged:CombatStyle.Melee))
            throw new InvalidDataException("Neutral validation "+d.Unit);
    }
    internal static void Start()
    {
        if(broken)throw new InvalidOperationException("Prior registration error");
        try{
            Roster.Check();
            foreach(var id in new[]{MeleeBase,RifleBase,FireBase})
                if(!WeaponSharedData.TryGetData(id,out var w)||w==null)throw new InvalidDataException("Missing template "+id);
            foreach(var d in Roster.All){
                if(UnitSimulationData.HasEntry(d.Unit))Check(d);
                else if(ModelSimulationData.HasEntry(d.Model)||WeaponSharedData.TryGetData(d.Close,out _)||(d.Shoots&&WeaponSharedData.TryGetData(d.Far,out _)))
                    throw new InvalidDataException("Duplicate weapon "+d.Unit);
            }
            foreach(var d in Roster.All)if(!UnitSimulationData.HasEntry(d.Unit))Define(d);
            Active=true;
            Info("Checked 8 neutral units, no attached production or hero options");
        }catch{broken=true;throw;}
        try{Garage.Begin();}catch(Exception e){Msg.LogWarning("Keeping stock puppets: "+e.Message);}
    }
    internal static void Stop()
    {
        Active=false;
        Fleet.Clear();Portrait.Clear();Garage.Clear();
    }
}
