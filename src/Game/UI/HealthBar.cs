using Godot;
using LumiFeast.Logic.Combat;

namespace LumiFeast.Game.UI;

/// <summary>A flat bar that shows how much is left; a pale strip runs after the loss, so a hit can be read.</summary>
public partial class HealthBar : Control
{
    private const float Edge = 4;
    private const float LowShare = 0.3f;
    private const float CatchUp = 0.006f;
    private static readonly Color Back = new(0.1f, 0.06f, 0.12f, 0.85f);
    private static readonly Color Lost = new("fff0d8");
    private static readonly Color Low = new("ffb347");

    private readonly Color _fill;
    private float _share = 1;
    private float _trail = 1;

    public HealthBar(Vector2 size, Color fill)
    {
        Size = size;
        _fill = fill;
    }

    /// <summary>Once per tick.</summary>
    public void Show(Health health)
    {
        _share = (float)health.Current / health.Max;
        _trail = Mathf.Max(_share, _trail - CatchUp);
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(-Vector2.One * Edge, Size + (Vector2.One * Edge * 2)), Back);
        DrawRect(new Rect2(Vector2.Zero, new Vector2(Size.X * _trail, Size.Y)), Lost);
        DrawRect(new Rect2(Vector2.Zero, new Vector2(Size.X * _share, Size.Y)), _share > LowShare ? _fill : Low);
    }
}
