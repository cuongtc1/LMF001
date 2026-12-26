namespace LumiFeast.Logic.Duel.Food;

/// <summary>Good fighting pays for calling a friend.</summary>
public sealed class Energy(EnergyDef def)
{
    public int Points { get; private set; }

    public int Pips => Points / def.PerPip;

    /// <summary>How full the pip is that is filling now.</summary>
    public float NextShare => Points % def.PerPip / (float)def.PerPip;

    /// <returns>True when a pip just became full.</returns>
    public bool Add(int points)
    {
        var before = Pips;
        Points = Math.Min(Points + points, def.PerPip * def.MaxPips);
        return Pips > before;
    }

    public bool TryPay()
    {
        if (Pips == 0)
        {
            return false;
        }

        Points -= def.PerPip;
        return true;
    }
}
