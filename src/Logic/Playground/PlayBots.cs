using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Logic.Playground;

/// <summary>Players without hands. They measure the rules, they do not say whether it is fun.</summary>
public abstract class PlayBot
{
    public abstract DuelInput Decide(PlaySim sim);

    /// <summary>For scripts: "stand", "chase", "plunge", "dash", "romp" or "climb".</summary>
    public static PlayBot Create(string name) => name switch
    {
        "stand" => new StandBot(),
        "chase" => new ChaseBot(),
        "plunge" => new PlungeBot(),
        "dash" => new DashBot(),
        "romp" => new RompBot(),
        "climb" => new ClimbBot(),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    /// <summary>The nearest monster on her own level or above; those far below or above do not count.</summary>
    protected static PlayMonster? Nearest(PlaySim sim) => sim.Monsters
        .Where(monster => monster.CanBeHit)
        .MinBy(monster => MathF.Abs(monster.X - sim.Hero.X) + (2 * MathF.Abs(monster.Y - sim.Hero.Y)));

    protected static bool Every(PlaySim sim, int ticks) => sim.Tick % ticks == 0;

    /// <summary>Lets go of Down before she lands, so she does not drop through the ledge.</summary>
    protected static DuelInput Drop(PlaySim sim, float move) => new(MoveX: move, SlashPressed: !sim.Hero.IsPlunging, DownHeld: true);
}

/// <summary>Never moves her feet: turns to whoever is near and presses Z. This must be a bad idea.</summary>
public sealed class StandBot : PlayBot
{
    public override DuelInput Decide(PlaySim sim)
    {
        var target = Nearest(sim);
        var turn = target is not null && Math.Sign(target.X - sim.Hero.X) is var side && side != sim.Hero.Facing && Every(sim, 6) ? side : 0;
        return new DuelInput(MoveX: turn, SlashPressed: Every(sim, 6));
    }
}

/// <summary>Walks to the nearest one and presses Z, never leaves the floor.</summary>
public sealed class ChaseBot : PlayBot
{
    public override DuelInput Decide(PlaySim sim)
    {
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        var gap = target.X - sim.Hero.X;
        return MathF.Abs(gap) > 150 ? new DuelInput(MoveX: Math.Sign(gap)) : new DuelInput(MoveX: Math.Sign(gap), SlashPressed: Every(sim, 6));
    }
}

/// <summary>Only ever Down + Z.</summary>
public sealed class PlungeBot : PlayBot
{
    public override DuelInput Decide(PlaySim sim)
    {
        var hero = sim.Hero;
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        var move = MathF.Abs(target.X - hero.X) < 25 ? 0 : Math.Sign(target.X - hero.X);
        return hero.OnFloor ? new DuelInput(MoveX: move, JumpPressed: true, JumpHeld: true)
            : hero.VelocityY > 0 ? Drop(sim, move)
            : new DuelInput(MoveX: move, JumpHeld: true);
    }
}

/// <summary>Only ever dash + Z.</summary>
public sealed class DashBot : PlayBot
{
    public override DuelInput Decide(PlaySim sim)
    {
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        var gap = target.X - sim.Hero.X;
        return new DuelInput(MoveX: Math.Sign(gap), DashPressed: MathF.Abs(gap) < 480 && !sim.Hero.IsDashing && sim.Hero.Attack is null, SlashPressed: sim.Hero.IsDashing && sim.Hero.DashTick > 6);
    }
}

/// <summary>
/// Uses everything: dashes into a line, throws up, follows into the air, comes down on heads, and gets out of the way of
/// a yellow flash. Reacts like a person, a quarter of a second late.
/// </summary>
public sealed class RompBot : PlayBot
{
    private const int Reaction = 13;

    private int _threat;

    public override DuelInput Decide(PlaySim sim)
    {
        var hero = sim.Hero;
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        var gap = target.X - hero.X;
        var side = gap == 0 ? hero.Facing : Math.Sign(gap);
        _threat = sim.Monsters.Any(monster => monster.InCue && MathF.Abs(monster.X - hero.X) < monster.Def.Move.Reach && MathF.Abs(monster.Y - hero.Y) < 120 && monster.Def.Move.Seed is null) ? _threat + 1 : 0;
        if (_threat >= Reaction && hero.Attack is not { } && hero.OnFloor)
        {
            return new DuelInput(MoveX: side, JumpPressed: true, JumpHeld: true); // up and over it, then down on its head
        }

        if (!hero.OnFloor)
        {
            var level = MathF.Abs(target.Y - hero.Y) < 170 && MathF.Abs(gap) < 190;
            if (hero.IsPlunging)
            {
                return new DuelInput(MoveX: MathF.Abs(gap) < 25 ? 0 : side, DownHeld: true);
            }

            if (level && target.State == PlayMonsterState.Thrown)
            {
                return new DuelInput(MoveX: side, SlashPressed: Every(sim, 6), JumpHeld: true);
            }

            // one bounce to get out of trouble, then back to the sword: heads alone take too long
            return hero.VelocityY > 0 && hero.Attack is null && hero.AirRow < 1 && target.Y > hero.Y + 60 ? Drop(sim, side) : new DuelInput(MoveX: side, JumpHeld: true, SlashPressed: level && Every(sim, 6));
        }

        if (target.State == PlayMonsterState.Thrown && target.Y < hero.Y - 90 && MathF.Abs(gap) < 260)
        {
            return new DuelInput(MoveX: side, JumpPressed: true, JumpHeld: true);
        }

        // a second one behind the first: the dash cut sends one into the other
        var line = sim.Monsters.Count(monster => monster.CanBeHit && MathF.Abs(monster.Y - hero.Y) < 60 && Math.Sign(monster.X - hero.X) == side) > 1;
        if (hero.IsDashing)
        {
            return new DuelInput(MoveX: side, SlashPressed: hero.DashTick > 5);
        }

        if (line && MathF.Abs(gap) is > 120 and < 480 && hero.Attack is null)
        {
            return new DuelInput(MoveX: side, DashPressed: true);
        }

        return MathF.Abs(gap) > 150 ? new DuelInput(MoveX: side) : new DuelInput(MoveX: side, SlashPressed: Every(sim, 6));
    }
}

/// <summary>Wants to ring the bell: jumps from ledge to ledge and bounces over lanterns where a jump is too short.</summary>
public sealed class ClimbBot : PlayBot
{
    private const float JumpHeight = 235;
    private const float BounceHeight = 360;
    private const float TakeOff = 230;

    private (float X, float Y, bool Lantern) _goal;
    private int _row;
    private bool _rung;

    public override DuelInput Decide(PlaySim sim)
    {
        var hero = sim.Hero;
        _rung |= sim.Events.Any(item => item is { Kind: PlayEventKind.Bounce, Name: BounceNames.Bell });
        if (_rung)
        {
            // through the ledge under the bell, then all the way down
            var middle = sim.Place.Ledges.MinBy(ledge => ledge.Y)!;
            _rung = hero.Y <= middle.Y + 600;
            var side = MathF.Abs(middle.X - hero.X) < 40 ? 0 : Math.Sign(middle.X - hero.X);
            return hero.OnFloor && side == 0 ? new DuelInput(DownHeld: Every(sim, 2)) : hero.Y > middle.Y + 60 ? Drop(sim, 0) : new DuelInput(MoveX: side);
        }

        if (hero.OnFloor)
        {
            _row = 0;
            _goal = Next(sim, JumpHeight);
            var gap = _goal.X - hero.X;
            return new DuelInput(MoveX: Math.Sign(gap), JumpPressed: MathF.Abs(gap) < TakeOff, JumpHeld: true);
        }

        if (hero.AirRow > _row)
        {
            _row = hero.AirRow;
            _goal = Next(sim, BounceHeight);
        }

        var way = MathF.Abs(_goal.X - hero.X) < 20 ? 0 : Math.Sign(_goal.X - hero.X);
        return _goal.Lantern && hero.VelocityY > -100 && hero.Y < _goal.Y - 10 && MathF.Abs(_goal.X - hero.X) < 120 ? Drop(sim, way) : new DuelInput(MoveX: way, JumpHeld: true);
    }

    /// <summary>The highest thing she can get onto from here, if it is not too far to the side.</summary>
    private static (float X, float Y, bool Lantern) Next(PlaySim sim, float height)
    {
        var hero = sim.Hero;
        return sim.Place.Lanterns.Append(sim.Place.Bell!).Select(lantern => (lantern.X, Y: lantern.Y - lantern.Radius, Lantern: true))
            .Concat(sim.Place.Ledges.Select(ledge => (X: Math.Clamp(hero.X, ledge.X - (ledge.Width / 2) + 60, ledge.X + (ledge.Width / 2) - 60), ledge.Y, Lantern: false)))
            .Where(step => step.Y < hero.Y - 40 && step.Y >= hero.Y - height)
            .OrderBy(step => MathF.Abs(step.X - hero.X) - (hero.Y - step.Y))
            .FirstOrDefault();
    }
}
