using LumiFeast.Logic.Common;

namespace LumiFeast.Logic.Duel;

/// <summary>A scripted player for the combat test: used by the unit tests and by --autoplay=data/debug/duel_*.json.</summary>
public abstract class DuelBot
{
    public abstract DuelInput Decide(DuelSim sim);

    /// <param name="kind">mash_z, mash_x, dodge, parry (perfect eyes) or human_parry, human_dodge, flee (they react late, like a person).</param>
    /// <param name="error">Timing mistakes of up to this many ticks early or late, like a human hand.</param>
    /// <param name="rhythm">Ticks between presses of the mashing bots.</param>
    public static DuelBot Create(string kind, ulong seed, int error, int rhythm) => kind switch
    {
        "mash_z" => new MashSlashBot(rhythm),
        "mash_x" => new MashGuardBot(rhythm),
        "dodge" => new ReadingBot(new SeededRandom(seed), error, false),
        "parry" => new ReadingBot(new SeededRandom(seed), error, true),
        "human_parry" => new ReactingBot(new SeededRandom(seed), ReactingStyle.Parry),
        "human_dodge" => new ReactingBot(new SeededRandom(seed), ReactingStyle.DashThrough),
        "flee" => new ReactingBot(new SeededRandom(seed), ReactingStyle.DashAway),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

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

/// <summary>
/// Watches the monsters: answers each attack with a dash (or a parry when it can be parried), slashes in the openings.
/// It reads the same things a player sees, the windup and the cue, and errs by a few ticks.
/// </summary>
public sealed class ReadingBot(SeededRandom random, int error, bool parries) : DuelBot
{
    private const float Reach = 90;
    private const float Threat = 330;
    private const int DashLead = 4;
    private const int ParryLead = 5;
    private const int SafeSlashTicks = 26;
    private const int SlashRhythm = 6;

    private readonly Dictionary<int, (int Attack, int Lead)> _plans = [];
    private readonly HashSet<(int, int)> _answered = [];
    private readonly Dictionary<int, int> _attackOf = [];

    public override DuelInput Decide(DuelSim sim)
    {
        var target = sim.Monsters.FirstOrDefault(monster => monster.State == DuelMonsterState.Broken) ?? Nearest(sim);
        if (target is null)
        {
            return default;
        }

        foreach (var monster in sim.Monsters.Where(monster => monster is { IsAlive: true, State: DuelMonsterState.Windup or DuelMonsterState.Attack }))
        {
            if (monster is { State: DuelMonsterState.Windup, StateTicks: 0 } || !_plans.ContainsKey(monster.Id))
            {
                _attackOf[monster.Id] = _attackOf.GetValueOrDefault(monster.Id) + 1;
                _plans[monster.Id] = (_attackOf[monster.Id], error == 0 ? 0 : random.NextInt(-error, error + 1));
            }

            var parry = parries && !monster.Move!.Red;
            var lead = (parry ? ParryLead : DashLead) + _plans[monster.Id].Lead;
            if (TicksToContact(sim, monster) is not { } ticks || ticks > lead || !_answered.Add((monster.Id, _plans[monster.Id].Attack)))
            {
                continue;
            }

            return parry
                ? new DuelInput(0, GuardPressed: true)
                : new DuelInput(monster.Move!.RushSpeed > 0 ? Toward(sim, monster) : 0, DashPressed: true);
        }

        var threatened = sim.Monsters.Any(monster => monster.IsAlive && monster.State is DuelMonsterState.Windup or DuelMonsterState.Attack
            && (TicksToContact(sim, monster) ?? 999) < SafeSlashTicks);
        var gap = Gap(sim, target);
        if (threatened || sim.Hero.Guard.IsUp)
        {
            // a parry needs the hero to look at the attacker, and an ended slash
            return new DuelInput(sim.Hero.Attack is null && !sim.Hero.Guard.IsUp && FacesAway(sim) is { } turn ? turn : 0);
        }

        if (gap > Reach)
        {
            return new DuelInput(Toward(sim, target));
        }

        return new DuelInput(sim.Hero.Facing == Toward(sim, target) ? 0 : Toward(sim, target), SlashPressed: sim.Tick % SlashRhythm == 0);
    }

    private static float? FacesAway(DuelSim sim)
    {
        var attacker = sim.Monsters.FirstOrDefault(monster => monster.State is DuelMonsterState.Windup or DuelMonsterState.Attack);
        return attacker is not null && sim.Hero.Facing != Toward(sim, attacker) ? Toward(sim, attacker) : null;
    }

    /// <summary>How soon the attack reaches the hero if nobody moves; null when it will not.</summary>
    private static int? TicksToContact(DuelSim sim, DuelMonster monster)
    {
        var move = monster.Move!;
        var windup = monster.State == DuelMonsterState.Windup ? monster.TicksLeft : 0;
        var front = move.Hitbox.X + move.Hitbox.Width;
        var space = MathF.Max(0, MathF.Abs(monster.X - sim.Hero.X) - front - (sim.Def.Hero.Body.Width / 2));
        if (move.RushSpeed <= 0)
        {
            return space <= 0 ? windup : null;
        }

        var travel = (int)MathF.Ceiling(space / (move.RushSpeed / 60));
        return space < Threat || travel <= move.ActiveTicks ? windup + travel : null;
    }
}

public enum ReactingStyle
{
    /// <summary>X on the cue; dashes only from red attacks.</summary>
    Parry,

    /// <summary>Dashes through the monster on the cue.</summary>
    DashThrough,

    /// <summary>Dashes away as soon as any windup starts (how the producer beat the first version).</summary>
    DashAway,
}

/// <summary>
/// A player with normal reflexes: sees the sign, and the finger moves 11 to 19 ticks later (about 0.18 to 0.32 s).
/// It shows whether a sign comes early enough to be answered at all, which the perfect bots cannot tell.
/// </summary>
public sealed class ReactingBot(SeededRandom random, ReactingStyle style) : DuelBot
{
    private const int FastestReaction = 11;
    private const int SlowestReaction = 19;
    private const float Reach = 90;
    private const float WallRoom = 320;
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
            var sign = monster.State == DuelMonsterState.Windup && (style == ReactingStyle.DashAway || monster.InCue);
            if (!sign && monster.State != DuelMonsterState.Attack)
            {
                _seen.Remove(monster.Id);
            }
            else if (sign && _seen.Add(monster.Id))
            {
                _pending[monster.Id] = random.NextInt(FastestReaction, SlowestReaction + 1);
            }

            if (_pending.TryGetValue(monster.Id, out var left))
            {
                _pending[monster.Id] = left - 1;
                if (left <= 0)
                {
                    _pending.Remove(monster.Id);
                    return monster.IsAlive ? Answer(sim, monster) : default;
                }
            }
        }

        var target = sim.Monsters.FirstOrDefault(monster => monster.State == DuelMonsterState.Broken) ?? Nearest(sim);
        if (target is null)
        {
            return default;
        }

        if (_pending.Count > 0 || sim.Hero.Guard.IsUp)
        {
            return new DuelInput(sim.Hero.Guard.IsUp || sim.Hero.Facing == Toward(sim, target) ? 0 : Toward(sim, target));
        }

        return Gap(sim, target) > Reach
            ? new DuelInput(Toward(sim, target))
            : new DuelInput(sim.Hero.Facing == Toward(sim, target) ? 0 : Toward(sim, target), SlashPressed: sim.Tick % SlashRhythm == 0);
    }

    private DuelInput Answer(DuelSim sim, DuelMonster monster)
    {
        var red = monster.Move?.Red ?? false;
        if (style == ReactingStyle.Parry && !red)
        {
            return new DuelInput(sim.Hero.Facing == Toward(sim, monster) ? 0 : Toward(sim, monster), GuardPressed: true);
        }

        var away = -Toward(sim, monster);
        var room = away > 0 ? sim.Def.Arena.Width - sim.Hero.X : sim.Hero.X;
        return new DuelInput(style == ReactingStyle.DashAway && room > WallRoom ? away : -away, DashPressed: true);
    }
}
