using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>The purple fire is out: the monster lands on its feet, hops for joy and trots away.</summary>
public partial class Critter : Node2D
{
    private const int Life = 95;
    private const int HopTicks = 17;
    private const float HopHeight = 46;
    private const float Pace = 2.6f;
    private const int StayTicks = 34;
    private const int FadeTicks = 18;
    private const float Grow = 0.14f;

    private readonly StandingSprite _sprite = new();
    private readonly DuelMonsterViewDef _view;
    private readonly int _way;
    private int _tick;

    /// <param name="way">-1 or 1: off to this side.</param>
    public Critter(DuelMonsterViewDef view, int way)
    {
        (_view, _way) = (view, way);
        ZIndex = GameConstants.PlayerZIndex - 2;
        AddChild(_sprite);
    }

    public override void _PhysicsProcess(double delta)
    {
        _tick++;
        var hop = Mathf.Abs(Mathf.Sin(_tick * Mathf.Pi / HopTicks));
        _sprite.Show(_view, _view.Healed, _way);
        _sprite.Position += new Vector2(0, -HopHeight * hop);
        Position += new Vector2(_tick > StayTicks ? _way * Pace : 0, 0);
        Scale = Vector2.One * Mathf.Min(1, _tick * Grow);
        Modulate = new Color(1, 1, 1, Mathf.Min(1, (Life - _tick) / (float)FadeTicks));
        if (_tick >= Life)
        {
            QueueFree();
        }
    }
}
