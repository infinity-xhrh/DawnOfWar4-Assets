using KingArt.BattleLib.Config;

namespace DoW4CustomMaps;

internal sealed class Map
{
	internal string Id;

	internal string ScenarioJson;

	internal string BattlefieldJson;

	internal string BattlePlanJson;

	internal string Title;

	internal string Description;

	internal string ArtSource;

	internal ScenarioConfig Scenario;

	internal BattlefieldConfig Battlefield;

	internal BattlePlanConfig BattlePlan;

	internal bool Ready;

	internal bool Failed;

	internal Recipe Recipe;

	internal ExtraFile TemplateFile;
}
