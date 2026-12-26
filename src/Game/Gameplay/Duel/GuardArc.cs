using System.Linq;
using Godot;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// The guard as a shape of light: an arc in front (bright while a parry is possible, dim while it only blocks), or a
/// dome over the head for the umbrella, which opens with a small bounce.
/// </summary>
public partial class GuardArc : Node2D
{
    private const float Radius = 92;
    private const float Spread = 1.05f;
    private const int Points = 24;
    private const float DomeRadius = 118;
    private const float DomeSpread = 1.25f;
    private const float DomeWidth = 9;
    private const float DomeFill = 0.16f;
    private const float OpenSpeed = 0.28f;
    private const float Bounce = 0.22f;
    private const float ParryWidth = 11;
    private const float BlockWidth = 6;
    private static readonly Color Parry = new("fff2b0");
    private static readonly Color Block = new(0.62f, 0.77f, 1f, 0.6f);

    private static readonly Color DomeLine = new(0.86f, 0.95f, 1f, 0.9f);

    private bool _parry;
    private bool _dome;
    private float _open;

    public void Show(ParryGuard guard, bool parry, int facing, Vector2 feet)
    {
        Visible = guard.IsUp;
        Position = feet + new Vector2(0, -90);
        _open = guard.IsUp ? Mathf.Min(1, _open + OpenSpeed) : 0;
        var size = guard.IsUmbrella ? _open + (Bounce * Mathf.Sin(_open * Mathf.Pi)) : 1;
        Scale = new Vector2(facing, 1) * size;
        if (_dome != guard.IsUmbrella)
        {
            _dome = guard.IsUmbrella;
            QueueRedraw();
        }

        if (_parry != parry)
        {
            _parry = parry;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (!_dome)
        {
            DrawArc(Vector2.Zero, Radius, -Spread, Spread, Points, _parry ? Parry : Block, _parry ? ParryWidth : BlockWidth, true);
            return;
        }

        const float top = -Mathf.Pi / 2;
        var edge = Enumerable.Range(0, Points + 1).Select(i => Vector2.FromAngle(top - DomeSpread + (2 * DomeSpread * i / Points)) * DomeRadius).ToArray();
        DrawColoredPolygon(edge, new Color(Block, DomeFill));
        DrawPolyline(edge, DomeLine, DomeWidth, true);
    }
}
