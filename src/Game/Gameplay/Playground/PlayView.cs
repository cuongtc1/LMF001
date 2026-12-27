using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Game.Gameplay.Duel;
using LumiFeast.Game.Gameplay.Enemies;
using LumiFeast.Game.Gameplay.Player;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>Everybody in the playground, with the effects and sounds of what they do to each other. The floor line is y = 0.</summary>
public partial class PlayView : Node2D
{
    private const string LightHit = "hit_light";
    private const string HeavyHit = "hit_heavy";
    private const string Ring = "slash_ring";
    private const string Plunge = "plunge";
    private const float ChestHeight = 95;
    private const float SmallShake = 2;
    private const float BigShake = 9;
    private const float StompShake = 26;
    private const int CrackFrom = 45; // percent of the strongest stomp
    private const int SomersaultTicks = 20;
    private const int HeroStreak = -1;
    private const int SeedStreaks = -100;
    private const float StreakFrom = 620;
    private const float PitchPerBounce = 0.055f;
    private const int HighestPitch = 14;
    private static readonly Color ThrowStreak = new(1f, 0.97f, 0.85f, 0.55f);
    private static readonly Color GoneStreak = new(1f, 0.82f, 0.35f, 0.75f);
    private static readonly Color PlungeStreak = new(0.72f, 0.9f, 1f, 0.6f);
    private static readonly Color SeedStreak = new(0.79f, 0.96f, 0.42f, 0.7f);
    private static readonly Color Gentle = new("fff2b0");

    private readonly Dictionary<int, PlayMonsterView> _monsters = [];
    private readonly SpineDuelHero _hero = new() { ZIndex = GameConstants.PlayerZIndex };
    private readonly GameFeel _feel = new();
    private readonly Puffs _puffs = new() { ZIndex = GameConstants.PlayerZIndex + 1 };
    private readonly Streaks _streaks = new() { ZIndex = GameConstants.PlayerZIndex - 2 };
    private readonly GroundCracks _cracks = new();
    private readonly PlaySeedView _seeds = new();
    private PlaySim _sim = null!;
    private GardenView _garden = null!;
    private int _somersault;
    private int _turnWay = 1;

    public void Setup(GameData data, Camera2D camera, PlaySim sim, GardenView garden)
    {
        (_sim, _garden) = (sim, garden);
        AddChild(_cracks);
        AddChild(_streaks);
        AddChild(_hero);
        _hero.Setup(data.Character(GameConstants.PlayerCharacterId).SpineView, data.AttackSet(data.Playground.Hero.AttackSet));
        AddChild(_seeds);
        _seeds.Watch(sim);
        AddChild(_puffs);
        AddChild(_feel);
        _feel.Setup(data.Feel, camera);
    }

    /// <summary>One tick, after the playground made its own step.</summary>
    public void Step()
    {
        AddNewcomers();
        foreach (var item in _sim.Events)
        {
            Show(item);
        }

        if (_sim.Hitstop > 0 && _sim.Events.Count == 0)
        {
            return;
        }

        _streaks.Step();
        ShowHero();
        ShowMonsters();
        _seeds.Step();
        _puffs.Step();
        _cracks.Step();
    }

    private void AddNewcomers()
    {
        foreach (var monster in _sim.Monsters.Where(monster => !_monsters.ContainsKey(monster.Id)))
        {
            var view = new PlayMonsterView();
            AddChild(view);
            view.Setup(monster);
            _monsters[monster.Id] = view;
        }
    }

    private void ShowMonsters()
    {
        var here = _sim.Monsters.Select(monster => monster.Id).ToHashSet();
        foreach (var (id, view) in _monsters.ToList())
        {
            if (!here.Contains(id))
            {
                view.QueueFree();
                _monsters.Remove(id);
                continue;
            }

            view.Step(0);
            if (view.Monster.State is PlayMonsterState.Thrown or PlayMonsterState.Gone && view.Monster.Speed >= StreakFrom)
            {
                _streaks.Add(id, view.Middle, view.Monster.Def.Body.Height * 0.8f, view.Monster.IsAlive ? ThrowStreak : GoneStreak);
            }
        }
    }

    private void ShowHero()
    {
        var hero = _sim.Hero;
        _hero.Ghost = hero is { IsDashing: true, IsSafe: true };
        _hero.Show(new ViewState(
            hero.Facing,
            hero.VelocityX,
            hero.VelocityY,
            hero.OnFloor,
            hero.IsDashing,
            hero.IsBlinking && hero.IsStunned,
            hero.IsStunned,
            hero.Attack is not null,
            hero.Attack is { } attack ? attack.ViewClip ?? attack.Id : string.Empty,
            hero.SwingId,
            hero.AttackProgress,
            false,
            false,
            false,
            hero.IsDown,
            false));

        // after a bounce she turns over once, around her middle
        _somersault = hero.Attack is not null || hero.OnFloor || hero.IsDashing || hero.IsStunned ? 0 : Mathf.Max(0, _somersault - 1);
        var share = 1 - (_somersault / (float)SomersaultTicks);
        var turn = _somersault == 0 ? 0 : Mathf.Tau * (1 - ((1 - share) * (1 - share))) * _turnWay;
        var middle = new Vector2(0, -ChestHeight);
        _hero.Rotation = turn;
        _hero.Position = new Vector2(hero.X, hero.Y) + middle - middle.Rotated(turn);
        if (hero.IsPlunging && hero.VelocityY > StreakFrom)
        {
            _streaks.Add(HeroStreak, new Vector2(hero.X, hero.Y - ChestHeight), 90, PlungeStreak);
        }

        foreach (var seed in _sim.Seeds.Where(seed => seed.IsBack))
        {
            _streaks.Add(SeedStreaks - seed.Id, new Vector2(seed.X, seed.Y), seed.Def.Radius * 1.6f, SeedStreak);
        }
    }

    private void Show(in PlayEvent item)
    {
        var hero = _sim.Hero;
        var at = new Vector2(item.X, item.Y);
        var chest = at + new Vector2(0, -ChestHeight);
        switch (item.Kind)
        {
            case PlayEventKind.Swing:
                AudioService.Play(item.Name is "z3" or "a3" or "dash_cut" or Plunge ? SoundIds.SwingHeavy : SoundIds.SwingLight);
                break;
            case PlayEventKind.Jump:
                AudioService.Play(SoundIds.Jump);
                BlowDust(at, 3, 0.35f);
                break;
            case PlayEventKind.Land:
                AudioService.Play(SoundIds.Land);
                BlowDust(at, 3, 0.4f);
                break;
            case PlayEventKind.Dash:
                AudioService.Play(SoundIds.Dash);
                _puffs.Blow(at + new Vector2(0, -20), new Vector2(-hero.Facing * 420, -60), 0.5f, 4, 11, 20, Puffs.Dust);
                break;
            case PlayEventKind.Hit:
                ShowHit(item);
                break;
            case PlayEventKind.Bounce:
                ShowBounce(item);
                break;
            case PlayEventKind.Stomp:
                ShowStomp(item);
                break;
            case PlayEventKind.Bowled:
                AudioService.Play(SoundIds.HitHeavy, 1 + (Mathf.Min(item.Amount, HighestPitch) * PitchPerBounce));
                Struck(item.Id, 0.3f);
                _feel.PlayEffect(LightHit, at + new Vector2(0, -50), hero.Facing);
                _feel.Shake(SmallShake * 2);
                break;
            case PlayEventKind.Thud:
                AudioService.Play(SoundIds.Land);
                Struck(item.Id, 0.22f, flash: false);
                BlowDust(at, 3, 0.5f);
                break;
            case PlayEventKind.Cue: // the sound comes with the flash, while there is still time to answer
                AudioService.Play(SoundIds.MonsterAttack);
                break;
            case PlayEventKind.Attack:
                AudioService.Play(SoundIds.Leap);
                break;
            case PlayEventKind.Spat:
                AudioService.Play(SoundIds.Spit);
                break;
            case PlayEventKind.SeedBack:
                AudioService.Play(SoundIds.ShotBack);
                _feel.PlayEffect(LightHit, at, hero.Facing);
                break;
            case PlayEventKind.SeedGone:
                AudioService.Play(SoundIds.ShotCut);
                _puffs.Blow(at, new Vector2(0, -160), Mathf.Pi, 5, 8, 18, Puffs.Air);
                break;
            case PlayEventKind.LastHit:
                _feel.PlayEffect(Ring, at + new Vector2(0, -50), hero.Facing);
                _feel.Shake(SmallShake * 2);
                break;
            case PlayEventKind.Healed:
                ShowHealed(item);
                break;
            case PlayEventKind.CleanDodge:
                AudioService.Play(SoundIds.GuardPerfect);
                _hero.Flash(Gentle);
                _feel.ShowText(chest + new Vector2(-90, -150), GameServices.Messages.Get(MessageKeys.DuelCleanDodge), Gentle, 1.6f);
                break;
            case PlayEventKind.Hurt:
                AudioService.Play(SoundIds.Hurt);
                _hero.Flash(Colors.White);
                _feel.PlayEffect(HeavyHit, chest, hero.Facing);
                _feel.ShowDamage(chest + new Vector2(0, -ChestHeight), item.Amount, Colors.OrangeRed);
                _feel.Shake(BigShake);
                break;
            case PlayEventKind.Up:
                AudioService.Play(SoundIds.TokenPickup);
                break;
            case PlayEventKind.Appeared when _sim.Tick > 0:
                var portal = new SpawnPortal { Position = at };
                portal.Setup(40);
                AddChild(portal);
                break;
        }
    }

    private void ShowHit(in PlayEvent item)
    {
        var strong = item.Name is "z3" or "a3" or "dash_cut" or Plunge or BounceNames.Seed;
        if (item.Name != "stomp")
        {
            AudioService.Play(strong ? SoundIds.HitHeavy : SoundIds.HitLight, 1 + (Mathf.Min(_sim.Row, HighestPitch) * PitchPerBounce / 3));
            var body = new Vector2(item.X, item.Y - 50);
            _feel.PlayEffect(strong ? HeavyHit : LightHit, body.Lerp(new Vector2(_sim.Hero.X, _sim.Hero.Y - ChestHeight), 0.25f), _sim.Hero.Facing);
        }

        Struck(item.Id, item.Name == Plunge ? 0.55f : strong ? 0.3f : 0.16f);
        _feel.Shake(strong ? SmallShake * 2 : SmallShake);
    }

    private void ShowBounce(in PlayEvent item)
    {
        _somersault = SomersaultTicks;
        _turnWay = _sim.Hero.VelocityX == 0 ? _sim.Hero.Facing : _sim.Hero.VelocityX > 0 ? 1 : -1;
        AudioService.Play(SoundIds.Jump, 1 + (Mathf.Min(item.Amount, HighestPitch) * PitchPerBounce));
        _puffs.Blow(new Vector2(item.X, item.Y), new Vector2(0, 260), 1.3f, 6, 10, 20, Puffs.Air);
        if (item.Name is not (BounceNames.Lantern or BounceNames.Bell))
        {
            return;
        }

        var lantern = _garden.Lanterns[item.Id];
        lantern.Struck(item.X < lantern.Position.X ? 1 : -1);
        if (item.Name == BounceNames.Lantern)
        {
            AudioService.Play(SoundIds.TokenPickup, 1 + (Mathf.Min(item.Amount, HighestPitch) * PitchPerBounce));
            return;
        }

        AudioService.Play(SoundIds.Shrine);
        AudioService.Play(SoundIds.RoomHealed);
        _feel.PlayEffect(Ring, lantern.Position, 1);
        _feel.ShowText(lantern.Position + new Vector2(-190, -190), GameServices.Messages.Get(MessageKeys.PlayBell), Gentle, 3);
        _feel.Shake(BigShake);
    }

    private void ShowStomp(in PlayEvent item)
    {
        var strength = item.Amount / 100f;
        var at = new Vector2(item.X, item.Y);
        AudioService.Play(SoundIds.Stomp, 1.25f - (0.45f * strength));
        BlowDust(at, 4 + (int)(8 * strength), 0.7f + strength);
        _feel.Shake(SmallShake + (StompShake * strength));
        if (item.Amount >= CrackFrom)
        {
            _cracks.Add(at);
            _feel.PlayEffect(Ring, at + new Vector2(0, -40), 1);
        }
    }

    private void ShowHealed(in PlayEvent item)
    {
        AudioService.Play(SoundIds.MonsterHealed);
        var at = new Vector2(item.X, item.Y);
        _puffs.Blow(at + new Vector2(0, -50), new Vector2(0, -300), Mathf.Pi, 9, 13, 30, Puffs.Air);
        if (_monsters.TryGetValue(item.Id, out var view))
        {
            var side = item.X < _sim.Hero.X ? -1 : 1;
            AddChild(new Critter(view.Monster.Def.View, side) { Position = new Vector2(item.X, _sim.Space.FloorBelow(item.X, item.Y)) });
        }
    }

    private void Struck(int id, float squash, bool flash = true)
    {
        if (_monsters.TryGetValue(id, out var view))
        {
            view.Hit(squash, flash);
        }
    }

    /// <param name="strength">1 for something heavy.</param>
    private void BlowDust(Vector2 at, int count, float strength)
    {
        foreach (var side in new[] { -1, 1 })
        {
            _puffs.Blow(at + new Vector2(side * 24, -10), new Vector2(side, -0.35f) * 700 * strength, 0.4f, count, 8 + (8 * strength), 24, Puffs.Dust);
        }
    }
}
