using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Duel;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>The four branches of the slash chain, with and without the technique.</summary>
public sealed class TechniqueTests
{
    private static DuelTechniquesDef Def => TestData.Game.Duel.Hero.Techniques;

    [Theory]
    [InlineData(true, "dash_cut")]
    [InlineData(false, "z1")]
    public void Z_during_a_dash_becomes_the_dash_cut(bool known, string first)
    {
        var sim = Fight(SwordTechniques.DashCut, known, 500);
        Step(sim, new DuelInput(1, DashPressed: true));
        Step(sim, new DuelInput(1), 4);
        Assert.Equal(first, FirstSwing(Step(sim, new DuelInput(1, SlashPressed: true)).Concat(Step(sim, ticks: 30))));
    }

    [Fact]
    public void After_the_dash_cut_the_next_slash_is_already_the_third()
    {
        var sim = Fight(SwordTechniques.DashCut, true, 500);
        Step(sim, new DuelInput(1, DashPressed: true));
        var swings = Enumerable.Range(0, 60).SelectMany(i => Step(sim, new DuelInput(SlashPressed: i % 8 == 0))).Where(item => item.Kind == DuelEventKind.Swing).Select(item => item.Name).Take(2);
        Assert.Equal(["dash_cut", "z3"], swings);
    }

    [Fact]
    public void The_dash_cut_is_as_safe_as_the_dash_until_the_blade_is_through()
    {
        var sim = Fight(SwordTechniques.DashCut, true, 900);
        Step(sim, new DuelInput(1, DashPressed: true));
        while (sim.Hero.Attack is null)
        {
            Step(sim, new DuelInput(1, SlashPressed: true));
        }

        while (sim.Hero.Phase is AttackPhase.Startup or AttackPhase.Active)
        {
            Assert.True(sim.Hero.IsSafe);
            Step(sim);
        }

        Assert.False(sim.Hero.IsSafe);
    }

    [Fact]
    public void Long_after_a_dash_Z_is_the_first_slash_again()
    {
        var sim = Fight(SwordTechniques.DashCut, true, 900);
        Step(sim, new DuelInput(1, DashPressed: true));
        Step(sim, ticks: sim.Def.Hero.Movement.DashTicks + Def.DashCutTicks + 1);
        Assert.Equal("z1", FirstSwing(Step(sim, new DuelInput(SlashPressed: true)).Concat(Step(sim, ticks: 20))));
    }

    [Theory]
    [InlineData(true, "answer_cut")]
    [InlineData(false, "z1")]
    public void Z_after_a_clean_dodge_is_the_answer_cut(bool known, string first)
    {
        var sim = Fight(SwordTechniques.AnswerCut, known, 220, "headbutt");
        while (!sim.Monsters[0].InCue)
        {
            Step(sim);
        }

        Step(sim, new DuelInput(1, DashPressed: true));
        Assert.Contains(Step(sim, ticks: 12), item => item.Kind == DuelEventKind.CleanDodge);
        var events = Step(sim, new DuelInput(SlashPressed: true)).Concat(Step(sim, ticks: 40)).ToList();
        Assert.Equal(first, FirstSwing(events));
        Assert.Contains(events, item => item.Kind == DuelEventKind.SlashHit && item.Name == first); // she looks back at it, so it lands
    }

    [Fact]
    public void One_clean_dodge_pays_one_answer_cut()
    {
        var sim = Fight(SwordTechniques.AnswerCut, true, 400);
        sim.Hero.CleanDodge();
        var swings = Enumerable.Range(0, 120).SelectMany(i => Step(sim, new DuelInput(SlashPressed: i % 8 == 0))).Count(item => item is { Kind: DuelEventKind.Swing, Name: "answer_cut" });
        Assert.Equal(1, swings);
    }

    [Fact]
    public void In_the_air_Z_cuts_and_a_hit_throws_her_up_again()
    {
        var sim = Fight(SwordTechniques.AirCut, true, 60);
        var events = JumpAndMash(sim);
        Assert.Equal(Def.Bounces, events.Count(item => item.Kind == DuelEventKind.Bounce));
        Assert.Equal(Def.Bounces + 1, events.Count(item => item is { Kind: DuelEventKind.SlashHit, Name: "air_cut" }));
    }

    [Fact]
    public void Without_a_hit_there_is_one_air_cut_per_jump()
    {
        var sim = Fight(SwordTechniques.AirCut, true, 900);
        var events = JumpAndMash(sim);
        Assert.Equal(1, events.Count(item => item is { Kind: DuelEventKind.Swing, Name: "air_cut" }));
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.Bounce);
    }

    [Fact]
    public void Without_the_technique_Z_does_nothing_in_the_air()
    {
        var sim = Fight(SwordTechniques.AirCut, false, 60);
        Assert.DoesNotContain(JumpAndMash(sim), item => item.Kind == DuelEventKind.Swing);
    }

    [Fact]
    public void Holding_the_third_Z_charges_it_until_she_lets_go()
    {
        var sim = Fight(SwordTechniques.HeavyCut, true, 120);
        GoToThirdSlash(sim);
        var events = Step(sim, new DuelInput(SlashHeld: true), 100);
        Assert.True(sim.Hero.IsCharging);
        Assert.Equal(1, sim.Hero.ChargeShare);
        Assert.Single(events, item => item.Kind == DuelEventKind.Charged);
        Assert.DoesNotContain(events, item => item is { Kind: DuelEventKind.Swing, Name: "z3" });
        var charged = Step(sim, ticks: 20).Single(item => item is { Kind: DuelEventKind.SlashHit, Name: "z3" }).Amount;

        sim = Fight(SwordTechniques.HeavyCut, true, 120);
        GoToThirdSlash(sim);
        var tapped = Step(sim, ticks: 20).Single(item => item is { Kind: DuelEventKind.SlashHit, Name: "z3" }).Amount;
        Assert.Equal(Def.ChargeDamageScale, charged / (float)tapped, 0.05f);
    }

    [Fact]
    public void Without_the_technique_a_held_Z_changes_nothing()
    {
        var sim = Fight(SwordTechniques.HeavyCut, false, 120);
        GoToThirdSlash(sim);
        Assert.Contains(Step(sim, new DuelInput(SlashHeld: true), 20), item => item is { Kind: DuelEventKind.SlashHit, Name: "z3" });
    }

    [Fact]
    public void A_dash_lets_go_of_a_charged_slash_and_the_next_one_starts_empty()
    {
        var sim = Fight(SwordTechniques.HeavyCut, true, 120);
        GoToThirdSlash(sim);
        Step(sim, new DuelInput(SlashHeld: true), 60);
        Step(sim, new DuelInput(-1, DashPressed: true, SlashHeld: true));
        Assert.True(sim.Hero.IsDashing);
        Assert.False(sim.Hero.IsCharging);
        Assert.Equal(0, sim.Hero.ChargeShare);
    }

    [Fact]
    public void A_full_slash_also_hits_behind_her()
    {
        var sim = Fight(SwordTechniques.HeavyCut, true, 150, heroX: TestData.Game.Duel.Hero.Body.Width / 2);
        Step(sim, new DuelInput(-1), 3); // she looks at the wall, so the slashes do not carry her away
        GoToThirdSlash(sim);
        Step(sim, new DuelInput(SlashHeld: true), 60);
        Assert.Contains(Step(sim, ticks: 20), item => item is { Kind: DuelEventKind.SlashHit, Name: "z3" });
    }

    private static DuelSim Fight(string technique, bool known, float distance, string? move = null, float heroX = DuelTestSims.HeroX)
    {
        var sim = DuelTestSims.OneMove("mushroom", distance, move, heroX);
        sim.Hero.Techniques = known ? [technique] : [];
        Step(sim, ticks: 3);
        return sim;
    }

    private static void GoToThirdSlash(DuelSim sim)
    {
        for (var i = 0; i < 100 && sim.Hero.Attack?.Id != "z3"; i++)
        {
            Step(sim, new DuelInput(SlashPressed: i % 6 == 0));
        }

        Assert.Equal("z3", sim.Hero.Attack?.Id);
    }

    private static List<DuelEvent> JumpAndMash(DuelSim sim)
    {
        var events = Step(sim, new DuelInput(JumpPressed: true, JumpHeld: true));
        for (var i = 0; i < 200 && !sim.Hero.OnFloor; i++)
        {
            events.AddRange(Step(sim, new DuelInput(JumpHeld: true, SlashPressed: i % 5 == 0)));
        }

        return events;
    }

    private static string FirstSwing(IEnumerable<DuelEvent> events) => events.First(item => item.Kind == DuelEventKind.Swing).Name;

    private static List<DuelEvent> Step(DuelSim sim, DuelInput input = default, int ticks = 1)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(input);
            events.AddRange(sim.Events);
        }

        return events;
    }
}
