using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>Bots play four fights in a row with one health bar, with every dish, technique and friend.</summary>
public sealed class BoonBalanceTests(ITestOutputHelper output)
{
    private const int Runs = 200;
    private const int PromiseRuns = 120;
    private const int Limit = 60 * 180;

    private static BoonsDef Def => TestData.Game.Boons;

    private static IReadOnlyList<string> All => [.. Def.Dishes.Select(dish => dish.Id), .. Def.Techniques];

    /// <summary>Not a check: prints the tables (BOON_REPORT=1 dotnet test --filter Report --logger "console;verbosity=detailed").</summary>
    [Fact]
    public void Report()
    {
        if (Environment.GetEnvironmentVariable("BOON_REPORT") is null)
        {
            return;
        }

        foreach (var kind in new[] { "human_reader", "reader" })
        {
            output.WriteLine($"{kind} nothing: {Play(kind, [])}");
            foreach (var id in All)
            {
                output.WriteLine($"{kind} {id,-16} {Play(kind, [id])}");
            }

            foreach (var friend in Def.Friends.Keys)
            {
                output.WriteLine($"{kind} friend {friend,-9} {Play(kind, [], friend)}");
            }
        }

        var pairs = All.SelectMany((first, i) => All.Skip(i + 1).Select(second => (Name: $"{first} + {second}", Score: Play("human_reader", [first, second])))).OrderByDescending(pair => pair.Score.Seconds).ToList();
        foreach (var (name, score) in pairs.Take(5).Concat(pairs.TakeLast(8)))
        {
            output.WriteLine($"{name,-32} {score}");
        }

        output.WriteLine($"everything                       {Play("human_reader", All, "beetle")}");
    }

    /// <summary>Everything is worth taking, nothing is a must: compared with an empty stomach.</summary>
    [Fact]
    public void Every_boon_helps_a_little_and_none_decides_the_run()
    {
        var nothing = Play("human_reader", [], runs: PromiseRuns);
        foreach (var (name, score) in All.Select(id => (id, Play("human_reader", [id], runs: PromiseRuns)))
            .Concat(Def.Friends.Keys.Select(id => ($"friend {id}", Play("human_reader", [], id, PromiseRuns)))))
        {
            Assert.True(score.Won > nothing.Won - 0.1f && score.Won < nothing.Won + 0.3f, $"{name}: {score}, nothing: {nothing}");
            Assert.True(score.Seconds > nothing.Seconds * 0.7f && score.Seconds < nothing.Seconds * 1.15f, $"{name}: {score}, nothing: {nothing}");
            Assert.True(score.Won > nothing.Won + 0.03f || score.Seconds < nothing.Seconds * 0.97f, $"{name} is worth nothing: {score}, nothing: {nothing}");
        }
    }

    /// <summary>The fastest pairs of the report: a fight stays a fight.</summary>
    [Theory]
    [InlineData("cheese_bread", "dash_cut")]
    [InlineData("hot_peppers", "dash_cut")]
    [InlineData("hot_peppers", "cheese_bread")]
    [InlineData("herb_soup", "honey_cake")]
    public void No_pair_ends_the_game(string first, string second)
    {
        var nothing = Play("human_reader", [], runs: PromiseRuns);
        var pair = Play("human_reader", [first, second], runs: PromiseRuns);

        Assert.True(pair.Won < 0.95f && pair.Seconds > nothing.Seconds * 0.6f, $"{pair}, nothing: {nothing}");
    }

    internal static Score Play(string kind, IReadOnlyList<string> boons, string? friend = null, int runs = Runs)
    {
        var results = Enumerable.Range(1, runs).AsParallel().Select(seed => Run(kind, boons, friend, (ulong)seed)).ToList();
        return new Score(
            results.Count(result => result.Won) / (float)runs,
            results.Average(result => result.Ticks / 60f / result.Fights),
            (float)results.Average(result => result.Hurt / (float)result.Fights),
            (float)results.Average(result => result.Breaks / (float)result.Fights),
            (float)results.Average(result => result.Fights));
    }

    private static DuelDef Softened()
    {
        var duel = TestData.Game.Duel;
        DuelMonsterDef Soft(string id, int hp, int attack) => duel.Monsters[id] with { MaxHp = hp, Attack = attack };
        DuelSpawnDef[][] fights =
        [
            [new("mushroom", 1350)],
            [new("mushroom", 1300), new("beetle", 1800)],
            [new("beetle", 1350), new("beetle", 1850)],
            [new("big_mushroom", 1450)],
        ];
        return duel with
        {
            Arena = duel.Arena with { Waves = [.. fights.Select(spawns => new DuelWaveDef("test", spawns))] },
            Monsters = new Dictionary<string, DuelMonsterDef> { ["mushroom"] = Soft("mushroom", 200, 21), ["beetle"] = Soft("beetle", 200, 21), ["big_mushroom"] = Soft("big_mushroom", 760, 22) },
        };
    }

    private static Result Run(string kind, IReadOnlyList<string> ids, string? friend, ulong seed)
    {
        var game = TestData.Game;
        var sim = new DuelSim(Softened(), game.AttackSet(game.Duel.Hero.AttackSet), seed);
        var boons = new RunBoons(Def, seed);
        foreach (var id in ids)
        {
            boons.Take(id, sim);
        }

        boons.SetFriend(friend);
        var bot = new TechniqueBot(new ForgetfulBot(DuelBot.Create(kind, seed * 7919, 0), 0.1, new SeededRandom(seed)));
        int ticks = 0, hurt = 0, breaks = 0, wave = 0, health = sim.Hero.Health.Max;
        while (ticks < Limit * 4 && sim.State == DuelState.Fighting)
        {
            sim.Step(bot.Decide(sim));
            if (sim.Wave != wave)
            {
                wave = sim.Wave;
                sim.Hero.Health.Damage(sim.Hero.Health.Max - health);
            }

            boons.Step(sim);
            health = sim.Hero.Health.Current;
            ticks += sim.IsCleared ? 0 : 1;
            hurt += sim.Events.Count(item => item.Kind == DuelEventKind.HeroHurt);
            breaks += sim.Events.Count(item => item.Kind == DuelEventKind.Broken);
        }

        return new Result(sim.State == DuelState.Won, ticks, hurt, breaks, wave + 1);
    }

    private sealed record Result(bool Won, int Ticks, int Hurt, int Breaks, int Fights);

    /// <param name="Seconds">Of one fight.</param>
    /// <param name="Hurt">Hits taken in one fight.</param>
    internal sealed record Score(float Won, float Seconds, float Hurt, float Breaks, float Fights)
    {
        public override string ToString() => $"won {Won,4:P0}  {Seconds,5:0.0} s a fight  hurt {Hurt:0.00}  breaks {Breaks:0.0}  fights {Fights:0.0}";
    }
}
