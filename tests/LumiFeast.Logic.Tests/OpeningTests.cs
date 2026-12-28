using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Opening;
using LumiFeast.Logic.Duel.Run;
using Xunit;
using Xunit.Abstractions;

namespace LumiFeast.Logic.Tests;

/// <summary>The first six minutes: thorns, the chase, and whole plays by bots.</summary>
public class OpeningTests(ITestOutputHelper output)
{
    private const int TenMinutes = 36000;
    private const int TwoMinutes = 7200;

    private static readonly OpeningDef Def = TestData.Game.Opening;

    private static OpeningStory Story(ulong seed = 1, string? from = null) => new(Def, TestData.Game.Duel, TestData.Game.AttackSet(Def.AttackSet), seed, from);

    private static OpeningStory Play(DuelBot fighter, bool explores, bool reads, ulong seed, out int ticks)
    {
        var story = Story(seed);
        var bot = new OpeningBot(fighter, explores, reads);
        for (ticks = 0; ticks < TenMinutes && story.Phase != OpeningPhase.Done; ticks++)
        {
            story.Step(bot.Decide(story));
        }

        return story;
    }

    public static TheoryData<string, bool, bool> Players => new()
    {
        { "human_through", true, true },
        { "human_through", false, false },
        { "mash_z", false, false },
        { "mash_dash", true, false },
    };

    [Theory]
    [MemberData(nameof(Players))]
    public void EverybodyReachesTheEnd(string kind, bool explores, bool reads)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var story = Play(DuelBot.Create(kind, seed, 8), explores, reads, seed, out var ticks);
            var stats = story.Stats;
            output.WriteLine($"{kind} {seed}: {ticks / 3600}:{ticks / 60 % 60:00} {story.Phase} in {story.Room.Id}, damage {stats.DamageTaken}, hits {stats.Hits}, downs {stats.Downs}, dodges {stats.Dodges}, cuts {stats.DashCuts}, walls {stats.WallsCut}, caught {stats.Caught}, rice {story.Rice}; {string.Join(' ', stats.RoomTicks.Select(pair => $"{pair.Key} {pair.Value / 60}"))}");
            if (story.Phase != OpeningPhase.Done)
            {
                var hero = story.Sim.Hero;
                output.WriteLine($"stuck at {hero.X:0} {hero.Y:0}, talk {story.Talk?.Id}, cut {story.KnowsCut}, monsters {string.Join(' ', story.Sim.Monsters.Select(monster => $"{monster.Def.Id} {monster.X:0} {monster.State}"))}");
            }

            Assert.Equal(OpeningPhase.Done, story.Phase);
        }
    }

    /// <summary>Jumps and slashes, nothing else.</summary>
    private sealed class AirMasher : DuelBot
    {
        public override DuelInput Decide(DuelSim sim) => new(
            Nearest(sim) is { } target && Gap(sim, target) > 60 ? Toward(sim, target) : 0,
            JumpPressed: sim.Hero.OnFloor,
            JumpHeld: true,
            SlashPressed: sim.Tick % 6 == 0);
    }

    [Theory]
    [InlineData("human_through", 0, 0.5f, 25)]
    [InlineData("through", 0, 0.5f, 5)]
    [InlineData("mash_dash", 0.5f, 9, 100)] // he learns the new move
    [InlineData("mash_z", 2, 9, 200)] // one button loses to him several times
    [InlineData("air", 1, 9, 100)]
    [InlineData("mash_far", 1, 9, 100)]
    [InlineData("mash_slow", 0, 9, 40)]
    [InlineData("mash_cut", 1, 9, 100)] // Shift, Z, Shift, Z
    [InlineData("mash_cut_twice", 1, 9, 100)]
    [InlineData("mash_both", 1, 9, 100)]
    [InlineData("reader", 0, 0.5f, 5)]
    public void TheDuelIsFairAndNoButtonWinsIt(string kind, float fewestLosses, float mostLosses, int leastDamage)
    {
        var (time, damage, losses, untouched, open) = (0, 0, 0, 0, 0);
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var story = Story(seed, "den");
            var bot = new OpeningBot(kind == "air" ? new AirMasher() : DuelBot.Create(kind, seed, 8), false, false);
            for (var i = 0; i < TwoMinutes && !story.ThiefHealed; i++)
            {
                story.Step(bot.Decide(story));
            }

            time += story.Stats.Ticks / 60;
            damage += story.Stats.DamageTaken;
            losses += story.Stats.Downs;
            untouched += story.Stats.Hits == 0 ? 1 : 0;
            if (!story.ThiefHealed)
            {
                open++;
            }
        }

        output.WriteLine($"duel {kind}: {time / 20} s, damage {damage / 20}, lost {losses / 20f}, never hit {untouched} of 20, not won in two minutes {open}");
        Assert.InRange(losses / 20f, fewestLosses, mostLosses);
        Assert.True(damage / 20 >= leastDamage, $"{damage / 20}");
        Assert.True(untouched <= 5, $"{untouched}");
    }

    [Fact]
    public void TheHeartIsNotReachedFromBelow()
    {
        var story = Story(from: "fork");
        Until(story, () => story.Sim.Hero.X >= 250, () => new DuelInput(1), TwoMinutes);
        for (var i = 0; i < 120; i++)
        {
            story.Step(new DuelInput(0, JumpPressed: i % 40 == 0, JumpHeld: true));
        }

        Assert.NotNull(story.Place.Heart);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NobodyHurtsHerWhileSheLearns(bool reads)
    {
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var story = Story(seed, "hollow");
            var bot = new OpeningBot(DuelBot.Create("human_through", seed, 8), false, reads);
            Until(story, () => story.KnowsCut, () => bot.Decide(story), TenMinutes);
            var hits = story.Stats.Hits;
            Until(story, () => story.Talk is not { Hold: true }, () => bot.Decide(story), TwoMinutes);
            Assert.Equal(hits, story.Stats.Hits);
        }
    }

    [Fact]
    public void AfterTheLongPatchTheChaseStartsAgainThere()
    {
        var story = Story(from: "chase");
        var bot = new OpeningBot(DuelBot.Create("human_through", 1, 8), false, false);
        Until(story, () => story.Sim.Hero.X > Def.Chase.Checkpoint + 100, () => bot.Decide(story), TwoMinutes);
        Until(story, () => story.Events.Any(item => item.Kind == OpeningEventKind.Again), () => default, TwoMinutes);
        Assert.Equal(Def.Chase.Checkpoint, story.Sim.Hero.X, 1f);
        Until(story, () => story.Room.Id == "den", () => bot.Decide(story), TwoMinutes);
    }

    [Theory]
    [InlineData("home")]
    [InlineData("clearing")]
    [InlineData("path")]
    [InlineData("fork")]
    [InlineData("hollow")]
    [InlineData("chase")]
    [InlineData("den")]
    [InlineData("valley")]
    public void NobodyGetsStuckFromAnyRoom(string room)
    {
        for (ulong seed = 1; seed <= 3; seed++)
        {
            var story = Story(seed, room);
            var bot = new OpeningBot(DuelBot.Create("human_through", seed, 8), seed == 1, seed == 2);
            Until(story, () => story.Phase == OpeningPhase.Done, () => bot.Decide(story), TenMinutes);
        }
    }

    [Fact]
    public void ThornsStopHerAndHerSlash()
    {
        var story = Story(from: "chase");
        var wall = story.Place.Walls[0];
        for (var i = 0; i < 400 && story.Phase == OpeningPhase.Play; i++)
        {
            story.Step(new DuelInput(1, SlashPressed: i % 8 == 0));
            Assert.True(story.Sim.Hero.X < wall.Def.X);
        }

        Assert.Equal(ThornWallState.Standing, wall.State);
    }

    [Fact]
    public void TheDashCutOpensThem()
    {
        var story = Story(from: "chase");
        var wall = story.Place.Walls[0];
        Until(story, () => story.Sim.Hero.X > wall.Def.X - 330, () => new DuelInput(1));
        story.Step(new DuelInput(1, DashPressed: true));
        story.Step(new DuelInput(1, SlashPressed: true));
        Until(story, () => wall.State == ThornWallState.Cut, () => new DuelInput(1), 40);
        Until(story, () => story.Sim.Hero.X > wall.Def.X + 100, () => new DuelInput(1), 60);
    }

    [Fact]
    public void WhoStandsStillIsCaughtAndBeginsTheRoomAgain()
    {
        var story = Story(from: "chase");
        var caught = 0;
        Until(story, () => story.Sim.Hero.X > 900, () => new DuelInput(1));
        Until(
            story,
            () =>
            {
                caught += story.Events.Count(item => item.Kind == OpeningEventKind.Caught);
                return story.Phase == OpeningPhase.Down;
            },
            () => default,
            TwoMinutes);
        Assert.InRange(caught, 3, 12); // it hurts, but it is not the end at once
        Until(story, () => story.Phase == OpeningPhase.Play, () => default);
        Assert.Equal("chase", story.Room.Id);
        Assert.Equal(story.Sim.Hero.Health.Max, story.Sim.Hero.Health.Current);
        Assert.True(story.Sim.Hero.X < 300);
        Assert.All(story.Place.Walls.Where(wall => wall.Def.GrowsAt is null), wall => Assert.Equal(ThornWallState.Standing, wall.State));
    }

    [Fact]
    public void WhatSheFoundStaysWithHer()
    {
        var story = Story(from: "fork");
        var bot = new OpeningBot(DuelBot.Create("human_through", 1, 8), true, false);
        Until(story, () => story.Rice > 0 && story.Sim.Hero.Health.Max > TestData.Game.Duel.Hero.MaxHp, () => bot.Decide(story), TwoMinutes);
        var (rice, health) = (story.Rice, story.Sim.Hero.Health.Max);
        story.Sim.Hero.Health.Damage(story.Sim.Hero.Health.Current - 1);
        Until(story, () => story.Room.Id == "chase", () => bot.Decide(story), TwoMinutes);
        story.Sim.Hero.Health.Damage(story.Sim.Hero.Health.Current - 1);
        Until(story, () => story.Phase == OpeningPhase.Down, () => new DuelInput(story.Sim.Hero.X < 900 ? 1 : 0), TwoMinutes);
        Until(story, () => story.Phase == OpeningPhase.Play, () => default);
        Assert.Equal(health, story.Sim.Hero.Health.Max);
        Assert.True(story.Rice >= rice);
    }

    [Fact]
    public void NobodyLeavesTheDenBeforeHeIsHealed()
    {
        var story = Story(from: "den");
        Until(story, () => story.Rival is not null, () => new DuelInput(1, SlashPressed: story.Talk is { Hold: true } && story.Sim.Tick % 20 == 0), TwoMinutes);
        for (var i = 0; i < 1200; i++)
        {
            story.Step(new DuelInput(1, JumpPressed: i % 50 == 0, JumpHeld: true, DashPressed: i % 40 == 0, SlashPressed: i % 40 == 1));
            Assert.Equal("den", story.Room.Id);
        }
    }

    [Fact]
    public void EveryLineIsWritten()
    {
        var messages = MessageCatalog.Parse(new DiskDataSource().ReadText(DataPaths.Messages));
        var texts = Def.Talks.Values.SelectMany(talk => talk.Steps).Select(step => step.Text).OfType<string>().Concat(Def.Rooms.SelectMany(room => room.Signs ?? []).Select(sign => sign.Text));
        Assert.All(texts, text => Assert.False(messages.Get(text).StartsWith('!'), text));
    }

    private static void Until(OpeningStory story, Func<bool> done, Func<DuelInput> input, int ticks = 900)
    {
        for (var i = 0; i < ticks; i++)
        {
            if (done())
            {
                return;
            }

            story.Step(input());
        }

        Assert.Fail($"still in {story.Room.Id} at {story.Sim.Hero.X:0} {story.Sim.Hero.Y:0}, {story.Phase}, talk {story.Talk?.Id}");
    }
}
