using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Logic.Tests;

/// <summary>Small fights that show one rule at a time.</summary>
internal static class DuelTestSims
{
    public const float HeroX = 700;

    /// <summary>The real data with one monster that never waits, does not walk and (when given) knows one move from any distance.</summary>
    /// <param name="distance">Between the two middles.</param>
    public static DuelSim OneMove(string monster, float distance, string? onlyMove, float heroX = HeroX, bool guard = false)
    {
        var duel = TestData.Game.Duel;
        var def = duel.Monsters[monster];
        var moves = def.Moves.Where(move => move.Id == onlyMove).Select(move => move with { MinRange = 0, MaxRange = 5000, FromPhase = 0 });
        def = def with { MaxHp = 100000, AppearTicks = 1, CooldownMinTicks = 0, CooldownMaxTicks = 0, WalkSpeed = 0, Moves = [.. moves] };
        var arena = duel.Arena with { HeroX = heroX, GuardAtStart = guard, Waves = [new DuelWaveDef("test", [new DuelSpawnDef(monster, heroX + distance)])] };
        return new DuelSim(new DuelDef(arena, duel.Hero, new Dictionary<string, DuelMonsterDef>(duel.Monsters) { [monster] = def }), Attacks, 1);
    }

    private static AttackSetDef Attacks => TestData.Game.AttackSet(TestData.Game.Duel.Hero.AttackSet);
}
