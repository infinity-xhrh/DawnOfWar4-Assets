using System;
using static FourFront.Api;
using static FourFront.Plan;

namespace FourFront;

// The authorization applies to one new match only. Never infer a private match
// merely from a Steam party, a map, a player count, or an earlier match.
internal sealed class Session
{
    enum State { None, PrivateLobby, PrivateStart, LocalStart }
    State state;
    long since;
    internal string Map {get; private set;}="";
    internal void Clear() { state=State.None; Map=""; since=0; }

    internal bool FromRoom(object service,bool enabled,long now)
    {
        Clear();
        if (!enabled) return false;
        var setup=Get(service,"CurrentSetup");
        if (Text(setup,"SetupType")!="Multiplayer" || Flag(setup,"IsRankedGame") ||
            Text(service,"CurrentVisibility")!="Private") return false;
        string scenario=Text(Get(setup,"Scenario"),"Identifier");
        if(!IsMap(scenario)) return false;

        // Name can still be empty in the cached setup before AssignContinuationId.
        // Live lobby settings take precedence if present. A public or saved match
        // must never fall through to a previous private name.
        string room=Text(setup,"Name");
        object? manager=Maybe(setup,"KaosManager");
        var lobby=manager==null ? null : Maybe(manager,"Lobby");
        var live=lobby==null ? null : Maybe(lobby,"Settings");
        if(live!=null)
        {
            if(Text(live,"Visibility")!="Private" || Flag(live,"UsesSavegame")) return false;
            room=Text(live,"Name");
        }
        if(!AllowsPrivate(enabled,Text(setup,"SetupType"),Text(service,"CurrentVisibility"),
                          Flag(setup,"IsRankedGame"),room)) return false;
        Map=scenario;
        state=State.PrivateLobby;
        since=now;
        return true;
    }
    bool Fresh(string map,long now) => now-since is >=0 and <180_000 &&
        string.Equals(Map,map,StringComparison.OrdinalIgnoreCase);
    internal bool Start(string map,bool multiplayer,bool saved,long now)
    {
        bool ok=!saved && IsMap(map) && (!multiplayer || (state==State.PrivateLobby && Fresh(map,now)));
        Clear();
        if(!ok) return false;
        Map=map;
        since=now;
        state=multiplayer ? State.PrivateStart : State.LocalStart;
        return true;
    }
    internal bool Consume(string map,bool multiplayer,bool saved,int tick,long now)
    {
        var expected=multiplayer ? State.PrivateStart : State.LocalStart;
        bool allow=!saved && tick<=0 && state==expected && Fresh(map,now);
        Clear();
        return allow;
    }
}
