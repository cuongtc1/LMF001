using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>What flies away when a wall of thorns is cut.</summary>
public partial class ThornPieces : Node2D
{
    private const int Kinds = 3;
    private const int Count = 15;
    private const float Gravity = 0.75f;
    private const int Life = 50;
    private const float Size = 0.75f;

    private readonly List<(Sprite2D Sprite, Vector2 Speed, float Spin)> _pieces = [];
    private readonly RandomNumberGenerator _random = new();
    private int _tick;

    /// <param name="height">Of the wall that broke.</param>
    /// <param name="side">The way the sword went.</param>
    public ThornPieces(float height, int side)
    {
        for (var i = 0; i < Count; i++)
        {
            var sprite = new Sprite2D
            {
                Texture = GameServices.Texture($"{OpeningArt.ThornPiece}{i % Kinds}.png"),
                Position = new Vector2(_random.RandfRange(-40, 40), -height * (i + 0.5f) / Count),
                Rotation = _random.RandfRange(-3, 3),
                Scale = Vector2.One * Size * _random.RandfRange(0.7f, 1.25f),
            };
            AddChild(sprite);
            _pieces.Add((sprite, new Vector2((side * _random.RandfRange(2, 17)) + _random.RandfRange(-4, 4), _random.RandfRange(-15, 2)), _random.RandfRange(-0.3f, 0.3f)));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (++_tick > Life)
        {
            QueueFree();
            return;
        }

        for (var i = 0; i < _pieces.Count; i++)
        {
            var (sprite, speed, spin) = _pieces[i];
            speed.Y += Gravity;
            sprite.Position += speed;
            sprite.Rotation += spin;
            _pieces[i] = (sprite, speed, spin);
        }

        Modulate = new Color(1, 1, 1, Mathf.Min(1, (Life - _tick) / 18f));
    }
}
