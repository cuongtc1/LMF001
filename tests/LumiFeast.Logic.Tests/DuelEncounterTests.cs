using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>The promises of the new questions: the big breath, the floor waves, the three phases.</summary>
public sealed class DuelEncounterTests
{
    private const string Breath = "big_breath";
    private const string Stomp = "stomp";
    private const string Boss = "big_mushroom";

    /// <summary>A quick tap of the jump key, in ticks: nobody may need to know that holding it jumps higher.</summary>
    private const int Tap = 6;

    [Theory]
    [InlineData("mushroom", 120)]
    [InlineData(Boss, 170)]
    public void Three_slashes_let_the_air_out_and_no_burst_comes(string monster, float distance)
    {
        for (var reaction = 0; reaction <= 19; reaction++)
        {
            var sim = AtWindup(monster, distance, Breath);
            var events = Play(sim, 130, tick => new DuelInput(SlashPressed: tick >= reaction && tick % 6 == 0));
            Assert.Equal([2, 1], events.Where(item => item.Kind == DuelEventKind.AirOut).Take(2).Select(item => item.Amount));
            Assert.Contains(events, item => item.Kind == DuelEventKind.Deflated);
            Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.HeroHurt);
        }
    }

    [Fact]
    public void Two_slashes_are_not_enough()
    {
        var sim = AtWindup("mushroom", 120, Breath);
        var events = Play(sim, 90, tick => new DuelInput(SlashPressed: tick is 1 or 20));
        Assert.Equal(2, events.Count(item => item.Kind == DuelEventKind.AirOut));
        Assert.Contains(events, item => item.Kind == DuelEventKind.HeroHurt);
    }

    /// <summary>Who only knows "red: get away" is safe too, also when it comes late, and from a corner through the monster.</summary>
    [Theory]
    [InlineData("mushroom", 100, 1100, -1, 60)]
    [InlineData(Boss, 145, 1100, -1, 60)]
    [InlineData("mushroom", 100, 30, 1, 40)]
    [InlineData(Boss, 145, 30, 1, 40)]
    public void Leaving_a_breath_works_for_every_human_reaction(string monster, float distance, float heroX, int way, int latest)
    {
        for (var press = 11; press <= latest; press++)
        {
            var sim = AtWindup(monster, distance, Breath, heroX);
            var events = Play(sim, 115, tick => new DuelInput(tick >= press ? way : 0, DashPressed: tick == press));
            Assert.False(events.Any(item => item.Kind == DuelEventKind.HeroHurt), $"pressed at {press}");
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(80)]
    [InlineData(160)]
    [InlineData(260)]
    [InlineData(380)]
    public void A_tapped_jump_toward_the_monster_clears_both_waves(int gap)
    {
        Assert.True(SafePresses(gap, jump: true) >= 6, $"jump {SafePresses(gap, true)}");
        Assert.True(SafePresses(gap, jump: false) < SafePresses(gap, true), $"dash {SafePresses(gap, false)}");
    }

    [Fact]
    public void Close_to_the_monster_no_dash_gets_past_both_waves()
    {
        Assert.Equal(0, SafePresses(5, jump: false));
        Assert.Equal(0, SafePresses(80, jump: false));
    }

    [Fact]
    public void A_landing_gives_no_yellow_flash_and_costs_one_hit_at_most()
    {
        for (var distance = 140; distance <= 620; distance += 20)
        {
            var events = Play(AtWindup(Boss, distance, Stomp), 114, _ => default);
            Assert.Single(events, item => item.Kind == DuelEventKind.HeroHurt);
            Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.Cue);
        }
    }

    [Fact]
    public void A_wave_can_be_parried_and_blocked()
    {
        var sim = AtWindup(Boss, 300, Stomp, guard: true);
        var events = Play(sim, 114, tick => new DuelInput(GuardPressed: tick == 62, GuardHeld: tick >= 62));
        Assert.Contains(events, item => item.Kind == DuelEventKind.Parried);
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.HeroHurt);
    }

    [Fact]
    public void The_waves_of_a_healed_monster_are_gone()
    {
        var sim = AtWindup(Boss, 600, Stomp);
        while (sim.FloorWaves.Count == 0)
        {
            sim.Step(default);
        }

        sim.Monsters[0].TakeSlash(1000000, 0, 1, "test");
        sim.Step(default);
        Assert.Empty(sim.FloorWaves);
    }

    /// <summary>Phase 1 brings the stomp, phase 2 the rain, phase 3 a breath right after the stomp. Each is seen alone first.</summary>
    [Theory]
    [InlineData(1, Stomp)]
    [InlineData(2, "spore_rain")]
    [InlineData(3, Stomp)]
    public void Every_phase_opens_with_its_question(int phase, string opener)
    {
        var game = TestData.Game;
        var sim = new DuelSim(game.Duel, game.AttackSet(game.Duel.Hero.AttackSet), 1, 2);
        var boss = sim.Monsters[0];
        boss.TakeSlash(boss.Health.Current - (int)(boss.Health.Max * boss.Def.Phases![phase - 1].HpShare), 0, 1, "test");
        Assert.Equal(phase, boss.Phase);
        var windups = new List<(string Move, DuelMonsterState After)>();
        for (var before = boss.State; windups.Count < 2; before = boss.State)
        {
            sim.Step(default);
            if (boss is { State: DuelMonsterState.Windup, StateTicks: 0 })
            {
                windups.Add((boss.Move!.Id, before));
            }
        }

        Assert.Equal((opener, DuelMonsterState.Approach), windups[0]);
        Assert.Equal(phase == 3, windups[1] == (Breath, DuelMonsterState.Attack));
    }

    /// <summary>A player who presses anything at any time: no state outlives its numbers, no wave hits somebody above it.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Random_play_never_gets_stuck_and_waves_hit_once_and_low(int fight)
    {
        const int longestWait = 900;
        var game = TestData.Game;
        var duel = game.Duel with { Hero = game.Duel.Hero with { MaxHp = 1000 } };
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var random = new SeededRandom(seed);
            var sim = new DuelSim(duel, game.AttackSet(duel.Hero.AttackSet), seed, fight);
            int way = 0, held = 0, quiet = 0, hitsOfLanding = 0;
            for (var i = 0; i < 60 * 40 && sim.State == DuelState.Fighting && sim.Wave == fight; i++)
            {
                way = random.NextInt(0, 20) == 0 ? random.NextInt(-1, 2) : way;
                var jump = random.NextInt(0, 50) == 0;
                held = jump ? random.NextInt(2, 25) : held - 1;
                sim.Step(new DuelInput(way, jump, held > 0, random.NextInt(0, 60) == 0, random.NextInt(0, 14) == 0));
                var alive = sim.Monsters.Where(monster => monster.IsAlive).ToList();
                quiet = alive.Count == 0 || alive.Any(monster => monster.IsAttacking) ? 0 : quiet + 1;
                Assert.True(quiet < longestWait, $"seed {seed} tick {i}: nobody attacks");
                Assert.DoesNotContain(alive, monster => monster.State != DuelMonsterState.Approach && monster.StateTicks > 180);
                hitsOfLanding = sim.Events.Any(item => item.Kind == DuelEventKind.Stomp) ? 0 : hitsOfLanding;
                foreach (var hit in sim.Events.Where(item => item.Kind == DuelEventKind.HeroHurt && sim.Monsters.Any(monster => monster is { Move.Stomp: not null, State: DuelMonsterState.Attack or DuelMonsterState.Recover })))
                {
                    hitsOfLanding++;
                    Assert.True(hitsOfLanding == 1 && hit.Y > -sim.Monsters[0].Move!.Stomp!.Height, $"seed {seed} tick {i}: hit {hitsOfLanding} at height {-hit.Y}");
                }
            }
        }
    }

    private static int SafePresses(int gap, bool jump) => Enumerable.Range(35, 80).Count(press =>
    {
        var sim = AtWindup(Boss, gap + 140, Stomp);
        var events = Play(sim, 114, tick => new DuelInput(tick >= press && tick < press + 38 ? 1 : 0, jump && tick == press, jump && tick >= press && tick < press + Tap, !jump && tick == press));
        return events.All(item => item.Kind != DuelEventKind.HeroHurt);
    });

    /// <summary>The first tick of the windup.</summary>
    private static DuelSim AtWindup(string monster, float distance, string move, float heroX = 1100, bool guard = false)
    {
        var sim = DuelTestSims.OneMove(monster, distance, move, heroX, guard);
        while (sim.Monsters[0].State != DuelMonsterState.Windup)
        {
            sim.Step(default);
        }

        return sim;
    }

    private static List<DuelEvent> Play(DuelSim sim, int ticks, Func<int, DuelInput> input)
    {
        var events = new List<DuelEvent>();
        for (var tick = 0; tick < ticks; tick++)
        {
            sim.Step(input(tick));
            events.AddRange(sim.Events);
        }

        return events;
    }
}
