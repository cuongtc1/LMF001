using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Data;

namespace LumiFeast.Game.Gameplay.Player;

/// <summary>Lumi drawn by Spine. Attack clips follow the combo's own clock, so art never drifts from the hitbox.</summary>
public partial class SpineLumiView : Node2D, ICharacterView
{
    private const float LeanPerSpeed = 0.00012f;
    private const float StretchPerFallSpeed = 0.00008f;
    private const float MaxStretch = 0.1f;
    private const float DashStretch = 0.1f;
    private const float LandSquash = 0.14f;
    private const float SquashRecovery = 0.18f;
    private const float RunSpeedThreshold = 40;
    private const int BlinkTicks = 4;
    private const int Track = 0;
    private const int OverTrack = 1;
    private const float SlowestGait = 0.6f;
    private const float FastestGait = 1.4f;
    private const string EatClip = "pickup";
    private const string EatingHand = "hand_L";
    private const float DishSize = 42;
    private static readonly int[] Bites = [10, 16]; // ticks of the clip at which her mouth reaches the dish
    private static readonly Vector2 DishInHand = new(6, -6);

    private static readonly Color CounterGlow = new(1.5f, 1.3f, 0.6f);

    private SpineViewDef _view = null!;
    private SpineSprite _sprite = null!;
    private SpineSkeletonDataResource _data = null!;
    private SpineTrackEntry? _entry;
    private SpineTrackEntry? _gait;
    private string? _overPose;
    private int _overTicks;
    private Sprite2D _dish = null!;
    private int _dishTicks;
    private string _clip = string.Empty;
    private int _swingId = -1;
    private float _clipSeconds;
    private bool _wasOnFloor = true;
    private int _landingTicks;
    private float _squash;
    private int _blink;

    public SpineSprite Sprite => _sprite;

    /// <summary>
    /// A clip to stay in, by name (guard_high, camp_sit, victory); null lets go. A clip "name_in" plays first and "name_out" last,
    /// when the skeleton has them. Attacks, a hit and a fall still come before it.
    /// </summary>
    public string? Pose { get; set; }

    /// <summary>Plays a clip once on top of what the body is doing (guard_high_hit, pickup). Only the bones it holds are touched.</summary>
    public void PlayOver(string clip)
    {
        var state = _sprite.GetAnimationState();
        if (_overTicks > 0)
        {
            state.SetAnimation(clip, false, OverTrack);
        }
        else
        {
            state.SetEmptyAnimation(OverTrack, 0);
            state.AddAnimation(clip, 0, false, OverTrack).SetMixDuration(_view.MixSeconds);
        }

        state.AddEmptyAnimation(OverTrack, _view.MixSeconds, 0);
        (_overTicks, _overPose) = (Ticks(clip), Pose);
    }

    /// <summary>A quick bite of a dish, standing or running (clip pickup, 28 ticks). The dish is gone after the last bite.</summary>
    public void Eat(Texture2D dish)
    {
        PlayOver(EatClip);
        _dish.Texture = dish;
        _dishTicks = 0;
        _dish.Visible = true;
    }

    public void Setup(SpineViewDef view)
    {
        _view = view;
        _data = new SpineSkeletonDataResource();
        _data.Set("skeleton_file_res", GD.Load<Resource>(GameConstants.ResourceRoot + view.Skeleton));
        _data.Set("atlas_res", GD.Load<Resource>(GameConstants.ResourceRoot + view.Atlas));
        _data.Set("default_mix", view.MixSeconds);
        _sprite = new SpineSprite { Scale = Vector2.One * view.Scale, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        _sprite.Set("skeleton_data_res", _data);
        AddChild(_sprite);
        _dish = new Sprite2D { Visible = false, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
        AddChild(_dish);
        _sprite.WorldTransformsChanged += _ => HoldDish();
        _sprite.GetSkeleton().SetSkinByName(view.Skin);
        _sprite.GetSkeleton().SetSlotsToSetupPose();
        Play(view.Idle, true, 1);
    }

    public void Show(in ViewState state)
    {
        ShowBody(state);
        _overTicks = Mathf.Max(0, _overTicks - 1);
        if (_overTicks > 0 && _overPose != Pose)
        {
            _sprite.GetAnimationState().SetEmptyAnimation(OverTrack, _view.MixSeconds);
            _overTicks = 0;
        }

        _dishTicks++;

        if (state.Attacking)
        {
            ShowAttack(state);
            return;
        }

        // attacks and the hurt clip end in the ready stance, so what follows them starts like from idle
        var from = _swingId >= 0 || _clip == _view.Hurt ? _view.Idle : _clip;
        _swingId = -1;
        var clip = PickClip(state);
        if (clip != _clip)
        {
            Enter(from, clip);
        }

        // the feet stay on the floor at any speed
        _gait?.SetTimeScale(Mathf.Clamp(Mathf.Abs(state.VelocityX) / (clip == _view.Run ? _view.RunClipSpeed : _view.SprintClipSpeed), SlowestGait, FastestGait));
    }

    /// <summary>The skeleton may hold a clip "from_to" for a change that needs its own way there.</summary>
    private string? Between(string from, string to)
    {
        var name = $"{from}_{to}";
        return _data.FindAnimation(name) is null ? null : name;
    }

    private void Enter(string from, string clip)
    {
        var between = clip == _view.Guard && from != _view.GuardHit ? _view.GuardRaise : Between(from, clip) ?? Between(clip, "in") ?? (clip == _view.Idle ? Between(from, "out") : null);
        if (between is null)
        {
            Play(clip, IsLoop(clip), 1);
            return;
        }

        Play(between, false, 1);
        var next = _sprite.GetAnimationState().AddAnimation(clip, 0, IsLoop(clip), Track);
        _gait = IsGait(clip) ? next : null;
        _clip = clip;
    }

    private bool IsGait(string clip) => clip == _view.Run || clip == _view.Sprint;

    private bool IsLoop(string clip) =>
        IsGait(clip) || clip == _view.Idle || clip == _view.Fall || clip == _view.Guard || clip == Pose;

    private string PickClip(in ViewState state)
    {
        var speed = Mathf.Abs(state.VelocityX);
        if (state.KnockedDown)
        {
            return _view.Knockdown;
        }

        if (state.GettingUp)
        {
            return _view.Getup;
        }

        if (state.Hurt)
        {
            return _view.Hurt;
        }

        if (Pose is not null)
        {
            return Pose;
        }

        if (state.GuardHit)
        {
            return _view.GuardHit;
        }

        if (state.Guarding)
        {
            return _view.Guard;
        }

        if (state.Dashing)
        {
            return _view.Dash;
        }

        if (!state.OnFloor)
        {
            return state.VelocityY < 0 ? _view.Jump : _view.Fall;
        }

        if (speed > RunSpeedThreshold)
        {
            return speed > _view.SprintFromSpeed ? _view.Sprint : _view.Run;
        }

        return _landingTicks > 0 ? _view.Land : _view.Idle;
    }

    private void ShowAttack(in ViewState state)
    {
        if (state.SwingId != _swingId)
        {
            _swingId = state.SwingId;
            var clip = _data.FindAnimation(state.AttackId) is null ? _view.DefaultAttack : state.AttackId;
            Play(Between(_clip, clip) ?? clip, false, 0);
        }

        _entry?.SetTrackTime(state.AttackProgress * _clipSeconds);
    }

    private void Play(string clip, bool loop, float timeScale)
    {
        _clip = clip;
        _clipSeconds = _data.FindAnimation(clip).GetDuration();
        _entry = _sprite.GetAnimationState().SetAnimation(clip, loop, Track);
        _entry.SetTimeScale(timeScale);
        _gait = IsGait(clip) ? _entry : null;
        if (clip == _view.Dash || clip == _view.Hurt || clip == _view.GuardRaise)
        {
            _entry.SetMixDuration(0); // these answer something that already happened: the strong pose shows at once
        }
    }

    private void HoldDish()
    {
        var left = Bites.Count(tick => _dishTicks < tick) / (float)Bites.Length;
        _dish.Visible &= left > 0 && _overTicks > 0;
        if (_dish.Visible)
        {
            _dish.Position = (GlobalTransform.AffineInverse() * _sprite.GetGlobalBoneTransform(EatingHand).Origin) + DishInHand;
            _dish.Scale = Vector2.One * (DishSize / _dish.Texture.GetHeight()) * Mathf.Sqrt(left);
        }
    }

    private int Ticks(string clip) => Mathf.RoundToInt(_data.FindAnimation(clip).GetDuration() * Engine.PhysicsTicksPerSecond);

    private void ShowBody(in ViewState state)
    {
        _landingTicks = Mathf.Max(0, _landingTicks - 1);
        if (state.OnFloor && !_wasOnFloor)
        {
            _squash = LandSquash;
            _landingTicks = Ticks(_view.Land);
        }

        _wasOnFloor = state.OnFloor;
        _squash = Mathf.Lerp(_squash, 0, SquashRecovery);
        var stretch = state.Dashing ? DashStretch : Mathf.Min(MaxStretch, Mathf.Abs(state.VelocityY) * StretchPerFallSpeed);
        var scaleX = state.Dashing ? 1 + stretch : 1 + _squash - stretch;
        var scaleY = state.Dashing ? 1 - stretch : 1 - _squash + stretch;
        Scale = new Vector2(scaleX * state.Facing, scaleY);
        Rotation = state.Hurt || state.Attacking ? 0 : Mathf.Abs(state.VelocityX) * LeanPerSpeed;
        Modulate = state.CounterReady ? CounterGlow : Colors.White;
        _blink = state.Blinking ? _blink + 1 : 0;
        Visible = !state.Blinking || _blink / BlinkTicks % 2 == 0;
    }
}
