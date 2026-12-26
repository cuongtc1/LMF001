using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Logic.Duel.Run;

public enum RunPhase
{
    /// <summary>Every way is open.</summary>
    Walk,

    /// <summary>The gates are shut until the last monster is healed.</summary>
    Fight,
    Camp,
    Lost,
    Won,
}

public enum RunEventKind
{
    /// <summary>Lumi walked into another room; the name is the room.</summary>
    Entered,
    GatesShut,

    /// <summary>The last monster of a room is healed.</summary>
    Cleared,

    /// <summary>A chest opened; the name is the dish.</summary>
    ChestOpen,

    /// <summary>The elite monster comes along; the name is the monster.</summary>
    NewFriend,
    SatDown,

    /// <summary>Another card at the campfire.</summary>
    Pointed,

    /// <summary>A card was taken.</summary>
    Chosen,
}

/// <summary>Something the view or the sound must show, beside the events of the fight.</summary>
public readonly record struct RunEvent(RunEventKind Kind, string Name = "");

/// <summary>
/// One whole run without a screen: rooms that are walked through, monsters that rise when Lumi comes near, a chest, a
/// campfire, one health bar from the meadow to the boss. The fight itself is <see cref="DuelSim"/>, what she finds is
/// <see cref="RunBoons"/>.
/// </summary>
public sealed class FirstRun
{
    private const float SeatSlack = 12;

    private readonly FirstRunDef _def;
    private readonly List<RunEvent> _events = [];
    private readonly List<int> _lines;
    private int _side = -1;
    private int _wave;
    private int _waveDelay;

    /// <summary>The way to her place at the fire; nobody has to find the right spot.</summary>
    private float _walk;

    public FirstRun(FirstRunDef def, DuelDef duel, AttackSetDef attacks, BoonsDef boons, ulong seed)
    {
        _def = def;
        var random = new SeededRandom(seed);
        _lines = [.. Enumerable.Range(0, def.Camp.Lines).OrderBy(_ => random.NextULong())];
        Map = new RunMap(def.Rooms);
        Sim = new DuelSim(duel, attacks, random.NextULong());
        Boons = new RunBoons(boons, random.NextULong());
        Sim.StartFight(new FightDef([], Room.Width), def.StartX, 1, duel.Hero.MaxHp);
        Sim.EnterRoom(Room.Width, Room.Ledges ?? [], def.StartX, 0);
    }

    public FirstRunDef Def => _def;

    public DuelSim Sim { get; }

    public RunBoons Boons { get; }

    public RunMap Map { get; }

    public RunRoomDef Room => Map.Current;

    public RunPhase Phase { get; private set; }

    /// <summary>The stop at the fire, once she sits; null everywhere else.</summary>
    public RunCampfire? Campfire { get; private set; }

    public string? Friend { get; private set; }

    public FirstRunStats Stats { get; } = new();

    /// <summary>What happened in the last step, beside the events of the fight.</summary>
    public IReadOnlyList<RunEvent> Events => _events;

    /// <summary>Ticks since the run was won or lost.</summary>
    public int EndTicks { get; private set; }

    /// <summary>The end was on screen long enough: the result may show.</summary>
    public bool IsOver => EndTicks >= _def.EndTicks;

    private bool HasEnded => Phase is RunPhase.Lost or RunPhase.Won;

    public void Step(in DuelInput input)
    {
        _events.Clear();
        SetDoors();
        Sim.Step(Phase switch { RunPhase.Camp => new DuelInput(_walk), RunPhase.Won => StepAside(), _ => input });
        Boons.Step(Sim);
        if (HasEnded)
        {
            EndTicks++;
            return;
        }

        Stats.Step(Room, Sim.Events);
        if (Sim.State == DuelState.Lost)
        {
            Phase = RunPhase.Lost;
        }
        else if (Sim.Hitstop == 0)
        {
            StepRoom(input);
        }
    }

    /// <summary>She does not cheer on top of the one she woke up.</summary>
    private DuelInput StepAside()
    {
        var hero = Sim.Hero;
        var near = Sim.Monsters.Where(monster => MathF.Abs(monster.X - hero.X) < monster.HalfWidth + _def.CheerDistance).MinBy(monster => MathF.Abs(monster.X - hero.X));
        if (near is null)
        {
            return default;
        }

        var side = hero.X < near.X ? -1 : 1;
        var room = side < 0 ? near.X : Room.Width - near.X;
        return new DuelInput(room > near.HalfWidth + (_def.CheerDistance * 2) ? side : -side);
    }

    private void StepRoom(in DuelInput input)
    {
        switch (Phase)
        {
            case RunPhase.Walk:
                StepDoors();
                StepChest();
                StepWake();
                StepFire();
                break;
            case RunPhase.Fight:
                StepWaves();
                break;
            case RunPhase.Camp:
                StepCamp(input);
                break;
        }
    }

    /// <summary>A side is open where a way leads on from the height she is at.</summary>
    private void SetDoors()
    {
        var open = Phase == RunPhase.Walk;
        Sim.Space.OpenLeft = open && Map.ExitAt(-1, Sim.Hero.Y) is not null;
        Sim.Space.OpenRight = open && Map.ExitAt(1, Sim.Hero.Y) is not null;
    }

    private void StepDoors()
    {
        var hero = Sim.Hero;
        var side = hero.X < 0 ? -1 : hero.X > Room.Width ? 1 : 0;
        if (side == 0 || Map.ExitAt(side, hero.Y) is not { } exit)
        {
            return;
        }

        var (from, to) = (Room, Map.Room(exit.To));
        var way = to.ExitTo(from.Id)!;
        _side = -side;
        Map.Enter(to);
        var moved = side > 0 ? -from.Width : to.Width;
        Sim.EnterRoom(to.Width, to.Ledges ?? [], hero.X + moved, MathF.Min(0, hero.Y - exit.Y + way.Y));
        Boons.Friend?.Place(Boons.Friend.X + moved, Boons.Friend.Facing);
        _events.Add(new RunEvent(RunEventKind.Entered, to.Id));
    }

    private void StepChest()
    {
        if (Room.Chest is not { } chest || Map.State.ChestOpen)
        {
            return;
        }

        var hero = Sim.Hero;
        var box = new DuelBox(chest.X - _def.ReachDistance, chest.Y - _def.ReachDistance, chest.X + _def.ReachDistance, chest.Y);
        var cut = hero is { Phase: AttackPhase.Active, Attack: { } attack } && DuelBox.Attack(hero.X, hero.Y, hero.Facing, attack.Hitbox).Overlaps(box);
        if (!cut && !box.Overlaps(hero.Body))
        {
            return;
        }

        Map.State.ChestOpen = true;
        var dish = Boons.RandomDish();
        Boons.Take(dish, Sim);
        _events.Add(new RunEvent(RunEventKind.ChestOpen, dish));
    }

    /// <summary>The gates close behind her, not in her face.</summary>
    private void StepWake()
    {
        var inside = _side < 0 ? Sim.Hero.X : Room.Width - Sim.Hero.X;
        if (Map.State.Cleared || inside < (Room.Wake ?? _def.WakeDistance))
        {
            return;
        }

        Phase = RunPhase.Fight;
        _wave = 0;
        SpawnWave();
        _events.Add(new RunEvent(RunEventKind.GatesShut));
    }

    private void SpawnWave()
    {
        _waveDelay = _def.WaveDelayTicks;
        Sim.Spawn(Room.Waves![_wave++].Spawns.Select(spawn => spawn with { X = Place(spawn) }));
    }

    /// <summary>Forward is away from the side she came from. Where a wall is too near, the monster rises on her other side.</summary>
    private float Place(DuelSpawnDef spawn)
    {
        var half = Sim.Def.Monsters[spawn.Monster].Body.Width / 2;
        var hero = Sim.Hero.X;
        var wanted = hero + (-_side * spawn.X);
        var place = Math.Clamp(wanted, half, Room.Width - half);
        return MathF.Abs(place - hero) >= _def.SpawnGap ? place : Math.Clamp(hero - (wanted - hero), half, Room.Width - half);
    }

    private void StepWaves()
    {
        var alive = Sim.Monsters.Count(monster => monster.IsAlive);
        if (_wave < Room.Waves!.Count)
        {
            if (alive <= Room.Waves[_wave].Left && _waveDelay-- <= 0)
            {
                SpawnWave();
            }

            return;
        }

        if (alive > 0)
        {
            return;
        }

        Map.State.Cleared = true;
        _events.Add(new RunEvent(RunEventKind.Cleared));
        if (Room.Kind == RunRoomKind.Boss)
        {
            Phase = RunPhase.Won;
            return;
        }

        Heal(_def.ClearHeal);

        if (Room.Friend is { } friend)
        {
            Friend = friend;
            Boons.SetFriend(friend);
            _events.Add(new RunEvent(RunEventKind.NewFriend, friend));
        }

        Phase = RunPhase.Walk;
    }

    private void StepFire()
    {
        if (!Map.State.Rested && Sim.Hero.IsAtEase && Room.CampX is { } fire && MathF.Abs(Sim.Hero.X - fire) <= _def.Camp.Reach)
        {
            Map.State.Rested = true;
            Phase = RunPhase.Camp;
        }
    }

    private void StepCamp(in DuelInput input)
    {
        if (Campfire is not { } fire)
        {
            WalkToSeat(input.MoveX);
            return;
        }

        if (fire.Step(input) is { } happened)
        {
            _events.Add(new RunEvent(happened));
            if (happened == RunEventKind.Chosen)
            {
                fire.Take(Boons, Sim);
            }
        }

        if (fire.IsOver)
        {
            Campfire = null;
            Phase = RunPhase.Walk;
        }
    }

    private void WalkToSeat(float moveX)
    {
        var hero = Sim.Hero;
        var side = hero.X < Room.CampX ? -1 : 1;
        var way = Room.CampX!.Value + (side * _def.Camp.Seat) - hero.X;
        if (MathF.Abs(way) > SeatSlack)
        {
            _walk = MathF.Sign(way);
            return;
        }

        // the last step turns her to the fire
        _walk = hero.Facing == side ? -side : 0;
        if (_walk == 0)
        {
            SitDown(moveX);
        }
    }

    private void SitDown(float moveX)
    {
        var line = _lines[0];
        _lines.RemoveAt(0);
        _lines.Add(line);
        Campfire = new RunCampfire(_def.Camp, Boons.CampfireChoices(), line, moveX);
        Heal(_def.Camp.Heal);
        _events.Add(new RunEvent(RunEventKind.SatDown));
    }

    private void Heal(int amount)
    {
        var health = Sim.Hero.Health;
        var gained = Math.Min(amount, health.Max - health.Current);
        if (gained > 0)
        {
            health.Heal(gained);
            Sim.Report(new DuelEvent(DuelEventKind.HeroHealed, Sim.Hero.X, Sim.Hero.Y, gained));
        }
    }
}
