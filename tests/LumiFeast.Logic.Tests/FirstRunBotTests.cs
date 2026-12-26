using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;
using LumiFeast.Logic.Duel.Run;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>Whole runs, from the meadow to the boss: can they be won, how long do they take, and does anybody get stuck?</summary>
public sealed class FirstRunBotTests(ITestOutputHelper output)
{
    private const int Runs = 40;
    private const int TicksPerSecond = 60;
    private const int Limit = TicksPerSecond * 60 * 20;

    /// <summary>A person who dodges well misses about one dash in eight.</summary>
    private const double Forgets = 0.12;

    [Theory]
    [InlineData("reader", 0, "nest")]
    [InlineData("human_reader", 0, "nest")]
    [InlineData("human_reader", 0, "den")]
    [InlineData("human_reader", Forgets, "nest")]
    [InlineData("human_reader", Forgets, "den")]
    [InlineData("human_through", 0, "nest")]
    [InlineData("human_dasher", 0, "nest")]
    [InlineData("mash_z", 0, "nest")]
    public void Every_run_comes_to_an_end(string kind, double forgets, string way)
    {
        var runs = Play(kind, forgets, way);
        var won = runs.Where(run => run.Phase == RunPhase.Won).ToList();
        output.WriteLine($"{kind} -{forgets:0.00} {way}: won {won.Count}/{Runs}");
        if (won.Count > 0)
        {
            output.WriteLine($"  time {Average(won, run => run.Stats.Ticks / 3600f):0.0} min, boss {Average(won, run => run.Stats.TicksIn[RunRoomKind.Boss] / 60f):0} s, hits {Average(won, run => run.Stats.Hits):0.0}, rain {Average(won, run => run.Stats.RainHits):0.0}, health left {Average(won, run => run.Sim.Hero.Health.Current):0}, dodges {Average(won, run => run.Stats.Dodges):0}");
        }

        output.WriteLine("  fell in " + string.Join(", ", runs.Where(run => run.Phase == RunPhase.Lost).GroupBy(run => run.Room.Id).Select(group => $"{group.Key} {group.Count()}")));
        output.WriteLine("  hits in " + string.Join(", ", runs[0].Map.Rooms.Select(room => (room.Id, Hits: runs.Sum(run => run.Stats.HitsIn.GetValueOrDefault(room.Id)) / (float)Runs)).Where(item => item.Hits > 0).Select(item => $"{item.Id} {item.Hits:0.0}")));
        Assert.Empty(runs.Where(run => !run.IsOver).Select(run => $"stuck in {run.Room.Id}, {run.Phase}"));
    }

    /// <summary>Whoever dashes at everything and holds X only under blue learned the lesson of the fork: at the boss the rain is no danger any more.</summary>
    [Fact]
    public void Who_holds_X_under_blue_is_not_hurt_by_the_rain()
    {
        var runs = Play("human_dasher", 0, "nest");
        Assert.True(runs.Count(run => run.Map.StateOf(run.Map.Room("hollow")).Visited) > Runs / 2);
        Assert.All(runs, run => Assert.Equal(0, run.Stats.RainHits));
    }

    [Fact]
    public void Mad_key_presses_never_break_a_run()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var random = new SeededRandom(seed);
            var run = FirstRunTests.New(seed);
            var walk = 1;
            for (var i = 0; i < TicksPerSecond * 60 * 3; i++)
            {
                walk = i % 40 == 0 ? random.NextInt(-1, 3) : walk;
                run.Step(new DuelInput(Math.Min(walk, 1), Now(0.05), Now(0.5), Now(0.04), Now(0.1), Now(0.05), Now(0.2), Now(0.3), Now(0.05)));
                Assert.InRange(run.Sim.Hero.X, -60, run.Room.Width + 60);
                Assert.True(run.Sim.Hero.Y <= 0);
                Assert.All(run.Sim.Monsters, monster => Assert.InRange(monster.X, 0, run.Room.Width));
            }

            bool Now(double chance) => random.NextDouble() < chance;
        }
    }

    private static List<FirstRun> Play(string kind, double forgets, string way) => [.. Enumerable.Range(1, Runs).AsParallel().Select(seed =>
    {
        var run = FirstRunTests.New((ulong)seed);
        var fighter = DuelBot.Create(kind, (ulong)seed, 8);
        var bot = new RunBot(new TechniqueBot(forgets > 0 ? new ForgetfulBot(fighter, forgets, new SeededRandom((ulong)seed)) : fighter), way, seed % 2 == 0);
        for (var i = 0; i < Limit && !run.IsOver; i++)
        {
            run.Step(bot.Decide(run));
        }

        return run;
    })];

    private static float Average(IReadOnlyList<FirstRun> runs, Func<FirstRun, float> value) => runs.Average(value);
}
