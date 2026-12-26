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

    [Theory]
    [InlineData("roast_mushrooms")]
    [InlineData("blueberry_jelly")]
    public void A_dash_through_an_attack_cuts(string dish)
    {
        var (boons, sim) = Fight("mushroom", distance: 220, move: "headbutt");
        boons.Take(dish, sim);
        var events = DodgeIt(boons, sim);
        events.AddRange(Step(boons, sim, ticks: 30));
        Assert.Contains(events, item => item.Kind == DuelEventKind.CleanDodge);
        Assert.Single(events, item => item.Kind == DuelEventKind.SlashHit && item.Name == dish);
        Assert.Single(events, item => item.Kind == DuelEventKind.BoonWorked && item.Name == dish);
    }

    /// <summary>She is behind the bark when the cut lands, or the dish would be worth nothing against a treant.</summary>
    [Theory]
    [InlineData("roast_mushrooms")]
    [InlineData("blueberry_jelly")]
    public void The_cut_of_a_dash_finds_the_back_of_a_treant(string dish)
    {
        var (boons, sim) = Fight("treant", distance: 220, move: "slam");
        boons.Take(dish, sim);
        var events = DodgeIt(boons, sim);
        events.AddRange(Step(boons, sim, ticks: 30));
        Assert.Equal(Def.Dishes.Single(item => item.Id == dish).Damage, events.Single(item => item.Kind == DuelEventKind.SlashHit && item.Name == dish).Amount);
    }

    [Fact]
    public void Berry_jam_cuts_on_every_dash_through_a_body_but_not_beside_it()
    {
        var (boons, sim) = Fight("mushroom", distance: 150);
        boons.Take("blueberry_jelly", sim);
        Step(boons, sim, ticks: 5);
        var there = Step(boons, sim, new DuelInput(1, DashPressed: true)).Concat(Step(boons, sim, new DuelInput(1), 40));
        Assert.Single(there, item => item.Name == "blueberry_jelly" && item.Kind == DuelEventKind.SlashHit);
        var away = Step(boons, sim, new DuelInput(1, DashPressed: true)).Concat(Step(boons, sim, new DuelInput(1), 40));
        Assert.DoesNotContain(away, item => item.Name == "blueberry_jelly");
    }

    [Fact]
    public void Herb_soup_makes_monsters_half_as_fast_after_a_clean_dodge()
    {
        var (boons, sim) = Fight("mushroom", distance: 220, move: "headbutt");
        boons.Take("herb_soup", sim);
        DodgeIt(boons, sim);
        Assert.True(sim.IsSlow);
        while (sim.Monsters[0].State != DuelMonsterState.Recover)
        {
            Step(boons, sim);
        }

        Assert.True(sim.IsSlow);
        Step(boons, sim, ticks: 10);
        Assert.Equal(5, sim.Monsters[0].StateTicks);
        Step(boons, sim, ticks: 100);
        Assert.False(sim.IsSlow);
    }

    /// <summary>What a monster has sent out is slow too: a seed at full speed next to a slow monster would be a trap.</summary>
    [Theory]
    [InlineData("seedling", "spit")]
    [InlineData("big_mushroom", "stomp")]
    [InlineData("big_mushroom", "spore_rain")]
    public void Herb_soup_slows_seeds_waves_and_rain(string monster, string move)
    {
        Assert.InRange(TicksInTheAir(monster, move, slow: true), TicksInTheAir(monster, move, slow: false) * 1.8f, TicksInTheAir(monster, move, slow: false) * 2.1f);
    }

    private static int TicksInTheAir(string monster, string move, bool slow)
    {
        var (_, sim) = Fight(monster, distance: 500, move: move);
        var ticks = 0;
        for (var i = 0; i < 3000; i++)
        {
            var there = sim.Shots.Count > 0 || sim.FloorWaves.Count > 0 || sim.Monsters[0].IsRaining;
            if (there && slow && !sim.IsSlow)
            {
                sim.SlowMonsters(1000);
            }

            if (!there && ticks > 0)
            {
                break;
            }

            sim.Step(default);
            ticks += there && sim.Hitstop == 0 ? 1 : 0;
        }

        return ticks;
    }

    [Fact]
    public void Hot_peppers_make_the_third_slash_hit_twice()
    {
        var events = ThreeSlashes("hot_peppers", 120);
        Assert.Equal(["z1", "z2", "z3", "hot_peppers"], events.Where(item => item.Kind == DuelEventKind.SlashHit).Select(item => item.Name));
    }

    [Fact]
    public void Cream_puff_sends_the_third_slash_to_a_monster_far_away()
    {
        var events = ThreeSlashes("cheese_bread", 800);
        Assert.Equal(["cheese_bread"], events.Where(item => item.Kind == DuelEventKind.SlashHit).Select(item => item.Name));
    }

    [Fact]
    public void Spicy_stew_bursts_over_everybody_near_a_broken_monster()
    {
        var (boons, sim) = Pair(250);
        boons.Take("spicy_stew", sim);
        var events = Break(boons, sim);
        Assert.Equal(2, events.Count(item => item.Kind == DuelEventKind.SlashHit && item.Name == "spicy_stew"));

        (boons, sim) = Pair(900);
        boons.Take("spicy_stew", sim);
        events = Break(boons, sim);
        Assert.Equal(1, events.Count(item => item.Kind == DuelEventKind.SlashHit && item.Name == "spicy_stew"));
    }

    [Fact]
    public void Honey_rice_heals_when_a_monster_breaks()
    {
        var (boons, sim) = Fight("mushroom");
        boons.Take("honey_cake", sim);
        sim.Hero.Health.Damage(50);
        Break(boons, sim);
        Assert.Equal(50 + Def.Dishes.First(dish => dish.Id == "honey_cake").Heal, sim.Hero.Health.Current);
    }

    [Fact]
    public void Crusty_pie_hits_back_when_she_is_hurt()
    {
        var (boons, sim) = Fight("mushroom", distance: 200, move: "headbutt");
        boons.Take("berry_tart", sim);
        var events = Step(boons, sim, ticks: 90);
        Assert.Contains(events, item => item.Kind == DuelEventKind.HeroHurt);
        Assert.Contains(events, item => item.Kind == DuelEventKind.SlashHit && item.Name == "berry_tart");
    }

    [Fact]
    public void Nothing_extra_happens_without_a_dish()
    {
        var (boons, sim) = Fight("mushroom", distance: 220, move: "headbutt");
        var events = DodgeIt(boons, sim);
        events.AddRange(Step(boons, sim, ticks: 60));
        Assert.DoesNotContain(events, item => item.Kind is DuelEventKind.BoonWorked or DuelEventKind.SlashHit);
        Assert.False(sim.IsSlow);
    }

    [Fact]
    public void Techniques_stay_with_her_in_the_next_fight()
    {
        var (boons, sim) = Fight("mushroom");
        boons.Take(SwordTechniques.AirCut, sim);
        sim.StartWave(0);
        Step(boons, sim);
        Assert.Contains(SwordTechniques.AirCut, sim.Hero.Techniques);
    }

    [Theory]
    [InlineData("mushroom", "headbutt")]
    [InlineData("beetle", "charge")]
    public void The_friend_joins_in_by_itself_after_a_clean_dodge_and_stops_a_small_monster(string friend, string move)
    {
        Assert.Equal(move, Def.Friends[friend].Move);
        var (boons, sim) = Fight("mushroom", distance: 220, move: "headbutt");
        boons.SetFriend(friend);
        Step(boons, sim);
        Assert.True(boons.Friend!.IsReady);
        var events = DodgeIt(boons, sim);
        Assert.Contains(events, item => item.Kind == DuelEventKind.FriendRush && item.Name == friend);
        var posture = sim.Monsters[0].Posture.Value;
        for (var i = 0; i < 90 && !events.Any(IsFriendHit); i++)
        {
            events.AddRange(Step(boons, sim));
        }

        Assert.Contains(events, IsFriendHit);
        Assert.Equal(DuelMonsterState.Recoil, sim.Monsters[0].State);
        Assert.True(sim.Monsters[0].Posture.Value > posture);
    }

    [Fact]
    public void The_friend_never_cuts_an_opening_short()
    {
        var (_, sim) = Fight("beetle");
        Step(new RunBoons(Def, 1), sim, ticks: 3);
        var beetle = sim.Monsters[0];
        beetle.Topple(75);
        beetle.TakeFriendHit(10, 20, 1, 130, true, RunBoons.FriendHit);
        Assert.Equal(DuelMonsterState.Toppled, beetle.State);
        Assert.Equal(75, beetle.TicksLeft);
    }

    [Fact]
    public void The_friend_pushes_a_boss_toward_breaking_but_never_stops_it()
    {
        var (boons, sim) = Fight("big_mushroom", distance: 180, move: "headbutt");
        boons.SetFriend("beetle");
        Step(boons, sim);
        var events = DodgeIt(boons, sim);
        for (var i = 0; i < 90 && !events.Any(IsFriendHit); i++)
        {
            events.AddRange(Step(boons, sim));
        }

        Assert.Contains(events, IsFriendHit);
        Assert.NotEqual(DuelMonsterState.Recoil, sim.Monsters[0].State);
        Assert.True(sim.Monsters[0].Posture.Value > sim.Monsters[0].Def.Posture.DodgeGain);
    }

    [Fact]
    public void The_friend_rests_before_it_joins_in_again()
    {
        var (boons, sim) = Fight("mushroom", distance: 220, move: "headbutt");
        boons.SetFriend("mushroom");
        Step(boons, sim);
        DodgeIt(boons, sim);
        Assert.False(boons.Friend!.IsReady);
        Assert.Equal(1, boons.Friend.Tiredness);
        var events = Step(boons, sim, ticks: Def.FriendRules.RestTicks);
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.FriendReady); // the way there and back does not count as rest
        events = Step(boons, sim, ticks: 200);
        Assert.Contains(events, item => item.Kind == DuelEventKind.FriendReady);
    }

    [Fact]
    public void A_friend_never_beats_a_monster()
    {
        var (boons, sim) = Fight("mushroom", distance: 220, move: "headbutt");
        sim.Monsters[0].Health.Damage(sim.Monsters[0].Health.Max - 3);
        boons.SetFriend("beetle");
        Step(boons, sim);
        DodgeIt(boons, sim);
        Step(boons, sim, ticks: 120);
        Assert.True(sim.Monsters[0].IsAlive);
    }

    private static bool IsFriendHit(DuelEvent item) => item.Kind == DuelEventKind.SlashHit && item.Name == RunBoons.FriendHit;

    /// <summary>Waits for the yellow flash and dashes through.</summary>
    private static List<DuelEvent> DodgeIt(RunBoons boons, DuelSim sim)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < 200 && !events.Any(item => item.Kind == DuelEventKind.CleanDodge); i++)
        {
            var now = sim.Monsters[0].InCue && events.All(item => item.Kind != DuelEventKind.Dash);
            events.AddRange(Step(boons, sim, new DuelInput(now ? 1 : 0, DashPressed: now)));
        }

        Assert.Contains(events, item => item.Kind == DuelEventKind.CleanDodge);
        return events;
    }

    private static List<DuelEvent> ThreeSlashes(string dish, float distance)
    {
        var (boons, sim) = Fight("mushroom", distance: distance);
        boons.Take(dish, sim);
        Step(boons, sim, ticks: 3);
        var events = new List<DuelEvent>();
        for (var i = 0; i < 80; i++)
        {
            events.AddRange(Step(boons, sim, new DuelInput(SlashPressed: i % 6 == 0 && events.All(item => item.Name != "z3"))));
        }

        return [.. events, .. Step(boons, sim, ticks: 60)];
    }

    private static List<DuelEvent> Break(RunBoons boons, DuelSim sim)
    {
        Step(boons, sim, ticks: 3);
        sim.Monsters[0].TakeSlash(1, sim.Monsters[0].Def.Posture.Max, 1, "test");
        var events = sim.Events.ToList();
        boons.Step(sim);
        events.AddRange(Step(boons, sim, ticks: 40));
        return events;
    }

    /// <summary>Two mushrooms so far apart; nobody attacks.</summary>
    private static (RunBoons Boons, DuelSim Sim) Pair(float apart)
    {
        var game = TestData.Game;
        var calm = game.Duel.Monsters["mushroom"] with { MaxHp = 100000, AppearTicks = 1, WalkSpeed = 0, Moves = [] };
        var arena = game.Duel.Arena with { Waves = [new DuelWaveDef("test", [new DuelSpawnDef("mushroom", 1200), new DuelSpawnDef("mushroom", 1200 + apart)])] };
        var sim = new DuelSim(game.Duel with { Arena = arena, Monsters = new Dictionary<string, DuelMonsterDef> { ["mushroom"] = calm } }, game.AttackSet(game.Duel.Hero.AttackSet), 1);
        return (new RunBoons(Def, 1), sim);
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
