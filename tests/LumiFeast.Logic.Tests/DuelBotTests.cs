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
            foreach (var (kind, error, rhythm) in new[] { ("mash_z", 0, 8), ("mash_x", 0, 6), ("mash_x", 0, 15), ("mash_x", 0, 25), ("dodge", 3, 0), ("dodge", 6, 0), ("parry", 3, 0), ("parry", 6, 0), ("human_parry", 0, 0), ("human_dodge", 0, 0), ("flee", 0, 0) })
            {
                output.WriteLine($"wave {wave + 1} {kind,-11} error {error} rhythm {rhythm,2}: {Play(kind, wave, error, rhythm)}");
            }
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(20)]
    public void Pressing_only_Z_loses_to_the_big_mushroom(int rhythm) => Assert.Equal(0, Play("mash_z", BigMushroom, 0, rhythm).WinRate);

    [Theory]
    [InlineData(6)]
    [InlineData(15)]
    [InlineData(25)]
    public void Pressing_X_all_the_time_and_slashing_broken_monsters_loses_to_the_big_mushroom(int rhythm) =>
        Assert.Equal(0, Play("mash_x", BigMushroom, 0, rhythm).WinRate);

    [Theory]
    [InlineData("dodge")]
    [InlineData("parry")]
    public void Reading_the_monster_wins_with_human_mistakes(string kind)
    {
        Assert.True(Play(kind, BigMushroom, 3, 0).WinRate >= 0.9f);
        Assert.Equal(1, Play(kind, 0, 3, 0).WinRate);
        Assert.True(Play(kind, 1, 3, 0).WinRate >= 0.9f);
    }

    [Fact]
    public void Pressing_only_Z_never_beats_a_normal_mushroom_unhurt()
    {
        for (ulong seed = 1; seed <= Fights; seed++)
        {
            Assert.True(Fight("mash_z", 0, 0, 8, seed).Hurt >= 1, $"seed {seed}");
        }
    }

    [Fact]
    public void Two_fights_with_the_same_monster_differ()
    {
        var lengths = Enumerable.Range(1, 20).Select(seed => Fight("dodge", BigMushroom, 3, 0, (ulong)seed).Ticks).Distinct();
        Assert.True(lengths.Count() >= 15);
    }

    private static Score Play(string kind, int wave, int error, int rhythm)
    {
        var score = new Score();
        for (ulong seed = 1; seed <= Fights; seed++)
        {
            score.Add(Fight(kind, wave, error, rhythm, seed));
        }

        return score;
    }

    private static (bool Won, int Ticks, int Hp, int Hurt, int Parried, int Breaks, float Left, int Guards, float Idle, float Close) Fight(string kind, int wave, int error, int rhythm, ulong seed)
    {
        var game = TestData.Game;
        var sim = new DuelSim(game.Duel, game.AttackSet(game.Duel.Hero.AttackSet), seed, wave);
        var bot = DuelBot.Create(kind, seed * 7919, error, rhythm);
        int hurt = 0, parried = 0, breaks = 0, guards = 0, idle = 0, close = 0;
        while (sim.Tick < Limit && sim.State == DuelState.Fighting && sim.Wave == wave && sim.Monsters.Any(monster => monster.IsAlive))
        {
            sim.Step(bot.Decide(sim));
            hurt += sim.Events.Count(item => item.Kind == DuelEventKind.HeroHurt);
            guards += sim.Events.Count(item => item.Kind == DuelEventKind.GuardUp);
            var alive = sim.Monsters.Where(monster => monster.IsAlive).ToList();
            idle += alive.Count > 0 && alive.All(monster => monster.State is DuelMonsterState.Approach or DuelMonsterState.Recover) ? 1 : 0;
            close += alive.Count > 1 && MathF.Abs(alive[0].X - alive[1].X) < (alive[0].HalfWidth + alive[1].HalfWidth) * 1.3f ? 1 : 0;
            parried += sim.Events.Count(item => item.Kind == DuelEventKind.Parried);
            breaks += sim.Events.Count(item => item.Kind == DuelEventKind.Broken);
        }

        return (sim.Monsters.All(monster => !monster.IsAlive), sim.Tick, sim.Hero.Health.Current, hurt, parried, breaks, sim.Monsters.Sum(monster => monster.Health.Current) / (float)sim.Monsters.Sum(monster => monster.Health.Max), guards, idle / (float)sim.Tick, close / (float)sim.Tick);
    }

    private sealed class Score
    {
        private readonly List<(bool Won, int Ticks, int Hp, int Hurt, int Parried, int Breaks, float Left, int Guards, float Idle, float Close)> _fights = [];

        public float WinRate => _fights.Count(fight => fight.Won) / (float)_fights.Count;

        public void Add((bool, int, int, int, int, int, float, int, float, float) fight) => _fights.Add(fight);

        public override string ToString() =>
            $"won {WinRate,4:P0}  {_fights.Average(fight => fight.Ticks) / 60,5:0.0}s  hp {_fights.Average(fight => fight.Hp),3:0}  hurt {_fights.Average(fight => fight.Hurt):0.0}  parried {_fights.Average(fight => fight.Parried):0.0}  breaks {_fights.Average(fight => fight.Breaks):0.0}  monster hp left {_fights.Average(fight => fight.Left):P0}  parry rate {_fights.Sum(fight => fight.Parried) / (float)Math.Max(1, _fights.Sum(fight => fight.Guards)):P0}  no threat {_fights.Average(fight => fight.Idle):P0}  monsters stacked {_fights.Average(fight => fight.Close):P0}";
    }
}
