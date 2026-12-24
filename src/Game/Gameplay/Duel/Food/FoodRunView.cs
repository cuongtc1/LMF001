using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel.Food;

/// <summary>Everything of the food run that stands on the floor next to the fight: friends, hungry monsters, the pot, the last supper.</summary>
public partial class FoodRunView : Node2D
{
    private const float ChestHeight = 95;
    private const float HeadHeight = 250;
    private const float FlySeconds = 0.4f;
    private const float FlyHeight = 130;
    private const float DishSize = 90;
    private const float IngredientSize = 74;
    private const float EatRing = 52;
    private const float FriendShake = 6;
    private const float TextSlowness = 2.2f;
    private static readonly Color RingBack = new(0.1f, 0.06f, 0.12f, 0.7f);
    private static readonly Color RingColor = new("ffcf4a");
    private static readonly Color NoticeColor = new("ffd7a0");

    private readonly Dictionary<int, FriendView> _friends = [];
    private readonly Dictionary<int, SitterBubble> _bubbles = [];
    private readonly PotView _pot = new();
    private readonly FoodRun _run;
    private readonly GameFeel _feel;
    private readonly float _groundY;
    private FeedingView? _feeding;

    public FoodRunView(FoodRun run, GameFeel feel, float groundY)
    {
        _run = run;
        _feel = feel;
        _groundY = groundY;
        AddChild(_pot);
    }

    private Vector2 Hero => new(_run.Sim.Hero.X, _groundY + _run.Sim.Hero.Y - ChestHeight);

    public void Step()
    {
        foreach (var friend in _run.Friends.Where(friend => !_friends.ContainsKey(friend.Id)))
        {
            var view = new FriendView();
            AddChild(view);
            view.Setup(friend);
            _friends[friend.Id] = view;
        }

        foreach (var (id, view) in _friends.ToList())
        {
            if (_run.Friends.All(friend => friend.Id != id))
            {
                view.QueueFree();
                _friends.Remove(id);
                continue;
            }

            view.Step(_groundY);
        }

        StepBubbles();
        _pot.Step(_run, _groundY);
        if (_run.Scene is { } scene)
        {
            if (_feeding is null)
            {
                _feeding = new FeedingView(scene, _run.Sim.Def.Monsters.Values.First(monster => monster.Sits == SitRule.Always).View);
                AddChild(_feeding);
            }

            _feeding.Step(_groundY);
        }

        QueueRedraw();
    }

    private void StepBubbles()
    {
        foreach (var sitter in _run.Sitters.Where(sitter => !_bubbles.ContainsKey(sitter.Monster.Id)))
        {
            var bubble = new SitterBubble { ZIndex = 10 };
            AddChild(bubble);
            bubble.Setup(sitter);
            _bubbles[sitter.Monster.Id] = bubble;
        }

        foreach (var (id, bubble) in _bubbles.ToList())
        {
            if (_run.Sitters.All(sitter => sitter.Monster.Id != id))
            {
                bubble.QueueFree();
                _bubbles.Remove(id);
                continue;
            }

            bubble.Step(_groundY, _run.InReach?.Monster.Id == id);
        }
    }

    /// <summary>While Down is held: the dish over the head and a ring that closes.</summary>
    public override void _Draw()
    {
        if (_run.EatShare <= 0 || _run.Kitchen.Bag is not { } dish)
        {
            return;
        }

        var at = new Vector2(Hero.X, _groundY - HeadHeight - EatRing);
        DrawCircle(at, EatRing + 6, RingBack);
        DrawArc(at, EatRing, -Mathf.Pi / 2, (Mathf.Tau * _run.EatShare) - (Mathf.Pi / 2), 40, RingColor, 10, true);
        DrawTextureRect(FoodPictures.Get(dish.Id), new Rect2(at - (Vector2.One * EatRing * 0.75f), Vector2.One * EatRing * 1.5f), false);
    }

    public void ShowEvent(in DuelEvent item)
    {
        var at = new Vector2(item.X, _groundY + item.Y - ChestHeight);
        switch (item.Kind)
        {
            case DuelEventKind.SatDown:
                AudioService.Play(SoundIds.CrateHit);
                break;
            case DuelEventKind.Served:
                AudioService.Play(SoundIds.UiConfirm);
                FoodPictures.Fly(this, FoodPictures.EmptyBowl, DishSize, Hero, at, FlySeconds, FlyHeight);
                Notice(at, MessageKeys.FoodNewFriend);
                break;
            case DuelEventKind.Dropped:
                AudioService.Play(SoundIds.TokenPickup);
                FoodPictures.Fly(this, item.Name, IngredientSize, at, Hero, FlySeconds * 1.6f, FlyHeight * 2);
                break;
            case DuelEventKind.Called:
                AudioService.Play(SoundIds.SwingHeavy);
                break;
            case DuelEventKind.CallFailed:
                AudioService.Play(SoundIds.UiBack);
                Notice(at, MessageKeys.FoodNoEnergy);
                break;
            case DuelEventKind.Pip:
                AudioService.Play(SoundIds.UiMove);
                break;
            case DuelEventKind.Ate:
                AudioService.Play(SoundIds.Shrine);
                FoodPictures.Fly(this, item.Name, DishSize, at + new Vector2(0, -FlyHeight), at, FlySeconds, 0);
                Notice(at, FoodHud.RuleKeys + item.Name);
                break;
            case DuelEventKind.PotReady:
                AudioService.Play(SoundIds.CrateHit);
                break;
            case DuelEventKind.Pointed:
                AudioService.Play(SoundIds.UiMove);
                break;
            case DuelEventKind.Cooking:
                ShowCooking(at, item.Name);
                break;
            case DuelEventKind.Packed:
                AudioService.Play(SoundIds.UiConfirm);
                break;
            case DuelEventKind.SlashHit:
                ShowExtraHit(item);
                break;
            case DuelEventKind.Feeding:
                PlayScene(item.Name);
                break;
        }
    }

    private void Notice(Vector2 at, string key) =>
        _feel.ShowText(at + new Vector2(-DishSize, -HeadHeight), GameServices.Messages.Get(key), NoticeColor, TextSlowness);

    private void ShowCooking(Vector2 pot, string dish)
    {
        AudioService.Play(SoundIds.HitLight);
        var ingredients = _run.Def.Dishes.First(found => found.Id == dish).Ingredients;
        for (var i = 0; i < ingredients.Count; i++)
        {
            FoodPictures.Fly(this, ingredients[i], IngredientSize, Hero, pot + new Vector2(0, -ChestHeight / 2), FlySeconds * (1 + (i * 0.6f)), FlyHeight * 1.6f);
        }
    }

    /// <summary>A hit that did not come from the sword shows where it came from.</summary>
    private void ShowExtraHit(in DuelEvent item)
    {
        if (item.Name == FoodRun.FriendHit)
        {
            _feel.Shake(FriendShake);
            return;
        }

        var name = item.Name;
        if (_run.Eaten.Any(dish => dish.Id == name))
        {
            var from = new Vector2(item.X, _groundY - HeadHeight);
            FoodPictures.Fly(this, name, IngredientSize, from, from + new Vector2(0, -FlyHeight), FlySeconds * 1.5f, 0);
        }
    }

    private static void PlayScene(string step) => AudioService.Play(System.Enum.Parse<FeedingStep>(step) switch
    {
        FeedingStep.Sit => SoundIds.CrateBreak,
        FeedingStep.Bowl => SoundIds.Dash,
        FeedingStep.Swell => SoundIds.MonsterAttack,
        FeedingStep.Rumble => SoundIds.GuardBlock,
        FeedingStep.Eat => SoundIds.UiConfirm,
        FeedingStep.GiveAway => SoundIds.MonsterHealed,
        FeedingStep.GiveBack => SoundIds.CrateHit,
        _ => SoundIds.RoomHealed,
    });
}
