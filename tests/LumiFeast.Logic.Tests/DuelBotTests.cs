using LumiFeast.Logic.Duel;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>The promises of the combat test (round 95), checked over many seeded fights.</summary>
public sealed class DuelBotTests(ITestOutputHelper output)
{
    private const int BigMushroom = 2;
    private const int Fights = 60;
    private const int Limit = 60 * 180;

    /// <summary>Not a check: prints the table for the feature doc (dotnet test --logger "console;verbosity=detailed").</summary>
    [Fact]
    public void Report()
    {
        foreach (var wave in new[] { 0, 1, BigMushroom })
        {
            foreach (var (kind, rhythm) in new[] { ("mash_z", 8), ("mash_dash", 12), ("mash_x", 6), ("mash_x", 15), ("mash_x", 25), ("through", 0), ("human_through", 0), ("run_away", 0), ("human_run_away", 0), ("run_early", 0), ("parry", 0), ("human_parry", 0) })
            {
                output.WriteLine($"wave {wave + 1} {kind,-14} {rhythm,2}: {Play(kind, wave, rhythm)}");
            }
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(20)]
    public void Pressing_only_Z_loses_to_the_big_mushroom(int rhythm) => Assert.Equal(0, Play("mash_z", BigMushroom, rhythm).WinRate);

    [Theory]
    [InlineData(6)]
    [InlineData(15)]
    [InlineData(25)]
    public void Pressing_X_all_the_time_and_slashing_broken_monsters_loses_to_the_big_mushroom(int rhythm) =>
        Assert.Equal(0, Play("mash_x", BigMushroom, rhythm).WinRate);

    [Theory]
    [InlineData("through")]
    [InlineData("human_parry")] // a parry has to wait for the contact: the fastest hand is too early
    public void Reading_the_monster_wins(string kind)
    {
        Assert.True(Play(kind, BigMushroom, 0).WinRate >= 0.9f);
        Assert.Equal(1, Play(kind, 0, 0).WinRate);
        Assert.True(Play(kind, 1, 0).WinRate >= 0.75f);
    }

    /// <summary>Play test 2: only running away won every fight without a scratch.</summary>
    [Theory]
    [InlineData("run_away")]
    [InlineData("run_early")]
    public void Running_away_is_worse_than_going_through(string kind)
    {
        foreach (var wave in new[] { 1, BigMushroom })
        {
            Assert.True(Play(kind, wave, 0).Unhurt <= 0.1f, $"{kind} unhurt in fight {wave + 1}");
            Assert.True(Play(kind, wave, 0).WinRate < Play("through", wave, 0).WinRate, $"{kind} wins in fight {wave + 1}");
        }
    }

    [Fact]
    public void Dashing_all_the_time_loses_to_the_big_mushroom() => Assert.True(Play("mash_dash", BigMushroom, 12).WinRate <= 0.2f);

    [Fact]
    public void Pressing_only_Z_never_beats_a_normal_mushroom_unhurt()
    {
        for (ulong seed = 1; seed <= Fights; seed++)
        {
            Assert.True(Fight("mash_z", 0, 8, seed).Hurt >= 1, $"seed {seed}");
        }
    }

    [Fact]
    public void Two_fights_with_the_same_monster_differ()
    {
        var lengths = Enumerable.Range(1, 20).Select(seed => Fight("through", BigMushroom, 0, (ulong)seed).Ticks).Distinct();
        Assert.True(lengths.Count() >= 15);
    }

    private static Score Play(string kind, int wave, int rhythm)
    {
        var score = new Score();
        for (ulong seed = 1; seed <= Fights; seed++)
        {
            score.Add(Fight(kind, wave, rhythm, seed));
        }

        return score;
    }

    private static (bool Won, int Ticks, int Hp, int Hurt, int Parried, int Breaks, float Left, int Yellow, float Idle, float Close) Fight(string kind, int wave, int rhythm, ulong seed)
    {
        var game = TestData.Game;
        var sim = new DuelSim(game.Duel, game.AttackSet(game.Duel.Hero.AttackSet), seed, wave);
        var bot = DuelBot.Create(kind, seed * 7919, rhythm);
        sim.GuardAllowed = DuelBot.NeedsGuard(kind);
        sim.StartWave(wave);
        int hurt = 0, parried = 0, breaks = 0, yellow = 0, idle = 0, close = 0;
        while (sim.Tick < Limit && sim.State == DuelState.Fighting && sim.Wave == wave && sim.Monsters.Any(monster => monster.IsAlive))
        {
            sim.Step(bot.Decide(sim));
            hurt += sim.Events.Count(item => item.Kind == DuelEventKind.HeroHurt);
            yellow += sim.Events.Count(item => item.Kind == DuelEventKind.Rush && item.Amount == 0);
            var alive = sim.Monsters.Where(monster => monster.IsAlive).ToList();
            idle += alive.Count > 0 && alive.All(monster => monster.State is DuelMonsterState.Approach or DuelMonsterState.Recover) ? 1 : 0;
            close += alive.Count > 1 && MathF.Abs(alive[0].X - alive[1].X) < (alive[0].HalfWidth + alive[1].HalfWidth) * 1.3f ? 1 : 0;
            parried += sim.Events.Count(item => item.Kind is DuelEventKind.Parried or DuelEventKind.CleanDodge);
            breaks += sim.Events.Count(item => item.Kind == DuelEventKind.Broken);
        }

        return (sim.Monsters.All(monster => !monster.IsAlive), sim.Tick, sim.Hero.Health.Current, hurt, parried, breaks, sim.Monsters.Sum(monster => monster.Health.Current) / (float)sim.Monsters.Sum(monster => monster.Health.Max), yellow, idle / (float)sim.Tick, close / (float)sim.Tick);
    }

    private sealed class Score
    {
        private readonly List<(bool Won, int Ticks, int Hp, int Hurt, int Parried, int Breaks, float Left, int Yellow, float Idle, float Close)> _fights = [];

        public float Unhurt => _fights.Count(fight => fight.Hurt == 0) / (float)_fights.Count;

        public float WinRate => _fights.Count(fight => fight.Won) / (float)_fights.Count;

        public void Add((bool, int, int, int, int, int, float, int, float, float) fight) => _fights.Add(fight);

        public override string ToString() =>
            $"won {WinRate,4:P0} unhurt {Unhurt,4:P0}  {_fights.Average(fight => fight.Ticks) / 60,5:0.0}s  hp {_fights.Average(fight => fight.Hp),3:0}  hurt {_fights.Average(fight => fight.Hurt):0.0}  clean {_fights.Average(fight => fight.Parried):0.0}  breaks {_fights.Average(fight => fight.Breaks):0.0}  monster hp left {_fights.Average(fight => fight.Left):P0}  answered {_fights.Sum(fight => fight.Parried) / (float)Math.Max(1, _fights.Sum(fight => fight.Yellow)):P0}  no threat {_fights.Average(fight => fight.Idle):P0}  monsters stacked {_fights.Average(fight => fight.Close):P0}";
    }
}
