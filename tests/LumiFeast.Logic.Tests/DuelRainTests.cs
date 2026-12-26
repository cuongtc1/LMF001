using LumiFeast.Logic.Duel;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>The promises of the blue attack: hold the guard, no timing, and the sword gets loaded.</summary>
public sealed class DuelRainTests
{
    private const string Boss = "big_mushroom";
    private const string Rain = "spore_rain";
    private const int WholeRain = 280;

    /// <summary>Longest human reaction, counted from the start of the warning.</summary>
    private const int Slow = 60;

    private static DuelMoveDef Move => TestData.Game.Duel.Monsters[Boss].Moves.Single(move => move.Id == Rain);

    [Fact]
    public void Holding_the_guard_from_any_moment_of_the_warning_keeps_dry_and_loads_the_sword()
    {
        for (var press = 0; press <= Move.WindupTicks; press += 4)
        {
            var events = Play(tick => new DuelInput(GuardHeld: tick >= press), out _);
            Assert.Contains(events, item => item.Kind == DuelEventKind.RainWarning);
            Assert.DoesNotContain(events, item => item.Kind is DuelEventKind.Drenched or DuelEventKind.HeroHurt);
            Assert.Single(events, item => item.Kind == DuelEventKind.SwordLoaded);
            Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.Cue); // blue never comes with yellow
        }
    }

    [Fact]
    public void A_late_guard_costs_little_and_still_works()
    {
        var events = Play(tick => new DuelInput(GuardHeld: tick >= Move.WindupTicks + Slow), out _);
        Assert.InRange(events.Where(item => item.Kind == DuelEventKind.Drenched).Sum(item => item.Amount), 1, 12);
        Assert.Contains(events, item => item.Kind == DuelEventKind.SwordLoaded);
    }

    [Fact]
    public void Dashing_does_not_keep_dry()
    {
        var events = Play(tick => new DuelInput(tick / 40 % 2 == 0 ? 1 : -1, DashPressed: true), out _);
        Assert.True(events.Count(item => item.Kind == DuelEventKind.Drenched) >= 3);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(30)]
    [InlineData(2)]
    public void Doing_nothing_costs_less_than_a_third_of_the_health_and_never_the_last_point(int health)
    {
        var events = Play(_ => default, out var hero, health);
        Assert.True(events.Where(item => item.Kind == DuelEventKind.Drenched).Sum(item => item.Amount) <= 33);
        Assert.False(hero.Health.IsDead);
    }

    [Fact]
    public void The_loaded_slash_is_big_once()
    {
        Play(tick => new DuelInput(GuardHeld: true), out var hero, out var sim);
        Assert.True(hero.IsLoaded);
        var damage = new List<int>();
        for (var tick = 0; tick < 200 && damage.Count < 2; tick++)
        {
            var gap = sim.Monsters[0].X - hero.X;
            sim.Step(new DuelInput(gap > 220 ? 1 : 0, SlashPressed: gap <= 220 && tick % 8 == 0));
            damage.AddRange(sim.Events.Where(item => item.Kind == DuelEventKind.SlashHit).Select(item => item.Amount));
        }

        Assert.Equal(damage[1] * TestData.Game.Duel.Hero.Load.DamageScale, damage[0], 1);
    }

    [Fact]
    public void Breaking_or_healing_the_monster_stops_the_rain_at_once()
    {
        var sim = AtRain(100);
        while (!sim.Monsters[0].IsRaining)
        {
            sim.Step(default);
        }

        sim.Monsters[0].TakeSlash(1, 1000, 1, "test");
        Assert.Contains(sim.Events, item => item.Kind == DuelEventKind.RainEnded);
        Assert.False(sim.Monsters[0].IsRaining);
    }

    private static DuelSim AtRain(int health)
    {
        var sim = DuelTestSims.OneMove(Boss, 400, Rain);
        sim.Hero.Health.Damage(sim.Hero.Health.Max - health);
        while (sim.Monsters[0].State != DuelMonsterState.Windup)
        {
            sim.Step(default);
        }

        return sim;
    }

    private static List<DuelEvent> Play(Func<int, DuelInput> input, out DuelHero hero, int health = 100) => Play(input, out hero, out _, health);

    private static List<DuelEvent> Play(Func<int, DuelInput> input, out DuelHero hero, out DuelSim sim, int health = 100)
    {
        sim = AtRain(health);
        hero = sim.Hero;
        var events = sim.Events.ToList();
        for (var tick = 0; tick < WholeRain && sim.Events.All(item => item.Kind != DuelEventKind.RainEnded); tick++)
        {
            sim.Step(input(tick));
            events.AddRange(sim.Events);
        }

        return events;
    }
}
