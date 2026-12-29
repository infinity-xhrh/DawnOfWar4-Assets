namespace PhantomTitan;

// Every skirmish scenario is eligible. Custom maps are installed separately
// (DoW4CustomMaps), so the old fixed nine-map list and keyword blacklist
// refused newer maps such as ..._Custom_Trinity and ..._Custom_PrimarchTrial.
// The battle mode and the non-ranked player lobby are what decide now.
internal static class Policy
{
    internal static bool Map(string scene) => !string.IsNullOrWhiteSpace(scene);

    // Public and private hosted player rooms share LobbyType.Multiplayer and
    // GameSetupType.Multiplayer. Matchmaking and ranked games are different
    // types and are never accepted here.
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
