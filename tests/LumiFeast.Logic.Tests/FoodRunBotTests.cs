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
        foreach (var (kind, miss) in new[] { ("through", 0.0), ("human_through", 0.0), ("human_through", 0.25), ("human_run_away", 0.0) })
        {
            foreach (var plan in FoodPlan.All.Prepend(null))
            {
                output.WriteLine($"{kind,-14} miss {miss,4:P0}  {plan?.Id ?? "no food (key 6)",-15} {new Score(kind, miss, plan)}");
            }
        }
    }

    /// <summary>Softer than the combat test, and neither eating nor giving is the one right answer.</summary>
    [Fact]
    public void Runs_can_be_won_and_no_plan_is_far_ahead()
    {
        Assert.True(new Score("human_through", 0, null).WinRate >= 0.8);
        Assert.True(new Score("human_through", 0.25, null).WinRate >= 0.4);
        var plans = FoodPlan.All.Where(plan => !plan.KeepLast).Select(plan => new Score("human_through", 0.25, plan).WinRate).ToList();
        Assert.True(plans.Max() - plans.Min() <= 0.12, string.Join(' ', plans));
    }

    private static FoodRun Play(string kind, double miss, ulong seed, FoodPlan? plan)
    {
        var game = TestData.Game;
        var run = new FoodRun(game.FoodRun, game.Duel, game.AttackSet(game.Duel.Hero.AttackSet), seed, plan is not null);
        var fighter = new ForgetfulBot(DuelBot.Create(kind, seed * 7919, 8), miss, new SeededRandom(seed * 31));
        var bot = plan is null ? null : new FoodBot(fighter, plan);
        for (var i = 0; i < Limit && !run.IsOver; i++)
        {
            run.Step(bot?.Decide(run) ?? fighter.Decide(run.Sim));
        }

        Assert.True(run.IsOver, $"{kind} {plan?.Id} {seed} is stuck: fight {run.Sim.Wave + 1}, {run.Phase}, hero {run.Sim.Hero.X:0} hp {run.Sim.Hero.Health.Current} ease {run.Sim.Hero.IsAtEase}, {string.Join(',', run.Sim.Monsters.Select(monster => $"{monster.Def.Id} {monster.State} {monster.X:0} hp {monster.Health.Current}"))}");
        return run;
    }

    private sealed class Score
    {
        private const int Runs = 300;
        private readonly List<FoodRun> _runs;

        public Score(string kind, double miss, FoodPlan? plan) => _runs = [.. Enumerable.Range(1, Runs).AsParallel().Select(seed => Play(kind, miss, (ulong)seed, plan))];

        public double WinRate => _runs.Count(run => run.Sim.State == DuelState.Won) / (double)Runs;

        public override string ToString()
        {
            var fights = Enumerable.Range(0, 4).Select(fight => _runs.Where(run => run.Stats.HealthAfterFight.Count > fight).Select(run => (double)run.Stats.HealthAfterFight[fight]).DefaultIfEmpty(0).Average().ToString("0"));
            return $"won {WinRate,4:P0}  health {string.Join('/', fights),-13} fighting {_runs.Average(run => run.Stats.FightTicks) / 60,4:0}s  fed {_runs.Average(run => run.Stats.Fed.Count):0.0}  eaten {_runs.Average(run => run.Stats.Eaten.Count):0.0}  calls {_runs.Average(run => run.Stats.Calls):0.0}";
        }
    }
}
