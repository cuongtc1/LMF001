namespace LumiFeast.Logic.Duel.Food;

/// <summary>
/// The experiment "cook one bowl: eat it, or give it to a beaten monster" (data/duel/food_run.json): four fights in a
/// row on the floor of the combat test, with softer monsters, because health carries over.
/// </summary>
/// <param name="Heal">Health from one dish, eaten or given; also the rest between fights in the run without food.</param>
/// <param name="SitTicks">A hungry monster waits this long, counted from the end of the fight.</param>
/// <param name="SitTicksEmptyBag">The same when there is nothing to give anyway.</param>
/// <param name="ServeReach">C gives the dish to a sitting monster at most this far away.</param>
/// <param name="EatTicks">Down has to be held this long to eat from the bag.</param>
/// <param name="Lunch">The dish in the bag at the start.</param>
public sealed record FoodRunDef(
    int Heal,
    int SitTicks,
    int SitTicksEmptyBag,
    float ServeReach,
    int EatTicks,
    string Lunch,
    IReadOnlyList<DishDef> Dishes,
    PotDef Pot,
    FeedingDef Feeding,
    FriendRulesDef Friends,
    EnergyDef Energy,
    IReadOnlyDictionary<string, FoodMonsterDef> Monsters,
    IReadOnlyList<DuelWaveDef> Waves)
{
    /// <summary>The combat test with this run's fights and softer monsters.</summary>
    /// <param name="withFood">Beaten monsters sit down.</param>
    public DuelDef Soften(DuelDef duel, bool withFood) => duel with
    {
        Arena = duel.Arena with { Waves = Waves, CarryHealth = true, GuardAtStart = false },
        Monsters = Monsters.ToDictionary(entry => entry.Key, entry => duel.Monsters[entry.Key] with
        {
            MaxHp = entry.Value.MaxHp,
            Attack = entry.Value.Attack,
            Sits = !withFood ? SitRule.Never : entry.Value.IsBoss ? SitRule.Always : SitRule.FinishedWhileBroken,
        }),
    };
}

/// <summary>When the extra hit of an eaten dish comes.</summary>
public static class DishTriggers
{
    public const string CleanDodge = "clean_dodge";
    public const string ThirdSlash = "third_slash";
    public const string Break = "break";

    public static readonly IReadOnlyList<string> All = [CleanDodge, ThirdSlash, Break];
}

/// <summary>Two ingredients. Whoever eats it gets one rule for the run: at a certain moment the monster takes an extra hit.</summary>
/// <param name="Posture">Filled by the extra hit, on top of what the moment itself fills.</param>
/// <param name="DelayTicks">The extra hit comes a moment later, so it can be seen on its own.</param>
public sealed record DishDef(string Id, IReadOnlyList<string> Ingredients, string Trigger, int Damage, float Posture, int DelayTicks);

/// <param name="BeforeFights">Fights (from 1) that a pot comes before.</param>
/// <param name="MinIngredients">Fewer than this, and the rest is found growing next to the pot: there is always a choice.</param>
/// <param name="Distance">The pot stands this far in front of the hero.</param>
/// <param name="CalmTicks">It appears this long after the last monster hopped off or finished its meal.</param>
/// <param name="RestTicks">Presses left over from the fight are ignored this long.</param>
public sealed record PotDef(IReadOnlyList<int> BeforeFights, int MinIngredients, float Distance, int CalmTicks, int RestTicks, int CookTicks);

/// <summary>A pip pays one call of a friend.</summary>
public sealed record EnergyDef(int PerSwing, int PerDodge, int PerPip, int MaxPips);

/// <param name="Max">With one more the oldest friend goes home.</param>
/// <param name="EatTicks">Eating comes before helping.</param>
/// <param name="Spacing">Distance between the friends waiting behind the hero.</param>
/// <param name="BufferTicks">C pressed a little too early still counts.</param>
public sealed record FriendRulesDef(int Max, int EatTicks, int WindupTicks, float WalkSpeed, float ReturnSpeed, float Spacing, int HitstopTicks, int BufferTicks);

/// <param name="Drops">The ingredient it leaves when it hops off.</param>
/// <param name="Friend">What it does for the hero after a meal.</param>
public sealed record FoodMonsterDef(int MaxHp, int Attack, string? Drops = null, FriendDef? Friend = null)
{
    /// <summary>Nothing to drop: it always sits down at the end and is always fed.</summary>
    public bool IsBoss => Drops is null;
}

/// <summary>The friend runs with the move it had as an enemy.</summary>
/// <param name="Overrun">How far it runs on behind its target; a move that stops on a hit ends there.</param>
/// <param name="Push">See <see cref="DuelMonster.TakeFriendHit"/>.</param>
public sealed record FriendDef(string Move, int Damage, float Posture, float Push, float Overrun);
