using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Boons;
using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.UI;

/// <summary>What stays on screen in the first run: health, the dishes and techniques she has, the friend, the boss's health, and Orin's words at a fire.</summary>
public partial class FirstRunHud : CanvasLayer
{
    private const float Left = 48;
    private const float Top = 44;
    private const float BarWidth = 520;
    private const float BarHeight = 28;
    private const float RowTop = 92;
    private const float IconSize = 60;
    private const float IconGap = 10;
    private const float PopTime = 0.45f;
    private const float FriendSize = 84;
    private const float BossWidth = 900;
    private const float BossTop = 990;
    private const float LineTop = 900;
    private const int LineSize = 40;
    private const float FadeTime = 0.35f;
    private static readonly Color HeroFill = new("66d17a");
    private static readonly Color BossFill = new("c86be8");
    private static readonly Color Plate = new(0.1f, 0.06f, 0.12f, 0.6f);
    private static readonly Color Orin = new("a9dcff");

    private readonly HealthBar _health = new(new Vector2(BarWidth, BarHeight), HeroFill) { Position = new Vector2(Left, Top) };
    private readonly HealthBar _boss = new(new Vector2(BossWidth, BarHeight * 0.7f), BossFill) { Position = new Vector2((UiCommon.ScreenWidth - BossWidth) / 2, BossTop), Visible = false };
    private readonly PanelContainer _speech = new() { Modulate = Colors.Transparent };
    private readonly Label _line = UiCommon.OutlinedLabel(LineSize);
    private readonly List<string> _taken = [];
    private readonly List<Node> _icons = [];
    private TextureRect? _friend;
    private string? _friendId;

    public override void _Ready()
    {
        AddChild(_health);
        AddChild(_boss);
        _line.AddThemeColorOverride("font_color", Orin);
        _speech.AddThemeStyleboxOverride("panel", UiCommon.RoundPanel(Plate, 18));
        _speech.AddChild(_line);
        AddChild(_speech);
    }

    public void Show(Health health, IReadOnlyList<string> taken, string? friend, DuelMonster? boss)
    {
        _health.Show(health);
        _boss.Visible = boss is not null;
        if (boss is not null)
        {
            _boss.Show(boss.Health);
        }

        foreach (var id in taken.Skip(_taken.Count).ToList())
        {
            AddIcon(id);
        }

        if (friend != _friendId)
        {
            ShowFriend(friend);
        }
    }

    /// <summary>A new run starts with nothing.</summary>
    public void Clear()
    {
        _icons.ForEach(icon => icon.QueueFree());
        _icons.Clear();
        _taken.Clear();
        ShowFriend(null);
        Say(null);
    }

    /// <summary>Orin's voice out of the necklace; null: silence.</summary>
    public void Say(string? words)
    {
        if (words is not null)
        {
            _line.Text = words;
            _speech.Size = Vector2.Zero; // as wide as the words, no wider
            _speech.Position = new Vector2((UiCommon.ScreenWidth - _speech.GetCombinedMinimumSize().X) / 2, LineTop);
        }

        _speech.CreateTween().TweenProperty(_speech, "modulate:a", words is null ? 0f : 1f, FadeTime);
    }

    private void AddIcon(string id)
    {
        var size = Vector2.One * IconSize;
        var plate = new Panel { Position = new Vector2(Left + (_taken.Count * (IconSize + IconGap)), RowTop), Size = size, PivotOffset = size / 2 };
        plate.AddThemeStyleboxOverride("panel", UiCommon.RoundPanel(Plate, 0));
        plate.AddChild(Picture(BoonPictures.Get(id), size));
        AddChild(plate);
        _taken.Add(id);
        _icons.Add(plate);
        Pop(plate);
    }

    private void ShowFriend(string? id)
    {
        _friendId = id;
        _friend?.QueueFree();
        _friend = null;
        if (id is null)
        {
            return;
        }

        var view = GameServices.Data.Duel.Monsters[id].View;
        var size = Vector2.One * FriendSize;
        _friend = Picture(GameServices.Texture($"{view.Folder}/{view.Healed}"), size);
        _friend.Position = new Vector2(Left + BarWidth + 22, Top - 22);
        _friend.PivotOffset = size / 2;
        AddChild(_friend);
        Pop(_friend);
    }

    private static TextureRect Picture(Texture2D texture, Vector2 size) => new()
    {
        Texture = texture,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        Size = size,
    };

    private static void Pop(Control icon)
    {
        icon.Scale = Vector2.Zero;
        icon.CreateTween().TweenProperty(icon, "scale", Vector2.One, PopTime).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }
}
