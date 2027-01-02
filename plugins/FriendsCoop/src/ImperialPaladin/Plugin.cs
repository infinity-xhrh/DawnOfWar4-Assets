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
global using static ImperialPaladin.Plugin;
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

namespace ImperialPaladin;

[BepInPlugin(Id, "Imperial Knight Paladin", "1.1.10")]
[BepInProcess("DawnOfWar4.exe")]
public sealed class Plugin : BasePlugin
{
    internal const string Id = "local.spm.imperialpaladin";
    internal const string Title = "帝国骑士·圣骑士型";
    internal const string UnitKey = "unit_spm_imperialpaladin_default", VehicleKey = "spm_imperialpaladin";
    internal const string Stock = "unit_spm_dreadnoughtrdm_onsgatling_default", HQ = "bdg_spm_hq_s1";
    internal const string NativeOption = "unit_spm_infiltrat_boltcarbine_default";
    internal const string CannonKey = "wpn_spm_imperialpaladin_battlecannon", StubberKey = "wpn_spm_imperialpaladin_heavystubber";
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
                Factory.Start();
                Factory.Stop();
                if (UnitBuildOptionSimulationData.AllEntries(HQ).Count != start)
                    throw new InvalidOperationException("HQ rollback failed");
                Info("HQ registration cycle clean");
            }
#endif
            Factory.Start();
        }
        catch (Exception e) { Msg.LogError(e); Factory.Stop(); }
    }

    public override void Load()
    {
        Msg = Log;
        string path = Path.Combine(Paths.GameRootPath, "..", "version.txt");
        if (!File.Exists(path) || !File.ReadAllText(path).TrimStart().StartsWith("7153.120364.", StringComparison.Ordinal))
        {
            Msg.LogWarning("Imperial Knight Paladin inactive: expected 7153.120364");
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
            // Run after CoopGateCompat, PhantomTitan (-10) and MadDread (-20).
            Hook(typeof(Game), "SetupBattle", nameof(Prepare), Priority.Last - 40);
            Info("Imperial Knight Paladin 1.1.10 ready | skirmish + private lobbies");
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
    internal const string ChainswordKey = "wpn_spm_imperialpaladin_reaperchainsword";
    const int Health = 13500, Population = 22, BuildSeconds = 55, Requisition = 1250, Power = 225;
    const float Range = 70f, Speed = 5.4f;
    const int Impact = 370, Blast = 14;
    const string BuildId = "ad6d16fd-5780-4232-9301-85c19e329afa";
    internal static volatile bool Active;
    static UnitData paladin;
    static StructureData yard;
    static UnitBuildOptionData build;
    static bool broken;
    internal static bool Ours(string id) => id == VehicleKey;

    static IEnumerable<T> Find<T>(SystemDataList data) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
    {
        foreach (var raw in data._list)
            if (raw?.TryCast<T>() is T entry) yield return entry;
    }

    // Keep native effects and hit resolution. Impact damage lives on the round.
    // Allocate a separate burst list and entries so the Skorpius retains its three shots.
    static void ConfigureCannon(WeaponSharedData gun, WeaponSharedData source)
    {
        var schedule = source.BurstIntervalV2;
        if (source.Projectile == null || schedule == null || schedule.Count != 4)
            throw new InvalidDataException("Unexpected Ferrumite cannon data");
        var shell = U.Instantiate(source.Projectile);
        if (shell.SimulationData.Pointer == source.Projectile.SimulationData.Pointer)
            throw new InvalidOperationException("Shared Ferrumite round");
        shell.name = shell._identifier = "prjctl_spm_imperialpaladin_battlecannon";
        var data = shell.SimulationData;
        data._skirmishOverrides = new SkirmishOverrideCollection();
        data._impactDamage = Impact;
        data._blastDamage = Blast;
        shell.Register();
        gun.Projectile = shell;
        Interval Step(int index, float seconds) => new Interval
        {
            Type = schedule[index].Type, Min = seconds, Max = seconds,
            Barrels = "", SFXCollectionIndex = 0
        };
        var burst = new Il2CppSystem.Collections.Generic.List<Interval>();
        burst.Add(Step(0, .55f));
        burst.Add(Step(0, .55f));
        burst.Add(Step(3, 3.4f));
        gun.BurstIntervalV2 = burst;
        gun.ShootDuration = 1.1f;
        gun.CooldownDuration = gun.ResetCooldown = 3.4f;
        gun.CooldownDurationRandomness = 0;
        gun.ChargeDuration = 0;
    }

    static WeaponSharedData Weapon(WeaponSharedData source, string key, int damage, int ap)
    {
        if (WeaponSharedData.TryGetData(key, out var gun)) return gun;
        gun = U.Instantiate(source);
        if (gun.SimulationData.Pointer == source.SimulationData.Pointer) throw new InvalidOperationException("Shared weapon data");
        gun._identifier = gun.name = key;
        gun._skirmishOverrides = new SkirmishOverrideCollection();
        gun.SimulationData._skirmishOverrides = new SkirmishOverrideCollection();
        gun.Damage = damage;
        gun.ArmorPenetration = ap;
        if (key != ChainswordKey)
        {
            gun.MainWeapon = key == CannonKey;
            gun.MaxRange = gun.CombatRangeOverride = Range;
            if (key == CannonKey) ConfigureCannon(gun, source);
        }
        gun.Register();
        if (key == CannonKey && (gun.SimulationData.ProjectileIdentifier != gun.Projectile.Identifier ||
            gun.Projectile.SimulationData.ImpactDamage != Impact || gun.Projectile.SimulationData.BlastDamage != Blast))
            throw new InvalidDataException("Battle cannon round did not register");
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
        v.HoveredWidth = 7.5f; v.HoveredHeight = 11.5f; v.VerticalHitPositionOffset = 5.75f;
        v.FallbackColliderCenter = new Vector3(0, 5.6f, 0);
        v.FallbackColliderSize = new Vector3(6.9f, 11.2f, 5f);
        var panel = v.UIBalancingData = new UIBalancingData();
        panel.LightInfantryMinDamage = panel.LightInfantryMaxDamage = 120;
        panel.HeavyInfantryMinDamage = panel.HeavyInfantryMaxDamage = 145;
        panel.VehicleMinDamage = panel.VehicleMaxDamage = 175;
        panel.StructureMinDamage = panel.StructureMaxDamage = 160;

        var sourceGuns = Find<WeaponData>(donor.UnitySystemData).ToDictionary(a => a.Name);
        var mounts = Find<WeaponData>(v.UnitySystemData).ToArray();
        foreach (var w in mounts)
        {
            var origin = sourceGuns[w.Name];
            if (w.Pointer == origin.Pointer || w.SimulationData.Pointer == origin.SimulationData.Pointer)
                throw new InvalidOperationException("Shared weapon mount");
            if (w.Name == "CoDi Melee DPS")
            {
                w.WeaponSharedData = Weapon(w.WeaponSharedData, ChainswordKey, 11400, 10);
                continue;
            }
            bool cannon = w.Name == "Heavy Onslaught Gatling Cannon";
            if (!cannon && w.Name != "Heavy Flamer")
            {
                v.UnitySystemData._list.Remove(w.Cast<IAbstractSystemData>());
                continue;
            }
            // Runtime lookup uses _identifier, which differs from the heavy stubber asset name.
            var template = WeaponSharedData.DataByName[cannon
                ? "wpn_adm_skorpius_ferrumitecannon" : "wpn_adm_skorpius_belleroscannon_hvycognisstubber"];
            // The stubber uses damage per minute. Main gun damage is per round.
            var gun = cannon ? Weapon(template, CannonKey, Impact, 10) : Weapon(template, StubberKey, 1200, 6);
            w.WeaponSharedData = gun;
            w.VisualRangeWeapon = gun.VisualWeapon;
            w.SimulationData.Enabled = true;
            w.SimulationData.AimLeftAngle = w.SimulationData.AimRightAngle = cannon ? 56 : 70;
            w.SimulationData.AimDownAngle = 60;
            w.Name = cannon ? "Battle Cannon" : "Heavy Stubber";
        }
        if (Find<WeaponData>(v.UnitySystemData).Count() != 3) throw new InvalidDataException("Expected three weapons");

        u.name = u._identifier = UnitKey;
        u.Vehicles[0].Vehicle = v; u.Vehicles[0].Amount = 1;
        s._skirmishOverrides = new SkirmishOverrideCollection();
        s._armor = 10; s._invulnerabilitySave = .25f;
        s._rangedCombatRange = Range; s.VisionRange = 78; s.MeleeCombatRange = 8;
        s.RelativeAttackRange = -5; s.RetreatSpeed = Speed;
        s.DefaultStyle = CombatStyle.Ranged; s._rating = 33; s.RatingForSkirmish = 33; s._requisitionUpkeep = 82;
        var pop = Find<PopulationCostOptionData>(u.UnitySystemData).Single().SimulationData;
        pop._amount = Population; pop._skirmishOverrides = new SkirmishOverrideCollection();
        Find<UpgradeSlotsData>(u.UnitySystemData).Single().UpgradeSlots = new UpgradeSlotList();
        var ui = Find<UIEntityData>(u.UnitySystemData).Single();
        ui.LocaKeyNameOverride = ui.LocaKeyDescriptionOverride = ui.LocaKeyRoleOverride = UnitKey;
        ui._cachedLocaKeyName = ui._cachedLocaKeyDescription = ui._cachedLocaKeyRole = null;
        ui.SubFactionOverrides?.Clear();
        ui.HealthBarVerticalOffset = 12.5f;
        ui.CardIdentifier = ui.CardSquareIdentifier = Portrait.Card;
        ui.CutOutImageIdentifier = Portrait.Cutout;
        v.Register();
        u.Register();
        if (!UnitSimulationData.HasEntry(UnitKey) || s.GetMaxHealth() != Health ||
            s.Vehicles[0].VehicleDataIdentifier != VehicleKey || WeaponSimulationData.AllEntries(VehicleKey).Count != 3 ||
            src.Vehicles[0].Vehicle.Identifier == VehicleKey)
            throw new InvalidOperationException("Paladin registration failed");
        paladin = u;
        Info($"Paladin registered | {Health} HP, battle cannon, heavy stubber, Reaper chainsword");
    }

    internal static void Start()
    {
        if (broken) return;
        try
        {
            if (paladin == null || !UnitSimulationData.HasEntry(UnitKey)) Define();
            yard = StructureData.DataByName[HQ];
            var options = Find<UnitBuildOptionData>(yard.UnitySystemData).ToArray();
            var src = options.Single(x => x.UnitIdentifier == NativeOption);
            if (options.Any(x => x.UnitIdentifier == UnitKey || x.Id == BuildId))
                throw new InvalidOperationException("Duplicate Paladin HQ option");
            var b = src.MemberwiseClone().Cast<UnitBuildOptionData>();
            var sim = src.SimulationData.MemberwiseClone().Cast<UnitBuildOptionSimulationData>();
            b.SimulationData = sim;
            b.Id = BuildId;
            b.Unit = paladin;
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
                throw new InvalidOperationException("Paladin HQ registration failed");
            Active = true;
            Info($"HQ {HQ} production {n} -> {n + 1}");
        }
        catch { broken = true; Stop(); throw; }
    }

    internal static void Stop()
    {
        Active = false;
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
        __result = __0.Contains(CannonKey) ? "速射战斗炮" : __0.Contains(StubberKey) ? "重型伐木枪" :
            __0.Contains(Factory.ChainswordKey) ? "收割者链锯剑" : __0.EndsWith("_role") ? "超重型步行机甲 · 远近兼备" : desc ?
            "速射战斗炮连续发射两枚爆破弹，重型伐木枪压制步兵。切换近战可用收割者链锯剑斩击敌人。离子盾提供 25% 特殊保护。" : Title;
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
