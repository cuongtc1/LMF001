using LumiFeast.Logic.Playground;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>
/// The one question of the playground, asked in numbers: standing still with one button must be a clearly worse idea
/// than moving, even on a flat floor where every monster comes to her. The goal is twice as long;
/// the limits below only keep what is reached. Fun is not measured here.
/// </summary>
public sealed class PlaygroundBotTests(ITestOutputHelper output)
{
    private const int Fights = 120;
    private const int Limit = 60 * 90;

    /// <summary>A flat floor with one group, so nobody loses only because of the climb.</summary>
    private static readonly PlaceDef Flat = new(1900, 1200, 950, [], [],
        [new PlayGroupDef("all", 950, 0, 210, ["mushroom", "beetle", "mushroom", "seedling", "mushroom", "mushroom", "beetle", "mushroom"], 1)]);

    public static readonly TheoryData<string> OneButton = ["stand", "chase", "plunge", "dash"];

    [Theory]
    [MemberData(nameof(OneButton))]
    public void One_button_is_never_the_best_way(string name)
    {
        var lazy = Play(name);
        var romp = Play("romp");
        output.WriteLine($"{name}: {lazy}   romp: {romp}");
        Assert.True(lazy.Seconds > romp.Seconds * 1.1f, $"{name} {lazy} against {romp}");
    }

    [Fact]
    public void Standing_still_is_much_slower_and_hurts()
    {
        var stand = Play("stand");
        var romp = Play("romp");
        output.WriteLine($"stand: {stand}   romp: {romp}");
        Assert.True(stand.Seconds >= romp.Seconds * 1.7f && stand.Damage > romp.Damage * 3, $"{stand} against {romp}");
    }

    internal static Result Play(string name)
    {
        var (ticks, damage, row) = (0f, 0f, 0f);
        for (var seed = 1UL; seed <= Fights; seed++)
        {
            var sim = new PlaySim(TestData.Game.Playground, Flat, TestData.Game.AttackSet("playground_sword"), seed, returns: false);
            var bot = PlayBot.Create(name);
            var best = 0;
            while (!sim.IsCleared && sim.Tick < Limit)
            {
                sim.Step(bot.Decide(sim));
                best = Math.Max(best, sim.Row);
            }

            ticks += sim.Tick;
            damage += sim.DamageTaken;
            row += best;
        }

        return new Result(ticks / Fights / 60, damage / Fights, row / Fights);
    }

    internal sealed record Result(float Seconds, float Damage, float Row)
    {
        public override string ToString() => $"{Seconds:0.0} s, hurt {Damage:0}, longest row {Row:0}";
    }
}
