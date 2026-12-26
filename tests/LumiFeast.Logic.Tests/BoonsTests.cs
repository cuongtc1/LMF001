using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>What Lumi finds in a run: the draws, and each rule of a dish or a friend on its own.</summary>
public sealed class BoonsTests
{
    private static BoonsDef Def => TestData.Game.Boons;

    private static IReadOnlyList<string> Dishes => [.. Def.Dishes.Select(dish => dish.Id)];

    [Fact]
    public void Chests_give_every_dish_once_before_one_comes_again()
    {
        var (boons, sim) = Fight("mushroom");
        var found = new List<string>();
        foreach (var _ in Dishes)
        {
            found.Add(boons.RandomDish());
            boons.Take(found[^1], sim);
        }

        Assert.Equal(Dishes.Order(), found.Order());
        Assert.Contains(boons.RandomDish(), Dishes);
    }

    [Fact]
    public void A_dish_eaten_again_heals()
    {
        var (boons, sim) = Fight("mushroom");
        boons.Take(Dishes[0], sim);
        sim.Hero.Health.Damage(50);
        boons.Take(Dishes[0], sim);
        Assert.Equal(50 + Def.AgainHeal, sim.Hero.Health.Current);
        Assert.Single(boons.Taken);
    }

    [Fact]
    public void Taking_something_is_reported_once()
    {
        var (boons, sim) = Fight("mushroom");
        boons.Take(Dishes[0], sim);
        Assert.Contains(Step(boons, sim), item => item.Kind == DuelEventKind.BoonTaken && item.Name == Dishes[0]);
        Assert.DoesNotContain(Step(boons, sim), item => item.Kind == DuelEventKind.BoonTaken);
    }

    [Fact]
    public void A_campfire_offers_three_different_things_that_are_still_new()
    {
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var (boons, sim) = Fight("mushroom", seed);
            boons.Take(Dishes[0], sim);
            var choices = boons.CampfireChoices();
            Assert.Equal(Math.Min(3, Dishes.Count - 1 + Def.Techniques.Count), choices.Distinct().Count());
            Assert.DoesNotContain(Dishes[0], choices);
        }
    }

    internal static (RunBoons Boons, DuelSim Sim) Fight(string monster, ulong seed = 1, float distance = 400, string? move = null)
    {
        var sim = DuelTestSims.OneMove(monster, distance, move);
        return (new RunBoons(Def, seed), sim);
    }

    internal static List<DuelEvent> Step(RunBoons boons, DuelSim sim, DuelInput input = default, int ticks = 1)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(input);
            boons.Step(sim);
            events.AddRange(sim.Events);
        }

        return events;
    }
}
