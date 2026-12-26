using Godot;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel.Food;

/// <summary>The pot between two fights, drawn in code: iron, fire and steam. It hops in, and shakes while it cooks.</summary>
public partial class PotView : Node2D
{
    private const float Width = 170;
    private const float Height = 110;
    private const float Legs = 34;
    private const int AppearTicks = 14;
    private static readonly Color Iron = new("4a4458");
    private static readonly Color IronLight = new("6d6680");
    private static readonly Color Soup = new("ffcf7a");
    private static readonly Color Edge = new("2b2433");
    private static readonly Color Fire = new("ff8a2a");
    private static readonly Color FireCore = new("ffe27a");
    private static readonly Color Steam = new(1, 1, 1, 0.5f);

    private int _age;
    private float _cooking;

    public void Step(FoodRun run, float groundY)
    {
        var open = run.Phase is FoodPhase.Pot or FoodPhase.Cooking;
        Visible = open;
        _age = open ? _age + 1 : 0;
        _cooking = run.CookShare;
        var shake = _cooking > 0 ? 3 * Mathf.Sin(_age * 0.9f) : 0;
        Position = new Vector2(run.PotX + shake, groundY);
        var appear = Mathf.Min(1, _age / (float)AppearTicks);
        Scale = new Vector2(1, appear * (1 + (0.25f * Mathf.Sin(appear * Mathf.Pi))));
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (var i = 0; i < 5; i++)
        {
            var x = (i - 2) * 24;
            var flame = 26 + (12 * Mathf.Sin((_age * 0.35f) + (i * 1.7f)));
            DrawColoredPolygon([new(x - 13, 0), new(x + 13, 0), new(x, -flame - 8)], Fire);
            DrawColoredPolygon([new(x - 6, 0), new(x + 6, 0), new(x, -flame * 0.6f)], FireCore);
        }

        // the belly is a wide ellipse, the rim a flat one on top of it
        Oval(new Vector2(0, -Legs - (Height / 2)), Width / 2, Height / 2, Edge, Iron);
        DrawArc(new Vector2(-Width * 0.18f, -Legs - (Height * 0.5f)), Height * 0.33f, Mathf.Pi * 0.75f, Mathf.Pi * 1.2f, 12, IronLight, 9, true);
        Oval(new Vector2(0, -Legs - Height + 12), Width / 2, 20, Edge, IronLight);
        Oval(new Vector2(0, -Legs - Height + 12), (Width / 2) - 14, 12, Edge, Soup);
        for (var i = 0; i < 3; i++)
        {
            var share = ((_age * 0.012f * (1 + _cooking)) + (i / 3f)) % 1;
            var at = new Vector2(((i - 1) * 40) + (10 * Mathf.Sin((share * 6) + i)), -Legs - Height - (share * 110));
            DrawCircle(at, 9 + (14 * share), Steam with { A = Steam.A * (1 - share) });
        }
    }

    private void Oval(Vector2 center, float radiusX, float radiusY, Color edge, Color fill)
    {
        DrawSetTransform(center, 0, new Vector2(1, radiusY / radiusX));
        DrawCircle(Vector2.Zero, radiusX, edge);
        DrawSetTransform(center, 0, new Vector2((radiusX - 6) / radiusX, (radiusY - 6) / radiusX));
        DrawCircle(Vector2.Zero, radiusX, fill);
        DrawSetTransform(Vector2.Zero);
    }
}
