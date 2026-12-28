using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Logic.Duel.Opening;

public enum OpeningPhase
{
    Play,

    /// <summary>She fell; in a moment she stands at the start of the room again.</summary>
    Down,
    Done,
}

public enum OpeningEventKind
{
    /// <summary>She walked into another room; the name is the room.</summary>
    Entered,

    /// <summary>The fall is over.</summary>
    Again,

    /// <summary>The next step of a talk begins, or it ended (no step any more).</summary>
    Said,
    Rice,

    /// <summary>He has lost one: X is where it lands, Y how high he runs.</summary>
    RiceFell,
    Heart,

    /// <summary>A wall broke; X and Y are its foot.</summary>
    WallCut,

    /// <summary>A slash that did nothing to a wall.</summary>
    WallNo,
    WallGrew,

    /// <summary>The thorns behind her got her.</summary>
    Caught,

    /// <summary>The shrine has woken up.</summary>
    ShrineReady,

    /// <summary>He runs with a laugh.</summary>
    ThiefFled,
}

public readonly record struct OpeningEvent(OpeningEventKind Kind, float X = 0, float Y = 0, string Name = "");

/// <summary>
/// The first six minutes without a screen: a lunch box is stolen, a move is found, and it opens what was shut. Rooms are
/// those of the first run, fights are <see cref="DuelSim"/>; the order of things is in data/duel/opening.json.
/// </summary>
public sealed class OpeningStory
{
    private const string LearnTalk = "learn";
    private const float SnatchFrom = 1100;
    private const float HopEdge = 110;
    private const float HopTop = 150;
    private const string AfterHeartTalk = "after_heart";
    private const string ShiningTalk = "now_shining";
    private const string AsleepTalk = "asleep";
    private const string SorryTalk = "sorry";
    private const string RematchTalk = "rematch";
    private const float WalkSlack = 12;
    private const float TalkDistance = 340;
    private const float RoomEdge = 90;

    private readonly OpeningDef _def;
    private readonly DuelDef _duel;
    private readonly Dictionary<string, OpeningPlace> _places;
    private readonly List<OpeningEvent> _events = [];
    private float _entryX;
    private int _entryFacing = 1;
    private float? _walkTo;
    private int _downTicks;
    private int _afterDuel;
    private int? _thiefId;
    private bool _shrineReady;
    private bool _hasHeart;
    private int _losses;

    /// <param name="from">For tests: she begins in this room and knows the move already.</param>
    public OpeningStory(OpeningDef def, DuelDef duel, AttackSetDef attacks, ulong seed, string? from = null)
    {
        _def = def;
        // here a slash in the air never throws her up again: it is only a slash
        _duel = duel with { Hero = duel.Hero with { Techniques = duel.Hero.Techniques with { Bounces = 0 } } };
        _places = def.Rooms.ToDictionary(room => room.Id, room => new OpeningPlace(def.Places[room.Id], def.Thorns));
        Map = new RunMap(def.Rooms);
        Sim = new DuelSim(_duel, attacks, seed);
        _entryX = def.StartX;
        _entryFacing = -1;
        if (from is not null)
        {
            Map.Enter(Map.Room(from));
            KnowsCut = true;
            HasBox = false;
            Thief.HasBox = true;
            (_entryX, _entryFacing) = (RoomEdge, 1);
        }

        Arrive(again: true);
    }

    public OpeningDef Def => _def;

    public DuelSim Sim { get; }

    public RunMap Map { get; }

    public RunRoomDef Room => Map.Current;

    public OpeningPlace Place => _places[Room.Id];

    public OpeningThief Thief { get; } = new();

    public OpeningPhase Phase { get; private set; }

    public OpeningTalk? Talk { get; private set; }

    /// <summary>Null outside of the chase.</summary>
    public ThornFront? Front { get; private set; }

    public bool KnowsCut { get; private set; }

    public int Rice { get; private set; }

    public bool HasBox { get; private set; } = true;

    /// <summary>He is well again; from now on he is a friend.</summary>
    public bool ThiefHealed { get; private set; }

    /// <summary>She sits down at the end.</summary>
    public bool IsSitting { get; private set; }

    public bool HasShared { get; private set; }

    public OpeningStats Stats { get; } = new();

    public IReadOnlyList<OpeningEvent> Events => _events;

    public int EndTicks { get; private set; }

    /// <summary>The Raccoon while he fights.</summary>
    public DuelMonster? Rival => Sim.Monsters.FirstOrDefault(monster => monster.Id == _thiefId && monster.IsAlive);

    /// <summary>Somebody has seen her and is not healed yet.</summary>
    public bool IsFighting => Sim.Monsters.Any(monster => monster is { IsAlive: true, State: not DuelMonsterState.Rest });

    private bool IsHeld => Talk is { Hold: true };

    /// <summary>The day goes on, and a healed room has another look.</summary>
    public RunLookDef LookOf(RunRoomDef room) => PlaceOf(room).Def switch
    {
        { HealedLook: { } healed } when ThiefHealed => Def.Looks[healed],
        { CutLook: { } late } when KnowsCut => Def.Looks[late],
        _ => Def.LookOf(room),
    };

    public OpeningPlace PlaceOf(RunRoomDef room) => _places[room.Id];

    public void Step(in DuelInput input)
    {
        _events.Clear();
        if (Phase == OpeningPhase.Done)
        {
            EndTicks++;
            Sim.Step(default);
            return;
        }

        if (Phase == OpeningPhase.Down)
        {
            Sim.Step(default);
            if (--_downTicks <= 0)
            {
                Arrive(again: true);
                Phase = OpeningPhase.Play;
                Add(OpeningEventKind.Again);
            }

            return;
        }

        RunDoors.Set(Sim, Map, !IsHeld);
        Sim.Space.OpenLeft &= !Place.Def.NoWayBack;
        Sim.Space.OpenRight &= (!Place.Def.NoWayBack || ThiefHealed) && !MissesScene();
        Sim.Step(IsHeld ? Walk() : input with { GuardPressed = false, GuardHeld = false });
        StepThorns();
        Stats.Step(Room.Id, Sim.Events);
        NoteHealed();
        if (Sim.State == DuelState.Lost)
        {
            Phase = OpeningPhase.Down;
            _downTicks = _def.DownTicks;
            _afterDuel = 0;
            _losses += Rival is null ? 0 : 1;
            Talk = null;
            Add(OpeningEventKind.Said);
        }
        else if (Sim.Hitstop == 0)
        {
            StepRoom();
            StepThief();
            StepTalk(input.SlashPressed || input.JumpPressed);
        }
    }

    private void Add(OpeningEventKind kind, float x = 0, float y = 0, string name = "") => _events.Add(new OpeningEvent(kind, x, y, name));

    /// <summary>She is in the room: on her feet from the last one, or again after a fall.</summary>
    private void Arrive(bool again)
    {
        if (again)
        {
            Sim.StartFight(new FightDef([], Room.Width), _entryX, _entryFacing, _duel.Hero.MaxHp);
            Sim.EnterRoom(Room.Width, Room.Ledges ?? [], _entryX, 0);
            if (_hasHeart)
            {
                Sim.Hero.Health.Resize(_duel.Hero.MaxHp + _def.HeartHp);
            }

            Learn();
        }

        Place.Enter(again);
        BuildWalls();
        Place.Call(Sim, KnowsCut, null);
        Front = Place.Def.Chase ? new ThornFront(_def.Chase, Room.Width) : null;
        _shrineReady = Place.IsHealed(KnowsCut);
        PlaceThief();
        if (again && _thiefId is not null && !ThiefHealed && Place.Def.NoWayBack)
        {
            Say(RematchTalk);
        }
    }

    private void PlaceThief()
    {
        if (Place.Def.Chase)
        {
            Thief.Stand(Sim.Hero.X + _def.Chase.From, 0, 1, ThiefPose.Run);
            return;
        }

        Place.ThiefGone &= !(KnowsCut && Place.Def.ThiefSpot is { Returns: true });
        var spot = Place.ThiefGone ? null : Place.Def.ThiefSpot;
        Thief.Stand(spot?.X ?? 0, spot?.Y ?? 0, -1, spot is null ? ThiefPose.Hidden : ThiefHealed ? ThiefPose.Wave : Place.Def.NoWayBack ? ThiefPose.Idle : ThiefPose.Laugh);
    }

    private void BuildWalls()
    {
        Sim.Space.Walls.Clear();
        Sim.Space.Walls.AddRange(Place.Walls.Where(wall => wall.State == ThornWallState.Standing).Select(wall => wall.Body));
    }

    /// <summary>What she can do. Every new fight has a new hero, so it is told again.</summary>
    private void Learn()
    {
        Sim.Hero.GuardAllowed = false;
        Sim.Hero.Techniques = KnowsCut ? [SwordTechniques.AirCut, SwordTechniques.DashCut] : [SwordTechniques.AirCut];
    }

    private void StepRoom()
    {
        if (RunDoors.Walk(Sim, Map, out var side, out _))
        {
            _entryFacing = side;
            _entryX = side > 0 ? RoomEdge : Room.Width - RoomEdge;
            Arrive(again: false);
            Add(OpeningEventKind.Entered, name: Room.Id);
        }

        if (!IsHeld)
        {
            Place.Call(Sim, KnowsCut, Sim.Hero.X); // nobody attacks her while she cannot move
        }

        PickUp();
        StepShrine();
        StepCues();
        if (_afterDuel > 0 && --_afterDuel == 0)
        {
            Say(SorryTalk);
        }
    }

    /// <summary>Also in the freeze of the last slash: what happened in it is told only once.</summary>
    private void NoteHealed()
    {
        foreach (var healed in Sim.Events.Where(item => item.Kind == DuelEventKind.Healed))
        {
            Place.Heal(healed.MonsterId);
            if (healed.MonsterId == _thiefId)
            {
                _afterDuel = _def.AfterDuelTicks;
                Thief.Stand(healed.X, 0, Sim.Hero.X < healed.X ? -1 : 1, ThiefPose.Hidden);
            }
        }
    }

    private void PickUp()
    {
        var hero = Sim.Hero;
        foreach (var ball in Place.Rice.Where(ball => Reaches(ball.X, ball.Y)).ToList())
        {
            Place.Rice.Remove(ball);
            Rice++;
            Add(OpeningEventKind.Rice, ball.X, ball.Y);
        }

        if (Place.Heart is { } heart && Reaches(heart.X, heart.Y))
        {
            Place.Heart = null;
            _hasHeart = true;
            hero.Health.Resize(_duel.Hero.MaxHp + _def.HeartHp);
            hero.Health.Refill();
            Add(OpeningEventKind.Heart, heart.X, heart.Y);
            Place.Says(ShiningTalk); // nothing shines there any more
            Say(AfterHeartTalk);
        }
    }

    /// <summary>What lies on a ledge is not reached with the head from below.</summary>
    private bool Reaches(float x, float y) =>
        Sim.Hero.Y <= y + _def.Reach && new DuelBox(x - _def.Reach, y - (_def.Reach * 2), x + _def.Reach, y).Overlaps(Sim.Hero.Body);

    private void StepShrine()
    {
        if (Place.Def.ShrineX is not { } shrine || Place.ShrineUsed)
        {
            return;
        }

        if (!_shrineReady && Place.IsHealed(KnowsCut))
        {
            _shrineReady = true;
            Add(OpeningEventKind.ShrineReady, shrine);
        }

        if (_shrineReady && Sim.Hero.IsAtEase && MathF.Abs(Sim.Hero.X - shrine) <= _def.ShrineReach)
        {
            Place.ShrineUsed = true;
            Say(LearnTalk);
        }
        else if (!_shrineReady && Talk is null && Sim.Hero.IsAtEase && MathF.Abs(Sim.Hero.X - shrine) <= _def.ShrineReach && Place.Says(AsleepTalk))
        {
            Say(AsleepTalk);
        }
    }

    private void StepCues()
    {
        if (Talk is not null || (IsFighting && Front is null))
        {
            return;
        }

        var hero = Sim.Hero;
        var cue = (Place.Def.Cues ?? []).FirstOrDefault(cue => !Place.HasSaid(cue.Talk) && hero.X >= cue.From && hero.X <= cue.To && (cue.Cut ?? KnowsCut) == KnowsCut);
        if (cue is not null && (hero.IsAtEase || !_def.Talks[cue.Talk].Hold))
        {
            Place.Says(cue.Talk);
            Say(cue.Talk);
        }
    }

    /// <summary>A scene that everybody has to see is still to come: she cannot jump past it.</summary>
    private bool MissesScene() => (Place.Def.Cues ?? []).Any(cue => cue.Cut is null && _def.Talks[cue.Talk].Hold && !Place.HasSaid(cue.Talk) && Sim.Hero.X >= cue.From);

    private void Say(string talk)
    {
        Talk = new OpeningTalk(talk, _def.Talks[talk], Rice);
        _walkTo = null;
    }

    private void StepTalk(bool next)
    {
        if (Talk is not { } talk || !talk.Step(next, _walkTo is not { } place || MathF.Abs(Sim.Hero.X - place) <= WalkSlack))
        {
            return;
        }

        _walkTo = talk.Now?.WalkTo;
        if (talk.Now is { } now)
        {
            Act(now.Act);
        }

        if (talk.IsOver && Talk == talk)
        {
            Talk = null;
        }

        Add(OpeningEventKind.Said, name: talk.Now?.Act.ToString() ?? string.Empty);
    }

    /// <summary>To where the step wants her, and then she looks at whoever speaks.</summary>
    private DuelInput Walk()
    {
        var hero = Sim.Hero;
        if (_walkTo is { } place && MathF.Abs(place - hero.X) > WalkSlack)
        {
            return new DuelInput(MathF.Sign(place - hero.X));
        }

        float? other = Thief.Pose != ThiefPose.Hidden ? Thief.X : Place.Def.OrinX;
        var side = other is { } x ? MathF.Sign(x - hero.X) : hero.Facing;
        return new DuelInput(side == hero.Facing || !hero.IsAtEase || IsSitting ? 0 : side);
    }

    private void Act(OpeningAct act)
    {
        var hero = Sim.Hero;
        switch (act)
        {
            case OpeningAct.Snatch:
                Thief.Stand(hero.X + SnatchFrom, 0, -1, ThiefPose.Run);
                Thief.RunTo(hero.X + 40, _def.Thief.SnatchSpeed, ThiefPose.Laugh);
                break;
            case OpeningAct.Steal:
                HasBox = false;
                Thief.HasBox = true;
                Thief.RunTo(hero.X + (TalkDistance * 2), _def.Thief.SnatchSpeed / 2, ThiefPose.Laugh);
                break;
            case OpeningAct.Laugh:
                Thief.Stand(Thief.X, Thief.Y, hero.X < Thief.X ? -1 : 1, ThiefPose.Laugh);
                break;
            case OpeningAct.Scowl:
            case OpeningAct.Threat:
                Thief.Stand(Thief.X, Thief.Y, hero.X < Thief.X ? -1 : 1, act == OpeningAct.Threat ? ThiefPose.Threat : ThiefPose.Idle);
                break;
            case OpeningAct.Rest:
                Thief.Stand(Thief.X, Thief.Y, -1, ThiefPose.Sorry);
                break;
            case OpeningAct.Escape:
                Thief.RunTo(Thief.X + _def.Thief.Escape, _def.Thief.Speed, ThiefPose.Hidden);
                break;
            case OpeningAct.Learn:
                KnowsCut = true;
                Learn();
                hero.Health.Refill();
                break;
            case OpeningAct.Duel:
                var at = Thief.X;
                Thief.Stand(at, 0, -1, ThiefPose.Hidden);
                Sim.Spawn([new DuelSpawnDef(_def.Thief.Monster, at)]);
                var rival = Sim.Monsters[^1];
                rival.Health.Damage((int)(rival.Health.Max * MathF.Min(_def.Thief.TiredMost, _def.Thief.TiredPerLoss * _losses)));
                _thiefId = rival.Id;
                break;
            case OpeningAct.Sorry:
                ThiefHealed = true;
                HasBox = true;
                Thief.HasBox = false;
                var side = hero.X < Thief.X ? -1 : 1;
                Thief.Stand(Thief.X, 0, side, ThiefPose.Sorry);
                var wanted = Thief.X + (side * TalkDistance);
                _walkTo = wanted < RoomEdge || wanted > RightEnd() ? Thief.X - (side * TalkDistance) : wanted;
                break;
            case OpeningAct.Follow:
                Thief.Stand(Thief.X, 0, 1, ThiefPose.Wave);
                break;
            case OpeningAct.Wither:
                foreach (var place in _places.Values)
                {
                    place.Wither();
                }

                BuildWalls();
                break;
            case OpeningAct.Sit:
                IsSitting = true;
                break;
            case OpeningAct.Share:
                HasShared = true;
                break;
            case OpeningAct.End:
                Phase = OpeningPhase.Done;
                break;
        }
    }

    private void StepThief()
    {
        if (Front is not null)
        {
            // he waits behind the next wall and laughs, and when it falls he has to run
            var hero = Sim.Hero;
            var wall = Place.Walls.Where(wall => wall.State == ThornWallState.Standing && wall.Def.X > hero.X).Select(wall => (float?)wall.Def.X).Min();
            var goal = MathF.Min(hero.X + _def.Thief.ChaseLead, wall + _def.Thief.ChaseWait ?? float.MaxValue);
            Thief.Lead(goal, hero.X + _def.Thief.ChaseNear, _def.Thief.Speed, HopHeight(Thief.X), Room.Width);
        }
        else
        {
            var onLedge = (Room.Ledges ?? []).Any(ledge => ledge.Y == Thief.Y && MathF.Abs(ledge.X - Thief.X) <= ledge.Width / 2);
            Thief.Step(onLedge || Thief.X > Room.Width ? Thief.Y : 0);
        }

        if (Thief is { IsRunning: true, HasBox: true } && Place.Drop(Thief.X) is { } ball)
        {
            Add(OpeningEventKind.RiceFell, ball.X, Thief.Y);
        }

        if (!ThiefHealed && Place.Def.ThiefSpot is { Flee: > 0 } spot && !Place.ThiefGone && MathF.Abs(Sim.Hero.X - spot.X) < spot.Flee)
        {
            Place.ThiefGone = true;
            Thief.RunTo(spot.X + _def.Thief.Escape, _def.Thief.Speed, ThiefPose.Hidden);
            Add(OpeningEventKind.ThiefFled, spot.X, spot.Y);
        }
    }

    /// <summary>How far she can walk to the right.</summary>
    private float RightEnd() => Place.Walls.Where(wall => wall.State == ThornWallState.Standing).Select(wall => wall.Def.X).Append(Room.Width).Min() - RoomEdge - _def.Thorns.WallHalfWidth;

    /// <summary>Over thorns on the ground he hops, and where there are ledges he runs along the highest.</summary>
    private float HopHeight(float x)
    {
        var ledge = (Room.Ledges ?? []).Where(ledge => MathF.Abs(ledge.X - x) <= ledge.Width / 2).Select(ledge => (float?)ledge.Y).Min();
        var hop = (Place.Def.Patches ?? []).Any(patch => MathF.Abs(patch.X - x) < (patch.Width / 2) + HopEdge) ? -HopTop : 0;
        return ledge ?? hop;
    }

    private void StepThorns()
    {
        var hero = Sim.Hero;
        foreach (var wall in Place.Walls)
        {
            if (wall.State == ThornWallState.Seed && hero.X >= wall.Def.GrowsAt)
            {
                wall.State = ThornWallState.Standing;
                Sim.Space.Walls.Add(wall.Body);
                Add(OpeningEventKind.WallGrew, wall.Def.X, wall.Def.Y);
            }
            else if (wall.State == ThornWallState.Standing && hero.IsCutting(wall.Box))
            {
                Cut(wall);
            }
        }

        if (hero.Health.IsDead || IsHeld)
        {
            return;
        }

        if (!Place.Withered && hero.Y > -_def.Thorns.PatchHeight && (Place.Def.Patches ?? []).Any(patch => MathF.Abs(patch.X - hero.X) < patch.Width / 2))
        {
            Hurt(_def.Thorns.Damage, hero.VelocityX > 0 ? -1 : 1);
        }

        if (Front is not null && hero.OnFloor && hero.Y == 0 && hero.X >= _def.Chase.Checkpoint)
        {
            _entryX = _def.Chase.Checkpoint;
        }

        if (Sim.Hitstop == 0 && Front?.Step(hero, _duel.Hero.Body.Width / 2) is { } damage and > 0)
        {
            Hurt(damage, 1);
            Stats.Caught++;
            Add(OpeningEventKind.Caught, hero.X);
        }
    }

    private void Cut(ThornWall wall)
    {
        var hero = Sim.Hero;
        if (hero.CutsThrough && !wall.Def.Thick)
        {
            wall.State = ThornWallState.Cut;
            Sim.Space.Walls.Remove(wall.Body);
            Sim.Freeze(_def.Thorns.CutHitstopTicks);
            Stats.WallsCut++;
            Add(OpeningEventKind.WallCut, wall.Def.X, wall.Def.Y);
        }
        else if (wall.ScratchedBy != hero.SwingId)
        {
            wall.ScratchedBy = hero.SwingId;
            Add(OpeningEventKind.WallNo, wall.Def.X, hero.Y);
        }
    }

    private void Hurt(int damage, int direction)
    {
        Sim.Hero.TakeHit(damage, true, direction, out _);
    }
}
