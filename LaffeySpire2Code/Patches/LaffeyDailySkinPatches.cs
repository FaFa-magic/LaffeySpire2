using HarmonyLib;
using LaffeySpire2.LaffeySpire2Code.Characters;
using LaffeySpire2.LaffeySpire2Code.Configs;
using LaffeySpire2.LaffeySpire2Code.Nodes;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Patching.Models;

namespace LaffeySpire2.LaffeySpire2Code.Patches;

public sealed class LaffeyDailySkinSetupPatch : IPatchMethod
{
	[ThreadStatic]
	private static StartRunLobby? _setupLobby;
	internal static StartRunLobby? SetupLobby => _setupLobby;

	public static string PatchId => "laffey_daily_skin_setup";
	public static string Description => "Preserve Laffey outfits while the official daily setup rolls characters";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(NDailyRunScreen), "SetupLobbyParams", [typeof(StartRunLobby)])];

	[HarmonyPrefix]
	public static void Prefix(StartRunLobby lobby, out StartRunLobby? __state)
	{
		__state = _setupLobby;
		_setupLobby = lobby;
	}

	[HarmonyFinalizer]
	public static void Finalizer(StartRunLobby? __state) => _setupLobby = __state;

	internal static CharacterModel ResolveSkin(CharacterModel rolled, CharacterModel? current)
	{
		if (rolled is not LaffeyCharacter { CurrentSkin: LaffeySkin.Default } laffey)
			return rolled;
		return current is LaffeyCharacter selected ? selected :
			LaffeySkinSelectPanel.ResolvePreferredSkin(LaffeyConfigPage.LastPlayedSkinBinding.Read(), laffey);
	}
}

public sealed class LaffeyDailySkinPanelPatch : IPatchMethod
{
	public static string PatchId => "laffey_daily_skin_panel";
	public static string Description => "Display the local daily player's synchronized Laffey outfit selector";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NDailyRunScreen), "InitializeDisplay", Type.EmptyTypes),
		new(typeof(NDailyRunScreen), nameof(NDailyRunScreen.PlayerChanged))
	];

	[HarmonyPostfix]
	public static void Postfix(NDailyRunScreen __instance, StartRunLobby? ____lobby) =>
		LaffeySkinSelectPanelController.Refresh(__instance, ____lobby);
}

public sealed class LaffeyDailySkinAscensionPatch : IPatchMethod
{
	public static string PatchId => "laffey_daily_skin_ascension";
	public static string Description => "Keep the daily challenge's assigned ascension when selecting a Laffey outfit";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(StartRunLobby), "SetSingleplayerAscensionAfterCharacterChanged", [typeof(ModelId), typeof(bool)])];

	[HarmonyPrefix]
	public static bool Prefix(StartRunLobby __instance) =>
		__instance.GameMode != GameMode.Daily || __instance.LocalPlayer.character is not LaffeyCharacter;
}

public sealed class LaffeyDailySaveSkinPatch : IPatchMethod
{
	public static string PatchId => "laffey_daily_save_skin";
	public static string Description => "Remember the local Laffey outfit when a daily run begins";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(NDailyRunScreen), nameof(NDailyRunScreen.BeginRun))];

	[HarmonyPrefix]
	public static void Prefix(StartRunLobby? ____lobby)
	{
		if (____lobby?.LocalPlayer.character is LaffeyCharacter skin)
			LaffeySavePreferredSkinPatch.RememberSkin(skin, skin);
	}
}

public sealed class LaffeySkinModifierCharactersPatch : IPatchMethod
{
	public static string PatchId => "laffey_skin_modifier_characters";
	public static string Description => "Treat Laffey outfits as one character when rolling daily and custom modifiers";
	public static bool IsCritical => true;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(ModifierModel), nameof(ModifierModel.Pick2Good1Bad))];

	[HarmonyPrefix]
	public static void Prefix(ref IEnumerable<CharacterModel> excludedCharacters) =>
		excludedCharacters = excludedCharacters.Select(character => character is LaffeySkinVariant
			? ModelDb.Character<LaffeyCharacter>() : character).ToArray();
}
