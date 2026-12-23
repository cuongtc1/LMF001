using Godot;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>The guard has no pose of its own in the stand-in art, so an arc shows it: bright while a parry is possible, dim while it only blocks.</summary>
public partial class GuardArc : Node2D
{
    private const float Radius = 92;
    private const float Spread = 1.05f;
    private const int Points = 24;
    private const float ParryWidth = 11;
    private const float BlockWidth = 6;
    private static readonly Color Parry = new("fff2b0");
    private static readonly Color Block = new(0.62f, 0.77f, 1f, 0.6f);

    private bool _parry;

    public void Show(bool up, bool parry, int facing, Vector2 feet)
    {
        Visible = up;
        Position = feet + new Vector2(0, -90);
        Scale = new Vector2(facing, 1);
        if (_parry != parry)
        {
            _parry = parry;
            QueueRedraw();
        }
    }

    public override void _Draw() => DrawArc(Vector2.Zero, Radius, -Spread, Spread, Points, _parry ? Parry : Block, _parry ? ParryWidth : BlockWidth, true);
}
