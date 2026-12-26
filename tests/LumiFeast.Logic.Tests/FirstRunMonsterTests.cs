using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>The monsters of the first run, alone and in pairs, played by bots with human hands.</summary>
public sealed class FirstRunMonsterTests(ITestOutputHelper output)
{
    private const int Fights = 60;
    private const int Limit = 60 * 180;
    private const float Width = 2400;

    private static readonly string[][] Groups =
    [
        ["mushroom"], ["beetle"], ["seedling"], ["treant"], ["elite_beetle"], ["big_mushroom"],
        ["beetle", "beetle"], ["mushroom", "seedling"], ["beetle", "seedling"], ["mushroom", "beetle"], ["treant", "seedling"], ["seedling", "seedling"],
        ["mushroom", "mushroom", "seedling"], ["beetle", "beetle", "seedling"],
    ];

    /// <summary>Not a check: prints the table for the feature doc (dotnet test --logger "console;verbosity=detailed").</summary>
    [Fact]
    public void Report()
    {
        foreach (var group in Groups)
        {
            foreach (var kind in new[] { "human_reader", "reader", "human_through", "mash_z" })
            {
                output.WriteLine($"{string.Join('+', group),-20} {kind,-14} {Play(kind, group)}");
            }
        }
    }

    [Fact]
    public void A_first_time_reader_wins_every_fight_of_the_run()
    {
        foreach (var group in Groups)
        {
            var score = Play("human_reader", group);
            Assert.True(score.Won >= 0.9f, $"{string.Join('+', group)}: {score}");
        }
    }

    [Fact]
    public void Only_Z_is_no_plan_against_a_group_with_a_strong_monster()
    {
        foreach (var group in Groups.Where(group => group.Length > 1 && (group.Contains("beetle") || group.Contains("treant"))))
        {
            var score = Play("mash_z", group);
            Assert.True(score.Won <= 0.5f, $"{string.Join('+', group)}: {score}");
        }
    }

    /// <summary>A player who presses anything at any time: nobody gets stuck, nobody leaves the room, no attack comes without its sign.</summary>
    [Fact]
    public void Random_play_never_gets_stuck()
    {
        const int longestQuiet = 900;
        foreach (var group in Groups)
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var random = new SeededRandom(seed);
                var sim = Start(group, seed, 1000);
                int way = 0, held = 0, guard = 0, quiet = 0;
                for (var i = 0; i < 60 * 40 && sim.State == DuelState.Fighting && !sim.IsCleared; i++)
                {
                    way = random.NextInt(0, 20) == 0 ? random.NextInt(-1, 2) : way;
                    var jump = random.NextInt(0, 50) == 0;
                    held = jump ? random.NextInt(2, 25) : held - 1;
                    guard = random.NextInt(0, 90) == 0 ? random.NextInt(2, 60) : guard - 1;
                    sim.Step(new DuelInput(way, jump, held > 0, random.NextInt(0, 60) == 0, random.NextInt(0, 14) == 0, GuardHeld: guard > 0));
                    var alive = sim.Monsters.Where(monster => monster.IsAlive).ToList();
                    quiet = alive.Any(monster => monster.State != DuelMonsterState.Approach) ? 0 : quiet + 1;
                    var where = $"{string.Join('+', group)} seed {seed} tick {i}";
                    Assert.True(quiet < longestQuiet, $"{where}: nobody does anything");
                    Assert.True(alive.All(monster => monster.State == DuelMonsterState.Approach || monster.StateTicks <= 200), $"{where}: {string.Join(' ', alive.Select(monster => $"{monster.State} {monster.StateTicks}"))}");
                    Assert.True(alive.All(monster => monster.X >= monster.HalfWidth - 1 && monster.X <= Width - monster.HalfWidth + 1), $"{where}: out of the room {string.Join(' ', alive.Select(monster => monster.X))}");
                }
            }
        }
    }

    /// <summary>The trick against the elite: stand near a wall, dash through, and it runs into the wall.</summary>
    [Theory]
    [InlineData("beetle")]
    [InlineData("elite_beetle")]
    public void A_charge_into_the_wall_topples_the_beetle(string monster)
    {
        var sim = DuelTestSims.OneMove(monster, 500, "charge", heroX: 260);
        var fell = 0;
        for (var tick = 0; tick < 400 && fell == 0; tick++)
        {
            var dash = sim.Monsters[0].State == DuelMonsterState.Attack && Math.Abs(sim.Monsters[0].X - sim.Hero.X) < 260;
            sim.Step(new DuelInput(dash ? Math.Sign(sim.Monsters[0].X - sim.Hero.X) : 0, DashPressed: dash));
            fell = sim.Events.Any(item => item.Kind == DuelEventKind.Toppled) ? tick : 0;
        }

        Assert.True(fell > 0);
        Assert.Equal(DuelMonsterState.Toppled, sim.Monsters[0].State);
        Assert.DoesNotContain(sim.Events, item => item.Kind == DuelEventKind.HeroHurt);
    }

    /// <summary>Two seeds arrive in the rhythm of the combo, and a press may be early or late by a few ticks.</summary>
    [Theory]
    [InlineData("spit")]
    [InlineData("spit_twice")]
    public void One_press_of_Z_at_about_the_right_time_sends_a_seed_back(string move)
    {
        foreach (var distance in new[] { 350, 500, 700, 900 })
        {
            var good = 0;
            for (var press = 0; press < 140; press++)
            {
                var sim = DuelTestSims.OneMove("seedling", distance, move);
                var cut = false;
                for (var tick = 0; tick < 150 && !cut; tick++)
                {
                    sim.Step(new DuelInput(SlashPressed: tick == press));
                    cut = sim.Events.Any(item => item.Kind == DuelEventKind.ShotCut);
                }

                good += cut ? 1 : 0;
            }

            output.WriteLine($"{move} {distance}: {good} good ticks");
            Assert.True(good >= 20, $"{move} from {distance}: {good} good ticks");
        }
    }

    [Fact]
    public void The_seed_of_a_healed_monster_hurts_nobody()
    {
        var sim = DuelTestSims.OneMove("seedling", 600, "spit");
        while (sim.Shots.Count == 0)
        {
            sim.Step(default);
        }

        sim.Monsters[0].TakeSlash(1000000, 0, 1, "z1");
        for (var tick = 0; tick < 120; tick++)
        {
            sim.Step(default);
            Assert.Empty(sim.Shots);
        }

        Assert.Equal(sim.Hero.Health.Max, sim.Hero.Health.Current);
    }

    private static DuelSim Start(string[] group, ulong seed, int health)
    {
        var game = TestData.Game;
        var spawns = group.Select((monster, i) => new DuelSpawnDef(monster, 1300 + (i * 350))).ToList();
        var duel = game.Duel with { Hero = game.Duel.Hero with { MaxHp = health }, Arena = game.Duel.Arena with { Width = Width, Waves = [new DuelWaveDef("test", spawns)] } };
        return new DuelSim(duel, game.AttackSet(duel.Hero.AttackSet), seed);
    }

    private static Score Play(string kind, string[] group)
    {
        var score = new Score();
        for (ulong seed = 1; seed <= Fights; seed++)
        {
            var sim = Start(group, seed, TestData.Game.Duel.Hero.MaxHp);
            var bot = DuelBot.Create(kind, seed * 7919, 8);
            var idle = 0;
            while (sim.Tick < Limit && sim.State == DuelState.Fighting && !sim.IsCleared)
            {
                sim.Step(bot.Decide(sim));
                idle += sim.Monsters.Where(monster => monster.IsAlive).All(monster => monster.State is DuelMonsterState.Approach or DuelMonsterState.Recover) && sim.Shots.Count == 0 ? 1 : 0;
                score.Add(sim.Events);
            }

            score.End(sim, idle);
        }

        return score;
    }

    private sealed class Score
    {
        private readonly Dictionary<DuelEventKind, int> _events = [];
        private int _won;
        private int _unhurt;
        private float _seconds;
        private int _health;
        private float _idle;

        public float Won => _won / (float)Fights;

        public void Add(IReadOnlyList<DuelEvent> events)
        {
            foreach (var item in events)
            {
                _events[item.Kind] = _events.GetValueOrDefault(item.Kind) + 1;
            }
        }

        public void End(DuelSim sim, int idle)
        {
            _won += sim.IsCleared ? 1 : 0;
            _unhurt += sim.Hero.Health.Current == sim.Hero.Health.Max ? 1 : 0;
            _seconds += sim.Tick / 60f;
            _health += sim.Hero.Health.Current;
            _idle += idle / (float)sim.Tick;
        }

        private string Each(DuelEventKind kind) => $"{_events.GetValueOrDefault(kind) / (float)Fights:0.0}";

        public override string ToString() => $"won {Won,4:P0} unhurt {_unhurt / (float)Fights,4:P0} {_seconds / Fights,5:0.0}s hp {_health / Fights,3} hurt {Each(DuelEventKind.HeroHurt)} clean {Each(DuelEventKind.CleanDodge)} broken {Each(DuelEventKind.Broken)} air {Each(DuelEventKind.Deflated)} cut {Each(DuelEventKind.ShotCut)}/{Each(DuelEventKind.Spat)} hops {Each(DuelEventKind.Hopped)} tired {Each(DuelEventKind.Tired)} toppled {Each(DuelEventKind.Toppled)} loaded {Each(DuelEventKind.LoadedHit)} rain {Each(DuelEventKind.Drenched)} no threat {_idle / Fights:P0}";
    }
}
