global using BepInEx;
global using HarmonyLib;
global using KingArt.GameCore;
global using KingArt.GameLib;
global using KingArt.BattleLib.Config;
global using KingArt.BattleLib;
global using KingArt.BattleLib.Data;
global using KingArt.BattleLib.Combat;
global using KingArt.Data;
global using Assets.Code;
global using UnityEngine;
global using U = UnityEngine.Object;
global using static Solaria.Plugin;
using BepInEx.Unity.IL2CPP;
using KingArt.BattleLib.Data.Overrides;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.Resources;
using KingArt.BattleLib.Upgrades;
using KingArt.BattleLib.Factions;
using KingArt.ListWrapper;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.Application;
using Assets.Code.GameSetup;
using KingArt.OnlineServices.ClientApi.SignalR.Data;
using Interval = KingArt.BattleLib.Data.WeaponSharedSimulationData.BurstIntervalEntry;

namespace Solaria;

[BepInPlugin(Id, "Imperial Knight Solaria", "1.1.10")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin : BasePlugin
{
    internal const string Id = "local.spm.solaria";
    internal const string Title = "帝国骑士·索拉利亚";
    internal const string UnitKey = "unit_spm_solaria_default", VehicleKey = "spm_solaria";
    internal const string Stock = "unit_spm_dreadnoughtrdm_onsgatling_default", HQ = "bdg_spm_hq_s1";
    internal const string NativeOption = "unit_spm_infiltrat_boltcarbine_default";
    internal const string Right = "wpn_spm_solaria_avenger_r", Left = "wpn_spm_solaria_avenger_l";
    internal const string Pod = "wpn_spm_solaria_ironstorm", Ironstorm = "abi_spm_solaria_ironstorm";
    internal const string Barrage = "abi_spm_solaria_barrage", Heat = "abi_spm_solaria_heat";
    internal static string Folder => Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
    internal static BepInEx.Logging.ManualLogSource Msg;
    internal static void Info(object item) => Msg.LogInfo(item);
    static string starting;
    Harmony hooks;

    static bool Friends(GameSetupConfig cfg)
    {
        if (cfg == null || cfg.SetupType != GameSetupType.Multiplayer || cfg.IsRankedGame) return false;
        var scenario = cfg.Scenario;
        var lobby = cfg.KaosManager?.Lobby?.Settings;
        return scenario != null && lobby != null && Policy.Lobby(scenario.Identifier, (int)scenario.ScenarioType,
            cfg.IsMultiplayer, cfg.IsRankedGame,
            lobby.Type == LobbyType.Multiplayer && lobby.Visibility == LobbyVisibility.Private);
    }

    // The lobby may be disposed between OnGameStarted and Game.SetupBattle.
    static void Capture(GameSetupService __instance)
    {
        Forget();
        try
        {
            var cfg = __instance.CurrentSetup;
            if (Friends(cfg)) starting = cfg.Scenario.Identifier;
        }
        catch (Exception e) { Msg.LogWarning(e); }
    }

    static void Forget() => starting = null;
    static void End() { Forget(); Factory.Stop(); }

    static void Prepare(ScenarioConfig __1, BattlefieldConfig __2, BattleSetup __4, bool __5, bool __6)
    {
        string confirmed = starting;
        Forget();
        try
        {
            Factory.Stop();
            if (__4 == null) return;
            int modes = (int)__4.ScenarioModes;
            if (Policy.Network(modes, __5))
            {
                var cfg = ServiceLocator.GetService<GameSetupService>()?.CurrentSetup;
                if (cfg != null && (cfg.KaosManager?.Lobby?.Settings != null ||
                    cfg.SetupType != GameSetupType.Multiplayer || cfg.IsRankedGame || cfg.Scenario?.Identifier != confirmed))
                    confirmed = Friends(cfg) ? cfg.Scenario.Identifier : null;
                if (__6) confirmed = null;
            }
            if (!Policy.Allowed(__1?.Identifier, __2?.Identifier, modes, __5, confirmed)) return;
            // All slots use the same HQ definition. Append once, independent of
            // the local faction, hero selection, render state and slot order.
            var seats = new SortedSet<int>();
            foreach (var slot in __4.Slots)
                if (slot.ChosenFaction == Faction.SpaceMarine) seats.Add((int)slot.BattleSlotId);
            if (seats.Count == 0) return;
            Info($"SPM slots {string.Join(",", seats)} on {__1.Identifier}");
#if DEBUG
            if (!__5 && modes == 9 && File.Exists(Path.Combine(Folder, "trial.done")))
            {
                int start = UnitBuildOptionSimulationData.AllEntries(HQ).Count;
                Factory.Start(seats.ToArray());
                Factory.Stop();
                if (UnitBuildOptionSimulationData.AllEntries(HQ).Count != start)
                    throw new InvalidOperationException("HQ rollback failed");
                Info("HQ registration cycle clean");
            }
#endif
            Factory.Start(seats.ToArray());
        }
        catch (Exception e) { Msg.LogError(e); Factory.Stop(); }
    }

    public override void Load()
    {
        Msg = Log;
        string path = Path.Combine(Paths.GameRootPath, "..", "version.txt");
        if (!File.Exists(path) || !File.ReadAllText(path).TrimStart().StartsWith("7153.120364.", StringComparison.Ordinal))
        {
            Msg.LogWarning("Imperial Knight Solaria inactive: expected 7153.120364");
            return;
        }
        hooks = new Harmony(Id);
        try
        {
            hooks.PatchAll(typeof(Plugin).Assembly);
            void Hook(Type t, string name, string method, int order = Priority.Normal)
            {
                var m = AccessTools.Method(t, name) ?? throw new MissingMethodException(name);
                hooks.Patch(m, prefix: new HarmonyMethod(typeof(Plugin), method) { priority = order });
            }
            Hook(typeof(GameSetupService), "SetupGame", nameof(Forget));
            Hook(typeof(GameSetupService), "OnGameStarted", nameof(Capture));
            Hook(typeof(GameSetupService), "OnGameStartedAsync", nameof(Capture));
            Hook(typeof(Game), "UnloadBattle", nameof(End));
            Hook(typeof(ServiceGame), "CleanUp", nameof(End));
            // Run after CoopGateCompat, PhantomTitan (-10) and MadDread (-20), ImperialPaladin (-40).
            Hook(typeof(Game), "SetupBattle", nameof(Prepare), Priority.Last - 50);
            Info("Imperial Knight Solaria 1.1.10 ready | skirmish + private lobbies");
        }
        catch (Exception e) { Msg.LogError(e); hooks.UnpatchSelf(); }
    }

    public override bool Unload()
    {
        End();
        hooks?.UnpatchSelf();
        return true;
    }
}

internal static class Factory
{
    internal const string Stomp = "wpn_spm_solaria_melee";
    internal const int Health = 13000, Population = 22, BuildSeconds = 55, Requisition = 1300, Power = 225;
    const int AvengerDpm = 7200;
    const float Range = 60f, Speed = 5f;
    const string BuildId = "1f7b294c-bca4-4364-8708-a534401dd95a";
    internal static volatile bool Active;
    internal static int[] Seats = Array.Empty<int>();
    static UnitData solaria;
    static StructureData yard;
    static UnitBuildOptionData build;
    static bool broken;
    internal static bool Ours(string id) => id == VehicleKey;

    static IEnumerable<T> Find<T>(SystemDataList data) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        foreach (var raw in data._list)
            if (raw?.TryCast<T>() is T entry) yield return entry;
    }

    // Every gun, projectile and schedule is private to this unit. The engine
    // resolves the six missiles through its native trigger-weapon action.
    static WeaponSharedData Weapon(WeaponSharedData source, string key, int damage, int ap)
    {
        if (WeaponSharedData.TryGetData(key, out var gun)) return gun;
        gun = U.Instantiate(source);
        if (gun.SimulationData.Pointer == source.SimulationData.Pointer)
            throw new InvalidOperationException("Shared weapon data");
        gun._identifier = gun.name = key;
        gun._skirmishOverrides = new SkirmishOverrideCollection();
        gun.SimulationData._skirmishOverrides = new SkirmishOverrideCollection();
        gun.Damage = damage;
        gun.ArmorPenetration = ap;
        if (key == Pod)
        {
            var missile = U.Instantiate(source.Projectile);
            if (missile.SimulationData.Pointer == source.Projectile.SimulationData.Pointer)
                throw new InvalidOperationException("Shared projectile");
            missile.name = missile._identifier = "prjctl_spm_solaria_ironstorm";
            var data = missile.SimulationData;
            data._skirmishOverrides = new SkirmishOverrideCollection();
            data._impactDamage = 64;
            data._blastDamage = 42;
            data._armorPenetration = 9;
            data.ImpactRadius = 7;
            data.ImpactForce = 6;
            data.TravelSpeed = 49;
            missile.Register();
            gun.Projectile = missile;
            // Ground orders have no AimTarget entity. The missile supplies its
            // own dispersion. Disable the anti-unit hit roll and miss tracer.
            gun.Extensions &= ~WeaponExtensionType.HitChance;
            gun.MainWeapon = false;
            gun.MaxRange = 65;
            gun.ChargeDuration = 0;
            gun.ShootDuration = 1.5f;
            gun.BurstIntervalV2 = new();
            for (int i = 0; i < 6; i++)
                gun.BurstIntervalV2.Add(new Interval { Type = source.BurstIntervalV2[0].Type,
                    Min = .25f, Max = .25f, Barrels = i.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            gun.BurstIntervalV2.Add(new Interval { Type = source.BurstIntervalV2[3].Type, Min = 1, Max = 1, Barrels = "" });
        }
        else if (key != Stomp)
        {
            if (!gun.DamagePerMinute) throw new InvalidDataException("Expected sustained Gatling damage");
            gun.MainWeapon = key == Right;
            gun.MinRange = 5;
            gun.MaxRange = gun.CombatRangeOverride = Range;
        }
        gun.Register();
        return gun;
    }

    static void Define()
    {
        var src = UnitData.DataByName[Stock];
        var donor = src.Vehicles[0].Vehicle;
        var u = U.Instantiate(src);
        var v = U.Instantiate(donor);
        var s = u.SimulationData;
        var vs = v.SimulationData;
        if (s.Pointer == src.SimulationData.Pointer || vs.Pointer == donor.SimulationData.Pointer ||
            u.Vehicles[0].Pointer == src.Vehicles[0].Pointer || u.UnitySystemData.Pointer == src.UnitySystemData.Pointer ||
            v.UnitySystemData.Pointer == donor.UnitySystemData.Pointer) throw new InvalidOperationException("Cloning failed");
        v.name = v._identifier = VehicleKey;
        v.BaseVehicleIdentifier = "";
        vs._skirmishOverrides = new SkirmishOverrideCollection();
        vs.BodyLength = 5f; vs.BodyWidth = 6f; vs.BodyMass = 36; vs.BodyToSpacing = 2.5f;
        vs.MotionSpeed = Speed; vs.RotationSpeed = 85; vs._maxHealth = Health;
        v.HoveredWidth = 7.5f; v.HoveredHeight = 13.1f; v.VerticalHitPositionOffset = 5.75f;
        v.FallbackColliderCenter = new Vector3(0, 6.3f, 0);
        v.FallbackColliderSize = new Vector3(7f, 12.6f, 5f);
        var panel = v.UIBalancingData = new UIBalancingData();
        panel.LightInfantryMinDamage = panel.LightInfantryMaxDamage = 240;
        panel.HeavyInfantryMinDamage = panel.HeavyInfantryMaxDamage = 216;
        panel.VehicleMinDamage = panel.VehicleMaxDamage = 132;
        panel.StructureMinDamage = panel.StructureMaxDamage = 120;

        var sourceGuns = Find<WeaponData>(donor.UnitySystemData).ToDictionary(a => a.Name);
        // Register in fixed order regardless of the local faction or viewport.
        var gatling = sourceGuns["Heavy Onslaught Gatling Cannon"].WeaponSharedData;
        var right = Weapon(gatling, Right, AvengerDpm, 7);
        var left = Weapon(gatling, Left, AvengerDpm, 7);
        var missiles = Weapon(WeaponSharedData.DataByName["wpn_adm_skorpius_disruptormissile_ability"], Pod, 0, 9);
        var melee = Weapon(sourceGuns["CoDi Melee DPS"].WeaponSharedData, Stomp, 6000, 8);
        foreach (var w in Find<WeaponData>(v.UnitySystemData).ToArray())
        {
            var origin = sourceGuns[w.Name];
            if (w.Pointer == origin.Pointer || w.SimulationData.Pointer == origin.SimulationData.Pointer)
                throw new InvalidOperationException("Shared mount");
            switch (w.Name)
            {
                case "Heavy Onslaught Gatling Cannon": w.WeaponSharedData = right; break;
                case "Heavy Flamer": w.WeaponSharedData = left; break;
                case "Fragstorm Grenade Launcher": w.WeaponSharedData = missiles; break;
                case "CoDi Melee DPS": w.WeaponSharedData = melee; continue;
                default: v.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>()); continue;
            }
            bool pod = w.WeaponSharedData.Identifier == Pod;
            w.VisualRangeWeapon = w.WeaponSharedData.VisualWeapon ?? sourceGuns["Heavy Onslaught Gatling Cannon"].VisualRangeWeapon;
            w.SimulationData.Enabled = true;
            w.SimulationData.AimLeftAngle = w.SimulationData.AimRightAngle = pod ? 90 : 62;
            w.SimulationData.AimDownAngle = 65;
            w.Name = pod ? "Ironstorm" : w.WeaponSharedData.Identifier == Right ? "Avenger R" : "Avenger L";
        }
        if (Find<WeaponData>(v.UnitySystemData).Count() != 4) throw new InvalidDataException("Expected four weapons");

        u.name = u._identifier = UnitKey;
        u.Vehicles[0].Vehicle = v; u.Vehicles[0].Amount = 1;
        s._skirmishOverrides = new SkirmishOverrideCollection();
        s._armor = 10; s._invulnerabilitySave = .25f;
        s._rangedCombatRange = Range; s.VisionRange = 78; s.MeleeCombatRange = 8;
        s.RelativeAttackRange = -5; s.RetreatSpeed = Speed;
        s.DefaultStyle = CombatStyle.Ranged; s._rating = 33; s.RatingForSkirmish = 33; s._requisitionUpkeep = 82;
        var pop = Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
        pop._amount = Population; pop._skirmishOverrides = new SkirmishOverrideCollection();
        Panel.Configure(Find<UpgradeSlotsData>(u.UnitySystemData).Single(), s.Faction, right, left, missiles);
        var ui = Find<UIEntityData>(u.UnitySystemData).Single();
        ui.LocaKeyNameOverride = ui.LocaKeyDescriptionOverride = ui.LocaKeyRoleOverride = UnitKey;
        ui._cachedLocaKeyName = ui._cachedLocaKeyDescription = ui._cachedLocaKeyRole = null;
        ui.SubFactionOverrides?.Clear();
        ui.HealthBarVerticalOffset = 13.7f;
        ui.CardIdentifier = ui.CardSquareIdentifier = Portrait.Card;
        ui.CutOutImageIdentifier = Portrait.Cutout;
        v.Register();
        u.Register();
        if (!UnitSimulationData.HasEntry(UnitKey) || s.GetMaxHealth() != Health ||
            s.Vehicles[0].VehicleDataIdentifier != VehicleKey || WeaponSimulationData.AllEntries(VehicleKey).Count != 4 ||
            src.Vehicles[0].Vehicle.Identifier == VehicleKey)
            throw new InvalidOperationException("Solaria registration failed");
        solaria = u;
        Info($"Solaria registered | {Health} HP, twin Avengers, Ironstorm, cannon bash");
    }

    internal static void Start(int[] seats)
    {
        if (broken) return;
        Seats = seats;
        try
        {
            if (solaria == null || !UnitSimulationData.HasEntry(UnitKey)) Define();
            yard = StructureData.DataByName[HQ];
            var options = Find<UnitBuildOptionData>(yard.UnitySystemData).ToArray();
            var src = options.Single(x => x.UnitIdentifier == NativeOption);
            if (options.Any(x => x.UnitIdentifier == UnitKey || x.Id == BuildId))
                throw new InvalidOperationException("Duplicate Solaria HQ option");
            var b = src.MemberwiseClone().Cast<UnitBuildOptionData>();
            var sim = src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
            b.SimulationData = sim;
            b.Id = BuildId;
            b.Unit = solaria;
            sim.UnitIdentifier = UnitKey;
            b.Conditions = new ConditionDataList();
            b.AlwaysHide = false; b.HideIfConditionsFail = false;
            sim._skirmishOverrides = new SkirmishOverrideCollection();
            sim._buildTime = BuildSeconds;
            sim._cachedCombinedBuildCost = null;
            sim._buildCost = new ResourceCost[] { new(ResourceType.Requisition, Requisition), new(ResourceType.Power, Power) };
            sim.SpawnsBuildingInsteadOfUnit = false;
            int n = UnitBuildOptionSimulationData.AllEntries(HQ).Count;
            build = b;
            yard.UnitySystemData._list.Add(b.Cast<IAbstractSystemData>());
            b.Register(yard.SimulationData.SystemData, HQ);
            if (UnitBuildOptionSimulationData.AllEntries(HQ).Count == n) sim.Register(HQ);
            if (UnitBuildOptionSimulationData.AllEntries(HQ).Count != n + 1 || b.UnitIdentifier != UnitKey ||
                src.UnitIdentifier != NativeOption || sim.BuildTime != BuildSeconds || sim.BuildCost.Length != 2)
                throw new InvalidOperationException("Solaria HQ registration failed");
            Active = true;
            Info($"HQ {HQ} production {n} -> {n + 1}");
        }
        catch { broken = true; Stop(); throw; }
    }

    internal static void Stop()
    {
        Active = false;
        Seats = Array.Empty<int>();
        Panel.Ready = false;
        Simulation.Clear();
        if (build == null) return;
        try
        {
            // Other plugins may have added or removed their own entries already.
            // Always remove our own instance, never restore a stale HQ snapshot.
            yard.UnitySystemData._list.Remove(build.Cast<IAbstractSystemData>());
            yard.SimulationData.SystemData.Remove(build.SimulationData);
            UnitBuildOptionSimulationData.DataByOwner.Remove(HQ, build.SimulationData);
            UnitBuildOptionData.DataByIdentifier.Remove(HQ, build);
            Info("Restored Space Marine HQ");
        }
        catch (Exception e) { broken = true; Msg.LogError(e); }
        finally
        {
            build = null;
            yard = null;
            try { Fleet.Clear(); }
            catch (Exception e) { Msg.LogWarning(e); }
        }
    }
}

[HarmonyPatch(typeof(KingArt.Localization.Internal.Text.LocalizationTextManager), "LocalizeString")]
static class Text
{
    static bool Prefix(string __0, ref string __result)
    {
        if (__0 == null || !__0.Contains(VehicleKey, StringComparison.Ordinal)) return true;
        bool desc = __0.Contains("desc") || __0.EndsWith("_content") || __0.EndsWith("_text");
        if (Panel.Explain(__0, -1, out var name, out var details))
        {
            __result = desc ? details : name;
            return false;
        }
        __result = __0.Contains(Left) ? "复仇者转管炮（左）" : __0.Contains(Right) ? "复仇者转管炮（右）" :
            __0.Contains(Factory.Stomp) ? "炮臂重击" : __0.EndsWith("_role") ? "超重型步行机甲 · 远程压制" : desc ?
            "双臂转管炮扫射前方，六枚铁风暴导弹轰击指定区域。过热可强化火力，离子盾提供 25% 特殊保护。" : Title;
        return false;
    }
}

[HarmonyPatch(typeof(ProductionModuleViewModel), nameof(ProductionModuleViewModel.RefreshProductionOptions))]
static class Menu
{
    static void Postfix(ProductionModuleViewModel __instance)
    {
        if (!Factory.Active || __instance._selectedStructureData?.Identifier != HQ) return;
        var list = __instance.ProductionUnits;
        for (int i = 0; i < list.Count; i++)
        {
            var item = list[i].TryCast<ProductionUnitsViewModel>();
            if (item != null && (item.Identifier == UnitKey || item.ProductionOptionActor?.Identifier == UnitKey))
                item.Title = item.ToolTipTitle = item._tooltipTitle = Title;
        }
    }
}
