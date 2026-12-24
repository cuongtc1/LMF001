using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.UI;

/// <summary>Screen texts of the combat test: hero health, the wave, the keys, and "again?" after a fight.</summary>
public partial class DuelHud : CanvasLayer
{
    private const float BarWidth = 520;
    private const float BarHeight = 26;
    private const int TitleSeconds = 2;

    private static readonly Color BarBack = new(0.1f, 0.06f, 0.12f, 0.85f);
    private static readonly Color BarFill = new("66d17a");
    private static readonly Color BarLow = new("ffb347");

    private readonly ColorRect _fill = new() { Position = new Vector2(48, 48), Size = new Vector2(BarWidth, BarHeight) };
    private Label _title = null!;
    private Label _result = null!;
    private Label _hint = null!;
    private Label _keys = null!;
    private Label _signs = null!;
    private Tween? _titleTween;

    public void Setup()
    {
        AddChild(new ColorRect { Color = BarBack, Position = new Vector2(44, 44), Size = new Vector2(BarWidth + 8, BarHeight + 8) });
        AddChild(_fill);
        _title = Centered(46, 130);
        _result = Centered(84, 330);
        _hint = Centered(38, 450);
        _keys = UiCommon.OutlinedLabel(24);
        _keys.Position = new Vector2(48, UiCommon.ScreenHeight - 56);
        AddChild(_keys);
        _signs = UiCommon.OutlinedLabel(30);
        _signs.Position = new Vector2(48, UiCommon.ScreenHeight - 104);
        AddChild(_signs);
    }

    /// <summary>The keys and what the two colors mean, with or without the guard.</summary>
    public void ShowMode(bool guard)
    {
        _signs.Text = GameServices.Messages.Get(guard ? MessageKeys.DuelSignsGuard : MessageKeys.DuelSigns);
        _keys.Text = GameServices.Messages.Get(guard ? MessageKeys.DuelKeysGuard : MessageKeys.DuelKeys);
    }

    public void ShowFoodRun(bool withFood)
    {
        _signs.Text = GameServices.Messages.Get(withFood ? MessageKeys.FoodSigns : MessageKeys.DuelSigns);
        _keys.Text = GameServices.Messages.Get(withFood ? MessageKeys.FoodKeys : MessageKeys.FoodKeysPlain);
    }

    public void ShowHealth(Health health)
    {
        var share = (float)health.Current / health.Max;
        _fill.Size = new Vector2(BarWidth * share, BarHeight);
        _fill.Color = share > 0.3f ? BarFill : BarLow;
    }

    public void ShowWave(int wave, int waves, string title)
    {
        _result.Text = string.Empty;
        _hint.Text = string.Empty;
        _title.Text = GameServices.Messages.Get(MessageKeys.DuelWave, wave + 1, waves, title);
        _title.Modulate = Colors.White;
        _titleTween?.Kill();
        _titleTween = CreateTween();
        _titleTween.TweenInterval(TitleSeconds);
        _titleTween.TweenProperty(_title, "modulate:a", 0f, 0.5f);
    }

    public void ShowResult(bool won)
    {
        _result.Text = GameServices.Messages.Get(won ? MessageKeys.DuelWon : MessageKeys.DuelLost);
        _hint.Text = GameServices.Messages.Get(won ? MessageKeys.DuelAgain : MessageKeys.DuelRetry);
    }

    public void ShowFoodResult(bool won, FoodStats stats)
    {
        _result.Text = GameServices.Messages.Get(won ? MessageKeys.FoodWon : MessageKeys.DuelLost);
        _hint.Text = $"{GameServices.Messages.Get(MessageKeys.FoodHealth, string.Join("  /  ", stats.HealthAfterFight))}\n{GameServices.Messages.Get(MessageKeys.FoodAgain)}";
    }

    private Label Centered(int size, float y)
    {
        var label = UiCommon.OutlinedLabel(size);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.Position = new Vector2(0, y);
        label.Size = new Vector2(UiCommon.ScreenWidth, size * 1.5f);
        AddChild(label);
        return label;
    }
}
