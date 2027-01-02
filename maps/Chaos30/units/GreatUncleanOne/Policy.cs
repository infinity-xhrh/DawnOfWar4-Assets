namespace GreatUncleanOne;

// Use the scenario's skirmish flags for base maps and installed custom maps.
internal static class Policy
{
    internal static bool Map(string scene) => !string.IsNullOrWhiteSpace(scene);

    // Both room types can report Multiplayer. Require explicit private visibility.
    internal static bool Lobby(string scene,int modes,bool multiplayer,bool ranked,bool playerLobby,bool isPrivate) =>
        multiplayer && !ranked && playerLobby && isPrivate && modes is 10 or 11 && Map(scene);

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
