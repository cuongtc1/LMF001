using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>The thorns that grow shut behind her: low at the edge, over her head a little farther back, and dark behind that.</summary>
public partial class ThornFrontView : Node2D
{
    private const float Gap = 105;
    private const int Columns = 13;
    private const float Tall = 760;
    private const float RisePixels = 330;
    private const float Overlap = 50;
    private const float DarkFrom = 260;
    private static readonly Color Dark = new("2a1238");

    private float _edge;
    private int _tick;

    public ThornFrontView() => ZIndex = GameConstants.PlayerZIndex + 3;

    public void Step(float? edge, float groundY)
    {
        Visible = edge is not null;
        if (edge is not { } x)
        {
            return;
        }

        _tick++;
        _edge = x;
        Position = new Vector2(0, groundY + 10);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var texture = GameServices.Texture(OpeningArt.ThornWall);
        var shade = new Color(Dark, 0.92f);
        DrawPolygon(
            [new(_edge - DarkFrom - 420, -1000), new(_edge - DarkFrom, -1000), new(_edge - DarkFrom + 60, 300), new(_edge - DarkFrom - 420, 300)],
            [shade, new Color(Dark, 0), new Color(Dark, 0), shade]);
        DrawRect(new Rect2(_edge - DarkFrom - 2420, -1000, 2000, 1300), shade);
        // the columns stand still in the world; only the edge moves over them, so they grow and do not slide
        var first = Mathf.FloorToInt((_edge + Overlap) / Gap);
        for (var i = first - Columns; i <= first; i++)
        {
            var x = i * Gap;
            var grown = Mathf.Clamp((_edge + Overlap - x) / RisePixels, 0, 1);
            var full = Tall * (0.75f + (0.25f * Mathf.Sin(i * 2.4f)));
            var tall = full * Mathf.Sqrt(grown);
            var width = texture.GetWidth() * Tall / texture.GetHeight() * 1.1f;
            var lean = 0.05f * Mathf.Sin((_tick * 0.09f) + i);
            DrawSetTransform(new Vector2(x, 0), lean, new Vector2(i % 2 == 0 ? 1 : -1, 1));
            // it comes up out of the ground: the part below the grass is not drawn
            DrawTextureRectRegion(texture, new Rect2(-width / 2, -tall, width, tall), new Rect2(0, 0, texture.GetWidth(), texture.GetHeight() * tall / full));
        }

        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
