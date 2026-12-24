namespace LumiFeast.Logic.Duel.Food;

/// <summary>The ingredients found on the way and the bag, which holds one dish.</summary>
public sealed class Kitchen(IReadOnlyList<DishDef> dishes, DishDef lunch)
{
    private const int MinOptions = 2;

    private readonly List<string> _ingredients = [];

    public IReadOnlyList<string> Ingredients => _ingredients;

    public DishDef? Bag { get; private set; } = lunch;

    /// <summary>What the ingredients are enough for.</summary>
    public IReadOnlyList<DishDef> Options => [.. dishes.Where(dish => dish.Ingredients.GroupBy(item => item).All(group => _ingredients.Count(item => item == group.Key) >= group.Count()))];

    public void Add(string ingredient) => _ingredients.Add(ingredient);

    /// <summary>Whatever is missing grows next to the pot, the rarer kind first, until there is a choice of two dishes.</summary>
    /// <returns>What was found.</returns>
    public IReadOnlyList<string> FillUp(int count)
    {
        var found = new List<string>();
        while (_ingredients.Count < count || Options.Count < Math.Min(MinOptions, dishes.Count))
        {
            var rare = dishes.SelectMany(dish => dish.Ingredients).Distinct().MinBy(kind => _ingredients.Count(item => item == kind))!;
            _ingredients.Add(rare);
            found.Add(rare);
        }

        return found;
    }

    public void Use(DishDef dish)
    {
        foreach (var ingredient in dish.Ingredients)
        {
            _ingredients.Remove(ingredient);
        }
    }

    public DishDef? TakeFromBag()
    {
        var dish = Bag;
        Bag = null;
        return dish;
    }

    public void Pack(DishDef dish) => Bag = dish;
}
