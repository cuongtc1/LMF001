using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;

namespace LumiFeast.Game.UI;

/// <summary>Health, the lunch box with its rice balls, the health of the Raccoon, the keys of the new move, the dark after a fall, and the last page.</summary>
public partial class OpeningHud : CanvasLayer
{
    private const float Left = 48;
    private const float Top = 44;
    private const float BarHeight = 28;
    private const float PixelsPerHealth = 4.2f;
    private const float RivalWidth = 900;
    private const float IconSize = 84;
    private const float BarsHeight = 92;
    private const float FadeTime = 0.35f;
    private const float KeysTop = 170;
    private const float EndShade = 640;
    private const float EndBall = 78;
    private static readonly Color HeroFill = new("66d17a");
    private static readonly Color RivalFill = new("c86be8");
    private static readonly Color Gold = new("ffd36b");
    private static readonly Color Gone = new(0.42f, 0.36f, 0.5f, 0.8f);
    private static readonly Color Night = new(0.08f, 0.05f, 0.12f);

    private readonly Control _game = new();
    private readonly Panel _plate = new() { Position = new Vector2(Left - 16, Top + 34) };
    private readonly HealthBar _rival = new(new Vector2(RivalWidth, BarHeight * 0.7f), RivalFill) { Position = new Vector2((UiCommon.ScreenWidth - RivalWidth) / 2, 990), Visible = false };
    private readonly Label _count = UiCommon.OutlinedLabel(44);
    private readonly ColorRect _upper = new() { Color = Night, Size = new Vector2(UiCommon.ScreenWidth, BarsHeight), Position = new Vector2(0, -BarsHeight) };
    private readonly ColorRect _lower = new() { Color = Night, Size = new Vector2(UiCommon.ScreenWidth, BarsHeight), Position = new Vector2(0, UiCommon.ScreenHeight) };
    private readonly ColorRect _dark = new() { Color = Night, Size = new Vector2(UiCommon.ScreenWidth, UiCommon.ScreenHeight), Modulate = Colors.Transparent };
    private readonly Control _keys = new() { Modulate = Colors.Transparent };
    private HealthBar? _health;
    private TextureRect _box = null!;
    private TextureRect _ball = null!;
    private Control? _end;
    private int _max;
    private int _rice = -1;
    private float _scene;

    public override void _Ready()
    {
        AddChild(_game);
        _plate.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(Night, 0.45f), CornerRadiusTopLeft = 24, CornerRadiusTopRight = 24, CornerRadiusBottomLeft = 24, CornerRadiusBottomRight = 24 });
        _game.AddChild(_plate);
        _box = Picture("assets/props/opening/lunchbox.png", new Vector2(Left - 6, Top + 40));
        _ball = Picture("assets/props/opening/rice_ball.png", new Vector2(Left + IconSize + 6, Top + 52));
        _ball.Size *= 0.72f;
        _count.Position = new Vector2(Left + (IconSize * 1.85f), Top + 50);
        _game.AddChild(_count);
        AddChild(_rival);
        AddChild(_upper);
        AddChild(_lower);
        BuildKeys();
        AddChild(_dark);
    }

    /// <param name="scene">Somebody tells something: the numbers make room.</param>
    public void Show(Health health, Health? rival, bool hasBox, bool empty, int rice, bool scene)
    {
        if (health.Max != _max)
        {
            // more health is a longer bar
            _max = health.Max;
            _health?.QueueFree();
            _health = new HealthBar(new Vector2(health.Max * PixelsPerHealth, BarHeight), HeroFill) { Position = new Vector2(Left, Top) };
            _game.AddChild(_health);
        }

        _health!.Show(health);
        _rival.Visible = rival is not null;
        if (rival is not null)
        {
            _rival.Show(rival);
        }

        _box.Texture = GameServices.Texture(empty ? "assets/props/opening/lunchbox_empty.png" : "assets/props/opening/lunchbox.png");
        _box.Modulate = hasBox ? Colors.White : Gone;
        _ball.Visible = _count.Visible = rice > 0;
        _plate.Size = new Vector2(IconSize * (rice > 0 ? 2.65f : 1.25f), IconSize + 14);
        if (rice != _rice)
        {
            _rice = rice;
            _count.Text = $"{rice}";
            _ball.PivotOffset = _ball.Size / 2;
            _ball.Scale = Vector2.One * 1.7f;
            _ball.CreateTween().TweenProperty(_ball, "scale", Vector2.One, 0.4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }

        _scene = Mathf.MoveToward(_scene, scene ? 1 : 0, 0.06f);
        _upper.Position = new Vector2(0, BarsHeight * (_scene - 1));
        _lower.Position = new Vector2(0, UiCommon.ScreenHeight - (BarsHeight * _scene));
        _game.Modulate = new Color(1, 1, 1, 1 - _scene);
    }

    /// <summary>Shift, then Z. It stays until she has done it.</summary>
    public void ShowKeys(bool visible) => Fade(_keys, visible ? 1 : 0, FadeTime);

    /// <summary>The picture goes dark after a fall, and comes back.</summary>
    public void Dark(bool dark) => Fade(_dark, dark ? 1 : 0, FadeTime);

    /// <summary>The last page.</summary>
    /// <param name="rice">Saved, of <paramref name="all"/> that could be.</param>
    public void End(string title, string line, string again, int rice, int all)
    {
        _end = new Control { Modulate = Colors.Transparent };
        AddChild(_end);
        var shade = new GradientTexture2D { Width = 4, Height = 128, FillFrom = Vector2.Zero, FillTo = Vector2.Down, Gradient = new Gradient { Offsets = [0, 0.7f, 1], Colors = [new Color(Night, 0.75f), new Color(Night, 0.45f), new Color(Night, 0)] } };
        _end.AddChild(new TextureRect { Texture = shade, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = new Vector2(UiCommon.ScreenWidth, EndShade) });
        var name = UiCommon.OutlinedLabel(120, title);
        name.AddThemeColorOverride("font_color", Gold);
        AddLine(_end, name, 130);
        AddLine(_end, UiCommon.OutlinedLabel(42, line), 300);
        for (var i = 0; i < all; i++)
        {
            var ball = Icon("assets/props/opening/rice_ball.png", new Vector2(((UiCommon.ScreenWidth - (all * EndBall)) / 2) + (i * EndBall), 385), EndBall * 0.85f);
            ball.Modulate = i < rice ? Colors.White : Gone;
            _end.AddChild(ball);
        }

        AddLine(_end, UiCommon.OutlinedLabel(34, again), UiCommon.ScreenHeight - 180);
        Fade(_end, 1, 1.4f);
    }

    public void Clear()
    {
        _end?.QueueFree();
        _end = null;
        _keys.Modulate = Colors.Transparent;
        Dark(false);
    }

    private static void AddLine(Control parent, Label label, float top)
    {
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Position = new Vector2(0, top);
        label.CustomMinimumSize = new Vector2(UiCommon.ScreenWidth, 0);
        parent.AddChild(label);
    }

    private static void Fade(Control what, float alpha, float seconds) => what.CreateTween().TweenProperty(what, "modulate:a", alpha, seconds);

    private void BuildKeys()
    {
        AddChild(_keys);
        var title = UiCommon.OutlinedLabel(72, GameServices.Messages.Get(MessageKeys.OpeningMoveTitle));
        title.AddThemeColorOverride("font_color", Gold);
        AddLine(_keys, title, KeysTop);
        AddLine(_keys, UiCommon.OutlinedLabel(48, GameServices.Messages.Get(MessageKeys.OpeningMoveKeys)), KeysTop + 100);
    }

    private TextureRect Picture(string file, Vector2 at)
    {
        var picture = Icon(file, at, IconSize);
        _game.AddChild(picture);
        return picture;
    }

    private static TextureRect Icon(string file, Vector2 at, float size) => new()
    {
        Texture = GameServices.Texture(file),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        Size = Vector2.One * size,
        Position = at,
    };
}
