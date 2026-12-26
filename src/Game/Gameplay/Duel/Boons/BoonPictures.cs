using System.Linq;
using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Boons;

/// <summary>The picture and the words of a dish or a sword technique, by id. The only place that knows where they are.</summary>
public static class BoonPictures
{
    private const string DishFolder = "assets/ui/icons/food";
    private const string TechniqueFolder = "assets/ui/icons/techniques";
    private const string NameKeys = "boon.name.";
    private const string RuleKeys = "boon.rule.";

    public static bool IsDish(string id) => GameServices.Data.Boons.Dishes.Any(dish => dish.Id == id);

    public static Texture2D Get(string id) => GameServices.Texture($"{(IsDish(id) ? DishFolder : TechniqueFolder)}/{id}.png");

    public static string Name(string id) => GameServices.Messages.Get(NameKeys + id);

    /// <summary>What it does, in at most four words.</summary>
    public static string Rule(string id) => GameServices.Messages.Get(RuleKeys + id);
}
