using Assets.Code.Data.EntityOrders;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Upgrades;
using KingArt.ListWrapper;
using Tag=KingArt.BattleLib.Combat.DamageModel.DamageModelTag;
using TypeReference=Rotorz.Games.Reflection.TypeReference;
namespace KhorneUnits;

// All damage, pathing, entity lifetime and individual casualties stay in the native simulation.
// Neither this class nor the weapon definitions depend on the availability of the art files.
static class Factory
{
    internal const string InfBase="unit_ork_choppaboy_choppa_default";
    internal static volatile bool Active;
    internal static int[] Seats=Array.Empty<int>();
    static readonly UnitData[] defined=new UnitData[3];
    static bool broken;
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
    static WeaponSharedData Weapon(WeaponSharedData source,Kind k)
    {
        var w=U.Instantiate(source);
        if(w.SimulationData.Pointer==source.SimulationData.Pointer)throw new InvalidDataException("Weapon sharing");
        w.name=w._identifier=k.Weapon;
        w._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        w.SimulationData._cachedCombinedDamageEfficiency=null;
        w.DamageEfficiencies=new();
        w.Extensions|=WeaponExtensionType.DamageEfficiency;
        void Add(Tag tag,float value)=>w.DamageEfficiencies.Add(new DamageEfficiencyEntry(tag,value));
        Add(Tag.LightInfantry,1);Add(Tag.Infantry,1);Add(Tag.HeavyInfantry,k.VsHeavy);
        Add(Tag.LightVehicle,Math.Min(1,k.VsVehicles*1.3f));Add(Tag.Vehicle,k.VsVehicles);Add(Tag.HeavyVehicle,k.VsVehicles*.8f);
        Add(Tag.Hero,k.Giant?1:.78f);Add(Tag.Monster,k.Giant?1:.65f);Add(Tag.Structure,k.VsBuildings);
        w.Damage=k.Dps*60;w.DamagePerMinute=true;w.ArmorPenetration=k.Penetration;
        w.AttackConeAngle=k.Giant?170:145;w.CooldownDurationRandomness=0;
        w.MainWeapon=true;w.DisabledInCombatStyle=CombatStyle.None;
        w.UsesShootIntoMeleeFightMultiplier=false;
        w.MovingDamageReduction=false;
        w.RangeBasedOnModelCenter=false;
        w.MaxRange=w.CombatRangeOverride=k.Giant?9.5f:6;
        w.Register();
        return w;
    }
    static UIBalancingData Stats(Kind k)
    {
        int d=k.Dps;
        return new UIBalancingData{
            LightInfantryMinDamage=d,LightInfantryMaxDamage=d,
            HeavyInfantryMinDamage=(int)(d*k.VsHeavy),HeavyInfantryMaxDamage=(int)MathF.Ceiling(d*k.VsHeavy),
            VehicleMinDamage=(int)(d*k.VsVehicles*.8f),VehicleMaxDamage=(int)MathF.Ceiling(d*Math.Min(1,k.VsVehicles*1.3f)),
            StructureMinDamage=(int)(d*k.VsBuildings),StructureMaxDamage=(int)MathF.Ceiling(d*k.VsBuildings)};
    }
    static void Weapons(Kind k,SystemDataList systems,SystemDataList original)
    {
        var mounts=Find<WeaponData>(systems).ToArray();
        if(mounts.Length!=2)throw new InvalidDataException("Weapon template changed");
        var main=mounts.Single(w=>w.Name=="Choppa");
        if(Find<WeaponData>(original).Any(x=>x.SimulationData.Pointer==main.SimulationData.Pointer))
            throw new InvalidDataException("Shared weapon mount");
        foreach(var m in mounts)if(m.Pointer!=main.Pointer)systems._list.Remove(m.Cast<IAbstractSystemData>());
        main.SimulationData.AimLeftAngle=main.SimulationData.AimRightAngle=180;
        main.SimulationData.MountDirection=0;
        main.WeaponSharedData=Weapon(main.WeaponSharedData,k);
        main.SimulationData.Enabled=true;main.CanBeSharedWithOtherMembers=false;
    }
    static void Infantry(Kind k,UnitData src,UnitData u)
    {
        var stock=src.Models[0].Model;var m=U.Instantiate(stock);var s=m.SimulationData;
        if(s.Pointer==stock.SimulationData.Pointer||src.Models[0].Pointer==u.Models[0].Pointer)
            throw new InvalidDataException("Infantry template shared");
        Private(stock.UnitySystemData,m.UnitySystemData);
        m.name=m._identifier=k.Body;m.IsHero=false;m.ShowInArmyPainter=false;
        m.Shouts=null;m.SFXAssignment=null;m.ShootWhileCharging=false;
        // The native combat director supplies individual melee contacts, including
        // contacts against walkers. Its configuration is read-only. Replace the
        // presentation in Fleet, including synchronized actors and death reactions.
        if(m.CombatDirectorConfig==null)throw new InvalidDataException("Missing native melee contact data");
        m.Corpses=new();m.FragmentsPrefabs=new();
        m.RunSpeed=m.CombatSpeed=k.Speed;m.ChargeSpeed=k.Speed*1.42f;
        m.VisualMeleeDamagePerMinute=k.Dps*60;m.VisualRangedDamagePerMinute=0;
        m.HoveredWidth=m.HoveredLenght=k.Giant?7.5f:3.25f;m.VerticalHitPositionOffset=k.Giant?4.2f:1.45f;
        if(k.Giant){m.MeleeAttackRange=8.15f;m.ChargeAttackRange=11.5f;}
        s._skirmishOverrides=new SkirmishOverrideCollection();s._maxHealth=k.Health;s._armourOfContempt=0;
        s.BodyRadius=k.Giant?2.4f:k.Index==1?.87f:.72f;s.BodyMass=k.Giant?32:k.Index==1?5:3;
        m.UIBalancingData=Stats(k);Weapons(k,m.UnitySystemData,stock.UnitySystemData);
        u.Models[0].Model=m;u.Models[0].Amount=k.Members;
        m.Register();
    }
    static void Configure(Kind k,UnitData u)
    {
        var s=u.SimulationData;
        u.name=u._identifier=k.Key;u.BaseUnitIdentifier="";u._DisplayName_k__BackingField=k.Name;
        u.ShoutIdentifier="";u.ShoutTags=new();u.AiTags=new();u.SpawnlordTags=new();u.GameplayTags=new();
        string type=k.Giant?"Type_Monster":k.Index==1?"Type_HeavyInfantry":"Type_Infantry";
        foreach(string tag in new[]{type,"Flag_Biological","Role_AllRounder"})
            u.GameplayTags.Add(new TypeReference("KingArt.BattleLib.Public.Tag+"+tag+", KingArt.BattleLib.Public"));
        u.VeterancyData=u.VeterancyDataSkirmish=null;u.CombatStyleChange=CombatStyleChange.Forbidden;
        s._skirmishOverrides=new SkirmishOverrideCollection();
        s.Faction=Faction.Neutral;s.IsHeroUnit=false;s.Repairable=false;s.CanBeMeleeBound=true;
        s._armor=k.Armour;s._invulnerabilitySave=0;s._rangedCombatRange=k.Giant?4:0;s.VisionRange=70;
        s.MeleeCombatRange=k.Giant?9.5f:6;s.RelativeAttackRange=k.Giant?-4:-5;
        s.RetreatSpeed=k.Giant?k.Speed:7.5f;
        s._firstDeathHealthPercent=100f*(k.Members-1)/k.Members;
        s.DefaultStyle=CombatStyle.Melee;s.IsMeleeSpecialist=true;s._rating=s.RatingForSkirmish=k.Giant?38:10;
        s._requisitionUpkeep=s._powerUpkeep=s._dominionUpkeep=0;
        var systems=u.UnitySystemData;
        // Whitelist only a combat controller, population, empty upgrades and private UI.
        for(int i=systems._list.Count-1;i>=0;i--)
        {
            var raw=systems._list[i];
            if(raw.TryCast<KingArt.Data.CombatData>()==null&&raw.TryCast<PopulationCostOptionData>()==null&&
               raw.TryCast<UpgradeSlotsData>()==null&&raw.TryCast<UIEntityData>()==null)systems._list.RemoveAt(i);
        }
        var donor=UnitData.DataByName[InfBase].UnitySystemData;
        var combat=Find<KingArt.Data.CombatData>(systems).Single().SimulationData;
        if(combat.Pointer==Find<KingArt.Data.CombatData>(donor).Single().SimulationData.Pointer)
            throw new InvalidDataException("Shared combat classification");
        combat.Tag=k.Giant?Tag.Monster:k.Index==1?Tag.HeavyInfantry:Tag.Infantry;
        if(k.Giant)combat.Size=DamageModel.ModelSize.Big;
        var pop=Find<PopulationCostOptionData>(systems).Single().SimulationData;
        if(pop.Pointer==Find<PopulationCostOptionData>(donor).Single().SimulationData.Pointer)
            throw new InvalidDataException("Shared population definition");
        pop._amount=0;pop._skirmishOverrides=new SkirmishOverrideCollection();
        Find<UpgradeSlotsData>(systems).Single().UpgradeSlots=new UpgradeSlotList();
        var ui=Find<UIEntityData>(systems).Single();
        var native=Find<UIEntityData>(donor).Single();
        var grid=ui.GridElementsNew._list;
        var original=native.GridElementsNew._list;
        if(grid.Pointer==original.Pointer||grid.Count!=original.Count)throw new InvalidDataException("Shared order grid");
        for(int i=0;i<grid.Count;i++)
            if(grid[i].Orders._list.Pointer==original[i].Orders._list.Pointer)
                throw new InvalidDataException("Shared order menu");
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=ui.LocaKeyProfileOverride=k.Key;
        ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
        ui.SubFactionOverrides=new();ui.HealthBarVerticalOffset=k.Height;ui.MarkerVerticalOffset=k.Height+.4f;
        ui.CardIdentifier=ui.CardSquareIdentifier=ui.CutOutImageIdentifier=k.Portrait;
        foreach(var cell in ui.GridElementsNew._list)
            for(int i=cell.Orders._list.Count-1;i>=0;i--)
                if(cell.Orders._list[i].TryCast<ExecuteAbilityOrder>()!=null)cell.Orders._list.RemoveAt(i);
    }
    static void Define(Kind k)
    {
        var src=UnitData.DataByName[InfBase];
        var u=U.Instantiate(src);
        if(u.SimulationData.Pointer==src.SimulationData.Pointer)throw new InvalidDataException("Unit sharing");
        Private(src.UnitySystemData,u.UnitySystemData);
        Configure(k,u);
        Infantry(k,src,u);
        u.Register();
        defined[k.Index]=u;
        if(src.Faction==Faction.Neutral||src.Models.Count!=1||src.Models[0].Amount!=10||
            src.Models[0].Model.SimulationData.MaxHealth!=140||src.Models[0].Model.Identifier==k.Body||
            Find<WeaponData>(src.Models[0].Model.UnitySystemData).Count()!=2)
            throw new InvalidDataException("Native template changed");
        Check(k);
        Info($"Registered {k.Key} faction={u.Faction} count={k.Members} HP={u.SimulationData.GetMaxHealth()} armor={k.Armour} tag={Find<KingArt.Data.CombatData>(u.UnitySystemData).Single().SimulationData.Tag} melee={k.Weapon}");
    }
    internal static void Check(Kind k)
    {
        var u=defined[k.Index];
        if(u==null||!UnitSimulationData.HasEntry(k.Key)||UnitData.DataByName[k.Key].Pointer!=u.Pointer)
            throw new InvalidDataException("Name collision: "+k.Key);
        var s=u.SimulationData;
        if(u.Faction!=Faction.Neutral||s.Faction!=Faction.Neutral||s.IsHeroUnit||s.Repairable||
            u.AiTags.Count!=0||u.SpawnlordTags.Count!=0||!string.IsNullOrEmpty(u.BaseUnitIdentifier)||
            s.GetMaxHealth()!=k.Total||WeaponSimulationData.AllEntries(k.Body).Count!=1||
            s.GetDefaultModelIdentifier()!=k.Body||u.Models[0].Model.ShowInArmyPainter||
            u.Models[0].Model.CombatDirectorConfig==null)
            throw new InvalidDataException("Neutral validation "+k.Key);
    }
    internal static void Start(int[] seats)
    {
        if(broken)throw new InvalidOperationException("Prior registration error");
        try
        {
            foreach(var k in Roster.All)
            {
                if(Roster.ByBody(k.Body)!=k||Roster.ByKey(k.Key)!=k)throw new InvalidDataException("Bad key "+k.Body);
                if(UnitSimulationData.HasEntry(k.Key))Check(k);
                else if(WeaponSharedData.TryGetData(k.Weapon,out _))throw new InvalidDataException("Duplicate weapon "+k.Weapon);
            }
            foreach(var k in Roster.All)if(!UnitSimulationData.HasEntry(k.Key))Define(k);
            Seats=seats;Active=true;
        }
        catch{broken=true;throw;}
    }
    internal static void Stop(){Active=false;Seats=Array.Empty<int>();Fleet.Clear();Portrait.Clear();}
}
