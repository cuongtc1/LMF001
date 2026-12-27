using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Logic.Playground;

/// <summary>
/// The playground without a screen, 60 steps a second. The game draws it, and bots play it in the tests: they answer
/// whether standing still is a bad idea.
/// </summary>
public sealed class PlaySim
{
    private const float NoticeUp = 700;
    private const float NoticeReach = 1100;
    private const int SeedTargets = 700;

    private readonly PlayDef _def;
    private readonly SeededRandom _random;
    private readonly List<PlayMonster> _monsters = [];
    private readonly List<PlaySeed> _seeds = [];
    private readonly List<PlayEvent> _events = [];
    private readonly List<Group> _groups;
    private readonly bool _returns;
    private DuelInput _kept;
    private int _nextId;
    private int _nextThrow;
    private int _sinceAttack;
    private int _sinceHit;

    /// <param name="returns">False: a healed group does not come back (for measuring).</param>
    public PlaySim(PlayDef def, PlaceDef place, AttackSetDef attacks, ulong seed, bool returns = true)
    {
        _def = def;
        Place = place;
        _random = new SeededRandom(seed);
        _returns = returns;
        Space.Enter(place.Width, place.Ledges);
        Hero = new PlayHero(def.Hero, Space, attacks, _events, place.StartX);
        _groups = [.. place.Groups.Select(group => new Group(group))];
        _groups.ForEach(Fill);
        _events.Clear();
    }

    public PlayDef Def => _def;

    public PlaceDef Place { get; }

    public DuelSpace Space { get; } = new();

    public PlayHero Hero { get; }

    public IReadOnlyList<PlayMonster> Monsters => _monsters;

    public IReadOnlyList<PlaySeed> Seeds => _seeds;

    /// <summary>What happened in the last step.</summary>
    public IReadOnlyList<PlayEvent> Events => _events;

    /// <summary>Everybody holds still after a hit; presses are remembered.</summary>
    public int Hitstop { get; private set; }

    public int Tick { get; private set; }

    /// <summary>Hits in a row, thrown monsters included.</summary>
    public int Row { get; private set; }

    /// <summary>Most hits and bounces without touching the floor.</summary>
    public int BestAir { get; private set; }

    public int HealedCount { get; private set; }

    public int DamageTaken { get; private set; }

    public bool IsCleared => _monsters.All(monster => !monster.IsAlive);

    public void Step(in DuelInput input)
    {
        _events.Clear();
        Tick++;
        var merged = input with
        {
            JumpPressed = input.JumpPressed || _kept.JumpPressed,
            DashPressed = input.DashPressed || _kept.DashPressed,
            SlashPressed = input.SlashPressed || _kept.SlashPressed,
        };
        if (Hitstop > 0)
        {
            Hitstop--;
            _kept = merged;
            return;
        }

        _kept = default;
        Hero.Step(merged, AimBelow());
        StepMonsters();
        StepBlade();
        StepStomp();
        StepThrows();
        StepAttacks();
        StepSeeds();
        StepGroups();
        _sinceHit++;
        Row = _sinceHit > _def.Rules.RowTicks ? 0 : Row;
        BestAir = Math.Max(BestAir, Hero.AirRow);
    }

    private void StepMonsters()
    {
        _sinceAttack++;
        var attackers = _monsters.Count(monster => monster.IsAttacking);
        var place = 0;
        foreach (var monster in _monsters.OrderBy(monster => MathF.Abs(monster.X - Hero.X)).ToList())
        {
            var gap = MathF.Abs(monster.X - Hero.X);
            var near = !Hero.IsDown && gap <= NoticeReach && MathF.Abs(monster.Y - Hero.Y) <= NoticeUp;
            if (near && attackers < _def.Rules.MaxAttackers && _sinceAttack >= _def.Rules.AttackGapTicks && monster.MayStart(Hero, gap))
            {
                monster.StartAttack(Hero);
                attackers++;
                _sinceAttack = 0;
            }

            // a seed is shot from far away, so its owner keeps out of the crowd
            var ring = monster.Def.Move.Seed is null ? _def.Rules.RingDistance + (_def.Rules.RingSpacing * place) : monster.Def.Move.Reach * 0.6f;
            place += monster is { State: PlayMonsterState.Walk, Def.Move.Seed: null } ? 1 : 0;
            monster.Step(Hero, ring, near);
            if (monster is { State: PlayMonsterState.Attack, StateTicks: 0, Def.Move.Kind: PlayMoveKind.Spit })
            {
                _seeds.Add(new PlaySeed(_nextId++, monster, Hero));
                _events.Add(new PlayEvent(PlayEventKind.Spat, monster.X, monster.Y, 0, monster.Id));
            }
        }

        foreach (var monster in _monsters)
        {
            _monsters.ForEach(monster.MakeRoom);
        }

        _monsters.RemoveAll(monster => monster.State == PlayMonsterState.Healed);
    }

    private void StepBlade()
    {
        if (Hero.Blade is null || Hero.Attack is not { } attack)
        {
            return;
        }

        if (Hero.IsPlunging)
        {
            StepPlunge(attack);
            return;
        }

        var hits = 0;
        var throwId = ++_nextThrow;
        foreach (var monster in _monsters.Where(monster => monster.CanBeHit && Hero.Meets(monster.Id, monster.Body)))
        {
            hits++;
            var damage = Damage(attack);
            var side = Hero.Facing;
            if (attack.LaunchSpeed >= _def.Rules.ThrowLift)
            {
                monster.Throw(damage, side * attack.KnockbackSpeed, -attack.LaunchSpeed, throwId);
            }
            else
            {
                monster.Push(damage, side * attack.KnockbackSpeed, monster.OnFloor && Hero.OnFloor ? 0 : attack.LaunchSpeed, attack.StunTicks, throwId);
            }

            Count(PlayEventKind.Hit, monster, damage, attack.Id);
        }

        foreach (var seed in _seeds.Where(seed => !seed.IsBack && Hero.Meets(seed.Id, seed.Body)))
        {
            hits++;
            var target = _monsters.Where(monster => monster.CanBeHit && Math.Sign(monster.X - Hero.X) == Hero.Facing).MinBy(monster => MathF.Abs(monster.X - seed.X) + MathF.Abs(monster.Y - seed.Y));
            seed.SendBack(target?.X ?? seed.X + (Hero.Facing * SeedTargets), target is null ? seed.Y : (target.Body.Top + target.Y) / 2);
            _events.Add(new PlayEvent(PlayEventKind.SeedBack, seed.X, seed.Y, 0, seed.Id));
        }

        if (hits > 0)
        {
            Hero.HitLanded(attack.LaunchSpeed >= _def.Rules.ThrowLift && attack.DamageMultiplier >= 1);
            Freeze(attack.HitstopTicks);
        }
    }

    /// <summary>Sword first from above: the first thing it meets throws her up again.</summary>
    private void StepPlunge(AttackDef attack)
    {
        var plunge = _def.Hero.Plunge;
        if (_monsters.Where(monster => monster.CanBeHit && Hero.Meets(monster.Id, monster.Body)).MinBy(monster => MathF.Abs(monster.X - Hero.X)) is { } monster)
        {
            var carry = monster is { State: PlayMonsterState.Attack, Def.CarrySpeed: > 0 } ? monster.Facing * monster.Def.CarrySpeed : 0;
            var damage = Damage(attack);
            if (monster is { OnFloor: true, IsSteady: false })
            {
                monster.Push(damage, 0, 0, attack.StunTicks, ++_nextThrow);
            }
            else
            {
                monster.Throw(damage, monster.VelocityX * 0.4f, monster.OnFloor ? -_def.Rules.ThrowLift : attack.KnockbackSpeed, ++_nextThrow); // tipped over, or spiked into the floor
            }

            var strength = Hero.FallStrength;
            var shocks = monster.OnFloor && strength >= plunge.Stomp.ShockFrom;
            Count(PlayEventKind.Hit, monster, damage, attack.Id);
            Bounce(monster.Def.Bounce, carry, monster.Id, monster.Def.Id);
            if (shocks)
            {
                Shock(monster.X, monster.Y, strength, monster);
            }

            return;
        }

        if (_seeds.Find(seed => !seed.IsBack && Hero.Meets(seed.Id, seed.Body)) is { } step)
        {
            step.End();
            _events.Add(new PlayEvent(PlayEventKind.SeedGone, step.X, step.Y, 0, step.Id));
            Bounce(plunge.SeedBounce, 0, step.Id, BounceNames.Seed);
            return;
        }

        foreach (var (lantern, number) in Lanterns())
        {
            if (Hero.Blade is { } blade && blade.Overlaps(BoxOf(lantern)))
            {
                Bounce(lantern.Bounce, 0, number, lantern == Place.Bell ? BounceNames.Bell : BounceNames.Lantern);
                return;
            }
        }
    }

    private void Bounce(float speed, float carry, int id, string name)
    {
        Hero.Bounce(speed, carry);
        Freeze(_def.Hero.Plunge.HitstopTicks);
        _events.Add(new PlayEvent(PlayEventKind.Bounce, Hero.X, Hero.Y, Hero.AirRow, id, name));
    }

    private void StepStomp()
    {
        if (Hero.TakeStomp() is { } strength)
        {
            Shock(Hero.X, Hero.Y, strength, null);
        }
    }

    /// <summary>The floor shakes: everybody near flies up.</summary>
    /// <param name="under">The one she landed on stays where it is.</param>
    private void Shock(float x, float y, float strength, PlayMonster? under)
    {
        var stomp = _def.Hero.Plunge.Stomp;
        var reach = float.Lerp(stomp.Reach, stomp.FullReach, strength);
        var launch = float.Lerp(stomp.Launch, stomp.FullLaunch, strength);
        _events.Add(new PlayEvent(PlayEventKind.Stomp, x, y, (int)(strength * 100)));
        Freeze((int)MathF.Round(stomp.HitstopTicks * (0.4f + (0.6f * strength))));
        foreach (var monster in _monsters.Where(monster => monster != under && monster.CanBeHit && MathF.Abs(monster.X - x) <= reach && MathF.Abs(monster.Y - y) <= _def.Hero.Body.Height))
        {
            // the near ones fly highest
            var share = 1 - (0.5f * MathF.Abs(monster.X - x) / reach);
            monster.Throw(stomp.Damage, (monster.X < x ? -1 : 1) * launch * 0.3f, -launch * share, ++_nextThrow);
            Count(PlayEventKind.Hit, monster, stomp.Damage, "stomp");
        }
    }

    /// <summary>Bowling: whoever flies fast enough takes the others along.</summary>
    private void StepThrows()
    {
        foreach (var flying in _monsters.Where(monster => monster.IsMissile).ToList())
        {
            foreach (var other in _monsters.Where(other => other != flying && other.CanBeHit && !(other.State == PlayMonsterState.Thrown && other.ThrowId == flying.ThrowId) && other.Body.Overlaps(flying.Body)).ToList())
            {
                Knock(flying, other, flying.VelocityX, flying.VelocityY);
                if (!flying.IsMissile)
                {
                    break;
                }
            }
        }

        // a charging beetle does not look where it runs
        foreach (var runner in _monsters.Where(monster => monster is { State: PlayMonsterState.Attack, Def.Move.Kind: PlayMoveKind.Charge }).ToList())
        {
            foreach (var other in _monsters.Where(other => other != runner && other.CanBeHit && other.State is not (PlayMonsterState.Thrown or PlayMonsterState.Attack) && other.Body.Overlaps(runner.Body)).ToList())
            {
                other.Throw(0, runner.VelocityX * _def.Rules.ThrowGive, -_def.Rules.ThrowLift, PlayMonster.Harmless);
                _events.Add(new PlayEvent(PlayEventKind.Bowled, other.X, other.Y, 1, other.Id, runner.Def.Id));
            }
        }
    }

    private void Knock(PlayMonster flying, PlayMonster other, float speedX, float speedY)
    {
        var rules = _def.Rules;
        var count = ++flying.ThrowCount;
        other.Throw(rules.ThrowDamage, speedX * rules.ThrowGive, Math.Min(speedY * rules.ThrowGive, -rules.ThrowLift), flying.ThrowId);
        other.ThrowCount = count;
        flying.SlowDown(rules.ThrowKeep);
        if (flying.IsAlive)
        {
            flying.Throw(rules.ThrowDamage, flying.VelocityX, flying.VelocityY, flying.ThrowId);
            flying.ThrowCount = count;
        }

        Count(PlayEventKind.Bowled, other, count, flying.Def.Id);
        Freeze(2);
    }

    private void StepAttacks()
    {
        foreach (var monster in _monsters.Where(monster => monster is { State: PlayMonsterState.Attack, HasStruck: false, Def.Move.Seed: null } && monster.Body.Overlaps(Hero.Body)))
        {
            Strike(monster.Def.Move.Damage, monster.VelocityX >= 0 ? 1 : -1, monster.X, monster.Y, () => monster.HasStruck = true);
        }
    }

    private void StepSeeds()
    {
        foreach (var seed in _seeds)
        {
            seed.Step(Place.Width);
            if (seed.IsOver)
            {
                _events.Add(new PlayEvent(PlayEventKind.SeedGone, seed.X, seed.Y, 0, seed.Id));
                continue;
            }

            if (!seed.IsBack)
            {
                if (seed.Body.Overlaps(Hero.Body))
                {
                    Strike(seed.Damage, seed.VelocityX >= 0 ? 1 : -1, seed.X, seed.Y, seed.End);
                }

                continue;
            }

            if (_monsters.Find(monster => monster.CanBeHit && monster.Body.Overlaps(seed.Body)) is { } hit)
            {
                seed.End();
                hit.Throw(seed.Def.BackDamage, seed.VelocityX * 0.6f, -_def.Rules.ThrowLift, ++_nextThrow);
                Count(PlayEventKind.Hit, hit, seed.Def.BackDamage, BounceNames.Seed);
                Freeze(_def.Hero.Plunge.HitstopTicks);
            }
        }

        _seeds.RemoveAll(seed => seed.IsOver);
    }

    /// <summary>An attack that touches her now: a hit, a clean dodge, or nothing while she cannot be hit.</summary>
    private void Strike(int damage, int direction, float x, float y, Action done)
    {
        if (Hero.IsCleanDodge)
        {
            done();
            Hero.CleanDodge();
            _events.Add(new PlayEvent(PlayEventKind.CleanDodge, x, y));
        }
        else if (!Hero.IsSafe)
        {
            done();
            DamageTaken += damage;
            Hero.TakeHit(damage, direction);
            Row = 0;
            Freeze(4);
        }
    }

    private void StepGroups()
    {
        foreach (var group in _groups)
        {
            if (_monsters.Any(monster => group.Members.Contains(monster.Id) && monster.IsAlive))
            {
                continue;
            }

            if (group.Wait == 0)
            {
                HealedCount += group.Members.Count;
            }

            if (_returns && ++group.Wait >= group.Def.ReturnTicks)
            {
                Fill(group);
            }
            else if (!_returns)
            {
                group.Wait = 1;
            }
        }
    }

    private void Fill(Group group)
    {
        group.Wait = 0;
        group.Members.Clear();
        for (var i = 0; i < group.Def.Monsters.Count; i++)
        {
            var x = group.Def.X + ((i - ((group.Def.Monsters.Count - 1) / 2f)) * group.Def.Spacing);
            var monster = new PlayMonster(_nextId++, _def.Monster(group.Def.Monsters[i]), _def.Rules, Space, _random, _events, x, group.Def.Y);
            _monsters.Add(monster);
            group.Members.Add(monster.Id);
            _events.Add(new PlayEvent(PlayEventKind.Appeared, monster.X, monster.Y, 0, monster.Id, monster.Def.Id));
        }
    }

    /// <summary>The middle of the nearest thing under her to bounce on, a little to the side at most.</summary>
    private float? AimBelow()
    {
        var reach = _def.Hero.Plunge.AimReach;
        var places = _monsters.Where(monster => monster.CanBeHit).Select(monster => (monster.X, Y: monster.Body.Top))
            .Concat(_seeds.Where(seed => !seed.IsBack).Select(seed => (seed.X, seed.Y)))
            .Concat(Lanterns().Select(item => (item.Lantern.X, item.Lantern.Y)))
            .Where(place => place.Y > Hero.Y - 40 && place.Y < Hero.Y + NoticeUp && MathF.Abs(place.X - Hero.X) <= reach)
            .OrderBy(place => place.Y - Hero.Y + (2 * MathF.Abs(place.X - Hero.X)))
            .ToList();
        return places.Count > 0 ? places[0].X : null;
    }

    private IEnumerable<(PlayLanternDef Lantern, int Number)> Lanterns() =>
        (Place.Bell is { } bell ? Place.Lanterns.Append(bell) : Place.Lanterns).Select((lantern, number) => (lantern, number));

    private static DuelBox BoxOf(PlayLanternDef lantern) => new(lantern.X - lantern.Radius, lantern.Y - lantern.Radius, lantern.X + lantern.Radius, lantern.Y + lantern.Radius);

    private int Damage(AttackDef attack) => (int)MathF.Round(_def.Hero.Attack * attack.DamageMultiplier);

    private void Freeze(int ticks) => Hitstop = Math.Max(Hitstop, ticks);

    private void Count(PlayEventKind kind, PlayMonster monster, int amount, string name)
    {
        Row++;
        _sinceHit = 0;
        _events.Add(new PlayEvent(kind, monster.X, monster.Y, amount, monster.Id, name));
    }

    private sealed class Group(PlayGroupDef def)
    {
        public PlayGroupDef Def { get; } = def;

        public HashSet<int> Members { get; } = [];

        public int Wait { get; set; }
    }
}
