using System.Collections.Generic;

namespace F2SelectAll;

// A card can occur in the ungrouped list and in several numbered groups.
// Keep the first eligible occurrence. Do not use a camera or a fixed slot.
internal sealed class Roster
{
    private readonly HashSet<int> seen = new();
    internal readonly List<int> Ids = new();
    private int owner;

    internal void Start(int localSlot)
    {
        owner = localSlot;
        seen.Clear();
        Ids.Clear();
    }

    internal bool Candidate(int id, int cardOwner, bool temporarilyLost)
        => owner > 0 && id > 0 && cardOwner == owner && !temporarilyLost && seen.Add(id);

    internal void Accept(int id, int actualOwner, bool selectable, bool uncontrollable, bool reserve)
    {
        if (actualOwner == owner && selectable && !uncontrollable && !reserve)
            Ids.Add(id);
    }
}

// The HUD may update once per slot and several times during a single frame.
internal sealed class Press
{
    private int frame = -1;
    private bool down, reserved;

    internal bool Once(int at, bool pressed, bool held, bool modified, bool focused)
    {
        if (!held) down = false;
        if (!pressed || frame == at || down) return false;
        frame = at;
        down = held;
        return focused && !modified;
    }

    // Pair the release with the original down event. Simultaneous F1/F3 and
    // a different key bound to the same slot keep their native behavior.
    internal bool ConsumeSkill(string? action, bool value, bool f2Pressed, bool modified)
    {
        if (action != "stratagem_skill_1") return false;
        if (value) return reserved = f2Pressed && !modified;

        bool consume = reserved;
        reserved = false;
        return consume;
    }

    internal void Reset()
    {
        frame = -1;
        down = reserved = false;
    }
}
