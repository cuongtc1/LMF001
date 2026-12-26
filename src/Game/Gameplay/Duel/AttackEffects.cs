using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Pictures and sounds of the monsters' special attacks, for any stage that shows a <see cref="DuelSim"/>: call Step once per shown tick and ShowEvent for every event.</summary>
public partial class AttackEffects : Node2D
{
    private const float ChestHeight = 95;
    private const float BarkReach = 60;
    private const float LoadedShake = 14;
    private const int LoadedPuffs = 14;
    private const int SparkTicks = 4;
    private const int ChargeDustTicks = 3;
    private const int SweatTicks = 13;
    private const string LightHit = "hit_light";
    private const string HeavyHit = "hit_heavy";
    private const string Ring = "slash_ring";
    private const string Impact = "seed_impact";
    private const float SlamShake = 12;
    private static readonly Color Wet = new("7db8ff");

    private readonly RainView _rain = new();
    private readonly ShotView _shots = new();
    private readonly GroundCracks _cracks = new();
    private readonly RandomNumberGenerator _random = new();
    private Puffs _puffs = null!;
    private GameFeel _feel = null!;
    private IDuelHeroView _hero = null!;
    private int _tick;

    public void Setup(Puffs puffs, GameFeel feel, IDuelHeroView hero)
    {
        _hero = hero;
        _rain.Caught += hero.CatchDrop;
        _puffs = puffs;
        _feel = feel;
        AddChild(_rain);
        _rain.Setup(puffs, feel);
        AddChild(_cracks);
        AddChild(_shots);
        _shots.Setup(puffs);
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step(DuelSim sim, float groundY)
    {
        _tick++;
        _rain.Step(sim, groundY);
        _shots.Step(sim, groundY);
        _cracks.Step();
        ShowMonsters(sim, groundY);
        var hero = sim.Hero;
        _hero.Umbrella = hero.Guard.IsUmbrella;
        _hero.Charge = hero.IsReleasing ? 1 : hero.LoadShare;
        if (hero.LoadShare > 0 && _tick % SparkTicks == 0)
        {
            var from = new Vector2(hero.X + _random.RandfRange(-55, 55), groundY + hero.Y - _random.RandfRange(20, 170));
            _puffs.Blow(from, new Vector2(0, -260), 0.2f, 1, 3 + (5 * hero.LoadShare), 22, Puffs.Blue);
        }
    }

    /// <summary>What a monster stirs up while it moves: dust behind a charge, sweat when it is tired.</summary>
    private void ShowMonsters(DuelSim sim, float groundY)
    {
        foreach (var monster in sim.Monsters)
        {
            if (monster is { State: DuelMonsterState.Attack, Move.ToppleTicks: > 0 } && _tick % ChargeDustTicks == 0)
            {
                _puffs.Blow(new Vector2(monster.X - (monster.Facing * monster.HalfWidth), groundY - 14), new Vector2(-monster.Facing * 330, -240), 0.4f, 1, monster.HalfWidth * 0.2f, 24, Puffs.Dust);
            }
            else if (monster.State == DuelMonsterState.Tired && monster.StateTicks % SweatTicks == 0)
            {
                var side = monster.StateTicks / SweatTicks % 2 == 0 ? 1 : -1;
                _puffs.Blow(new Vector2(monster.X + (side * monster.HalfWidth * 0.8f), groundY - (monster.Def.Body.Height * 0.9f)), new Vector2(side * 260, -330), 0.3f, 2, 6, 26, Puffs.Blue);
            }
        }
    }

    /// <returns>True when this was one of its events.</returns>
    public bool ShowEvent(DuelSim sim, in DuelEvent item, float groundY)
    {
        var at = new Vector2(item.X, groundY + item.Y - ChestHeight);
        var facing = sim.Hero.Facing;
        switch (item.Kind)
        {
            case DuelEventKind.RainWarning:
                AudioService.Play(SoundIds.RainWarning);
                AudioService.Play(SoundIds.BreathIn);
                return true;
            case DuelEventKind.RainStarted:
                AudioService.Play(SoundIds.Burst);
                _feel.Shake(LoadedShake / 2);
                _puffs.Blow(at + new Vector2(0, -ChestHeight * 2), new Vector2(0, -1500), 0.5f, LoadedPuffs, 18, 34, Puffs.Blue);
                return true;
            case DuelEventKind.Drenched:
                AudioService.Play(SoundIds.Hurt);
                _feel.ShowDamage(at + new Vector2(0, -ChestHeight), item.Amount, Wet);
                _puffs.Blow(at, new Vector2(0, -300), 1.4f, 5, 8, 18, Puffs.Blue);
                return true;
            case DuelEventKind.SwordLoaded:
                AudioService.Play(SoundIds.SwordLoaded);
                _feel.PlayEffect(Ring, at, facing);
                _puffs.Blow(at, new Vector2(0, -650), Mathf.Pi, LoadedPuffs, 9, 26, Puffs.Blue);
                return true;
            case DuelEventKind.LoadedHit:
                AudioService.Play(SoundIds.LoadedHit);
                _feel.PlayEffect(HeavyHit, at, facing);
                _feel.PlayEffect(Ring, at, facing);
                _feel.Shake(LoadedShake);
                _puffs.Blow(at, new Vector2(facing * 1300, -300), 0.7f, LoadedPuffs, 15, 30, Puffs.Blue);
                return true;
            case DuelEventKind.Spat:
                AudioService.Play(SoundIds.Spit);
                _puffs.Blow(at + new Vector2(0, ChestHeight), new Vector2(sim.Hero.X < item.X ? -500 : 500, -60), 0.5f, 5, 8, 18, Puffs.Air);
                return true;
            case DuelEventKind.ShotCut:
                at += new Vector2(0, ChestHeight);
                AudioService.Play(SoundIds.ShotCut);
                _feel.PlayEffect(LightHit, at, facing);
                _feel.Shake(LoadedShake / 3);
                _puffs.Blow(at, new Vector2(facing * 500, -200), 1.2f, 7, 8, 18, Puffs.Air); // the bubble pops
                return true;
            case DuelEventKind.ShotBack:
                at += new Vector2(0, ChestHeight);
                AudioService.Play(SoundIds.ShotBack);
                _feel.PlayEffect(Impact, at, facing);
                _feel.Shake(LoadedShake / 2);
                return true;
            case DuelEventKind.Slammed:
                AudioService.Play(SoundIds.Stomp);
                _feel.Shake(SlamShake);
                _cracks.Add(new Vector2(item.X, groundY));
                _puffs.Blow(at + new Vector2(0, ChestHeight - 10), new Vector2(-620, -180), 0.4f, 6, 14, 26, Puffs.Dust);
                _puffs.Blow(at + new Vector2(0, ChestHeight - 10), new Vector2(620, -180), 0.4f, 6, 14, 26, Puffs.Dust);
                return true;
            case DuelEventKind.Hopped:
                AudioService.Play(SoundIds.Hop);
                _puffs.Blow(at + new Vector2(0, ChestHeight - 8), new Vector2(0, -160), 1.3f, 4, 9, 20, Puffs.Dust);
                return true;
            case DuelEventKind.Tired:
                AudioService.Play(SoundIds.Pant);
                return true;
            case DuelEventKind.Toppled:
                AudioService.Play(SoundIds.Topple);
                _feel.PlayEffect(Ring, at, facing);
                _feel.Shake(LoadedShake);
                _puffs.Blow(at + new Vector2(0, ChestHeight - 10), new Vector2(0, -620), 1.3f, 8, 15, 24, Puffs.Dust);
                return true;
            case DuelEventKind.FrontHit:
                AudioService.Play(SoundIds.Bark);
                _puffs.Blow(at + new Vector2(-facing * BarkReach, 0), new Vector2(-facing * 420, -200), 0.6f, 4, 7, 16, Puffs.Dust);
                return true;
            default:
                return false;
        }
    }
}
