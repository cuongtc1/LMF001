using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Game.Gameplay.Player;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// Draws one <see cref="DuelSim"/>: the hero, the monsters, waves, effects, sounds and hit feel. The combat test and the
/// first run share it; each adds its own room, camera and screen texts.
/// </summary>
public partial class FightView : Node2D
{
    private const float ChestHeight = 95;
    private const float SwordReach = 110;
    private const float BigShake = 10;
    private const float SmallShake = 3;
    private const float MistakeWidth = 90;
    private const float MistakeSlowness = 2.2f;
    private const float TextRise = 2.4f;
    private const string MistakeKeys = "duel.mistake.";
    private const string LightHit = "hit_light";
    private const string HeavyHit = "hit_heavy";
    private const string Ring = "slash_ring";
    private const float AirSpeed = 1100;
    private const float DustSpeed = 900;
    private const string LumiArgument = "--hero=lumi";
    private const string NoTrailArgument = "--no-trail";
    private static readonly Color ParryColor = new("fff2b0");
    private static readonly Color MistakeColor = new("ffd7a0");
    private static readonly Color HealColor = new("9ff0a0");
    private static readonly Color BlockColor = new("9fc4ff");

    private readonly Dictionary<int, DuelMonsterView> _monsters = [];
    private readonly GuardArc _guard = new() { ZIndex = GameConstants.PlayerZIndex };
    private readonly FloorWaveView _floorWaves = new() { ZIndex = GameConstants.PlayerZIndex + 2 };
    private readonly AttackEffects _attacks = new();
    private Node2D _heroNode = null!;
    private DuelSim _sim = null!;
    private float _groundY;
    private AttackSetDef _slashes = null!;

    public IDuelHeroView Hero { get; private set; } = null!;

    public GameFeel Feel { get; } = new();

    public Puffs Puffs { get; } = new() { ZIndex = GameConstants.PlayerZIndex + 1 };

    /// <param name="attackSet">Her slashes, when they are not those of the combat test.</param>
    public void Setup(GameData data, Camera2D camera, string? attackSet = null)
    {
        _slashes = data.AttackSet(attackSet ?? data.Duel.Hero.AttackSet);
        _groundY = data.Duel.Arena.GroundY;
        BuildHero(data);
        AddChild(_heroNode);
        _heroNode.ZIndex = GameConstants.PlayerZIndex;
        AddChild(_guard);
        AddChild(_floorWaves);
        _floorWaves.Setup(Puffs, _groundY);
        AddChild(Puffs);
        AddChild(Feel);
        Feel.Setup(data.Feel, camera);
        AddChild(_attacks);
        _attacks.Setup(Puffs, Feel, Hero);
    }

    /// <summary>Another fight: the monsters of the last one leave the picture.</summary>
    public void Watch(DuelSim sim)
    {
        _sim = sim;
        foreach (var view in _monsters.Values.Where(IsInstanceValid))
        {
            view.QueueFree();
        }

        _monsters.Clear();
    }

    /// <summary>The hero walks on into another room, measured from another corner: effects stay where they are on screen.</summary>
    public void EnterRoom(Vector2 shift)
    {
        Watch(_sim);
        Puffs.Shift(shift);
        foreach (var effect in Feel.GetChildren().OfType<Node2D>())
        {
            effect.Position += shift;
        }
    }

    /// <summary>One tick, after the fight made its own step.</summary>
    public void Step()
    {
        foreach (var item in _sim.Events)
        {
            if (!_attacks.ShowEvent(_sim, item, _groundY))
            {
                ShowEvent(item);
            }
        }

        if (_sim.Hitstop == 0 || _sim.Events.Count > 0)
        {
            ShowBodies();
            _floorWaves.Step(_sim.FloorWaves);
            _attacks.Step(_sim, _groundY);
            Puffs.Step();
        }
    }

    /// <summary>--hero=lumi shows Lumi's Spine rig; without it the stand-in fighter plays.</summary>
    private void BuildHero(GameData data)
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains(LumiArgument))
        {
            var lumi = new SpineDuelHero { TrailOn = !args.Contains(NoTrailArgument) };
            lumi.Setup(data.Character(GameConstants.PlayerCharacterId).SpineView, _slashes);
            (Hero, _heroNode) = (lumi, lumi);
            return;
        }

        var strips = new SpriteStripView();
        strips.Setup(data.Duel.Hero.View);
        (Hero, _heroNode) = (strips, strips);
    }

    private void ShowBodies()
    {
        var hero = _sim.Hero;
        _heroNode.Position = new Vector2(hero.X, _groundY + hero.Y);
        Hero.Ghost = hero is { IsDashing: true, IsSafe: true };
        _guard.Show(hero.Guard, hero.Guard.ParryOpen || hero.GuardHit, hero.Facing, _heroNode.Position);
        Hero.Show(new ViewState(
            hero.Facing,
            hero.VelocityX,
            hero.VelocityY,
            hero.OnFloor,
            hero.IsDashing,
            hero.IsBlinking,
            hero.IsStunned,
            hero.Attack is not null,
            hero.Attack is { } attack ? attack.ViewClip ?? attack.Id : string.Empty,
            hero.SwingId,
            hero.AttackProgress,
            hero.Guard.IsUp,
            false,
            hero.GuardHit,
            hero.Health.IsDead,
            false));
        foreach (var monster in _sim.Monsters.Where(monster => !_monsters.ContainsKey(monster.Id)))
        {
            var view = new DuelMonsterView();
            AddChild(view);
            view.Setup(monster, GameServices.Data.Feel.MonsterPose, Puffs);
            _monsters[monster.Id] = view;
        }

        foreach (var view in _monsters.Values.Where(IsInstanceValid))
        {
            view.Step(_groundY);
        }
    }

    private void ShowEvent(in DuelEvent item)
    {
        var at = new Vector2(item.X, _groundY + item.Y - ChestHeight);
        var facing = _sim.Hero.Facing;
        switch (item.Kind)
        {
            case DuelEventKind.Swing:
                AudioService.Play(item.Name is "z3" or "guard_release" ? SoundIds.SwingHeavy : SoundIds.SwingLight);
                break;
            case DuelEventKind.SlashHit:
                ShowSlashHit(item);
                break;
            case DuelEventKind.Dash:
                AudioService.Play(SoundIds.Dash);
                break;
            case DuelEventKind.Jump:
                AudioService.Play(SoundIds.Jump);
                break;
            case DuelEventKind.Land:
                AudioService.Play(SoundIds.Land);
                break;
            case DuelEventKind.Blocked:
                AudioService.Play(SoundIds.GuardBlock);
                Hero.Flash(BlockColor);
                Feel.ShowDamage(at, item.Amount, Colors.LightGray);
                break;
            case DuelEventKind.Parried:
                AudioService.Play(SoundIds.GuardPerfect);
                Hero.Flash(ParryColor);
                Feel.PlayEffect(HeavyHit, at + new Vector2(facing * SwordReach / 2, 0), facing);
                Feel.Shake(BigShake / 2);
                break;
            case DuelEventKind.CleanDodge:
                AudioService.Play(SoundIds.GuardPerfect);
                Hero.Flash(ParryColor);
                Feel.PlayEffect(LightHit, at + new Vector2(facing * SwordReach / 2, 0), facing);
                Feel.ShowText(at + new Vector2(-MistakeWidth, -ChestHeight * TextRise), GameServices.Messages.Get(MessageKeys.DuelCleanDodge), ParryColor, MistakeSlowness);
                break;
            case DuelEventKind.ShotSpilled:
                AudioService.Play(SoundIds.ShotCut);
                Feel.ShowText(at + new Vector2(-MistakeWidth, -ChestHeight * TextRise), GameServices.Messages.Get(MessageKeys.DuelTooHasty), Colors.Orange, MistakeSlowness);
                break;
            case DuelEventKind.Outwitted:
                AudioService.Play(SoundIds.Bark);
                Feel.Shake(BigShake / 2);
                Feel.ShowText(at + new Vector2(-MistakeWidth, -ChestHeight * TextRise), GameServices.Messages.Get(MessageKeys.DuelKnownTrick), Colors.Orange, MistakeSlowness);
                break;
            case DuelEventKind.HeroHurt:
                AudioService.Play(SoundIds.Hurt);
                Hero.Flash(Colors.White);
                Feel.PlayEffect(HeavyHit, at, facing);
                Feel.ShowDamage(at + new Vector2(0, -ChestHeight), item.Amount, Colors.OrangeRed);
                Feel.Shake(BigShake);
                break;
            case DuelEventKind.HeroHealed:
                AudioService.Play(SoundIds.TokenPickup);
                Hero.Flash(HealColor);
                Feel.ShowText(at + new Vector2(0, -ChestHeight), $"+{item.Amount}", HealColor, MistakeSlowness);
                break;
            case DuelEventKind.GuardFailed:
                Feel.ShowText(at + new Vector2(-MistakeWidth, -ChestHeight * TextRise), GameServices.Messages.Get($"{MistakeKeys}{item.Name}"), MistakeColor, MistakeSlowness);
                break;
            case DuelEventKind.Noticed:
                AudioService.Play(SoundIds.Hop);
                Feel.ShowText(at + new Vector2(-8, -ChestHeight * 1.6f), "!", ParryColor, 1);
                break;
            case DuelEventKind.Cue: // the sound comes with the flash, while there is still time to answer
                AudioService.Play(SoundIds.MonsterAttack);
                break;
            case DuelEventKind.Broken:
                AudioService.Play(SoundIds.CrateBreak);
                Feel.PlayEffect(Ring, at, facing);
                Feel.Shake(BigShake);
                break;
            case DuelEventKind.Shove:
                AudioService.Play(SoundIds.SwingHeavy);
                Feel.PlayEffect(Ring, at, facing);
                break;
            case DuelEventKind.Healed:
                AudioService.Play(SoundIds.MonsterHealed);
                break;
            case DuelEventKind.Breath:
                AudioService.Play(SoundIds.BreathIn);
                break;
            case DuelEventKind.AirOut:
                AudioService.Play(SoundIds.AirOut);
                BlowAir(item, 7);
                break;
            case DuelEventKind.Deflated:
                AudioService.Play(SoundIds.Deflated);
                BlowAir(item, 16);
                Feel.PlayEffect(Ring, at, facing);
                Feel.Shake(BigShake / 2);
                break;
            case DuelEventKind.Rush when item.Amount == 1:
                AudioService.Play(SoundIds.Burst);
                Feel.Shake(BigShake / 2);
                break;
            case DuelEventKind.Leap:
                AudioService.Play(SoundIds.Leap);
                BlowDust(item, 4, 0.4f);
                break;
            case DuelEventKind.Stomp:
                AudioService.Play(SoundIds.Stomp);
                BlowDust(item, 7, 1);
                Feel.Shake(BigShake * 1.5f);
                break;
            case DuelEventKind.Phase:
                AudioService.Play(SoundIds.Phase);
                Feel.PlayEffect(Ring, at + new Vector2(0, -ChestHeight), facing);
                Feel.Shake(BigShake / 2);
                break;
        }
    }

    /// <summary>The air leaves where the sword cut: on the hero's side, up and out.</summary>
    private void BlowAir(in DuelEvent item, int count)
    {
        var id = item.MonsterId;
        var body = _sim.Monsters.First(found => found.Id == id).Def.Body;
        var side = _sim.Hero.X < item.X ? -1 : 1;
        Puffs.Blow(new Vector2(item.X + (side * body.Width / 2), _groundY - (body.Height * 0.6f)), new Vector2(side, -0.9f) * AirSpeed, 0.35f, count, body.Width * 0.15f, 40, Puffs.Air);
    }

    /// <param name="strength">1 for a landing.</param>
    private void BlowDust(in DuelEvent item, int count, float strength)
    {
        var id = item.MonsterId;
        var half = _sim.Monsters.First(found => found.Id == id).HalfWidth;
        foreach (var side in new[] { -1, 1 })
        {
            Puffs.Blow(new Vector2(item.X + (side * half * 0.8f), _groundY - 12), new Vector2(side, -0.35f) * DustSpeed * strength, 0.4f, count, half * 0.16f, 28, Puffs.Dust);
        }
    }

    private void ShowSlashHit(in DuelEvent item)
    {
        var name = item.Name;
        var strong = name is "z3" or "x_pass" or "guard_release" || _slashes.Attacks.Any(attack => attack.Id == name && attack.KnockbackSpeed > 0);
        AudioService.Play(strong ? SoundIds.HitHeavy : SoundIds.HitLight);
        if (_monsters.TryGetValue(item.MonsterId, out var view) && IsInstanceValid(view))
        {
            view.Hit();
        }

        // the spark sits where the sword meets the body, not in the middle of the monster
        var side = _sim.Hero.X < item.X ? -1 : 1;
        var id = item.MonsterId;
        var monster = _sim.Monsters.First(found => found.Id == id);
        var at = new Vector2(item.X + (side * monster.HalfWidth * 0.6f), _groundY - Mathf.Min(ChestHeight, monster.Def.Body.Height * 0.7f));
        Feel.PlayEffect(strong ? HeavyHit : LightHit, at, _sim.Hero.Facing);
        Feel.ShowDamage(new Vector2(item.X - 20, _groundY - monster.Def.Body.Height - 60), item.Amount, monster.State == DuelMonsterState.Broken ? Colors.Gold : Colors.White);
        Feel.Shake(strong ? SmallShake * 2 : SmallShake);
    }
}
