using Godot;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel.Food;

/// <summary>A fed monster behind the hero: its healed picture, moved by code. Smaller than an enemy and never purple.</summary>
public partial class FriendView : Node2D
{
    private const float Size = 0.72f;
    private const float HopHeight = 16;
    private const float HopSpeed = 0.32f;
    private const float BreathSpeed = 0.07f;
    private const float Breath = 0.02f;
    private const float ChewSpeed = 0.5f;
    private const float Chew = 0.09f;
    private const float Lean = 0.3f;
    private const float RushStretch = 0.16f;
    private const float BowlSize = 78;
    private const float StreakLength = 190;
    private const int Streaks = 4;
    private static readonly Color StreakColor = new(1f, 0.97f, 0.8f, 0.75f);

    private readonly Node2D _body = new();
    private readonly StandingSprite _sprite = new();
    private readonly Sprite2D _bowl = new();
    private Friend _friend = null!;
    private int _age;

    public void Setup(Friend friend)
    {
        _friend = friend;
        _body.AddChild(_sprite);
        AddChild(_body);
        AddChild(_bowl);
        _bowl.Texture = FoodPictures.Get(FoodPictures.EmptyBowl);
        _bowl.Scale = Vector2.One * BowlSize / _bowl.Texture.GetWidth();
    }

    public void Step(float groundY)
    {
        _age++;
        var view = _friend.Monster.View;
        Position = new Vector2(_friend.X, groundY);
        _sprite.Show(view, view.Healed, _friend.Facing);
        var eating = _friend.State == FriendState.Eating;
        _bowl.Visible = eating;
        _bowl.Position = new Vector2(_friend.Facing * view.Height * 0.42f, -BowlSize * 0.4f);

        // it shrinks from an enemy to a friend while it eats
        var size = eating ? Mathf.Lerp(1, Size, Mathf.Min(1, _friend.StateTicks / 40f)) : Size;
        var squash = eating ? Chew * Mathf.Sin(_age * ChewSpeed) : Breath * Mathf.Sin(_age * BreathSpeed);
        var hops = _friend.IsWalking ? HopHeight * Mathf.Abs(Mathf.Sin(_age * HopSpeed)) : 0;
        _body.Rotation = 0;
        switch (_friend.State)
        {
            case FriendState.Windup:
                _body.Rotation = -Lean * _friend.Facing;
                break;
            case FriendState.Rush:
                _body.Rotation = Lean / 2 * _friend.Facing;
                squash = -RushStretch;
                break;
        }

        _body.Position = new Vector2(0, -hops);
        _body.Scale = new Vector2(size * (1 - squash), size * (1 + squash));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_friend.State != FriendState.Rush)
        {
            return;
        }

        var height = _friend.Monster.Body.Height * Size;
        for (var i = 0; i < Streaks; i++)
        {
            var y = -height * (i + 0.6f) / Streaks;
            var start = -_friend.Facing * ((_friend.Monster.Body.Width / 2) + (i % 2 * 40));
            DrawLine(new Vector2(start, y), new Vector2(start - (_friend.Facing * StreakLength), y), StreakColor, 7);
        }
    }
}
