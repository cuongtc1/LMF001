using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Game.Gameplay.Duel.Boons;

/// <summary>
/// Shows what Lumi has found: the moment she takes it, what dishes and techniques do in a fight, and the friend. Any scene
/// that draws a <see cref="DuelSim"/> adds it and calls <see cref="Step"/> once per tick after RunBoons.Step.
/// </summary>
public partial class BoonsView : Node2D
{
    private const float ChestHeight = 95;
    private const float HeadHeight = 250;
    private const float IconSize = 62;
    private const float BodyShare = 0.55f;
    private const float SlowRing = 190;

    /// <summary>The icon of a dish shows this often what it does; after that the effect speaks for itself.</summary>
    private const int Lessons = 3;
    private const int LessonTicks = 40;
    private const float LessonLift = 85;
    private const float SmallShake = 4;
    private const float BigShake = 9;
    private const float VeilFade = 0.07f;
    private const int LeafEvery = 5;
    private const float ChargedReach = 300;
    private static readonly Color Veil = new(0.45f, 0.95f, 0.8f, 0.3f);
    private static readonly Color MintAir = new("c9f7dc");
    private static readonly BoonEffects.Paint Steel = new(new Color("8fe3ff"), Colors.White);

    /// <summary>Every dish has its own color, the color of the food.</summary>
    public static readonly IReadOnlyDictionary<string, BoonEffects.Paint> Paints = new Dictionary<string, BoonEffects.Paint>
    {
        ["roast_mushrooms"] = new(new Color("f0a24a"), new Color("fff3d0")),
        ["herb_soup"] = new(new Color("7fe3b4"), new Color("effff4")),
        ["hot_peppers"] = new(new Color("ff4a2e"), new Color("ffe08a")),
        ["cheese_bread"] = new(new Color("ffe2b0"), new Color("fffdf4")),
        ["spicy_stew"] = new(new Color("ff7a2e"), new Color("ffe98a")),
        ["honey_cake"] = new(new Color("ffb92e"), new Color("fff3b8")),
        ["blueberry_jelly"] = new(new Color("a04be0"), new Color("f0d0ff")),
        ["berry_tart"] = new(new Color("e08a34"), new Color("ffe2a0")),
    };

    private readonly RunBoons _boons;
    private readonly GameFeel _feel;
    private readonly Puffs _puffs;
    private readonly float _groundY;
    private readonly BoonEffects _effects = new() { ZIndex = GameConstants.PlayerZIndex + 2 };

    /// <summary>Bursts open behind the bodies: a hurt Lumi and an attacking monster stay readable.</summary>
    private readonly BoonEffects _behind = new() { ZIndex = -1 };
    private readonly ColorRect _veil = new() { Color = Veil, Size = new Vector2(6000, 3000), ZIndex = -4, Modulate = Colors.Transparent };
    private readonly Dictionary<string, int> _lessons = [];
    private readonly List<BoonMoment> _moments = [];
    private FriendView? _friendView;
    private Friend? _friend;
    private int _tick;
    private int _lastLesson = -LessonTicks;
    private int _lessonsAtOnce;

    public BoonsView(RunBoons boons, GameFeel feel, Puffs puffs, float groundY)
    {
        _boons = boons;
        _feel = feel;
        _puffs = puffs;
        _groundY = groundY;
        AddChild(_veil);
        AddChild(_behind);
        AddChild(_effects);
        _effects.Setup(groundY);
    }

    /// <summary>At a campfire the friend lies down.</summary>
    public bool FriendSleeps { get; set; }

    public void Step(DuelSim sim)
    {
        foreach (var item in sim.Events)
        {
            ShowEvent(item, sim);
        }

        var hero = sim.Hero;
        foreach (var moment in _moments.Where(IsInstanceValid))
        {
            moment.Step(new Vector2(hero.X, _groundY + hero.Y), hero.Facing);
        }

        _moments.RemoveAll(moment => !IsInstanceValid(moment) || moment.IsQueuedForDeletion());
        if (sim.Hitstop > 0 && sim.Events.Count == 0)
        {
            return;
        }

        _tick++;
        _effects.Step(_boons.Waves);
        _behind.Step([]);
        if (hero.IsCharging)
        {
            _effects.Charge(new Vector2(hero.X, _groundY + hero.Y), hero.Facing, hero.ChargeShare);
        }

        ShowSlow(sim);
        ShowFriend(sim);
    }

    private void ShowFriend(DuelSim sim)
    {
        if (_friend != _boons.Friend)
        {
            _friendView?.QueueFree();
            _friendView = null;
            _friend = _boons.Friend;
            if (_friend is not null)
            {
                _friendView = new FriendView();
                AddChild(_friendView);
                _friendView.Setup(_friend);
            }
        }

        if (_friendView is not null)
        {
            _friendView.Asleep = FriendSleeps;
            _friendView.Step(_groundY, sim.Monsters);
        }
    }

    /// <summary>The world behind the bodies turns to mint, and slow bubbles rise around the monsters.</summary>
    private void ShowSlow(DuelSim sim)
    {
        _veil.Position = new Vector2(sim.Hero.X - (_veil.Size.X / 2), _groundY - (_veil.Size.Y * 0.7f));
        _veil.Modulate = _veil.Modulate with { R = 1, G = 1, B = 1, A = Mathf.MoveToward(_veil.Modulate.A, sim.IsSlow ? 1 : 0, VeilFade) };
        if (!sim.IsSlow || _tick % LeafEvery != 0)
        {
            return;
        }

        foreach (var monster in sim.Monsters.Where(monster => monster.IsAlive))
        {
            var side = (_tick / LeafEvery % 5 * 0.5f) - 1;
            _puffs.Blow(new Vector2(monster.X + (side * monster.HalfWidth), _groundY - (monster.Def.Body.Height * 0.4f)), new Vector2(0, -140), 0.3f, 1, 9, 40, MintAir);
        }
    }

    private void ShowEvent(in DuelEvent item, DuelSim sim)
    {
        var chest = new Vector2(item.X, _groundY + item.Y - ChestHeight);
        switch (item.Kind)
        {
            case DuelEventKind.BoonTaken:
                Take(item.Name);
                break;
            case DuelEventKind.BoonWorked:
                Work(item, sim);
                break;
            case DuelEventKind.FriendRush:
                AudioService.Play(SoundIds.FriendJoins);
                break;
            case DuelEventKind.FriendReady:
                _friendView?.Cheer();
                break;
            case DuelEventKind.SlashHit when item.Name == RunBoons.FriendHit:
                _effects.Burst(chest, 105, BoonEffects.Gold);
                _feel.Shake(SmallShake);
                break;
            case DuelEventKind.Charged:
                AudioService.Play(SoundIds.Charged);
                _effects.Ring(BoonEffects.BladeTop(new Vector2(item.X, _groundY + item.Y), sim.Hero.Facing), 90, BoonEffects.Gold);
                break;
            case DuelEventKind.Swing:
                ShowSwing(item.Name, chest, sim.Hero);
                break;
            case DuelEventKind.Bounce:
                _effects.Ring(chest + new Vector2(0, ChestHeight), 70, Steel);
                _puffs.Blow(chest + new Vector2(0, ChestHeight), new Vector2(0, 260), 1.2f, 5, 9, 20, Puffs.Dust);
                break;
        }
    }

    private void Take(string id)
    {
        AudioService.Play(BoonPictures.IsDish(id) ? SoundIds.TokenPickup : SoundIds.Shrine);
        foreach (var before in _moments.Where(IsInstanceValid))
        {
            before.QueueFree(); // one picture and one rule at a time
        }

        var moment = new BoonMoment(id, _puffs, _effects);
        AddChild(moment);
        _moments.Add(moment);
    }

    /// <summary>The new slashes have a color of their own on top of the sword trail.</summary>
    private void ShowSwing(string attack, Vector2 chest, DuelHero hero)
    {
        switch (attack)
        {
            case SwordTechniques.DashCut:
                _effects.Cut(chest + new Vector2(hero.Facing * 120, 0), hero.Facing > 0 ? 0 : Mathf.Pi, Steel, 1.2f);
                break;
            case SwordTechniques.AnswerCut:
                _effects.Cut(chest + new Vector2(hero.Facing * 110, -10), hero.Facing > 0 ? -0.6f : Mathf.Pi + 0.6f, BoonEffects.Gold, 1.25f);
                break;
            default:
                if (hero is { ChargeShare: >= 1 } && attack == GameServices.Data.Duel.Hero.Techniques.ChargeAttack)
                {
                    AudioService.Play(SoundIds.HitHeavy);
                    _effects.Ring(chest, ChargedReach, BoonEffects.Gold);
                    _effects.Cut(chest, hero.Facing > 0 ? 0.12f : Mathf.Pi - 0.12f, BoonEffects.Gold, 1.9f);
                    _feel.Shake(BigShake);
                }

                break;
        }
    }

    private void Work(in DuelEvent item, DuelSim sim)
    {
        var id = item.MonsterId;
        var monster = sim.Monsters.FirstOrDefault(found => found.Id == id);
        var height = monster?.Def.Body.Height ?? ChestHeight * 2;
        var body = new Vector2(item.X, _groundY + item.Y - (height * BodyShare));
        var paint = Paints[item.Name];
        var side = sim.Hero.X < item.X ? 1 : -1;
        switch (item.Name)
        {
            case "roast_mushrooms":
                _effects.Cut(body, side > 0 ? -0.75f : Mathf.Pi + 0.75f, paint);
                AudioService.Play(SoundIds.BoonHit);
                break;
            case "blueberry_jelly":
                _effects.Cut(body, side > 0 ? 0.08f : Mathf.Pi - 0.08f, paint, 0.95f);
                AudioService.Play(SoundIds.BoonHit);
                break;
            case "hot_peppers":
                _effects.Cut(body, side > 0 ? 0.7f : Mathf.Pi - 0.7f, paint, 1.15f);
                AudioService.Play(SoundIds.BoonHit);
                break;
            case "spicy_stew":
                BurstOut(body, item.Name, paint);
                break;
            case "berry_tart":
                BurstOut(body, item.Name, paint);
                break;
            case "honey_cake":
                _effects.Drops(body, new Vector2(sim.Hero.X, _groundY + sim.Hero.Y - ChestHeight), 7, paint);
                break;
            case "herb_soup":
                AudioService.Play(SoundIds.Slow);
                _effects.Ring(new Vector2(sim.Hero.X, _groundY + sim.Hero.Y - ChestHeight), SlowRing, paint);
                break;
        }

        Teach(item.Name, new Vector2(item.X, _groundY + item.Y - Mathf.Max(HeadHeight, height + IconSize)));
    }

    private void BurstOut(Vector2 at, string dish, BoonEffects.Paint paint)
    {
        var range = GameServices.Data.Boons.Dishes.First(found => found.Id == dish).Range;
        AudioService.Play(SoundIds.Burst);
        _behind.Burst(at, range * 0.75f, paint);
        _puffs.Blow(at, new Vector2(0, -900), Mathf.Pi, 9, 15, 30, paint.Fill);
        _feel.Shake(BigShake);
    }

    /// <summary>"That was the soup": the small picture rises over the place.</summary>
    private void Teach(string dish, Vector2 at)
    {
        var shown = _lessons.GetValueOrDefault(dish);
        if (shown >= Lessons)
        {
            return;
        }

        _lessons[dish] = shown + 1;
        _lessonsAtOnce = _tick - _lastLesson < LessonTicks ? _lessonsAtOnce + 1 : 0;
        _lastLesson = _tick;
        at += new Vector2(_lessonsAtOnce * IconSize * 1.15f, -LessonLift); // over the damage numbers, side by side
        var picture = BoonPictures.Get(dish);
        var icon = new Sprite2D { Texture = picture, Scale = Vector2.One * IconSize / picture.GetWidth(), Position = at, ZIndex = GameConstants.PlayerZIndex + 3 };
        AddChild(icon);
        var tween = icon.CreateTween().SetParallel();
        tween.TweenProperty(icon, "position:y", at.Y - 70, 0.9).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(icon, "modulate:a", 0f, 0.35).SetDelay(0.55);
        tween.Chain().TweenCallback(Callable.From(icon.QueueFree));
    }
}
