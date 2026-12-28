using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Player;

namespace LumiFeast.Logic.Duel;

/// <summary>
/// The player's side of the combat test. Z Z Z are short heavy slashes, X parries or blocks, a dash dodges through
/// bodies. A dash, a guard or a jump cancels any slash except while the blade is live.
/// </summary>
public sealed class DuelHero
{
    private const float TickSeconds = 1f / 60f;
    private const int LatePressTicks = 12;
    private const int LandingSlashTicks = 8;

    private readonly DuelHeroDef _def;
    private readonly DuelArenaDef _arena;
    private readonly DuelSpace _space;
    private readonly AttackSetDef _attacks;
    private readonly List<DuelEvent> _events;
    private readonly PlayerMotor _motor;
    private readonly ComboRunner _combo;
    private readonly HashSet<int> _hitThisSwing = [];
    private readonly Dictionary<int, int> _sideAtStart = [];
    private int _swing = -1;
    private int _dashBuffer;
    private int _guardBuffer;
    private int _jumpBuffer;
    private int _airSlash;
    private int _calm;
    private int _stun;
    private int _safe;
    private int _guardHit;
    private float _push;
    private bool _passWanted;
    private bool _passNext;
    private float _passLunge;
    private int _faceTo;
    private int _heldWhenPassed;
    private bool _hurtUnguarded;
    private int _caught;
    private int _loadLeft;
    private int _exposed;
    private int _answer;
    private int _dashCut;
    private int _bounces;
    private int _charge;
    private bool _outOfDash;

    public DuelHero(DuelHeroDef def, DuelArenaDef arena, DuelSpace space, AttackSetDef attacks, List<DuelEvent> events, float x, int facing)
    {
        _def = def;
        _arena = arena;
        _space = space;
        _attacks = attacks;
        _events = events;
        _motor = new PlayerMotor(def.Movement);
        _combo = new ComboRunner(attacks, def.AttackBufferTicks);
        Guard = new ParryGuard(def.Guard);
        Health = new Health(def.MaxHp);
        X = x;
        _motor.Face(facing);
    }

    public float X { get; private set; }

    /// <summary>Height of the feet; 0 is the floor and up is negative.</summary>
    public float Y { get; private set; }

    public int Facing => _motor.Facing;

    public float VelocityX => _motor.VelocityX;

    public float VelocityY => _motor.VelocityY;

    public Health Health { get; }

    public ParryGuard Guard { get; }

    /// <summary>X can parry (key 4 of the combat test). Off, X is held like an umbrella and needs no timing.</summary>
    public bool GuardAllowed { get; set; } = true;

    /// <summary>The <see cref="SwordTechniques"/> she knows. The run keeps them; a new fight has a new hero.</summary>
    public IReadOnlyCollection<string> Techniques { get; set; } = [];

    /// <summary>The sword waits over her head while Z is down.</summary>
    public bool IsCharging => _combo.IsHeld;

    /// <summary>How full the slash is, also while it falls.</summary>
    public float ChargeShare => Math.Min(1, _charge / (float)_def.Techniques.ChargeTicks);

    public AttackDef? Attack => _combo.Current;

    public AttackPhase Phase => _combo.Phase;

    public int AttackTick => _combo.Tick;

    public float AttackProgress => _combo.Progress;

    public int SwingId => _combo.SwingId;

    /// <summary>Feet on the floor or on a ledge.</summary>
    public bool OnFloor { get; private set; } = true;

    public bool IsDashing => _motor.IsDashing;

    /// <summary>Ticks since the dash started, from 1.</summary>
    public int DashTick { get; private set; }

    public bool IsStunned => _stun > 0;

    public bool IsBlinking => _safe > 0;

    public bool GuardHit => _guardHit > 0;

    /// <summary>1 while the next slash is a big one; grows while the guard catches a blue attack.</summary>
    public float LoadShare => _loadLeft > 0 ? 1 : _caught / (float)_def.Load.CatchTicks;

    public bool IsLoaded => _loadLeft > 0;

    /// <summary>The big slash is under way.</summary>
    public bool IsReleasing => Attack?.Id == _def.Load.Attack;

    public bool CanDash => !IsStunned && !BladeLive && _motor.CanDash(OnFloor);

    public DuelBox Body => DuelBox.Body(X, Y, _def.Body);

    /// <summary>Cannot be hit now: the middle of a dash, a dash cut until the blade is through, the crossing of a pass slash, or just hurt.</summary>
    public bool IsSafe => _safe > 0 || Health.IsDead
        || (IsDashing && DashTick >= _def.Dodge.SafeFrom && DashTick <= _def.Dodge.SafeTo)
        || (Attack is { Id: SwordTechniques.DashCut, Exposed: false } && Phase is AttackPhase.Startup or AttackPhase.Active)
        || (Attack is { PassThrough: true } && BladeLive);

    /// <summary>The safe part of the dash, also while blinking from an earlier hit.</summary>
    public bool IsCleanDodge => IsDashing && DashTick >= _def.Dodge.SafeFrom && DashTick <= _def.Dodge.SafeTo;

    /// <summary>The reward for going through an attack: the next dash is ready at once.</summary>
    public void CleanDodge()
    {
        _motor.RefundDash();
        _answer = _def.Techniques.AnswerTicks;
    }

    /// <summary>Another place without a break in the movement (the next room measures from its own corner).</summary>
    public void MoveTo(float x, float y)
    {
        X = x;
        Y = y;
        _heldWhenPassed = 0;
    }

    /// <summary>On the floor and not in the middle of a move: a new fight may begin.</summary>
    public bool IsAtEase => OnFloor && !IsDashing && Attack is null && !IsStunned;

    /// <summary>The blade is live and has the speed of a dash behind it, also in the air.</summary>
    public bool CutsThrough => BladeLive && _outOfDash;

    private bool BladeLive => _combo.Phase == AttackPhase.Active;

    /// <summary>Bodies do not stop a dash or a pass slash.</summary>
    private bool GoesThrough => IsDashing || (Attack is { PassThrough: true } && Phase != AttackPhase.Recovery);

    public void Step(in DuelInput input, IReadOnlyList<DuelMonster> monsters)
    {
        Tickdown();
        var canAct = !IsStunned && !Health.IsDead;
        ReadButtons(input, monsters);
        Guard.Step(input.GuardHeld && canAct);
        if (_heldWhenPassed != 0 && (Math.Sign(input.MoveX) != _heldWhenPassed || NearestSide(monsters) == _heldWhenPassed))
        {
            _heldWhenPassed = 0;
        }

        var dash = canAct && !BladeLive && !IsDashing && _dashBuffer > 0 && _motor.CanDash(OnFloor);
        var jump = canAct && !BladeLive && !IsDashing && _jumpBuffer > 0 && OnFloor;
        if (dash || jump)
        {
            StopActions();
            _jumpBuffer = 0;
        }
        else if (canAct)
        {
            StepGuard(input);
            StepCombo(input, monsters);
        }

        Move(input, monsters, dash, jump && !dash);
    }

    /// <summary>Slash boxes against the monsters. Runs after everybody moved, on the exact tick the picture shows contact.</summary>
    /// <returns>Freeze ticks when something was hit.</returns>
    public int StepBlade(IReadOnlyList<DuelMonster> monsters)
    {
        if (!BladeLive || Attack is not { } attack)
        {
            return 0;
        }

        if (_swing != SwingId)
        {
            _swing = SwingId;
            _hitThisSwing.Clear();
            _events.Add(new DuelEvent(DuelEventKind.Swing, X, Y, 0, -1, attack.Id));
        }

        var box = DuelBox.Attack(X, Y, Facing, attack.Hitbox);
        if (ChargeShare >= 1)
        {
            var behind = DuelBox.Attack(X, Y, -Facing, attack.Hitbox);
            box = box with { Left = Math.Min(box.Left, behind.Left), Right = Math.Max(box.Right, behind.Right) }; // the full one goes all around
        }

        var multiplier = attack.DamageMultiplier * (1 + ((_def.Techniques.ChargeDamageScale - 1) * ChargeShare));
        var posture = attack.Stagger + (_def.Techniques.ChargePosture * ChargeShare);
        var hitstop = 0;
        foreach (var monster in monsters)
        {
            if (!monster.IsAlive || !box.Overlaps(monster.Body) || !_hitThisSwing.Add(monster.Id))
            {
                continue;
            }

            if (monster.Outwits(this, attack.Id))
            {
                return attack.HitstopTicks;
            }

            var broken = monster.State == DuelMonsterState.Broken;
            monster.TakeSlash(DamageCalculator.Compute(_def.Attack, multiplier, 0), posture, X < monster.X ? 1 : -1, attack.Id);
            monster.Knock(attack.KnockbackSpeed * (X < monster.X ? 1 : -1));
            hitstop = Math.Max(hitstop, attack.HitstopTicks);
            Bounce(attack);
            if (IsReleasing)
            {
                _loadLeft = 0; // a miss does not cost the load: she may try again while it lasts
                _events.Add(new DuelEvent(DuelEventKind.LoadedHit, monster.X, 0, 0, monster.Id, attack.Id));
            }

            if (broken && _passWanted)
            {
                _passWanted = false;
                _combo.PressAttack(true);
            }
        }

        return hitstop;
    }

    /// <summary>So many ticks the sword rested before the present slash.</summary>
    public int CalmBefore { get; private set; }

    /// <summary>The sword touches this place now.</summary>
    public bool IsCutting(in DuelBox box) => BladeLive && DuelBox.Attack(X, Y, Facing, Attack!.Hitbox).Overlaps(box);

    private void Bounce(AttackDef attack)
    {
        if (OnFloor || !attack.EndsOnLanding || _bounces >= _def.Techniques.Bounces)
        {
            return;
        }

        _bounces++;
        _combo.RefillAir();
        _motor.Knockback(_motor.VelocityX, -_def.Techniques.BounceSpeed);
        _events.Add(new DuelEvent(DuelEventKind.Bounce, X, Y));
    }

    /// <summary>A monster's hit arrives.</summary>
    public GuardResult TakeHit(int damage, bool red, int direction, out bool landed)
    {
        landed = false;
        if (IsSafe)
        {
            return GuardResult.None;
        }

        var result = Guard.Resolve(red, direction, Facing);
        landed = true;
        if (result == GuardResult.Perfect)
        {
            _guardHit = _def.Guard.HitTicks;
            return result;
        }

        if (result == GuardResult.Blocked)
        {
            var chip = Math.Max(1, (int)MathF.Round(damage * _def.Guard.DamageScale));
            Health.Damage(chip);
            _guardHit = _def.Guard.HitTicks;
            _push = direction * _def.Guard.PushSpeed;
            _events.Add(new DuelEvent(DuelEventKind.Blocked, X, Y, chip));
        }
        else
        {
            Health.Damage(damage);
            ExplainFailure(red, direction);
            StopActions();
            _stun = _def.Hurt.StunTicks;
            _safe = _def.Hurt.SafeTicks;
            _push = direction * _def.Hurt.PushSpeed;
            _motor.Knockback(0, -_def.Hurt.HopSpeed);
            _events.Add(new DuelEvent(DuelEventKind.HeroHurt, X, Y, damage));
        }

        if (Health.IsDead)
        {
            StopActions();
            _events.Add(new DuelEvent(DuelEventKind.HeroDown, X, Y));
        }

        return result;
    }

    /// <summary>One tick under a blue attack. It hurts little by little and never throws, so the guard can still go up.</summary>
    public void StandInRain(DuelRainDef rain)
    {
        if (Guard.IsUp)
        {
            _exposed = 0;
            _caught = Math.Min(_def.Load.CatchTicks, _caught + 1);
            if (_caught == _def.Load.CatchTicks)
            {
                if (!IsLoaded)
                {
                    _events.Add(new DuelEvent(DuelEventKind.SwordLoaded, X, Y));
                }

                _loadLeft = _def.Load.KeepTicks;
            }

            return;
        }

        _exposed += 2; // one of them dries again each tick
        if (_safe > 0 || Health.IsDead || _exposed < rain.EveryTicks)
        {
            return;
        }

        _exposed = 0;
        var damage = Math.Min(rain.Damage, Health.Current - 1);
        Health.Damage(damage);
        _events.Add(new DuelEvent(DuelEventKind.Drenched, X, Y, damage));
    }

    /// <summary>Pushed away without damage (the end of a posture break).</summary>
    public void Shove(int direction, float speed, int ticks)
    {
        StopActions();
        _hurtUnguarded = false;
        _stun = Math.Max(_stun, ticks);
        _safe = Math.Max(_safe, ticks);
        _push = direction * speed;
        _motor.Knockback(0, 0);
    }

    private void Tickdown()
    {
        _calm = Attack is null ? _calm + 1 : 0;
        _dashBuffer = Math.Max(0, _dashBuffer - 1);
        _guardBuffer = Math.Max(0, _guardBuffer - 1);
        _jumpBuffer = Math.Max(0, _jumpBuffer - 1);
        _airSlash = Math.Max(0, _airSlash - 1);
        _stun = Math.Max(0, _stun - 1);
        _safe = Math.Max(0, _safe - 1);
        _guardHit = Math.Max(0, _guardHit - 1);
        _exposed = Math.Max(0, _exposed - 1);
        if (!Guard.IsUp)
        {
            _caught = 0;
            _loadLeft = Math.Max(0, _loadLeft - 1);
        }
        _answer = Math.Max(0, _answer - 1);
        _dashCut = IsDashing ? _def.Techniques.DashCutTicks : Math.Max(0, _dashCut - 1);
        _push *= _def.Hurt.PushDecay;
        if (MathF.Abs(_push) < 20)
        {
            _push = 0;
        }
    }

    private void ReadButtons(in DuelInput input, IReadOnlyList<DuelMonster> monsters)
    {
        if (input.DashPressed)
        {
            _dashBuffer = _def.Dodge.BufferTicks;
        }

        if (input.JumpPressed)
        {
            _jumpBuffer = _def.Movement.JumpBufferTicks;
        }

        if (input.SlashPressed)
        {
            _airSlash = LandingSlashTicks;
        }

        if (OnFloor)
        {
            _bounces = 0;
        }

        if (!OnFloor && input.SlashPressed && Knows(SwordTechniques.AirCut))
        {
            _airSlash = 0;
            _combo.PressAttack();
        }
        else if (OnFloor && _airSlash > 0)
        {
            // pressed on the floor, or just before landing; an older press in the air is forgotten
            _airSlash = 0;
            _combo.PressAttack();
        }

        if (!input.GuardPressed)
        {
            return;
        }

        if (GuardAllowed && _hurtUnguarded && _stun > _def.Hurt.StunTicks - LatePressTicks)
        {
            _hurtUnguarded = false;
            Mistake(GuardMistakes.Late);
        }

        // X continues the combo only from a slash that may lead to a pass, on a broken monster; else it always guards
        if (Attack?.NextHeavy is not null && HitBroken(monsters))
        {
            _combo.PressAttack(true);
        }
        else if (Attack?.NextHeavy is not null && Phase != AttackPhase.Recovery && BrokenInReach(monsters))
        {
            _passWanted = true; // the blade has not landed yet: decided when it does
        }
        else if (_combo.HasPress && Attack?.Next is not null && (HitBroken(monsters) || BrokenInReach(monsters)))
        {
            _passNext = true; // a fast Z Z X: the second Z still waits for its turn
        }
        else
        {
            _guardBuffer = _def.Guard.BufferTicks;
        }
    }

    /// <summary>The player tried X and got hit anyway: say why, once. A hit without a try needs no lesson.</summary>
    private void ExplainFailure(bool red, int direction)
    {
        var tried = Guard.IsUp || Guard.JustMissed;
        _hurtUnguarded = !tried && !red;
        if (tried)
        {
            Mistake(red ? GuardMistakes.Red : Guard.IsUp && direction == Facing ? GuardMistakes.Behind : GuardMistakes.Early);
        }
    }

    private void Mistake(string why) => _events.Add(new DuelEvent(DuelEventKind.GuardFailed, X, Y, 0, -1, why));

    private bool HitBroken(IReadOnlyList<DuelMonster> monsters) =>
        _swing == SwingId && monsters.Any(monster => monster.State == DuelMonsterState.Broken && _hitThisSwing.Contains(monster.Id));

    private bool BrokenInReach(IReadOnlyList<DuelMonster> monsters)
    {
        var box = DuelBox.Attack(X, Y, Facing, Attack!.Hitbox);
        return monsters.Any(monster => monster.State == DuelMonsterState.Broken && box.Overlaps(monster.Body));
    }

    private void StopActions()
    {
        _combo.Cancel();
        _combo.ClearBuffer();
        _passWanted = false;
        _passNext = false;
        _combo.IsHeld = false;
        _charge = 0;
        Guard.Drop();
        _guardBuffer = 0;
    }

    private void StepGuard(in DuelInput input)
    {
        if (_passWanted && Phase is AttackPhase.Recovery or AttackPhase.None)
        {
            _passWanted = false; // the slash missed after all: the press was a guard
            _guardBuffer = _def.Guard.BufferTicks;
        }

        if (Guard.Committed)
        {
            _guardBuffer = 0; // a nervous second tap must not spoil the parry that is already up
            return;
        }

        // still holding X after a dash, a slash or a hit: the guard comes back, but only to block
        var again = _guardBuffer == 0 && input.GuardHeld && !Guard.IsUp && Attack is null;
        if ((_guardBuffer == 0 && !again) || BladeLive || IsDashing || !OnFloor)
        {
            return;
        }

        StopActions();
        Turn(input.MoveX);
        if (GuardAllowed)
        {
            Guard.Raise(!again);
        }
        else
        {
            Guard.RaiseUmbrella();
        }

        _events.Add(new DuelEvent(DuelEventKind.GuardUp, X, Y));
    }

    private void StepCombo(in DuelInput input, IReadOnlyList<DuelMonster> monsters)
    {
        if (IsDashing || Guard.Committed || (!OnFloor && !Knows(SwordTechniques.AirCut)))
        {
            return;
        }

        if (OnFloor && Attack is { EndsOnLanding: true })
        {
            _combo.Cancel();
        }

        Charge(input);
        var before = Attack;
        var beforePhase = Phase;
        if (IsLoaded && Attack is null && _combo.HasPress)
        {
            _combo.StartSkill(_def.Load.Attack);
        }
        else
        {
            _combo.Advance(Entry());
        }

        if (_combo.JustStarted)
        {
            CalmBefore = before is null ? _calm : 0;
            _outOfDash = _dashCut > 0 && Knows(SwordTechniques.DashCut);
            _charge = 0;
            _answer = 0;
            _dashCut = 0;
            Guard.Drop();
            _passWanted = _passNext && Attack?.NextHeavy is not null;
            _passNext = false;
        }

        if (before is { TurnAtEnd: true } && beforePhase == AttackPhase.Active && Phase != AttackPhase.Active)
        {
            FacePassed(input, monsters);
        }

        if (!_combo.JustStarted || Attack is not { } attack)
        {
            return;
        }

        if (before is not { TurnAtEnd: true })
        {
            Turn(input.MoveX);
        }

        RememberSides(monsters);
        _passLunge = attack.LungePixels;
        if (attack.PassThrough)
        {
            _passLunge = PassRule.Distance(X, Facing, _def.Body.Width / 2, monsters.Where(monster => monster.IsAlive).Select(monster => (monster.X, monster.HalfWidth)),
                _attacks.PassReach, _attacks.PassMargin, attack.LungePixels, _attacks.PassMax);
        }
    }

    private bool Knows(string technique) => Techniques.Contains(technique);

    /// <summary>What a press of Z starts now, when no slash is running.</summary>
    private ComboEntry Entry() =>
        !OnFloor ? ComboEntry.Air
        : _answer > 0 && Knows(SwordTechniques.AnswerCut) ? ComboEntry.Counter
        : _dashCut > 0 && Knows(SwordTechniques.DashCut) ? ComboEntry.Sprint
        : ComboEntry.Ground;

    /// <summary>Z still down when the sword is up: it waits there and grows heavier. A tap never gets here.</summary>
    private void Charge(in DuelInput input)
    {
        _combo.IsHeld = input.SlashHeld && Attack?.Id == _def.Techniques.ChargeAttack && AttackTick == _def.Techniques.ChargeFromTick && Knows(SwordTechniques.HeavyCut);
        if (!_combo.IsHeld)
        {
            return;
        }

        Turn(input.MoveX);
        _charge = Math.Min(_charge + 1, _def.Techniques.ChargeTicks + 1);
        if (_charge == _def.Techniques.ChargeTicks)
        {
            _events.Add(new DuelEvent(DuelEventKind.Charged, X, Y));
        }
    }

    /// <summary>A held direction turns the hero, unless it is still the key held while going through a monster.</summary>
    private void Turn(float moveX)
    {
        if (moveX != 0 && _heldWhenPassed == 0)
        {
            _motor.Face(Math.Sign(moveX));
        }
    }

    private void Move(in DuelInput input, IReadOnlyList<DuelMonster> monsters, bool dash, bool jump)
    {
        var wasDashing = IsDashing;
        var wasOnFloor = OnFloor;
        var facing = Facing;
        var airCut = Attack is { EndsOnLanding: true }; // steered like any jump, but it keeps its side
        var busy = (Attack is not null && !airCut) || Guard.IsUp || IsStunned || Health.IsDead;
        var forced = Lunge() + _push;
        _motor.Step(new MotorInput(input.MoveX, jump, input.JumpHeld, dash, OnFloor, busy, 1, forced));
        if (airCut)
        {
            _motor.Face(facing);
        }

        if (IsDashing && !wasDashing)
        {
            _dashBuffer = 0;
            DashTick = 0;
            RememberSides(monsters);
            _events.Add(new DuelEvent(DuelEventKind.Dash, X, Y));
        }

        DashTick = IsDashing ? DashTick + 1 : 0;
        if (!IsDashing && _heldWhenPassed != 0)
        {
            _motor.Face(_faceTo);
        }

        var from = X;
        X = _space.Block(from, _space.ClampHero(X + _motor.VelocityX * TickSeconds, _def.Body.Width / 2), Y, _def.Body.Width / 2);
        var floor = _space.FloorBelow(X, input.DownHeld && OnFloor && !busy ? Y + 1 : Y);
        Y = Math.Min(floor, Y + _motor.VelocityY * TickSeconds);
        OnFloor = Y >= floor;
        if (!wasOnFloor && OnFloor)
        {
            _events.Add(new DuelEvent(DuelEventKind.Land, X, Y));
        }
        else if (wasOnFloor && _motor.VelocityY < 0 && !IsStunned)
        {
            _events.Add(new DuelEvent(DuelEventKind.Jump, X, Y));
        }

        if (wasDashing && !IsDashing)
        {
            FacePassed(input, monsters);
        }

        if (!GoesThrough)
        {
            foreach (var monster in monsters)
            {
                if (monster.IsAlive && monster.BlocksBody && Body.Overlaps(monster.Body))
                {
                    X += BodyBlock.PushOut(X, _def.Body.Width / 2, monster.X, monster.HalfWidth);
                }
            }
        }

        X = _space.Block(from, _space.ClampHero(X, _def.Body.Width / 2), Y, _def.Body.Width / 2);
    }

    private float Lunge()
    {
        if (Attack is not { } attack || Phase == AttackPhase.Recovery || IsCharging)
        {
            return 0;
        }

        return Facing * _passLunge / (attack.StartupTicks + attack.ActiveTicks) / TickSeconds;
    }

    private int NearestSide(IReadOnlyList<DuelMonster> monsters) =>
        monsters.Where(monster => monster.IsAlive).MinBy(monster => MathF.Abs(monster.X - X)) is { } near ? Math.Sign(near.X - X) : 0;

    private void RememberSides(IReadOnlyList<DuelMonster> monsters)
    {
        _sideAtStart.Clear();
        foreach (var monster in monsters)
        {
            _sideAtStart[monster.Id] = Math.Sign(monster.X - X);
        }
    }

    /// <summary>
    /// After going through a monster the hero looks back at it, and keeps looking until the direction key is let go
    /// and pressed again. Without this the next Z cuts thin air behind the monster.
    /// </summary>
    private void FacePassed(in DuelInput input, IReadOnlyList<DuelMonster> monsters)
    {
        var passed = monsters
            .Where(monster => monster.IsAlive && _sideAtStart.TryGetValue(monster.Id, out var side) && side != 0
                && Math.Sign(monster.X - X) == -side && MathF.Abs(monster.X - X) <= _arena.FaceReach)
            .MinBy(monster => MathF.Abs(monster.X - X));
        if (passed is null)
        {
            return;
        }

        _faceTo = Math.Sign(passed.X - X);
        _motor.Face(_faceTo);
        _heldWhenPassed = Math.Sign(input.MoveX);
    }
}
