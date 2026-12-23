namespace LumiFeast.Logic.Duel;

/// <summary>The balance bar: slashes fill it a little, parries a lot, peace empties it. Full means broken.</summary>
public sealed class Posture(DuelPostureDef def)
{
    private int _quietTicks;

    public float Value { get; private set; }

    public float Share => Value / def.Max;

    /// <returns>True when this filled the bar.</returns>
    public bool Add(float amount)
    {
        _quietTicks = 0;
        Value = Math.Min(def.Max, Value + amount);
        return Value >= def.Max;
    }

    public void Step()
    {
        _quietTicks++;
        if (_quietTicks > def.DecayDelayTicks)
        {
            Value = Math.Max(0, Value - def.DecayPerSecond / 60f);
        }
    }

    public void Clear()
    {
        Value = 0;
        _quietTicks = 0;
    }
}
