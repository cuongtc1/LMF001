using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// A bot fight on screen (--autoplay=data/debug/duel_*.json), with screenshots at given ticks or on the frame where
/// something happens ("shot_on": event names, "shot_count": how many of each, "shot_delay": this many ticks later). With "keys" instead of "bot", real key
/// events go through the input map, which checks the keyboard path too.
/// </summary>
public sealed class DuelScript
{
    private const int DefaultRhythm = 8;

    private readonly DuelBot? _bot;
    private readonly List<(int Tick, Key Key, bool Pressed)> _keys = [];
    private readonly HashSet<int> _shotTicks;
    private readonly Dictionary<DuelEventKind, int> _shotsLeft;
    private readonly List<(int Tick, string Name)> _later = [];
    private readonly int _shotDelay;
    private int _tick;

    public DuelScript(string path)
    {
        using var document = JsonDocument.Parse(new GodotDataSource().ReadText(path));
        var root = document.RootElement;
        Seed = Number(root, "seed", 1);
        Wave = Number(root, "wave", 0);
        EndTick = Number(root, "end_tick", 600);
        Spawns = root.TryGetProperty("spawns", out var spawns) ? [.. spawns.EnumerateArray().Select(item => new DuelSpawnDef(item[0].GetString()!, item[1].GetSingle()))] : [];
        if (root.TryGetProperty("keys", out var keys))
        {
            foreach (var step in keys.EnumerateArray())
            {
                var key = OS.FindKeycodeFromString(step[1].GetString()!);
                _keys.Add((step[0].GetInt32(), key, true));
                _keys.Add((step[0].GetInt32() + step[2].GetInt32(), key, false));
            }
        }
        else
        {
            var kind = root.GetProperty("bot").GetString()!;
            _bot = DuelBot.Create(kind, (ulong)Seed, Number(root, "rhythm", DefaultRhythm));
            NeedsGuard = DuelBot.NeedsGuard(kind);
            if (root.TryGetProperty("food", out var food))
            {
                FoodRun = true;
                FoodBot = FoodPlan.All.FirstOrDefault(plan => plan.Id == food.GetString()) is { } plan ? new FoodBot(_bot, plan) : null;
            }
        }

        _shotTicks = root.TryGetProperty("screenshots", out var ticks) ? ticks.EnumerateArray().Select(item => item.GetInt32()).ToHashSet() : [];
        _shotDelay = Number(root, "shot_delay", 0);
        var count = Number(root, "shot_count", 1);
        _shotsLeft = root.TryGetProperty("shot_on", out var kinds)
            ? kinds.EnumerateArray().ToDictionary(item => Enum.Parse<DuelEventKind>(item.GetString()!), _ => count)
            : [];
    }

    public int Seed { get; }

    public int Wave { get; }

    /// <summary>A fight of its own instead of one from the arena file: "spawns": [["beetle", 1300], ...].</summary>
    public IReadOnlyList<DuelSpawnDef> Spawns { get; }

    /// <summary>The food run instead of a single fight; "food" names a <see cref="FoodPlan"/>, or "none" for the run without food.</summary>
    public bool FoodRun { get; }

    public FoodBot? FoodBot { get; }

    public int EndTick { get; }

    /// <summary>The script plays with X as a parry.</summary>
    public bool NeedsGuard { get; }

    public bool Finished => _tick >= EndTick;

    public bool UsesKeys => _bot is null;

    public DuelInput Decide(DuelSim sim) => _bot!.Decide(sim);

    /// <summary>Presses and releases the scripted keys of this tick: [tick, key name, ticks held].</summary>
    public void PressKeys()
    {
        foreach (var (_, key, pressed) in _keys.Where(step => step.Tick == _tick))
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed });
        }
    }

    /// <returns>A file name when this tick should be photographed.</returns>
    public string? Shot(IReadOnlyList<DuelEvent> events)
    {
        _tick++;
        foreach (var item in events)
        {
            if (_shotsLeft.TryGetValue(item.Kind, out var left) && left > 0)
            {
                _shotsLeft[item.Kind] = left - 1;
                _later.Add((_tick + _shotDelay, $"{item.Kind}{item.Name}"));
            }
        }

        if (_later.LastOrDefault(shot => shot.Tick == _tick) is { Name: { } name })
        {
            return $"duel_{_tick}_{name}";
        }

        return _shotTicks.Contains(_tick) ? $"duel_{_tick}" : null;
    }

    private static int Number(JsonElement root, string name, int fallback) => root.TryGetProperty(name, out var value) ? value.GetInt32() : fallback;
}
