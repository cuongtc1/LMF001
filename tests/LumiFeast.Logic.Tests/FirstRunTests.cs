using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;
using LumiFeast.Logic.Duel.Run;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>The rules of a run, one at a time, in the real rooms.</summary>
public sealed class FirstRunTests
{
    [Fact]
    public void Walking_over_the_end_of_a_room_is_a_step_into_the_next_one()
    {
        var run = New();
        var speed = 0f;
        Until(run, () => run.Room.Id == "path", () =>
        {
            speed = run.Sim.Hero.VelocityX;
            return new DuelInput(1);
        });
        Assert.InRange(run.Sim.Hero.X, 0, 20);
        Assert.Equal(speed, run.Sim.Hero.VelocityX);
        Assert.Contains(run.Events, item => item is { Kind: RunEventKind.Entered, Name: "path" });
        Until(run, () => run.Room.Id == "meadow", () => new DuelInput(-1));
        Assert.True(run.Sim.Hero.X > run.Room.Width - 20);
    }

    [Fact]
    public void The_start_has_a_wall_on_the_left()
    {
        var run = New();
        Hold(run, new DuelInput(-1), 200);
        Assert.Equal("meadow", run.Room.Id);
        Assert.True(run.Sim.Hero.X > 0);
    }

    [Fact]
    public void Gates_close_when_monsters_rise_and_open_when_all_are_healed()
    {
        var run = New();
        GoTo(run, "path");
        Assert.Empty(run.Sim.Monsters);
        Until(run, () => run.Phase == RunPhase.Fight, () => new DuelInput(1));
        run.Step(default);
        Assert.False(run.Sim.Space.OpenLeft || run.Sim.Space.OpenRight);
        Assert.All(run.Sim.Monsters, monster => Assert.True(MathF.Abs(monster.X - run.Sim.Hero.X) >= run.Def.SpawnGap));
        var waves = 0;
        while (run.Phase == RunPhase.Fight)
        {
            waves += run.Sim.Monsters.Any(monster => monster.IsAlive) ? 1 : 0;
            HealAll(run);
        }

        Assert.Equal(run.Room.Waves!.Count, waves);
        run.Step(default);
        Assert.True(run.Sim.Space.OpenLeft && run.Sim.Space.OpenRight);
        Until(run, () => run.Room.Id == "bend", () => new DuelInput(1));
        Until(run, () => run.Room.Id == "path", () => new DuelInput(-1));
        Hold(run, new DuelInput(-1), 200);
        Assert.Equal(RunPhase.Walk, run.Phase);
    }

    [Fact]
    public void Two_beetles_rise_on_both_sides_far_from_the_doors()
    {
        var run = New();
        GoTo(run, "crossing");
        Until(run, () => run.Phase == RunPhase.Fight, () => new DuelInput(1));
        Assert.Equal([-1, 1], run.Sim.Monsters.Select(monster => Math.Sign(monster.X - run.Sim.Hero.X)).Order());
        Assert.All(run.Sim.Monsters, monster => Assert.InRange(monster.X, 700, run.Room.Width - 700));
    }

    [Fact]
    public void One_way_of_the_fork_closes_the_other()
    {
        var run = New();
        GoTo(run, "nest");
        Assert.Equal(0, run.Sim.Hero.Y);
        Until(run, () => run.Room.Id == "fork", () => new DuelInput(-1));
        Assert.Equal(-410, run.Sim.Hero.Y);
        Assert.DoesNotContain(run.Map.OpenExits(run.Room), exit => exit.To == "den");
        Hold(run, new DuelInput(DownHeld: true), 40);
        Hold(run, new DuelInput(1), 60);
        Assert.Equal("fork", run.Room.Id); // a wall where the lower way was
        GoTo(run, "camp_1");
        Assert.False(run.Map.StateOf(run.Map.Room("den")).Visited);
        Assert.Equal("nest", run.Map.ExitAt(-1, 0)!.To);
    }

    [Fact]
    public void A_slash_or_a_touch_opens_the_chest_once()
    {
        var run = New();
        GoTo(run, "camp_1");
        Assert.Single(run.Boons.Taken);
    }

    [Fact]
    public void The_elite_monster_comes_along()
    {
        var run = New();
        GoTo(run, "camp_1", "den");
        Assert.Equal(run.Map.Room("den").Friend, run.Friend);
        Assert.Empty(run.Boons.Taken);

        // the big one goes home, a small one of its kind walks beside her and helps in the next fight
        var friend = run.Boons.Friend!;
        Assert.Equal("beetle", friend.Monster.Id);
        GoTo(run, "crossing");
        Assert.InRange(friend.X, run.Sim.Hero.X - 600, run.Sim.Hero.X + 600);
        Until(run, () => run.Phase == RunPhase.Fight, () => new DuelInput(1));
        var helped = false;
        var bot = DuelBot.Create("reader", 1, 8);
        for (var i = 0; i < 1200 && !helped; i++)
        {
            run.Step(bot.Decide(run.Sim));
            helped = run.Sim.Events.Any(item => item is { Kind: DuelEventKind.SlashHit, Name: RunBoons.FriendHit });
        }

        Assert.True(helped);
    }

    [Fact]
    public void The_campfire_stops_her_heals_and_gives_one_card()
    {
        var run = New();
        GoTo(run, "camp_1");
        run.Sim.Hero.Health.Damage(60);
        Until(run, () => run.Campfire is not null, () => new DuelInput(1));
        Assert.InRange(run.Sim.Hero.X, run.Room.CampX!.Value - run.Def.Camp.Seat - 30, run.Room.CampX!.Value - run.Def.Camp.Seat + 30);
        Assert.Equal(1, run.Sim.Hero.Facing);
        Assert.Equal(40 + run.Def.Camp.Heal, run.Sim.Hero.Health.Current);
        var taken = run.Boons.Taken.Count;
        var fire = run.Campfire!;
        run.Step(new DuelInput(1, SlashPressed: true));
        Assert.False(fire.IsLeaving); // a mashed Z and the key still held count for nothing
        var pointed = fire.Pointed;
        Hold(run, default, run.Def.Camp.ReadTicks);
        run.Step(new DuelInput(1));
        Assert.Equal((pointed + 1) % fire.Choices.Count, fire.Pointed);
        run.Step(new DuelInput(1, SlashPressed: true));
        Hold(run, default, run.Def.Camp.StandTicks + 1);
        Assert.Equal(RunPhase.Walk, run.Phase);
        Assert.Equal(fire.Choices[fire.Pointed], run.Boons.Taken[taken]);
        Hold(run, default, 30);
        Assert.Equal(RunPhase.Walk, run.Phase); // once per run
    }

    [Fact]
    public void Health_goes_from_room_to_room_and_an_empty_bar_ends_the_run()
    {
        var run = New();
        run.Sim.Hero.Health.Damage(30);
        GoTo(run, "path");
        Assert.Equal(70, run.Sim.Hero.Health.Current);
        run.Sim.Hero.TakeHit(500, true, 1, out _);
        Hold(run, default, 2);
        Assert.Equal(RunPhase.Lost, run.Phase);
        Assert.False(run.IsOver);
        Hold(run, default, run.Def.EndTicks);
        Assert.True(run.IsOver);
    }

    [Fact]
    public void The_run_is_won_with_the_boss()
    {
        var run = New();
        GoTo(run, "hollow");
        Until(run, () => run.Phase == RunPhase.Fight, () => new DuelInput(1));
        HealAll(run);
        Assert.Equal(RunPhase.Won, run.Phase);
    }

    [Fact]
    public void A_hidden_room_is_not_on_the_map_until_it_is_found()
    {
        var run = New();
        GoTo(run, "camp_2");
        Assert.False(run.Map.IsKnown(run.Map.Room("loft")));
        Assert.True(run.Map.IsKnown(run.Map.Room("hollow")));
        run = New();
        GoTo(run, "loft", explores: true);
        Assert.True(run.Map.IsKnown(run.Room));
    }

    internal static FirstRun New(ulong seed = 1)
    {
        var data = TestData.Game;
        return new FirstRun(data.FirstRun, data.Duel, data.AttackSet(data.Duel.Hero.AttackSet), data.Boons, seed);
    }

    /// <summary>Walks there; every monster on the way is healed at once.</summary>
    private static void GoTo(FirstRun run, string room, string way = "nest", bool explores = false)
    {
        var bot = new RunBot(DuelBot.Create("mash_z", 1, 8), way, explores);
        for (var i = 0; i < 10000 && run.Room.Id != room; i++)
        {
            if (run.Phase == RunPhase.Fight)
            {
                HealAll(run);
            }
            else
            {
                run.Step(bot.Decide(run));
            }
        }

        Assert.Equal(room, run.Room.Id);
    }

    private static void HealAll(FirstRun run)
    {
        foreach (var monster in run.Sim.Monsters.Where(monster => monster.IsAlive).ToList())
        {
            monster.TakeSlash(100000, 0, 1, "z1");
        }

        run.Step(default);
    }

    private static void Until(FirstRun run, Func<bool> done, Func<DuelInput> input)
    {
        for (var i = 0; i < 2000 && !done(); i++)
        {
            run.Step(input());
        }

        Assert.True(done());
    }

    private static void Hold(FirstRun run, in DuelInput input, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            run.Step(input);
        }
    }
}
