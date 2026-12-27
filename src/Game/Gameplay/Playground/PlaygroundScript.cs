using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel;
using LumiFeast.Game.Systems.Debug;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>
/// A bot in the playground (--autoplay=data/debug/playground_*.json). It takes a picture at every tick in "shots" and
/// some ticks after an event ("shot_on": [event or event:name, ticks later, how many]), and closes the game at
/// "end_tick". With "hands" it presses real keys, which checks the keyboard path too.
/// </summary>
public sealed class PlaygroundScript
{
    private readonly PlayBot _bot;
    private readonly bool _hands;
    private readonly int _endTick;
    private readonly HashSet<int> _shots;
    private readonly List<ShotOn> _shotOn;
    private readonly List<(int Tick, string Name)> _later = [];
    private readonly HashSet<Key> _down = [];
    private int _tick;

    private PlaygroundScript(string path)
    {
        using var document = JsonDocument.Parse(new GodotDataSource().ReadText(path));
        var root = document.RootElement;
        Seed = root.GetProperty("seed").GetUInt64();
        _bot = PlayBot.Create(root.GetProperty("bot").GetString()!);
        _hands = root.TryGetProperty("hands", out var hands) && hands.GetBoolean();
        _endTick = root.GetProperty("end_tick").GetInt32();
        _shots = [.. List(root, "shots").Select(item => item.GetInt32())];
        _shotOn = [.. List(root, "shot_on").Select(item => new ShotOn(item[0].GetString()!, item[1].GetInt32()) { Left = item[2].GetInt32() })];
    }

    public ulong Seed { get; }

    /// <returns>Null when a person plays.</returns>
    public static PlaygroundScript? FromArguments()
    {
        if (AutoplayRunner.RequestedScript() is not { } path)
        {
            return null;
        }

        GameLog.Info(MessageKeys.AutoplayStarted, path);
        return new PlaygroundScript(path);
    }

    public DuelInput Decide(PlaySim sim)
    {
        var wanted = _bot.Decide(sim);
        if (!_hands)
        {
            return wanted;
        }

        Hold(Key.Left, wanted.MoveX < 0);
        Hold(Key.Right, wanted.MoveX > 0);
        Hold(Key.Up, wanted.JumpPressed || wanted.JumpHeld);
        Hold(Key.Down, wanted.DownHeld);
        Hold(Key.Shift, wanted.DashPressed);
        Hold(Key.Z, wanted.SlashPressed);
        return PlayerButtons.Read();
    }

    /// <summary>After everything of this tick is on screen.</summary>
    public void Step(Node stage, PlaySim sim)
    {
        _tick++;
        foreach (var item in sim.Events)
        {
            foreach (var shot in _shotOn.Where(shot => shot.Left > 0 && (shot.When == item.Kind.ToString() || shot.When == $"{item.Kind}:{item.Name}")))
            {
                shot.Left--;
                _later.Add((_tick + shot.Delay, $"play_{_tick + shot.Delay:0000}_{item.Kind}"));
            }
        }

        if (_shots.Contains(_tick))
        {
            Screenshots.Take(stage, $"play_{_tick:0000}");
        }

        foreach (var (_, name) in _later.Where(shot => shot.Tick == _tick))
        {
            Screenshots.Take(stage, name);
        }

        _later.RemoveAll(shot => shot.Tick <= _tick);
        if (_tick == _endTick)
        {
            GD.Print($"[playground] ticks {_tick}, healed {sim.HealedCount}, best in the air {sim.BestAir}, damage {sim.DamageTaken}");
            stage.GetTree().Quit();
        }
    }

    private void Hold(Key key, bool down)
    {
        if (down ? _down.Add(key) : _down.Remove(key))
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        }
    }

    private static IEnumerable<JsonElement> List(JsonElement root, string name) =>
        root.TryGetProperty(name, out var list) ? list.EnumerateArray().ToList() : [];

    private sealed class ShotOn(string when, int delay)
    {
        public string When { get; } = when;

        public int Delay { get; } = delay;

        public int Left { get; set; }
    }
}
