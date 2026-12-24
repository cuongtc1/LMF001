using Godot;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel.Food;

/// <summary>"I am hungry": a bubble with a bowl over a sitting monster. The ring is its patience, C shows when it can be fed.</summary>
public partial class SitterBubble : Node2D
{
    private const float Radius = 62;
    private const float RingWidth = 9;
    private const float BowlSize = 84;
    private const float Rise = 100;
    private const float Pulse = 0.06f;
    private const int KeySize = 44;
    private static readonly Color Paper = new("fffdf4");
    private static readonly Color Edge = new("5a3a2a");
    private static readonly Color Ring = new("ffb347");
    private static readonly Color KeyColor = new("ff7a3c");

    private Sitter _sitter = null!;
    private bool _canFeed;
    private int _age;

    public void Setup(Sitter sitter) => _sitter = sitter;

    public void Step(float groundY, bool canFeed)
    {
        _age++;
        _canFeed = canFeed;
        Position = new Vector2(_sitter.Monster.X, groundY - _sitter.Monster.Def.View.Height - Rise);
        Scale = Vector2.One * (Mathf.Min(1, _age / 10f) * (1 + (canFeed ? Pulse * Mathf.Sin(_age * 0.25f) : 0)));
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2[] tail = [new(-16, Radius - 10), new(16, Radius - 10), new(0, Radius + 26)];
        DrawCircle(Vector2.Zero, Radius + 5, Edge);
        DrawPolyline([tail[0], tail[2], tail[1]], Edge, 10);
        DrawColoredPolygon(tail, Paper);
        DrawCircle(Vector2.Zero, Radius, Paper);
        DrawArc(Vector2.Zero, Radius - RingWidth, -Mathf.Pi / 2, (Mathf.Tau * (1 - _sitter.Share)) - (Mathf.Pi / 2), 40, Ring, RingWidth, true);
        DrawTextureRect(FoodPictures.Get(FoodPictures.EmptyBowl), new Rect2(-BowlSize / 2, (-BowlSize / 2) - 4, BowlSize, BowlSize), false);
        if (_canFeed)
        {
            var at = new Vector2(Radius * 0.8f, -Radius * 0.75f);
            DrawCircle(at, 32, Edge);
            DrawCircle(at, 28, KeyColor);
            DrawString(ThemeDB.FallbackFont, at + new Vector2(-14, 15), "C", HorizontalAlignment.Left, -1, KeySize, Colors.White);
        }
    }
}
