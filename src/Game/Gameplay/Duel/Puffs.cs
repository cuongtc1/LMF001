using System.Collections.Generic;
using Godot;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Small round clouds in the style of the mushroom pictures: escaping air, spores, landing dust.</summary>
public partial class Puffs : Node2D
{
    private const float Drag = 0.9f;
    private const float Outline = 3;
    private const float Shine = 0.3f;
    private const float FadeFrom = 0.45f;
    private const float SpeedSpread = 0.45f;
    private const float SizeSpread = 0.35f;
    private const float TickSeconds = 1f / 60f;

    public static readonly Color Air = new("f7f1ff");
    public static readonly Color Spore = new("c9a2f2");
    public static readonly Color Blue = new("a9dcff");
    public static readonly Color Dust = new("e6dcbf");
    private static readonly Color Line = new("5b3a7a");

    private readonly List<Puff> _puffs = [];
    private readonly RandomNumberGenerator _random = new();

    /// <summary>A jet of clouds that slows down and fades.</summary>
    /// <param name="spread">Half the opening angle in radians; Pi blows to all sides.</param>
    public void Blow(Vector2 from, Vector2 velocity, float spread, int count, float radius, int ticks, Color color)
    {
        for (var i = 0; i < count; i++)
        {
            var speed = velocity.Rotated(_random.RandfRange(-spread, spread)) * Vary(SpeedSpread);
            _puffs.Add(new Puff(from + (speed * TickSeconds), speed, radius * Vary(SizeSpread), ticks * Vary(SizeSpread), color));
        }
    }

    /// <summary>A small cloud drawn in from somewhere around: the monster breathes in.</summary>
    public void Inhale(Vector2 mouth, float distance, int ticks)
    {
        var from = Vector2.Right.Rotated(_random.RandfRange(-Mathf.Pi, 0)) * distance * Vary(SizeSpread);
        // with the drag a cloud covers speed / (1 - Drag) ticks of way: this lands it in the mouth
        _puffs.Add(new Puff(mouth + from, -from * (1 - Drag) / TickSeconds, 9 * Vary(SizeSpread), ticks, Air));
    }

    /// <summary>The corner everything is measured from has moved: what is in the air stays where it is on screen.</summary>
    public void Shift(Vector2 by)
    {
        for (var i = 0; i < _puffs.Count; i++)
        {
            _puffs[i] = _puffs[i] with { Position = _puffs[i].Position + by };
        }
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step()
    {
        for (var i = _puffs.Count - 1; i >= 0; i--)
        {
            var puff = _puffs[i];
            _puffs[i] = puff with { Position = puff.Position + (puff.Velocity * TickSeconds), Velocity = puff.Velocity * Drag, Age = puff.Age + 1 };
            if (_puffs[i].Age >= puff.Ticks)
            {
                _puffs.RemoveAt(i);
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var puff in _puffs)
        {
            var share = puff.Age / puff.Ticks;
            var alpha = Mathf.Min(1, (1 - share) / (1 - FadeFrom));
            var radius = puff.Radius * (0.6f + (0.4f * Mathf.Min(1, share * 3)));
            DrawCircle(puff.Position, radius + Outline, new Color(Line, alpha * 0.8f));
            DrawCircle(puff.Position, radius, new Color(puff.Color, alpha));
            if (puff.Color != Dust)
            {
                DrawCircle(puff.Position - (Vector2.One * radius * Shine), radius * Shine, new Color(Colors.White, alpha)); // air shines, dust does not
            }
        }
    }

    private float Vary(float spread) => _random.RandfRange(1 - spread, 1 + spread);

    private readonly record struct Puff(Vector2 Position, Vector2 Velocity, float Radius, float Ticks, Color Color, int Age = 0);
}
