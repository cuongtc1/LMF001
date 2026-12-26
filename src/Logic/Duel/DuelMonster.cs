using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Enemies;

namespace LumiFeast.Logic.Duel;

public enum DuelMonsterState
{
    Appear,
    Approach,
    Windup,
    Attack,
    Recover,

    /// <summary>Its attack was parried.</summary>
    Recoil,

    /// <summary>Posture broken: helpless.</summary>
    Broken,

    /// <summary>Back on its feet, pushing the hero away.</summary>
    Shove,

    /// <summary>Beaten and hungry: out of the fight, waiting for food.</summary>
    Sitting,

    /// <summary>It got food; from now on it is a friend and not one of the monsters.</summary>
    Fed,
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

    public DuelMonster(int id, DuelMonsterDef def, float x, SeededRandom random, List<DuelEvent> events)
    {
        Id = id;
        _def = def;
        X = x;
        _random = random;
        _events = events;
        Health = new Health(def.MaxHp);
        Posture = new Posture(def.Posture);
        Enter(DuelMonsterState.Appear, def.AppearTicks);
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
    public bool IsAlive => State is not (DuelMonsterState.Sitting or DuelMonsterState.Fed or DuelMonsterState.Healed);

    public float HalfWidth => _def.Body.Width / 2;

    public DuelBox Body => DuelBox.Body(X, 0, _def.Body);

    public bool BlocksBody => State is not (DuelMonsterState.Attack or DuelMonsterState.Appear) || Move is { RushSpeed: 0 };

    /// <summary>The flash, always equally long: the sign to answer.</summary>
    public bool InCue => _cueLeft > 0 && IsAttacking;

    public bool IsRaining => State == DuelMonsterState.Attack && Move is { Rain: not null };

    public bool IsAttacking => State is DuelMonsterState.Windup or DuelMonsterState.Attack;

    /// <summary>About how many ticks until the current attack reaches the hero; null when it is not attacking.</summary>
    public int? ContactIn(DuelHero hero) => State switch
    {
        DuelMonsterState.Windup => TicksLeft + Travel(hero, Move!),
        DuelMonsterState.Attack => _struck ? 0 : Travel(hero, Move!),
        _ => null,
    };

    /// <param name="mayHitIn">May this attack, which lands in this many ticks, start now?</param>
    /// <param name="waitAt">While waiting, stay at least this far from the hero (room for the monster in front).</param>
    public void Step(DuelHero hero, AttackTurns turns, Func<DuelMoveDef, int, bool> mayHitIn, float waitAt = 0)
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

        switch (State)
        {
            case DuelMonsterState.Appear when TicksLeft == 0:
                Enter(DuelMonsterState.Approach);
                break;
            case DuelMonsterState.Approach:
                StepApproach(hero, turns, mayHitIn, waitAt);
                break;
            case DuelMonsterState.Windup:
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
            case DuelMonsterState.Recover or DuelMonsterState.Recoil or DuelMonsterState.Shove when TicksLeft == 0:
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
        var wentThrough = side != _heroSide && _heroSide != 0 && hero.IsCleanDodge;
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

    public void TakeSlash(int damage, float posture, int direction, string attackId)
    {
        var broken = State == DuelMonsterState.Broken;
        var scale = broken ? _def.Posture.BreakDamageScale : IsRaining ? Move!.Rain!.ClosedScale : 1;
        var amount = (int)MathF.Round(damage * scale);
        Health.Damage(amount);
        _jolt = direction * _def.FlinchPixels;
        _events.Add(new DuelEvent(DuelEventKind.SlashHit, X, 0, amount, Id, attackId));
        if (Health.IsDead)
        {
            var sits = _def.Sits == SitRule.Always || (_def.Sits == SitRule.FinishedWhileBroken && broken);
            Enter(sits ? DuelMonsterState.Sitting : DuelMonsterState.Healed);
            Move = null;
            _events.Add(new DuelEvent(sits ? DuelEventKind.SatDown : DuelEventKind.Healed, X, 0, 0, Id));
        }
        else
        {
            EnterPhase();
            if (!broken)
            {
                FillPosture(posture);
                LoseAir();
            }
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

    /// <summary>A friend of the hero runs into it: an opening, never the end. Unlike a slash it stops an attack.</summary>
    /// <param name="push">Speed per flinch pixel, so heavy monsters move less.</param>
    public void TakeFriendHit(int damage, float posture, int direction, float push, string attackId)
    {
        var scale = State == DuelMonsterState.Broken ? _def.Posture.BreakDamageScale : 1;
        TakeSlash(Math.Min(damage, (int)((Health.Current - 1) / scale)), posture, direction, attackId);
        _push = direction * push * _def.FlinchPixels;
        if (State is DuelMonsterState.Broken or DuelMonsterState.Shove or DuelMonsterState.Appear)
        {
            return;
        }

        _chase = false;
        Enter(DuelMonsterState.Recoil, _def.Posture.RecoilTicks);
        Move = null;
    }

    /// <summary>The sitting monster got nothing and hops off, healed all the same.</summary>
    public void Leave()
    {
        Enter(DuelMonsterState.Healed);
        _events.Add(new DuelEvent(DuelEventKind.Healed, X, 0, 0, Id));
    }

    public void Feed() => Enter(DuelMonsterState.Fed);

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
        return move.RushSpeed > 0 ? Math.Min(move.ActiveTicks, (int)(space / (move.RushSpeed * TickSeconds))) : 0;
    }

    private void StepApproach(DuelHero hero, AttackTurns turns, Func<DuelMoveDef, int, bool> mayHitIn, float waitAt)
    {
        var gap = MathF.Abs(hero.X - X);
        Facing = hero.X < X ? -1 : 1;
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

    private void Begin(DuelMoveDef move)
    {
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
        if (TicksLeft > Move!.CueTicks)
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
