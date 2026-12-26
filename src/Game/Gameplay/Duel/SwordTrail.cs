using System.Collections.Generic;
using Godot;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>A crescent behind the blade, drawn by code: a blade that turns 90 degrees in one tick needs it to be read.</summary>
public partial class SwordTrail : Node2D
{
    private const float Life = 6;
    private const float LoadedLife = 11;
    private const float LoadedReach = 0.14f; // the loaded cut reaches a little past the blade
    private const int StepsPerTick = 8;
    private const float InnerEdge = 0.5f;
    private const float Strength = 1f;
    private const float RimShare = 0.3f;
    private static readonly Color Core = new(1f, 0.98f, 0.9f);
    private static readonly Color Loaded = new(0.35f, 0.66f, 1f);
    private static readonly Color LoadedEdge = new(0.93f, 0.98f, 1f);

    private readonly List<(Vector2 Hand, float Angle, float Reach, float Age)> _marks = [];

    /// <summary>0..1: how much the sword has stored. The cut of a loaded sword leaves a longer, wider, blue trail.</summary>
    public float Charge { get; set; }

    private float LifeNow => Mathf.Lerp(Life, LoadedLife, Charge);

    public void Clear()
    {
        _marks.Clear();
        QueueRedraw();
    }

    /// <summary>One game tick. hand and tip in this node's own space; swinging = the blade is cutting now.</summary>
    public void Step(Vector2 hand, Vector2 tip, bool swinging)
    {
        for (var index = _marks.Count - 1; index >= 0; index--)
        {
            var mark = _marks[index];
            if (mark.Age + 1 >= LifeNow)
            {
                _marks.RemoveAt(index);
                continue;
            }

            _marks[index] = mark with { Age = mark.Age + 1 };
        }

        if (swinging)
        {
            var blade = (tip - hand) * (1 + (LoadedReach * Charge));
            var angle = blade.Angle();
            if (_marks.Count > 0)
            {
                var last = _marks[^1];
                var turn = Mathf.AngleDifference(last.Angle, angle);
                for (var step = 1; step < StepsPerTick; step++)
                {
                    var part = (float)step / StepsPerTick;
                    _marks.Add((last.Hand.Lerp(hand, part), last.Angle + (turn * part), Mathf.Lerp(last.Reach, blade.Length(), part), Mathf.Lerp(last.Age, 0, part)));
                }
            }

            _marks.Add((hand, angle, blade.Length(), 0));
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        for (var index = 1; index < _marks.Count; index++)
        {
            var (a, b) = (_marks[index - 1], _marks[index]);
            var (fadeA, fadeB) = (Fade(a.Age), Fade(b.Age));
            var (outerA, innerA) = Edge(a, fadeA);
            var (outerB, innerB) = Edge(b, fadeB);
            if (outerA.DistanceSquaredTo(outerB) < 1)
            {
                continue;
            }

            DrawPrimitive([outerA, outerB, innerB, innerA], [Tint(fadeA, 1), Tint(fadeB, 1), Tint(fadeB, 0), Tint(fadeA, 0)], []);
            if (Charge > 0)
            {
                var (rimA, rimB) = (outerA.Lerp(innerA, RimShare), outerB.Lerp(innerB, RimShare));
                var (lightA, lightB) = (new Color(LoadedEdge, fadeA * Charge), new Color(LoadedEdge, fadeB * Charge));
                DrawPrimitive([outerA, outerB, rimB, rimA], [lightA, lightB, new Color(Loaded, 0), new Color(Loaded, 0)], []);
            }
        }
    }

    private float Fade(float age) => Mathf.Max(0, 1 - (age / LifeNow));

    private Color Tint(float fade, float edge) => new(Core.Lerp(Loaded, Charge), fade * fade * Strength * edge);

    private static (Vector2 Outer, Vector2 Inner) Edge((Vector2 Hand, float Angle, float Reach, float Age) mark, float fade)
    {
        var way = Vector2.FromAngle(mark.Angle) * mark.Reach;
        return (mark.Hand + way, mark.Hand + (way * Mathf.Lerp(1, InnerEdge, fade)));
    }
}
