using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Enemies;

namespace LumiFeast.Logic.Duel;

/// <summary>
/// One hero and a few monsters without a screen. The game draws it and the tests let bots play it, so a rule is checked
/// over hundreds of fights and not by one lucky run. The combat test plays its list of waves; the first run starts
/// fights itself (<see cref="StartFight"/>, <see cref="Spawn"/>) and walks on between them.
/// </summary>
public sealed class DuelSim
{
    private readonly DuelDef _def;
    private readonly AttackSetDef _attacks;
    private readonly SeededRandom _random;
    private readonly List<DuelMonster> _monsters = [];
    private readonly List<DuelEvent> _events = [];
    private readonly List<DuelFloorWave> _floorWaves = [];
    private AttackTurns _turns;
    private DuelInput _kept;
    private int _waveDelay;
    private int _nextId;
    private bool _playsWaves;

    public DuelSim(DuelDef def, AttackSetDef attacks, ulong seed, int wave = 0)
    {
        _def = def;
        _attacks = attacks;
        _random = new SeededRandom(seed);
        _turns = new AttackTurns(def.Arena.MaxAttackers);
        Hero = null!;
        GuardAllowed = def.Arena.GuardAtStart;
        StartWave(wave);
    }

    public DuelDef Def => _def;

    public DuelHero Hero { get; private set; }

    /// <summary>The floor of the present room.</summary>
    public DuelSpace Space { get; } = new();

    public IReadOnlyList<DuelMonster> Monsters => _monsters;

    /// <summary>The waves on the floor, also those that start a moment later.</summary>
    public IReadOnlyList<DuelFloorWave> FloorWaves => _floorWaves;

    /// <summary>What happened in the last step.</summary>
    public IReadOnlyList<DuelEvent> Events => _events;

    /// <summary>X defends. Changing it counts from the next fight on.</summary>
    public bool GuardAllowed { get; set; }

    public DuelState State { get; private set; }

    public int Wave { get; private set; }

    /// <summary>The next fight, or the end after the last one, waits: something else is going on (the food run).</summary>
    public bool IsHeld { get; set; }

    /// <summary>Every monster of this fight is beaten.</summary>
    public bool IsCleared => _monsters.All(monster => !monster.IsAlive);

    /// <summary>Freeze ticks left: everybody holds still after a hit, but button presses are remembered.</summary>
    public int Hitstop { get; private set; }

    /// <summary>Ticks of the current wave, freezes included.</summary>
    public int Tick { get; private set; }

    /// <summary>Full health, this wave from its start. Also the quick retry after a defeat.</summary>
    public void StartWave(int wave) => StartWave(wave, _def.Arena.HeroX, 1);

    /// <summary>Any fight, outside the list of waves: it is over when the hero falls, never by itself.</summary>
    public void StartFight(FightDef fight, float heroX, int facing, int heroHp)
    {
        _playsWaves = false;
        Wave = 0;
        Space.Enter(fight.Width);
        Reset(heroX, facing);
        Hero.Health.Damage(Hero.Health.Max - heroHp);
        Spawn(fight.Spawns);
    }

    /// <summary>More monsters join the fight that is going on.</summary>
    public void Spawn(IEnumerable<DuelSpawnDef> spawns)
    {
        foreach (var spawn in spawns)
        {
            _monsters.Add(new DuelMonster(_nextId++, _def.Monsters[spawn.Monster], spawn.X, _random, _events));
        }
    }

    /// <summary>The hero walks on into another room in the middle of a step, a jump or a dash.</summary>
    /// <param name="heroX">The same place, measured in the new room.</param>
    public void EnterRoom(float width, IReadOnlyList<DuelLedgeDef> ledges, float heroX, float heroY)
    {
        Space.Enter(width, ledges);
        _monsters.Clear();
        _floorWaves.Clear();
        _turns = new AttackTurns(_def.Arena.MaxAttackers);
        Hero.MoveTo(heroX, heroY);
    }

    private void StartWave(int wave, float heroX, int facing)
    {
        _playsWaves = true;
        Wave = wave;
        Space.Enter(_def.Arena.Width);
        Reset(heroX, facing);
        IsHeld = false;
        _waveDelay = _def.Arena.WaveDelayTicks;
        // always on the open side, never on top of the hero
        Spawn(_def.Arena.Waves[wave].Spawns.Select(spawn => heroX <= Space.Width / 2 ? spawn : spawn with { X = Space.Width - spawn.X }));
    }

    private void Reset(float heroX, int facing)
    {
        State = DuelState.Fighting;
        Hero = new DuelHero(_def.Hero, _def.Arena, Space, _attacks, _events, heroX, facing) { GuardAllowed = GuardAllowed };
        _turns = new AttackTurns(_def.Arena.MaxAttackers);
        _monsters.Clear();
        _floorWaves.Clear();
        _events.Clear();
        _kept = default;
        Hitstop = 0;
        Tick = 0;
    }

    public void Step(in DuelInput input)
    {
        _events.Clear();
        if (Tick == 0 && _playsWaves)
        {
            _events.Add(new DuelEvent(DuelEventKind.WaveStarted, 0, 0, Wave));
        }

        Tick++;
        // a press during a freeze must not get lost (the old game did lose it: every hit ate the next button)
        var merged = Keep(input);
        if (Hitstop > 0)
        {
            Hitstop--;
            _kept = merged;
            return;
        }

        _kept = default;
        if (_playsWaves && _waveDelay <= 0 && IsCleared)
        {
            merged = merged with { SlashPressed = false }; // the next fight waits for a calm hero: Z must not hold it back
        }

        Hero.Step(merged, _monsters);
        foreach (var monster in _monsters)
        {
            monster.Step(Hero, _turns, ticks => MayHitIn(monster, ticks), WaitAt(monster));
            monster.X = Math.Clamp(monster.X, monster.HalfWidth, Space.Width - monster.HalfWidth);
        }

        FreeHeroFromWall();
        SpreadMonsters();
        Hitstop = Hero.StepBlade(_monsters);
        foreach (var monster in _monsters)
        {
            Hitstop = Math.Max(Hitstop, monster.StepBlade(Hero, _def.Hero));
        }

        Hitstop = Math.Max(Hitstop, StepFloorWaves());
        StepResult();
    }

    /// <returns>Freeze ticks when a wave touched the hero.</returns>
    private int StepFloorWaves()
    {
        foreach (var monster in _monsters.Where(monster => monster is { State: DuelMonsterState.Attack, StateTicks: 0, Move.Stomp: not null }))
        {
            for (var i = 0; i < monster.Move!.Stomp!.Waves; i++)
            {
                _floorWaves.Add(new DuelFloorWave(monster, -1, i));
                _floorWaves.Add(new DuelFloorWave(monster, 1, i));
            }
        }

        var freeze = 0;
        foreach (var wave in _floorWaves)
        {
            freeze = Math.Max(freeze, wave.Step(Hero, Space.Width, _events));
        }

        _floorWaves.RemoveAll(wave => wave.IsOver);
        return freeze;
    }

    /// <summary>Tells the view about something that happened next to the fight.</summary>
    public void Report(in DuelEvent item) => _events.Add(item);

    /// <summary>A hit that did not come from the hero's sword holds the picture too.</summary>
    public void Freeze(int ticks) => Hitstop = Math.Max(Hitstop, ticks);

    private DuelInput Keep(in DuelInput input) => input with
    {
        JumpPressed = input.JumpPressed || _kept.JumpPressed,
        DashPressed = input.DashPressed || _kept.DashPressed,
        SlashPressed = input.SlashPressed || _kept.SlashPressed,
        GuardPressed = input.GuardPressed || _kept.GuardPressed,
    };

    /// <summary>Attacks of two monsters reach the hero well apart, so one can be answered before the next.</summary>
    private bool MayHitIn(DuelMonster monster, int ticks) => State == DuelState.Fighting
        && _monsters.All(other => other == monster || (other.SinceContact + ticks >= _def.Arena.AttackGapTicks
            && (other.ContactIn(Hero) is not { } contact || Math.Abs(contact - ticks) >= _def.Arena.AttackGapTicks)));

    /// <summary>Behind another monster on the same side there is a place to wait, so the two do not cover each other.</summary>
    private float WaitAt(DuelMonster monster)
    {
        var gap = MathF.Abs(monster.X - Hero.X);
        return _monsters
            .Where(other => other != monster && other.IsAlive && (other.X < Hero.X) == (monster.X < Hero.X) && MathF.Abs(other.X - Hero.X) < gap)
            .Select(other => MathF.Abs(other.X - Hero.X) + _def.Arena.WaitSpacing)
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>A hero squeezed between a monster and the wall: the monster gives way.</summary>
    private void FreeHeroFromWall()
    {
        var half = _def.Hero.Body.Width / 2;
        if ((Hero.X > half && Hero.X < Space.Width - half) || Hero.IsDashing)
        {
            return;
        }

        foreach (var monster in _monsters.Where(monster => monster.IsAlive && monster.BlocksBody && Hero.Body.Overlaps(monster.Body)))
        {
            monster.X += (Hero.X <= half ? 1 : -1) * MathF.Abs(BodyBlock.PushOut(monster.X, monster.HalfWidth, Hero.X, half));
        }
    }

    private void SpreadMonsters()
    {
        for (var i = 0; i < _monsters.Count; i++)
        {
            for (var j = i + 1; j < _monsters.Count; j++)
            {
                var (a, b) = (_monsters[i], _monsters[j]);
                if (!a.IsAlive || !b.IsAlive || !a.BlocksBody || !b.BlocksBody)
                {
                    continue;
                }

                var push = BodyBlock.PushOut(a.X, a.HalfWidth, b.X, b.HalfWidth) / 2;
                a.X += push;
                b.X -= push;
            }
        }
    }

    private void StepResult()
    {
        if (State != DuelState.Fighting)
        {
            return;
        }

        if (Hero.Health.IsDead)
        {
            State = DuelState.Lost;
        }
        else if (_playsWaves && !IsHeld && IsCleared && _waveDelay-- <= 0 && Hero.IsAtEase)
        {
            if (Wave + 1 < _def.Arena.Waves.Count)
            {
                NextWave();
            }
            else
            {
                State = DuelState.Won;
                _events.Add(new DuelEvent(DuelEventKind.Cleared, Hero.X, Hero.Y));
            }
        }
    }

    private void NextWave()
    {
        var events = _events.ToList();
        var lost = Hero.Health.Max - Hero.Health.Current;
        StartWave(Wave + 1, Hero.X, Hero.Facing);
        if (_def.Arena.CarryHealth)
        {
            Hero.Health.Damage(lost);
        }

        _events.AddRange(events);
    }
}
