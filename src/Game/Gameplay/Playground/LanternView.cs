using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>A round paper lantern on a long string, drawn by code until it has a picture. It swings and flares when she bounces on it.</summary>
public partial class LanternView : Node2D
{
    private const float StringLength = 340;
    private const float Spring = 0.022f;
    private const float Damping = 0.965f;
    private const float Dip = 26;
    private static readonly Color Ink = new("5a2f2a");
    private static readonly Color Paper = new("ffb84d");
    private static readonly Color Light = new("fff0b8");
    private static readonly Color Rib = new("e08a35");
    private static readonly Color String = new("6b5a4a");
    private static readonly Color Gold = new("f2c14e");
    private static readonly Color GoldLight = new("fff3c0");

    private readonly PlayLanternDef _def;
    private readonly bool _bell;
    private float _angle;
    private float _speed;
    private float _dip;
    private float _flare;
    private int _tick;

    public LanternView(PlayLanternDef def, bool bell)
    {
        (_def, _bell) = (def, bell);
        _tick = (int)def.X;
        ZIndex = GameConstants.PlayerZIndex - 3;
    }

    public void Struck(int side)
    {
        _speed += 0.05f * side;
        _dip = 1;
        _flare = 1;
    }

    public void Step()
    {
        _tick++;
        _speed = (_speed - (_angle * Spring)) * Damping;
        _angle += _speed;
        _dip *= 0.86f;
        _flare *= 0.94f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var hook = new Vector2(0, -StringLength);
        var sway = _angle + (0.02f * Mathf.Sin(_tick * 0.03f));
        var middle = hook + new Vector2(0, StringLength + (Dip * _dip)).Rotated(sway);
        DrawPolylineColors([hook, middle], [String with { A = 0 }, String], 4, true);
        DrawSetTransform(middle, sway, Vector2.One);
        if (_bell)
        {
            DrawBell();
        }
        else
        {
            DrawLantern();
        }

        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void DrawLantern()
    {
        var radius = _def.Radius;
        for (var ring = 3; ring > 0; ring--)
        {
            DrawCircle(Vector2.Zero, radius * (1 + (ring * (0.35f + (0.3f * _flare)))), new Color(Paper, 0.09f + (0.12f * _flare)));
        }

        DrawRect(new Rect2(-radius * 0.45f, -radius * 1.12f, radius * 0.9f, radius * 0.28f), Ink);
        DrawRect(new Rect2(-radius * 0.45f, radius * 0.84f, radius * 0.9f, radius * 0.28f), Ink);
        DrawCircle(Vector2.Zero, radius + 5, Ink, true, -1, true);
        DrawCircle(Vector2.Zero, radius, Paper.Lerp(Light, _flare), true, -1, true);
        DrawCircle(new Vector2(0, radius * 0.12f), radius * 0.62f, Light, true, -1, true);
        foreach (var share in new[] { 0.42f, 0.8f })
        {
            DrawEllipseArc(radius * share, radius, Rib);
        }

        DrawLine(new Vector2(0, radius * 1.12f), new Vector2(0, radius * 1.7f), Rib, 5, true);
    }

    private void DrawBell()
    {
        var radius = _def.Radius;
        Vector2[] shape = [new(-0.3f, -0.9f), new(0.3f, -0.9f), new(0.52f, -0.5f), new(0.62f, 0.2f), new(0.95f, 0.72f), new(-0.95f, 0.72f), new(-0.62f, 0.2f), new(-0.52f, -0.5f)];
        for (var i = 0; i < shape.Length; i++)
        {
            shape[i] *= radius;
        }

        DrawCircle(Vector2.Zero, radius * (1.5f + _flare), new Color(GoldLight, 0.14f + (0.3f * _flare)));
        DrawCircle(new Vector2(radius * -0.6f * Mathf.Sin(_angle * 6), radius * 0.8f), radius * 0.2f, Ink, true, -1, true);
        DrawColoredPolygon(shape, Gold.Lerp(GoldLight, _flare));
        DrawPolyline([.. shape, shape[0]], Ink, 6, true);
        DrawLine(new Vector2(-0.32f, -0.45f) * radius, new Vector2(-0.4f, 0.3f) * radius, GoldLight, 9, true);
        DrawLine(new Vector2(-0.66f, 0.42f) * radius, new Vector2(0.66f, 0.42f) * radius, Rib, 6, true);
    }

    private void DrawEllipseArc(float width, float height, Color color)
    {
        const int Steps = 24;
        var points = new Vector2[Steps + 1];
        for (var i = 0; i <= Steps; i++)
        {
            points[i] = new Vector2(Mathf.Cos(i * Mathf.Tau / Steps) * width, Mathf.Sin(i * Mathf.Tau / Steps) * height);
        }

        DrawPolyline(points, color, 3, true);
    }
}
