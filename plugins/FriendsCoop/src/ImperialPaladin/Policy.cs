namespace ImperialPaladin;

internal static class Policy
{
    internal static bool Map(string scene) => !string.IsNullOrWhiteSpace(scene);

    // ScenarioConfig describes the supported modes, not the current match.
    internal static bool Lobby(string scene, int modes, bool multiplayer, bool ranked, bool privatePlayerLobby) =>
        multiplayer && !ranked && privatePlayerLobby && modes is 10 or 11 && Map(scene);

    internal static bool Network(int modes, bool network) => network || (modes & 2) != 0;

    internal static bool Allowed(string scene, string field, int modes, bool network, string lobbyScene = null)
    {
        if (!Map(scene) || scene != field || modes is not (9 or 10 or 11)) return false;
        return !Network(modes, network) || scene == lobbyScene;
    }
}
