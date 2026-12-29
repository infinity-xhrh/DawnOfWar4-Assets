using System;
using System.Collections.Generic;
using Assets.Code;
using Assets.Code.GameSetup;
using Assets.Code.UI.com.kingart.dow.ui.Party;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem.Collections.Generic;
using Il2CppSystem.Collections.ObjectModel;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Util;
using KingArt.Serialization;
using KingArt.UI.ViewModels;

namespace DoW4CustomMaps;

internal static class Hooks
{
	public static void HasKeyPostfix(string key, ref bool __result)
	{
		if (__result || key == null || key.Length < 12)
		{
			return;
		}
		foreach (Map value in Maps.All.Values)
		{
			if (key.IndexOf(value.Id, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				__result = true;
				break;
			}
		}
	}

	public static void ImageKeyPrefix(ref string identifier)
	{
		identifier = Maps.ArtKey(identifier);
	}

	public static void KeyArtPrefix(ref string scenarioKeyArtworkIdentifier)
	{
		scenarioKeyArtworkIdentifier = Maps.ArtKey(scenarioKeyArtworkIdentifier);
	}

	public static void LobbyRowsPostfix(PartyLobbyViewModel __instance)
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Invalid comparison between Unknown and I4
		try
		{
			GameSetupService gameSetupService = __instance._gameSetupService;
			GameSetupConfig val = ((gameSetupService == null) ? null : gameSetupService.CurrentSetup);
			ObservableCollection<PlayerSlotViewModel> playerSlots = __instance._playerSlots;
			if (val != null && playerSlots != null && (int)val.SetupType != 2)
			{
				int num = Math.Min(val.VisibleSlots, 12);
				int count = ((Collection<PlayerSlotViewModel>)(object)playerSlots).Count;
				while (((Collection<PlayerSlotViewModel>)(object)playerSlots).Count < num)
				{
					((Collection<PlayerSlotViewModel>)(object)playerSlots).Add(__instance.CreateSlot(Il2CppType.Of<PlayerSlotViewModel>()));
				}
				if (((Collection<PlayerSlotViewModel>)(object)playerSlots).Count != count)
				{
					Diag.LogFew("lobby", "rows " + count + " -> " + ((Collection<PlayerSlotViewModel>)(object)playerSlots).Count + " for " + val.VisibleSlots + " slots", 20);
				}
			}
		}
		catch (Exception ex)
		{
			Diag.LogFew("lobby-error", ex.ToString(), 5);
		}
	}

	public static void FileExistsPostfix(string path, ref bool __result)
	{
		if (!__result && Maps.Files.TryGetValue(Maps.Normalize(path), out var value) && Maps.Ensure(value, path))
		{
			__result = true;
		}
	}

	public static bool FileReadPrefix(string path, ref string __result)
	{
		if (!Maps.Files.TryGetValue(Maps.Normalize(path), out var value) || !Maps.Ensure(value, path))
		{
			return true;
		}
		Diag.LogFew("file", "ReadAllText(" + path + ") answered", 40);
		__result = value.Content;
		return false;
	}

	public static void FileListPostfix(string path, ref IEnumerable<string> __result)
	{
		try
		{
			string text = Maps.Normalize(path);
			List<ExtraFile> list = null;
			foreach (KeyValuePair<string, ExtraFile> file in Maps.Files)
			{
				int num = file.Key.LastIndexOf('/');
				if (num >= 0 && file.Key.Substring(0, num) == text)
				{
					(list ?? (list = new List<ExtraFile>())).Add(file.Value);
				}
			}
			if (list == null)
			{
				return;
			}
			List<string> val = ((__result == null) ? new List<string>() : new List<string>(__result));
			string text2 = path.TrimEnd('\\', '/') + "\\";
			string text3 = ((val.Count > 0) ? val[0] : null);
			if (text3 != null)
			{
				int num2 = Math.Max(text3.LastIndexOf('\\'), text3.LastIndexOf('/'));
				text2 = ((num2 >= 0) ? text3.Substring(0, num2 + 1) : "");
			}
			string text4 = path.TrimEnd('\\', '/') + "\\";
			int count = val.Count;
			string text5 = null;
			foreach (ExtraFile item in list)
			{
				if (Maps.Ensure(item, text4 + item.Name))
				{
					text5 = text2 + item.Name;
					if (!val.Contains(text5))
					{
						val.Add(text5);
					}
				}
			}
			Diag.LogFew("file", "GetFiles(" + path + "): " + count + " game entries (like '" + text3 + "') + " + (val.Count - count) + " added" + ((text5 == null) ? "" : (" as '" + text5 + "'")), 40);
			__result = ((Il2CppObjectBase)val).Cast<IEnumerable<string>>();
		}
		catch (Exception ex)
		{
			Diag.LogFew("file-error", "GetFiles(" + path + "): " + ex);
		}
	}

	public static void InitPostfix(ConfigService __instance)
	{
		Inject(__instance, "InitAvailableScenarios");
	}

	public static void FilterPrefix(ConfigService __instance)
	{
		Inject(__instance, "GetFilteredScenarioConfigs");
	}

	private static void Inject(ConfigService svc, string from)
	{
		try
		{
			List<string> availableScenarioConfigNames = svc._availableScenarioConfigNames;
			List<ScenarioConfig> availableScenarioConfigs = svc._availableScenarioConfigs;
			List<BattlefieldConfig> availableBattlefieldConfigs = svc._availableBattlefieldConfigs;
			if (availableScenarioConfigNames == null || availableScenarioConfigs == null || availableBattlefieldConfigs == null)
			{
				Diag.LogFew("inject", from + ": lists not ready");
				return;
			}
			Diag.LogFew("inject", from + ": available names " + availableScenarioConfigNames.Count + ", configs " + availableScenarioConfigs.Count + ", battlefields " + availableBattlefieldConfigs.Count + "; loaded scenarios " + Count<ScenarioConfig>(svc._loadedScenarioConfigs) + ", battlefields " + Count<BattlefieldConfig>(svc._loadedBattlefieldConfigs) + ", plans " + Count<BattlePlanConfig>(svc._loadedBattlePlans));
			if (availableScenarioConfigNames.Count == 0)
			{
				return;
			}
			foreach (Map value in Maps.All.Values)
			{
				if (Maps.Materialize(value))
				{
					if (svc._loadedScenarioConfigs != null)
					{
						svc._loadedScenarioConfigs[value.Id] = value.Scenario;
					}
					if (svc._loadedBattlefieldConfigs != null)
					{
						svc._loadedBattlefieldConfigs[value.Id] = value.Battlefield;
					}
					if (svc._loadedBattlePlans != null)
					{
						svc._loadedBattlePlans[value.Id] = value.BattlePlan;
					}
					if (!availableScenarioConfigNames.Contains(value.Id))
					{
						availableScenarioConfigs.Add(value.Scenario);
						availableBattlefieldConfigs.Add(value.Battlefield);
						availableScenarioConfigNames.Add(value.Id);
						Diag.Log("registered " + value.Id + " with ConfigService (from " + from + ")");
						Plugin.L.LogInfo((object)("Custom map registered: " + value.Id));
					}
					RegisterStatic(value);
				}
			}
		}
		catch (Exception ex)
		{
			Diag.LogFew("inject-error", from + ": " + ex);
		}
	}

	private static int Count<T>(Dictionary<string, T> d)
	{
		return d?.Count ?? (-1);
	}

	private static void RegisterStatic(Map m)
	{
		try
		{
			Dictionary<string, ScenarioConfig> scenarioConfigs = BattleSerializationUtil.ScenarioConfigs;
			if (scenarioConfigs != null)
			{
				scenarioConfigs[m.Id] = m.Scenario;
			}
			Dictionary<string, ScenarioConfig> scenarioConfigsWithoutSceneData = BattleSerializationUtil.ScenarioConfigsWithoutSceneData;
			if (scenarioConfigsWithoutSceneData != null)
			{
				scenarioConfigsWithoutSceneData[m.Id] = m.Scenario;
			}
			Dictionary<string, BattlefieldConfig> battlefieldConfigs = BattleSerializationUtil.BattlefieldConfigs;
			if (battlefieldConfigs != null)
			{
				battlefieldConfigs[m.Id] = m.Battlefield;
			}
			Dictionary<string, BattlefieldConfig> battlefieldConfigsWithoutSceneData = BattleSerializationUtil.BattlefieldConfigsWithoutSceneData;
			if (battlefieldConfigsWithoutSceneData != null)
			{
				battlefieldConfigsWithoutSceneData[m.Id] = m.Battlefield;
			}
			List<string> allScenarioConfigNames = BattleSerializationUtil._allScenarioConfigNames;
			if (allScenarioConfigNames != null && allScenarioConfigNames.Count > 0 && !allScenarioConfigNames.Contains(m.Id))
			{
				allScenarioConfigNames.Add(m.Id);
			}
		}
		catch (Exception ex)
		{
			Diag.LogFew("static-error", m.Id + ": " + ex.Message);
		}
	}

	public static bool LoadScenarioPrefix(string scenarioIdentifier, ref ScenarioConfig __result)
	{
		Map map = Maps.Find(scenarioIdentifier);
		if (map == null)
		{
			return true;
		}
		Diag.LogFew("load", "LoadScenarioConfig(" + scenarioIdentifier + ") answered");
		__result = map.Scenario;
		return false;
	}

	public static bool LoadBattlefieldPrefix(string identifier, ref BattlefieldConfig __result)
	{
		Map map = Maps.Find(identifier);
		if (map == null)
		{
			return true;
		}
		Diag.LogFew("load", "LoadBattlefieldConfig(" + identifier + ") answered");
		__result = map.Battlefield;
		return false;
	}

	public static bool LoadBattlePlanPrefix(string battlePlanIdentifier, ref BattlePlanConfig __result)
	{
		Map map = Maps.Find(battlePlanIdentifier);
		if (map == null)
		{
			return true;
		}
		Diag.LogFew("load", "LoadBattlePlanConfig(" + battlePlanIdentifier + ") answered");
		__result = map.BattlePlan;
		return false;
	}

	public static void LocalizePostfix(string key, ref string __result)
	{
		if (key == null || key.Length < 12)
		{
			return;
		}
		foreach (Map value in Maps.All.Values)
		{
			if (key.IndexOf(value.Id, StringComparison.OrdinalIgnoreCase) >= 0)
			{
				string text = __result;
				__result = ((key.IndexOf("desc", StringComparison.OrdinalIgnoreCase) >= 0) ? value.Description : value.Title);
				Diag.LogFew("loc:" + key, "'" + key + "' was '" + text + "' -> '" + __result + "'", 1);
				break;
			}
		}
	}
}
