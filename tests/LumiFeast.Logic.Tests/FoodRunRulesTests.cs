using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Food;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>Each rule of "eat it or give it" on its own.</summary>
public sealed class FoodRunRulesTests
{
    private static readonly DuelInput Wait = default;
    private static readonly DuelInput PressC = new(FriendPressed: true);
    private static readonly DuelInput Eat = new(EatHeld: true);

    private static FoodRunDef Def => TestData.Game.FoodRun;

    private static FoodRun Run(bool withFood = true, ulong seed = 1, FoodRunDef? def = null)
    {
        var game = TestData.Game;
        return new FoodRun(def ?? Def, Calm(game.Duel), game.AttackSet(game.Duel.Hero.AttackSet), seed, withFood);
    }

    /// <summary>Monsters that never attack, so a test is not disturbed.</summary>
    private static DuelDef Calm(DuelDef duel) => duel with { Monsters = duel.Monsters.ToDictionary(entry => entry.Key, entry => entry.Value with { CooldownMinTicks = 100000, CooldownMaxTicks = 100000 }) };

    private static List<DuelEvent> Step(FoodRun run, DuelInput input = default, int ticks = 1)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < ticks; i++)
        {
            run.Step(input);
            events.AddRange(run.Sim.Events);
        }

        return events;
    }

    private static List<DuelEvent> StepUntil(FoodRun run, Func<bool> done, DuelInput input = default)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < 3000 && !done(); i++)
        {
            events.AddRange(Step(run, input));
        }

        Assert.True(done(), "never happened");
        return events;
    }

    /// <summary>Hits from outside, as if the sword had done it; the run answers on its next step.</summary>
    private static void Finish(FoodRun run, DuelMonster monster, bool broken)
    {
        if (broken)
        {
            Break(monster);
        }

        FinishNow(run, monster);
    }

    private static void Break(DuelMonster monster)
    {
        while (monster.State != DuelMonsterState.Broken)
        {
            monster.TakeSlash(0, 50, 1, "test");
        }
    }

    /// <summary>The event must be there when the run reads it, so the blow lands between two steps of the simulation.</summary>
    private static void FinishNow(FoodRun run, DuelMonster monster)
    {
        monster.TakeSlash(9999, 0, 1, "test");
        run.Answer(run.Sim.Events[^1]);
    }

    private static void FinishAll(FoodRun run, bool broken)
    {
        StepUntil(run, () => run.Sim.Monsters.All(monster => monster.State != DuelMonsterState.Appear));
        foreach (var monster in run.Sim.Monsters.Where(monster => monster.IsAlive).ToList())
        {
            Finish(run, monster, broken);
        }

        Step(run);
    }

    /// <summary>Into fight 1 with a sitting monster next to the hero.</summary>
    private static FoodRun WithSitter()
    {
        var run = Run();
        StepUntil(run, () => run.Sim.Monsters[0].State != DuelMonsterState.Appear);
        run.Sim.Monsters[0].X = run.Sim.Hero.X + 150;
        FinishAll(run, true);
        return run;
    }

    /// <summary>Beats every fight up to the wanted one without giving anything.</summary>
    private static void GoToFight(FoodRun run, int fight)
    {
        while (run.Sim.Wave + 1 < fight)
        {
            var wave = run.Sim.Wave;
            FinishAll(run, false);
            StepUntil(run, () => run.Sim.Wave > wave || run.Phase == FoodPhase.Pot);
            if (run.Phase == FoodPhase.Pot)
            {
                Cook(run, new DuelInput(SlashPressed: true));
                StepUntil(run, () => run.Sim.Wave > wave);
            }
        }

        StepUntil(run, () => run.Sim.Monsters.All(monster => monster.State != DuelMonsterState.Appear));
    }

    private static void Cook(FoodRun run, DuelInput press)
    {
        Step(run, Wait, Def.Pot.RestTicks + 1);
        Step(run, press);
        Assert.Equal(FoodPhase.Cooking, run.Phase);
        StepUntil(run, () => run.Phase == FoodPhase.Fight);
    }

    private static FoodRun WithFriend()
    {
        var run = WithSitter();
        Step(run, PressC);
        Assert.Single(run.Friends);
        StepUntil(run, () => run.Sim.Wave == 1 && run.Friends[0].IsReady && run.Sim.Monsters.All(monster => monster.State != DuelMonsterState.Appear));
        return run;
    }

    [Theory]
    [InlineData(true, DuelMonsterState.Sitting)]
    [InlineData(false, DuelMonsterState.Healed)]
    public void Only_a_monster_finished_while_broken_sits_down(bool broken, DuelMonsterState expected)
    {
        var run = Run();
        FinishAll(run, broken);
        Assert.Equal(expected, run.Sim.Monsters[0].State);
        Assert.Equal(broken ? 1 : 0, run.Sitters.Count);
        Assert.Equal(broken ? 0 : 1, run.Kitchen.Ingredients.Count);
    }

    [Fact]
    public void A_sitting_monster_waits_then_leaves_its_ingredient()
    {
        var run = WithSitter();
        Step(run, Wait, Def.SitTicks - 3);
        Assert.Single(run.Sitters);
        Step(run, Wait, 6);
        Assert.Empty(run.Sitters);
        Assert.Equal(["mushroom"], run.Kitchen.Ingredients);
        Assert.Equal(DuelMonsterState.Healed, run.Sim.Monsters[0].State);
    }

    [Fact]
    public void The_next_fight_waits_for_a_sitting_monster()
    {
        var run = WithSitter();
        Step(run, Wait, Def.SitTicks - 5);
        Assert.Equal(0, run.Sim.Wave);
        StepUntil(run, () => run.Sim.Wave == 1);
    }

    [Fact]
    public void While_another_monster_fights_the_hungry_one_does_not_lose_patience()
    {
        var run = Run();
        GoToFight(run, 2);
        Finish(run, run.Sim.Monsters[0], true);
        Step(run, Wait, Def.SitTicks * 2);
        Assert.Equal(0, Assert.Single(run.Sitters).Ticks);
    }

    [Fact]
    public void Giving_the_dish_heals_and_makes_a_friend()
    {
        var run = WithSitter();
        run.Sim.Hero.Health.Damage(50);
        var events = Step(run, PressC);
        Assert.Equal(50 + Def.Heal, run.Sim.Hero.Health.Current);
        Assert.Equal("mushroom", Assert.Single(run.Friends).Monster.Id);
        Assert.Null(run.Kitchen.Bag);
        Assert.Empty(run.Kitchen.Ingredients);
        Assert.Equal(DuelMonsterState.Fed, run.Sim.Monsters[0].State);
        Assert.Contains(events, item => item.Kind == DuelEventKind.Served);
        Assert.Equal(["mushroom"], run.Stats.Fed);
    }

    [Fact]
    public void C_does_not_give_from_far_away()
    {
        var run = WithSitter();
        run.Sim.Monsters[0].X = run.Sim.Hero.X + Def.ServeReach + 20;
        Step(run, PressC);
        Assert.Empty(run.Friends);
        Assert.NotNull(run.Kitchen.Bag);
    }

    [Fact]
    public void A_friend_stands_behind_the_hero()
    {
        var run = WithFriend();
        Step(run, Wait, 120);
        var ahead = run.Sim.Monsters.MinBy(monster => MathF.Abs(monster.X - run.Sim.Hero.X))!.X > run.Sim.Hero.X ? 1 : -1;
        Assert.True((run.Sim.Hero.X - run.Friends[0].X) * ahead > 60);
    }

    [Fact]
    public void Calling_needs_a_full_pip()
    {
        var run = WithFriend();
        run.Energy.Add(Def.Energy.PerPip - 1);
        Assert.Contains(Step(run, PressC), item => item.Kind == DuelEventKind.CallFailed);
        Assert.Equal(FriendState.Follow, run.Friends[0].State);
        run.Energy.Add(1);
        Step(run, PressC);
        Assert.Equal(FriendState.Windup, run.Friends[0].State);
        Assert.Equal(0, run.Energy.Points);
        Assert.Equal(1, run.Stats.Calls);
    }

    [Fact]
    public void A_called_friend_fills_posture_pushes_and_stops_the_monster_then_comes_back()
    {
        var run = WithFriend();
        run.Energy.Add(Def.Energy.PerPip);
        var target = run.Sim.Monsters.MinBy(monster => MathF.Abs(monster.X - run.Sim.Hero.X))!;
        var side = MathF.Sign(target.X - run.Friends[0].X);
        Step(run, PressC);
        StepUntil(run, () => target.State == DuelMonsterState.Recoil);
        var (x, help) = (target.X, Def.Monsters["mushroom"].Friend!);
        Assert.Equal(help.Posture, target.Posture.Value, 1);
        Assert.Equal(target.Health.Max - help.Damage, target.Health.Current);
        Step(run, Wait, 20);
        Assert.True((target.X - x) * side > 20);
        StepUntil(run, () => run.Friends[0].IsReady);
    }

    [Fact]
    public void A_friend_never_finishes_a_monster()
    {
        var run = WithFriend();
        run.Energy.Add(Def.Energy.PerPip);
        var target = run.Sim.Monsters.MinBy(monster => MathF.Abs(monster.X - run.Sim.Hero.X))!;
        target.TakeSlash(target.Health.Max - 3, 0, 1, "test");
        Step(run, PressC);
        StepUntil(run, () => target.State == DuelMonsterState.Recoil);
        Assert.Equal(1, target.Health.Current);
    }

    [Fact]
    public void Two_friends_answer_in_turn_and_a_third_sends_the_oldest_home()
    {
        var run = WithFriend();
        foreach (var wanted in new[] { 2, 2 })
        {
            run.Kitchen.Pack(Def.Dishes[0]);
            var monster = run.Sim.Monsters.First(item => item.IsAlive);
            monster.X = run.Sim.Hero.X + 150;
            Finish(run, monster, true);
            Step(run, PressC);
            Assert.Equal(wanted, run.Friends.Count);
        }

        Assert.Equal(["mushroom", "beetle"], run.Friends.Select(friend => friend.Monster.Id));
        StepUntil(run, () => run.Phase == FoodPhase.Pot);
        Cook(run, new DuelInput(SlashPressed: true));
        StepUntil(run, () => run.Sim.Wave == 2 && run.Sim.Monsters.All(monster => monster.State != DuelMonsterState.Appear));
        run.Energy.Add(1000);
        Assert.Equal(Def.Energy.MaxPips, run.Energy.Pips);
        var front = run.Friends[0];
        Step(run, PressC);
        Assert.Equal(FriendState.Windup, front.State);
        Assert.NotSame(front, run.Friends[0]);
        Step(run, PressC);
        Assert.Equal(FriendState.Windup, run.Friends[1].State);
        Assert.Equal(2, run.Stats.Calls);
    }

    [Fact]
    public void One_landed_swing_pays_once_and_a_clean_dodge_pays_more()
    {
        var run = Run();
        run.Sim.Monsters[0].X = run.Sim.Hero.X + 150;
        run.Step(new DuelInput(SlashPressed: true));
        StepUntil(run, () => run.Sim.Events.Any(item => item.Kind == DuelEventKind.SlashHit));
        Assert.Equal(Def.Energy.PerSwing, run.Energy.Points);
        run.Answer(new DuelEvent(DuelEventKind.CleanDodge, 0, 0, 0, run.Sim.Monsters[0].Id));
        Assert.Equal(Def.Energy.PerSwing + Def.Energy.PerDodge, run.Energy.Points);
    }

    [Fact]
    public void Holding_Down_eats_from_the_bag()
    {
        var run = Run();
        run.Sim.Hero.Health.Damage(50);
        Step(run, Eat, Def.EatTicks - 1);
        Assert.NotNull(run.Kitchen.Bag);
        Step(run); // let go too early
        Assert.Equal(0, run.EatShare);
        var events = Step(run, Eat, Def.EatTicks);
        Assert.Contains(events, item => item is { Kind: DuelEventKind.Ate, Name: "roast_mushrooms" });
        Assert.Null(run.Kitchen.Bag);
        Assert.Equal(50 + Def.Heal, run.Sim.Hero.Health.Current);
        Assert.Equal(Def.Lunch, Assert.Single(run.Eaten).Id);
    }

    [Theory]
    [InlineData("roast_mushrooms", DuelEventKind.CleanDodge, "")]
    [InlineData("hot_skewer", DuelEventKind.SlashHit, "z3")]
    [InlineData("spicy_stew", DuelEventKind.Broken, "")]
    public void An_eaten_dish_adds_a_hit_at_its_own_moment_only(string id, DuelEventKind moment, string name)
    {
        var dish = Def.Dishes.Single(item => item.Id == id);
        var run = Run(def: Def with { Lunch = id });
        var monster = run.Sim.Monsters[0];
        var full = monster.Health.Current;
        run.Answer(new DuelEvent(moment, 0, 0, 0, monster.Id, name));
        Step(run, Wait, 40);
        Assert.Equal(full, monster.Health.Current);

        Step(run, Eat, Def.EatTicks);
        StepUntil(run, () => monster.State != DuelMonsterState.Appear);
        foreach (var (kind, attack) in new[] { (DuelEventKind.CleanDodge, ""), (DuelEventKind.SlashHit, "z1"), (DuelEventKind.SlashHit, "z3"), (DuelEventKind.Broken, "") })
        {
            var before = monster.Health.Current;
            run.Answer(new DuelEvent(kind, 0, 0, 0, monster.Id, attack));
            var events = Step(run, Wait, 40);
            var hits = kind == moment && attack == name ? 1 : 0;
            Assert.Equal(hits, events.Count(item => item.Kind == DuelEventKind.SlashHit && item.Name == id));
            Assert.Equal(before - (hits * dish.Damage), monster.Health.Current);
        }
    }

    [Fact]
    public void After_eating_the_lunch_a_clean_dodge_fills_65_posture()
    {
        var dish = Def.Dishes.Single(item => item.Id == Def.Lunch);
        foreach (var id in Def.Monsters.Keys)
        {
            Assert.Equal(65, TestData.Game.Duel.Monsters[id].Posture.DodgeGain + dish.Posture);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_pot_always_has_a_choice_of_dishes(bool feed)
    {
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var run = Run(seed: seed);
            GoToFight(run, 2);
            if (feed)
            {
                run.Sim.Monsters[0].X = run.Sim.Hero.X + 150;
                Finish(run, run.Sim.Monsters[0], true);
                Step(run, PressC);
            }

            FinishAll(run, false);
            StepUntil(run, () => run.Phase == FoodPhase.Pot);
            Assert.True(run.Kitchen.Options.Count >= 2);
            Cook(run, new DuelInput(SlashPressed: true));
            StepUntil(run, () => run.Sim.Wave == 2);
            FinishAll(run, false);
            StepUntil(run, () => run.Phase == FoodPhase.Pot);
            Assert.True(run.Kitchen.Options.Count >= 2);
        }
    }

    [Fact]
    public void At_the_pot_the_arrows_choose_and_Z_eats()
    {
        var run = Run();
        GoToFight(run, 2);
        FinishAll(run, false);
        StepUntil(run, () => run.Phase == FoodPhase.Pot);
        var first = run.Choice!;
        var x = run.Sim.Hero.X;
        Step(run, new DuelInput(1), 10); // holding the key moves one card, and not the hero
        Assert.Equal(x, run.Sim.Hero.X);
        var second = run.Choice!;
        Assert.NotEqual(first, second);
        var count = run.Kitchen.Ingredients.Count;
        Cook(run, new DuelInput(SlashPressed: true));
        Assert.Contains(second, run.Eaten);
        Assert.Equal(count - 2, run.Kitchen.Ingredients.Count);
        Assert.Equal(Def.Lunch, run.Kitchen.Bag!.Id);
    }

    [Fact]
    public void Carrying_with_a_full_bag_eats_the_old_dish()
    {
        var run = Run();
        GoToFight(run, 2);
        FinishAll(run, false);
        StepUntil(run, () => run.Phase == FoodPhase.Pot);
        var dish = run.Choice!;
        Cook(run, new DuelInput(GuardPressed: true));
        Assert.Equal(dish, run.Kitchen.Bag);
        Assert.Equal(Def.Lunch, Assert.Single(run.Eaten).Id);
    }

    [Fact]
    public void A_Z_left_over_from_the_fight_does_not_choose_at_the_pot()
    {
        var run = Run();
        GoToFight(run, 2);
        FinishAll(run, false);
        StepUntil(run, () => run.Phase == FoodPhase.Pot);
        Step(run, new DuelInput(SlashPressed: true), Def.Pot.RestTicks - 2);
        Assert.Equal(FoodPhase.Pot, run.Phase);
    }

    [Fact]
    public void Health_is_carried_to_the_next_fight()
    {
        var run = Run();
        run.Sim.Hero.Health.Damage(37);
        GoToFight(run, 2);
        Assert.Equal(63, run.Sim.Hero.Health.Current);
        Assert.Equal([63], run.Stats.HealthAfterFight);
    }

    [Fact]
    public void Without_food_a_rest_heals_the_same_and_nobody_sits()
    {
        var run = Run(false);
        run.Sim.Hero.Health.Damage(90);
        FinishAll(run, true);
        Assert.Empty(run.Sitters);
        Assert.Equal(10 + Def.Heal, run.Sim.Hero.Health.Current);
        StepUntil(run, () => run.Sim.Wave == 1, Eat);
        Assert.Empty(run.Eaten);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_big_mushroom_is_always_fed_and_the_scene_can_be_skipped(bool skip)
    {
        var run = Run();
        GoToFight(run, 4);
        FinishAll(run, false);
        Assert.Equal(FoodPhase.Feeding, run.Phase);
        var ticks = 0;
        while (run.Phase == FoodPhase.Feeding)
        {
            Step(run, new DuelInput(JumpHeld: skip && ticks > 0));
            ticks++;
        }

        Assert.InRange(ticks / 60f, skip ? 0 : 10, skip ? 1 : 15);
        StepUntil(run, () => run.IsOver);
        Assert.Equal(DuelState.Won, run.Sim.State);
        Assert.Equal(4, run.Stats.HealthAfterFight.Count);
        Assert.Equal(["big_mushroom"], run.Stats.Fed);
    }

    [Fact]
    public void Death_while_eating_ends_the_meal()
    {
        var run = Run();
        Step(run, Eat, Def.EatTicks / 2);
        Assert.True(run.EatShare > 0);
        run.Sim.Hero.Health.Damage(9999);
        Step(run, Eat, 5);
        Assert.Equal(DuelState.Lost, run.Sim.State);
        Assert.Equal(0, run.EatShare);
    }

    [Fact]
    public void The_pot_waits_until_a_started_meal_is_over()
    {
        var run = Run();
        GoToFight(run, 2);
        FinishAll(run, false);
        Step(run, Wait, Def.Pot.CalmTicks - 10);
        StepUntil(run, () => run.Phase == FoodPhase.Pot, Eat);
        Assert.Equal(0, run.EatShare);
        Assert.Equal(Def.Lunch, Assert.Single(run.Eaten).Id);
    }

    [Fact]
    public void An_arrow_still_held_when_the_pot_appears_does_not_choose()
    {
        var run = Run();
        GoToFight(run, 2);
        FinishAll(run, false);
        var events = StepUntil(run, () => run.Phase == FoodPhase.Pot, new DuelInput(1));
        events.AddRange(Step(run, new DuelInput(1), 20));
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.Pointed);
        Assert.Contains(Step(run, new DuelInput(-1)), item => item.Kind == DuelEventKind.Pointed);
    }

    [Fact]
    public void Up_still_held_from_the_last_jump_does_not_skip_the_scene()
    {
        var run = Run();
        GoToFight(run, 4);
        Finish(run, run.Sim.Monsters[0], false);
        Step(run, new DuelInput(JumpHeld: true), Def.Feeding.SkipTicks * 2);
        Assert.Equal(FoodPhase.Feeding, run.Phase);
        Step(run);
        Step(run, new DuelInput(JumpHeld: true), Def.Feeding.SkipTicks + 1);
        Assert.Equal(FoodPhase.Fight, run.Phase);
        Assert.Equal(FeedingStep.Supper, run.Scene!.Step); // whoever skips still sees it healed
    }

    [Fact]
    public void A_friend_does_not_finish_a_broken_monster_either()
    {
        var run = WithFriend();
        run.Energy.Add(Def.Energy.PerPip);
        var target = run.Sim.Monsters.MinBy(monster => MathF.Abs(monster.X - run.Sim.Hero.X))!;
        Break(target);
        target.TakeSlash((int)((target.Health.Current - 12) / target.Def.Posture.BreakDamageScale), 0, 1, "test");
        var health = target.Health.Current;
        Assert.InRange(health, 11, 13);
        Step(run, PressC);
        StepUntil(run, () => target.Health.Current < health);
        Assert.True(target.IsAlive);
    }

    [Fact]
    public void A_second_C_while_the_new_friend_eats_does_not_complain()
    {
        var run = Run();
        GoToFight(run, 2);
        run.Sim.Monsters[0].X = run.Sim.Hero.X + 150;
        Finish(run, run.Sim.Monsters[0], true);
        Step(run, PressC);
        Assert.Single(run.Friends);
        Assert.DoesNotContain(Step(run, PressC), item => item.Kind == DuelEventKind.CallFailed);
    }

    [Fact]
    public void The_first_swing_of_every_fight_pays()
    {
        var run = Run();
        for (var fight = 1; fight <= 2; fight++)
        {
            GoToFight(run, fight);
            var before = run.Energy.Points;
            run.Sim.Monsters[0].X = run.Sim.Hero.X + 150;
            Step(run, new DuelInput(SlashPressed: true));
            StepUntil(run, () => run.Sim.Events.Any(item => item.Kind == DuelEventKind.SlashHit));
            Assert.Equal(before + Def.Energy.PerSwing, run.Energy.Points);
        }
    }

    /// <summary>Whatever nonsense is pressed, a player who then plays on reaches the end.</summary>
    [Fact]
    public void Random_buttons_never_leave_the_run_stuck()
    {
        var game = TestData.Game;
        Parallel.For(1, 200, seed =>
        {
            var run = new FoodRun(Def, game.Duel, game.AttackSet(game.Duel.Hero.AttackSet), (ulong)seed, seed % 5 != 0);
            var random = new SeededRandom((ulong)seed);
            var bot = new FoodBot(DuelBot.Create("through", (ulong)seed, 8), FoodPlan.All[seed % FoodPlan.All.Count]);
            var held = default(DuelInput);
            for (var i = 0; i < 60 * 60 * 5 && !run.IsOver; i++)
            {
                if (random.NextInt(0, 6) == 0)
                {
                    bool Press(int chance) => random.NextInt(0, chance) == 0;
                    held = new DuelInput(random.NextInt(-1, 2), Press(8), Press(4), Press(6), Press(3), Press(5), Press(5), Press(3), Press(4));
                }

                // some seconds of nonsense, some seconds of playing
                run.Step(i / 200 % 3 == 0 ? held : bot.Decide(run));
                Assert.InRange(run.Friends.Count, 0, Def.Friends.Max);
                Assert.InRange(run.Sim.Hero.Health.Current, 0, run.Sim.Hero.Health.Max);
            }

            Assert.True(run.IsOver, $"seed {seed} fight {run.Sim.Wave + 1} {run.Phase}");
        });
    }
}
