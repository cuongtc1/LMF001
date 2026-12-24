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
            Require(monster.IsBoss || (monster.Friend is { } friend && duel.Monsters[id].Moves.Any(move => move.Id == friend.Move && move.RushSpeed > 0)), $"food.monsters.{id}.friend");
        }

        Require(food.Dishes.Any(dish => dish.Id == food.Lunch), "food.lunch");
        foreach (var dish in food.Dishes)
        {
            Require(dish.Ingredients.Count > 0 && dish.Damage > 0 && DishTriggers.All.Contains(dish.Trigger), $"food.dishes.{dish.Id}");
            Require(dish.Ingredients.All(item => food.Monsters.Values.Any(monster => monster.Drops == item)), $"food.dishes.{dish.Id}.ingredients");
        }

        Require(food.Pot.MinIngredients >= food.Dishes.Max(dish => dish.Ingredients.Count), "food.pot");
        Require(Enum.GetNames<FeedingStep>().All(step => food.Feeding.Ticks.TryGetValue(step, out var ticks) && ticks > 0), "food.feeding");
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
