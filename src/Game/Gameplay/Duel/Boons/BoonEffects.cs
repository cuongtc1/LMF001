using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Game.Gameplay.Duel.Boons;

/// <summary>What a dish or a technique adds to the picture, drawn by code in the thick-lined style of the monsters.</summary>
public partial class BoonEffects : Node2D
{
    private const float Line = 7;
    private const int CutTicks = 15;
    private const int CutGrowTicks = 4;
    private const float CutLength = 330;
    private const float CutWidth = 40;
    private const int BurstTicks = 16;
    private const int BurstSpikes = 11;
    private const int DropTicks = 26;
    private const int RingTicks = 18;
    private const int HeartTicks = 46;

    private static readonly Color Ink = new("4a2338");
    private static readonly Color ChargeColor = new("ffd75a");

    /// <summary>The color of everything she does herself.</summary>
    public static readonly Paint Gold = new(new Color("ffc531"), new Color("fff7cf"));
    private static readonly Paint Love = new(new Color("ff7fa3"), new Color("ffe0ea"));

    private readonly List<Effect> _effects = [];
    private IReadOnlyList<SlashWave> _waves = [];
    private float _groundY;
    private int _tick;
    private (Vector2 At, float Share)? _charge;

    /// <summary>The colors of one dish: the fill and its bright middle.</summary>
    public readonly record struct Paint(Color Fill, Color Core);

    public void Setup(float groundY) => _groundY = groundY;

    /// <summary>One tick. Call it only while the fight is not frozen, so a hitstop holds the whole picture.</summary>
    public void Step(IReadOnlyList<SlashWave> waves)
    {
        _tick++;
        _charge = null;
        _waves = waves;
        for (var i = _effects.Count - 1; i >= 0; i--)
        {
            _effects[i] = _effects[i] with { Age = _effects[i].Age + 1 };
            if (_effects[i].Age >= _effects[i].Ticks)
            {
                _effects.RemoveAt(i);
            }
        }

        QueueRedraw();
    }

    /// <summary>A blade of light through a body.</summary>
    public void Cut(Vector2 at, float angle, Paint paint, float size = 1) => _effects.Add(new Effect(DrawCut, at, at, angle, size, paint, CutTicks));

    /// <summary>A comic star that jumps to its full reach at once and then thins out.</summary>
    public void Burst(Vector2 at, float radius, Paint paint) => _effects.Add(new Effect(DrawBurst, at, at, 0, radius, paint, BurstTicks));

    /// <summary>A ring that runs outward.</summary>
    public void Ring(Vector2 at, float radius, Paint paint) => _effects.Add(new Effect(DrawRing, at, at, 0, radius, paint, RingTicks));

    /// <summary>Round drops that fly over in an arc, one after the other.</summary>
    public void Drops(Vector2 from, Vector2 to, int count, Paint paint)
    {
        for (var i = 0; i < count; i++)
        {
            _effects.Add(new Effect(DrawDrop, from + (Vector2.Right.Rotated(i * 2.4f) * 34), to, 90 + (i % 3 * 45), 12 - (i % 3 * 2), paint, DropTicks + (i * 3)));
        }
    }

    /// <summary>That was good: three hearts rise and sway.</summary>
    public void Hearts(Vector2 at)
    {
        for (var i = -1; i <= 1; i++)
        {
            _effects.Add(new Effect(DrawHeart, at + new Vector2(i * 46, Mathf.Abs(i) * 18), at, i, i == 0 ? 17 : 12, Love, HeartTicks));
        }
    }

    /// <summary>The middle of the blade while she holds the sword over her shoulder for the third slash.</summary>
    public static Vector2 BladeTop(Vector2 feet, int facing) => feet + new Vector2(-facing * 95, -296);

    /// <summary>Light streams into the raised sword; call it on every tick of the charge.</summary>
    public void Charge(Vector2 feet, int facing, float share) => _charge = (BladeTop(feet, facing), share);

    public override void _Draw()
    {
        foreach (var effect in _effects)
        {
            effect.Draw(effect);
        }

        foreach (var wave in _waves)
        {
            DrawWave(wave);
        }

        if (_charge is { } charge)
        {
            DrawCharge(charge.At, charge.Share);
        }
    }

    private void DrawCharge(Vector2 at, float share)
    {
        const int motes = 9;
        const int fall = 22;
        for (var i = 0; i < motes; i++)
        {
            var way = ((_tick + (i * fall / motes * 2)) % fall) / (float)fall;
            var from = Vector2.Right.Rotated((i * 2.4f) + (_tick / fall)) * (170 - (90 * share));
            var (tail, head) = (at + (from * (1 - (way * way))), at + (from * (1 - Mathf.Min(1, (way * way) + 0.22f))));
            DrawLine(tail, head, new Color(ChargeColor, way), 5 + (3 * share), true);
        }

        var pulse = share >= 1 ? 1 + (0.18f * Mathf.Sin(_tick * 0.7f)) : 1;
        var size = (14 + (34 * share)) * pulse;
        DrawSparkle(at, size + 6, new Color(Ink, 0.7f));
        DrawSparkle(at, size, ChargeColor);
        DrawSparkle(at, size * 0.55f, Colors.White);
    }

    /// <summary>A star with four thin points.</summary>
    private void DrawSparkle(Vector2 at, float size, Color color)
    {
        var points = new Vector2[8];
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = at + (Vector2.Up.Rotated(i * Mathf.Pi / 4) * (i % 2 == 0 ? size : size * 0.3f));
        }

        DrawColoredPolygon(points, color);
    }

    private static float Out(float share) => 1 - Mathf.Pow(1 - Mathf.Clamp(share, 0, 1), 3);

    private void DrawCut(Effect effect)
    {
        var grown = Out((effect.Age + 2) / (float)CutGrowTicks); // long enough at once to look right in a hitstop
        var fade = Mathf.Clamp((effect.Age - CutGrowTicks) / (float)(CutTicks - CutGrowTicks), 0, 1);
        var length = CutLength * effect.Size;
        var way = Vector2.Right.Rotated(effect.Angle);
        var (tail, head) = (Mathf.Lerp(-0.5f, 0.3f, fade * fade) * length, (grown - 0.5f) * length);
        if (head - tail < 12)
        {
            return;
        }

        var width = CutWidth * effect.Size * (1 - (fade * 0.8f));
        DrawLens(effect.At + (way * tail), effect.At + (way * head), width + Line, new Color(Ink, 0.9f * (1 - fade)));
        DrawLens(effect.At + (way * tail), effect.At + (way * head), width, effect.Paint.Fill);
        DrawLens(effect.At + (way * tail), effect.At + (way * head), width * 0.5f, effect.Paint.Core);
    }

    /// <summary>Pointed at both ends, thickest a little before the head.</summary>
    private void DrawLens(Vector2 from, Vector2 to, float width, Color color)
    {
        const int steps = 10;
        var side = (to - from).Orthogonal().Normalized() * width / 2;
        var points = new Vector2[steps * 2];
        for (var i = 0; i <= steps; i++)
        {
            var share = i / (float)steps;
            var middle = from.Lerp(to, share);
            var thick = Mathf.Sin(Mathf.Pow(share, 1.4f) * Mathf.Pi);
            points[i] = middle + (side * thick);
            if (i is > 0 and < steps)
            {
                points[(steps * 2) - i] = middle - (side * thick * 0.45f);
            }
        }

        DrawColoredPolygon(points, color);
    }

    private void DrawBurst(Effect effect)
    {
        var share = effect.Age / (float)BurstTicks;
        var radius = effect.Size * (0.45f + (0.55f * Out(share * 2.2f)));
        var hole = Out((share - 0.12f) / 0.6f); // it opens from the middle, so nobody stays hidden behind it
        var alpha = 1 - Mathf.Pow(share, 4);
        DrawStar(effect.At, radius + Line, hole, new Color(Ink, alpha));
        DrawStar(effect.At, radius, hole, new Color(effect.Paint.Fill, alpha));
        DrawStar(effect.At, radius * 0.72f, hole, new Color(effect.Paint.Core, alpha));
    }

    private void DrawStar(Vector2 at, float radius, float hole, Color color)
    {
        const float valley = 0.62f;
        for (var i = 0; i < BurstSpikes; i++)
        {
            Vector2 Point(float turn, float reach) => at + (Vector2.Up.Rotated((i + turn) * Mathf.Tau / BurstSpikes) * radius * reach * new Vector2(1, 0.8f));
            var spike = 1 - (i % 3 * 0.12f);
            var inner = hole * valley * 0.98f;
            DrawColoredPolygon([Point(-0.5f, inner), Point(-0.5f, valley), Point(0, spike), Point(0.5f, valley), Point(0.5f, inner), Point(0, inner - 0.01f)], color);
        }
    }

    private void DrawRing(Effect effect)
    {
        var share = effect.Age / (float)RingTicks;
        var radius = effect.Size * (0.35f + (0.65f * Out(share)));
        var width = 26 * (1 - share);
        DrawArc(effect.At, radius, 0, Mathf.Tau, 56, new Color(Ink, 0.6f * (1 - share)), width + Line, true);
        DrawArc(effect.At, radius, 0, Mathf.Tau, 56, new Color(effect.Paint.Fill, 1 - share), width, true);
        DrawArc(effect.At, radius, 0, Mathf.Tau, 56, new Color(effect.Paint.Core, 1 - share), width * 0.4f, true);
    }

    private void DrawDrop(Effect effect)
    {
        var share = Mathf.Clamp((effect.Age - (effect.Ticks - DropTicks)) / (float)DropTicks, 0, 1);
        var eased = share * share * (3 - (2 * share));
        var at = effect.At.Lerp(effect.To, eased) + new Vector2(0, -effect.Angle * Mathf.Sin(eased * Mathf.Pi));
        DrawCircle(at, effect.Size + 4, Ink);
        DrawCircle(at, effect.Size, effect.Paint.Fill);
        DrawCircle(at - (Vector2.One * effect.Size * 0.3f), effect.Size * 0.35f, effect.Paint.Core);
    }

    private void DrawHeart(Effect effect)
    {
        var share = effect.Age / (float)HeartTicks;
        var at = effect.At + new Vector2((effect.Angle * 16 * share) + (7 * Mathf.Sin((effect.Age * 0.2f) + effect.Angle)), -80 * Out(share));
        var alpha = Mathf.Min(1, (1 - share) * 3);
        var size = effect.Size * Mathf.Min(1, effect.Age / 7f);
        DrawHeartShape(at, size + 5, new Color(Ink, alpha));
        DrawHeartShape(at, size, new Color(effect.Paint.Fill, alpha));
        DrawCircle(at + new Vector2(-size * 0.45f, -size * 0.5f), size * 0.22f, new Color(effect.Paint.Core, alpha));
    }

    private void DrawHeartShape(Vector2 at, float size, Color color)
    {
        const int steps = 18;
        var points = new Vector2[steps];
        for (var i = 0; i < steps; i++)
        {
            var turn = i * Mathf.Tau / steps;
            var x = Mathf.Pow(Mathf.Sin(turn), 3);
            var y = -((13 * Mathf.Cos(turn)) - (5 * Mathf.Cos(2 * turn)) - (2 * Mathf.Cos(3 * turn)) - Mathf.Cos(4 * turn)) / 16;
            points[i] = at + (new Vector2(x, y) * size);
        }

        DrawColoredPolygon(points, color);
    }

    /// <summary>A flying crescent of cream with two thinner ones behind it.</summary>
    private void DrawWave(SlashWave wave)
    {
        var fade = Mathf.Min(1, (1 - wave.Share) * 3);
        var paint = BoonsView.Paints[wave.Dish];
        for (var i = 2; i >= 0; i--)
        {
            var at = new Vector2(wave.X - (wave.Direction * i * 46), _groundY);
            var size = 1 - (i * 0.16f);
            var alpha = fade * (1 - (i * 0.33f));
            if (i == 0)
            {
                DrawCrescent(at, wave, size, Line, new Color(Ink, alpha * 0.85f));
            }

            DrawCrescent(at, wave, size, 0, new Color(paint.Fill, alpha));
            DrawCrescent(at, wave, size * 0.8f, -8, new Color(paint.Core, alpha));
        }
    }

    private void DrawCrescent(Vector2 feet, SlashWave wave, float size, float grow, Color color)
    {
        const int steps = 12;
        var half = (wave.Height * size / 2) + grow;
        var middle = feet - new Vector2(0, (wave.Height / 2) + (4 * Mathf.Sin(_tick * 0.6f)));
        var points = new Vector2[steps * 2];
        for (var i = 0; i <= steps; i++)
        {
            var angle = Mathf.Lerp(-Mathf.Pi / 2, Mathf.Pi / 2, i / (float)steps);
            var y = Mathf.Sin(angle) * half;
            var bulge = Mathf.Cos(angle);
            points[i] = middle + new Vector2(wave.Direction * (bulge * ((wave.Width * size * 0.75f) + grow)), y);
            if (i is > 0 and < steps)
            {
                points[(steps * 2) - i] = middle + new Vector2(wave.Direction * (bulge * ((wave.Width * size * 0.28f) - grow)), y);
            }
        }

        DrawColoredPolygon(points, color);
    }

    private readonly record struct Effect(Action<Effect> Draw, Vector2 At, Vector2 To, float Angle, float Size, Paint Paint, int Ticks, int Age = 0);
}
