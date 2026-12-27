using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>Bands of light behind whatever moves too fast for the eye: a thrown monster, a plunge, a seed on its way back.</summary>
public partial class Streaks : Node2D
{
    private const int Life = 13;
    private const float Farthest = 260; // a longer step is not a flight

    private readonly Dictionary<int, List<Mark>> _marks = [];

    private readonly record struct Mark(Vector2 At, float Width, Color Color, int Age);

    /// <summary>Once per tick for everything that flies now.</summary>
    /// <param name="id">Its own number, so two bands never join.</param>
    public void Add(int id, Vector2 at, float width, Color color)
    {
        if (!_marks.TryGetValue(id, out var line))
        {
            line = [];
            _marks[id] = line;
        }

        if (line.Count > 0 && line[^1].At.DistanceTo(at) > Farthest)
        {
            line.Clear();
        }

        line.Add(new Mark(at, width, color, 0));
    }

    /// <summary>One tick. Call it only while nothing is frozen, before the new marks.</summary>
    public void Step()
    {
        foreach (var (id, line) in _marks.ToList())
        {
            for (var i = 0; i < line.Count; i++)
            {
                line[i] = line[i] with { Age = line[i].Age + 1 };
            }

            line.RemoveAll(mark => mark.Age > Life);
            if (line.Count == 0)
            {
                _marks.Remove(id);
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var line in _marks.Values)
        {
            for (var i = 1; i < line.Count; i++)
            {
                var (a, b) = (line[i - 1], line[i]);
                var side = (b.At - a.At).Orthogonal().Normalized();
                if (a.Age != b.Age + 1 || side == Vector2.Zero)
                {
                    continue; // it stood still in between
                }

                var (shareA, shareB) = (Share(a), Share(b));
                DrawPrimitive(
                    [a.At + (side * a.Width * shareA / 2), b.At + (side * b.Width * shareB / 2), b.At - (side * b.Width * shareB / 2), a.At - (side * a.Width * shareA / 2)],
                    [Fade(a, shareA), Fade(b, shareB), Fade(b, shareB), Fade(a, shareA)],
                    []);
            }
        }
    }

    private static float Share(in Mark mark) => 1 - (mark.Age / (float)(Life + 1));

    private static Color Fade(in Mark mark, float share) => mark.Color with { A = mark.Color.A * share };
}
