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
    private const float LoadedShake = 14;
    private const int LoadedPuffs = 14;
    private const int SparkTicks = 4;
    private const string HeavyHit = "hit_heavy";
    private const string Ring = "slash_ring";
    private static readonly Color Wet = new("7db8ff");

    private readonly RainView _rain = new();
    private readonly RandomNumberGenerator _random = new();
    private Puffs _puffs = null!;
    private GameFeel _feel = null!;
    private int _tick;

    public void Setup(Puffs puffs, GameFeel feel)
    {
        _puffs = puffs;
        _feel = feel;
        AddChild(_rain);
        _rain.Setup(puffs);
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step(DuelSim sim, float groundY)
    {
        _tick++;
        _rain.Step(sim, groundY);
        var hero = sim.Hero;
        if (hero.LoadShare > 0 && _tick % SparkTicks == 0)
        {
            var from = new Vector2(hero.X + _random.RandfRange(-55, 55), groundY + hero.Y - _random.RandfRange(20, 170));
            _puffs.Blow(from, new Vector2(0, -260), 0.2f, 1, 3 + (5 * hero.LoadShare), 22, Puffs.Blue);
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
            default:
                return false;
        }
    }
}
