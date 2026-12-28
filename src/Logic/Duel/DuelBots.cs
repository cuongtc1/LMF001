using LumiFeast.Logic.Common;

namespace LumiFeast.Logic.Duel;

/// <summary>A scripted player for the combat test: used by the unit tests and by --autoplay=data/debug/duel_*.json.</summary>
public abstract class DuelBot
{
    private const string FirstTry = "human_";

    public abstract DuelInput Decide(DuelSim sim);

    /// <param name="kind">Mashers (mash_z, mash_x, mash_dash) and players who read the signs. "through" only knows
    /// "yellow or a wave: Shift, red: away"; "dasher" also holds the guard up against blue; "reader" also lets the air out of a breath, jumps over waves and holds the guard up against
    /// blue; "no_breath", "no_jump" and "no_guard", "no_cut" miss one of them. "human_" reacts like a first try (11 to 19 ticks), without it like somebody
    /// who knows the monsters (6 to 12 ticks).</param>
    /// <param name="rhythm">Ticks between presses of the mashing bots.</param>
    public static DuelBot Create(string kind, ulong seed, int rhythm)
    {
        if (kind.StartsWith(FirstTry, StringComparison.Ordinal))
        {
            return Reacting(kind[FirstTry.Length..], seed, 11, 19);
        }

        return kind switch
        {
            "mash_z" => new MashSlashBot(rhythm),
            "mash_x" => new MashGuardBot(rhythm),
            "mash_dash" => new MashDashBot(rhythm),
            "mash_far" => new ButtonMasher(new SeededRandom(seed), 0, 0, rhythm),
            "mash_slow" => new ButtonMasher(new SeededRandom(seed), 0, 0, 30),
            "mash_cut" => new ButtonMasher(new SeededRandom(seed), 38, 15, 0),
            "mash_cut_twice" => new ButtonMasher(new SeededRandom(seed), 44, 14, 14),
            "mash_both" => new ButtonMasher(new SeededRandom(seed), 8, 0, 8),
            _ => Reacting(kind, seed, 6, 12),
        };
    }

    /// <summary>These bots need X to defend.</summary>
    public static bool NeedsGuard(string kind) => kind is "mash_x" or "parry" or "human_parry";

    private static ReactingBot Reacting(string kind, ulong seed, int fastest, int slowest)
    {
        var (answer, reads) = kind switch
        {
            "through" => (Answer.Through, Reads.Nothing),
            "dasher" => (Answer.Through, Reads.Blue),
            "reader" => (Answer.Through, Reads.All),
            "no_breath" => (Answer.Through, Reads.All & ~Reads.Breath),
            "no_jump" => (Answer.Through, Reads.All & ~Reads.Waves),
            "no_guard" => (Answer.Through, Reads.All & ~Reads.Blue),
            "no_cut" => (Answer.Through, Reads.All & ~Reads.Shots),
            "parry" => (Answer.Parry, Reads.All),
            "run_away" => (Answer.RunAway, Reads.Nothing),
            "run_early" => (Answer.RunEarly, Reads.Nothing),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
        return new ReactingBot(new SeededRandom(seed), answer, reads, fastest, slowest);
    }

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

/// <summary>Never looks at the monster: always the same buttons, a little uneven like fingers are, from any distance.</summary>
/// <param name="dashEvery">Ticks between dashes; 0 for never.</param>
/// <param name="cutAfter">Z so long after each dash; 0 for never.</param>
/// <param name="slashEvery">Ticks between other presses of Z; 0 for never.</param>
public sealed class ButtonMasher(SeededRandom random, int dashEvery, int cutAfter, int slashEvery) : DuelBot
{
    private const int Uneven = 2;

    private int _nextDash;
    private int _nextSlash;
    private int _cutAt = -1;

    public override DuelInput Decide(DuelSim sim)
    {
        var dash = dashEvery > 0 && sim.Tick >= _nextDash;
        if (dash)
        {
            _nextDash = sim.Tick + dashEvery + Shaky();
            _cutAt = cutAfter > 0 ? sim.Tick + cutAfter + Shaky() : -1;
        }

        var slash = (slashEvery > 0 && sim.Tick >= _nextSlash) || sim.Tick == _cutAt;
        if (slash)
        {
            _nextSlash = sim.Tick + slashEvery + Shaky();
        }

        return new DuelInput(Nearest(sim) is { } target ? Toward(sim, target) : 0, DashPressed: dash, SlashPressed: slash);
    }

    private int Shaky() => random.NextInt(-Uneven, Uneven + 1);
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

/// <summary>What a player has understood beyond the colors; switched on one by one, a table shows what each is worth.</summary>
[Flags]
public enum Reads
{
    Nothing = 0,

    /// <summary>Slashes a breathing monster while there is time to let the air out, and leaves when there is not.</summary>
    Breath = 1,

    /// <summary>Jumps over floor waves, toward the monster. Without it a wave gets the same answer as a yellow attack.</summary>
    Waves = 2,

    /// <summary>Holds the guard from the blue sign until the rain is over, then goes for the big slash.</summary>
    Blue = 4,

    /// <summary>Slashes a flying seed back. Without it the player dashes through, as with everything else.</summary>
    Shots = 8,
    All = Breath | Waves | Blue | Shots,
}

/// <summary>
/// A player with human reflexes: sees the sign, and the finger moves some ticks later. It shows whether a sign can be
/// answered at all and which answer pays, which a bot with perfect eyes cannot tell.
/// </summary>
public sealed class ReactingBot(SeededRandom random, Answer answer, Reads reads, int fastest, int slowest) : DuelBot
{
    private const float Reach = 90;
    private const float WallRoom = 320;
    private const float RedRoom = 260;
    private const int SlashRhythm = 8;

    /// <summary>One slash of the combo, on average, and the walk of one tick: how a player judges "is there time?".</summary>
    private const int TicksPerSlash = 20;
    private const float WalkPerTick = 7;
    private const int JumpTicks = 30;

    /// <summary>A person taps the jump key: a held jump is higher and longer, and must not be needed.</summary>
    private const int ShortestTap = 5;
    private const int LongestTap = 16;
    private const int LongestLead = 8;

    /// <summary>The blade needs so many ticks to come down and the seed to cross half of its reach; people miss that by a little.</summary>
    private const int SlashLead = 17;
    private const int SlashError = 6;
    private const int LookAhead = 28;

    private readonly Dictionary<int, int> _pending = [];
    private readonly HashSet<int> _seen = [];
    private readonly HashSet<DuelFloorWave> _answered = [];
    private int? _waveReaction;
    private int _waveLead;
    private int _blueReaction;
    private DuelShot? _shot;
    private int _shotReaction;
    private int _shotLead;
    private int _jumping;
    private int _letGoAt;
    private float _jumpTo;

    public override DuelInput Decide(DuelSim sim)
    {
        if (sim.Hitstop > 0)
        {
            return default;
        }

        if (_jumping-- > 0)
        {
            return new DuelInput(_jumpTo, JumpHeld: _jumping > _letGoAt);
        }

        foreach (var gone in _pending.Keys.Where(id => sim.Monsters.All(monster => monster.Id != id)).ToList())
        {
            _pending.Remove(gone); // left behind in another room
        }

        foreach (var monster in sim.Monsters)
        {
            Watch(monster);
            if ((Due(monster) && !CanStop(sim, monster)) || TooLateToStop(sim, monster))
            {
                return Defend(sim, Toward(sim, monster), monster.Move!.Red);
            }
        }

        if (HoldsGuard(sim))
        {
            return new DuelInput(GuardPressed: !sim.Hero.Guard.IsUp, GuardHeld: true);
        }

        if ((AnswerWaves(sim) ?? AnswerShots(sim)) is { } input)
        {
            return input;
        }

        var target = sim.Monsters.FirstOrDefault(monster => monster.State == DuelMonsterState.Broken) ?? Nearest(sim);
        if (target is null)
        {
            return default;
        }

        if (sim.Monsters.FirstOrDefault(monster => IsRedThreat(sim, monster)) is { } threat)
        {
            return new DuelInput(-Toward(sim, threat)); // a dash that was not ready is no reason to stay
        }

        var turn = sim.Hero.Facing == Toward(sim, target) ? 0 : Toward(sim, target);
        if (_pending.Keys.Any(id => !sim.Monsters.Any(monster => monster.Id == id && CanStop(sim, monster))) || sim.Hero.Guard.IsUp)
        {
            return new DuelInput(sim.Hero.Guard.IsUp ? 0 : turn);
        }

        return Gap(sim, target) > Reach
            ? new DuelInput(Toward(sim, target))
            : new DuelInput(turn, SlashPressed: sim.Tick % SlashRhythm == 0);
    }

    /// <summary>The shield sign goes on until the last drop: there is nothing to time, only to see.</summary>
    private bool HoldsGuard(DuelSim sim)
    {
        if (!reads.HasFlag(Reads.Blue) || !sim.Monsters.Any(monster => monster is { IsAttacking: true, Move.Rain: not null }))
        {
            _blueReaction = random.NextInt(fastest, slowest + 1);
            return false;
        }

        return _blueReaction-- <= 0;
    }

    /// <summary>Nobody walks back into a red cloud.</summary>
    private bool IsRedThreat(DuelSim sim, DuelMonster monster) =>
        monster.Move is { Red: true } && monster.IsAttacking && Gap(sim, monster) < RedRoom && !CanStop(sim, monster);

    private bool ReadsBreath(DuelMonster monster) =>
        reads.HasFlag(Reads.Breath) && monster is { State: DuelMonsterState.Windup, Move.Breath: not null };

    private bool CanStop(DuelSim sim, DuelMonster monster) => ReadsBreath(monster)
        && monster.TicksLeft >= (MathF.Max(0, Gap(sim, monster) - Reach) / WalkPerTick) + ((monster.Move!.Breath!.Slashes - monster.AirLost) * TicksPerSlash);

    private bool TooLateToStop(DuelSim sim, DuelMonster monster) => ReadsBreath(monster)
        && !_pending.ContainsKey(monster.Id) && Gap(sim, monster) < RedRoom && sim.Hero.CanDash && !CanStop(sim, monster);

    private void Watch(DuelMonster monster)
    {
        // red shows from the first tick of the windup, the yellow flash only shortly before the contact
        var sign = monster.IsAttacking && (monster.Move!.Red || monster.Move.Flashes) && (answer == Answer.RunEarly || monster.Move.Red || monster.InCue);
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

    /// <summary>First the reaction to the monster coming down, then the timing by eye: nobody hits the same tick twice.</summary>
    private DuelInput? AnswerWaves(DuelSim sim)
    {
        var falling = sim.Monsters.FirstOrDefault(monster => monster is { State: DuelMonsterState.Windup, Move.Stomp: { } stomp } && monster.TicksLeft <= stomp.FlightTicks / 2);
        var next = sim.FloorWaves.Where(wave => !_answered.Contains(wave) && wave.ContactIn(sim.Hero) is not null).MinBy(wave => wave.ContactIn(sim.Hero));
        if (falling is null && next is null)
        {
            _waveReaction = null;
            return null;
        }

        if (_waveReaction is null)
        {
            _waveReaction = random.NextInt(fastest, slowest + 1);
            _waveLead = random.NextInt(1, LongestLead + 1);
        }

        _waveReaction--;
        var contact = next?.ContactIn(sim.Hero) ?? falling!.TicksLeft + (int)(MathF.Max(0, Gap(sim, falling)) / (falling.Move!.Stomp!.Speed / 60));
        if (_waveReaction > 0 || contact > _waveLead || !sim.Hero.OnFloor)
        {
            return default(DuelInput);
        }

        var from = next is not null ? -next.Direction : Toward(sim, falling!);
        if (reads.HasFlag(Reads.Waves))
        {
            _answered.UnionWith(sim.FloorWaves);
            _jumping = JumpTicks;
            _letGoAt = JumpTicks - random.NextInt(ShortestTap, LongestTap + 1);
            _jumpTo = from;
            return new DuelInput(from, JumpPressed: true, JumpHeld: true);
        }

        if (next is not null)
        {
            _answered.Add(next);
        }

        return Defend(sim, from, false);
    }

    /// <summary>The seed is seen from far away, so it is only a question of timing; nobody hits the same tick twice.</summary>
    private DuelInput? AnswerShots(DuelSim sim)
    {
        var next = sim.Shots.Where(shot => shot.ContactIn(sim.Hero) is not null).MinBy(shot => shot.ContactIn(sim.Hero));
        if (next is null)
        {
            return null;
        }

        if (next != _shot)
        {
            _shot = next;
            _shotReaction = random.NextInt(fastest, slowest + 1);
            _shotLead = reads.HasFlag(Reads.Shots) ? SlashLead + random.NextInt(-SlashError, SlashError + 1) : random.NextInt(1, LongestLead + 1);
        }

        var contact = next.ContactIn(sim.Hero)!.Value;
        if (_shotReaction-- > 0 || contact > _shotLead + LookAhead)
        {
            return null;
        }

        if (contact > _shotLead)
        {
            return new DuelInput(sim.Hero.Facing == -next.Direction ? 0 : -next.Direction); // stands and waits for it
        }

        _shotReaction = int.MaxValue; // answered
        return reads.HasFlag(Reads.Shots)
            ? new DuelInput(sim.Hero.Facing == -next.Direction ? 0 : -next.Direction, SlashPressed: true)
            : Defend(sim, -next.Direction, false);
    }

    private DuelInput Defend(DuelSim sim, float toward, bool red)
    {
        if (answer == Answer.Parry && !red)
        {
            return new DuelInput(sim.Hero.Facing == toward ? 0 : toward, GuardPressed: true);
        }

        var room = toward < 0 ? sim.Space.Width - sim.Hero.X : sim.Hero.X;
        var away = (red || answer is Answer.RunAway or Answer.RunEarly) && room > WallRoom;
        return new DuelInput(away ? -toward : toward, DashPressed: true);
    }
}
