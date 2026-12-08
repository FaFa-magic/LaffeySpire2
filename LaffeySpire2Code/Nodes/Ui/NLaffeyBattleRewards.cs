using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using LaffeySpire2.LaffeySpire2Code.Characters;
using LaffeySpire2.LaffeySpire2Code.Configs;
using STS2RitsuLib;
using STS2RitsuLib.Scaffolding.Godot.NodeAttachments;

namespace LaffeySpire2.LaffeySpire2Code.Nodes.Ui;

public partial class NLaffeyBattleRewards : Node
{
    private const string NodeName = "LaffeyBattleRewardsController";
    private static readonly System.Reflection.FieldInfo? SetField = AccessTools.Field(typeof(NRewardsScreen), "_rewardsSet");
    private static readonly System.Reflection.FieldInfo? TerminalField = AccessTools.Field(typeof(NRewardsScreen), "_isTerminal");
    private static readonly System.Reflection.FieldInfo? ButtonTweenField = AccessTools.Field(typeof(NProceedButton), "_animTween");
    private NRewardsScreen _screen = null!;
    private LaffeyCharacter _character = null!;
    private Control _rewards = null!;
    private NProceedButton _proceed = null!;
    private LaffeyBattleRewardsView? _view;
    private LocManager? _locale;
    private NRelicInventory? _relics;
    private Control? _topBar;
    private bool _presented;

    public static void Register() => RitsuLibFramework.GetNodeAttachmentRegistry(MainFile.ModId)
        .RegisterReadyChild<NRewardsScreen, NLaffeyBattleRewards>("battle-rewards",
            screen => new NLaffeyBattleRewards { _screen = screen },
            new NodeAttachmentOptions
            {
                Name = NodeName,
                AddMode = NodeAttachmentAddMode.AddChildDirect,
                DuplicatePolicy = NodeAttachmentDuplicatePolicy.SkipIfExistingByName
            });

    public static NLaffeyBattleRewards? Find(NRewardsScreen screen) =>
        screen.GetNodeOrNull<NLaffeyBattleRewards>(NodeName) is { _view: not null } controller ? controller : null;

    public override void _Ready()
    {
        var set = SetField?.GetValue(_screen) as RewardsSet;
        if (TestMode.IsOn || TerminalField?.GetValue(_screen) is not true ||
            set?.Room is not CombatRoom || set.Player.Character is not LaffeyCharacter character ||
            !LaffeyConfigPage.CustomBattleRewardsBinding.Read())
        {
            QueueFree();
            return;
        }
        if (!TryAttach(character))
        {
            MainFile.Logger.Warn("[BattleRewards] Missing artwork or native nodes; keeping original rewards.");
            QueueFree();
        }
    }

    private bool TryAttach(LaffeyCharacter character)
    {
        var skin = character.CurrentSkinDefinition;
        var portrait = Texture(LaffeyBattleRewardsView.ArtRoot + skin.Painting + ".webp");
        var backdrop = Texture(LaffeyBattleRewardsView.ArtRoot + skin.RewardBackground + ".webp");
        var grade = Texture(LaffeyBattleRewardsView.ArtRoot + "grade_s.png");
        var button = Texture(LaffeyBattleRewardsView.ButtonPath);
        var outline = Texture(LaffeyBattleRewardsView.OutlinePath);
        if (portrait == null || backdrop == null || grade == null || button == null || outline == null ||
            _screen.GetNodeOrNull<Control>("Rewards") is not { } rewards ||
            _screen.GetNodeOrNull<NProceedButton>("ProceedButton") is not { } proceed ||
            proceed.GetNodeOrNull<TextureRect>("Image") is not { } image ||
            image.GetNodeOrNull<Label>("Label") is not { } label ||
            image.GetNodeOrNull<TextureRect>("Outline") is not { } glow)
            return false;

        _character = character;
        _rewards = rewards;
        _proceed = proceed;
        _view = new LaffeyBattleRewardsView(backdrop, portrait, character.CurrentSkin, grade);
        _view.Root.Hide();
        _screen.AddChild(_view.Root);
        _screen.MoveChild(_view.Root, 0);
        _view.Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        image.Texture = button;
        image.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (image.GetNodeOrNull<TextureRect>("Shadow") is { } shadow) shadow.Texture = button;
        glow.Texture = outline;
        label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        label.AddThemeColorOverride("font_color", new Color("effaff"));
        label.AddThemeColorOverride("font_outline_color", new Color("183247"));
        label.AddThemeConstantOverride("outline_size", 4);

        _locale = LocManager.Instance;
        _locale?.SubscribeToLocaleChange(UpdateText);
        _screen.Resized += UpdateLayout;
        var ui = NRun.Instance?.GlobalUi;
        _relics = ui?.RelicInventory;
        _topBar = ui?.TopBar.GetNodeOrNull<Control>("BgImage");
        if (_relics != null)
        {
            _relics.RelicsChanged += QueueLayout;
            _relics.Resized += QueueLayout;
        }
        UpdateText();
        UpdateLayout();
        return true;
    }

    private static Texture2D? Texture(string path) =>
        ResourceLoader.Exists(path, "Texture2D") ? ResourceLoader.Load<Texture2D>(path) : null;

    private void UpdateText()
    {
        if (_view == null) return;
        string language = _locale?.Language ?? "eng";
        var font = FontManager.GetSubstituteFont(language, FontType.Bold)
            ?? ResourceLoader.Load<Font>("res://themes/kreon_bold_glyph_space_two.tres")
            ?? ThemeDB.FallbackFont;
        string title = Text("character", "Laffey");
        string skin = LocString.GetIfExists("characters", _character.Id.Entry + ".skinName")?.GetFormattedText() ?? "";
        _view.UpdateText(font, Text("victory", "Total Victory"), Text("result", "Battle Results"), title, skin);
    }

    private static string Text(string key, string fallback) =>
        LocString.GetIfExists("gameplay_ui", LaffeyBattleRewardsView.LocPrefix + key)?.GetFormattedText() ?? fallback;

    private void QueueLayout() => Callable.From(() =>
    {
        if (GodotObject.IsInstanceValid(this) && IsInsideTree()) UpdateLayout();
    }).CallDeferred();

    private float SafeTop()
    {
        float unit = Mathf.Min(_screen.Size.X / 1920, _screen.Size.Y / 1080);
        float bottom = 168 * unit;
        var inverse = _screen.GetGlobalTransformWithCanvas().AffineInverse();
        if (GodotObject.IsInstanceValid(_topBar))
            bottom = Mathf.Max(bottom, (inverse * _topBar!.GetGlobalTransformWithCanvas() * new Vector2(0, _topBar.Size.Y)).Y);
        if (GodotObject.IsInstanceValid(_relics) && _relics!.GetParent() is CanvasItem parent &&
            _relics.GetChildCount() > 0 && _relics.GetChild(0) is Control firstRelic)
        {
            Vector2 firstRowBottom = _relics.GetDefaultPosition() + new Vector2(0, firstRelic.Position.Y + firstRelic.Size.Y);
            bottom = Mathf.Max(bottom, (inverse * parent.GetGlobalTransformWithCanvas() * firstRowBottom).Y);
        }
        return bottom + 12 * unit;
    }

    private void UpdateLayout()
    {
        if (_view == null) return;
        _view.Layout(_screen.Size, SafeTop());
        _rewards.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        _rewards.Scale = Vector2.One * (_view.Unit * 0.96f);
        _rewards.Position = _view.Origin + LaffeyBattleRewardsView.RewardsPosition * _view.Unit;
        if (ButtonTweenField?.GetValue(_proceed) is Tween tween && tween.IsValid() && tween.IsRunning())
            tween.CustomStep(2);
        _proceed.Position = ProceedPosition(!_proceed.IsEnabled);
    }

    public Vector2 ProceedPosition(bool hidden)
    {
        float unit = _view?.Unit ?? 1f;
        Vector2 position = _screen.Size - _proceed.Size - new Vector2(42, 27) * unit;
        return position + (hidden ? new Vector2(_proceed.Size.X + 100, 0) : Vector2.Zero);
    }

    public void ShowPresentation()
    {
        _view!.Root.Show();
        UpdateLayout();
    }

    public void AnimatePresentation(ref Tween? vanillaFade)
    {
        if (_screen.IsComplete)
        {
            _presented = true;
            _view!.FinishEntrance();
            return;
        }
        vanillaFade?.Kill();
        UpdateLayout();
        if (!_presented)
        {
            _presented = true;
            _view!.PlayEntrance();
            _rewards.Modulate = new Color(1, 1, 1, 0);
        }
        vanillaFade = _screen.CreateTween();
        vanillaFade.TweenProperty(_rewards, "modulate", Colors.White, 0.30).SetDelay(0.12);
    }

    public void HidePresentation()
    {
        _view!.FinishEntrance();
        _view.Root.Hide();
    }

    public override void _ExitTree()
    {
        if (_view == null) return;
        _locale?.UnsubscribeToLocaleChange(UpdateText);
        if (GodotObject.IsInstanceValid(_screen)) _screen.Resized -= UpdateLayout;
        if (GodotObject.IsInstanceValid(_relics))
        {
            _relics!.RelicsChanged -= QueueLayout;
            _relics.Resized -= QueueLayout;
        }
    }
}
