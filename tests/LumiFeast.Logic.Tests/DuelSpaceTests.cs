using LumiFeast.Logic.Duel;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>Fights outside the list of waves, and rooms with ledges and open sides.</summary>
public class DuelSpaceTests
{
    private const float LedgeY = -205;
    private static readonly DuelLedgeDef Ledge = new(800, LedgeY, 400);

    [Fact]
    public void A_fight_starts_with_the_health_and_the_width_it_is_given()
    {
        var sim = Sim();
        sim.StartFight(new FightDef([new DuelSpawnDef("mushroom", 2900), new DuelSpawnDef("beetle", 200)], 3000), 1500, -1, 37);
        Assert.Equal(37, sim.Hero.Health.Current);
        Assert.Equal((1500, -1), (sim.Hero.X, sim.Hero.Facing));
        Assert.Equal(["mushroom", "beetle"], sim.Monsters.Select(monster => monster.Def.Id));
        Walk(sim, 1, 400);
        Assert.InRange(sim.Hero.X, 2400, 3000);
    }

    [Fact]
    public void It_is_never_won_by_itself_and_lost_when_the_hero_falls()
    {
        var sim = Sim();
        sim.StartFight(new FightDef([], 2000), 500, 1, 100);
        Walk(sim, 0, 300);
        Assert.Equal(DuelState.Fighting, sim.State);
        sim.Hero.TakeHit(1000, true, 1, out _);
        Walk(sim, 0, 1);
        Assert.Equal(DuelState.Lost, sim.State);
    }

    [Fact]
    public void A_new_wave_leaves_the_hero_alone()
    {
        var sim = Sim();
        sim.StartFight(new FightDef([], 2000), 500, 1, 80);
        Walk(sim, 1, 30);
        var (hero, x, speed) = (sim.Hero, sim.Hero.X, sim.Hero.VelocityX);
        sim.Spawn([new DuelSpawnDef("mushroom", 1500)]);
        Assert.Same(hero, sim.Hero);
        Assert.Equal((x, speed, 80), (sim.Hero.X, sim.Hero.VelocityX, sim.Hero.Health.Current));
        Assert.Single(sim.Monsters);
    }

    [Fact]
    public void The_hero_jumps_up_through_a_ledge_stands_on_it_and_drops_down()
    {
        var sim = InRoom(Ledge.X);
        sim.Step(new DuelInput(JumpPressed: true, JumpHeld: true));
        Hold(sim, new DuelInput(JumpHeld: true), 60);
        Assert.Equal(LedgeY, sim.Hero.Y);
        Assert.True(sim.Hero.OnFloor);
        Hold(sim, new DuelInput(DownHeld: true), 1);
        Hold(sim, default, 40);
        Assert.Equal(0, sim.Hero.Y);
    }

    [Fact]
    public void Walking_off_a_ledge_falls_to_the_floor_without_a_jump()
    {
        var sim = InRoom(Ledge.X);
        sim.Step(new DuelInput(JumpPressed: true, JumpHeld: true));
        Hold(sim, new DuelInput(JumpHeld: true), 60);
        var jumps = 0;
        for (var i = 0; i < 90; i++)
        {
            sim.Step(new DuelInput(1));
            jumps += sim.Events.Count(item => item.Kind == DuelEventKind.Jump);
        }

        Assert.Equal((0, 0), (sim.Hero.Y, jumps));
    }

    [Fact]
    public void A_wall_stops_the_hero_and_an_open_side_does_not()
    {
        var sim = InRoom(1900);
        Walk(sim, 1, 60);
        Assert.True(sim.Hero.X < sim.Space.Width);
        sim.Space.OpenRight = true;
        Walk(sim, 1, 60);
        Assert.True(sim.Hero.X > sim.Space.Width);
    }

    [Fact]
    public void The_hero_keeps_the_dash_through_a_door()
    {
        var sim = InRoom(1900);
        sim.Space.OpenRight = true;
        sim.Step(new DuelInput(1, DashPressed: true));
        while (sim.Hero.X <= sim.Space.Width)
        {
            sim.Step(new DuelInput(1));
        }

        Assert.True(sim.Hero.IsDashing);
        sim.EnterRoom(1500, [], sim.Hero.X - sim.Space.Width, sim.Hero.Y);
        Assert.True(sim.Hero.IsDashing);
        sim.Step(new DuelInput(1));
        Assert.InRange(sim.Hero.X, 20, 100);
    }

    private static DuelSim InRoom(float heroX)
    {
        var sim = Sim();
        sim.StartFight(new FightDef([], 2000), heroX, 1, 100);
        sim.EnterRoom(2000, [Ledge], heroX, 0);
        return sim;
    }

    private static DuelSim Sim() => new(TestData.Game.Duel, TestData.Game.AttackSet(TestData.Game.Duel.Hero.AttackSet), 1);

    private static void Walk(DuelSim sim, float moveX, int ticks) => Hold(sim, new DuelInput(moveX), ticks);

    private static void Hold(DuelSim sim, in DuelInput input, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(input);
        }
    }
}
