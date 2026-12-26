namespace LumiFeast.Logic.Duel.Food;

/// <summary>What a scripted player does with the three dishes of a run.</summary>
/// <param name="GiveLunch">Orin's lunchbox goes to a monster; otherwise it is eaten in the first quiet moment.</param>
/// <param name="GiveFirstPot">The same for the dish from the first pot.</param>
/// <param name="KeepLast">The last dish stays in the bag until health is low.</param>
public sealed record FoodPlan(string Id, bool GiveLunch, bool GiveFirstPot, bool KeepLast)
{
    public static readonly IReadOnlyList<FoodPlan> All =
    [
        new("eat", false, false, false),
        new("give", true, true, false),
        new("give_then_eat", true, false, false),
        new("eat_then_give", false, true, false),
        new("eat_keep_last", false, false, true),
        new("give_keep_last", true, true, true),
    ];
}

/// <summary>Leaves the fighting to another bot and decides about the food: it feeds, eats, cooks and calls.</summary>
public sealed class FoodBot(DuelBot fighter, FoodPlan plan)
{
    private const float LowHealth = 0.5f;
    private const float SomeHealthLost = 0.75f;
    private const float StandBy = 140;
    private const int PressRhythm = 12;
    private bool _lunchIsGone;
    private bool _keepsLast;

    public DuelInput Decide(FoodRun run)
    {
        var sim = run.Sim;
        var press = sim.Tick % PressRhythm == 0;
        if (run.Phase == FoodPhase.Pot)
        {
            return AtPot(run, press);
        }

        if (run.Kitchen.Bag is not null)
        {
            var last = sim.Wave == sim.Def.Arena.Waves.Count - 1;
            var gives = !last && (_lunchIsGone ? plan.GiveFirstPot : plan.GiveLunch);
            if (gives && run.Sitters.Count > 0 && (sim.IsCleared || run.InReach is not null))
            {
                var way = run.Sitters[0].Monster.X - sim.Hero.X;
                return new DuelInput(MathF.Abs(way) > StandBy ? MathF.Sign(way) : 0, FriendPressed: press && run.InReach is not null);
            }

            if (!gives && MayEat(sim, last || _keepsLast))
            {
                return new DuelInput(EatHeld: true);
            }
        }

        _lunchIsGone |= run.Kitchen.Bag is null;
        var input = fighter.Decide(sim);
        return input with { FriendPressed = press && run.Energy.Pips > 0 && run.Friends.Any(friend => friend.IsReady) && IsWorthACall(sim) };
    }

    private static bool MayEat(DuelSim sim, bool onlyWhenLow)
    {
        var low = sim.Hero.Health.Current <= sim.Hero.Health.Max * LowHealth;
        var quiet = sim.Monsters.All(monster => !monster.IsAlive || monster.State is DuelMonsterState.Broken or DuelMonsterState.Appear);
        // eating at full health wastes the healing, waiting for ever wastes the rule
        var worthIt = sim.Wave > 0 || sim.Hero.Health.Current <= sim.Hero.Health.Max * SomeHealthLost;
        return quiet && (low || (!onlyWhenLow && sim.IsCleared && worthIt));
    }

    private DuelInput AtPot(FoodRun run, bool press)
    {
        var wanted = run.Kitchen.Options.FirstOrDefault(dish => !run.Eaten.Contains(dish)) ?? run.Kitchen.Options[0];
        if (run.Choice != wanted)
        {
            return new DuelInput(press ? 1 : 0);
        }

        var second = run.Sim.Wave == run.Def.Waves.Count - 2;
        var carry = second ? plan.KeepLast : plan.GiveFirstPot;
        _keepsLast = second && carry;
        return new DuelInput(SlashPressed: press && !carry, GuardPressed: press && carry);
    }

    private static bool IsWorthACall(DuelSim sim) =>
        !sim.IsCleared && sim.Monsters.All(monster => !monster.IsAlive || (monster.ArmorTicks == 0 && monster.State is not (DuelMonsterState.Broken or DuelMonsterState.Appear or DuelMonsterState.Shove or DuelMonsterState.Recoil)));
}
