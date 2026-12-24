namespace LumiFeast.Logic.Duel.Food;

/// <summary>
/// The experiment "cook one bowl: eat it, or give it to a beaten monster" (data/duel/food_run.json): four fights in a
/// row on the floor of the combat test, with softer monsters, because health carries over.
/// </summary>
/// <param name="Heal">Health from one dish, eaten or given; also the rest between fights in the run without food.</param>
public sealed record FoodRunDef(
    int Heal,
    IReadOnlyDictionary<string, FoodMonsterDef> Monsters,
    IReadOnlyList<DuelWaveDef> Waves)
{
    /// <summary>The combat test with this run's fights and softer monsters.</summary>
    public DuelDef Soften(DuelDef duel) => duel with
    {
        Arena = duel.Arena with { Waves = Waves, CarryHealth = true, GuardAtStart = false },
        Monsters = Monsters.ToDictionary(entry => entry.Key, entry => duel.Monsters[entry.Key] with { MaxHp = entry.Value.MaxHp, Attack = entry.Value.Attack }),
    };
}

public sealed record FoodMonsterDef(int MaxHp, int Attack);
