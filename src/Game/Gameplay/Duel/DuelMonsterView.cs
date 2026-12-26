using Godot;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Draws one duel monster: pose pictures, body language, hit flash, red warning, health and posture bars.</summary>
public partial class DuelMonsterView : Node2D
{
    private const float HitFlash = 0.55f;
    private const float FlashFade = 0.09f;
    private const float RedGlow = 0.52f;
    private const float RedPulse = 0.14f;
    private const float CueGlow = 0.58f;
    private const int HealedTicks = 75;
    private const float HopHeight = 60;
    private const float SitSquash = 0.24f;
    private const float BarGap = 26;
    private const float BubbleRise = 45;
    private const float ShieldRise = 40;
    private const float BlueGlow = 0.42f;
    private const int InhaleTicks = 3;
    private const int InhaleLife = 22;
    private const int LeakTicks = 2;
    private const float LeakSpeed = 700;

    /// <summary>A breath starts pale and gets as red as any other warning just before it bursts.</summary>
    private const float BreathGlow = 0.2f;
    private const float ShadowHeight = 0.16f;

    /// <summary>Above the picture, also when the body swells.</summary>
    private const float WarningRise = 1.25f;

    private static readonly Color Red = new("ff2a3c");
    private static readonly Color Blue = new("3f8cff");
    private static readonly Color CueColor = new("fff2b0");
    private static readonly Color ShadowColor = new(0.1f, 0.12f, 0.1f, 0.45f);

    private readonly Node2D _body = new();
    private readonly StandingSprite _sprite = new();
    private readonly DuelBars _bars = new();
    private readonly BreathBubbles _bubbles = new() { Visible = false };
    private readonly ShieldSign _shield = new() { Visible = false };
    private Puffs _puffs = null!;
    private Label _warning = null!;
    private DuelMonster _monster = null!;
    private DuelPose _pose = null!;
    private float _flash;
    private int _healedTicks;
    private int _sitTicks;

    public void Setup(DuelMonster monster, MonsterPoseDef pose, Puffs puffs)
    {
        _puffs = puffs;
        _monster = monster;
        _pose = new DuelPose(pose, monster.Id * 17);
        AddChild(_body);
        _body.AddChild(_sprite);
        AddChild(_bars);
        _bars.Setup(monster);
        _bars.Position = new Vector2(0, BarGap);
        _warning = UiCommon.OutlinedLabel(72, "!");
        _warning.AddThemeColorOverride("font_color", Red);
        _warning.Position = new Vector2(-12, -(monster.Def.View.Height * WarningRise) - 100);
        _warning.Visible = false;
        AddChild(_warning);
        AddChild(_bubbles);
        AddChild(_shield);
        _shield.Position = new Vector2(0, -(monster.Def.View.Height * WarningRise) - ShieldRise);
        ShowPicture(monster.Def.View.Idle);
    }

    public void Hit()
    {
        _flash = HitFlash;
        _pose.Hit();
    }

    /// <summary>One tick. Call it only while the fight is not frozen, so a hitstop holds the whole picture.</summary>
    public void Step(float groundY)
    {
        Position = new Vector2(_monster.X, groundY);
        _flash = Mathf.Max(0, _flash - FlashFade);
        switch (_monster.State)
        {
            case DuelMonsterState.Healed:
                StepHealed();
                return;
            case DuelMonsterState.Sitting:
                StepSitting();
                return;
            case DuelMonsterState.Fed:
                QueueFree(); // the food run draws it from now on
                return;
        }

        var pose = _pose.Step(_monster);
        _body.Position = new Vector2(pose.OffsetX, pose.OffsetY);
        _body.Rotation = pose.Rotation;
        _body.Scale = new Vector2(pose.ScaleX, pose.ScaleY);
        ShowPicture(Picture());
        ShowShield();
        ShowGlow();
        ShowBreath();
        QueueRedraw();
        Modulate = _monster.State == DuelMonsterState.Appear ? new Color(1, 1, 1, _monster.StateTicks / (float)_monster.Def.AppearTicks) : Colors.White;
        _bars.QueueRedraw();
    }

    /// <summary>The shadow stays on the floor while the monster is in the air: that is where it lands.</summary>
    public override void _Draw()
    {
        if (_monster.HopHeight > 0 || (_body.Position.Y < 0 && _monster.Move is { Stomp: not null }))
        {
            DrawSetTransform(Vector2.Zero, 0, new Vector2(1, ShadowHeight));
            DrawCircle(Vector2.Zero, _monster.HalfWidth * 1.2f, ShadowColor);
        }
    }

    /// <summary>Air streams in and the bubbles show how many slashes let it out again.</summary>
    private void ShowBreath()
    {
        if (_monster is not { State: DuelMonsterState.Windup, Move.Breath: { } breath })
        {
            _bubbles.Visible = false;
            return;
        }

        // the last moment: no time for another slash, the "!" takes over
        if (_monster.InCue)
        {
            _bubbles.Visible = false;
            return;
        }

        var height = _monster.Def.View.Height;
        _bubbles.Position = new Vector2(0, -(height * _body.Scale.Y) - BubbleRise);
        _bubbles.Show(breath.Slashes, breath.Slashes - _monster.AirLost);
        if (_monster.StateTicks % InhaleTicks == 0)
        {
            _puffs.Inhale(Position + new Vector2(0, -height * 0.35f), height, InhaleLife);
        }

        if (_monster.AirLost > 0 && _monster.StateTicks % LeakTicks == 0)
        {
            // the cuts keep hissing, one jet up on each side
            for (var cut = 0; cut < _monster.AirLost; cut++)
            {
                var side = cut % 2 == 0 ? 1 : -1;
                _puffs.Blow(Position + new Vector2(side * _monster.HalfWidth * 0.8f, -height * 0.6f), new Vector2(side, -0.9f) * LeakSpeed, 0.12f, 1, _monster.HalfWidth * 0.13f, InhaleLife, Puffs.Air);
            }
        }
    }

    /// <summary>The blue sign stays until the last drop and empties while it rains, so the player sees when to let go.</summary>
    private void ShowShield()
    {
        _shield.Visible = _monster is { IsAttacking: true, Move.Rain: not null };
        if (_shield.Visible)
        {
            _shield.Step(_monster.IsRaining ? _monster.TicksLeft / (float)_monster.Move!.ActiveTicks : 1);
        }
    }

    /// <summary>It drops onto its bottom and wobbles, too hungry to be angry.</summary>
    private void StepSitting()
    {
        _sitTicks++;
        ShowPicture(_monster.Def.View.Broken);
        var bounce = SitSquash * Mathf.Exp(-_sitTicks * 0.12f) * Mathf.Cos(_sitTicks * 0.45f);
        var squash = bounce + (0.03f * Mathf.Sin(_sitTicks * 0.1f));
        _body.Rotation = 0;
        _body.Position = Vector2.Zero;
        _body.Scale = new Vector2(1 + squash, 1 - squash);
        _sprite.Flash(Colors.White, _flash);
        _bars.Visible = false;
        _warning.Visible = false;
    }

    private void StepHealed()
    {
        // the corruption leaves: a happy hop, then it fades away
        _healedTicks++;
        var share = _healedTicks / (float)HealedTicks;
        ShowPicture(_monster.Def.View.Healed);
        _body.Rotation = 0;
        _body.Scale = Vector2.One;
        _body.Position = new Vector2(0, -HopHeight * Mathf.Abs(Mathf.Sin(share * Mathf.Pi * 2)));
        _sprite.Flash(Colors.White, _flash);
        _bars.Visible = false;
        _warning.Visible = false;
        _bubbles.Visible = false;
        _shield.Visible = false;
        Modulate = new Color(1, 1, 1, Mathf.Min(1, (1 - share) * 3));
        if (_healedTicks >= HealedTicks)
        {
            QueueFree();
        }
    }

    private string Picture() => _monster.State switch
    {
        DuelMonsterState.Windup => _monster.Move!.WindupImage,
        DuelMonsterState.Attack => _monster.Move!.ActiveImage,
        DuelMonsterState.Recover when _monster.Move is { Red: true } or { Rain: not null } => _monster.Def.View.Broken, // out of breath
        DuelMonsterState.Recover => _monster.Def.View.Spent ?? _monster.Def.View.Idle,
        DuelMonsterState.Hop => _monster.Def.View.Hop ?? _monster.Def.View.Idle,
        DuelMonsterState.Toppled => _monster.Def.View.Toppled ?? _monster.Def.View.Broken,
        DuelMonsterState.Broken or DuelMonsterState.Recoil or DuelMonsterState.Tired => _monster.Def.View.Broken,
        _ => _monster.Def.View.Idle,
    };

    private void ShowGlow()
    {
        var red = _monster is { Move.Red: true, State: DuelMonsterState.Windup or DuelMonsterState.Attack };
        var breathing = _monster is { State: DuelMonsterState.Windup, Move.Breath: not null };
        _warning.Visible = red && _monster.State == DuelMonsterState.Windup && (!breathing || _monster.InCue);
        if (_flash > 0)
        {
            _sprite.Flash(Colors.White, _flash);
        }
        else if (red)
        {
            var glow = breathing ? Mathf.Lerp(BreathGlow, RedGlow, _monster.StateTicks / (float)_monster.Move!.WindupTicks) : RedGlow;
            var pulse = breathing && !_monster.InCue ? 0 : RedPulse * Mathf.Sin(_monster.StateTicks * 0.5f);
            _sprite.Flash(Red, glow + pulse);
        }
        else if (_shield.Visible)
        {
            _sprite.Flash(Blue, BlueGlow + (RedPulse * Mathf.Sin(_monster.StateTicks * 0.25f)));
        }
        else
        {
            _sprite.Flash(CueColor, _monster.InCue ? CueGlow : 0);
        }
    }

    private void ShowPicture(string file) => _sprite.Show(_monster.Def.View, file, _monster.Facing);
}
