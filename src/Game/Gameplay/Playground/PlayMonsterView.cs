using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>
/// One small monster made of still pictures. All its life is in how the picture moves: it hops when it walks, crouches
/// before it attacks, tumbles when it is thrown and is squashed flat when she lands on it.
/// </summary>
public partial class PlayMonsterView : Node2D
{
    private const float HitFlash = 0.75f;
    private const float FlashFade = 0.1f;
    private const float CueGlow = 0.62f;
    private const float StepHeight = 13;
    private const float StepPace = 0.3f;
    private const float StepLean = 0.09f;
    private const float Breath = 0.025f;
    private const float Crouch = 0.24f;
    private const float WindupLean = 0.24f;
    private const float AttackLean = 0.3f;
    private const float Tumble = 0.00026f;
    private const float FastestTumble = 0.42f;
    private const float Spring = 0.28f;
    private const float Damping = 0.72f;
    private const float BarWidth = 74;
    private const float BarHeight = 7;
    private static readonly Color Cue = new("fff2b0");
    private static readonly Color BarBack = new(0.1f, 0.06f, 0.12f, 0.8f);
    private static readonly Color BarFill = new("f0596a");

    private readonly Node2D _body = new();
    private readonly StandingSprite _sprite = new();
    private PlayMonster _monster = null!;
    private float _flash;
    private float _squash;
    private float _squashSpeed;
    private float _turn;
    private int _tick;

    public void Setup(PlayMonster monster)
    {
        _monster = monster;
        _tick = monster.Id * 13;
        AddChild(_body);
        _body.AddChild(_sprite);
        ZIndex = GameConstants.PlayerZIndex - 1;
        Step(0);
    }

    public PlayMonster Monster => _monster;

    /// <summary>The middle of the body on screen.</summary>
    public Vector2 Middle => Position + new Vector2(0, -_monster.Def.Body.Height / 2);

    public void Hit(float squash, bool flash = true)
    {
        _flash = flash ? HitFlash : _flash;
        _squashSpeed += squash;
    }

    /// <summary>One tick. Call it only while nothing is frozen, so a hit holds the whole picture.</summary>
    public void Step(float groundY)
    {
        _tick++;
        Position = new Vector2(_monster.X, groundY + _monster.Y);
        _flash = Mathf.Max(0, _flash - FlashFade);
        _squashSpeed = (_squashSpeed - (_squash * Spring)) * Damping;
        _squash = Mathf.Clamp(_squash + _squashSpeed, -0.45f, 0.6f);
        var (lean, squash, lift) = Pose();
        var middle = _monster.Def.View.Height / 2;
        var fly = _monster.State is PlayMonsterState.Thrown or PlayMonsterState.Gone;
        _turn = fly ? _turn + Mathf.Clamp(_monster.VelocityX * Tumble, -FastestTumble, FastestTumble) : 0;
        var total = squash + _squash;
        _body.Scale = new Vector2(1 + (total * 0.8f), 1 - total);
        _body.Rotation = fly ? _turn : lean * _monster.Facing;
        // a tumbling body turns around its middle, a standing one around its feet
        _body.Position = fly ? new Vector2(0, -middle) + new Vector2(0, middle).Rotated(_turn) : new Vector2(0, -lift);
        _sprite.Show(_monster.Def.View, Picture(), _monster.Facing);
        _sprite.Flash(_flash > 0 ? Colors.White : Cue, _flash > 0 ? _flash : _monster.InCue ? CueGlow : 0);
        Modulate = _monster.State == PlayMonsterState.Appear ? new Color(1, 1, 1, _monster.StateTicks / (float)_monster.Def.AppearTicks) : Colors.White;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_monster.IsAlive || _monster.Health.Current == _monster.Health.Max)
        {
            return;
        }

        var left = new Vector2(-BarWidth / 2, 16);
        DrawRect(new Rect2(left, new Vector2(BarWidth, BarHeight)).Grow(2), BarBack);
        DrawRect(new Rect2(left, new Vector2(BarWidth * _monster.Health.Current / _monster.Health.Max, BarHeight)), BarFill);
    }

    private (float Lean, float Squash, float Lift) Pose()
    {
        var move = _monster.Def.Move;
        switch (_monster.State)
        {
            case PlayMonsterState.Walk when Mathf.Abs(_monster.VelocityX) > 1:
                var step = _tick * StepPace;
                return (StepLean * Mathf.Sin(step), 0.06f * Mathf.Cos(step * 2), StepHeight * Mathf.Abs(Mathf.Sin(step)));
            case PlayMonsterState.Windup:
                var share = Mathf.Min(1, _monster.StateTicks / (move.WindupTicks * 0.6f));
                return (-WindupLean * share, Crouch * share, _monster.InCue ? 3 * Mathf.Sin(_tick * 1.9f) : 0);
            case PlayMonsterState.Attack:
                return (AttackLean, -0.1f, 0);
            default:
                return (0, Breath * Mathf.Sin(_tick * 0.09f), 0);
        }
    }

    private string Picture()
    {
        var view = _monster.Def.View;
        return _monster.State switch
        {
            PlayMonsterState.Windup => _monster.Def.Move.WindupImage,
            PlayMonsterState.Attack => _monster.Def.Move.ActiveImage,
            PlayMonsterState.Lying => view.Toppled ?? view.Broken,
            PlayMonsterState.Reel or PlayMonsterState.Thrown or PlayMonsterState.Gone => view.Broken,
            _ => view.Idle,
        };
    }
}
