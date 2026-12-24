using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Duel.Food;

/// <summary>Four fights with one health bar, on top of <see cref="DuelSim"/>.</summary>
public sealed class FoodRun
{
    private readonly FoodRunDef _def;
    private bool _wasCleared;

    /// <param name="withFood">False: the same fights, but a short rest heals as much as a dish would.</param>
    public FoodRun(FoodRunDef def, DuelDef duel, AttackSetDef attacks, ulong seed, bool withFood)
    {
        _def = def;
        WithFood = withFood;
        Sim = new DuelSim(def.Soften(duel), attacks, seed);
    }

    public bool WithFood { get; }

    public DuelSim Sim { get; }

    /// <summary>What the player can tell afterwards.</summary>
    public FoodStats Stats { get; } = new();

    public bool IsOver => Sim.State != DuelState.Fighting;

    public void Step(in DuelInput input)
    {
        Sim.Step(input);
        if (IsOver)
        {
            return;
        }

        if (Sim.IsCleared && !_wasCleared)
        {
            EndFight();
        }

        _wasCleared = Sim.IsCleared;
    }

    private void EndFight()
    {
        Stats.HealthAfterFight.Add(Sim.Hero.Health.Current);
        if (!WithFood && Sim.Wave + 1 < _def.Waves.Count)
        {
            Heal();
        }
    }

    private void Heal()
    {
        Sim.Hero.Health.Heal(_def.Heal);
        Sim.Report(new DuelEvent(DuelEventKind.HeroHealed, Sim.Hero.X, Sim.Hero.Y, _def.Heal));
    }
}

/// <summary>The results line of a food run.</summary>
public sealed class FoodStats
{
    public List<int> HealthAfterFight { get; } = [];
}
