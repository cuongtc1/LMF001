using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Playground;

/// <summary>Broken references and impossible places in data/playground.</summary>
public static class PlayValidator
{
    public static void Validate(PlayDef def, GameData data)
    {
        var attacks = data.AttackSet(def.Hero.AttackSet).Attacks.Select(attack => attack.Id).ToHashSet();
        Require(attacks.Contains(def.Hero.Plunge.Attack), "hero.plunge.attack");
        Require(def.Hero.MaxHp > 0 && def.Hero.ReviveTicks > 0, "hero");
        Require(def.Monsters.Select(monster => monster.Id).Distinct().Count() == def.Monsters.Count, "monsters.id");
        foreach (var monster in def.Monsters)
        {
            Require(monster is { MaxHp: > 0, Bounce: > 0 } && monster.Move.CueTicks <= monster.Move.WindupTicks && monster.Move.RestMax >= monster.Move.RestMin, monster.Id);
            Require((monster.Move.Kind == PlayMoveKind.Spit) == (monster.Move.Seed is not null), $"{monster.Id}.seed");
        }

        var garden = def.Garden;
        Require(garden.StartX > 0 && garden.StartX < garden.Width, "garden.start_x");
        Require(garden.Ledges.All(ledge => ledge.Y < 0 && ledge.Y > -garden.Height && ledge.X - (ledge.Width / 2) >= 0 && ledge.X + (ledge.Width / 2) <= garden.Width), "garden.ledges");
        Require(garden.Groups.All(group => group.X > 0 && group.X < garden.Width && group.Monsters.All(id => def.Monsters.Any(monster => monster.Id == id))), "garden.groups");
    }

    private static void Require(bool condition, string where)
    {
        if (!condition)
        {
            throw new GameDataException(MessageKeys.DataBadValue, $"playground.{where}");
        }
    }
}
