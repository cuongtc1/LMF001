using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Game.Gameplay.Duel.Boons;

/// <summary>The friend behind Lumi: its healed picture, moved by code. Smaller than an enemy, never purple, no bars.</summary>
public partial class FriendView : Node2D
{
    /// <summary>Behind Lumi and behind every enemy.</summary>
    public const int Layer = -1;

    private const float Size = 0.62f;
    private const float WalkHop = 18;
    private const float WalkHopSpeed = 0.3f;
    private const float JoyHop = 58;
    private const int JoyTicks = 34;
    private const int RestlessEvery = 260;
    private const float BreathSpeed = 0.07f;
    private const float Breath = 0.025f;
    private const float TiredBreath = 0.06f;
    private const float TiredSquash = 0.14f;
    private const float SleepSquash = 0.2f;
    private const float Lean = 0.3f;
    private const float RushStretch = 0.16f;
    private const float StreakLength = 190;
    private const int Streaks = 4;
    private const float CoverAlpha = 0.35f;
    private const float FadeSpeed = 0.12f;
    private const int SweatEvery = 34;
    private const int SnoreTicks = 110;
    private static readonly Color StreakColor = new(1f, 0.97f, 0.8f, 0.75f);
    private static readonly Color ShadowColor = new(0.1f, 0.12f, 0.1f, 0.35f);
    private static readonly Color SweatColor = new("bfe9ff");
    private static readonly Color SweatLine = new("3f7ea8");
    private static readonly Color SnoreColor = new("fffdf4");

    private readonly Node2D _body = new();
    private readonly StandingSprite _sprite = new();
    private Friend _friend = null!;
    private int _age;
    private int _joy;

    /// <summary>At a campfire it lies down and sleeps.</summary>
    public bool Asleep { get; set; }

    private float Tall => _friend.Monster.View.Height * Size;

    private bool Tired => _friend is { State: FriendState.Follow, RestLeft: > 0 };

    public void Setup(Friend friend)
    {
        _friend = friend;
        ZIndex = Layer;
        _body.AddChild(_sprite);
        AddChild(_body);
        Cheer();
    }

    /// <summary>A happy jump: it is new, or rested again.</summary>
    public void Cheer() => _joy = JoyTicks;

    /// <param name="monsters">It turns pale in front of an enemy, so it never covers one.</param>
    public void Step(float groundY, IReadOnlyList<DuelMonster> monsters)
    {
        _age++;
        _joy = Mathf.Max(0, _joy - 1);
        if (_joy == 0 && _friend is { IsReady: true, IsWalking: false } && !Asleep && _age % RestlessEvery == 0)
        {
            Cheer();
        }

        Position = new Vector2(_friend.X, groundY);
        _sprite.Show(_friend.Monster.View, _friend.Monster.View.Healed, _friend.Facing);
        var covers = _friend.State == FriendState.Follow
            && monsters.Any(monster => monster.IsAlive && Mathf.Abs(monster.X - _friend.X) < monster.HalfWidth + (_friend.Monster.Body.Width * Size / 2));
        Modulate = new Color(1, 1, 1, Mathf.MoveToward(Modulate.A, covers ? CoverAlpha : 1, FadeSpeed));
        Pose();
        QueueRedraw();
    }

    private void Pose()
    {
        var hop = _friend.IsWalking ? WalkHop * Mathf.Abs(Mathf.Sin(_age * WalkHopSpeed)) : 0;
        var squash = Breath * Mathf.Sin(_age * BreathSpeed);
        var lean = 0f;
        if (_joy > 0)
        {
            var share = 1 - (_joy / (float)JoyTicks);
            hop = JoyHop * 4 * share * (1 - share);
            squash = -0.08f * Mathf.Sin(share * Mathf.Pi);
        }
        else if (Asleep)
        {
            squash = SleepSquash + (Breath * Mathf.Sin(_age * BreathSpeed / 2));
        }
        else if (Tired)
        {
            // panting: flat, with quick deep breaths
            squash = TiredSquash + (TiredBreath * Mathf.Sin(_age * BreathSpeed * 3));
        }

        switch (_friend.State)
        {
            case FriendState.Windup:
                lean = -Lean;
                break;
            case FriendState.Rush:
                lean = Lean / 2;
                squash = -RushStretch;
                break;
        }

        _body.Rotation = lean * _friend.Facing;
        _body.Position = new Vector2(0, -hop);
        _body.Scale = new Vector2(Size * (1 + squash), Size * (1 - squash));
    }

    public override void _Draw()
    {
        DrawSetTransform(Vector2.Zero, 0, new Vector2(1, 0.16f));
        DrawCircle(Vector2.Zero, _friend.Monster.Body.Width * Size * 0.6f, ShadowColor);
        DrawSetTransform(Vector2.Zero);
        if (_friend.State == FriendState.Rush)
        {
            DrawStreaks();
        }
        else if (Asleep)
        {
            DrawSnore();
        }
        else if (Tired)
        {
            DrawSweat();
        }
    }

    private void DrawStreaks()
    {
        for (var i = 0; i < Streaks; i++)
        {
            var y = -Tall * 0.7f * (i + 0.6f) / Streaks;
            var start = -_friend.Facing * ((_friend.Monster.Body.Width / 2) + (i % 2 * 40));
            DrawLine(new Vector2(start, y), new Vector2(start - (_friend.Facing * StreakLength), y), StreakColor, 7);
        }
    }

    /// <summary>Two drops fly off its head, over and over, until it has rested.</summary>
    private void DrawSweat()
    {
        for (var side = -1; side <= 1; side += 2)
        {
            var share = ((_age + (side * SweatEvery / 4)) % SweatEvery) / (float)SweatEvery;
            var at = new Vector2(side * (Tall * 0.32f + (share * 26)), (-Tall * 0.82f) - (share * (1 - share) * 60) + (share * 14));
            var size = 9 * (1 - (share * 0.5f));
            Vector2[] drop = [at + new Vector2(0, -size * 1.7f), at + new Vector2(size * 0.8f, 0), at + new Vector2(0, size * 0.8f), at + new Vector2(-size * 0.8f, 0)];
            DrawPolyline([.. drop, drop[0]], SweatLine, 5, true);
            DrawColoredPolygon(drop, SweatColor);
        }
    }

    private void DrawSnore()
    {
        for (var i = 0; i < 3; i++)
        {
            var share = ((_age + (i * SnoreTicks / 3)) % SnoreTicks) / (float)SnoreTicks;
            var at = new Vector2((Tall * 0.25f) + (share * 50), (-Tall * 0.7f) - (share * 90));
            DrawString(ThemeDB.FallbackFont, at, "z", HorizontalAlignment.Left, -1, 18 + (int)(share * 22), SnoreColor with { A = Mathf.Sin(share * Mathf.Pi) });
        }
    }
}
