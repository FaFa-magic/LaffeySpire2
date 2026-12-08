using Godot;
using HarmonyLib;
using LaffeySpire2.LaffeySpire2Code.Characters;
using LaffeySpire2.LaffeySpire2Code.Configs;
using LaffeySpire2.LaffeySpire2Code.Nodes;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using MegaCrit.Sts2.Core.Nodes.Screens.DailyRun;
using MegaCrit.Sts2.Core.Saves;
using STS2RitsuLib.Patching.Models;

namespace LaffeySpire2.LaffeySpire2Code.Patches;

internal static class LaffeySkinSelectPanelController
{
	private const string ScenePath = "res://LaffeySpire2/scenes/ui/laffey_skin_select_panel.tscn";
	private const string PanelName = "LaffeySkinSelectPanel";

	internal static void Refresh(Control screen) =>
		Refresh(screen, ((ICharacterSelectButtonDelegate)screen).Lobby);

	internal static void Refresh(Control screen, StartRunLobby? lobby)
	{
		Control? parent = GetPanelParent(screen);
		if (lobby is null || parent is null)
			return;

		var player = lobby.LocalPlayer;
		var panel = parent.GetNodeOrNull<LaffeySkinSelectPanel>(PanelName);
		if (player.character is not LaffeyCharacter laffeySkin)
		{
			panel?.Hide();
			return;
		}

		if (panel is null)
		{
			var scene = ResourceLoader.Load<PackedScene>(ScenePath);
			if (scene is null)
				return;

			panel = scene.Instantiate<LaffeySkinSelectPanel>(PackedScene.GenEditState.Disabled);
			parent.AddChildSafely(panel);
			if (screen is NDreadScreen)
				panel.SetScreenLayout(new Vector2(0.5f, 0.5f), centerOffset: new Vector2(613f, 22f));
			else if (screen is not (NCustomRunScreen or NDailyRunScreen))
				panel.Position = new Vector2(400f, 0f);
		}

		if (screen is NDailyRunScreen)
			panel.SetCompactScreenLayout(new Vector2(0.5f, 0.5f), new Vector2(10f, -90f), 0.5f);
		else if (screen is NCustomRunScreen)
		{
			bool multiplayer = lobby.NetService.Type.IsMultiplayer();
			if (multiplayer)
				panel.SetCompactScreenLayout(Vector2.Zero, new Vector2(135f, 365f), 0.5f, narrow: true);
			else if (screen.GetNodeOrNull<Control>("%SeedInput") is { } seedInput)
				panel.PlaceAboveSeed(seedInput);
		}

		panel.SetInteractable(!player.isReady);
		panel.ShowAndSync(lobby, laffeySkin);
	}

	internal static void Hide(Control screen)
	{
		GetPanelParent(screen)?.GetNodeOrNull<LaffeySkinSelectPanel>(PanelName)?.Hide();
	}

	internal static void SetInteractable(Control screen, bool interactable)
	{
		GetPanelParent(screen)?.GetNodeOrNull<LaffeySkinSelectPanel>(PanelName)?.SetInteractable(interactable);
	}

	private static Control? GetPanelParent(Control screen) => screen switch
	{
		NDreadScreen or NDailyRunScreen => screen,
		NCustomRunScreen => screen.GetNodeOrNull<Control>("LeftContainer"),
		_ => screen.GetNodeOrNull<Control>("InfoPanel")
	};
}

public sealed class LaffeySkinSelectPatch : IPatchMethod
{
	[ThreadStatic]
	private static StartRunLobby? _selectionLobby;

	internal static StartRunLobby? SelectionLobby => _selectionLobby;

	public static string PatchId => "laffey_skin_select_panel";
	public static string Description => "Show the Laffey Spine skin selector";
	public static bool IsCritical => false;

	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.SelectCharacter), [typeof(NCharacterSelectButton)]),
		new(typeof(NBlitzScreen), nameof(NBlitzScreen.SelectCharacter), [typeof(NCharacterSelectButton)]),
		new(typeof(NDreadScreen), nameof(NDreadScreen.SelectCharacter), [typeof(NCharacterSelectButton)]),
		new(typeof(NCustomRunScreen), nameof(NCustomRunScreen.SelectCharacter), [typeof(NCharacterSelectButton)])
	];

	[HarmonyPostfix]
	public static void Postfix(Control __instance, NCharacterSelectButton charSelectButton)
	{
		if (__instance is NDreadScreen)
			return;

		if (!charSelectButton.IsRandom && !charSelectButton.IsLocked && charSelectButton.Character is LaffeyCharacter)
			LaffeySkinSelectPanelController.Refresh(__instance);
		else
			LaffeySkinSelectPanelController.Hide(__instance);
	}

	[HarmonyPrefix]
	public static void Prefix(Control __instance, NCharacterSelectButton charSelectButton, out StartRunLobby? __state)
	{
		__state = _selectionLobby;
		_selectionLobby = charSelectButton.IsLocked ? null : ((ICharacterSelectButtonDelegate)__instance).Lobby;
	}

	[HarmonyFinalizer]
	public static void Finalizer(StartRunLobby? __state) => _selectionLobby = __state;
}

public sealed class LaffeyRestorePreferredSkinPatch : IPatchMethod
{
	public static string PatchId => "laffey_restore_preferred_skin";
	public static string Description => "Select the locally saved Laffey outfit through the normal lobby character message";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(StartRunLobby), nameof(StartRunLobby.SetLocalCharacter), [typeof(CharacterModel), typeof(bool)])];

	[HarmonyPrefix]
	public static void Prefix(StartRunLobby __instance, ref CharacterModel character)
	{
		if (ReferenceEquals(__instance, LaffeyDailySkinSetupPatch.SetupLobby))
		{
			character = LaffeyDailySkinSetupPatch.ResolveSkin(character, __instance.LocalPlayer.character);
			return;
		}
		if (ReferenceEquals(__instance, LaffeySkinSelectPatch.SelectionLobby) &&
			character is LaffeyCharacter { CurrentSkin: LaffeySkin.Default } laffey)
		{
			character = LaffeySkinSelectPanel.ResolvePreferredSkin(LaffeyConfigPage.LastPlayedSkinBinding.Read(), laffey);
		}
	}
}

public sealed class LaffeySavePreferredSkinPatch : IPatchMethod
{
	private static readonly Type[] BeginRunParameters =
		[typeof(string), typeof(List<ActModel>), typeof(IReadOnlyList<ModifierModel>)];

	public static string PatchId => "laffey_save_preferred_skin";
	public static string Description => "Remember the local player's chosen Laffey outfit when the lobby starts a run";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.BeginRun), BeginRunParameters),
		new(typeof(NBlitzScreen), nameof(NBlitzScreen.BeginRun), BeginRunParameters),
		new(typeof(NDreadScreen), nameof(NDreadScreen.BeginRun), BeginRunParameters),
		new(typeof(NCustomRunScreen), nameof(NCustomRunScreen.BeginRun), BeginRunParameters)
	];

	[HarmonyPrefix]
	public static void Prefix(ICharacterSelectButtonDelegate __instance, NCharacterSelectButton? ____selectedButton)
		=> RememberSkin(____selectedButton?.Character, __instance.Lobby.LocalPlayer.character);

	internal static void RememberSkin(CharacterModel? selected, CharacterModel? localCharacter)
	{
		if (selected is not (LaffeyCharacter or RotatingCharacter) ||
			localCharacter is not LaffeyCharacter laffey ||
			LaffeyConfigPage.LastPlayedSkinBinding.Read() == laffey.CurrentSkin)
			return;

		LaffeyConfigPage.LastPlayedSkinBinding.Write(laffey.CurrentSkin);
		LaffeyConfigPage.LastPlayedSkinBinding.Save();
	}
}

public sealed class LaffeySkinSelectEmbarkPatch : IPatchMethod
{
	public static string PatchId => "laffey_skin_select_panel_embark";
	public static string Description => "Lock the outfit selector on embark or when leaving the screen";
	public static bool IsCritical => false;

	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NCharacterSelectScreen), "OnEmbarkPressed", null),
		new(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.OnSubmenuClosed), []),
		new(typeof(NBlitzScreen), "OnEmbarkPressed", null),
		new(typeof(NBlitzScreen), nameof(NBlitzScreen.OnSubmenuClosed), []),
		new(typeof(NDreadScreen), "OnEmbarkPressed", null),
		new(typeof(NDreadScreen), nameof(NDreadScreen.OnSubmenuClosed), []),
		new(typeof(NCustomRunScreen), "OnEmbarkPressed", null),
		new(typeof(NCustomRunScreen), nameof(NCustomRunScreen.OnSubmenuClosed), []),
		new(typeof(NDailyRunScreen), "OnEmbarkPressed", null),
		new(typeof(NDailyRunScreen), nameof(NDailyRunScreen.OnSubmenuClosed), [])
	];

	[HarmonyPostfix]
	public static void Postfix(Control __instance) => LaffeySkinSelectPanelController.SetInteractable(__instance, false);
}

public sealed class LaffeySkinSelectUnreadyPatch : IPatchMethod
{
	public static string PatchId => "laffey_skin_select_panel_unready";
	public static string Description => "Unlock the Laffey skin selector after unreadying";
	public static bool IsCritical => false;

	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NCharacterSelectScreen), "OnUnreadyPressed", null),
		new(typeof(NBlitzScreen), "OnUnreadyPressed", null),
		new(typeof(NDreadScreen), "OnUnreadyPressed", null),
		new(typeof(NCustomRunScreen), "OnUnreadyPressed", null),
		new(typeof(NDailyRunScreen), "OnUnreadyPressed", null)
	];

	[HarmonyPostfix]
	public static void Postfix(Control __instance) => LaffeySkinSelectPanelController.SetInteractable(__instance, true);
}

public sealed class LaffeyDreadSkinPanelPatch : IPatchMethod
{
	public static string PatchId => "laffey_dread_skin_panel";
	public static string Description => "Show the skin selector when the Dread selection resolves to Laffey";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NDreadScreen), nameof(NDreadScreen.SelectCharacter), [typeof(NCharacterSelectButton)]),
		new(typeof(NDreadScreen), "SetSelectedCharacterVisuals", [typeof(CharacterModel)])
	];

	[HarmonyPostfix]
	public static void Postfix(
		NDreadScreen __instance,
		NCharacterSelectButton? ____selectedButton,
		CharacterModel? ____rotatingDisplayCharacterOverride,
		CharacterModel? ____rotatingCharacter)
	{
		if (____selectedButton is { IsLocked: false } button &&
			ResolveDisplayedCharacter(button.Character, ____rotatingDisplayCharacterOverride, ____rotatingCharacter)
				is LaffeyCharacter)
		{
			LaffeySkinSelectPanelController.Refresh(__instance);
		}
		else
		{
			LaffeySkinSelectPanelController.Hide(__instance);
		}
	}

	internal static CharacterModel? ResolveDisplayedCharacter(
		CharacterModel selected, CharacterModel? rotationOverride, CharacterModel? rotatingCharacter) =>
		selected is RotatingCharacter ? rotationOverride ?? rotatingCharacter : selected;
}

public sealed class LaffeyDreadRotationTogglePatch : IPatchMethod
{
	public static string PatchId => "laffey_dread_skin_panel_rotation_toggle";
	public static string Description => "Keep the selected Laffey outfit when the Dread rotation checkbox changes";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(NDreadScreen), nameof(NDreadScreen.BeginRotationTickboxChanged), [typeof(bool)])];

	[HarmonyPrefix]
	public static void Prefix(NDreadScreen __instance, bool beginRotation, NCharacterSelectButton? ____selectedButton)
	{
		if (____selectedButton?.Character is not LaffeyCharacter)
			return;

		var lobby = __instance.Lobby;
		var player = lobby.LocalPlayer;

		if (player.isRotatingDread != beginRotation && player.character is LaffeySkinVariant skin)
		{
			lobby.SetLocalCharacter(skin, beginRotation);
		}
	}
}

public sealed class LaffeyDreadRotationIdPatch : IPatchMethod
{
	public static string PatchId => "laffey_dread_rotation_character_id";
	public static string Description => "Resolve saved Laffey outfits to the shared Dread rotation character";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(AscensionHelper), nameof(AscensionHelper.GetRotatingCharacterIdForStreak), [typeof(ModelId), typeof(int)])];

	[HarmonyPrefix]
	public static void Prefix(ref ModelId startingCharacter) =>
		startingCharacter = LaffeySharedProgression.GetProgressionId(startingCharacter);
}

public sealed class LaffeyDreadSaveRotationPatch : IPatchMethod
{
	public static string PatchId => "laffey_dread_save_rotation_character";
	public static string Description => "Save the base Laffey identity as the Dread rotation starting character";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(NDreadScreen), "UpdateProgressForRotation", [typeof(CharacterModel)])];

	[HarmonyPrefix]
	public static void Prefix(ref CharacterModel embarkingCharacter)
	{
		if (embarkingCharacter is LaffeySkinVariant)
			embarkingCharacter = ModelDb.Character<LaffeyCharacter>();
	}
}

public sealed class LaffeyDreadPreferredCharacterPatch : IPatchMethod
{
	public static string PatchId => "laffey_dread_preferred_character";
	public static string Description => "Restore Dread focus to Laffey when saved preferences refer to an outfit";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
		[new(typeof(NDreadScreen), nameof(NDreadScreen.OnSubmenuOpened), [])];

	[HarmonyPrefix]
	public static void Prefix(NDreadScreen __instance)
	{
		LaffeySkinSelectPanelController.Hide(__instance);
		var progress = SaveManager.Instance.Progress;
		if (__instance.Lobby.NetService.Type == NetGameType.Singleplayer)
			progress.PreferredDreadCharacter = LaffeySharedProgression.GetProgressionId(progress.PreferredDreadCharacter);
		else
			progress.PreferredMultiplayerDreadCharacter = LaffeySharedProgression.GetProgressionId(progress.PreferredMultiplayerDreadCharacter);
	}
}

public sealed class LaffeySpecialModeRemoteSelectionPatch : IPatchMethod
{
	public static string PatchId => "laffey_special_mode_remote_skin_selection";
	public static string Description => "Show remote Laffey skin selections on the base Laffey lobby button";
	public static bool IsCritical => false;
	public static ModPatchTarget[] GetTargets() =>
	[
		new(typeof(NBlitzScreen), "RefreshButtonSelectionForPlayer", [typeof(StartRunLobbyPlayer)]),
		new(typeof(NBlitzScreen), nameof(NBlitzScreen.RemotePlayerDisconnected), [typeof(StartRunLobbyPlayer)]),
		new(typeof(NCharacterSelectScreen), "RefreshButtonSelectionForPlayer", [typeof(StartRunLobbyPlayer)]),
		new(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.RemotePlayerDisconnected), [typeof(StartRunLobbyPlayer)]),
		new(typeof(NDreadScreen), "RefreshButtonSelectionForPlayer", [typeof(StartRunLobbyPlayer)]),
		new(typeof(NDreadScreen), nameof(NDreadScreen.RemotePlayerDisconnected), [typeof(StartRunLobbyPlayer)]),
		new(typeof(NCustomRunScreen), "RefreshButtonSelectionForPlayer", [typeof(StartRunLobbyPlayer)]),
		new(typeof(NCustomRunScreen), nameof(NCustomRunScreen.RemotePlayerDisconnected), [typeof(StartRunLobbyPlayer)])
	];

	[HarmonyPrefix]
	public static void Prefix(ref StartRunLobbyPlayer player)
	{
		if (player.character is LaffeySkinVariant)
			player.character = ModelDb.Character<LaffeyCharacter>();
	}
}
