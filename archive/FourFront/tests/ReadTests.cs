using System;
using System.Collections.Generic;
using System.Linq;

namespace FourFront;

// Model the external API, including non-enumerable, indexed interop collections.
// Both slot order and operator order differ from the ascending order used for reports.
internal static class ReadTests
{
    enum SlotId { Invalid }
    enum Resource { Power = 3, Requisition = 8 }
    enum Faction { SpaceMarine, Ork }
    enum Difficulty { Medium, Hard }
    enum ModelId { Invalid }
    readonly record struct Vector(float X, float Y);

    sealed class WrappedList<T>
    {
        readonly List<T> data = new();
        public WrappedList() { }
        public int Count => data.Count;
        public T this[int i] => data[i];
        public void Add(T item) => data.Add(item);
    }

    sealed class Modifiers
    {
        public float StartingPowerValue = 85.5f;
        public float StartingRequisitionValue = 215.25f;
        public float StartingWaaaghValue = 0, StartingDominionValue = 0;
        public float AllPowerIncomeValue = 1, AllRequisitionIncomeValue = 1;
        public float AllDominionIncomeValue = 1, AllWaaaghIncomeValue = 1;
        public float PopulationCapValue = 135, HitPointsValue = 1;
        public float DamageDealtValue = 1, DamageReceivedValue = 1, ResearchSpeedValue = 1;
        public float BaseRequisitionIncomeValue = 1, BasePowerIncomeValue = 1;
        public float ResourcePointPowerIncomeValue = 1, ResourcePointRequisitionIncomeValue = 1;
    }
    sealed record Slot(SlotId BattleSlotId)
    {
        public int ChosenDamageModifierLevel => 2;
        public Difficulty AIDifficulty { get; set; } = Difficulty.Medium;
        public Faction ChosenFaction => (int)BattleSlotId <= 4 ? Faction.SpaceMarine : Faction.Ork;
        public Modifiers ScenarioModifiersConfig { get; } = new();
    }
    sealed class Operator
    {
        public int Id { get; set; }
        public SlotId BattleSlotId { get; set; }
    }
    sealed class Roster
    {
        public WrappedList<Operator> Operators { get; } = new();
    }
    sealed class Setup
    {
        public Roster OperatorsConfig { get; } = new();
        readonly WrappedList<Slot> slots = new();
        public WrappedList<Slot> GetPlayableSlots() => slots;
        public Setup()
        {
            foreach (int i in new[]{8,3,5,2,7,1,6,4})
                slots.Add(new Slot((SlotId)i));
            foreach (int i in new[]{2,1,6,5,8,4,7,3})
                OperatorsConfig.Operators.Add(new Operator{ Id=900+i*19, BattleSlotId=(SlotId)i });
        }
    }
    sealed record Participant(int TeamId);
    sealed class Participants
    {
        public bool Conflict;
        public Participant GetBattleSlotById(SlotId id) => new((int)id<=4 ? 21 : 42);
        public bool HasHumanOperator(SlotId id) => (int)id<=4;
        public bool HasAIOperator(SlotId id) => (int)id>4 || (Conflict && (int)id==2);
        public bool HasAIOperator(SlotId id, out int kind) => throw new Exception("Unexpected two-argument overload");
    }
    sealed class Structures
    {
        public int Missing, Duplicate;
        public void GetHqEntitiesOfBattleSlot(SlotId id,WrappedList<int> entities)
        {
            if ((int)id==Missing) return;
            entities.Add(500+(int)id);
            if ((int)id==Duplicate) entities.Add(700+(int)id);
        }
    }
    sealed class Spatial
    {
        public int Unavailable;
        public bool TryGetPosition(ModelId id, ref Vector v) => throw new Exception("Unexpected spatial-model overload");
        public bool TryGetPosition(int entityId, out Vector v)
        {
            int slot=entityId-500;
            v=new Vector(slot<=4 ? -200.5f : 200.5f, (slot-1)%4*80.25f);
            return slot>=1 && slot<=8 && slot!=Unavailable;
        }
    }
    sealed class Resources
    {
        public int ExtraPower;
        public float GetResource(SlotId id, Resource kind) => kind switch
        {
            Resource.Requisition => 215.25f,
            Resource.Power => 85.5f+((int)id==ExtraPower ? 1 : 0),
            _ => throw new Exception("Unexpected resource")
        };
    }
    sealed record Planner(SlotId BattleSlotId, IntPtr Pointer);
    sealed class Planning
    {
        public readonly Dictionary<SlotId,Planner> Active=new();
        public bool TryGetSkirmishAIPlanner(SlotId id,out Planner result)
            => Active.TryGetValue(id,out result!);
    }
    sealed class Battle
    {
        public Setup BattleSetup { get; } = new();
        public Participants BattleParticipantSystem { get; } = new();
        public Structures StructureSystem { get; } = new();
        public Spatial SpatialSystem { get; } = new();
        public Resources ResourceSystem { get; } = new();
        public Planning AiSystem { get; } = new();
    }
    static void Verify(bool ok, string name)
    {
        if (!ok) throw new Exception("Live roster read test failed: "+name);
    }
    static void Reject(Action action, string name)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Invalid roster accepted: "+name);
    }
    public static void Run()
    {
        var battle=new Battle();
        var rows=Check.Read(battle);
        Verify(rows.Length==8,"eight independent positions");
        for(int i=0;i<rows.Length;i++)
        {
            var r=rows[i];
            Verify(r.Id==i+1 && r.Team==(i<4 ? 21 : 42),"slot identity");
            Verify(r.Human==(i<4) && r.Ai==(i>=4),"controller type");
            Verify(r.Hqs==1 && r.At==new Pt(i<4 ? -200.5f : 200.5f,i%4*80.25f),"entity to world position");
            Verify(r.Requisition==215.25f && r.Power==85.5f,"distinct resource amounts");
            Verify(r.Faction==(i<4 ? "SpaceMarine" : "Ork") && r.Difficulty=="Medium","choice metadata");
        }
        Check.Validate(rows,true,null);
        var planners=battle.AiSystem.Active;
        Verify(!Check.Planners(battle,rows),"no AI planner initialized");
        foreach (var row in rows.Where(r=>r.Ai))
        {
            var seat=(SlotId)row.Id;
            planners.Add(seat,new Planner(seat,new IntPtr(0x1000+row.Id*64)));
        }
        Verify(planners.Count==4 && Check.Planners(battle,rows),"four independent AI planners");
        var last=planners[(SlotId)8];
        planners.Remove((SlotId)8);
        Verify(!Check.Planners(battle,rows),"pending AI planner");
        planners[(SlotId)8]=last with {Pointer=planners[(SlotId)5].Pointer};
        Reject(()=>Check.Planners(battle,rows),"same native planner in two distinct wrappers");
        planners[(SlotId)8]=last with {BattleSlotId=(SlotId)6};
        Reject(()=>Check.Planners(battle,rows),"AI planner bound to wrong seat");
        planners[(SlotId)8]=last;
        Verify(Check.Planners(battle,rows.Reverse().ToArray()),"planner identity independent of seat order");
        void Audit() => Check.Validate(Check.Read(battle),true,null);
        battle.StructureSystem.Missing=7;
        Verify(Check.Read(battle)[6].Hqs==0,"missing HQ remains observable");
        Reject(Audit,"missing HQ");
        battle.StructureSystem.Missing=0;
        battle.StructureSystem.Duplicate=8;
        Verify(Check.Read(battle)[7].Hqs==2,"duplicate HQ count");
        Reject(Audit,"duplicate HQ");
        battle.StructureSystem.Duplicate=0;
        battle.SpatialSystem.Unavailable=6;
        Reject(()=>Check.Read(battle),"out position lookup failure");
        battle.SpatialSystem.Unavailable=0;
        battle.ResourceSystem.ExtraPower=8;
        Verify(Check.Read(battle)[7].Power==86.5f,"per-seat power read");
        Reject(Audit,"unequal power");
        battle.ResourceSystem.ExtraPower=0;
        battle.BattleParticipantSystem.Conflict=true;
        Reject(Audit,"both human and AI operating one seat");
        battle.BattleParticipantSystem.Conflict=false;
        var choice=battle.BattleSetup.GetPlayableSlots()[0];
        choice.ScenarioModifiersConfig.HitPointsValue=2;
        Reject(Audit,"unequal modifiers");
        choice.ScenarioModifiersConfig.HitPointsValue=1;
        choice.AIDifficulty=Difficulty.Hard;
        Reject(Audit,"unequal AI difficulty");
        choice.AIDifficulty=Difficulty.Medium;
        var ops=battle.BattleSetup.OperatorsConfig.Operators;
        int savedId=ops[4].Id;
        ops[4].Id=ops[2].Id;
        Reject(()=>Check.Read(battle),"operator ID reused");
        ops[4].Id=savedId;
        var savedSeat=ops[4].BattleSlotId;
        ops[4].BattleSlotId=ops[2].BattleSlotId;
        Reject(()=>Check.Read(battle),"two operators assigned to one seat");
        ops[4].BattleSlotId=savedSeat;
        Audit();
        Console.WriteLine("Live roster reflection, HQ, AI planner, controller and resource tests passed");
    }
}
