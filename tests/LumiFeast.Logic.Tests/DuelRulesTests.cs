using LumiFeast.Logic.Combat;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using Xunit;

namespace LumiFeast.Logic.Tests;

/// <summary>Each rule of "dodge, parry, unleash" on its own.</summary>
public sealed class DuelRulesTests
{
    private static readonly DuelInput Wait = default;
    private static readonly DuelInput Slash = new(SlashPressed: true);
    private static readonly DuelInput GuardTap = new(GuardPressed: true);
    private static readonly DuelInput Dash = new(DashPressed: true);

    private static AttackSetDef Attacks => TestData.Game.AttackSet(TestData.Game.Duel.Hero.AttackSet);

    private static DuelHeroDef HeroDef => TestData.Game.Duel.Hero;

    /// <summary>One monster right in front of the hero. With no moves it never attacks.</summary>
    private static DuelSim Sim(string monster = "mushroom", float distance = 130, string? onlyMove = null, int maxHp = 0, ulong seed = 1)
    {
        var duel = TestData.Game.Duel;
        var def = duel.Monsters[monster];
        def = def with
        {
            MaxHp = maxHp > 0 ? maxHp : def.MaxHp,
            AppearTicks = 1,
            CooldownMinTicks = 0,
            CooldownMaxTicks = 0,
            WalkSpeed = 0,
            Moves = [.. def.Moves.Where(move => move.Id == onlyMove)],
        };
        var arena = duel.Arena with { GuardAtStart = true, Waves = [new DuelWaveDef("test", [new DuelSpawnDef(monster, duel.Arena.HeroX + distance)])] };
        return new DuelSim(new DuelDef(arena, duel.Hero, new Dictionary<string, DuelMonsterDef> { [monster] = def }), Attacks, seed);
    }

    private static List<DuelEvent> Run(DuelSim sim, int ticks, DuelInput input = default)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < ticks; i++)
        {
            sim.Step(input);
            events.AddRange(sim.Events);
        }

        return events;
    }

    private static List<DuelEvent> RunUntil(DuelSim sim, Func<DuelSim, bool> done, int limit = 600)
    {
        var events = new List<DuelEvent>();
        for (var i = 0; i < limit && !done(sim); i++)
        {
            sim.Step(Wait);
            events.AddRange(sim.Events);
        }

        Assert.True(done(sim), "never happened");
        return events;
    }

    private static void Break(DuelSim sim)
    {
        while (sim.Monsters[0].State != DuelMonsterState.Broken)
        {
            sim.Monsters[0].TakeSlash(1, 50, 1, "test");
        }
    }

    [Theory]
    [InlineData("z1")]
    [InlineData("z2")]
    [InlineData("z3")]
    [InlineData("x_pass")]
    public void Damage_starts_and_ends_with_the_pictures_where_the_sword_touches(string id)
    {
        var attack = Attacks.Attacks.Single(item => item.Id == id);
        var clip = HeroDef.View.Clips.Single(item => item.Id == id);
        var contact = clip.Frames.Skip(clip.ContactFrame).Take(clip.ContactFrames).ToList();
        for (var tick = 0; tick < attack.TotalTicks; tick++)
        {
            var live = tick >= attack.StartupTicks && tick < attack.StartupTicks + attack.ActiveTicks;
            var part = clip.Ticks.Select((_, i) => clip.Ticks.Take(i + 1).Sum()).TakeWhile(end => end <= tick).Count();
            Assert.Equal(live, part >= clip.ContactFrame && part < clip.ContactFrame + clip.ContactFrames);
            Assert.Equal(clip.Frames[part], clip.FrameAt(tick));
            Assert.True(!live || contact.Contains(clip.FrameAt(tick)));
        }
    }

    [Fact]
    public void A_slash_hits_on_its_first_live_tick()
    {
        var sim = Sim();
        sim.Step(Slash);
        RunUntil(sim, item => item.Events.Any(found => found.Kind == DuelEventKind.SlashHit));
        Assert.Equal(Attacks.Attacks.Single(item => item.Id == "z1").StartupTicks, sim.Hero.AttackTick);
    }

    [Fact]
    public void A_monster_being_slashed_still_attacks()
    {
        var sim = Sim(onlyMove: "headbutt", maxHp: 100000);
        var events = new List<DuelEvent>();
        var hitDuringWindup = false;
        for (var i = 0; i < 200 && !events.Any(item => item.Kind == DuelEventKind.HeroHurt); i++)
        {
            sim.Step(sim.Tick % 6 == 0 ? Slash : Wait);
            hitDuringWindup |= sim.Monsters[0].State == DuelMonsterState.Windup && sim.Events.Any(item => item.Kind == DuelEventKind.SlashHit);
            events.AddRange(sim.Events);
        }

        Assert.True(hitDuringWindup);
        Assert.Contains(events, item => item.Kind == DuelEventKind.HeroHurt);
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.Broken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_button_pressed_during_the_freeze_is_not_lost(bool dash)
    {
        var sim = Sim();
        sim.Step(Slash);
        RunUntil(sim, item => item.Hitstop > 0);
        sim.Step(dash ? Dash : GuardTap);
        Assert.True(sim.Hitstop > 0, "pressed inside the freeze");
        var wanted = dash ? DuelEventKind.Dash : DuelEventKind.GuardUp;
        Assert.Contains(Run(sim, 12), item => item.Kind == wanted);
    }

    [Fact]
    public void Dash_and_guard_cancel_a_slash_but_not_while_the_blade_is_live()
    {
        foreach (var (button, wanted) in new[] { (Dash, DuelEventKind.Dash), (GuardTap, DuelEventKind.GuardUp) })
        {
            var early = Sim(distance: 1500);
            Run(early, 1, Slash);
            Run(early, 2);
            Assert.Equal(AttackPhase.Startup, early.Hero.Phase);
            early.Step(button);
            Assert.Contains(early.Events, item => item.Kind == wanted);

            var live = Sim(distance: 1500);
            Run(live, 1, Slash);
            RunUntil(live, sim => sim.Hero.Phase == AttackPhase.Active);
            live.Step(button);
            Assert.DoesNotContain(live.Events, item => item.Kind == wanted);
            Assert.Equal(AttackPhase.Active, live.Hero.Phase);
            Assert.Contains(Run(live, 6), item => item.Kind == wanted);
        }
    }

    [Fact]
    public void The_parry_window_counts_from_the_guard_and_a_miss_closes_the_next_one()
    {
        var guard = new ParryGuard(HeroDef.Guard);
        guard.Raise();
        for (var i = 1; i < HeroDef.Guard.PerfectTicks; i++)
        {
            guard.Step(false);
            Assert.True(guard.ParryOpen);
        }

        guard.Step(false);
        Assert.False(guard.ParryOpen);
        Assert.False(guard.IsUp);
        guard.Raise();
        Assert.False(guard.ParryOpen);
        Assert.Equal(GuardResult.Blocked, guard.Resolve(false, -1, 1));
        for (var i = 0; i < HeroDef.Guard.MissTicks; i++)
        {
            guard.Step(false);
        }

        guard.Raise();
        Assert.True(guard.ParryOpen);
    }

    [Fact]
    public void A_guard_faces_one_way_and_never_stops_a_red_attack()
    {
        var guard = new ParryGuard(HeroDef.Guard);
        guard.Raise();
        Assert.Equal(GuardResult.None, guard.Resolve(true, -1, 1));
        Assert.Equal(GuardResult.None, guard.Resolve(false, 1, 1));
        Assert.Equal(GuardResult.Perfect, guard.Resolve(false, -1, 1));
    }

    [Fact]
    public void From_the_flash_on_a_monster_keeps_its_side_so_its_back_is_safe()
    {
        var sim = Sim(onlyMove: "headbutt");
        RunUntil(sim, state => state.Monsters[0].InCue);
        var facing = sim.Monsters[0].Facing;
        sim.Step(new DuelInput(1, DashPressed: true));
        var events = Run(sim, 60);
        Assert.True(sim.Hero.X > sim.Monsters[0].X);
        Assert.Equal(-1, facing);
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.HeroHurt);
    }

    [Theory]
    [InlineData("big_mushroom", "big_breath", 20, GuardMistakes.Red)]
    [InlineData("mushroom", "headbutt", 20, GuardMistakes.Early)]
    [InlineData("mushroom", "headbutt", -4, GuardMistakes.Late)]
    public void A_failed_guard_says_why(string monster, string move, int pressBefore, string why)
    {
        var hit = 0;
        var watch = Sim(monster, onlyMove: move);
        while (watch.Events.All(item => item.Kind != DuelEventKind.HeroHurt))
        {
            watch.Step(Wait);
            hit++;
        }

        var sim = Sim(monster, onlyMove: move);
        var events = Run(sim, hit - pressBefore - 1);
        sim.Step(GuardTap);
        events.AddRange(sim.Events);
        events.AddRange(Run(sim, 40));
        Assert.Equal(why, events.First(item => item.Kind == DuelEventKind.GuardFailed).Name);
    }

    [Fact]
    public void Two_parries_break_a_normal_mushroom_without_losing_health()
    {
        var sim = Sim(onlyMove: "headbutt");
        for (var parry = 1; parry <= 2; parry++)
        {
            RunUntil(sim, item => item.Monsters[0] is { State: DuelMonsterState.Windup, TicksLeft: <= 3 });
            sim.Step(GuardTap);
            var count = parry;
            RunUntil(sim, item => item.Monsters[0].State == (count == 2 ? DuelMonsterState.Broken : DuelMonsterState.Recoil), 20);
        }

        Assert.Equal(HeroDef.MaxHp, sim.Hero.Health.Current);
    }

    [Fact]
    public void A_second_nervous_tap_does_not_spoil_the_parry()
    {
        var sim = Sim(onlyMove: "headbutt");
        RunUntil(sim, item => item.Monsters[0] is { State: DuelMonsterState.Windup, TicksLeft: <= 6 });
        sim.Step(GuardTap);
        Run(sim, 2);
        sim.Step(GuardTap);
        Assert.Contains(Run(sim, 12), item => item.Kind == DuelEventKind.Parried);
    }

    [Fact]
    public void Going_through_a_landing_attack_fills_posture_and_gives_the_dash_back()
    {
        var sim = Sim(onlyMove: "headbutt");
        RunUntil(sim, item => item.Monsters[0] is { State: DuelMonsterState.Windup, TicksLeft: <= 4 });
        sim.Step(new DuelInput(1, DashPressed: true));
        var events = RunUntil(sim, item => item.Events.Any(found => found.Kind == DuelEventKind.CleanDodge), 20);
        Assert.Equal(sim.Monsters[0].Def.Posture.DodgeGain, sim.Monsters[0].Posture.Value);
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.HeroHurt);
        RunUntil(sim, item => !item.Hero.IsDashing, 40);
        sim.Step(Dash);
        Assert.True(sim.Hero.IsDashing);
        Assert.Equal(HeroDef.MaxHp, sim.Hero.Health.Current);
    }

    [Fact]
    public void Running_away_brings_the_next_attack_at_once_but_only_one()
    {
        var sim = Sim(distance: 200, onlyMove: "headbutt");
        var recoveries = new List<int>();
        for (var i = 0; i < 400 && recoveries.Count < 3; i++)
        {
            // stay out of reach in front of the monster
            var gap = sim.Monsters[0].X - sim.Hero.X;
            sim.Step(sim.Monsters[0].InCue && gap < 320 ? new DuelInput(-1, DashPressed: true)
                : new DuelInput(!sim.Monsters[0].InCue && gap > 250 ? 1 : 0));
            if (sim.Monsters[0] is { State: DuelMonsterState.Recover, StateTicks: 0 })
            {
                recoveries.Add(sim.Monsters[0].TicksLeft);
            }
        }

        var move = sim.Monsters[0].Def.Moves.Single();
        Assert.Equal(sim.Monsters[0].Def.Posture.FollowUpRecoveryTicks, recoveries[0]);
        Assert.Equal(move.RecoveryTicks, recoveries[1]);
    }

    [Fact]
    public void Nobody_can_dash_through_the_red_cloud()
    {
        var sim = Sim("big_mushroom", 160, "big_breath");
        RunUntil(sim, item => item.Monsters[0] is { State: DuelMonsterState.Windup, TicksLeft: <= 2 });
        sim.Step(new DuelInput(1, DashPressed: true));
        var events = Run(sim, 40);
        Assert.Contains(events, item => item.Kind == DuelEventKind.HeroHurt);
        Assert.DoesNotContain(events, item => item.Kind == DuelEventKind.CleanDodge);
    }

    [Fact]
    public void Holding_X_like_an_umbrella_needs_no_timing_and_earns_nothing_from_yellow()
    {
        foreach (var early in new[] { 0, 5, 11, 20, 30 })
        {
            var sim = DuelTestSims.OneMove("mushroom", 200, "headbutt");
            RunUntil(sim, item => item.Monsters[0].IsAttacking);
            var events = new List<DuelEvent>();
            for (var tick = 0; tick < 90 && events.All(item => item.Kind != DuelEventKind.Blocked); tick++)
            {
                sim.Step(new DuelInput(GuardHeld: tick >= early));
                events.AddRange(sim.Events);
            }

            Assert.True(events.Single(item => item.Kind == DuelEventKind.Blocked).Amount <= 4);
            Assert.DoesNotContain(events, item => item.Kind is DuelEventKind.HeroHurt or DuelEventKind.Parried);
            Assert.Equal(0, sim.Monsters[0].Posture.Value);
        }
    }

    [Fact]
    public void The_umbrella_comes_down_when_X_is_let_go_and_a_slash_cuts_it_short()
    {
        var sim = Sim(distance: 1500);
        sim.GuardAllowed = false;
        sim.StartWave(0);
        sim.Step(GuardTap);
        Assert.True(sim.Hero.Guard.IsUmbrella);
        Run(sim, HeroDef.Guard.ShortestTicks + 1, default);
        Assert.False(sim.Hero.Guard.IsUp);
        sim.Step(new DuelInput(GuardPressed: true, GuardHeld: true));
        sim.Step(Slash with { GuardHeld = true });
        Assert.False(sim.Hero.Guard.IsUp);
        Assert.NotNull(sim.Hero.Attack);
    }

    [Fact]
    public void A_jump_pressed_while_the_blade_is_live_comes_right_after()
    {
        var sim = Sim(distance: 1500);
        sim.Step(Slash);
        RunUntil(sim, item => item.Hero.Phase == AttackPhase.Active);
        sim.Step(new DuelInput(JumpPressed: true, JumpHeld: true));
        Assert.Contains(Run(sim, 8), item => item.Kind == DuelEventKind.Jump);
    }

    [Fact]
    public void A_slash_pressed_early_in_the_air_is_forgotten()
    {
        var sim = Sim(distance: 1500);
        sim.Step(new DuelInput(JumpPressed: true, JumpHeld: true));
        Run(sim, 3);
        sim.Step(Slash);
        Assert.DoesNotContain(Run(sim, 90), item => item.Kind == DuelEventKind.Swing);
    }

    [Fact]
    public void A_dash_goes_through_a_charge_and_the_body()
    {
        var sim = Sim("beetle", 500, "charge");
        RunUntil(sim, item => item.Monsters[0].State == DuelMonsterState.Attack && item.Monsters[0].X - item.Hero.X < 230);
        var side = sim.Monsters[0].X > sim.Hero.X;
        sim.Step(new DuelInput(1, DashPressed: true));
        Run(sim, 40, new DuelInput(1));
        Assert.Equal(HeroDef.MaxHp, sim.Hero.Health.Current);
        Assert.NotEqual(side, sim.Monsters[0].X > sim.Hero.X);
    }

    [Fact]
    public void The_dash_cannot_be_chained_into_endless_safety()
    {
        var sim = Sim(distance: 1500);
        var open = 0;
        for (var i = 0; i < 300; i++)
        {
            sim.Step(Dash);
            open += sim.Hero.IsSafe ? 0 : 1;
        }

        Assert.True(open > 150, $"only {open} of 300 ticks can be hit");
    }

    [Fact]
    public void After_going_through_a_monster_the_hero_faces_it_until_the_key_is_pressed_again()
    {
        var sim = Sim();
        var right = new DuelInput(1);
        sim.Step(right with { DashPressed = true });
        Run(sim, 20, right);
        Assert.True(sim.Hero.X > sim.Monsters[0].X);
        Assert.Equal(-1, sim.Hero.Facing);
        Run(sim, 3, right with { SlashPressed = true });
        Assert.Equal(-1, sim.Hero.Facing); // the old bug: this slash turned away
        Run(sim, 60);
        Run(sim, 2, right);
        Assert.Equal(1, sim.Hero.Facing);
    }

    [Fact]
    public void X_after_two_slashes_goes_through_only_a_broken_monster()
    {
        foreach (var broken in new[] { true, false })
        {
            var sim = Sim(maxHp: 100000);
            Run(sim, 2);
            if (broken)
            {
                Break(sim);
            }

            sim.Step(Slash);
            RunUntil(sim, item => item.Hero.Phase == AttackPhase.Recovery);
            sim.Step(Slash);
            RunUntil(sim, item => item.Hero.Attack?.Id == "z2");
            sim.Step(GuardTap); // pressed early, before the second slash lands
            var events = sim.Events.ToList();
            events.AddRange(Run(sim, 40));
            Assert.Equal(broken, events.Any(item => item is { Kind: DuelEventKind.Swing, Name: "x_pass" }));
            Assert.Equal(!broken, events.Any(item => item.Kind == DuelEventKind.GuardUp));
            Assert.Equal(broken, sim.Hero.X > sim.Monsters[0].X);
        }
    }

    [Fact]
    public void One_combo_during_the_break_downs_a_normal_monster_with_most_of_its_health()
    {
        var sim = Sim();
        Run(sim, 2);
        var monster = sim.Monsters[0];
        monster.Health.Damage((int)(monster.Health.Max * 0.12f));
        Break(sim);
        for (var i = 0; i < monster.Def.Posture.BreakTicks && monster.IsAlive; i++)
        {
            sim.Step(sim.Tick % 5 == 0 ? Slash : Wait);
        }

        Assert.False(monster.IsAlive);
    }

    [Fact]
    public void After_the_break_the_monster_shoves_the_hero_and_cannot_be_broken_at_once()
    {
        var sim = Sim(maxHp: 100000);
        Run(sim, 2);
        Break(sim);
        var x = sim.Hero.X;
        var events = RunUntil(sim, item => item.Monsters[0].State == DuelMonsterState.Shove);
        Assert.Contains(events, item => item.Kind == DuelEventKind.Shove);
        Run(sim, 20);
        Assert.True(sim.Hero.X < x - 80);
        Assert.Equal(HeroDef.MaxHp, sim.Hero.Health.Current);
        sim.Monsters[0].TakeSlash(1, 1000, 1, "test");
        Assert.NotEqual(DuelMonsterState.Broken, sim.Monsters[0].State);
        Assert.Equal(0, sim.Monsters[0].Posture.Value);
    }

    [Fact]
    public void Posture_empties_when_the_monster_is_left_alone()
    {
        var posture = new Posture(TestData.Game.Duel.Monsters["mushroom"].Posture);
        posture.Add(50);
        for (var i = 0; i < 60; i++)
        {
            posture.Step();
        }

        Assert.Equal(50, posture.Value);
        for (var i = 0; i < 600; i++)
        {
            posture.Step();
        }

        Assert.Equal(0, posture.Value);
    }

    [Fact]
    public void The_attacks_of_two_monsters_never_arrive_together()
    {
        var game = TestData.Game;
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var sim = new DuelSim(game.Duel, Attacks, seed, 1);
            sim.GuardAllowed = true;
            for (var tick = 0; tick < 1500 && sim.State == DuelState.Fighting && sim.Wave == 1; tick++)
            {
                sim.Step(Wait);
                foreach (var monster in sim.Monsters.Where(monster => monster is { State: DuelMonsterState.Windup, StateTicks: 0 }))
                {
                    var others = sim.Monsters.Where(found => found != monster).Select(found => found.SinceContact).DefaultIfEmpty(9999).Min();
                    Assert.True(others + monster.ContactIn(sim.Hero) >= game.Duel.Arena.AttackGapTicks - 2, $"seed {seed} tick {tick}");
                }

                var started = sim.Monsters.FirstOrDefault(monster => monster is { State: DuelMonsterState.Windup, StateTicks: 0 });
                var other = sim.Monsters.FirstOrDefault(monster => monster != started);
                if (started?.ContactIn(sim.Hero) is { } mine && other?.ContactIn(sim.Hero) is { } theirs)
                {
                    Assert.True(Math.Abs(mine - theirs) >= game.Duel.Arena.AttackGapTicks - 2, $"seed {seed} tick {tick}: {mine} and {theirs}");
                }
            }
        }
    }
}
