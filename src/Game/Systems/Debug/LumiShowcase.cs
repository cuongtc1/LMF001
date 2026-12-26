using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel;
using LumiFeast.Game.Gameplay.Player;
using LumiFeast.Logic.Data;

namespace LumiFeast.Game.Systems.Debug;

/// <summary>
/// Shows Lumi's clips one after another, without rules or monsters. Open scenes/levels/combat_test/lumi_showcase.tscn;
/// "-- --only=name" shows one step again and again.
/// </summary>
public partial class LumiShowcase : Node2D
{
    private const string OnlyArgument = "--only=";
    private const string DishPicture = "res://assets/ui/icons/food/roast_mushrooms.png";
    private const string Release = "guard_release";
    private const float FloorY = 0;
    private const float HeroX = -400;
    private const float DropHeight = 520;
    private const float BladeHeight = 212;
    private const float DropSpeed = 17;
    private const float DropSize = 13;
    private const int DropEvery = 13;
    private const int LastDrop = 30; // the rain ends before she lets go
    private const int ReleaseContact = 10;
    private const int ReleaseLive = 5;
    private const int ReleaseAfter = 15;
    private static readonly Color Sky = new("8fb4cf");
    private static readonly Color Grass = new("5b7a52");
    private static readonly Color Mark = new("7f9f6a");
    private static readonly Color Drop = new("c06fd6");
    private static readonly Color Fire = new("ffb14a");

    private readonly SpineDuelHero _hero = new();
    private readonly Camera2D _camera = new() { Zoom = Vector2.One * 1.2f };
    private readonly Label _label = new() { Position = new Vector2(24, 20) };
    private readonly List<Vector2> _drops = [];
    private List<Step> _steps = [];
    private Vector2 _at = new(HeroX, FloorY);
    private Vector2 _speed;
    private int _step;
    private int _tick;
    private int _swing;
    private bool _campfire;

    private sealed record Step(string Name, int Ticks, float Speed = 0, bool Dash = false, string? Pose = null, string? Attack = null, bool Rain = false, bool Eat = false, bool Campfire = false);

    public override void _Ready()
    {
        if (GameServices.Data is null)
        {
            GameServices.Load();
        }

        var data = GameServices.Data!;
        var view = data.Character(GameConstants.PlayerCharacterId).SpineView;
        var moves = data.AttackSet(data.Duel.Hero.AttackSet);
        var slash = moves.Attacks.First(item => item.Id == "z3") with { Id = Release, StartupTicks = ReleaseContact, ActiveTicks = ReleaseLive, RecoveryTicks = ReleaseAfter };
        _hero.Setup(view, moves with { Attacks = [.. moves.Attacks, slash] });
        AddChild(_hero);
        AddChild(_camera);
        _camera.MakeCurrent();
        var screen = new CanvasLayer();
        AddChild(screen);
        screen.AddChild(_label);
        RenderingServer.SetDefaultClearColor(Sky);
        _steps =
        [
            new("ready stance", 70),
            new("guard_high: raise and hold", 40, Pose: "guard_high"),
            new("guard_high: under a rain", 150, Pose: "guard_high", Rain: true),
            new("guard_release: the loaded slash", ReleaseContact + ReleaseLive + ReleaseAfter, Attack: Release),
            new("ready stance", 40),
            new("guard_high: up", 40, Pose: "guard_high"),
            new("guard_high: let go", 40),
            new("guard_high: on the way", 30, Speed: 430),
            new("guard_high: out of a run", 40, Pose: "guard_high"),
            new("guard_high: and on", 40, Speed: 430),
            new("ready stance", 30),
            new("camp_sit: plants the sword, sits, warms her hands", 250, Pose: "camp_sit", Campfire: true),
            new("camp_sit_out: gets up", 70, Campfire: true),
            new("pickup: standing", 50, Eat: true),
            new("pickup: running up", 40, Speed: 430),
            new("pickup: while running", 50, Speed: 430, Eat: true),
            new("pickup: stops", 50),
            new("long way: run", 150, Speed: 430),
            new("long way: dash", 12, Speed: 430, Dash: true),
            new("long way: run on", 60, Speed: 430),
            new("long way: stop", 40),
            new("long way: slow", 60, Speed: 300),
            new("long way: sprint", 90, Speed: 720),
            new("long way: stop from the sprint", 40),
            new("victory", 160, Pose: "victory"),
            new("victory: ends", 40),
        ];
        if (OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith(OnlyArgument, StringComparison.Ordinal)) is { } only)
        {
            _steps = _steps.Where(step => step.Name.Contains(only[OnlyArgument.Length..], StringComparison.Ordinal)).Append(new Step("ready stance", 40)).ToList();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        var step = _steps[_step];
        if (_tick == 0)
        {
            StartStep(step);
        }

        _speed.X = Mathf.MoveToward(_speed.X, step.Dash ? 1150 : step.Speed, step.Dash ? 1150 : 100);
        _at.X += _speed.X / Engine.PhysicsTicksPerSecond;
        Rain(step.Rain);
        if (step.Attack is not null && _tick > ReleaseContact + ReleaseLive)
        {
            _hero.Charge = Mathf.Max(0, _hero.Charge - 0.08f);
        }

        _hero.Position = _at;
        _hero.Show(new ViewState(1, _speed.X, 0, true, step.Dash, false, false, step.Attack is not null, step.Attack ?? string.Empty, _swing, (float)_tick / step.Ticks, false, false, false, false, false));
        _camera.Position = _at + new Vector2(60, -190);
        _label.Text = $"{step.Name}   tick {_tick}";
        QueueRedraw();
        if (++_tick < step.Ticks)
        {
            return;
        }

        _tick = 0;
        if (++_step == _steps.Count)
        {
            _step = 0;
            if (OS.HasFeature("movie"))
            {
                GetTree().Quit();
            }
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(_at.X - 1200, FloorY, 2400, 600), Grass);
        for (var x = Mathf.Floor((_at.X - 1000) / 100) * 100; x < _at.X + 1000; x += 100)
        {
            DrawRect(new Rect2(x, FloorY, 6, 16), Mark);
        }

        foreach (var drop in _drops)
        {
            DrawCircle(drop, DropSize, Drop);
        }

        if (_campfire)
        {
            var flicker = 1 + (0.12f * Mathf.Sin(Engine.GetPhysicsFrames() * 0.4f));
            DrawCircle(new Vector2(_at.X + 190, FloorY - 26), 34 * flicker, Fire);
            DrawCircle(new Vector2(_at.X + 190, FloorY - 20), 18 * flicker, Colors.LightYellow);
        }
    }

    private void StartStep(Step step)
    {
        _hero.Lumi.Pose = step.Pose;
        _campfire = step.Campfire;
        if (step.Attack is not null)
        {
            _swing++;
        }

        if (step.Eat)
        {
            _hero.Lumi.Eat(GD.Load<Texture2D>(DishPicture));
        }
    }

    /// <summary>Balls fall on the blade; every one loads the sword a little.</summary>
    private void Rain(bool falling)
    {
        if (falling && _tick % DropEvery == 0 && _tick < _steps[_step].Ticks - LastDrop)
        {
            _drops.Add(_at + new Vector2(-70 + (_tick * 37 % 90), -DropHeight));
        }

        for (var index = _drops.Count - 1; index >= 0; index--)
        {
            _drops[index] += new Vector2(0, DropSpeed);
            if (_drops[index].Y < FloorY - BladeHeight)
            {
                continue;
            }

            _drops.RemoveAt(index);
            _hero.Charge = Mathf.Min(1, _hero.Charge + 0.12f);
            _hero.Lumi.PlayOver("guard_high_hit");
        }
    }
}
