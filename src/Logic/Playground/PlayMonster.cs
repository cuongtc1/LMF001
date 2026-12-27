using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Logic.Playground;

public enum PlayMonsterState
{
    /// <summary>Rises out of the ground; nothing touches it yet.</summary>
    Appear,
    Walk,
    Windup,
    Attack,
    Recover,

    /// <summary>Hit, but its feet stay on the floor.</summary>
    Reel,

    /// <summary>In the air after a hit: it knocks over whatever it meets.</summary>
    Thrown,

    /// <summary>On its back.</summary>
    Lying,

    /// <summary>The last throw. It bursts at the first floor or wall and is healed.</summary>
    Gone,
    Healed,
}

/// <summary>A small monster with weight: it stands on floors and ledges, falls off them and flies when it is hit.</summary>
public sealed class PlayMonster
{
    /// <summary>The throw id of a push that knocks nobody else over.</summary>
    public const int Harmless = 0;

    private const float TickSeconds = 1f / 60f;

    private readonly PlayRulesDef _rules;
    private readonly DuelSpace _space;
    private readonly SeededRandom _random;
    private readonly List<PlayEvent> _events;
    private int _stun;
    private int _rest;
    private bool _bounced;

    public PlayMonster(int id, PlayMonsterDef def, PlayRulesDef rules, DuelSpace space, SeededRandom random, List<PlayEvent> events, float x, float y)
    {
        Id = id;
        Def = def;
        _rules = rules;
        _space = space;
        _random = random;
        _events = events;
        Health = new Health(def.MaxHp);
        X = x;
        Y = space.FloorBelow(x, y);
        Facing = random.NextInt(0, 2) == 0 ? 1 : -1;
        _rest = Rest();
    }

    public int Id { get; }

    public PlayMonsterDef Def { get; }

    public Health Health { get; }

    public float X { get; private set; }

    public float Y { get; private set; }

    public float VelocityX { get; private set; }

    public float VelocityY { get; private set; }

    public int Facing { get; private set; }

    public bool OnFloor { get; private set; } = true;

    public PlayMonsterState State { get; private set; }

    public int StateTicks { get; private set; }

    public DuelBox Body => DuelBox.Body(X, Y, Def.Body);

    /// <summary>Part of the fight. A monster on its last flight is not, but it still knocks others over.</summary>
    public bool IsAlive => State is not (PlayMonsterState.Gone or PlayMonsterState.Healed);

    public bool CanBeHit => State is not (PlayMonsterState.Appear or PlayMonsterState.Gone or PlayMonsterState.Healed);

    public bool IsAttacking => State is PlayMonsterState.Windup or PlayMonsterState.Attack;

    /// <summary>In the middle of a run that a light slash does not stop: throw it, dash through it, or jump on its back.</summary>
    public bool IsSteady => State == PlayMonsterState.Attack && Def.Move.Steady;

    public bool InCue => State == PlayMonsterState.Windup && StateTicks >= Def.Move.WindupTicks - Def.Move.CueTicks;

    public float Speed => MathF.Sqrt((VelocityX * VelocityX) + (VelocityY * VelocityY));

    /// <summary>It flies fast enough to knock others over. Only the player's throws do: monsters alone would clear the garden by themselves.</summary>
    public bool IsMissile => ThrowId != Harmless && State is (PlayMonsterState.Thrown or PlayMonsterState.Gone) && Speed >= _rules.ThrowSpeed;

    /// <summary>The throw it belongs to: those who fly because of each other never meet twice.</summary>
    public int ThrowId { get; private set; }

    /// <summary>How many others this throw has knocked over.</summary>
    public int ThrowCount { get; set; }

    /// <summary>The attack touched her already.</summary>
    public bool HasStruck { get; set; }

    public bool MayStart(PlayHero hero, float gapX) => State == PlayMonsterState.Walk && OnFloor && _rest <= 0
        && gapX <= Def.Move.Reach && MathF.Abs(hero.Y - Y) <= Def.Move.ReachUp;

    /// <param name="ring">So far from her it waits for its turn.</param>
    /// <param name="near">She is close enough to be noticed.</param>
    public void Step(PlayHero hero, float ring, bool near)
    {
        StateTicks++;
        _rest = Math.Max(0, _rest - 1);
        switch (State)
        {
            case PlayMonsterState.Appear when StateTicks >= Def.AppearTicks:
                Go(PlayMonsterState.Walk);
                break;
            case PlayMonsterState.Walk:
                Walk(hero, ring, near);
                break;
            case PlayMonsterState.Windup:
                VelocityX = 0;
                StepWindup();
                break;
            case PlayMonsterState.Attack:
                StepAttack();
                break;
            case PlayMonsterState.Recover:
                VelocityX = OnFloor ? 0 : VelocityX;
                if (StateTicks >= Def.Move.RecoverTicks)
                {
                    Go(PlayMonsterState.Walk);
                }

                break;
            case PlayMonsterState.Reel:
                VelocityX *= _rules.SlideDecay;
                if (StateTicks >= _stun)
                {
                    Go(PlayMonsterState.Walk);
                }

                break;
            case PlayMonsterState.Lying:
                VelocityX *= _rules.SlideDecay;
                if (StateTicks >= _rules.DownTicks)
                {
                    Go(PlayMonsterState.Walk);
                }

                break;
            case PlayMonsterState.Gone when StateTicks >= _rules.GoneTicks:
                BecomeFriendly();
                break;
        }

        if (State != PlayMonsterState.Healed)
        {
            Move();
        }
    }

    public void StartAttack(PlayHero hero)
    {
        Facing = hero.X < X ? -1 : 1;
        Go(PlayMonsterState.Windup);
    }

    /// <summary>A hit without a throw: pushed back on the floor, or held where it is in the air.</summary>
    public void Push(int damage, float speed, float lift, int stun, int throwId)
    {
        if (Hurt(damage, speed, throwId))
        {
            return;
        }

        if (IsSteady)
        {
            return;
        }

        VelocityX = speed;
        if (OnFloor && lift == 0)
        {
            _stun = stun;
            Go(PlayMonsterState.Reel);
            return;
        }

        VelocityY = -lift;
        Fly(PlayMonsterState.Thrown, throwId);
    }

    public void Throw(int damage, float speed, float speedY, int throwId)
    {
        if (Hurt(damage, speed, throwId))
        {
            return;
        }

        (VelocityX, VelocityY) = (speed, speedY);
        Fly(PlayMonsterState.Thrown, throwId);
    }

    /// <summary>The thrower loses some of its speed to the one it met.</summary>
    public void SlowDown(float share)
    {
        VelocityX *= share;
        VelocityY *= share;
    }

    private bool Hurt(int damage, float direction, int throwId)
    {
        Health.Damage(damage);
        Facing = direction == 0 ? Facing : -Math.Sign(direction);
        if (!Health.IsDead)
        {
            return false;
        }

        var side = direction == 0 ? -Facing : Math.Sign(direction);
        VelocityX = side * Math.Max(MathF.Abs(direction), _rules.GoneSpeed);
        VelocityY = -_rules.GoneSpeed * 0.75f;
        Fly(PlayMonsterState.Gone, throwId);
        _events.Add(new PlayEvent(PlayEventKind.LastHit, X, Y, 0, Id, Def.Id));
        return true;
    }

    private void Fly(PlayMonsterState state, int throwId)
    {
        OnFloor = false;
        _bounced = false;
        ThrowId = throwId;
        ThrowCount = 0;
        Go(state);
    }

    private void Go(PlayMonsterState state)
    {
        State = state;
        StateTicks = 0;
    }

    private void BecomeFriendly()
    {
        Go(PlayMonsterState.Healed);
        (VelocityX, VelocityY) = (0, 0);
        _events.Add(new PlayEvent(PlayEventKind.Healed, X, Y, 0, Id, Def.Id));
    }

    private void Walk(PlayHero hero, float ring, bool near)
    {
        if (!OnFloor)
        {
            return;
        }

        if (!near)
        {
            VelocityX = 0;
            return;
        }

        var gap = hero.X - X;
        Facing = gap == 0 ? Facing : Math.Sign(gap);
        var wish = MathF.Abs(gap) > ring + 30 ? Math.Sign(gap) : MathF.Abs(gap) < ring - 30 ? -Math.Sign(gap) : 0;
        VelocityX = wish * Def.WalkSpeed * (wish == Facing ? 1 : 0.6f);
        if (wish != 0 && _space.FloorBelow(X + (wish * ((Def.Body.Width / 2) + 12)), Y) > Y)
        {
            VelocityX = 0; // it does not walk off its ledge
        }
    }

    /// <summary>Walkers do not stand inside each other.</summary>
    public void MakeRoom(PlayMonster other)
    {
        var room = (Def.Body.Width + other.Def.Body.Width) / 2;
        var gap = X - other.X;
        if (this == other || State != PlayMonsterState.Walk || !OnFloor || !other.OnFloor || other.Y != Y || MathF.Abs(gap) >= room)
        {
            return;
        }

        var side = gap == 0 ? Math.Sign(Id - other.Id) : Math.Sign(gap);
        var x = X + (side * _rules.RoomSpeed * TickSeconds * (1 - (MathF.Abs(gap) / room)));
        if (_space.FloorBelow(x + (side * Def.Body.Width / 2), Y) <= Y && x > Def.Body.Width / 2 && x < _space.Width - (Def.Body.Width / 2))
        {
            X = x;
        }
    }

    private void StepWindup()
    {
        if (StateTicks == Def.Move.WindupTicks - Def.Move.CueTicks)
        {
            _events.Add(new PlayEvent(PlayEventKind.Cue, X, Y, 0, Id, Def.Id));
        }

        if (StateTicks < Def.Move.WindupTicks)
        {
            return;
        }

        HasStruck = false;
        Go(PlayMonsterState.Attack);
        VelocityX = Facing * Def.Move.Speed;
        if (Def.Move.Hop > 0)
        {
            VelocityY = -Def.Move.Hop;
            OnFloor = false;
        }

        _events.Add(new PlayEvent(PlayEventKind.Attack, X, Y, 0, Id, Def.Id));
    }

    private void StepAttack()
    {
        if (Def.Move.Kind == PlayMoveKind.Charge)
        {
            VelocityX = Facing * Def.Move.Speed;
        }

        if (StateTicks >= Def.Move.ActiveTicks && (OnFloor || Def.Move.Kind != PlayMoveKind.Lunge))
        {
            _rest = Rest();
            Go(PlayMonsterState.Recover);
        }
    }

    private int Rest() => _random.NextInt(Def.Move.RestMin, Def.Move.RestMax + 1);

    private void Move()
    {
        var half = Def.Body.Width / 2;
        X += VelocityX * TickSeconds;
        var inside = Math.Clamp(X, half, _space.Width - half);
        if (inside != X)
        {
            X = inside;
            MeetWall();
        }

        if (OnFloor)
        {
            if (_space.FloorBelow(X, Y) > Y)
            {
                OnFloor = false; // pushed over the edge, or a charge that did not stop
                VelocityY = 0;
            }

            return;
        }

        var floor = _space.FloorBelow(X, Y);
        VelocityY = Math.Min(VelocityY + (_rules.Gravity * TickSeconds), _rules.MaxFallSpeed);
        Y += VelocityY * TickSeconds;
        if (Y < floor || VelocityY < 0)
        {
            return;
        }

        Y = floor;
        MeetFloor();
    }

    private void MeetWall()
    {
        if (State == PlayMonsterState.Gone)
        {
            BecomeFriendly();
            return;
        }

        if (State == PlayMonsterState.Thrown)
        {
            _events.Add(new PlayEvent(PlayEventKind.Thud, X, Y, (int)Speed, Id, Def.Id));
            VelocityX *= -_rules.WallBounce;
            return;
        }

        VelocityX = 0;
    }

    private void MeetFloor()
    {
        if (State == PlayMonsterState.Gone)
        {
            BecomeFriendly();
            return;
        }

        if (State == PlayMonsterState.Thrown)
        {
            _events.Add(new PlayEvent(PlayEventKind.Thud, X, Y, (int)Speed, Id, Def.Id));
            if (!_bounced && VelocityY >= _rules.FloorBounceFrom)
            {
                _bounced = true;
                VelocityY *= -_rules.FloorBounce;
                return;
            }

            Go(PlayMonsterState.Lying);
        }

        OnFloor = true;
        VelocityY = 0;
    }
}
