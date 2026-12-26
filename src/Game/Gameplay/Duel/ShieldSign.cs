using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>The blue sign "hold the guard": a shield that pops up, beats, and empties while the attack goes on.</summary>
public partial class ShieldSign : Node2D
{
    private const string Picture = "assets/vfx/common/shield_sign.png";
    private const float Height = 104;
    private const int PopTicks = 14;
    private const float Overshoot = 0.35f;
    private const float Beat = 0.07f;
    private const float BeatSpeed = 0.21f;

    private static readonly Color Empty = new(0.2f, 0.26f, 0.45f);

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
        var picture = GameServices.Texture(Picture);
        var size = picture.GetSize();
        var shown = size * (Height / size.Y);
        DrawTextureRect(picture, new Rect2(-shown / 2, shown), false, Empty);
        var gone = 1 - _left;
        DrawTextureRectRegion(picture, new Rect2(-shown.X / 2, (gone - 0.5f) * shown.Y, shown.X, _left * shown.Y), new Rect2(0, gone * size.Y, size.X, _left * size.Y));
    }
}
