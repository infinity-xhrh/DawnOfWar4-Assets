using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using KingArt.Application;
using KingArt.BattleLib.Util;
using KingArt.GameCore.Utils;
using KingArt.Localization.Internal;
using KingArt.Localization.Internal.Text;
using KingArt.Serialization;
using KingArt.UI.ViewModels;
using KingArt.Ui.Public.MVVM;

namespace DoW4CustomMaps;

[BepInPlugin("narfman0.dow4.custommaps", "DoW4 Custom Maps", "0.2.0")]
public sealed class Plugin : BasePlugin
{
	internal static ManualLogSource L;

	internal static ConfigEntry<bool> LocalizeHook;

	internal static ConfigEntry<bool> Diagnostics;

	public override void Load()
	{
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Expected O, but got Unknown
		L = ((BasePlugin)this).Log;
		LocalizeHook = ((BasePlugin)this).Config.Bind<bool>("General", "LocalizeHook", true, "Give custom maps their title and description by answering the game's text lookups for them.");
		Diagnostics = ((BasePlugin)this).Config.Bind<bool>("General", "Diagnostics", false, "Write every built map to BepInEx/dumps/CustomMaps (for recipe authors; the files hold game data).");
		Diag.Dir = Path.Combine(Paths.BepInExRootPath, "dumps", "CustomMaps");
		Directory.CreateDirectory(Diag.Dir);
		File.WriteAllText(Diag.LogPath, "");
		string? directoryName = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
		Maps.Discover(Path.Combine(directoryName, "maps"));
		Maps.DiscoverRecipes(Path.Combine(directoryName, "recipes"));
		if (Maps.All.Count == 0)
		{
			L.LogInfo((object)"No map recipes or packs found; nothing to do.");
			return;
		}
		Harmony h = new Harmony("narfman0.dow4.custommaps");
		Patch(h, typeof(ConfigService), "InitAvailableScenarios", null, "InitPostfix");
		Patch(h, typeof(ConfigService), "GetFilteredScenarioConfigs", "FilterPrefix", null);
		Patch(h, typeof(BattleSerializationUtil), "LoadScenarioConfig", "LoadScenarioPrefix", null);
		Patch(h, typeof(BattleSerializationUtil), "LoadBattlefieldConfig", "LoadBattlefieldPrefix", null);
		Patch(h, typeof(BattleSerializationUtil), "LoadBattlePlanConfig", "LoadBattlePlanPrefix", null);
		if (LocalizeHook.Value)
		{
			Type typeFromHandle = typeof(LocalizationTextManager);
			Patch(h, typeFromHandle, "LocalizeString", null, "LocalizePostfix");
			Patch(h, typeFromHandle, "HasKey", null, "HasKeyPostfix");
			Patch(h, typeof(LocalizationService), "HasKey", null, "HasKeyPostfix");
		}
		Type typeFromHandle2 = typeof(ImageBinding);
		Patch(h, typeFromHandle2, "TryLoadSynchronously", "ImageKeyPrefix", null);
		Patch(h, typeFromHandle2, "AsyncLoadImage", "ImageKeyPrefix", null);
		Patch(h, typeof(LoadingManager), "HasKeyArtwork", "KeyArtPrefix", null);
		Patch(h, typeof(PartyLobbyViewModel), "RefreshPlayerSlots", null, "LobbyRowsPostfix");
		if (Maps.Files.Count > 0)
		{
			Type typeFromHandle3 = typeof(FileUtil);
			Patch(h, typeFromHandle3, "Exists", null, "FileExistsPostfix");
			Patch(h, typeFromHandle3, "ReadAllText", "FileReadPrefix", null);
			Patch(h, typeFromHandle3, "GetFiles", null, "FileListPostfix");
		}
		L.LogInfo((object)("Custom maps armed: " + Maps.All.Count + " map(s): " + string.Join(", ", Maps.All.Keys)));
	}

	private static void Patch(Harmony h, Type type, string method, string prefix, string postfix)
	{
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			MethodInfo methodInfo = null;
			foreach (MethodInfo declaredMethod in AccessTools.GetDeclaredMethods(type))
			{
				if (!(declaredMethod.Name != method))
				{
					bool flag = false;
					ParameterInfo[] parameters = declaredMethod.GetParameters();
					foreach (ParameterInfo parameterInfo in parameters)
					{
						flag |= parameterInfo.ParameterType.IsArray;
					}
					if (methodInfo == null || !flag)
					{
						methodInfo = declaredMethod;
					}
				}
			}
			if (methodInfo == null)
			{
				L.LogError((object)("Hook target missing: " + type.Name + "." + method));
				return;
			}
			h.Patch((MethodBase)methodInfo, (prefix == null) ? ((HarmonyMethod)null) : new HarmonyMethod(typeof(Hooks), prefix, (Type[])null), (postfix == null) ? ((HarmonyMethod)null) : new HarmonyMethod(typeof(Hooks), postfix, (Type[])null), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
			Diag.Log("hooked " + type.Name + "." + method);
		}
		catch (Exception ex)
		{
			L.LogError((object)("Could not hook " + type.Name + "." + method + ": " + ex.Message));
			Diag.Log("HOOK FAILED " + type.Name + "." + method + ": " + ex);
		}
	}
}
