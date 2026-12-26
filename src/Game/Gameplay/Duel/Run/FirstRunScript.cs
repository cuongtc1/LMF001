using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Systems.Debug;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>
/// A bot walks through the whole run on screen (--autoplay=data/debug/first_run_*.json) and takes a picture some ticks
/// after everything that happens ("shot_on": event names, "shot_delays"), and one every "shot_every" ticks. After "runs"
/// runs the game closes.
/// </summary>
public sealed class FirstRunScript
{
    private readonly RunBot _bot;
    private readonly HashSet<RunEventKind> _shotOn;
    private readonly int[] _delays;
    private readonly int _every;
    private readonly int _endTick;
    private readonly List<(int Tick, string Name)> _later = [];
    private int _tick;
    private int _runs;

    private FirstRunScript(string path)
    {
        using var document = JsonDocument.Parse(new GodotDataSource().ReadText(path));
        var root = document.RootElement;
        Seed = root.GetProperty("seed").GetUInt64();
        _runs = Number(root, "runs", 1);
        _every = Number(root, "shot_every", 0);
        _endTick = Number(root, "end_tick", int.MaxValue);
        var fighter = DuelBot.Create(root.GetProperty("bot").GetString()!, Seed, Number(root, "rhythm", 8));
        _bot = new RunBot(new TechniqueBot(fighter), root.GetProperty("way").GetString()!, root.GetProperty("explores").GetBoolean());
        _shotOn = [.. List(root, "shot_on").Select(item => Enum.Parse<RunEventKind>(item.GetString()!))];
        _delays = [.. List(root, "shot_delays").Select(item => item.GetInt32())];
    }

    /// <returns>Null when a person plays.</returns>
    public static FirstRunScript? FromArguments()
    {
        if (AutoplayRunner.RequestedScript() is not { } path)
        {
            return null;
        }

        GameLog.Info(MessageKeys.AutoplayStarted, path);
        return new FirstRunScript(path);
    }

    public ulong Seed { get; }

    public DuelInput Decide(FirstRun run) => _bot.Decide(run);

    /// <summary>Once per tick; closes the game after the last run.</summary>
    public void Step(Node stage, FirstRun run)
    {
        _tick++;
        foreach (var item in run.Events.Where(item => _shotOn.Contains(item.Kind)))
        {
            _later.AddRange(_delays.Select(delay => (_tick + delay, $"{item.Kind}")));
        }

        foreach (var (_, name) in _later.Where(shot => shot.Tick == _tick))
        {
            Screenshots.Take(stage, $"run_{_tick:00000}_{run.Room.Id}_{name}");
        }

        if (_every > 0 && _tick % _every == 0)
        {
            Screenshots.Take(stage, $"run_{_tick:00000}_{run.Room.Id}");
        }

        if (_tick >= _endTick)
        {
            stage.GetTree().Quit();
        }
    }

    /// <summary>The result is on screen: a picture, then Z like a person would press it, or the end.</summary>
    public void StepResult(Node stage, FirstRun run, int ticks)
    {
        if (ticks == 70)
        {
            Screenshots.Take(stage, $"run_{_tick:00000}_result");
        }
        else if (ticks == 75 && --_runs <= 0)
        {
            GD.Print($"[first run] {run.Phase} in {run.Room.Id}, health {run.Sim.Hero.Health.Current}, ticks {run.Stats.Ticks}");
            stage.GetTree().Quit();
        }
        else if (ticks == 80)
        {
            Input.ParseInputEvent(new InputEventAction { Action = InputActions.AttackLight, Pressed = true });
        }
        else if (ticks == 83)
        {
            Input.ParseInputEvent(new InputEventAction { Action = InputActions.AttackLight, Pressed = false });
        }
    }

    private static IEnumerable<JsonElement> List(JsonElement root, string name) => root.TryGetProperty(name, out var list) ? list.EnumerateArray() : [];

    private static int Number(JsonElement root, string name, int fallback) => root.TryGetProperty(name, out var value) ? value.GetInt32() : fallback;
}
