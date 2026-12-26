using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Player;

/// <summary>
/// Shows a character drawn as frame strips (the stand-in fighter of the combat test). Slashes follow the attack's own
/// progress, so the picture where the sword touches is on screen exactly while the blade hurts.
/// </summary>
public partial class SpriteStripView : Node2D, Duel.IDuelHeroView
{
    private const string Idle = "idle";
    private const string Run = "run";
    private const string Jump = "jump";
    private const string Fall = "fall";
    private const string Dash = "dash";
    private const string Guard = "guard";
    private const string Hurt = "hurt";
    private const string Down = "down";
    private const float RunSpeedThreshold = 40;
    private const float SquashRecovery = 0.2f;
    private const float LandSquash = 0.14f;
    private const float SwingStretch = 0.1f;
    private const float FlashStart = 0.6f;
    private const float FlashFade = 0.1f;
    private static readonly Color GhostColor = new(0.65f, 0.9f, 1f, 0.55f);
    private const float RoundingSlack = 0.01f;
    private const int BlinkTicks = 4;

    private readonly Dictionary<string, (DuelClipDef Clip, Texture2D Strip)> _clips = [];
    private readonly FlashSprite _sprite = new() { Centered = false, RegionEnabled = true, TextureFilter = TextureFilterEnum.Nearest };
    private DuelHeroViewDef _view = null!;
    private string _clip = string.Empty;
    private int _tick;
    private int _swingId = -1;
    private float _squash;
    private float _flash;
    private Color _flashColor = Colors.White;
    private int _blink;
    private bool _wasOnFloor = true;

    /// <summary>The strip picture on screen, for checks and logs.</summary>
    public string Picture { get; private set; } = string.Empty;

    /// <summary>Cannot be hit right now (the middle of a dodge): shown see-through.</summary>
    public bool Ghost { get; set; }

    public string? Pose { get; set; }

    /// <summary>The stand-in has one guard picture; the dome of light shows the umbrella.</summary>
    public bool Umbrella { get; set; }

    public float Charge { get; set; }

    public void CatchDrop() => _squash = LandSquash;

    public void Setup(DuelHeroViewDef view)
    {
        _view = view;
        foreach (var clip in view.Clips)
        {
            _clips[clip.Id] = (clip, GameServices.Texture($"{view.Folder}/{clip.File}"));
        }

        AddChild(_sprite);
        _sprite.Position = new Vector2(-view.PivotX, -view.FrameHeight) * view.Scale;
        _sprite.Scale = Vector2.One * view.Scale;
    }

    public void Flash(Color color)
    {
        _flash = FlashStart;
        _flashColor = color;
    }

    public void Show(in ViewState state)
    {
        var clip = PickClip(state);
        if (state.Attacking && state.SwingId != _swingId)
        {
            _swingId = state.SwingId;
            _squash = -SwingStretch; // each slash leans into the step
        }

        _tick = clip == _clip ? _tick + 1 : 0;
        _clip = clip;
        var (def, strip) = _clips[clip];
        var tick = state.Attacking ? Mathf.FloorToInt((state.AttackProgress * def.TotalTicks) + RoundingSlack) : _tick;
        var frame = def.FrameAt(tick);
        Picture = $"{clip}:{frame}";
        _sprite.Texture = strip;
        _sprite.RegionRect = new Rect2(frame * _view.FrameWidth, 0, _view.FrameWidth, _view.FrameHeight);
        ShowBody(state);
    }

    private static string PickClip(in ViewState state) => state switch
    {
        { KnockedDown: true } => Down,
        { Hurt: true } => Hurt,
        { Attacking: true } => state.AttackId,
        { Dashing: true } => Dash,
        { Guarding: true } => Guard,
        { OnFloor: false } => state.VelocityY < 0 ? Jump : Fall,
        _ => Mathf.Abs(state.VelocityX) > RunSpeedThreshold ? Run : Idle,
    };

    private void ShowBody(in ViewState state)
    {
        if (state.OnFloor && !_wasOnFloor)
        {
            _squash = LandSquash;
        }

        _wasOnFloor = state.OnFloor;
        _squash = Mathf.Lerp(_squash, 0, SquashRecovery);
        _flash = Mathf.Max(0, _flash - FlashFade);
        _sprite.Flash(_flashColor, _flash);
        Scale = new Vector2((1 + _squash) * state.Facing, 1 - _squash);
        _blink = state.Blinking && !state.KnockedDown ? _blink + 1 : 0;
        Modulate = Ghost ? GhostColor : _blink / BlinkTicks % 2 == 0 ? Colors.White : new Color(1, 1, 1, 0.35f);
    }
}
