using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Duel.Boons;

public static class BoonsValidator
{
    public static void Validate(BoonsDef boons, DuelDef duel)
    {
        Require(boons.AgainHeal > 0, "boons.again_heal");
        Require(boons.Dishes.Select(dish => dish.Id).Concat(boons.Techniques).Distinct().Count() == boons.Dishes.Count + boons.Techniques.Count, "boons.ids");
        Require(boons.Techniques.All(SwordTechniques.All.Contains), "boons.techniques");
        foreach (var dish in boons.Dishes)
        {
            Require(DishTriggers.All.Contains(dish.Trigger), $"boons.{dish.Id}.trigger");
            Require(dish.Damage > 0 || dish.Heal > 0 || dish.SlowTicks > 0, $"boons.{dish.Id}");
        }

        foreach (var (id, friend) in boons.Friends)
        {
            Require(duel.Monsters.TryGetValue(id, out var monster) && monster.Moves.Any(move => move.Id == friend.Move && move.RushSpeed > 0), $"boons.friends.{id}");
        }

        Require(boons.FriendRules.NeverStops.All(duel.Monsters.ContainsKey), "boons.never_stops");
    }

    private static void Require(bool condition, string where)
    {
        if (!condition)
        {
            throw new GameDataException(MessageKeys.DataBadValue, where);
        }
    }
}
