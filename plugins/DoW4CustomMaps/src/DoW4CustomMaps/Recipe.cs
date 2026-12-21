using System.Collections.Generic;
using System.Text.Json;

namespace DoW4CustomMaps;

internal sealed class Recipe
{
	internal sealed class NewSlot
	{
		internal long Slot;

		internal long Like;

		internal long Team;

		internal double HqX;

		internal double HqY;

		internal double MusterX;

		internal double MusterY;

		internal double CameraRotation;

		internal double[] Color;

		internal List<long> TurretPlots = new List<long>();

		internal List<long> HeavyTurretPlots = new List<long>();
	}

	internal sealed class ResourcePoint
	{
		internal string Kind;

		internal double X;

		internal double Y;

		internal double FacingDegrees;
	}

	internal string Id;

	internal string Source;

	internal string BaseTemplate;

	internal string Title;

	internal string Description;

	internal string Art;

	internal string ExpectConfigs;

	internal string ExpectBaseTemplate;

	internal Dictionary<long, long> RemapSlots = new Dictionary<long, long>();

	internal List<NewSlot> AddSlots = new List<NewSlot>();

	internal List<ResourcePoint> Resources = new List<ResourcePoint>();

	internal int Teams;

	internal List<string> StandardTurrets = new List<string> { "bdg_spm_turretsmall_base_s1", "bdg_ork_banner_s1", "bdg_nec_turretsmall_gaussexterminator_s1", "bdg_adm_turretsmall_cognishvystubber_s1" };

	internal List<string> HeavyTurrets = new List<string> { "bdg_adm_turretsmall_cognishvystubber_s1", "bdg_ork_mekgun_megakannon_s1" };

	internal string TemplateId => Id + "_BP_Template_01";

	internal bool EditsBaseTemplate
	{
		get
		{
			if (RemapSlots.Count <= 0)
			{
				return AddSlots.Count > 0;
			}
			return true;
		}
	}

	internal static Recipe Parse(string json)
	{
		JsonDocument jsonDocument;
		try
		{
			jsonDocument = JsonDocument.Parse(MapBuilder.Clean(json), new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			});
		}
		catch (JsonException ex)
		{
			throw new RecipeException("not valid JSON: " + ex.Message);
		}
		using (jsonDocument)
		{
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.ValueKind != JsonValueKind.Object)
			{
				throw new RecipeException("a recipe must be a JSON object");
			}
			Recipe recipe = new Recipe
			{
				Id = Text(rootElement, "id", required: true),
				Source = Text(rootElement, "source", required: true),
				BaseTemplate = Text(rootElement, "baseTemplate", required: false),
				Art = Text(rootElement, "art", required: false)
			};
			recipe.Title = Text(rootElement, "title", required: false) ?? recipe.Id;
			recipe.Description = Text(rootElement, "description", required: false) ?? "";
			string id = recipe.Id;
			foreach (char c in id)
			{
				if ((!char.IsLetterOrDigit(c) && c != '_') || c > 'z')
				{
					throw new RecipeException("\"id\" may only hold letters, digits and underscores");
				}
			}
			if (recipe.Id == recipe.Source)
			{
				throw new RecipeException("\"id\" must differ from \"source\"");
			}
			if (rootElement.TryGetProperty("expect", out var value) && value.ValueKind == JsonValueKind.Object)
			{
				recipe.ExpectConfigs = Text(value, "configs", required: false);
				recipe.ExpectBaseTemplate = Text(value, "baseTemplate", required: false);
			}
			if (rootElement.TryGetProperty("remapSlots", out var value2))
			{
				foreach (JsonProperty item in value2.EnumerateObject())
				{
					recipe.RemapSlots[long.Parse(item.Name)] = item.Value.GetInt64();
				}
			}
			if (rootElement.TryGetProperty("addSlots", out var value3))
			{
				foreach (JsonElement item2 in value3.EnumerateArray())
				{
					double[] array = Pair(item2, "hq");
					double[] array2 = Pair(item2, "muster");
					JsonElement value4;
					NewSlot newSlot = new NewSlot
					{
						Slot = item2.GetProperty("slot").GetInt64(),
						Like = item2.GetProperty("like").GetInt64(),
						Team = item2.GetProperty("team").GetInt64(),
						HqX = array[0],
						HqY = array[1],
						MusterX = array2[0],
						MusterY = array2[1],
						CameraRotation = (item2.TryGetProperty("cameraRotation", out value4) ? value4.GetDouble() : 0.0),
						Color = Numbers(item2, "color", 3)
					};
					if (item2.TryGetProperty("turretPlots", out var value5))
					{
						foreach (JsonElement item3 in value5.EnumerateArray())
						{
							newSlot.TurretPlots.Add(item3.GetInt64());
						}
					}
					if (item2.TryGetProperty("heavyTurretPlots", out var value6))
					{
						foreach (JsonElement item4 in value6.EnumerateArray())
						{
							newSlot.HeavyTurretPlots.Add(item4.GetInt64());
						}
					}
					if (newSlot.Slot < 1 || newSlot.Like < 1 || newSlot.Slot == newSlot.Like)
					{
						throw new RecipeException("addSlots: \"slot\" and \"like\" must be different player numbers");
					}
					recipe.AddSlots.Add(newSlot);
				}
			}
			if (rootElement.TryGetProperty("teams", out var value7))
			{
				recipe.Teams = value7.GetInt32();
			}
			if (rootElement.TryGetProperty("resources", out var value8))
			{
				foreach (JsonElement item5 in value8.EnumerateArray())
				{
					double[] array3 = Pair(item5, "at");
					JsonElement value9;
					ResourcePoint resourcePoint = new ResourcePoint
					{
						Kind = Text(item5, "kind", required: true),
						X = array3[0],
						Y = array3[1],
						FacingDegrees = (item5.TryGetProperty("facing", out value9) ? value9.GetDouble() : 0.0)
					};
					if (!MapBuilder.ResourceStructures.ContainsKey(resourcePoint.Kind))
					{
						throw new RecipeException("resources: unknown kind \"" + resourcePoint.Kind + "\"");
					}
					recipe.Resources.Add(resourcePoint);
				}
			}
			if (rootElement.TryGetProperty("standardTurrets", out var value10))
			{
				recipe.StandardTurrets = Strings(value10);
			}
			if (rootElement.TryGetProperty("heavyTurrets", out var value11))
			{
				recipe.HeavyTurrets = Strings(value11);
			}
			if (recipe.EditsBaseTemplate && string.IsNullOrEmpty(recipe.BaseTemplate))
			{
				throw new RecipeException("\"baseTemplate\" is needed when remapSlots or addSlots is used");
			}
			return recipe;
		}
	}

	private static string Text(JsonElement o, string name, bool required)
	{
		if (o.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString().Length > 0)
		{
			return value.GetString();
		}
		if (required)
		{
			throw new RecipeException("\"" + name + "\" is missing");
		}
		return null;
	}

	private static double[] Pair(JsonElement o, string name)
	{
		return Numbers(o, name, 2);
	}

	private static double[] Numbers(JsonElement o, string name, int count)
	{
		if (!o.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != count)
		{
			throw new RecipeException("\"" + name + "\" must be a list of " + count + " numbers");
		}
		double[] array = new double[count];
		for (int i = 0; i < count; i++)
		{
			array[i] = value[i].GetDouble();
		}
		return array;
	}

	private static List<string> Strings(JsonElement list)
	{
		List<string> list2 = new List<string>();
		foreach (JsonElement item in list.EnumerateArray())
		{
			list2.Add(item.GetString());
		}
		return list2;
	}
}
