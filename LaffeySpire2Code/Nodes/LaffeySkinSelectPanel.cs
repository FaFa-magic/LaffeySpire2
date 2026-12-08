using Godot;
using LaffeySpire2.LaffeySpire2Code.Characters;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;

namespace LaffeySpire2.LaffeySpire2Code.Nodes;

[GlobalClass]
public partial class LaffeySkinSelectPanel : Control
{
	private static readonly LaffeyCharacter[] Skins =
	[
		ModelDb.Character<LaffeyCharacter>(),
		ModelDb.Character<LaffeyVariantTwo>(),
		ModelDb.Character<LaffeyVariantThree>(),
		ModelDb.Character<LaffeyVariantFour>(),
		ModelDb.Character<LaffeyVariantFive>(),
		ModelDb.Character<LaffeyVariantSix>(),
		ModelDb.Character<LaffeyVariantEight>(),
		ModelDb.Character<LaffeyVariantNine>(),
		ModelDb.Character<LaffeyVariantTen>(),
		ModelDb.Character<LaffeyVariantEleven>(),
		ModelDb.Character<LaffeyVariantTwelve>(),
		ModelDb.Character<LaffeyVariantG>(),
		ModelDb.Character<LaffeyVariantH>()
	];

	private TextureButton _leftArrow = null!;
	private TextureButton _rightArrow = null!;
	private Control _visualContainer = null!;
	private Label _skinNameLabel = null!;
	private StartRunLobby _lobby = null!;
	private Node2D? _currentVisualNode;
	private ModelId? _renderedSkinId;
	private int _currentIndex;
	private bool _interactable = true;

	internal static LaffeyCharacter ResolvePreferredSkin(LaffeySkin preferred, LaffeyCharacter fallback) =>
		Array.Find(Skins, skin => skin.CurrentSkin == preferred) ?? fallback;

	public override void _Ready()
	{
		_leftArrow = GetNode<TextureButton>("VBoxContainer/HBoxContainer/LeftArrow");
		_rightArrow = GetNode<TextureButton>("VBoxContainer/HBoxContainer/RightArrow");
		_visualContainer = GetNode<Control>("VBoxContainer/HBoxContainer/VisualContainer");
		_skinNameLabel = GetNode<Label>("VBoxContainer/LabelContainer/SkinNameLabel");

		_leftArrow.Pressed += OnLeftPressed;
		_rightArrow.Pressed += OnRightPressed;
	}

	public void SetInteractable(bool interactable)
	{
		_interactable = interactable;
		if (GodotObject.IsInstanceValid(_leftArrow))
		{
			_leftArrow.Visible = interactable;
			_leftArrow.Disabled = !interactable;
		}

		if (GodotObject.IsInstanceValid(_rightArrow))
		{
			_rightArrow.Visible = interactable;
			_rightArrow.Disabled = !interactable;
		}
	}

	internal void SetScreenLayout(Vector2 anchor, float scale = 1f, Vector2 centerOffset = default, Vector2? contentSize = null)
	{
		var size = contentSize ?? new Vector2(700f, 360f);
		var content = GetNode<Control>("VBoxContainer");
		content.AnchorLeft = content.AnchorRight = anchor.X;
		content.AnchorTop = content.AnchorBottom = anchor.Y;
		content.OffsetLeft = centerOffset.X - size.X * scale / 2f;
		content.OffsetTop = centerOffset.Y - size.Y * scale / 2f;
		content.OffsetRight = content.OffsetLeft + size.X;
		content.OffsetBottom = content.OffsetTop + size.Y;
		content.Scale = Vector2.One * scale;
	}

	internal void PlaceAboveSeed(Control seedInput)
	{
		const float scale = 0.8f;
		SetNarrowContent(false);
		GetNode<Control>("VBoxContainer").Scale = Vector2.One * scale;
		var labelContainer = GetNode<MarginContainer>("VBoxContainer/LabelContainer");
		labelContainer.AddThemeConstantOverride("margin_left", -20);
		labelContainer.AddThemeConstantOverride("margin_right", -20);
		labelContainer.AddThemeConstantOverride("margin_top", -10);
		labelContainer.AddThemeConstantOverride("margin_bottom", -10);
		_skinNameLabel.CustomMinimumSize = new Vector2(420f, 100f);
		_skinNameLabel.AutowrapMode = TextServer.AutowrapMode.Off;
		_skinNameLabel.MaxLinesVisible = -1;
		_skinNameLabel.ClipText = false;
		var layout = GetNode<VBoxContainer>("VBoxContainer");
		layout.Size = layout.GetCombinedMinimumSize();
		var size = layout.Size * scale;
		layout.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.KeepSize);
		layout.GrowVertical = GrowDirection.Begin;
		layout.Position = new Vector2((Size.X - size.X) / 2f + 12f,
			seedInput.GlobalPosition.Y - GlobalPosition.Y - size.Y - 20f);
	}

	internal void SetCompactScreenLayout(Vector2 anchor, Vector2 centerOffset, float scale, bool narrow = false)
	{
		SetNarrowContent(narrow);
		var labelContainer = GetNode<MarginContainer>("VBoxContainer/LabelContainer");
		foreach (string edge in new[] { "left", "top", "right", "bottom" })
			labelContainer.AddThemeConstantOverride("margin_" + edge, 0);
		_skinNameLabel.CustomMinimumSize = new Vector2(narrow ? 420f : 660f, 128f);
		_skinNameLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_skinNameLabel.MaxLinesVisible = 2;
		_skinNameLabel.ClipText = true;
		SetScreenLayout(anchor, scale, centerOffset, new Vector2(narrow ? 440f : 700f, 432f));
	}

	private void SetNarrowContent(bool narrow)
	{
		GetNode<Control>("VBoxContainer").CustomMinimumSize = new Vector2(narrow ? 440f : 700f, 360f);
		_skinNameLabel.AddThemeFontSizeOverride("font_size", narrow ? 36 : 42);
		foreach (var arrow in new[] { _leftArrow, _rightArrow })
		{
			arrow.IgnoreTextureSize = narrow;
			arrow.CustomMinimumSize = narrow ? new Vector2(64f, 64f) : new Vector2(128f, 0f);
			arrow.StretchMode = narrow ? TextureButton.StretchModeEnum.KeepAspectCentered : TextureButton.StretchModeEnum.KeepCentered;
		}
	}

	internal void ShowAndSync(StartRunLobby lobby, LaffeyCharacter selectedSkin)
	{
		_lobby = lobby;
		Visible = true;

		var selectedIndex = Array.FindIndex(Skins, skin => skin.Id == selectedSkin.Id);
		_currentIndex = selectedIndex >= 0 ? selectedIndex : 0;

		// SelectCharacter already synchronized the lobby; only refresh the panel here.
		RenderSkinVisuals(Skins[_currentIndex]);
	}

	private void OnLeftPressed()
	{
		ApplySelection(-1);
	}

	private void OnRightPressed()
	{
		ApplySelection(1);
	}

	private void ApplySelection(int offset)
	{
		if (!_interactable || !IsVisibleInTree())
			return;

		var player = _lobby.LocalPlayer;
		if (player.isReady || player.character is not LaffeyCharacter)
			return;

		_currentIndex = (_currentIndex + Skins.Length + offset) % Skins.Length;
		var skin = Skins[_currentIndex];
		_lobby.SetLocalCharacter(skin, player.isRotatingDread);
		RenderSkinVisuals(skin);
		SfxCmd.Play(skin.CharacterSelectSfx);
	}

	private void RenderSkinVisuals(LaffeyCharacter skin)
	{
		_skinNameLabel.Text = new LocString("characters", $"{skin.Id.Entry}.skinName").GetFormattedText();

		if (_renderedSkinId == skin.Id && GodotObject.IsInstanceValid(_currentVisualNode))
			return;

		_renderedSkinId = skin.Id;
		if (GodotObject.IsInstanceValid(_currentVisualNode))
		{
			_visualContainer.RemoveChild(_currentVisualNode);
			_currentVisualNode.QueueFree();
			_currentVisualNode = null;
		}

		var scene = ResourceLoader.Load<PackedScene>(skin.CustomVisualsPath);
		if (scene is null)
			return;

		_currentVisualNode = scene.Instantiate<Node2D>(PackedScene.GenEditState.Disabled);
		_visualContainer.AddChild(_currentVisualNode);
		_currentVisualNode.Position = new Vector2(150f, 285f);

		var spineNode = _currentVisualNode.GetNodeOrNull<Node2D>("%Visuals");
		if (!GodotObject.IsInstanceValid(spineNode) || spineNode.GetClass() != MegaSprite.spineClassName)
			return;

		var skeletonData = ResourceLoader.Load<Resource>(skin.CurrentSkinDefinition.SpineSkeletonDataPath);
		if (skeletonData is null)
			return;

		var sprite = new MegaSprite((Variant)(GodotObject)spineNode);
		sprite.SetSkeletonDataRes(new MegaSkeletonDataResource(skeletonData));
		this.RunWhenSpineReady(sprite, animationState => animationState.SetAnimation("normal"));
	}
}
