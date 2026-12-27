using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Player;

namespace LumiFeast.Logic.Playground;

/// <summary>
/// Lumi in the playground. One button, four places to send a monster: Z Z Z up, Z out of a dash away, Z in the air keeps
/// it there, Down + Z in the air sends her up. Jump and dash cancel every slash except while the blade is live.
/// </summary>
public sealed class PlayHero
{
    private const float TickSeconds = 1f / 60f;
    private const float PushDecay = 0.88f;

    private readonly PlayHeroDef _def;
    private readonly DuelSpace _space;
    private readonly AttackSetDef _attacks;
    private readonly List<PlayEvent> _events;
    private readonly PlayerMotor _motor;
    private readonly ComboRunner _combo;
    private readonly HashSet<int> _hitThisSwing = [];
    private int _swing = -1;
    private int _dashBuffer;
    private int _jumpBuffer;
    private int _dashCut;
    private int _stun;
    private int _safe;
    private int _down;
    private float _push;
    private bool _downWasHeld;
    private float _peak;
    private bool _landedPlunge;
    private float _landed;

    public PlayHero(PlayHeroDef def, DuelSpace space, AttackSetDef attacks, List<PlayEvent> events, float x)
    {
        _def = def;
        _space = space;
        _attacks = attacks;
        _events = events;
        _motor = new PlayerMotor(def.Movement);
        _combo = new ComboRunner(attacks, def.AttackBufferTicks);
        Health = new Health(def.MaxHp);
        X = x;
    }

    public float X { get; private set; }

    /// <summary>Height of the feet; 0 is the floor and up is negative.</summary>
    public float Y { get; private set; }

    public float VelocityX => _motor.VelocityX;

    public float VelocityY => _motor.VelocityY;

    public int Facing => _motor.Facing;

    public Health Health { get; }

    public bool OnFloor { get; private set; } = true;

    public bool IsDashing => _motor.IsDashing;

    public int DashTick { get; private set; }

    public bool IsStunned => _stun > 0;

    public bool IsDown => _down > 0;

    public bool IsBlinking => _safe > 0 && !IsDown;

    public AttackDef? Attack => _combo.Current;

    public AttackPhase Phase => _combo.Phase;

    public float AttackProgress => _combo.Progress;

    public int SwingId => _combo.SwingId;

    /// <summary>0 to 1: how far she has fallen since the highest point after her last step or bounce.</summary>
    public float FallStrength => Math.Clamp((Y - _peak) / _def.Plunge.Stomp.FullFall, 0, 1);

    public bool IsPlunging => Attack?.Id == _def.Plunge.Attack;

    public DuelBox Body => DuelBox.Body(X, Y, _def.Body);

    public bool IsCleanDodge => IsDashing && DashTick <= _def.DashSafeTicks;

    public bool IsSafe => _safe > 0 || IsDown || IsCleanDodge;

    /// <summary>Hits and bounces since her feet last touched something firm.</summary>
    public int AirRow { get; private set; }

    private bool BladeLive => _combo.Phase == AttackPhase.Active;

    /// <summary>The blade now, or null.</summary>
    public DuelBox? Blade => BladeLive ? DuelBox.Attack(X, Y, Facing, Attack!.Hitbox) : null;

    /// <param name="aimX">The middle of the nearest thing below to bounce on, or null.</param>
    public void Step(in DuelInput input, float? aimX)
    {
        Tickdown();
        var canAct = !IsStunned && !IsDown;
        _dashBuffer = input.DashPressed ? _def.Movement.JumpBufferTicks : _dashBuffer;
        _jumpBuffer = input.JumpPressed ? _def.Movement.JumpBufferTicks : _jumpBuffer;
        var dash = canAct && !BladeLiveOnBody && !IsDashing && _dashBuffer > 0 && _motor.CanDash(OnFloor);
        var jump = canAct && !BladeLiveOnBody && !IsDashing && _jumpBuffer > 0 && OnFloor;
        if (dash || jump)
        {
            _combo.Cancel();
            _combo.ClearBuffer();
            _jumpBuffer = 0;
        }

        if (canAct && input.SlashPressed)
        {
            Press(input);
        }

        if (canAct && !dash && !jump)
        {
            StepCombo(input);
        }

        Move(input, dash, jump && !dash, aimX);
        _downWasHeld = input.DownHeld;
    }

    /// <summary>True once for each target of a swing.</summary>
    public bool Meets(int id, in DuelBox body)
    {
        if (Blade is not { } blade || !blade.Overlaps(body))
        {
            return false;
        }

        if (_swing != SwingId)
        {
            _swing = SwingId;
            _hitThisSwing.Clear();
        }

        return _hitThisSwing.Add(id);
    }

    /// <summary>A slash in the air that lands holds her there.</summary>
    /// <param name="finisher">The end of a string: the next dash is ready, so she can go after them.</param>
    public void HitLanded(bool finisher)
    {
        if (finisher)
        {
            _motor.RefundDash();
        }

        if (OnFloor)
        {
            return;
        }

        AirRow++;
        if (Attack is { LiftSpeed: > 0 } attack)
        {
            _motor.Knockback(_motor.VelocityX, -attack.LiftSpeed);
        }
    }

    /// <summary>Up again, with everything she can do in the air ready once more.</summary>
    /// <param name="carry">Speed to the side, or 0 to keep her own.</param>
    public void Bounce(float speed, float carry)
    {
        _combo.Cancel();
        _combo.ClearBuffer();
        _combo.RefillAir();
        _motor.Knockback(carry == 0 ? _motor.VelocityX : carry, -speed);
        _motor.RefundDash();
        _peak = Y;
        _safe = Math.Max(_safe, _def.Plunge.SafeTicks);
        AirRow++;
    }

    /// <returns>How hard she hit the floor sword first in this step, 0 to 1, or null.</returns>
    public float? TakeStomp()
    {
        if (!_landedPlunge)
        {
            return null;
        }

        _landedPlunge = false;
        return _landed;
    }

    public void MoveTo(float x, float y) => (X, Y, _peak) = (x, y, y);

    /// <summary>The reward for going through an attack: the next dash is ready at once.</summary>
    public void CleanDodge() => _motor.RefundDash();

    public void TakeHit(int damage, int direction)
    {
        Health.Damage(damage);
        _combo.Cancel();
        _combo.ClearBuffer();
        _stun = _def.Hurt.StunTicks;
        _safe = _def.Hurt.SafeTicks;
        _push = direction * _def.Hurt.PushSpeed;
        _motor.Knockback(0, -_def.Hurt.HopSpeed);
        AirRow = 0;
        _events.Add(new PlayEvent(PlayEventKind.Hurt, X, Y, damage));
        if (Health.IsDead)
        {
            _down = _def.ReviveTicks;
            _events.Add(new PlayEvent(PlayEventKind.Down, X, Y));
        }
    }

    /// <summary>A plunge can always be left: it lasts long and may miss.</summary>
    private bool BladeLiveOnBody => BladeLive && !IsPlunging;

    private void Tickdown()
    {
        _dashBuffer = Math.Max(0, _dashBuffer - 1);
        _jumpBuffer = Math.Max(0, _jumpBuffer - 1);
        _stun = Math.Max(0, _stun - 1);
        _safe = Math.Max(0, _safe - 1);
        _dashCut = IsDashing ? _def.DashCutTicks : Math.Max(0, _dashCut - 1);
        _push = MathF.Abs(_push) < 20 ? 0 : _push * PushDecay;
        if (_down > 0 && --_down == 0)
        {
            Health.Heal(Health.Max);
            _safe = _def.Hurt.SafeTicks;
            _events.Add(new PlayEvent(PlayEventKind.Up, X, Y));
        }
    }

    private void Press(in DuelInput input)
    {
        if (!OnFloor && input.DownHeld)
        {
            if (!IsPlunging && !BladeLive)
            {
                _motor.EndRun();
                _motor.Knockback(_motor.VelocityX, -_def.Plunge.Wind); // a short breath before she drops
                _combo.StartSkill(_def.Plunge.Attack);
                Swing();
            }

            return;
        }

        _combo.PressAttack();
    }

    private void StepCombo(in DuelInput input)
    {
        if (OnFloor && Attack is { EndsOnLanding: true })
        {
            _combo.Cancel();
        }

        var fromDash = _dashCut > 0;
        if (IsDashing && !_combo.HasPress)
        {
            return;
        }

        var starts = Attack is null;
        _combo.Advance(starts && fromDash ? ComboEntry.Sprint : OnFloor ? ComboEntry.Ground : ComboEntry.Air);
        if (!_combo.JustStarted)
        {
            return;
        }

        if (starts && fromDash)
        {
            _motor.EndRun();
            _dashCut = 0;
        }
        else if (input.MoveX != 0)
        {
            _motor.Face(Math.Sign(input.MoveX));
        }

        Swing();
    }

    private void Swing() => _events.Add(new PlayEvent(PlayEventKind.Swing, X, Y, 0, -1, Attack!.Id));

    private void Move(in DuelInput input, bool dash, bool jump, float? aimX)
    {
        var wasDashing = IsDashing;
        var wasOnFloor = OnFloor;
        var facing = Facing;
        var inAirAttack = Attack is { EndsOnLanding: true };
        var busy = (Attack is not null && !inAirAttack) || IsStunned || IsDown;
        var plunge = IsPlunging && Phase == AttackPhase.Active;
        var forced = Lunge() + _push;
        if (plunge && aimX is { } aim)
        {
            forced = Math.Clamp((aim - X) / TickSeconds, -_def.Plunge.AimSpeed, _def.Plunge.AimSpeed);
        }

        _motor.Step(new MotorInput(input.MoveX, jump, input.JumpHeld, dash, OnFloor, busy, !OnFloor && Attack is not null ? _def.Movement.AirAttackGravityScale : 1, forced, false, plunge ? _def.Plunge.Speed : 0));
        if (inAirAttack && !IsDashing)
        {
            _motor.Face(facing);
        }

        if (IsDashing && !wasDashing)
        {
            _dashBuffer = 0;
            DashTick = 0;
            _events.Add(new PlayEvent(PlayEventKind.Dash, X, Y));
        }

        DashTick = IsDashing ? DashTick + 1 : 0;
        X = _space.ClampHero(X + (_motor.VelocityX * TickSeconds), _def.Body.Width / 2);
        var dropsDown = input.DownHeld && !_downWasHeld && OnFloor && !busy;
        var floor = _space.FloorBelow(X, dropsDown ? Y + 1 : Y);
        Y = Math.Min(floor, Y + (_motor.VelocityY * TickSeconds));
        OnFloor = Y >= floor;
        _peak = Math.Min(_peak, Y);
        if (OnFloor)
        {
            _landed = FallStrength;
            _peak = Y;
            _landedPlunge = !wasOnFloor && plunge;
            AirRow = 0;
        }

        if (!wasOnFloor && OnFloor)
        {
            _events.Add(new PlayEvent(PlayEventKind.Land, X, Y));
        }
        else if (jump && _motor.VelocityY < 0)
        {
            _events.Add(new PlayEvent(PlayEventKind.Jump, X, Y));
        }
    }

    private float Lunge() => Attack is { LungePixels: > 0 } attack && Phase != AttackPhase.Recovery
        ? Facing * attack.LungePixels / (attack.StartupTicks + attack.ActiveTicks) / TickSeconds
        : 0;
}
