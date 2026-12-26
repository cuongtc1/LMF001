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
/// runs the game closes. With "hands" the bot presses real keys, which checks the keyboard path too; "keys" are extra
/// presses at odd moments: [event name or name:room, ticks later, key, ticks held], and "mad_keys" is the chance of any
/// key in any tick.
/// </summary>
public sealed class FirstRunScript
{
    private const string AtStart = "Start";

    /// <summary>A finger does not leave a key faster than this.</summary>
    private const int TapTicks = 4;
    private const int LongestMadPress = 90;
    private static readonly Key[] AllKeys = [Key.Left, Key.Right, Key.Up, Key.Down, Key.Shift, Key.Z, Key.X, Key.C];

    private readonly RunBot _bot;
    private readonly bool _hands;
    private readonly double _madKeys;
    private readonly SeededRandom _random;
    private readonly List<(string When, int Delay, Key Key, int Held)> _plan;
    private readonly List<(int From, int To, Key Key)> _presses = [];
    private readonly HashSet<Key> _down = [];
    private readonly HashSet<string> _shotOn;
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
        _hands = root.TryGetProperty("hands", out var hands) && hands.GetBoolean();
        _madKeys = root.TryGetProperty("mad_keys", out var mad) ? mad.GetDouble() : 0;
        _random = new SeededRandom(Seed);
        _plan = [.. List(root, "keys").Select(item => (item[0].GetString()!, item[1].GetInt32(), OS.FindKeycodeFromString(item[2].GetString()!), item[3].GetInt32()))];
        Plan(AtStart);
        _shotOn = [.. List(root, "shot_on").Select(item => item.GetString()!)];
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

    public DuelInput Decide(FirstRun run)
    {
        var wanted = _bot.Decide(run);
        if (!_hands)
        {
            return wanted;
        }

        Press(wanted);
        return PlayerButtons.Read();
    }

    /// <summary>Moves the fingers: what the bot wants and what the script adds, as key events like those of a keyboard.</summary>
    private void Press(in DuelInput wanted)
    {
        var lifted = new HashSet<Key>();
        Tap(Key.Up, wanted.JumpPressed);
        Tap(Key.Shift, wanted.DashPressed);
        Tap(Key.Z, wanted.SlashPressed);
        Tap(Key.X, wanted.GuardPressed);
        if (_random.NextDouble() < _madKeys)
        {
            _presses.Add((_tick, _tick + _random.NextInt(1, LongestMadPress), AllKeys[_random.NextInt(0, AllKeys.Length)]));
        }

        _presses.RemoveAll(press => press.To <= _tick);
        var down = _presses.Where(press => press.From <= _tick).Select(press => press.Key).ToHashSet();
        if (!down.Overlaps([Key.Left, Key.Right])) // the script may turn her around
        {
            Hold(Key.Left, wanted.MoveX < 0);
            Hold(Key.Right, wanted.MoveX > 0);
        }

        Hold(Key.Up, wanted.JumpHeld);
        Hold(Key.Z, wanted.SlashHeld);
        Hold(Key.X, wanted.GuardHeld);
        Hold(Key.Down, wanted.DownHeld);
        down.ExceptWith(lifted);
        MoveTo(down);

        void Tap(Key key, bool now)
        {
            if (!now || _presses.Any(press => press.Key == key && press.From > _tick - TapTicks))
            {
                return; // still on its way down
            }

            _presses.Add((_tick, _tick + TapTicks, key));
            if (_down.Contains(key))
            {
                lifted.Add(key); // a key that is down has to come up before it can be pressed again
            }
        }

        void Hold(Key key, bool held)
        {
            if (held)
            {
                down.Add(key);
            }
        }
    }

    private void MoveTo(HashSet<Key> down)
    {
        foreach (var key in AllKeys.Where(key => down.Contains(key) != _down.Contains(key)))
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down.Contains(key) });
        }

        Input.FlushBufferedEvents(); // seen in this very tick
        _down.Clear();
        _down.UnionWith(down);
    }

    /// <summary>Keys held through the end of a run come up before the next press.</summary>
    private void LetGo()
    {
        _presses.Clear();
        MoveTo([]);
    }

    /// <summary>The extra presses that belong to this event, each once.</summary>
    private void Plan(string happened)
    {
        foreach (var step in _plan.Where(step => step.When == happened).ToList())
        {
            _presses.Add((_tick + step.Delay, _tick + step.Delay + step.Held, step.Key));
            _plan.Remove(step);
        }
    }

    /// <summary>Once per tick; closes the game after the last run.</summary>
    public void Step(Node stage, FirstRun run)
    {
        _tick++;
        foreach (var name in run.Events.Select(item => $"{item.Kind}").Concat(run.Sim.Events.Select(item => $"{item.Kind}")))
        {
            Plan(name);
            Plan($"{name}:{run.Room.Id}");
            if (_shotOn.Contains(name))
            {
                _later.AddRange(_delays.Select(delay => (_tick + delay, name)));
            }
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
            LetGo();
            Screenshots.Take(stage, $"run_{_tick:00000}_result");
        }
        else if (ticks == 75 && --_runs <= 0)
        {
            GD.Print($"[first run] {run.Phase} in {run.Room.Id}, health {run.Sim.Hero.Health.Current}, ticks {run.Stats.Ticks}");
            stage.GetTree().Quit();
        }
        else if (ticks == 80)
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Z, Keycode = Key.Z, Pressed = true });
        }
        else if (ticks == 83)
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Z, Keycode = Key.Z, Pressed = false });
        }
    }

    private static IEnumerable<JsonElement> List(JsonElement root, string name) => root.TryGetProperty(name, out var list) ? list.EnumerateArray() : [];

    private static int Number(JsonElement root, string name, int fallback) => root.TryGetProperty(name, out var value) ? value.GetInt32() : fallback;
}
