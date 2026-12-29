using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DoW4CustomMaps;

internal static class MapBuilder
{
	private sealed class Counter
	{
		private long _next;

		internal Counter(long first)
		{
			_next = first;
		}

		internal long Next()
		{
			return _next++;
		}
	}

	internal static readonly Dictionary<string, string> ResourceStructures = new Dictionary<string, string>
	{
		{ "requisition", "bdg_com_requisition_s1" },
		{ "power_edge", "bdg_com_powernode_edge_s1" },
		{ "power_open", "bdg_com_powernode_open_s1" },
		{ "power_corner", "bdg_com_powernode_corner_s1" }
	};

	private static readonly string[] NumberWords = new string[13]
	{
		"Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
		"Ten", "Eleven", "Twelve"
	};

	private static readonly JsonDocumentOptions DocOptions = new JsonDocumentOptions
	{
		MaxDepth = 256
	};

	private static readonly JsonWriterOptions WriterOptions = new JsonWriterOptions
	{
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		Indented = false
	};

	internal static string BuildBaseTemplate(Recipe recipe, string sourceTemplateJson)
	{
		JsonObject jsonObject = ParseObject(sourceTemplateJson, "base template");
		jsonObject["Identifier"] = JsonValue.Create(recipe.TemplateId, (JsonNodeOptions?)null);
		jsonObject["BattlefieldIdentifier"] = JsonValue.Create(recipe.Id, (JsonNodeOptions?)null);
		JsonArray jsonArray = Arr(jsonObject, "Plots", "base template");
		if (recipe.RemapSlots.Count > 0)
		{
			Remap(jsonArray, recipe.RemapSlots);
		}
		foreach (Recipe.NewSlot addSlot in recipe.AddSlots)
		{
			AddSlotToTemplate(recipe, jsonArray, addSlot);
		}
		return ToJson(jsonObject);
	}

	internal static void BuildConfigs(Recipe recipe, string sourceScenario, string sourceBattlefield, string sourceBattlePlan, out string scenarioJson, out string battlefieldJson, out string battlePlanJson)
	{
		JsonObject jsonObject = ParseObject(sourceScenario, "scenario");
		JsonObject jsonObject2 = ParseObject(sourceBattlefield, "battlefield");
		JsonObject jsonObject3 = ParseObject(sourceBattlePlan, "battle plan");
		JsonObject jsonObject4 = Obj(jsonObject3, "Data", "battle plan");
		JsonArray slots = Arr(Obj(Obj(jsonObject, "BattleSlotsConfig", "scenario"), "BattleSlotConfigs", "scenario"), "items", "scenario");
		if (recipe.RemapSlots.Count > 0)
		{
			Remap(jsonObject4, recipe.RemapSlots);
			SwapCameras(slots, recipe.RemapSlots);
		}
		if (jsonObject4["BattleSlotBaseTemplates"] is JsonArray jsonArray)
		{
			foreach (JsonNode item in jsonArray)
			{
				string text = Str(item?["TemplateIdentifier"]);
				if (recipe.EditsBaseTemplate)
				{
					if (text != recipe.BaseTemplate)
					{
						throw new RecipeException("the source map uses base layout '" + text + "', the recipe names '" + recipe.BaseTemplate + "'");
					}
					item["TemplateIdentifier"] = JsonValue.Create(recipe.TemplateId, (JsonNodeOptions?)null);
				}
			}
		}
		if (recipe.AddSlots.Count > 0 || recipe.Teams > 0 || recipe.Resources.Count > 0)
		{
			long value = 0L;
			TryInt(jsonObject4["NextSUID"], out value);
			Counter counter = new Counter(Math.Max(value, 80000L));
			foreach (Recipe.NewSlot addSlot in recipe.AddSlots)
			{
				AddSlot(jsonObject, jsonObject4, slots, counter, addSlot);
			}
			if (recipe.Teams > 0)
			{
				SetTeams(jsonObject, slots, counter, recipe.Teams);
			}
			foreach (Recipe.ResourcePoint resource in recipe.Resources)
			{
				AddResource(jsonObject4, counter, resource);
			}
			jsonObject4["NextSUID"] = JsonValue.Create(counter.Next() + 1, (JsonNodeOptions?)null);
		}
		jsonObject["Identifier"] = JsonValue.Create(recipe.Id, (JsonNodeOptions?)null);
		jsonObject2["Identifier"] = JsonValue.Create(recipe.Id, (JsonNodeOptions?)null);
		jsonObject3["Identifier"] = JsonValue.Create(recipe.Id, (JsonNodeOptions?)null);
		scenarioJson = ToJson(jsonObject);
		battlefieldJson = ToJson(jsonObject2);
		battlePlanJson = ToJson(jsonObject3);
	}

	internal static string Fingerprint(params string[] jsonTexts)
	{
		StringBuilder stringBuilder = new StringBuilder(1048576);
		for (int i = 0; i < jsonTexts.Length; i++)
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(Clean(jsonTexts[i]), DocOptions);
			Feed(stringBuilder, jsonDocument.RootElement);
			stringBuilder.Append('\n');
		}
		using SHA256 sHA = SHA256.Create();
		byte[] array = sHA.ComputeHash(Encoding.UTF8.GetBytes(stringBuilder.ToString()));
		StringBuilder stringBuilder2 = new StringBuilder(16);
		for (int j = 0; j < 8; j++)
		{
			stringBuilder2.Append(array[j].ToString("x2"));
		}
		return stringBuilder2.ToString();
	}

	private static void Feed(StringBuilder sb, JsonElement e)
	{
		switch (e.ValueKind)
		{
		case JsonValueKind.Object:
			sb.Append('{');
			foreach (JsonProperty item in e.EnumerateObject())
			{
				sb.Append(item.Name).Append(':');
				Feed(sb, item.Value);
				sb.Append(',');
			}
			sb.Append('}');
			break;
		case JsonValueKind.Array:
			sb.Append('[');
			foreach (JsonElement item2 in e.EnumerateArray())
			{
				Feed(sb, item2);
				sb.Append(',');
			}
			sb.Append(']');
			break;
		case JsonValueKind.String:
			sb.Append('"').Append(e.GetString()).Append('"');
			break;
		default:
			sb.Append(e.GetRawText());
			break;
		}
	}

	private static void SwapCameras(JsonArray slots, Dictionary<long, long> mapping)
	{
		Dictionary<long, KeyValuePair<JsonNode, JsonNode>> dictionary = new Dictionary<long, KeyValuePair<JsonNode, JsonNode>>();
		Dictionary<long, JsonObject> dictionary2 = new Dictionary<long, JsonObject>();
		foreach (JsonNode slot in slots)
		{
			if (slot is JsonObject jsonObject && TryInt(jsonObject["BattleSlotId"], out var value) && value >= 1)
			{
				dictionary2[value] = jsonObject;
				dictionary[value] = new KeyValuePair<JsonNode, JsonNode>(jsonObject["CameraStartPosition"], jsonObject["CameraStartRotation"]);
			}
		}
		List<KeyValuePair<JsonObject, KeyValuePair<JsonNode, JsonNode>>> list = new List<KeyValuePair<JsonObject, KeyValuePair<JsonNode, JsonNode>>>();
		foreach (KeyValuePair<long, long> item in mapping)
		{
			if (!dictionary.TryGetValue(item.Key, out var value2) || !dictionary2.TryGetValue(item.Value, out var value3))
			{
				throw new RecipeException("remapSlots names player " + item.Key + " -> " + item.Value + ", which the map does not have");
			}
			list.Add(new KeyValuePair<JsonObject, KeyValuePair<JsonNode, JsonNode>>(value3, new KeyValuePair<JsonNode, JsonNode>(Clone(value2.Key), Clone(value2.Value))));
		}
		foreach (KeyValuePair<JsonObject, KeyValuePair<JsonNode, JsonNode>> item2 in list)
		{
			item2.Key["CameraStartPosition"] = item2.Value.Key;
			item2.Key["CameraStartRotation"] = item2.Value.Value;
		}
	}

	private static void AddSlot(JsonObject scenario, JsonObject data, JsonArray slots, Counter suids, Recipe.NewSlot n)
	{
		JsonObject jsonObject = null;
		foreach (JsonNode slot in slots)
		{
			if (slot is JsonObject jsonObject2 && IntIs(jsonObject2["BattleSlotId"], n.Slot))
			{
				throw new RecipeException("the map already has player " + n.Slot);
			}
			if (jsonObject == null && slot is JsonObject jsonObject3 && IntIs(jsonObject3["BattleSlotId"], n.Like))
			{
				jsonObject = jsonObject3;
			}
		}
		if (jsonObject == null)
		{
			throw new RecipeException("the map has no player " + n.Like + " to copy");
		}
		string text = ((n.Slot < NumberWords.Length) ? NumberWords[n.Slot] : n.Slot.ToString());
		long[] array = new long[2];
		JsonArray jsonArray = Arr(data, "BattleSlotScriptGroups", "battle plan");
		string[] array2 = new string[2] { "Units", "Structures" };
		for (int i = 0; i < 2; i++)
		{
			array[i] = suids.Next();
			jsonArray.Add(new JsonObject((JsonNodeOptions?)null)
			{
				["SUID"] = JsonValue.Create(array[i], (JsonNodeOptions?)null),
				["Identifier"] = JsonValue.Create("Player" + text + "BattleSlot All " + array2[i], (JsonNodeOptions?)null),
				["Members"] = new JsonArray((JsonNodeOptions?)null),
				["IsInternal"] = JsonValue.Create(value: true, (JsonNodeOptions?)null)
			});
		}
		JsonArray jsonArray2 = Arr(data, "InstantActions", "battle plan");
		JsonObject jsonObject4 = null;
		foreach (JsonNode item in jsonArray2)
		{
			if (item is JsonObject jsonObject5 && (Str(jsonObject5["$type"]) ?? "").Contains("SpawnChosenHero") && IntIs(jsonObject5["BattleSlotId"], n.Like))
			{
				jsonObject4 = jsonObject5;
				break;
			}
		}
		JsonNode jsonNode = jsonObject4?["SpawnPosition"]?["Position"];
		if (jsonNode == null)
		{
			throw new RecipeException("player " + n.Like + " has no hero spawn to copy");
		}
		double dx = n.MusterX - Num(jsonNode["X"]);
		double dy = n.MusterY - Num(jsonNode["Y"]);
		Dictionary<long, long> like = new Dictionary<long, long> { { n.Like, n.Slot } };
		List<JsonNode> list = new List<JsonNode>();
		foreach (JsonNode item2 in jsonArray2)
		{
			if (item2 is JsonObject jsonObject6 && IntIs(jsonObject6["BattleSlotId"], n.Like) && (Str(jsonObject6["$type"]) ?? "").Contains("Spawn"))
			{
				list.Add(CloneForNewSlot(jsonObject6));
			}
		}
		foreach (JsonNode item3 in list)
		{
			jsonArray2.Add(item3);
		}
		JsonArray jsonArray3 = Arr(data, "Triggers", "battle plan");
		JsonObject jsonObject7 = null;
		foreach (JsonNode item4 in jsonArray3)
		{
			if (jsonObject7 != null || !(item4 is JsonObject jsonObject8) || !(jsonObject8["Actions"] is JsonArray jsonArray4))
			{
				continue;
			}
			foreach (JsonNode item5 in jsonArray4)
			{
				if (item5 is JsonObject jsonObject9 && IntIs(jsonObject9["BattleSlotId"], n.Like))
				{
					jsonObject7 = jsonObject8;
					break;
				}
			}
		}
		if (jsonObject7 == null)
		{
			throw new RecipeException("player " + n.Like + " has no starting-units trigger to copy");
		}
		JsonNode jsonNode2 = CloneForNewSlot(jsonObject7);
		jsonNode2["Identifier"] = JsonValue.Create("BaseSpawn_Player" + n.Slot.ToString("00"), (JsonNodeOptions?)null);
		jsonArray3.Add(jsonNode2);
		JsonArray jsonArray5 = Arr(data, "BattleSlotBaseTemplates", "battle plan");
		JsonNode jsonNode3 = null;
		foreach (JsonNode item6 in jsonArray5)
		{
			if (item6 is JsonObject jsonObject10 && IntIs(jsonObject10["BattleSlotId"], n.Like))
			{
				jsonNode3 = Clone(jsonObject10);
				break;
			}
		}
		if (jsonNode3 == null)
		{
			throw new RecipeException("player " + n.Like + " has no base layout to copy");
		}
		jsonNode3["SUID"] = JsonValue.Create(suids.Next(), (JsonNodeOptions?)null);
		jsonNode3["BattleSlotId"] = JsonValue.Create(n.Slot, (JsonNodeOptions?)null);
		jsonArray5.Add(jsonNode3);
		JsonNode jsonNode4 = Clone(jsonObject);
		jsonNode4["BattleSlotId"] = JsonValue.Create(n.Slot, (JsonNodeOptions?)null);
		jsonNode4["DisplayName"] = JsonValue.Create("Player" + n.Slot + " BattleSlot", (JsonNodeOptions?)null);
		jsonNode4["AssignedPlayerId"] = JsonValue.Create(n.Slot, (JsonNodeOptions?)null);
		jsonNode4["CameraStartPosition"] = Point(n.MusterX, n.MusterY);
		jsonNode4["CameraStartRotation"] = JsonValue.Create(n.CameraRotation, (JsonNodeOptions?)null);
		jsonNode4["Color"] = new JsonObject((JsonNodeOptions?)null)
		{
			["R"] = JsonValue.Create(n.Color[0], (JsonNodeOptions?)null),
			["G"] = JsonValue.Create(n.Color[1], (JsonNodeOptions?)null),
			["B"] = JsonValue.Create(n.Color[2], (JsonNodeOptions?)null),
			["A"] = JsonValue.Create(1.0, (JsonNodeOptions?)null)
		};
		jsonNode4["ChosenTeam"] = JsonValue.Create(n.Team, (JsonNodeOptions?)null);
		jsonNode4["DefaultTeam"] = JsonValue.Create(n.Team, (JsonNodeOptions?)null);
		jsonNode4["AllUnitsScriptGroupId"] = JsonValue.Create(array[0], (JsonNodeOptions?)null);
		jsonNode4["AllStructuresScriptGroupId"] = JsonValue.Create(array[1], (JsonNodeOptions?)null);
		slots.Add(jsonNode4);
		JsonNode CloneForNewSlot(JsonNode node)
		{
			JsonNode jsonNode5 = Clone(node);
			Renumber(jsonNode5, suids);
			Remap(jsonNode5, like);
			Shift(jsonNode5, dx, dy);
			return jsonNode5;
		}
	}

	private static void AddSlotToTemplate(Recipe recipe, JsonArray plots, Recipe.NewSlot n)
	{
		JsonObject jsonObject = null;
		long num = 0L;
		foreach (JsonNode plot in plots)
		{
			if (!(plot is JsonObject jsonObject2))
			{
				continue;
			}
			if (TryInt(jsonObject2["Id"], out var value))
			{
				num = Math.Max(num, value);
			}
			if (jsonObject != null || !(Str(jsonObject2["Identifier"]) == "plot_hqs") || !(jsonObject2["StructureLegalResults"] is JsonArray { Count: >0 }) || !(jsonObject2["StartingStructures"] is JsonArray jsonArray2))
			{
				continue;
			}
			foreach (JsonNode item in jsonArray2)
			{
				if (IntIs(item?["BattleSlotId"], n.Like))
				{
					jsonObject = jsonObject2;
					break;
				}
			}
		}
		if (jsonObject == null)
		{
			throw new RecipeException("the base layout has no headquarters plot for player " + n.Like);
		}
		JsonObject jsonObject3 = (JsonObject)Clone(jsonObject);
		JsonNode jsonNode = jsonObject3["Position"];
		Shift(jsonObject3, n.HqX - Num(jsonNode["X"]), n.HqY - Num(jsonNode["Y"]));
		jsonObject3["Id"] = JsonValue.Create(num + 1, (JsonNodeOptions?)null);
		foreach (JsonNode item2 in (JsonArray)jsonObject3["StartingStructures"])
		{
			item2["BattleSlotId"] = JsonValue.Create(n.Slot, (JsonNodeOptions?)null);
		}
		plots.Add(jsonObject3);
		GiveTurrets(plots, n.TurretPlots, recipe.StandardTurrets, n.Slot);
		GiveTurrets(plots, n.HeavyTurretPlots, recipe.HeavyTurrets, n.Slot);
	}

	private static void GiveTurrets(JsonArray plots, List<long> plotIds, List<string> structures, long slot)
	{
		foreach (long plotId in plotIds)
		{
			JsonObject jsonObject = null;
			foreach (JsonNode plot in plots)
			{
				if (plot is JsonObject jsonObject2 && IntIs(jsonObject2["Id"], plotId) && Str(jsonObject2["Identifier"]) == "plot_fortifications")
				{
					jsonObject = jsonObject2;
					break;
				}
			}
			if (jsonObject == null)
			{
				throw new RecipeException("the base layout has no fortification plot " + plotId);
			}
			if (jsonObject["StartingStructures"] is JsonArray { Count: >0 })
			{
				throw new RecipeException("fortification plot " + plotId + " already belongs to a player");
			}
			JsonArray jsonArray2 = new JsonArray((JsonNodeOptions?)null);
			foreach (string structure in structures)
			{
				jsonArray2.Add(new JsonObject((JsonNodeOptions?)null)
				{
					["BattleSlotId"] = JsonValue.Create(slot, (JsonNodeOptions?)null),
					["StructureIdentifier"] = JsonValue.Create(structure, (JsonNodeOptions?)null)
				});
			}
			jsonObject["StartingStructures"] = jsonArray2;
		}
	}

	private static void SetTeams(JsonObject scenario, JsonArray slots, Counter suids, int count)
	{
		JsonArray jsonArray = Arr(scenario, "TeamConfigs", "scenario");
		if (jsonArray.Count == 0)
		{
			throw new RecipeException("the map has no teams to copy");
		}
		long num = 0L;
		foreach (JsonNode item in jsonArray)
		{
			if (TryInt(item?["TeamId"], out var value))
			{
				num = Math.Max(num, value);
			}
		}
		for (long num2 = num + 1; num2 <= count; num2++)
		{
			JsonNode jsonNode = Clone(jsonArray[jsonArray.Count - 1]);
			jsonNode["TeamId"] = JsonValue.Create(num2, (JsonNodeOptions?)null);
			Renumber(jsonNode, suids);
			jsonArray.Add(jsonNode);
		}
		foreach (JsonNode slot in slots)
		{
			if (slot is JsonObject jsonObject && TryInt(jsonObject["BattleSlotId"], out var value2) && value2 >= 1)
			{
				JsonArray jsonArray2 = new JsonArray((JsonNodeOptions?)null);
				for (long num3 = 1L; num3 <= count; num3++)
				{
					jsonArray2.Add(JsonValue.Create(num3, (JsonNodeOptions?)null));
				}
				jsonObject["AvailableTeams"] = jsonArray2;
			}
		}
	}

	private static void AddResource(JsonObject data, Counter suids, Recipe.ResourcePoint point)
	{
		JsonArray jsonArray = Arr(data, "InstantActions", "battle plan");
		string value = ((point.Kind == "requisition") ? "bdg_com_requisition_s1" : "bdg_com_powernode");
		JsonNode jsonNode = null;
		foreach (JsonNode item in jsonArray)
		{
			if (item is JsonObject jsonObject && IntIs(jsonObject["BattleSlotId"], 0L) && (Str(jsonObject["StructureIdentifier"]) ?? "").StartsWith(value, StringComparison.Ordinal))
			{
				jsonNode = Clone(jsonObject);
				break;
			}
		}
		if (jsonNode == null || !(jsonNode["SpawnPosition"] is JsonObject jsonObject2))
		{
			throw new RecipeException("the map has no " + ((point.Kind == "requisition") ? "requisition point" : "power node") + " to copy");
		}
		jsonNode["SUID"] = JsonValue.Create(suids.Next(), (JsonNodeOptions?)null);
		jsonNode["StructureIdentifier"] = JsonValue.Create(ResourceStructures[point.Kind], (JsonNodeOptions?)null);
		jsonNode["Direction"] = JsonValue.Create((point.FacingDegrees == 180.0) ? Math.PI : (point.FacingDegrees * Math.PI / 180.0), (JsonNodeOptions?)null);
		jsonNode["Position"] = Point(point.X, point.Y);
		jsonObject2["Position"] = Point(point.X, point.Y);
		jsonArray.Add(jsonNode);
	}

	private static void Remap(JsonNode node, Dictionary<long, long> mapping)
	{
		if (node is JsonObject jsonObject)
		{
			{
				foreach (KeyValuePair<string, JsonNode> item in new List<KeyValuePair<string, JsonNode>>(jsonObject))
				{
					if (item.Key == "BattleSlotId" && TryInt(item.Value, out var value) && mapping.TryGetValue(value, out var value2))
					{
						jsonObject[item.Key] = JsonValue.Create(value2, (JsonNodeOptions?)null);
					}
					else
					{
						Remap(item.Value, mapping);
					}
				}
				return;
			}
		}
		if (!(node is JsonArray jsonArray))
		{
			return;
		}
		foreach (JsonNode item2 in jsonArray)
		{
			Remap(item2, mapping);
		}
	}

	private static void Shift(JsonNode node, double dx, double dy)
	{
		if (node is JsonObject jsonObject)
		{
			if (jsonObject.Count != 2 || !jsonObject.ContainsKey("X") || !jsonObject.ContainsKey("Y"))
			{
				foreach (KeyValuePair<string, JsonNode> item in new List<KeyValuePair<string, JsonNode>>(jsonObject))
				{
					if (item.Key != "Direction")
					{
						Shift(item.Value, dx, dy);
					}
				}
				return;
			}
			double value = Num(jsonObject["X"]) + dx;
			double value2 = Num(jsonObject["Y"]) + dy;
			jsonObject["X"] = JsonValue.Create(value, (JsonNodeOptions?)null);
			jsonObject["Y"] = JsonValue.Create(value2, (JsonNodeOptions?)null);
		}
		else
		{
			if (!(node is JsonArray jsonArray))
			{
				return;
			}
			foreach (JsonNode item2 in jsonArray)
			{
				Shift(item2, dx, dy);
			}
		}
	}

	private static void Renumber(JsonNode node, Counter suids)
	{
		if (node is JsonObject jsonObject)
		{
			if (TryInt(jsonObject["SUID"], out var value) && value >= 0)
			{
				jsonObject["SUID"] = JsonValue.Create(suids.Next(), (JsonNodeOptions?)null);
			}
			{
				foreach (KeyValuePair<string, JsonNode> item in new List<KeyValuePair<string, JsonNode>>(jsonObject))
				{
					Renumber(item.Value, suids);
				}
				return;
			}
		}
		if (!(node is JsonArray jsonArray))
		{
			return;
		}
		foreach (JsonNode item2 in jsonArray)
		{
			Renumber(item2, suids);
		}
	}

	internal static string Clean(string text)
	{
		if (string.IsNullOrEmpty(text) || text[0] != '\ufeff')
		{
			return text;
		}
		return text.Substring(1);
	}

	private static JsonObject ParseObject(string json, string what)
	{
		JsonNode jsonNode;
		try
		{
			jsonNode = JsonNode.Parse(Clean(json), null, DocOptions);
		}
		catch (JsonException ex)
		{
			throw new RecipeException("the " + what + " is not readable: " + ex.Message);
		}
		return (jsonNode as JsonObject) ?? throw new RecipeException("the " + what + " is not a JSON object");
	}

	private static string ToJson(JsonNode node)
	{
		if (node == null)
		{
			return "null";
		}
		using MemoryStream memoryStream = new MemoryStream();
		using (Utf8JsonWriter writer = new Utf8JsonWriter((Stream)memoryStream, WriterOptions))
		{
			node.WriteTo(writer);
		}
		return Encoding.UTF8.GetString(memoryStream.ToArray());
	}

	private static JsonNode Clone(JsonNode node)
	{
		if (node != null)
		{
			return JsonNode.Parse(ToJson(node), null, DocOptions);
		}
		return null;
	}

	private static JsonObject Point(double x, double y)
	{
		return new JsonObject((JsonNodeOptions?)null)
		{
			["X"] = JsonValue.Create(x, (JsonNodeOptions?)null),
			["Y"] = JsonValue.Create(y, (JsonNodeOptions?)null)
		};
	}

	private static JsonObject Obj(JsonObject parent, string name, string what)
	{
		return (parent[name] as JsonObject) ?? throw new RecipeException("the " + what + " has no \"" + name + "\" section");
	}

	private static JsonArray Arr(JsonObject parent, string name, string what)
	{
		return (parent[name] as JsonArray) ?? throw new RecipeException("the " + what + " has no \"" + name + "\" list");
	}

	private static string Str(JsonNode node)
	{
		if (!(node is JsonValue jsonValue) || !jsonValue.TryGetValue<string>(out string value))
		{
			return null;
		}
		return value;
	}

	private static bool TryInt(JsonNode node, out long value)
	{
		value = 0L;
		if (!(node is JsonValue jsonValue))
		{
			return false;
		}
		if (jsonValue.TryGetValue<JsonElement>(out var value2))
		{
			if (value2.ValueKind == JsonValueKind.Number)
			{
				return value2.TryGetInt64(out value);
			}
			return false;
		}
		if (jsonValue.TryGetValue<long>(out value))
		{
			return true;
		}
		if (jsonValue.TryGetValue<int>(out var value3))
		{
			value = value3;
			return true;
		}
		return false;
	}

	private static bool IntIs(JsonNode node, long expected)
	{
		if (TryInt(node, out var value))
		{
			return value == expected;
		}
		return false;
	}

	private static double Num(JsonNode node)
	{
		if (node is JsonValue jsonValue)
		{
			if (jsonValue.TryGetValue<JsonElement>(out var value) && value.ValueKind == JsonValueKind.Number)
			{
				return value.GetDouble();
			}
			if (jsonValue.TryGetValue<double>(out var value2))
			{
				return value2;
			}
			if (jsonValue.TryGetValue<long>(out var value3))
			{
				return value3;
			}
			if (jsonValue.TryGetValue<int>(out var value4))
			{
				return value4;
			}
		}
		throw new RecipeException("a number was expected in the map data");
	}
}
