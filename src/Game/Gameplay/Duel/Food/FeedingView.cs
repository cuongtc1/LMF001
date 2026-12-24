using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel.Food;

/// <summary>
/// The feeding moment after the big mushroom: the same signs as in the fight (red, swelling), but this time it is only
/// a hungry belly. It gives its bowl to the little ones, and gets it back.
/// </summary>
public partial class FeedingView : Node2D
{
    private const int LittleOnes = 2;
    private const float LittleSize = 0.34f;
    private const float LittleSpacing = 95;
    private const float BowlSize = 120;
    private const float HeroChest = 100;
    private const float HopHeight = 34;
    private const float Swell = 0.12f;
    private const string SwellPicture = "swell.png";
    private const float RedGlow = 0.5f;
    private static readonly Color Red = new("ff2a3c");
    private static readonly Color Wisp = new("b45cff");

    private readonly Node2D _boss = new();
    private readonly StandingSprite _sprite = new();
    private readonly List<StandingSprite> _little = [];
    private readonly List<Node2D> _littleBodies = [];
    private readonly Sprite2D _bowl = new() { ZIndex = 3 };
    private readonly FeedingScene _scene;
    private readonly DuelMonsterViewDef _view;
    private int _age;

    public FeedingView(FeedingScene scene, DuelMonsterViewDef view)
    {
        _scene = scene;
        _view = view;
        _boss.AddChild(_sprite);
        AddChild(_boss);
        for (var i = 0; i < LittleOnes; i++)
        {
            var body = new Node2D { Scale = Vector2.One * LittleSize };
            var sprite = new StandingSprite();
            body.AddChild(sprite);
            AddChild(body);
            _little.Add(sprite);
            _littleBodies.Add(body);
        }

        _bowl.Texture = FoodPictures.Get(FoodPictures.EmptyBowl);
        _bowl.Scale = Vector2.One * BowlSize / _bowl.Texture.GetWidth();
        AddChild(_bowl);
    }

    /// <summary>The little ones come from the side away from the hero.</summary>
    private int Behind => -_scene.BossFacing;

    private bool IsHealed => _scene.Step >= FeedingStep.GiveAway;

    public void Step(float groundY)
    {
        _age++;
        Position = new Vector2(_scene.BossX, groundY);
        ShowBoss();
        ShowLittleOnes();
        ShowBowl();
        QueueRedraw();
    }

    private void ShowBoss()
    {
        var share = _scene.Share;
        var swelling = _scene.Step == FeedingStep.Swell;
        var picture = IsHealed ? _view.Healed : swelling ? SwellPicture : _view.Broken;
        _sprite.Show(_view, picture, _scene.Step == FeedingStep.GiveAway && share < 0.7f ? Behind : _scene.BossFacing);
        _sprite.Flash(Red, swelling ? RedGlow * Mathf.Min(1, share * 6) : 0);
        var squash = 0.02f * Mathf.Sin(_age * 0.08f);
        var hop = 0f;
        var shake = 0f;
        var lean = 0f;
        var size = 1f;
        switch (_scene.Step)
        {
            case FeedingStep.Sit:
                squash = -0.22f * Mathf.Exp(-_age * 0.12f) * Mathf.Cos(_age * 0.45f);
                break;
            case FeedingStep.Swell:
                size = 1 + (Swell * Mathf.Min(1, share * 3));
                shake = 5 * Mathf.Sin(_age * 1.3f);
                break;
            case FeedingStep.Rumble:
                squash = 0.16f * Mathf.Cos(_age * 0.55f) * (1 - share); // a jelly belly, calming down
                break;
            case FeedingStep.Eat:
                lean = 0.12f * _scene.BossFacing;
                squash = 0.05f * Mathf.Sin(_age * 0.5f);
                break;
            case FeedingStep.GiveAway:
                hop = share < 0.35f ? HopHeight * Mathf.Sin(share / 0.35f * Mathf.Pi) : 0;
                break;
            case FeedingStep.Supper:
                hop = HopHeight * 0.6f * Mathf.Abs(Mathf.Sin(_age * 0.12f));
                break;
        }

        _boss.Position = new Vector2(shake, -hop);
        _boss.Rotation = lean;
        _boss.Scale = new Vector2(size * (1 - squash), size * (1 + squash));
    }

    private void ShowLittleOnes()
    {
        // they peek in when it is quiet again
        var arrive = _scene.Step switch
        {
            < FeedingStep.Eat => 0,
            FeedingStep.Eat => _scene.Share,
            _ => 1,
        };
        for (var i = 0; i < _little.Count; i++)
        {
            var place = LittleX(i) + (Behind * (1 - arrive) * 500);
            var happy = _scene.Step == FeedingStep.Supper || (arrive > 0 && arrive < 1);
            _little[i].Show(_view, _view.Healed, -Behind);
            _littleBodies[i].Visible = arrive > 0;
            _littleBodies[i].Position = new Vector2(place, happy ? -HopHeight * Mathf.Abs(Mathf.Sin((_age * 0.2f) + i)) : 0);
        }
    }

    private float LittleX(int index) => Behind * ((_view.Height * 0.62f) + (index * LittleSpacing));

    private void ShowBowl()
    {
        var hand = new Vector2(_scene.HeroX - _scene.BossX, -HeroChest);
        var own = new Vector2(_scene.BossFacing * _view.Height * 0.36f, -BowlSize * 0.4f);
        var away = new Vector2(LittleX(0) - (Behind * 70), -BowlSize * 0.4f);
        var share = _scene.Share;
        _bowl.Visible = _scene.Step > FeedingStep.Sit;
        _bowl.Position = _scene.Step switch
        {
            FeedingStep.Bowl => FoodPictures.Arc(hand, own, share, 160),
            FeedingStep.GiveAway => own.Lerp(away, Mathf.SmoothStep(0.4f, 0.75f, share)),
            FeedingStep.GiveBack => away.Lerp(own, Mathf.SmoothStep(0.35f, 0.7f, share)),
            _ => own,
        };
    }

    /// <summary>Purple wisps rise as long as it is not healed.</summary>
    public override void _Draw()
    {
        if (IsHealed)
        {
            return;
        }

        for (var i = 0; i < 7; i++)
        {
            var share = ((_age * 0.011f) + (i / 7f)) % 1;
            var at = new Vector2(((i - 3) * 52) + (14 * Mathf.Sin((share * 7) + i)), -(_view.Height * 0.4f) - (share * 260));
            DrawCircle(at, 12 * (1 - share), Wisp with { A = 0.7f * (1 - share) });
        }
    }
}
