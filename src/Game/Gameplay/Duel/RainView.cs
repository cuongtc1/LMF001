using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// The blue attack: during the warning the light goes and the whole floor glows blue, then drops fall everywhere. They
/// burst on the raised guard and leave a dry place under it. Only a picture: the rule is <see cref="DuelHero.StandInRain"/>.
/// </summary>
public partial class RainView : Node2D
{
    private const float ViewHeight = 1000;
    private const float DropSpeed = 1500;
    private const float Slant = -130;
    private const int DropsPerTick = 9;
    private const int FallTicks = (int)(ViewHeight / DropSpeed / TickSeconds);
    private const float DomeWidth = 105;
    private const float DomeTop = 205;
    private const float DarkTo = 0.4f;
    private const float FloorTo = 0.9f;
    private const float Fade = 0.04f;
    private const float FloorBand = 60;
    private const int CaughtSoundTicks = 7;
    private const int FallSoundTicks = 24;
    private const float TickSeconds = 1f / 60f;
    private const int BehindBodies = -4;

    private static readonly Color Dark = new("0a1c4a");
    private static readonly Color Floor = new("4f9dff");
    private static readonly Color Drop = new("bfe4ff");
    private static readonly Color DropLine = new("2a5fc0");

    private readonly List<Vector2> _drops = [];
    private readonly RandomNumberGenerator _random = new();
    private readonly ColorRect _dark = new() { ZIndex = BehindBodies - 2, Color = Dark, MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly ColorRect _floor = new() { ZIndex = BehindBodies, Color = Floor, MouseFilter = Control.MouseFilterEnum.Ignore };
    private Puffs _puffs = null!;

    /// <summary>A drop burst on the guard; not for every single one, so it stays a beat.</summary>
    public event Action? Caught;

    private float _shown;
    private int _tick;

    public void Setup(Puffs puffs)
    {
        _puffs = puffs;
        ZIndex = GameConstants.PlayerZIndex + 3;
        _dark.ZAsRelative = false;
        _floor.ZAsRelative = false;
        AddChild(_dark);
        AddChild(_floor);
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step(DuelSim sim, float groundY)
    {
        _tick++;
        var monster = sim.Monsters.FirstOrDefault(found => found is { IsAttacking: true, Move.Rain: not null });
        _shown = Mathf.MoveToward(_shown, monster is null ? 0 : 1, Fade);
        ShowLight(sim.Def.Arena.Width, groundY);
        // a drop is on its way for a while: the first ones land when the rain starts to count, the last ones when it ends
        if (monster is not null && (monster.IsRaining ? monster.TicksLeft > FallTicks : monster.TicksLeft <= FallTicks))
        {
            Pour(groundY);
        }

        Fall(sim.Hero, groundY);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var tail = new Vector2(Slant, DropSpeed).Normalized() * 52;
        foreach (var drop in _drops)
        {
            DrawLine(drop - tail, drop, new Color(DropLine, 0.6f), 13);
            DrawCircle(drop, 13, DropLine);
            DrawLine(drop - tail, drop, new Color(Drop, 0.85f), 6);
            DrawCircle(drop, 9, Drop);
            DrawCircle(drop - (Vector2.One * 3), 3, Colors.White);
        }
    }

    private void ShowLight(float width, float groundY)
    {
        _dark.Position = new Vector2(-400, groundY - 1400);
        _dark.Size = new Vector2(width + 800, 1400);
        _dark.Color = new Color(Dark, _shown * DarkTo);
        var beat = 0.75f + (0.25f * Mathf.Sin(_tick * 0.21f));
        _floor.Position = new Vector2(-400, groundY);
        _floor.Size = new Vector2(width + 800, FloorBand);
        _floor.Color = new Color(Floor, _shown * FloorTo * beat);
    }

    private void Pour(float groundY)
    {
        var view = GetViewport().GetCamera2D();
        var half = GetViewportRect().Size.X / view.Zoom.X / 2;
        for (var i = 0; i < DropsPerTick; i++)
        {
            _drops.Add(new Vector2(view.GetScreenCenterPosition().X + _random.RandfRange(-half - 100, half + 200), groundY - ViewHeight + _random.RandfRange(-60, 60)));
        }

        if (_tick % FallSoundTicks == 0)
        {
            AudioService.Play(SoundIds.RainFall);
        }
    }

    private void Fall(DuelHero hero, float groundY)
    {
        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            _drops[i] += new Vector2(Slant, DropSpeed) * TickSeconds;
            var side = _drops[i].X - hero.X;
            var caught = hero.Guard.IsUp && Mathf.Abs(side) < DomeWidth && _drops[i].Y > groundY + hero.Y - DomeTop + (Mathf.Abs(side) * 0.6f);
            if (!caught && _drops[i].Y < groundY)
            {
                continue;
            }

            if (caught)
            {
                _puffs.Blow(_drops[i], new Vector2(side * 5, -420), 0.7f, 2, 6, 16, Puffs.Blue);
                if (_tick % CaughtSoundTicks == 0)
                {
                    AudioService.Play(SoundIds.DropCaught);
                    Caught?.Invoke();
                }
            }
            else if (i % 2 == 0)
            {
                _puffs.Blow(_drops[i], new Vector2(0, -190), 0.9f, 1, 7, 13, Puffs.Blue);
            }

            _drops.RemoveAt(i);
        }
    }
}
