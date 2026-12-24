using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Player;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>Bugs an independent review found on 2026-12-24. Each test states what the player may expect.</summary>
public sealed class DuelReviewTests
{
    private const float HeroX = 700;

    private static readonly DuelInput Slash = new(SlashPressed: true);

    private static AttackSetDef Attacks => TestData.Game.AttackSet(TestData.Game.Duel.Hero.AttackSet);

    /// <summary>The real data with one monster that never waits and (when given) knows one move from any distance.</summary>
    private static DuelSim Sim(string monster, float distance, string? onlyMove, bool anyRange = true)
    {
        var duel = TestData.Game.Duel;
        var def = duel.Monsters[monster];
        var moves = def.Moves.Where(move => move.Id == onlyMove).Select(move => anyRange ? move with { MinRange = 0, MaxRange = 5000 } : move);
        def = def with { MaxHp = 100000, AppearTicks = 1, CooldownMinTicks = 0, CooldownMaxTicks = 0, WalkSpeed = 0, Moves = [.. moves] };
        var arena = duel.Arena with { HeroX = HeroX, GuardAtStart = false, Waves = [new DuelWaveDef("test", [new DuelSpawnDef(monster, HeroX + distance)])] };
        return new DuelSim(new DuelDef(arena, duel.Hero, new Dictionary<string, DuelMonsterDef> { [monster] = def }), Attacks, 1);
    }

    private static bool Saw(DuelSim sim, DuelEventKind kind) => sim.Events.Any(item => item.Kind == kind);

    private static void WaitForCue(DuelSim sim)
    {
        for (var i = 0; i < 400 && !Saw(sim, DuelEventKind.Cue); i++)
        {
            sim.Step(default);
        }

        Assert.True(Saw(sim, DuelEventKind.Cue));
    }

    /// <summary>The screen says "Yellow: dash THROUGH it". Doing just that must work at every human speed and distance.</summary>
    [Theory]
    [InlineData("beetle", "charge")]
    [InlineData("beetle", "horn_toss")]
    [InlineData("mushroom", "headbutt")]
    [InlineData("mushroom", "slow_headbutt")]
    [InlineData("big_mushroom", "headbutt")]
    [InlineData("big_mushroom", "slow_headbutt")]
    public void Dashing_through_on_the_flash_is_a_clean_dodge(string monster, string moveId)
    {
        var move = TestData.Game.Duel.Monsters[monster].Moves.Single(item => item.Id == moveId);
        for (var distance = Math.Max(move.MinRange, 120); distance <= move.MaxRange; distance += 20)
        {
            for (var reaction = 8; reaction <= 18; reaction++)
            {
                var sim = Sim(monster, distance, moveId);
                WaitForCue(sim);
                var clean = false;
                for (var i = 1; i < 60 && !clean; i++)
                {
                    sim.Step(new DuelInput(i >= reaction ? 1 : 0, DashPressed: i == reaction));
                    clean = Saw(sim, DuelEventKind.CleanDodge);
                    Assert.False(Saw(sim, DuelEventKind.HeroHurt), $"hit from {distance}, reaction {reaction}");
                }

                Assert.True(clean, $"no reward from {distance}, reaction {reaction}");
            }
        }
    }

    [Theory]
    [InlineData("mushroom")]
    [InlineData("beetle")]
    [InlineData("big_mushroom")]
    public void An_attack_reaches_a_hero_who_stands_still(string monster)
    {
        foreach (var move in TestData.Game.Duel.Monsters[monster].Moves)
        {
            for (var distance = Math.Max(move.MinRange, 100); distance <= move.MaxRange; distance += 5)
            {
                var sim = Sim(monster, distance, move.Id);
                var hurt = false;
                for (var i = 0; i < 200 && !hurt && sim.Monsters[0].State != DuelMonsterState.Recover; i++)
                {
                    sim.Step(default);
                    hurt = Saw(sim, DuelEventKind.HeroHurt);
                }

                Assert.True(hurt, $"{move.Id} from {distance}");
            }
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(20)]
    public void ZZX_on_a_broken_monster_goes_through_at_any_speed(int rhythm)
    {
        var sim = Sim("mushroom", 130, null);
        while (sim.Monsters[0].State != DuelMonsterState.Broken)
        {
            sim.Monsters[0].TakeSlash(1, 50, 1, "test");
        }

        var swings = new List<string>();
        for (var i = 0; i < 90; i++)
        {
            sim.Step(i == 0 || i == rhythm ? Slash : i == 2 * rhythm ? new DuelInput(GuardPressed: true) : default);
            swings.AddRange(sim.Events.Where(item => item.Kind == DuelEventKind.Swing).Select(item => item.Name));
        }

        Assert.Contains("x_pass", swings);
    }

    [Fact]
    public void After_going_through_one_monster_the_hero_can_slash_the_next_one_ahead()
    {
        var duel = TestData.Game.Duel;
        var still = duel.Monsters.ToDictionary(pair => pair.Key, pair => pair.Value with { WalkSpeed = 0, AppearTicks = 1, Moves = [], MaxHp = 100000 });
        var arena = duel.Arena with { HeroX = HeroX, Waves = [new DuelWaveDef("test", [new DuelSpawnDef("mushroom", 830), new DuelSpawnDef("beetle", 1180)])] };
        var sim = new DuelSim(new DuelDef(arena, duel.Hero, still), Attacks, 1);
        sim.Step(new DuelInput(1, DashPressed: true));
        for (var i = 0; i < 25; i++)
        {
            sim.Step(new DuelInput(1));
        }

        sim.Step(new DuelInput(1, SlashPressed: true));
        var hits = new List<int>();
        for (var i = 0; i < 20; i++)
        {
            sim.Step(new DuelInput(1));
            hits.AddRange(sim.Events.Where(item => item.Kind == DuelEventKind.SlashHit).Select(item => item.MonsterId));
        }

        Assert.Contains(sim.Monsters[1].Id, hits);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(10)]
    [InlineData(20)]
    public void Mashing_Z_after_a_win_does_not_hold_the_next_fight_back(int rhythm)
    {
        var sim = new DuelSim(TestData.Game.Duel, Attacks, 1, 0);
        while (sim.Monsters[0].IsAlive)
        {
            sim.Monsters[0].TakeSlash(1000, 0, 1, "test");
        }

        var ticks = 0;
        while (sim.Wave == 0 && ticks < 300)
        {
            sim.Step(ticks++ % rhythm == 0 ? Slash : default);
        }

        Assert.Equal(1, sim.Wave);
    }

    [Fact]
    public void A_dash_in_the_air_comes_back_too()
    {
        var movement = TestData.Game.Character("lumi").Movement;
        var motor = new PlayerMotor(movement);
        motor.Step(new MotorInput(1, false, false, true, false, false, 1, 0));
        Assert.True(motor.IsDashing);
        motor.RefundDash();
        for (var i = 0; i < movement.DashTicks + 1; i++)
        {
            motor.Step(new MotorInput(1, false, false, false, false, false, 1, 0));
        }

        motor.Step(new MotorInput(1, false, false, true, false, false, 1, 0));
        Assert.True(motor.IsDashing);
    }

    [Fact]
    public void A_fallen_Lumi_forgets_the_dash_she_wanted()
    {
        var motor = new PlayerMotor(TestData.Game.Character("lumi").Movement);
        motor.Step(new MotorInput(0, false, false, true, true, true, 1, 0));
        motor.ForgetPresses();
        motor.Step(new MotorInput(0, false, false, false, true, false, 1, 0));
        Assert.False(motor.IsDashing);
    }
}
