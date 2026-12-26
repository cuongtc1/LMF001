using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;

namespace LumiFeast.Game.Gameplay.Combat;

/// <summary>Hitstop, screen shake, effects and damage numbers for one stage.</summary>
public partial class GameFeel : Node2D
{
    private const string Ring = "slash_ring";
    private const int Stack = 6;

    /// <summary>Labels keep this share of their height between their lines.</summary>
    private const float LineShare = 0.8f;

    private readonly List<Label> _texts = [];
    private readonly SeededRandom _random = new((ulong)System.DateTime.Now.Ticks);
    private GameFeelDef _feel = null!;
    private Camera2D _camera = null!;
    private VfxPlayer? _ring;
    private int _hitstop;
    private float _shake;

    public bool Frozen => _hitstop > 0;

    public void Setup(GameFeelDef feel, Camera2D camera)
    {
        _feel = feel;
        _camera = camera;
        ProcessPhysicsPriority = -100;
    }

    public void Hitstop(int ticks) => _hitstop = Mathf.Max(_hitstop, ticks);

    public void Shake(float pixels) => _shake = Mathf.Max(_shake, pixels);

    public void PlayEffect(string id, Vector2 position, int facing)
    {
        if (id == Ring && IsInstanceValid(_ring))
        {
            return; // a second one on top hides the fight
        }

        var effect = new VfxPlayer();
        _ring = id == Ring ? effect : _ring;
        AddChild(effect);
        effect.Play(id, position, facing);
    }

    public void ShowDamage(Vector2 position, int amount, Color color) => ShowText(position, amount.ToString(), color);

    /// <param name="slowness">2 keeps the text twice as long as a damage number.</param>
    public void ShowText(Vector2 position, string text, Color color, float slowness = 1)
    {
        var label = new Label { Text = text, Position = position, ZIndex = 20 };
        label.AddThemeFontSizeOverride("font_size", 38);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 8);
        AddChild(label);
        position = FreePlace(label);
        label.Position = position;
        _texts.Add(label);
        var seconds = slowness * _feel.DamageNumberTicks / GameConstants.TicksPerSecond;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(label, "position:y", position.Y - _feel.DamageNumberRise, seconds).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(label, "modulate:a", 0f, seconds).SetEase(Tween.EaseType.In);
        tween.Chain().TweenCallback(Callable.From(label.QueueFree));
    }

    /// <summary>Above the texts that are already there.</summary>
    private Vector2 FreePlace(Label label)
    {
        _texts.RemoveAll(text => !IsInstanceValid(text) || text.IsQueuedForDeletion());
        var size = label.GetMinimumSize() * new Vector2(1, LineShare);
        var place = new Rect2(label.Position, size);
        for (var i = 0; i < Stack && _texts.Find(text => place.Intersects(new Rect2(text.Position, text.GetMinimumSize() * new Vector2(1, LineShare)))) is { } other; i++)
        {
            place.Position = new Vector2(place.Position.X, other.Position.Y - size.Y);
        }

        return place.Position;
    }

    public override void _PhysicsProcess(double delta)
    {
        _hitstop = Mathf.Max(0, _hitstop - 1);
        _shake = Mathf.MoveToward(_shake, 0, _feel.ShakeDecay * (float)delta);
        _camera.Offset = _shake > 0
            ? new Vector2((float)(_random.NextDouble() - 0.5) * 2 * _shake, (float)(_random.NextDouble() - 0.5) * 2 * _shake)
            : Vector2.Zero;
    }
}
