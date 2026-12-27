using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Playground;
using Xunit;

namespace LumiFeast.Logic.Tests;

public sealed class PlaygroundRulesTests
{
    private const float Middle = 900;

    private static readonly PlayDef Def = TestData.Game.Playground;

    [Fact]
    public void Three_slashes_throw_a_monster_up()
    {
        var sim = Sim(["mushroom"], Middle + 120);
        var monster = sim.Monsters[0];
        Run(sim, 32);
        for (var i = 0; i < 70 && monster.State != PlayMonsterState.Thrown; i++)
        {
            sim.Step(new DuelInput(SlashPressed: i % 6 == 0));
        }

        Assert.Equal(PlayMonsterState.Thrown, monster.State);
        Assert.True(monster.VelocityY < -Def.Rules.ThrowLift);
    }

    [Fact]
    public void A_dash_cut_sends_the_first_into_the_next()
    {
        var sim = Sim(["mushroom", "mushroom"], Middle + 480, 360);
        Run(sim, 31);
        sim.Step(new DuelInput(MoveX: 1, DashPressed: true));
        var bowled = false;
        for (var i = 0; i < 60; i++)
        {
            sim.Step(new DuelInput(MoveX: 1, SlashPressed: i == 6));
            bowled |= sim.Events.Any(item => item.Kind == PlayEventKind.Bowled);
        }

        Assert.True(bowled);
    }

    [Fact]
    public void Monsters_alone_never_heal_each_other()
    {
        var sim = Sim(["mushroom", "beetle", "mushroom", "beetle", "mushroom"], Middle, 200);
        Run(sim, 60 * 40);
        Assert.All(sim.Monsters, monster => Assert.Equal(monster.Health.Max, monster.Health.Current));
        Assert.Equal(5, sim.Monsters.Count);
    }

    [Fact]
    public void A_bounce_gives_back_the_dash_and_carries_on_a_beetle()
    {
        var sim = Sim(["beetle"], Middle + 500);
        var hero = sim.Hero;
        var beetle = sim.Monsters[0];
        while (beetle.State != PlayMonsterState.Attack)
        {
            sim.Step(default);
        }

        sim.Step(new DuelInput(JumpPressed: true, JumpHeld: true));
        for (var i = 0; i < 60 && hero.AirRow == 0; i++)
        {
            sim.Step(new DuelInput(JumpHeld: true, DownHeld: true, SlashPressed: MathF.Abs(beetle.X - hero.X) < 200));
        }

        Assert.Equal(1, hero.AirRow);
        Assert.True(hero.VelocityX < -500, $"carried with {hero.VelocityX}"); // it ran to the left
        Assert.False(hero.OnFloor);
        Assert.NotEqual(PlayMonsterState.Attack, beetle.State);
    }

    [Fact]
    public void A_light_slash_does_not_stop_a_running_beetle()
    {
        var sim = Sim(["beetle"], Middle + 500);
        var beetle = sim.Monsters[0];
        while (beetle.State != PlayMonsterState.Attack)
        {
            sim.Step(default);
        }

        beetle.Push(5, 200, 0, 20, 1);
        Assert.Equal(PlayMonsterState.Attack, beetle.State);
        beetle.Throw(5, 200, -900, 2);
        Assert.Equal(PlayMonsterState.Thrown, beetle.State);
    }

    [Fact]
    public void A_fall_from_the_top_shakes_more_than_a_hop()
    {
        Assert.True(StompFrom(-1500) > StompFrom(-215) + 40);
    }

    [Fact]
    public void A_long_fall_onto_a_head_throws_the_others_too()
    {
        var place = new PlaceDef(1800, 2000, Middle, [], [], [new PlayGroupDef("all", Middle, 0, 160, ["mushroom", "mushroom", "mushroom"], 20)]);
        var sim = new PlaySim(Def, place, TestData.Game.AttackSet(Def.Hero.AttackSet), 1);
        sim.Hero.MoveTo(Middle, -1500);
        var flying = 0;
        for (var i = 0; i < 200 && flying == 0; i++)
        {
            sim.Step(new DuelInput(DownHeld: true, SlashPressed: !sim.Hero.IsPlunging));
            flying = sim.Events.Any(item => item.Kind == PlayEventKind.Stomp) ? sim.Monsters.Count(monster => monster.State == PlayMonsterState.Thrown) : 0;
        }

        Assert.Equal(1, sim.Hero.AirRow);
        Assert.Equal(2, flying);
    }

    [Fact]
    public void Nothing_ends_when_she_falls()
    {
        var sim = Sim([], Middle);
        sim.Hero.TakeHit(1000, 1);
        Assert.True(sim.Hero.IsDown);
        Run(sim, Def.Hero.ReviveTicks + 1);
        Assert.False(sim.Hero.IsDown);
        Assert.Equal(Def.Hero.MaxHp, sim.Hero.Health.Current);
    }

    [Fact]
    public void A_healed_group_comes_back()
    {
        var sim = Sim(["mushroom"], Middle, returns: true);
        sim.Monsters[0].Throw(1000, 400, -300, 1);
        var first = sim.Monsters[0].Id;
        Run(sim, 100);
        Assert.NotEqual(first, Assert.Single(sim.Monsters).Id);
        Assert.Equal(1, sim.HealedCount);
    }

    [Fact]
    public void The_bell_at_the_top_can_be_reached()
    {
        var place = Def.Garden with { Groups = [] };
        var sim = new PlaySim(Def, place, TestData.Game.AttackSet(Def.Hero.AttackSet), 1);
        var bot = new ClimbBot();
        var highest = 0f;
        while (sim.Tick < 60 * 90)
        {
            sim.Step(bot.Decide(sim));
            highest = MathF.Min(highest, sim.Hero.Y);
            if (sim.Events.Any(item => item is { Kind: PlayEventKind.Bounce, Name: BounceNames.Bell }))
            {
                return;
            }
        }

        Assert.Fail($"only got to {highest}");
    }

    private static int StompFrom(float height)
    {
        var place = new PlaceDef(1800, 2000, Middle, [new DuelLedgeDef(Middle, height, 300)], [], []);
        var sim = new PlaySim(Def, place, TestData.Game.AttackSet(Def.Hero.AttackSet), 1);
        sim.Hero.MoveTo(Middle, height);
        sim.Step(default);
        for (var i = 0; i < 8; i++)
        {
            sim.Step(new DuelInput(DownHeld: true)); // through the ledge
        }

        for (var i = 0; i < 200; i++)
        {
            sim.Step(new DuelInput(DownHeld: true, SlashPressed: !sim.Hero.IsPlunging));
            if (sim.Events.FirstOrDefault(item => item.Kind == PlayEventKind.Stomp) is { Kind: PlayEventKind.Stomp } stomp)
            {
                return stomp.Amount;
            }
        }

        return -1;
    }

    private static void Run(PlaySim sim, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(default);
        }
    }

    private static PlaySim Sim(string[] monsters, float x, float spacing = 200, bool returns = false)
    {
        var place = new PlaceDef(1800, 1200, Middle, [], [], monsters.Length == 0 ? [] : [new PlayGroupDef("all", x, 0, spacing, monsters, 20)]);
        return new PlaySim(Def, place, TestData.Game.AttackSet(Def.Hero.AttackSet), 1, returns);
    }
}
