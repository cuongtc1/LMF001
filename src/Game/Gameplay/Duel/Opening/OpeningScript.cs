using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Systems.Debug;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Opening;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>
/// A bot plays the opening on screen (--autoplay=data/debug/opening_*.json): "bot", "explores", "reads", "from" (a room),
/// a picture every "shot_every" ticks and some "shot_delays" after the events of "shot_on"; it ends after "end_tick" ticks.
/// </summary>
public sealed class OpeningScript
{
    private readonly OpeningBot _bot;
    private readonly int _every;
    private readonly int _endTick;
    private readonly HashSet<string> _shotOn;
    private readonly int[] _delays;
    private readonly List<(int Tick, string Name)> _later = [];
    private int _tick;

    private OpeningScript(string path)
    {
        using var document = JsonDocument.Parse(new GodotDataSource().ReadText(path));
        var root = document.RootElement;
        Seed = root.GetProperty("seed").GetUInt64();
        From = root.TryGetProperty("from", out var from) ? from.GetString() : null;
        _every = root.TryGetProperty("shot_every", out var every) ? every.GetInt32() : 0;
        _endTick = root.TryGetProperty("end_tick", out var end) ? end.GetInt32() : int.MaxValue;
        _shotOn = root.TryGetProperty("shot_on", out var on) ? [.. on.EnumerateArray().Select(item => item.GetString()!)] : [];
        _delays = root.TryGetProperty("shot_delays", out var delays) ? [.. delays.EnumerateArray().Select(item => item.GetInt32())] : [0];
        _bot = new OpeningBot(DuelBot.Create(root.GetProperty("bot").GetString()!, Seed, 8), root.GetProperty("explores").GetBoolean(), root.GetProperty("reads").GetBoolean());
    }

    public ulong Seed { get; }

    public string? From { get; }

    /// <returns>Null when a person plays.</returns>
    public static OpeningScript? FromArguments()
    {
        if (AutoplayRunner.RequestedScript() is not { } path)
        {
            return null;
        }

        GameLog.Info(MessageKeys.AutoplayStarted, path);
        return new OpeningScript(path);
    }

    public DuelInput Decide(OpeningStory story) => _bot.Decide(story);

    public void Step(Node stage, OpeningStory story)
    {
        _tick++;
        foreach (var name in story.Events.Select(item => $"{item.Kind}").Concat(story.Sim.Events.Select(item => $"{item.Kind}")).Where(_shotOn.Contains))
        {
            _later.AddRange(_delays.Select(delay => (_tick + delay, name)));
        }

        var due = _later.Where(shot => shot.Tick == _tick).Select(shot => shot.Name).ToList();
        if (due.Count > 0 || (_every > 0 && _tick % _every == 0))
        {
            Screenshots.Take(stage, $"op_{_tick:00000}_{story.Room.Id}_{string.Join('_', due)}");
        }

        if (_tick >= _endTick || story.EndTicks > 260)
        {
            GD.Print($"[opening] {story.Phase} in {story.Room.Id}, ticks {_tick}, rice {story.Rice}, hits {story.Stats.Hits}");
            stage.GetTree().Quit();
        }
    }
}
