using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Util;
using KingArt.GameCore.Utils;
using Newtonsoft.Json;

namespace DoW4CustomMaps;

internal static class Maps
{
	internal static readonly Dictionary<string, Map> All = new Dictionary<string, Map>(StringComparer.Ordinal);

	internal static readonly Dictionary<string, ExtraFile> Files = new Dictionary<string, ExtraFile>(StringComparer.Ordinal);

	internal static void DiscoverRecipes(string root)
	{
		if (!Directory.Exists(root))
		{
			Diag.Log("no recipes folder at " + root);
			return;
		}
		string[] files = Directory.GetFiles(root, "*.json");
		Array.Sort(files, (IComparer<string>?)StringComparer.Ordinal);
		string[] array = files;
		foreach (string path in array)
		{
			string fileName = Path.GetFileName(path);
			try
			{
				Recipe recipe = Recipe.Parse(File.ReadAllText(path));
				if (All.ContainsKey(recipe.Id))
				{
					Diag.Log("recipe " + fileName + ": a map with id " + recipe.Id + " is already there; recipe not used");
					continue;
				}
				Map map = new Map
				{
					Id = recipe.Id,
					Title = recipe.Title,
					Description = recipe.Description,
					ArtSource = (recipe.Art ?? recipe.Source),
					Recipe = recipe
				};
				if (recipe.EditsBaseTemplate)
				{
					map.TemplateFile = new ExtraFile
					{
						Name = recipe.TemplateId + ".json",
						Owner = map
					};
					Files[Normalize("/config/ScriptingTemplates/BaseTemplates/" + map.TemplateFile.Name)] = map.TemplateFile;
				}
				All[recipe.Id] = map;
				Diag.Log("recipe found: " + fileName + " -> " + recipe.Id + " (from " + recipe.Source + ")");
			}
			catch (Exception ex)
			{
				Plugin.L.LogError((object)("Recipe " + fileName + " could not be used: " + ex.Message));
				Diag.Log("RECIPE READ FAILED " + fileName + ": " + ex);
			}
		}
	}

	private static void Fail(Map m, string step, Exception e)
	{
		m.Failed = true;
		Plugin.L.LogError((object)("Custom map " + m.Id + " was not added (" + step + "): " + e.Message));
		Diag.Log("MAP FAILED " + m.Id + " (" + step + "): " + e);
	}

	private static void CheckFingerprint(Map m, string what, string expected, string actual)
	{
		Diag.Log(m.Id + ": fingerprint of the game's " + what + " is " + actual + (string.IsNullOrEmpty(expected) ? "" : ((expected == actual) ? " (as the recipe expects)" : (" (the recipe expects " + expected + ")"))));
		if (!string.IsNullOrEmpty(expected) && expected != actual)
		{
			Plugin.L.LogWarning((object)("Custom map " + m.Id + ": the game's " + what + " differs from the version this recipe was written for (a game update?). The map is built anyway; if it misbehaves, look for an updated recipe."));
		}
	}

	private static void WriteBuilt(Map m, string name, string content)
	{
		if (!Plugin.Diagnostics.Value)
		{
			return;
		}
		try
		{
			string text = Path.Combine(Diag.Dir, "built", m.Id);
			Directory.CreateDirectory(text);
			File.WriteAllText(Path.Combine(text, name), content);
		}
		catch (Exception ex)
		{
			Diag.Log("could not write built " + name + " for " + m.Id + ": " + ex.Message);
		}
	}

	internal static bool Ensure(ExtraFile f, string path)
	{
		if (f.Content != null)
		{
			return true;
		}
		Map owner = f.Owner;
		if (f.Failed || owner == null || owner.Recipe == null || owner.Failed)
		{
			return false;
		}
		try
		{
			int num = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
			string text = path.Substring(0, num + 1) + owner.Recipe.BaseTemplate + ".json";
			string text2 = FileUtil.ReadAllText(text);
			if (string.IsNullOrEmpty(text2))
			{
				throw new RecipeException("the game has no base layout '" + owner.Recipe.BaseTemplate + "'");
			}
			CheckFingerprint(owner, "base layout", owner.Recipe.ExpectBaseTemplate, MapBuilder.Fingerprint(text2));
			f.Content = MapBuilder.BuildBaseTemplate(owner.Recipe, text2);
			Diag.Log("built base layout " + f.Name + " from " + text + " (" + f.Content.Length + " chars)");
			WriteBuilt(owner, "basetemplate.json", f.Content);
			return true;
		}
		catch (Exception e)
		{
			f.Failed = true;
			Fail(owner, "base layout", e);
			return false;
		}
	}

	private static void BuildFromRecipe(Map m)
	{
		Recipe recipe = m.Recipe;
		JsonSerializerSettings serializerSettings = BattleSerializationUtil.SerializerSettings;
		ScenarioConfig val;
		BattlefieldConfig val2;
		BattlePlanConfig val3;
		try
		{
			val = BattleSerializationUtil.LoadScenarioConfig(recipe.Source, true, true);
			val2 = BattleSerializationUtil.LoadBattlefieldConfig(recipe.Source, true, true);
			val3 = BattleSerializationUtil.LoadBattlePlanConfig(recipe.Source);
		}
		catch (Exception ex)
		{
			throw new RecipeException("the game's map '" + recipe.Source + "' could not be loaded: " + ex.Message);
		}
		if (val == null || val2 == null || val3 == null)
		{
			throw new RecipeException("this version of the game has no map '" + recipe.Source + "'");
		}
		string text = JsonConvert.SerializeObject((Object)(object)val, (Formatting)0, serializerSettings);
		string text2 = JsonConvert.SerializeObject((Object)(object)val2, (Formatting)0, serializerSettings);
		string text3 = JsonConvert.SerializeObject((Object)(object)val3, (Formatting)0, serializerSettings);
		CheckFingerprint(m, "map data", recipe.ExpectConfigs, MapBuilder.Fingerprint(text, text2, text3));
		MapBuilder.BuildConfigs(recipe, text, text2, text3, out var scenarioJson, out var battlefieldJson, out var battlePlanJson);
		m.ScenarioJson = scenarioJson;
		m.BattlefieldJson = battlefieldJson;
		m.BattlePlanJson = battlePlanJson;
		Diag.Log("built " + m.Id + " from " + recipe.Source + " (" + scenarioJson.Length + " / " + battlefieldJson.Length + " / " + battlePlanJson.Length + " chars)");
		WriteBuilt(m, "scenario.json", scenarioJson);
		WriteBuilt(m, "battlefield.json", battlefieldJson);
		WriteBuilt(m, "battleplan.json", battlePlanJson);
	}

	internal static string ArtKey(string key)
	{
		if (key == null || key.Length < 12)
		{
			return key;
		}
		Map map = null;
		foreach (Map value in All.Values)
		{
			if (value.ArtSource != null && key.StartsWith(value.Id, StringComparison.OrdinalIgnoreCase) && (map == null || value.Id.Length > map.Id.Length))
			{
				map = value;
			}
		}
		if (map == null)
		{
			return key;
		}
		string text = map.ArtSource + key.Substring(map.Id.Length);
		Diag.LogFew("art:" + key, "'" + key + "' -> '" + text + "'", 1);
		return text;
	}

	internal static string Normalize(string path)
	{
		if (path == null)
		{
			return "";
		}
		string text = path.Replace('\\', '/').ToLowerInvariant();
		int num = text.LastIndexOf("/config/", StringComparison.Ordinal);
		return ((num >= 0) ? text.Substring(num + 8) : text).Trim('/');
	}

	internal static void Discover(string root)
	{
		if (!Directory.Exists(root))
		{
			Diag.Log("no maps folder at " + root);
			return;
		}
		string[] directories = Directory.GetDirectories(root);
		foreach (string text in directories)
		{
			string fileName = Path.GetFileName(text);
			try
			{
				Map map = new Map
				{
					Id = fileName,
					ScenarioJson = File.ReadAllText(Path.Combine(text, "scenario.json")),
					BattlefieldJson = File.ReadAllText(Path.Combine(text, "battlefield.json")),
					BattlePlanJson = File.ReadAllText(Path.Combine(text, "battleplan.json")),
					Title = fileName,
					Description = ""
				};
				string path = Path.Combine(text, "meta.json");
				if (File.Exists(path))
				{
					using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(path));
					if (jsonDocument.RootElement.TryGetProperty("title", out var value))
					{
						map.Title = value.GetString();
					}
					if (jsonDocument.RootElement.TryGetProperty("description", out var value2))
					{
						map.Description = value2.GetString();
					}
					if (jsonDocument.RootElement.TryGetProperty("art", out var value3) || jsonDocument.RootElement.TryGetProperty("source", out value3))
					{
						map.ArtSource = value3.GetString();
					}
				}
				All[fileName] = map;
				string text2 = Path.Combine(text, "config");
				if (Directory.Exists(text2))
				{
					string[] files = Directory.GetFiles(text2, "*", SearchOption.AllDirectories);
					foreach (string path2 in files)
					{
						string text3 = Normalize("/config/" + Path.GetRelativePath(text2, path2));
						Files[text3] = new ExtraFile
						{
							Name = Path.GetFileName(path2),
							Content = File.ReadAllText(path2)
						};
						Diag.Log("extra config file: " + text3);
					}
				}
				Diag.Log("pack found: " + fileName + " (" + map.ScenarioJson.Length + " / " + map.BattlefieldJson.Length + " / " + map.BattlePlanJson.Length + " chars)");
			}
			catch (Exception ex)
			{
				Plugin.L.LogError((object)("Pack " + fileName + " could not be read: " + ex.Message));
				Diag.Log("PACK READ FAILED " + fileName + ": " + ex);
			}
		}
	}

	internal static bool Materialize(Map m)
	{
		//IL_015e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Unknown result type (might be due to invalid IL or missing references)
		//IL_0182: Unknown result type (might be due to invalid IL or missing references)
		//IL_0187: Unknown result type (might be due to invalid IL or missing references)
		if (m.Ready)
		{
			return true;
		}
		if (m.Failed)
		{
			return false;
		}
		if (m.Recipe != null && m.TemplateFile != null && !m.TemplateFile.Ready)
		{
			if (m.TemplateFile.Failed)
			{
				m.Failed = true;
				return false;
			}
			Diag.LogFew("waiting:" + m.Id, "base layout not asked for yet; the map is added once it is", 2);
			return false;
		}
		try
		{
			if (m.Recipe != null && m.ScenarioJson == null)
			{
				BuildFromRecipe(m);
			}
			JsonSerializerSettings serializerSettings = BattleSerializationUtil.SerializerSettings;
			m.Scenario = ((Il2CppObjectBase)JsonConvert.DeserializeObject(m.ScenarioJson, Il2CppType.Of<ScenarioConfig>(), serializerSettings)).Cast<ScenarioConfig>();
			m.Battlefield = ((Il2CppObjectBase)JsonConvert.DeserializeObject(m.BattlefieldJson, Il2CppType.Of<BattlefieldConfig>(), serializerSettings)).Cast<BattlefieldConfig>();
			m.BattlePlan = ((Il2CppObjectBase)JsonConvert.DeserializeObject(m.BattlePlanJson, Il2CppType.Of<BattlePlanConfig>(), serializerSettings)).Cast<BattlePlanConfig>();
			if (m.Scenario == null || m.Battlefield == null || m.BattlePlan == null)
			{
				throw new Exception("a config deserialized to null");
			}
			if (m.Scenario.Identifier != m.Id)
			{
				throw new Exception("scenario Identifier '" + m.Scenario.Identifier + "' does not match the map's id");
			}
			m.Ready = true;
			string[] obj = new string[8] { "materialized ", m.Id, ": type ", null, null, null, null, null };
			ScenarioModes scenarioType = m.Scenario.ScenarioType;
			obj[3] = ((object)(ScenarioModes)(ref scenarioType)/*cast due to .constrained prefix*/).ToString();
			obj[4] = ", show ";
			ScenarioShowMenu showInMenu = m.Scenario.ShowInMenu;
			obj[5] = ((object)(ScenarioShowMenu)(ref showInMenu)/*cast due to .constrained prefix*/).ToString();
			obj[6] = ", battlefield scenes ";
			obj[7] = ((m.Battlefield.Scenes == null) ? (-1) : ((Il2CppArrayBase<string>)(object)m.Battlefield.Scenes).Length).ToString();
			Diag.Log(string.Concat(obj));
			if (Plugin.Diagnostics.Value)
			{
				try
				{
					string text = Path.Combine(Diag.Dir, "roundtrip", m.Id);
					Directory.CreateDirectory(text);
					File.WriteAllText(Path.Combine(text, "scenario.json"), JsonConvert.SerializeObject((Object)(object)m.Scenario, (Formatting)1, serializerSettings));
					File.WriteAllText(Path.Combine(text, "battlefield.json"), JsonConvert.SerializeObject((Object)(object)m.Battlefield, (Formatting)1, serializerSettings));
					File.WriteAllText(Path.Combine(text, "battleplan.json"), JsonConvert.SerializeObject((Object)(object)m.BattlePlan, (Formatting)1, serializerSettings));
				}
				catch (Exception ex)
				{
					Diag.Log("roundtrip write failed for " + m.Id + ": " + ex.Message);
				}
			}
			return true;
		}
		catch (Exception e)
		{
			Fail(m, (m.Recipe != null && m.ScenarioJson == null) ? "applying the recipe" : "loading", e);
			return false;
		}
	}

	internal static Map Find(string id)
	{
		if (id == null || !All.TryGetValue(id, out var value) || !Materialize(value))
		{
			return null;
		}
		return value;
	}
}
