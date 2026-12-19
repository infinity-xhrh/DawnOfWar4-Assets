using System;
using System.Collections.Generic;
using System.Linq;

namespace FourFront;

// Exercise the real reflection adapter against the shape of the game objects.
// The simulation itself, network transport and terrain are outside this test.
internal static partial class VariantTests
{
    enum SlotId { None }
    enum Team { Home = 11, Away = 22 }
    enum Controller { None, Skirmish }
    enum SetterFailure { None, BeforeWrite, AfterWrite }
    readonly record struct Tint(float R, float G, float B, float A);

    sealed class Modifiers
    {
        public Modifiers() { }
        public Modifiers(Modifiers other) => PopulationCapValue = other.PopulationCapValue;
        public float PopulationCapValue { get; set; }
        public float StartingPowerValue => 10;
        public float StartingRequisitionValue => 20;
        public float StartingWaaaghValue => 0;
        public float StartingDominionValue => 0;
        public float AllPowerIncomeValue => 1;
        public float AllRequisitionIncomeValue => 1;
        public float AllDominionIncomeValue => 1;
        public float AllWaaaghIncomeValue => 1;
        public float HitPointsValue => 1;
        public float DamageDealtValue => 1;
        public float DamageReceivedValue => 1;
        public float ResearchSpeedValue => 1;
        public float BaseRequisitionIncomeValue => 1;
        public float BasePowerIncomeValue => 1;
        public float ResourcePointPowerIncomeValue => 1;
        public float ResourcePointRequisitionIncomeValue => 1;
    }

    sealed class Choice
    {
        internal Choice() { }
        public SlotId BattleSlotId { get; set; }
        public Team ChosenTeam { get; set; }
        public Controller AIType { get; set; }
        public string AIDifficulty { get; set; } = "";
        public string ChosenFaction { get; set; } = "";
        public Modifiers ScenarioModifiersConfig { get; set; } = new();
        public int ChosenDamageModifierLevel { get; set; }
        public string? ChosenHeroIdentifiers { get; set; }
        public string? NoHeroFallback { get; set; }
        public string? SetSchemeIdentifier { get; set; }
        public string? ModelVariantScheme { get; set; }
        public string? SubFactionOverride { get; set; }
        public string? SubFactionDefinitions { get; set; }
    }

    sealed class Config
    {
        public object Pointer { get; private set; } = new();
        public SlotId BattleSlotId { get; set; }
        public Team ChosenTeam { get; set; }
        public string ChosenFaction { get; set; } = "Necron";
        public Pt CameraStartPosition { get; set; }
        public int AssignedPlayerId { get; set; }
        public string DisplayName { get; set; } = "";
        public Tint Color { get; set; }
        public Config Duplicate()
        {
            var fresh = (Config)MemberwiseClone();
            fresh.Pointer = new();
            return fresh;
        }
    }

    sealed class Configs
    {
        public object Pointer { get; } = new();
        public bool Shallow;
        public List<Config> Entries { get; } = new();
        public List<Config> GetPlayableBattleSlotConfigs() => Entries;
        public void AddBattleSlotConfig(Config c) => Entries.Add(c);
        public Configs GetCopy()
        {
            var copy = new Configs();
            foreach (var c in Entries) copy.Entries.Add(Shallow ? c : c.Duplicate());
            return copy;
        }
    }

    sealed class Scenario { public Configs BattleSlotsConfig { get; set; } = new(); }
    class Operator
    {
        public int Id { get; set; }
        public SlotId BattleSlotId { get; set; }
        public string PlayerName { get; set; } = "";
        public object? BaseTemplate { get; set; }
    }
    sealed class AiOperator : Operator
    {
        public new string PlayerName => "AI";
        public Controller AIType { get; set; }
        public string AIDifficulty { get; set; } = "";
    }
    sealed class Roster
    {
        List<Operator> list = new();
        public SetterFailure Fail;
        public List<Operator> Operators
        {
            get => list;
            set
            {
                if (Fail == SetterFailure.BeforeWrite && value.Count == 8)
                    throw new InvalidOperationException("roster refused");
                list = value;
                if (Fail == SetterFailure.AfterWrite && value.Count == 8)
                    throw new InvalidOperationException("roster observer failed");
            }
        }
    }
    sealed class Setup
    {
        public List<Choice> Slots { get; set; } = new();
        public Roster OperatorsConfig { get; } = new();
    }

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception("Variant test failed: " + reason);
    }
    static void Reject(Action action, string? message = null)
    {
        try { action(); }
        catch (Exception e) when (e.GetBaseException() is InvalidOperationException err &&
                                  (message == null || err.Message == message)) { return; }
        throw new Exception("Variant should have rejected the operation.");
    }

    public static void Run()
    {
        var scenario = new Scenario();
        var setup = new Setup();
        var configs = scenario.BattleSlotsConfig;
        var choices = setup.Slots;
        var operators = setup.OperatorsConfig.Operators;
        Pt[] points = { new(-300,-180), new(-300,0), new(-300,180), new(300,180), new(300,0), new(300,-180) };
        // The fourth friend is in seat 5. The engine needn't enumerate slots in ID order.
        foreach (int n in new[] { 6, 5, 2, 1, 3, 4 })
        {
            var id = (SlotId)n;
            var team = n <= 3 ? Team.Home : Team.Away;
            bool bot = n is 4 or 6;
            Operator op = bot ? new AiOperator { AIType = Controller.Skirmish, AIDifficulty = "Hard" } : new Operator();
            op.Id = n * 17;
            op.BattleSlotId = id;
            op.BaseTemplate = new object();
            operators.Insert(0, op);
            configs.Entries.Add(new Config { BattleSlotId = id, AssignedPlayerId = op.Id,
                CameraStartPosition = points[n-1], ChosenTeam = team });
            choices.Add(new Choice { BattleSlotId = id, ChosenTeam = team, SetSchemeIdentifier = "scheme"+n,
                AIDifficulty = "Hard", ChosenFaction = "Necron",
                ScenarioModifiersConfig = new Modifiers { PopulationCapValue = 125 },
                AIType = bot ? Controller.Skirmish : Controller.None });
        }
        Variant Prepare() => new(scenario, setup, true, typeof(AiOperator));
        void Original(bool restored = true)
        {
            if (restored) Check(scenario.BattleSlotsConfig == configs && setup.Slots == choices &&
                setup.OperatorsConfig.Operators == operators, "original references");
            Check(choices.Count == 6 && operators.Count == 6 && configs.Entries.Count == 6, "original counts");
            for (int n = 1; n <= 6; n++)
            {
                var id = (SlotId)n;
                var c = configs.Entries.Single(x => x.BattleSlotId == id);
                var slot = choices.Single(x => x.BattleSlotId == id);
                Check(c.ChosenTeam == (n <= 3 ? Team.Home : Team.Away) && slot.ChosenTeam == c.ChosenTeam &&
                    c.CameraStartPosition == points[n-1], "source team and spawn");
                Check(operators.Single(x => x.BattleSlotId == id).Id == n*17 && c.AssignedPlayerId == n*17,
                    "source controller IDs");
            }
        }

        int originalId = operators[0].Id;
        operators[0].Id = operators[1].Id;
        Reject(() => Prepare());
        operators[0].Id = originalId;
        configs.Shallow = true;
        Reject(() => Prepare());
        configs.Shallow = false;
        Original();

        var v = Prepare();
        foreach (var c in choices) c.AIType=Controller.Skirmish;
        Check(Prepare().Match.Fourth.Id==5,"human seats also have AI presets in the live game");
        foreach (var c in choices) if ((int)c.BattleSlotId is not (4 or 6)) c.AIType=Controller.None;
        Original();
        DeploymentTests(v);
        setup.OperatorsConfig.Fail = SetterFailure.BeforeWrite;
        Reject(v.Commit, "roster refused");
        Original();
        // A setter can install the replacement before a notification throws.
        // All three references must roll back, including the failing setter.
        setup.OperatorsConfig.Fail = SetterFailure.AfterWrite;
        Reject(v.Commit, "roster observer failed");
        Original();
        setup.OperatorsConfig.Fail = SetterFailure.None;
        v.Commit();
        Reject(v.Commit);
        Reject(() => Prepare());
        Original(false);

        var active = setup.OperatorsConfig.Operators;
        var map = scenario.BattleSlotsConfig.Entries;
        Check(active.Count == 8 && map.Count == 8 && setup.Slots.Count == 8, "8 slots");
        Check(active.Select(x => x.Id).Distinct().Count() == 8 && operators.All(active.Contains), "controller identities");
        for (int n = 1; n <= 8; n++)
        {
            var id = (SlotId)n;
            var c = map.Single(x => x.BattleSlotId == id);
            var slot = setup.Slots.Single(x => x.BattleSlotId == id);
            var op = active.Single(x => x.BattleSlotId == id);
            bool human = n is 1 or 2 or 3 or 5;
            Check(c.ChosenTeam == (human ? Team.Home : Team.Away) && slot.ChosenTeam == c.ChosenTeam, "4+4 teams");
            Check(c.AssignedPlayerId == op.Id && (op is AiOperator) != human &&
                  (slot.AIType == Controller.None) == human, "slot control");
            Check(slot.ChosenFaction == "Necron" && slot.AIDifficulty == "Hard", "slot settings");
            var expected = n switch { 5 => v.Match.Map.Home, 7 => points[4], 8 => v.Match.Map.Away, _ => points[n-1] };
            Check(c.CameraStartPosition == expected, "fourth seat and AI positions");
            if (n < 7) continue;
            int donor = n == 7 ? 4 : 6;
            var original = choices.Single(x => (int)x.BattleSlotId == donor);
            Check(op is AiOperator { AIType: Controller.Skirmish, AIDifficulty: "Hard" } &&
                  op.PlayerName == "AI "+n &&
                  op.BaseTemplate == operators.Single(x => (int)x.BattleSlotId == donor).BaseTemplate &&
                  slot.SetSchemeIdentifier == "scheme"+donor, "AI donor");
            Check(slot.ScenarioModifiersConfig != original.ScenarioModifiersConfig &&
                  slot.ScenarioModifiersConfig.PopulationCapValue == 125, "independent modifiers");
        }
        v.Restore();
        v.Restore();
        Original();
        v.Commit();
        Check(setup.Slots.Count == 8, "reapply after restore");
        v.Restore();
        Original();
    }
}
