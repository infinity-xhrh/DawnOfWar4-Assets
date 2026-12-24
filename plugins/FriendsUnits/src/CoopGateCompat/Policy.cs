namespace CoopGateCompat;

// Every skirmish scenario is eligible. Custom maps are installed separately
// (DoW4CustomMaps), so a fixed list or a keyword blacklist cannot keep up:
// the list stopped at nine maps, and any identifier containing "Oath" was
// refused in solo skirmish even when it was the 20-wave custom map itself.
// What decides now is the battle mode and whether this launch came from a
// non-ranked player lobby that the host deliberately opened.
internal static class Policy
{
    internal static bool Map(string scene) => !string.IsNullOrWhiteSpace(scene);

    // Shared lobby settings for hosted player rooms. Both public and private
    // rooms use LobbyType.Multiplayer and GameSetupType.Multiplayer;
    // matchmaking and ranked games are different types and are never accepted.
    internal static bool Lobby(string scene,int modes,bool multiplayer,bool ranked,bool playerLobby) =>
        multiplayer && !ranked && playerLobby && modes is 10 or 11 && Map(scene);

    internal static bool Network(int modes,bool network) => network || (modes & 2)!=0;

    internal static bool Allowed(string scene,string field,int modes,bool network,string lobbyScene=null)
    {
        if(!Map(scene) || !Map(field) || scene!=field)return false;
        // BattleSetup modes, distinct from the capabilities on ScenarioConfig (usually 11).
        if(modes is not (9 or 10 or 11))return false;
        if(Network(modes,network))
            return scene==lobbyScene;
        return true;
    }
}
