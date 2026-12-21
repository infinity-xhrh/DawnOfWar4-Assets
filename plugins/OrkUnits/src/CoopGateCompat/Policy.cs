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
        id.Contains("Highlands_PrismSite_WaveDefense",StringComparison.OrdinalIgnoreCase) ||
        id.Contains("CoopPlateau",StringComparison.OrdinalIgnoreCase);

    internal static bool Allowed(string scene,string field,int modes,bool network)
    {
        if(string.IsNullOrWhiteSpace(scene) || string.IsNullOrWhiteSpace(field))return false;
        // BattleSetup modes, distinct from the capabilities on ScenarioConfig (usually 11).
        if(modes is not (9 or 10 or 11))return false;
        bool custom=Maps.Contains(scene,StringComparer.Ordinal);
        if(network || modes!=9 || custom || Maps.Contains(field,StringComparer.Ordinal))
            return custom && scene==field;
        return !Restricted(scene) && !Restricted(field);
    }
}
