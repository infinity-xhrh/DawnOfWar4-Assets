namespace CoopGateCompat;

internal static class Policy
{
    internal const string Oath="Highlands_PrismSite_Custom_Oath20";
    internal static readonly string[] Maps = {
        Oath,
        "Highlands_Scrapyard_Custom_FactoryMid_4P",
        "Highlands_Scrapyard_Custom_FactoryMid_6P",
        "Highlands_Scrapyard_Custom_FactoryMid_8P",
        "HiveCity_Manufactorum_Custom_MidRich_4P",
        "HiveCity_Manufactorum_Custom_MidRich_6P",
        "HiveCity_Manufactorum_Custom_SinglePass_6P",
        "HiveCity_Manufactorum_Custom_SinglePass_8P",
        "HiveCity_Manufactorum_Custom_Labyrinth_8P"
    };
    static bool Restricted(string id) =>
        id.Contains("Oath",StringComparison.OrdinalIgnoreCase) ||
        id.Contains("WaveDefense",StringComparison.OrdinalIgnoreCase) ||
        id.Contains("CoopPlateau",StringComparison.OrdinalIgnoreCase);

    internal static bool Lobby(string scene,int modes,bool multiplayer,bool ranked,bool customLobby,bool isPrivate) =>
        multiplayer && !ranked && customLobby && isPrivate &&
        modes is 10 or 11 && Map(scene);

    static bool Map(string scene) => !string.IsNullOrWhiteSpace(scene) &&
        (Maps.Contains(scene,StringComparer.Ordinal) || !Restricted(scene));

    internal static bool Network(int modes,bool network) => network || (modes & 2)!=0;

    internal static bool Allowed(string scene,string field,int modes,bool network,string privateScene=null)
    {
        if(string.IsNullOrWhiteSpace(scene) || string.IsNullOrWhiteSpace(field))return false;
        // BattleSetup modes, distinct from the capabilities on ScenarioConfig (usually 11).
        if(modes is not (9 or 10 or 11))return false;
        bool custom=Maps.Contains(scene,StringComparer.Ordinal);
        if(Network(modes,network))
            return scene==field && scene==privateScene && Map(scene);
        if(custom || Maps.Contains(field,StringComparer.Ordinal))
            return custom && scene==field;
        return !Restricted(scene) && !Restricted(field);
    }
}
