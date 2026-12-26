using System.Linq;
using Godot;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>The blue sign "hold the guard": a shield that pops up, beats, and empties while the attack goes on.</summary>
public partial class ShieldSign : Node2D
{
    private const float Size = 46;
    private const float Outline = 8;
    private const int PopTicks = 14;
    private const float Overshoot = 0.35f;
    private const float Beat = 0.07f;
    private const float BeatSpeed = 0.21f;

    private static readonly Color Fill = new("3f8cff");
    private static readonly Color Empty = new("16305e");
    private static readonly Color Line = new("0b1a38");
    private static readonly Color Edge = new("e8f4ff");

    /// <summary>Half a shield from the top middle to the tip, in shares of the size.</summary>
    private static readonly Vector2[] Half =
    [
        new(0, -1), new(0.4f, -0.84f), new(0.86f, -0.76f), new(0.88f, -0.1f), new(0.7f, 0.42f), new(0.38f, 0.84f), new(0, 1.12f),
    ];

    private static readonly Vector2[] Shape = [.. Half, .. Half.Skip(1).Take(Half.Length - 2).Reverse().Select(point => point with { X = -point.X })];

    private int _tick;
    private float _left = 1;

    /// <param name="left">1 is full, 0 when the attack ends.</param>
    public void Step(float left)
    {
        _left = left;
        _tick++;
        var pop = Mathf.Min(1, _tick / (float)PopTicks);
        Scale = Vector2.One * (pop + (Overshoot * Mathf.Sin(pop * Mathf.Pi)) + (Beat * Mathf.Sin(_tick * BeatSpeed)));
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !Visible)
        {
            _tick = 0;
        }
    }

    public override void _Draw()
    {
        var points = Shape.Select(point => point * Size).ToArray();
        DrawPolyline([.. points, points[0], points[1]], Line, Outline * 2.2f, true);
        DrawColoredPolygon(points, Empty);
        var top = Mathf.Lerp(Size * 1.12f, -Size, _left);
        Vector2[] below = [new(-Size, top), new(Size, top), new(Size, Size * 2), new(-Size, Size * 2)];
        foreach (var part in Geometry2D.IntersectPolygons(points, below))
        {
            DrawColoredPolygon(part, Fill);
        }

        DrawPolyline([.. points, points[0], points[1]], Edge, Outline, true);
        DrawLine(new Vector2(0, -Size * 0.55f), new Vector2(0, Size * 0.6f), Edge, Outline * 0.8f, true);
        DrawLine(new Vector2(-Size * 0.45f, -Size * 0.12f), new Vector2(Size * 0.45f, -Size * 0.12f), Edge, Outline * 0.8f, true);
    }
}
