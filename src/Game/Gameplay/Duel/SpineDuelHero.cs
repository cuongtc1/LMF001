using Godot;
using LumiFeast.Game.Gameplay.Player;
using LumiFeast.Logic.Data;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Lumi in the combat test: the Spine view of the game plus a sword trail, a flash and the dodge ghost.</summary>
public partial class SpineDuelHero : Node2D, IDuelHeroView
{
    private const string WeaponBone = "weapon";
    private const string UmbrellaPose = "guard_high";
    private const string UmbrellaHit = "guard_high_hit";
    private const float BladeLength = 830; // grip to tip, rig units
    private const float FlashFade = 0.1f;
    private const int SweepTicks = 2; // the blade starts to travel this many ticks before contact
    private static readonly Color GhostColor = new(0.65f, 0.9f, 1f, 0.55f);

    private const int BlinkTicks = 4;
    private const float BlinkAlpha = 0.35f;

    private readonly SpineLumiView _lumi = new();
    private readonly SwordTrail _trail = new() { ZIndex = 1 };
    private readonly BladeGlow _glow = new();
    private AttackSetDef _attacks = null!;
    private Color _flashColor = Colors.White;
    private float _flash;
    private int _facing;
    private int _swing = -1;
    private bool _cutting;
    private bool _pending;
    private int _blink;

    public string Picture { get; private set; } = string.Empty;

    public bool Ghost { get; set; }

    public string? Pose { get; set; }

    public bool TrailOn { get; init; } = true;

    /// <summary>For poses and one-time clips by name.</summary>
    public SpineLumiView Lumi => _lumi;

    /// <summary>0..1: what the held guard has loaded into the sword (glow and trail).</summary>
    public float Charge
    {
        get => _trail.Charge;
        set => _trail.Charge = value;
    }

    public bool Umbrella
    {
        set => _lumi.Pose = value ? UmbrellaPose : Pose;
    }

    public void CatchDrop() => _lumi.PlayOver(UmbrellaHit);

    public void Setup(SpineViewDef view, AttackSetDef attacks)
    {
        _attacks = attacks;
        AddChild(_glow);
        AddChild(_lumi);
        _lumi.Setup(view);
        AddChild(_trail);
        _lumi.Sprite.WorldTransformsChanged += _ => FollowBlade();
    }

    public void Flash(Color color)
    {
        _flash = 1;
        _flashColor = color;
    }

    public void Show(in ViewState state)
    {
        _lumi.Show(state);
        _flash = Mathf.Max(0, _flash - FlashFade);
        Modulate = Ghost ? GhostColor : Colors.White.Lerp(_flashColor * 1.8f, _flash);
        _lumi.Visible = true; // the run hides her while blinking; here the hurt pose must stay readable
        _blink = state.Blinking && !state.KnockedDown ? _blink + 1 : 0;
        if (_blink / BlinkTicks % 2 == 1)
        {
            Modulate = new Color(1, 1, 1, BlinkAlpha);
        }

        _cutting = false;
        if (state.Attacking)
        {
            var id = state.AttackId;
            var attack = System.Linq.Enumerable.First(_attacks.Attacks, item => (item.ViewClip ?? item.Id) == id); // sword techniques borrow a clip
            var tick = Mathf.RoundToInt(state.AttackProgress * attack.TotalTicks);
            _cutting = tick >= attack.StartupTicks - SweepTicks && tick < attack.StartupTicks + attack.ActiveTicks;
        }

        if (state.Facing != _facing || state.SwingId != _swing)
        {
            _facing = state.Facing;
            _swing = state.SwingId;
            _trail.Clear();
        }

        Picture = state.Attacking ? $"{state.AttackId}:{state.AttackProgress:0.00}" : "move";
        _pending = true;
    }

    /// <summary>Runs after Spine moved the bones, once per shown tick.</summary>
    private void FollowBlade()
    {
        if (!_pending)
        {
            return;
        }

        _pending = false;
        var bone = _lumi.Sprite.GetGlobalBoneTransform(WeaponBone);
        var toHere = _trail.GlobalTransform.AffineInverse();
        var (hand, tip) = (toHere * bone.Origin, toHere * (bone * new Vector2(0, -BladeLength)));
        _glow.Step(hand, tip, Charge);
        if (TrailOn)
        {
            _trail.Step(hand, tip, _cutting);
        }
    }
}
