using Godot;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>Climbs with her, runs ahead of her when she falls, and looks a little to the side she faces.</summary>
public sealed class PlayCamera(Camera2D camera)
{
    private const float HalfWidth = 960;
    private const float FloorRise = 270;
    private const float HeroRise = 110;
    private const float FallLook = 0.16f;
    private const float Ahead = 120;
    private const float AheadPerTick = 0.03f;
    private const float Follow = 0.12f;
    private const float FollowUp = 0.1f;
    private const float FollowDown = 0.2f;

    private Vector2 _at;
    private float _ahead;

    public Vector2 Center => _at;

    public void Step(PlaySim sim)
    {
        var target = Target(sim);
        _at = new Vector2(Mathf.Lerp(_at.X, target.X, Follow), Mathf.Lerp(_at.Y, target.Y, target.Y > _at.Y ? FollowDown : FollowUp));
        camera.Position = _at;
    }

    public void JumpTo(PlaySim sim)
    {
        _at = Target(sim);
        camera.Position = _at;
    }

    private Vector2 Target(PlaySim sim)
    {
        var hero = sim.Hero;
        _ahead = Mathf.Lerp(_ahead, hero.Facing * Ahead, AheadPerTick);
        var fall = hero.OnFloor ? 0 : Mathf.Max(0, hero.VelocityY) * FallLook;
        return new Vector2(
            Mathf.Clamp(hero.X + _ahead, HalfWidth, sim.Place.Width - HalfWidth),
            Mathf.Clamp(hero.Y - HeroRise + fall, -sim.Place.Height + FloorRise, -FloorRise));
    }
}
