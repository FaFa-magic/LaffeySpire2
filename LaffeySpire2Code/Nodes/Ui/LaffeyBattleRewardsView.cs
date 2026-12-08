using Godot;
using LaffeySpire2.LaffeySpire2Code.Characters;

namespace LaffeySpire2.LaffeySpire2Code.Nodes.Ui;

internal sealed class LaffeyBattleRewardsView
{
    public const string ArtRoot = "res://LaffeySpire2/images/ui/battle_rewards/";
    public const string ButtonPath = ArtRoot + "proceed.svg";
    public const string OutlinePath = ArtRoot + "proceed_outline.svg";
    public const string LocPrefix = "LAFFEY_BATTLE_REWARDS.";
    public static readonly Vector2 DesignSize = new(1920, 900);
    public static readonly Vector2 RewardsPosition = new(238, 212);

    public Control Root { get; } = new() { Name = "LaffeyBattleRewardsArt", MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Control _design;
    private readonly TextureRect _portrait;
    private readonly Vector2 _portraitPosition;
    private readonly Control _header;
    private readonly Control _nameplate;
    private readonly Label _victory, _result, _name, _skin;
    private Tween? _entrance;
    public Vector2 Origin { get; private set; }
    public float Unit { get; private set; } = 1f;

    public LaffeyBattleRewardsView(Texture2D background, Texture2D portrait, LaffeySkin portraitSkin,
        Texture2D grade)
    {
        var backdrop = new TextureRect
        {
            Name = "PortBackground", Texture = background, MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered
        };
        Root.AddChild(backdrop);
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddBackgroundShade();
        _design = Box(Root, "Design", 0, 0, 1920, 900);
        var (width, height, centerX, centerY) = portraitSkin switch
        {
            LaffeySkin.VariantFour => (1140, 990, 1420, 410),
            LaffeySkin.VariantSix => (1300, 1230, 1410, 454),
            LaffeySkin.VariantEight => (1150, 1060, 1425, 420),
            LaffeySkin.VariantNine => (1240, 1030, 1410, 445),
            LaffeySkin.VariantTen => (1100, 985, 1425, 415),
            LaffeySkin.VariantEleven => (1540, 1540, 1440, 452),
            LaffeySkin.VariantTwelve => (1310, 980, 1380, 412),
            LaffeySkin.VariantG => (1230, 1090, 1400, 455),
            LaffeySkin.VariantH => (1080, 1040, 1385, 445),
            _ => (1050, 915, 1420, 400)
        };
        Vector2 portraitSize = new(width, height);
        _portraitPosition = new Vector2(centerX, centerY) - portraitSize * 0.5f;
        _portrait = new TextureRect
        {
            Name = "Portrait", Texture = portrait, MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = _portraitPosition, Size = portraitSize
        };
        _design.AddChild(_portrait);

        _header = Box(_design, "VictoryHeader", 0, 0, 1090, 172);
        Polygon(_header, new Color("172f4ff1"), [new(0, 20), new(1090, 20), new(993, 171), new(0, 171)]);
        Polygon(_header, new Color("94ddf0"), [new(1076, 20), new(1090, 20), new(993, 171), new(979, 171)]);
        Polygon(_header, new Color("fff0ac"), [new(0, 173), new(983, 173), new(980, 177), new(0, 177)]);
        Polygon(_header, new Color("d7eef8"), [new(1099, 20), new(1105, 20), new(1008, 171), new(1002, 171)]);
        _header.AddChild(new TextureRect
        {
            Name = "Grade", Texture = grade, MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new(133, 14), Size = new(172, 164)
        });
        _victory = Text(_header, "Victory", 340, 26, 635, 92, 72, new Color("fff1be"));
        _result = Text(_header, "Result", 344, 111, 570, 48, 30, new Color("bdebf5"));

        _nameplate = Box(_design, "Nameplate", 961, 746, 464, 106);
        Polygon(_nameplate, new Color("1a3450f5"), [new(22, 0), new(464, 0), new(436, 106), new(0, 106)]);
        Polygon(_nameplate, new Color("94ddf0"), [new(22, 0), new(464, 0), new(463, 4), new(21, 4)]);
        Polygon(_nameplate, new Color("f8cbab"), [new(17, 26), new(22, 26), new(7, 88), new(2, 88)]);
        _name = Text(_nameplate, "CharacterName", 37, 8, 380, 53, 44, new Color("fff1be"));
        _skin = Text(_nameplate, "SkinName", 39, 62, 376, 34, 24, new Color("bdebf5"));
    }

    private void AddBackgroundShade()
    {
        var navy = new Color("112a44");
        var fade = new GradientTexture2D
        {
            Width = 512, Height = 1, FillFrom = Vector2.Zero, FillTo = Vector2.Right,
            Gradient = new Gradient
            {
                Offsets = [0f, 0.23f, 0.48f, 0.75f, 1f],
                Colors = [new Color(navy, 0.92f), new Color(navy, 0.84f), new Color(navy, 0.48f),
                    new Color(navy, 0f), new Color(navy, 0f)]
            }
        };
        var shade = new TextureRect
        {
            Name = "BackgroundShade", Texture = fade, MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale
        };
        Root.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public void UpdateText(Font font, string victory, string result, string character, string skin)
    {
        Fit(_victory, victory, font, 72, 30);
        Fit(_result, result, font, 30, 18);
        Fit(_name, character, font, 44, 24);
        Fit(_skin, skin, font, 24, 15);
    }

    public void Layout(Vector2 size, float safeTop)
    {
        float top = Mathf.Clamp(safeTop, 0, size.Y * 0.45f);
        Unit = Mathf.Max(0.001f, Mathf.Min(size.X / DesignSize.X, (size.Y - top) / DesignSize.Y));
        Origin = new((size.X - DesignSize.X * Unit) * 0.5f,
            top + (size.Y - top - DesignSize.Y * Unit) * 0.5f);
        _design.Position = Origin;
        _design.Scale = Vector2.One * Unit;
    }

    public void PlayEntrance()
    {
        FinishEntrance();
        _entrance = Root.CreateTween().SetParallel();
        Reveal(_header, new Vector2(-60, 0), 0, 0.36);
        Reveal(_portrait, new Vector2(74, 0), 0.08, 0.55);
        Reveal(_nameplate, new Vector2(40, 0), 0.34, 0.36);
    }

    private void Reveal(Control item, Vector2 offset, double delay, double duration)
    {
        Vector2 target = item.Position;
        item.Position += offset;
        item.Modulate = Colors.Transparent;
        _entrance!.TweenProperty(item, "position", target, duration).SetDelay(delay)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _entrance.TweenProperty(item, "modulate", Colors.White, duration).SetDelay(delay);
    }

    public void FinishEntrance()
    {
        _entrance?.Kill();
        _header.Position = Vector2.Zero;
        _portrait.Position = _portraitPosition;
        _nameplate.Position = new(961, 746);
        _header.Modulate = _portrait.Modulate = _nameplate.Modulate = Colors.White;
    }

    private static Control Box(Control parent, string name, float x, float y, float w, float h)
    {
        var node = new Control { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore,
            Position = new(x, y), Size = new(w, h) };
        parent.AddChild(node);
        return node;
    }

    private static void Polygon(Control parent, Color color, Vector2[] points) =>
        parent.AddChild(new Polygon2D { Color = color, Polygon = points });

    private static Label Text(Control parent, string name, float x, float y, float w, float h, int size, Color color)
    {
        var label = new Label { Name = name, Position = new(x, y), Size = new(w, h),
            MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", new Color("18344b"));
        label.AddThemeConstantOverride("outline_size", 5);
        label.AddThemeFontSizeOverride("font_size", size);
        parent.AddChild(label);
        return label;
    }

    private static void Fit(Label label, string text, Font font, int size, int minimum)
    {
        label.Text = text;
        label.AddThemeFontOverride("font", font);
        while (size > minimum && font.GetStringSize(text, fontSize: size).X > label.Size.X - 12)
            size--;
        label.AddThemeFontSizeOverride("font_size", size);
    }
}
