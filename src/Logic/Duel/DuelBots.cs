using LumiFeast.Logic.Common;

namespace LumiFeast.Logic.Duel;

/// <summary>A scripted player for the combat test: used by the unit tests and by --autoplay=data/debug/duel_*.json.</summary>
public abstract class DuelBot
{
    public abstract DuelInput Decide(DuelSim sim);

    /// <param name="kind">Mashers (mash_z, mash_x, mash_dash) and players who read the signs. "human_" reacts like a
    /// first try (11 to 19 ticks), without it like somebody who knows the monsters (6 to 12 ticks).</param>
    /// <param name="rhythm">Ticks between presses of the mashing bots.</param>
    public static DuelBot Create(string kind, ulong seed, int rhythm) => kind switch
    {
        "mash_z" => new MashSlashBot(rhythm),
        "mash_x" => new MashGuardBot(rhythm),
        "mash_dash" => new MashDashBot(rhythm),
        "through" => Practiced(seed, Answer.Through),
        "parry" => Practiced(seed, Answer.Parry),
        "run_away" => Practiced(seed, Answer.RunAway),
        "run_early" => Practiced(seed, Answer.RunEarly),
        "human_through" => Human(seed, Answer.Through),
        "human_parry" => Human(seed, Answer.Parry),
        "human_run_away" => Human(seed, Answer.RunAway),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>These bots need X to defend.</summary>
    public static bool NeedsGuard(string kind) => kind is "mash_x" or "parry" or "human_parry";

    private static ReactingBot Practiced(ulong seed, Answer answer) => new(new SeededRandom(seed), answer, 6, 12);

    private static ReactingBot Human(ulong seed, Answer answer) => new(new SeededRandom(seed), answer, 11, 19);

    protected static DuelMonster? Nearest(DuelSim sim) =>
        sim.Monsters.Where(monster => monster.IsAlive).MinBy(monster => MathF.Abs(monster.X - sim.Hero.X));

    /// <summary>Space between the two bodies.</summary>
    protected static float Gap(DuelSim sim, DuelMonster monster) =>
        MathF.Abs(monster.X - sim.Hero.X) - monster.HalfWidth - (sim.Def.Hero.Body.Width / 2);

    protected static float Toward(DuelSim sim, DuelMonster monster) => monster.X < sim.Hero.X ? -1 : 1;
}

/// <summary>Walks to the nearest monster and presses Z without looking.</summary>
public sealed class MashSlashBot(int rhythm) : DuelBot
{
    private const float Reach = 110;

    public override DuelInput Decide(DuelSim sim)
    {
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        return new DuelInput(Toward(sim, target), SlashPressed: Gap(sim, target) < Reach && sim.Tick % rhythm == 0);
    }
}

/// <summary>Presses X all the time and slashes only a broken monster. It must not win, or parrying needs no skill.</summary>
public sealed class MashGuardBot(int rhythm) : DuelBot
{
    private const float Reach = 110;
    private const int SlashRhythm = 6;

    public override DuelInput Decide(DuelSim sim)
    {
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        var broken = sim.Monsters.FirstOrDefault(monster => monster.State == DuelMonsterState.Broken);
        if (broken is not null)
        {
            return new DuelInput(Toward(sim, broken), SlashPressed: Gap(sim, broken) < Reach && sim.Tick % SlashRhythm == 0);
        }

        return new DuelInput(Toward(sim, target), GuardPressed: sim.Tick % rhythm == 0);
    }
}

/// <summary>Dashes at the monster all the time and slashes in between. It must not win by luck.</summary>
public sealed class MashDashBot(int rhythm) : DuelBot
{
    private const float Reach = 110;

    public override DuelInput Decide(DuelSim sim)
    {
        if (Nearest(sim) is not { } target)
        {
            return default;
        }

        return new DuelInput(Toward(sim, target), DashPressed: sim.Tick % rhythm == 0, SlashPressed: sim.Tick % rhythm == rhythm / 2 && Gap(sim, target) < Reach);
    }
}

/// <summary>Plays like another bot, but now and then the finger does not make it to Shift.</summary>
/// <param name="miss">Share of the dashes that never come.</param>
public sealed class ForgetfulBot(DuelBot player, double miss, SeededRandom random) : DuelBot
{
    public override DuelInput Decide(DuelSim sim)
    {
        var input = player.Decide(sim);
        return input.DashPressed && random.NextDouble() < miss ? input with { DashPressed = false } : input;
    }
}

/// <summary>What a player does when a yellow attack is announced. From a red one everybody gets away.</summary>
public enum Answer
{
    Parry,

    /// <summary>Dashes through the monster on the flash.</summary>
    Through,

    /// <summary>Dashes away on the flash.</summary>
    RunAway,

    /// <summary>Dashes away as soon as a windup starts ("a chase game", play test 2).</summary>
    RunEarly,
}

/// <summary>
/// A player with human reflexes: sees the sign, and the finger moves some ticks later. It shows whether a sign can be
/// answered at all and which answer pays, which a bot with perfect eyes cannot tell.
/// </summary>
public sealed class ReactingBot(SeededRandom random, Answer answer, int fastest, int slowest) : DuelBot
{
    private const float Reach = 90;
    private const float WallRoom = 320;
    private const float RedRoom = 260;
    private const int SlashRhythm = 8;

    private readonly Dictionary<int, int> _pending = [];
    private readonly HashSet<int> _seen = [];

    public override DuelInput Decide(DuelSim sim)
    {
        if (sim.Hitstop > 0)
        {
            return default;
        }

        foreach (var monster in sim.Monsters)
        {
            Watch(monster);
            if (Due(monster))
            {
                return React(sim, monster);
            }
        }

        var target = sim.Monsters.FirstOrDefault(monster => monster.State == DuelMonsterState.Broken) ?? Nearest(sim);
        if (target is null || sim.Monsters.Any(monster => IsRedThreat(sim, monster)))
        {
            return default;
        }

        var turn = sim.Hero.Facing == Toward(sim, target) ? 0 : Toward(sim, target);
        if (_pending.Count > 0 || sim.Hero.Guard.IsUp)
        {
            return new DuelInput(sim.Hero.Guard.IsUp ? 0 : turn);
        }

        return Gap(sim, target) > Reach
            ? new DuelInput(Toward(sim, target))
            : new DuelInput(turn, SlashPressed: sim.Tick % SlashRhythm == 0);
    }

    /// <summary>Nobody walks back into a red cloud.</summary>
    private static bool IsRedThreat(DuelSim sim, DuelMonster monster) => monster.Move is { Red: true } && monster.IsAttacking && Gap(sim, monster) < RedRoom;

    private void Watch(DuelMonster monster)
    {
        // red shows from the first tick of the windup, the yellow flash only shortly before the contact
        var sign = monster.IsAttacking && (answer == Answer.RunEarly || monster.Move!.Red || monster.InCue);
        if (!sign && monster.State != DuelMonsterState.Attack)
        {
            _seen.Remove(monster.Id);
        }
        else if (sign && _seen.Add(monster.Id))
        {
            _pending[monster.Id] = random.NextInt(fastest, slowest + 1);
        }
    }

    private bool Due(DuelMonster monster)
    {
        if (!_pending.TryGetValue(monster.Id, out var left))
        {
            return false;
        }

        _pending[monster.Id] = left - 1;
        if (left > 0)
        {
            return false;
        }

        _pending.Remove(monster.Id);
        return monster.IsAttacking;
    }

    private DuelInput React(DuelSim sim, DuelMonster monster)
    {
        var red = monster.Move!.Red;
        var toward = Toward(sim, monster);
        if (answer == Answer.Parry && !red)
        {
            return new DuelInput(sim.Hero.Facing == toward ? 0 : toward, GuardPressed: true);
        }

        var room = toward < 0 ? sim.Def.Arena.Width - sim.Hero.X : sim.Hero.X;
        var away = (red || answer is Answer.RunAway or Answer.RunEarly) && room > WallRoom;
        return new DuelInput(away ? -toward : toward, DashPressed: true);
    }
}
