using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Duel.Food;

public static class FoodValidator
{
    public static void Validate(FoodRunDef food, DuelDef duel)
    {
        Require(food.Heal > 0 && food.Waves.Count > 0, "food");
        foreach (var (id, monster) in food.Monsters)
        {
            Require(duel.Monsters.ContainsKey(id) && monster is { MaxHp: > 0, Attack: > 0 }, $"food.monsters.{id}");
        }

        foreach (var spawn in food.Waves.SelectMany(wave => wave.Spawns))
        {
            Require(food.Monsters.ContainsKey(spawn.Monster), $"food.waves.{spawn.Monster}");
        }
    }

    private static void Require(bool condition, string where)
    {
        if (!condition)
        {
            throw new GameDataException(MessageKeys.DataBadValue, where);
        }
    }
}
