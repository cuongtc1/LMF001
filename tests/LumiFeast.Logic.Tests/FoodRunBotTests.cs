using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Food;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>Whole food runs, played by bots.</summary>
public sealed class FoodRunBotTests(ITestOutputHelper output)
{
    private const int Limit = 60 * 60 * 6;

    /// <summary>Not a check: prints the table (dotnet test --filter FoodRunBotTests --logger "console;verbosity=detailed").</summary>
    [Fact]
    public void Report()
    {
        foreach (var (kind, miss) in new[] { ("through", 0.0), ("human_through", 0.0), ("human_through", 0.25), ("human_run_away", 0.0), ("mash_z", 0.0) })
        {
            var runs = Enumerable.Range(1, 200).Select(seed => Play(kind, miss, (ulong)seed)).ToList();
            var fights = Enumerable.Range(0, 4).Select(fight => runs.Where(run => run.Stats.HealthAfterFight.Count > fight).Select(run => (double)run.Stats.HealthAfterFight[fight]).DefaultIfEmpty(0).Average().ToString("0"));
            output.WriteLine($"{kind,-14} miss {miss:P0}  won {runs.Count(run => run.Sim.State == DuelState.Won) / (double)runs.Count,4:P0}  health {string.Join('/', fights)}");
        }
    }

    private static FoodRun Play(string kind, double miss, ulong seed)
    {
        var game = TestData.Game;
        var run = new FoodRun(game.FoodRun, game.Duel, game.AttackSet(game.Duel.Hero.AttackSet), seed, false);
        var bot = new ForgetfulBot(DuelBot.Create(kind, seed * 7919, 8), miss, new SeededRandom(seed * 31));
        for (var i = 0; i < Limit && !run.IsOver; i++)
        {
            run.Step(bot.Decide(run.Sim));
        }

        Assert.True(run.IsOver, $"{kind} {seed} is stuck");
        return run;
    }
}
