using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using HarmonyLib;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Data;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Factions;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.GameLib;
using KingArt.Data;
using KingArt.ListWrapper;
using UnityEngine;
using U=UnityEngine.Object;

namespace MekGunz;
[BepInPlugin("local.orks.mekgunz","Mek Gunz","2.1.10")]
public sealed class Plugin:BasePlugin
{
    internal static ManualLogSource Msg;
    internal static string Folder=>Path.Combine(Paths.PluginPath,"MekGunz");

    static bool bound;
    public override void Load()
    {
        Msg=Log;
        Log.LogInfo("Waiting for Coop Gate Compat.");
    }
    public static void Bind()
    {
        if(bound)return;
        if(Msg==null)throw new InvalidOperationException("Unit module not loaded");
        var hooks=new Harmony("local.orks.coop.MekGunz");
        var types=typeof(Plugin).Assembly.GetTypes().Where(t=>t.IsDefined(typeof(HarmonyPatch),false))
            .OrderBy(t=>t.FullName,StringComparer.Ordinal).ToArray();
        foreach(var t in types)hooks.CreateClassProcessor(t).Patch();
        bound=true;
        Msg.LogInfo($"Bound {types.Length} battle callbacks.");
    }
    public static void StartBattle()=>Factory.Start();
    public static void StopBattle()=>Factory.Stop();
}

static class Factory
{
    internal const string Yard="bdg_ork_production3_s1",Unit="unit_ork_mekgunz_kustom_default",
        Vehicle="ork_mekgunz_kustom", Cannon="wpn_ork_mekgunz_kustommegakannon",Title="技霸枪";
    const string Light="unit_ork_deffdread_bigshoota_default",Stock="wpn_bdg_ork_mekgun_kustommegakannon";
    const int CartHealth=2700, Blast=58;
    static UnitData cart;
    static VehicleData drive;
    static WeaponSharedData gun;
    static StructureData yard;
    static UnitBuildOptionData build;
    internal static volatile bool Active;
    static IEnumerable<T> Find<T>(SystemDataList data) where T:Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase{
        foreach(var item in data._list){var part=item?.TryCast<T>();if(part!=null)yield return part;}
    }
    static void Define()
    {
        // Borrow only a small ground vehicle's native controllers. No heavy tank dependency.
        var src=UnitData.DataByName[Light];
        var vs=src.Vehicles[0].Vehicle;
        var u=U.Instantiate(src);var v=U.Instantiate(vs);
        if(u.SimulationData.Pointer==src.SimulationData.Pointer || u.Vehicles[0].Pointer==src.Vehicles[0].Pointer ||
           v.SimulationData.Pointer==vs.SimulationData.Pointer || v.UnitySystemData.Pointer==vs.UnitySystemData.Pointer ||
           u.UnitySystemData.Pointer==src.UnitySystemData.Pointer)throw new InvalidOperationException("Shallow vehicle copy");
        u._identifier=u.name=Unit;v._identifier=v.name=Vehicle;u.Vehicles[0].Vehicle=v;
        var s=v.SimulationData;s._skirmishOverrides=new SkirmishOverrideCollection();
        s.BodyLength=4.75f;s.BodyWidth=4.2f;s.BodyMass=10f;s.BodyToSpacing=1.3f;
        s.MotionSpeed=10.5f;s.RotationSpeed=120f;s.IsImmobile=false;s._maxHealth=CartHealth;
        // Don't display the twin-shoota walker ratings on a single, slow-firing gun.
        v.UIBalancingData=new UIBalancingData{
            LightInfantryMinDamage=42,LightInfantryMaxDamage=100,HeavyInfantryMinDamage=50,HeavyInfantryMaxDamage=95,
            VehicleMinDamage=48,VehicleMaxDamage=58,StructureMinDamage=48,StructureMaxDamage=58};
        v.HoveredWidth=5.4f;v.HoveredHeight=5.8f;v.VerticalHitPositionOffset=2.05f;
        v.FallbackColliderCenter=new Vector3(0,1.92f,-.15f);v.FallbackColliderSize=new Vector3(4.32f,3.78f,4.9f);
        var us=u.SimulationData;us._skirmishOverrides=new SkirmishOverrideCollection();
        us._armor=3;us.IsMeleeSpecialist=false;us.DefaultStyle=KingArt.BattleLib.Combat.CombatStyle.Ranged;
        us._rangedCombatRange=65;us.RetreatSpeed=10.5f;us._requisitionUpkeep=34;us.RatingForSkirmish=10;
        var pop=Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
        pop._amount=5;
        var ui=Find<UIEntityData>(u.UnitySystemData).Single();
        ui.LocaKeyNameOverride=ui.LocaKeyDescriptionOverride=ui.LocaKeyRoleOverride=Unit;
        ui._cachedLocaKeyName=ui._cachedLocaKeyDescription=ui._cachedLocaKeyRole=null;
        ui.CardIdentifier=ui.CardSquareIdentifier="UnitCardSpriteAtlas$$con_ork_mekgun";
        ui.SubFactionOverrides?.Clear();ui.MainIcon="IngameHUDAtlas$$Generic_Icon_EnergyBlast";
        ui.HealthBarVerticalOffset=4.38f;
        Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots._list.Clear();
        // Keep the left aiming channel/socket so the game's ranged VFX pipeline remains intact.
        var mounts=Find<WeaponData>(v.UnitySystemData).ToArray();
        var w=mounts.Single(a=>a.Name=="Big Shoota L");
        foreach(var other in mounts)if(other.Pointer!=w.Pointer)v.UnitySystemData._list.Remove(other.Cast<IAbstractSystemData>());
        var original=WeaponSharedData.DataByName[Stock];
        gun=U.Instantiate(original);
        // The structure and the mobile gun need separate rounds. The blast
        // radius, AP and target efficiency table are inherited unchanged.
        var shell=U.Instantiate(original.Projectile);
        if(gun.SimulationData.Pointer==original.SimulationData.Pointer ||
           shell.SimulationData.Pointer==original.Projectile.SimulationData.Pointer)
            throw new InvalidOperationException("Shared cannon or projectile");
        shell.name=shell._identifier="prjctl_ork_mekgunz_kustommegakannon";
        shell.SimulationData._skirmishOverrides=new SkirmishOverrideCollection();
        shell.SimulationData._blastDamage=Blast;
        shell.Register();
        gun._identifier=gun.name=Cannon;gun.MainWeapon=true;gun.Projectile=shell;gun.Register();
        w.Name="Kustom Mega-Kannon";w.WeaponSharedData=gun;w.VisualRangeWeapon=gun.VisualWeapon;
        var aim=w.SimulationData;aim.X=aim.Y=aim.MountDirection=0;aim.Enabled=true;
        aim.AimLeftAngle=aim.AimRightAngle=12;aim.AimUpAngle=10;aim.AimDownAngle=5;
        if(Find<WeaponData>(vs.UnitySystemData).Count()!=mounts.Length || vs.SimulationData._maxHealth==CartHealth ||
           gun.SimulationData.ProjectileIdentifier!=shell.Identifier || shell.SimulationData.BlastDamage!=Blast ||
           src.Vehicles[0].Vehicle.Pointer!=vs.Pointer || original.MainWeapon)throw new Exception("Non-isolated stock data");
        v.Register();u.Register();
        if(!UnitSimulationData.HasEntry(Unit)||!VehicleSimulationData.HasEntry(Vehicle)||
           u.SimulationData.Vehicles[0].VehicleDataIdentifier!=Vehicle||WeaponSimulationData.AllEntries(Vehicle).Count!=1||
           w.SimulationData.WeaponSharedIdentifier!=Cannon)throw new Exception("Mek Gunz data registration failed");
        drive=v;cart=u;
        Plugin.Msg.LogInfo($"New light cart {Unit}, {s.MaxHealth} HP, armor {us.Armor}, speed {s.MotionSpeed}, pop {pop.Amount}, weapon {w.SimulationData.WeaponSharedIdentifier}, projectile {gun.SimulationData.ProjectileIdentifier}");
    }
    internal static void Start()
    {
        if(Active)throw new InvalidOperationException("Mek production already active");
        if(cart==null || !UnitSimulationData.HasEntry(Unit))Define();
        yard=StructureData.DataByName[Yard];
        if(Find<UnitBuildOptionData>(yard.UnitySystemData).Any(b=>b.UnitIdentifier==Unit))
            throw new InvalidOperationException("Duplicate Mek build option");
        var src=Find<UnitBuildOptionData>(yard.UnitySystemData).Single(b=>b.UnitIdentifier==Light);
        var option=src.MemberwiseClone().Cast<UnitBuildOptionData>();
        var sim=src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();option.SimulationData=sim;
        option.Id="d38e735f-0a60-4b0d-bfee-7a9be1f820cb";
        option.Unit=cart;sim.UnitIdentifier=Unit;
        option.AlwaysHide=option.HideIfConditionsFail=sim.SpawnsBuildingInsteadOfUnit=false;
        sim._skirmishOverrides=new SkirmishOverrideCollection();
        sim._buildTime=18f;sim._cachedCombinedBuildCost=null;
        sim._buildCost=new ResourceCost[]{new(ResourceType.Requisition,300),new(ResourceType.Power,35),new(ResourceType.Waaagh,20)};
        if(option.UnitIdentifier!=Unit || src.UnitIdentifier!=Light)throw new InvalidOperationException("Bad build option");
        int n=UnitBuildOptionSimulationData.AllEntries(Yard).Count;
        build=option;Active=true;
        yard.UnitySystemData._list.Add(option.Cast<IAbstractSystemData>());
        option.Register(yard.SimulationData.SystemData,Yard);
        sim.SpawnsBuildingInsteadOfUnit=false;
        if(UnitBuildOptionSimulationData.AllEntries(Yard).Count==n)sim.Register(Yard);
        if(UnitBuildOptionSimulationData.AllEntries(Yard).Count!=n+1)throw new Exception("Production count mismatch");
        Plugin.Msg.LogInfo($"{Yard} build options {n} -> {n+1}, {sim.BuildTime}s. {sim.BuildCost.Length} resources");
    }
    internal static void Stop(){
        if(!Active)return;
        Active=false;
        try{
            yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
            yard.SimulationData.SystemData.Remove(build.SimulationData);
            UnitBuildOptionSimulationData.DataByOwner.Remove(Yard,build.SimulationData);
            UnitBuildOptionData.DataByIdentifier.Remove(Yard,build);
            Plugin.Msg.LogInfo("Scrap yard restored: "+UnitBuildOptionSimulationData.AllEntries(Yard).Count);
        }finally{
            build=null;yard=null;Menu.Reset();
            try{Fleet.Clear();}catch(Exception e){Plugin.Msg.LogWarning("Cart cleanup: "+e);}
        }
    }
}
[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager),"LocalizeString")]
static class Text
{
    static bool Prefix(string __0,ref string __result){
        if(!Factory.Active||__0==null||!__0.StartsWith(Factory.Unit+"_",StringComparison.Ordinal))return true;
        __result=__0 switch{
            Factory.Unit+"_description"=>"地精驾驶的四轮轻型战车，搭载一门射程 65 的定制巨型炮。正面瞄准，开火后迅速转移。装甲薄，避免近战。",
            Factory.Unit+"_role"=>"轻型火力支援车",
            _=>Factory.Title
        };
        return false;
    }
}
[HarmonyPatch(typeof(ProductionSystem),nameof(ProductionSystem.RegisterProducer))]
static class Register
{
    static void Postfix(ProductionSystem __instance,int __0,string __1,BattleSlotId __2,UnitBuildOptionSimulationData __3){
        if(!Factory.Active||__3==null||__3.UnitIdentifier!=Factory.Unit)return;
        try{
            if(__instance.IsProductionProvider(__0,out var prod)&&__instance.TryGetProductionOptionModelId(prod,Factory.Unit,out var id)){
                var model=__instance.GetProductionOption(id);
                Plugin.Msg.LogInfo($"Scrap yard {__0} {__1} option {model.Identifier} {model.Status} costs {model.BuildCosts.Count}");
            }
        }catch(Exception e){Plugin.Msg.LogWarning(e);}
    }
}
[HarmonyPatch(typeof(ProductionModuleViewModel),nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class Menu
{
    static int reported=-1;
    internal static void Reset()=>reported=-1;
    static void Postfix(ProductionModuleViewModel __instance){
        if(!Factory.Active||__instance._selectedStructureData?.Identifier!=Factory.Yard)return;
        try{
            var list=__instance.ProductionUnits;
            for(int i=0;i<list.Count;i++){
                var b=list[i].TryCast<ProductionUnitsViewModel>();
                if(b==null||(b.Identifier!=Factory.Unit && b.ProductionOptionActor?.Identifier!=Factory.Unit))continue;
                b.Title=b.ToolTipTitle=b._tooltipTitle=Factory.Title;
                if(reported!=__instance._currentlySelectedStructureEntityId){
                    reported=__instance._currentlySelectedStructureEntityId;
                    Plugin.Msg.LogInfo($"Mek Gunz button {i+1}/{list.Count}, valid={b._validUnit}, locked={b.IsLocked}");
                }
            }
        }catch(Exception e){Plugin.Msg.LogWarning(e);}
    }
}
