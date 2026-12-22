using System;
using System.Collections.Generic;
using System.Linq;
using F2SelectAll;

internal static class SelectionTests
{
    private static int checks;

    static void Verify(bool result, string what)
    {
        checks++;
        if (!result) throw new InvalidOperationException(what);
    }

    static void Main()
    {
        var key = new Press();
        Verify(key.Once(70, true, true, false, true), "first press");
        Verify(!key.Once(70, true, true, false, true), "another HUD update");
        Verify(!key.Once(71, false, true, false, true), "held");
        Verify(!key.Once(72, true, true, false, true), "key repeat");
        Verify(!key.Once(73, false, false, false, true), "release");
        Verify(key.Once(74, true, false, false, true), "tap within one frame");
        Verify(!key.Once(74, true, false, false, true), "duplicate tap");
        Verify(!key.Once(75, true, true, true, true), "modified press");
        Verify(!key.Once(76, false, true, false, true), "modifier lifted");
        Verify(!key.Once(77, false, false, false, true), "modifier release");
        Verify(!key.Once(78, true, false, false, false), "unfocused");
        const string skill = "stratagem_skill_1";
        Verify(key.ConsumeSkill(skill, true, true, false), "consume plain F2 down");
        Verify(!key.ConsumeSkill("stratagem_skill_0", true, true, false), "simultaneous F1 down");
        Verify(!key.ConsumeSkill("stratagem_skill_2", false, false, false), "simultaneous F3 release");
        Verify(key.ConsumeSkill(skill, false, false, true), "consume matching F2 up after modifier added");
        Verify(!key.ConsumeSkill(skill, false, false, false), "unmatched release");
        Verify(!key.ConsumeSkill(skill, true, true, true), "modifier chord goes to game");
        Verify(!key.ConsumeSkill(skill, false, false, false), "both Shift and F2 released together");
        Verify(!key.ConsumeSkill(skill, true, false, false), "slot rebound to another shortcut");
        Verify(!key.ConsumeSkill(skill, false, false, true), "rebound shortcut release");
        Verify(!key.ConsumeSkill(null, true, true, false), "unknown shortcut");
        Verify(key.ConsumeSkill(skill, true, true, false), "new press before deactivation");
        key.Reset();
        Verify(!key.ConsumeSkill(skill, false, false, false), "deactivation clears the pair");
        Verify(key.Once(78, true, false, false, true), "new battle");
        var roster = new Roster();
        for (int slot = 1; slot <= 8; slot++)
        {
            void Card(int id, int owner, int current, bool lost=false, bool selectable=true, bool uncontrolled=false, bool reserve=false)
            {
                if (roster.Candidate(id, owner, lost))
                    roster.Accept(id, current, selectable, uncontrolled, reserve);
            }
            roster.Start(slot);
            Card(0,slot,slot); Card(-1,slot,slot); Card(2,slot,slot,true);
            Card(3,slot,slot,false,false); Card(4,slot,slot,uncontrolled:true);
            Card(5,slot,slot,reserve:true); Card(6,slot,slot+1);
            Card(7,slot+1,slot); Card(8,0,slot);
            Verify(roster.Ids.Count == 0, "empty, invalid, allies and stale units");
            foreach (int i in new [] { 12, 9, 31, 9, 12, 40, 31, 7 }) Card(i,slot,slot);
            Verify(roster.Ids.SequenceEqual(new[]{12,9,31,40,7}), "deduplicated card order");
            roster.Start(slot);
            for (int pass = 0; pass < 4; ++pass)
                for (int i = 1; i <= 384; ++i) Card(i,slot,slot);
            Verify(roster.Ids.SequenceEqual(Enumerable.Range(1,384)), "large multi-group army");
        }
        roster.Start(0);
        Verify(!roster.Candidate(9,0,false), "neutral observer");
        Console.WriteLine($"PASS {checks} key and roster checks.");
    }
}
