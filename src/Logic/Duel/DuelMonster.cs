using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Enemies;

namespace LumiFeast.Logic.Duel;

public enum DuelMonsterState
{
    Appear,

    /// <summary>It has not seen the hero yet.</summary>
    Rest,
    Approach,
    Windup,
    Attack,
    Recover,

    /// <summary>Its attack was parried.</summary>
    Recoil,

    /// <summary>Posture broken: helpless.</summary>
    Broken,

    /// <summary>A shy monster gets away: a short squat, then a hop.</summary>
    Hop,

    /// <summary>Out of breath after its hops, or dizzy from its own seed.</summary>
    Tired,

    /// <summary>On its back after running into something.</summary>
    Toppled,

    /// <summary>Back on its feet, pushing the hero away.</summary>
    Shove,

    Healed,
}

/// <summary>
/// A monster that keeps fighting while it is hit: slashes hurt it and fill its posture, but only a parry, a full
/// posture bar, or letting the air out of a big breath stops an attack.
/// </summary>
public sealed class DuelMonster
{
    private const float TickSeconds = 1f / 60f;
    private const int MaxRepeats = 2;
    private const float KeepAwaySlack = 40;
    private const float BackOffScale = 0.6f;
    private const float PaceScale = 0.45f;
    private const int PaceTicks = 28;
    private const int LongAgo = 10000;
    private const float PushDecay = 0.88f;
    private const float ShotPush = 120;

    /// <summary>The attack id of a seed that was sent back.</summary>
    public const string ShotBackId = "shot_back";

    /// <summary>At the flash a rush may still need this many ticks on its way; from farther away it flashes later.</summary>
    private const int CueTravel = 4;

    private readonly DuelMonsterDef _def;
    private readonly SeededRandom _random;
    private readonly List<DuelEvent> _events;
    private int _cooldown;
    private int _repeats;
    private bool _struck;
    private bool _cued;
    private int _cueLeft;
    private int _heroSide;
    private bool _followingUp;
    private bool _chase;
    private float _jolt;
    private DuelMoveDef? _opener;
    private readonly Dictionary<string, int> _readyAt = [];
    private int _age;
    private float _push;
    private readonly DuelFlight? _flight;
    private int _turning;
    private readonly float _wake;
    private bool _startled;
    private int _waryUntil;

    public DuelMonster(int id, DuelMonsterDef def, float x, SeededRandom random, List<DuelEvent> events, float wake = 0)
    {
        _wake = wake;
        Id = id;
        _def = def;
        X = x;
        _random = random;
        _events = events;
        Health = new Health(def.MaxHp);
        Posture = new Posture(def.Posture);
        _flight = def.Shy is null ? null : new DuelFlight(def.Shy);
        Enter(wake > 0 ? DuelMonsterState.Rest : DuelMonsterState.Appear, def.AppearTicks);
        _cooldown = def.CooldownMinTicks / 2;
    }

    public int Id { get; }

    public DuelMonsterDef Def => _def;

    public float X { get; set; }

    public int Facing { get; private set; } = -1;

    public float VelocityX { get; private set; }

    public Health Health { get; }

    public Posture Posture { get; }

    public DuelMonsterState State { get; private set; }

    public int TicksLeft { get; private set; }

    public int StateTicks { get; private set; }

    /// <summary>The move being wound up or done.</summary>
    public DuelMoveDef? Move { get; private set; }

    public int ArmorTicks { get; private set; }

    /// <summary>0 at the start; one more for every health mark passed.</summary>
    public int Phase { get; private set; }

    /// <summary>Slashes that landed during the present breath.</summary>
    public int AirLost { get; private set; }

    /// <summary>Ticks since its last attack could still land.</summary>
    public int SinceContact { get; private set; } = LongAgo;

    /// <summary>Still in the fight.</summary>
    public bool IsAlive => State != DuelMonsterState.Healed;

    public float HalfWidth => _def.Body.Width / 2;

    public DuelBox Body => DuelBox.Body(X, 0, _def.Body);

    /// <summary>How high the picture is during a hop; the body stays where the sword can reach it.</summary>
    public float HopHeight => State == DuelMonsterState.Hop ? _flight!.Height(StateTicks) * _def.Shy!.Height : 0;

    public bool BlocksBody => State is not (DuelMonsterState.Attack or DuelMonsterState.Appear or DuelMonsterState.Hop) || Move is { RushSpeed: 0 };

    /// <summary>The flash, always equally long: the sign to answer.</summary>
    public bool InCue => _cueLeft > 0 && IsAttacking;

    public bool IsRaining => State == DuelMonsterState.Attack && Move is { Rain: not null };

    public bool IsAttacking => State is DuelMonsterState.Windup or DuelMonsterState.Attack;

    /// <summary>A charge that is past the hero: from now on it can only run into something else.</summary>
    public bool IsRunningOut(DuelHero hero) => State == DuelMonsterState.Attack && Move is { ToppleTicks: > 0 } && (_struck || Math.Sign(hero.X - X) != Facing);

    /// <summary>About how many ticks until the current attack reaches the hero; null when it is not attacking.</summary>
    public int? ContactIn(DuelHero hero) => State switch
    {
        DuelMonsterState.Windup => TicksLeft + Travel(hero, Move!),
        DuelMonsterState.Attack => _struck ? 0 : Travel(hero, Move!),
        _ => null,
    };

    /// <param name="mayHitIn">May this attack, which lands in this many ticks, start now?</param>
    /// <param name="waitAt">While waiting, stay at least this far from the hero (room for the monster in front).</param>
    /// <param name="width">Length of the floor.</param>
    public void Step(DuelHero hero, AttackTurns turns, Func<DuelMoveDef, int, bool> mayHitIn, float waitAt, float width)
    {
        SinceContact++;
        if (!IsAlive)
        {
            turns.Release(this); // its turn goes to the others
            return;
        }

        StateTicks++;
        TicksLeft = Math.Max(0, TicksLeft - 1);
        ArmorTicks = Math.Max(0, ArmorTicks - 1);
        _cooldown = Math.Max(0, _cooldown - 1);
        _cueLeft = Math.Max(0, _cueLeft - 1);
        _age++;
        VelocityX = 0;
        if (State != DuelMonsterState.Broken)
        {
            Posture.Step();
        }

        if (_startled && State is not (DuelMonsterState.Broken or DuelMonsterState.Toppled or DuelMonsterState.Shove or DuelMonsterState.Hop))
        {
            _flight!.CatchBreath();
            HopAway(hero, width); // thrown back, a shy one is gone before the next slash, and wide awake again
        }

        _startled = false;
        switch (State)
        {
            case DuelMonsterState.Appear when TicksLeft == 0:
                Enter(DuelMonsterState.Approach);
                break;
            case DuelMonsterState.Rest when MathF.Abs(hero.X - X) <= _wake:
                Notice();
                break;
            case DuelMonsterState.Approach:
                StepApproach(hero, turns, mayHitIn, waitAt, width);
                break;
            case DuelMonsterState.Windup:
                if (_flight is not null && MathF.Abs(hero.X - X) < _def.Shy!.PanicRange)
                {
                    HopAway(hero, width);
                    break;
                }

                StepWindup(hero);
                break;
            case DuelMonsterState.Attack:
                VelocityX = Facing * Move!.RushSpeed;
                SinceContact = 0;
                StepCue(hero);
                if (Move.Rain is { } rain)
                {
                    hero.StandInRain(rain);
                }

                if (TicksLeft == 0)
                {
                    Recover(hero);
                }

                break;
            case DuelMonsterState.Hop:
                VelocityX = _flight!.VelocityX(StateTicks);
                if (TicksLeft == 0)
                {
                    EndHop();
                }

                break;
            case DuelMonsterState.Recover or DuelMonsterState.Recoil or DuelMonsterState.Shove or DuelMonsterState.Tired or DuelMonsterState.Toppled when TicksLeft == 0:
                Move = null;
                _cooldown = _chase ? 0 : _random.NextInt(_def.CooldownMinTicks, _def.CooldownMaxTicks + 1);
                _followingUp = _chase;
                _chase = false;
                Enter(DuelMonsterState.Approach);
                break;
            case DuelMonsterState.Broken when TicksLeft == 0:
                Posture.Clear();
                ArmorTicks = _def.Posture.ArmorTicks;
                Enter(DuelMonsterState.Shove, _def.Posture.ShoveTicks);
                _events.Add(new DuelEvent(DuelEventKind.Shove, X, 0, 0, Id));
                if (MathF.Abs(hero.X - X) <= _def.Posture.ShoveRange)
                {
                    hero.Shove(hero.X < X ? -1 : 1, _def.Posture.ShoveSpeed, _def.Posture.ShoveTicks);
                }

                break;
        }

        if (State is not (DuelMonsterState.Windup or DuelMonsterState.Attack))
        {
            turns.Release(this);
        }

        X += ((VelocityX + _push) * TickSeconds) + _jolt;
        _push *= PushDecay;
        _jolt = 0;
    }

    /// <summary>The live attack against the hero. Each attack lands once.</summary>
    /// <returns>Freeze ticks when it touched the hero.</returns>
    public int StepBlade(DuelHero hero, DuelHeroDef heroDef)
    {
        var side = Math.Sign(hero.X - X);
        var wentThrough = side != _heroSide && _heroSide != 0 && hero.IsCleanDodge && hero.Y > -_def.Body.Height; // high over it is not through it
        _heroSide = side;
        if (wentThrough && !_struck && InCue && Move is { Red: false })
        {
            return Dodged(hero, heroDef); // through it during the flash counts, however quick the hand was
        }

        if (State != DuelMonsterState.Attack || _struck || !DuelBox.Attack(X, 0, Facing, Move!.Hitbox).Overlaps(hero.Body))
        {
            return 0;
        }

        var direction = Move.RushSpeed > 0 ? Facing : hero.X < X ? -1 : 1;
        var damage = DamageCalculator.Compute(_def.Attack, Move.DamageMultiplier, 0);
        var result = hero.TakeHit(damage, Move.Red, direction, out var landed);
        if (!landed)
        {
            if (Move.Red || !hero.IsCleanDodge)
            {
                return 0; // dodged this tick; the attack goes on
            }

            return Dodged(hero, heroDef);
        }

        _struck = true;
        var hitstop = Move.HitstopTicks;
        if (result == GuardResult.Perfect)
        {
            _events.Add(new DuelEvent(DuelEventKind.Parried, hero.X, hero.Y, 0, Id));
            hitstop = heroDef.Guard.PerfectHitstopTicks;
            Enter(DuelMonsterState.Recoil, _def.Posture.RecoilTicks);
            FillPosture(_def.Posture.ParryGain);
        }
        else if (Move.StopsOnHit)
        {
            Recover(hero);
        }

        return hitstop;
    }

    private int Dodged(DuelHero hero, DuelHeroDef heroDef)
    {
        _struck = true;
        hero.CleanDodge();
        _events.Add(new DuelEvent(DuelEventKind.CleanDodge, hero.X, hero.Y, 0, Id, Move!.Id));
        FillPosture(_def.Posture.DodgeGain);
        return heroDef.Dodge.CleanHitstopTicks;
    }

    /// <summary>The same strong slash over and over: the second time it waits for it.</summary>
    /// <returns>True when the slash is lost.</returns>
    public bool Outwits(DuelHero hero, string attackId)
    {
        if (_def.Wary is not { } wary || attackId != wary.Attack)
        {
            return false;
        }

        var knew = _age < _waryUntil && State is (DuelMonsterState.Approach or DuelMonsterState.Windup or DuelMonsterState.Attack or DuelMonsterState.Hop);
        _waryUntil = _age + wary.Ticks;
        if (!knew)
        {
            return false;
        }

        _events.Add(new DuelEvent(DuelEventKind.Outwitted, X, 0, 0, Id));
        hero.TakeHit(DamageCalculator.Compute(_def.Attack, wary.AnswerScale, 0), true, hero.X < X ? -1 : 1, out _);
        return true;
    }

    public void TakeSlash(int damage, float posture, int direction, string attackId)
    {
        var broken = State == DuelMonsterState.Broken;
        var scale = broken ? _def.Posture.BreakDamageScale : IsRaining ? Move!.Rain!.ClosedScale : 1;
        var bark = _def.Bark is { } hard && direction == -Facing && State is not (DuelMonsterState.Broken or DuelMonsterState.Recoil);
        if (bark)
        {
            scale *= _def.Bark!.FrontScale;
            posture = 0;
            _events.Add(new DuelEvent(DuelEventKind.FrontHit, X, 0, 0, Id));
        }

        var amount = (int)MathF.Round(damage * scale);
        Health.Damage(amount);
        _jolt = direction * _def.FlinchPixels;
        _events.Add(new DuelEvent(DuelEventKind.SlashHit, X, 0, amount, Id, attackId));
        if (Health.IsDead)
        {
            Enter(DuelMonsterState.Healed);
            Move = null;
            _events.Add(new DuelEvent(DuelEventKind.Healed, X, 0, 0, Id));
        }
        else
        {
            if (State == DuelMonsterState.Rest)
            {
                Notice();
            }

            EnterPhase();
            if (!broken)
            {
                FillPosture(posture);
                LoseAir();
            }
        }
    }

    private void Notice()
    {
        Enter(DuelMonsterState.Approach);
        _events.Add(new DuelEvent(DuelEventKind.Noticed, X, 0, 0, Id));
    }

    /// <summary>A strong slash throws it back; a light one also loses its attack.</summary>
    /// <param name="speed">With the direction as its sign.</param>
    public void Knock(float speed)
    {
        if (!IsAlive || speed == 0 || _def.KnockScale == 0)
        {
            return;
        }

        _push = speed * _def.KnockScale;
        _startled = _flight is not null && !IsAttacking; // what he has begun he ends: hits from a dash must not keep him from ever striking
        if (_def.Light && State is not (DuelMonsterState.Broken or DuelMonsterState.Toppled or DuelMonsterState.Shove))
        {
            Enter(DuelMonsterState.Recoil, _def.Posture.RecoilTicks);
            Move = null;
        }
    }

    private void EnterPhase()
    {
        var phase = _def.Phases?.Count(item => Health.Current <= Health.Max * item.HpShare) ?? 0;
        if (phase > Phase)
        {
            Phase = phase;
            _opener = Find(_def.Phases![phase - 1].Opener);
            _events.Add(new DuelEvent(DuelEventKind.Phase, X, 0, phase, Id));
        }
    }

    private void LoseAir()
    {
        if (State != DuelMonsterState.Windup || Move is not { Breath: { } breath })
        {
            return;
        }

        AirLost++;
        if (AirLost < breath.Slashes)
        {
            _events.Add(new DuelEvent(DuelEventKind.AirOut, X, 0, breath.Slashes - AirLost, Id));
            return;
        }

        _events.Add(new DuelEvent(DuelEventKind.Deflated, X, 0, 0, Id));
        Enter(DuelMonsterState.Recoil, breath.StumbleTicks);
        FillPosture(breath.Posture);
    }

    /// <summary>A friend of the hero runs into it: an opening, never the end.</summary>
    /// <param name="push">Speed per flinch pixel, so heavy monsters move less.</param>
    /// <param name="stops">Unlike a slash it stops an attack; never that of a boss, and it never ends a longer opening early.</param>
    public void TakeFriendHit(int damage, float posture, int direction, float push, bool stops, string attackId)
    {
        var scale = State == DuelMonsterState.Broken ? _def.Posture.BreakDamageScale : 1;
        TakeSlash(Math.Min(damage, (int)((Health.Current - 1) / scale)), posture, direction, attackId);
        var open = State is DuelMonsterState.Toppled or DuelMonsterState.Tired or DuelMonsterState.Recover or DuelMonsterState.Recoil && TicksLeft >= _def.Posture.RecoilTicks;
        if (!stops || open || State is DuelMonsterState.Broken or DuelMonsterState.Shove or DuelMonsterState.Appear)
        {
            return;
        }

        _push = direction * push * _def.FlinchPixels;
        _chase = false;
        Enter(DuelMonsterState.Recoil, _def.Posture.RecoilTicks);
        Move = null;
    }

    /// <summary>A seed the sword sent back. It hurts whoever it meets; the one who spat it is dizzy too.</summary>
    public void TakeShotBack(DuelShotDef shot, int direction)
    {
        TakeSlash(shot.BackDamage, shot.BackPosture, direction, ShotBackId);
        _push = direction * ShotPush * _def.FlinchPixels;
        if (IsAlive && _flight is not null && State is not (DuelMonsterState.Broken or DuelMonsterState.Shove))
        {
            Enter(DuelMonsterState.Tired, shot.TiredTicks);
            Move = null;
        }
    }

    /// <summary>Another one of its kind starts a move that is danced together.</summary>
    public void Join(DuelMoveDef move)
    {
        _cooldown = 0;
        _opener ??= move;
    }

    /// <summary>The edge of the room stopped it.</summary>
    public void MeetWall()
    {
        if (State == DuelMonsterState.Attack && Move is { ToppleTicks: > 0 })
        {
            Topple(Move.ToppleTicks);
        }
    }

    public void Topple(int ticks)
    {
        _chase = false;
        Enter(DuelMonsterState.Toppled, ticks);
        Move = null;
        _events.Add(new DuelEvent(DuelEventKind.Toppled, X, 0, 0, Id));
        FillPosture(_def.Posture.DodgeGain);
    }

    private void FillPosture(float amount)
    {
        if (ArmorTicks > 0 || State == DuelMonsterState.Shove || !Posture.Add(amount))
        {
            return;
        }

        _chase = false;
        Enter(DuelMonsterState.Broken, _def.Posture.BreakTicks);
        Move = null;
        _events.Add(new DuelEvent(DuelEventKind.Broken, X, 0, 0, Id));
    }

    private int Travel(DuelHero hero, DuelMoveDef move)
    {
        var body = hero.Body;
        var space = MathF.Max(0, MathF.Abs(hero.X - X) - ((body.Right - body.Left) / 2) - move.Hitbox.X - move.Hitbox.Width);
        if (move.Shot is { } shot)
        {
            return (int)(MathF.Max(0, space - HalfWidth - shot.Radius) / (shot.Speed * TickSeconds));
        }

        return move.RushSpeed > 0 ? Math.Min(move.ActiveTicks, (int)(space / (move.RushSpeed * TickSeconds))) : 0;
    }

    private void StepApproach(DuelHero hero, AttackTurns turns, Func<DuelMoveDef, int, bool> mayHitIn, float waitAt, float width)
    {
        var gap = MathF.Abs(hero.X - X);
        var side = hero.X < X ? -1 : 1;
        if (_flight is not null && gap < _def.Shy!.Range)
        {
            HopAway(hero, width);
            return;
        }

        if (!Turn(side))
        {
            return;
        }

        var move = _cooldown == 0 ? Pick(gap) : null;
        if (move is not null && turns.MayAttack(this) && mayHitIn(move, move.WindupTicks + Travel(hero, move)))
        {
            turns.Take(this);
            _repeats = move == LastMove ? _repeats + 1 : 1;
            LastMove = move;
            _opener = move == _opener ? null : _opener;
            Begin(move);
            return;
        }

        // waiting for its own cooldown, or for the other monster to finish
        var waiting = _cooldown > 0 || move is not null;
        var wanted = waiting ? Math.Max(_def.KeepAway, waitAt) : 0;
        if (gap > wanted + KeepAwaySlack)
        {
            VelocityX = Facing * _def.WalkSpeed;
        }
        else if (gap < wanted - KeepAwaySlack)
        {
            VelocityX = -Facing * _def.WalkSpeed * BackOffScale;
        }
        else if (waiting)
        {
            // pacing: a monster that waits is awake, not a statue
            VelocityX = (StateTicks / PaceTicks % 2 == 0 ? Facing : -Facing) * _def.WalkSpeed * PaceScale;
        }
    }

    /// <summary>Most monsters look at the hero at once; one with bark takes its time, and that is when its back is open.</summary>
    /// <returns>True when it faces the hero.</returns>
    private bool Turn(int side)
    {
        _turning = Facing == side ? 0 : _turning + 1;
        if (_turning <= (_def.Bark?.TurnTicks ?? 0))
        {
            return Facing == side;
        }

        Facing = side;
        _turning = 0;
        return true;
    }

    private void HopAway(DuelHero hero, float width)
    {
        var side = hero.X < X ? -1 : 1;
        Facing = side;
        _flight!.Begin(-side, MathF.Abs(hero.X - X), side > 0 ? X - HalfWidth : width - X - HalfWidth);
        Enter(DuelMonsterState.Hop, _flight.TotalTicks);
        Move = null;
        _events.Add(new DuelEvent(DuelEventKind.Hopped, X, 0, 0, Id));
    }

    private void EndHop()
    {
        if (!_flight!.IsSpent)
        {
            _cooldown = 0; // far enough away for a moment: spit at once
            Enter(DuelMonsterState.Approach);
            return;
        }

        _flight.CatchBreath();
        Enter(DuelMonsterState.Tired, _def.Shy!.TiredTicks);
        _events.Add(new DuelEvent(DuelEventKind.Tired, X, 0, 0, Id));
    }

    private void Begin(DuelMoveDef move)
    {
        _flight?.CatchBreath();
        Move = move;
        _struck = false;
        _cued = false;
        _cueLeft = 0;
        AirLost = 0;
        Enter(DuelMonsterState.Windup, move.WindupTicks);
        if (move.RestTicks > 0)
        {
            _readyAt[move.Id] = _age + move.RestTicks;
        }

        if (move.Breath is not null)
        {
            _events.Add(new DuelEvent(DuelEventKind.Breath, X, 0, 0, Id));
        }
        else if (move.Rain is not null)
        {
            _events.Add(new DuelEvent(DuelEventKind.RainWarning, X, 0, 0, Id));
        }
    }

    private DuelMoveDef? LastMove { get; set; }

    private DuelMoveDef? Find(string id) => _def.Moves.FirstOrDefault(move => move.Id == id);

    private DuelMoveDef? Pick(float gap)
    {
        if (_opener is not null)
        {
            return gap <= _opener.MaxRange ? _opener : null; // too far: walk there first
        }

        var options = _def.Moves.Where(move => Phase >= move.FromPhase && gap >= move.MinRange && gap <= move.MaxRange && _age >= _readyAt.GetValueOrDefault(move.Id)).ToList();
        if (options.Count > 1 && _repeats >= MaxRepeats)
        {
            options.Remove(LastMove!);
        }

        var roll = (float)_random.NextDouble() * options.Sum(move => move.Weight);
        foreach (var move in options)
        {
            roll -= move.Weight;
            if (roll < 0)
            {
                return move;
            }
        }

        return options.LastOrDefault();
    }

    /// <summary>The flash is the promise: from then on the monster keeps its side.</summary>
    private void StepWindup(DuelHero hero)
    {
        if (TicksLeft > Move!.CueTicks && _def.Bark is null)
        {
            Facing = hero.X < X ? -1 : 1;
        }

        StepCue(hero);
        if (TicksLeft == Move.Stomp?.FlightTicks)
        {
            _events.Add(new DuelEvent(DuelEventKind.Leap, X, 0, 0, Id));
        }

        if (TicksLeft == 0)
        {
            _events.Add(new DuelEvent(DuelEventKind.Rush, X, 0, Move.Red ? 1 : 0, Id, Move.Id));
            Enter(DuelMonsterState.Attack, Move.ActiveTicks);
            if (Move.Stomp is not null)
            {
                _events.Add(new DuelEvent(DuelEventKind.Stomp, X, 0, 0, Id));
            }
            else if (Move.Rain is not null)
            {
                _events.Add(new DuelEvent(DuelEventKind.RainStarted, X, 0, Move.ActiveTicks, Id));
            }
        }
    }

    /// <summary>The flash comes the same time before the contact, not before the start: a charge from far away flashes on its way.</summary>
    private void StepCue(DuelHero hero)
    {
        var tooEarly = State == DuelMonsterState.Windup && TicksLeft > Move!.CueTicks;
        var behind = State == DuelMonsterState.Attack && Math.Sign(hero.X - X) != Facing;
        if (_cued || _struck || !Move!.Flashes || tooEarly || behind || ContactIn(hero) > Move!.CueTicks + CueTravel)
        {
            return;
        }

        _cued = true;
        _cueLeft = Move.CueTicks + 1;
        _events.Add(new DuelEvent(DuelEventKind.Cue, X, 0, Move.Red ? 1 : 0, Id, Move.Id));
    }

    /// <summary>Running away in front of the monster costs the turn; going through it earns the whole recovery.</summary>
    private void Recover(DuelHero hero)
    {
        if (Phase >= Move!.ThenFromPhase && Move.Then is { } then && Find(then) is { } second)
        {
            Begin(second);
            return;
        }

        if (Move.Slam)
        {
            _events.Add(new DuelEvent(DuelEventKind.Slammed, X, 0, 0, Id, Move.Id));
        }

        _chase = Move.FollowsUp && !_struck && !_followingUp && Math.Sign(hero.X - X) == Facing;
        Enter(DuelMonsterState.Recover, _chase ? _def.Posture.FollowUpRecoveryTicks : Move.RecoveryTicks);
    }

    private void Enter(DuelMonsterState state, int ticks = 0)
    {
        if (IsRaining)
        {
            _events.Add(new DuelEvent(DuelEventKind.RainEnded, X, 0, 0, Id)); // also when it was broken or healed
        }

        State = state;
        TicksLeft = ticks;
        StateTicks = 0;
    }
}
