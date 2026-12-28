using System;
using System.Linq;
using Godot;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>
/// Follows Lumi through the rooms. The edges it may show move like the camera itself, so a gate that shuts or a new room
/// makes it glide and never jump.
/// </summary>
public sealed class RunCamera(Camera2D camera, float groundY)
{
    private const float Rise = 270;
    private const float HalfWidth = 800;
    private const float Follow = 0.11f;
    private const float FollowUp = 0.06f;
    private const float FightShare = 0.35f;

    /// <summary>Out of a fight the camera looks a little ahead.</summary>
    private const float Ahead = 130;
    private const float AheadPerTick = 0.03f;

    /// <summary>Monsters never pull the picture over so far that Lumi comes near its edge.</summary>
    private const float MostPull = 300;

    /// <summary>When something is after her, only what lies ahead counts.</summary>
    private const float AheadInChase = 260;

    /// <summary>Higher than this the camera climbs with her.</summary>
    private const float ClimbFrom = 200;
    private const float ClimbShare = 0.6f;

    private Vector2 _at;
    private float _ahead;

    public Vector2 Center => _at;

    /// <param name="left">The picture ends here; a side that leads on lies further out.</param>
    /// <param name="chased">She runs from something.</param>
    public void Step(DuelSim sim, float left, float right, bool chased = false)
    {
        var target = Target(sim, left, right, chased);
        _at = new Vector2(Mathf.Lerp(_at.X, target.X, Follow), Mathf.Lerp(_at.Y, target.Y, FollowUp));
        camera.Position = _at;
    }

    public void JumpTo(DuelSim sim, float left, float right)
    {
        _at = Target(sim, left, right, chased: false);
        camera.Position = _at;
    }

    /// <summary>The same place on screen, measured from the corner of another room.</summary>
    public void Shift(Vector2 by) => _at += by;

    private Vector2 Target(DuelSim sim, float left, float right, bool chased)
    {
        var hero = sim.Hero;
        var alive = sim.Monsters.Where(monster => !chased && monster is { IsAlive: true, State: not DuelMonsterState.Rest }).Select(monster => monster.X).ToList();
        _ahead = Mathf.Lerp(_ahead, alive.Count > 0 ? 0 : hero.Facing * (chased ? AheadInChase : Ahead), AheadPerTick);
        var x = alive.Count > 0 ? hero.X + Math.Clamp((alive.Average() - hero.X) * FightShare, -MostPull, MostPull) : hero.X + _ahead;
        var y = groundY - Rise + (MathF.Min(0, hero.Y + ClimbFrom) * ClimbShare);
        return new Vector2(Math.Clamp(x, left + HalfWidth, MathF.Max(left + HalfWidth, right - HalfWidth)), y);
    }
}
