using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Boons;
using LumiFeast.Logic.Common;

namespace LumiFeast.Game.UI;

/// <summary>
/// The cards at a campfire: picture, name and at most four words. It only draws; whoever owns the keys calls
/// <see cref="Point"/> and <see cref="Choose"/>.
/// </summary>
public partial class BoonCards : CanvasLayer
{
    private const float CardWidth = 330;
    private const float CardHeight = 400;
    private const float CardGap = 46;
    private const float CardTop = 170;
    private const float PictureSize = 190;
    private const float PicturePlate = 214;
    private const float PictureTop = 30;
    private const float NameTop = 262;
    private const float RuleTop = 320;
    private const int NameSize = 34;
    private const int RuleSize = 27;
    private const float PointedScale = 1.12f;
    private const float PointedLift = 18;
    private const float DealTime = 0.28f;
    private const float DealDelay = 0.07f;
    private const float DealRise = 90;
    private const float MoveTime = 0.12f;
    private const float LeaveTime = 0.22f;
    private const float ChosenTime = 0.3f;

    private const int OverHud = 30;

    private static readonly Color Paper = new("fff4dc");
    private static readonly Color Plate = new("ffe3b3");
    private static readonly Color Ink = new("4a2338");
    private static readonly Color RuleInk = new("8a4a2a");
    private static readonly Color Pointing = new("ffb92e");
    private static readonly Color NotPointed = new(0.8f, 0.78f, 0.86f);

    private readonly List<Panel> _cards = [];
    private readonly StyleBoxFlat _plain = Box(Paper, Ink, 5, 26);
    private readonly StyleBoxFlat _pointed = Box(Paper, Pointing, 10, 26);
    private int _index = -1;

    public BoonCards() => Layer = OverHud;

    /// <summary>Deals the cards one after the other.</summary>
    public void Open(IReadOnlyList<string> ids, int pointed)
    {
        Close();
        var left = (UiCommon.ScreenWidth - (ids.Count * CardWidth) - ((ids.Count - 1) * CardGap)) / 2;
        for (var i = 0; i < ids.Count; i++)
        {
            var card = Card(ids[i]);
            card.Position = new Vector2(left + (i * (CardWidth + CardGap)), CardTop + DealRise);
            card.Modulate = Colors.Transparent;
            AddChild(card);
            _cards.Add(card);
            Animate(card, i == pointed, DealTime, i * DealDelay, Tween.TransitionType.Back);
        }

        _index = pointed;
    }

    public void Point(int index)
    {
        if (index == _index || index < 0 || index >= _cards.Count)
        {
            return;
        }

        AudioService.Play(SoundIds.UiMove);
        _index = index;
        for (var i = 0; i < _cards.Count; i++)
        {
            Animate(_cards[i], i == index, MoveTime, 0, Tween.TransitionType.Cubic);
        }
    }

    /// <summary>The pointed card jumps toward Lumi and is gone, the others drop away. The picture over her head takes over.</summary>
    public void Choose()
    {
        AudioService.Play(SoundIds.UiConfirm);
        for (var i = 0; i < _cards.Count; i++)
        {
            var card = _cards[i];
            var chosen = i == _index;
            var tween = NewTween(card);
            if (chosen)
            {
                tween.TweenProperty(card, "scale", Vector2.One * 0.25f, ChosenTime).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Back);
            }
            else
            {
                tween.TweenProperty(card, "position:y", CardTop + DealRise, LeaveTime).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Cubic);
            }

            tween.TweenProperty(card, "modulate:a", 0f, LeaveTime).SetDelay(chosen ? ChosenTime - LeaveTime : 0);
            tween.Chain().TweenCallback(Callable.From(card.QueueFree));
        }

        _cards.Clear();
        _index = -1;
    }

    /// <summary>Takes them away at once.</summary>
    public void Close()
    {
        foreach (var card in _cards.Where(IsInstanceValid))
        {
            card.QueueFree();
        }

        _cards.Clear();
        _index = -1;
    }

    private void Animate(Panel card, bool pointed, float time, float delay, Tween.TransitionType way)
    {
        card.ZIndex = pointed ? 1 : 0;
        card.AddThemeStyleboxOverride("panel", pointed ? _pointed : _plain);
        var tween = NewTween(card).SetEase(Tween.EaseType.Out).SetTrans(way);
        tween.TweenProperty(card, "position:y", CardTop - (pointed ? PointedLift : 0), time).SetDelay(delay);
        tween.TweenProperty(card, "scale", Vector2.One * (pointed ? PointedScale : 1), time).SetDelay(delay);
        tween.TweenProperty(card, "modulate", pointed ? Colors.White : NotPointed, time).SetDelay(delay);
    }

    /// <summary>One movement per card: a new one ends the one before.</summary>
    private static Tween NewTween(Panel card)
    {
        const string running = "tween";
        if (card.HasMeta(running) && card.GetMeta(running).As<Tween>() is { } before)
        {
            before.Kill();
        }

        var tween = card.CreateTween().SetParallel();
        card.SetMeta(running, tween);
        return tween;
    }

    private static Panel Card(string id)
    {
        var size = new Vector2(CardWidth, CardHeight);
        var card = new Panel { Size = size, PivotOffset = size / 2 };
        var plate = new Panel { Position = new Vector2((CardWidth - PicturePlate) / 2, PictureTop), Size = Vector2.One * PicturePlate };
        plate.AddThemeStyleboxOverride("panel", Box(Plate, Plate, 0, (int)(PicturePlate / 2)));
        card.AddChild(plate);
        card.AddChild(new TextureRect
        {
            Texture = BoonPictures.Get(id),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2((CardWidth - PictureSize) / 2, PictureTop + ((PicturePlate - PictureSize) / 2)),
            Size = Vector2.One * PictureSize,
        });
        card.AddChild(Words(BoonPictures.Name(id), NameSize, NameTop, Ink));
        card.AddChild(Words(BoonPictures.Rule(id), RuleSize, RuleTop, RuleInk));
        return card;
    }

    private static Label Words(string text, int size, float top, Color color)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(0, top), Size = new Vector2(CardWidth, size) };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static StyleBoxFlat Box(Color fill, Color border, int width, int corner)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border, AntiAliasing = true };
        box.SetCornerRadiusAll(corner);
        box.SetBorderWidthAll(width);
        if (width > 0)
        {
            box.ShadowColor = new Color(0.1f, 0.03f, 0.1f, 0.35f);
            box.ShadowSize = 10;
            box.ShadowOffset = new Vector2(0, 8);
        }

        return box;
    }
}
