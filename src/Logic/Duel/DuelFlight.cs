namespace LumiFeast.Logic.Duel;

/// <summary>How a shy monster gets away: a few hops in a row, away from the hero, or over the hero when a wall is near.</summary>
public sealed class DuelFlight(DuelShyDef def)
{
    private const float TicksPerSecond = 60;

    private int _hops;
    private float _way;

    public bool IsSpent => _hops >= def.Hops;

    public int TotalTicks => def.SquatTicks + def.HopTicks;

    /// <param name="away">The direction away from the hero.</param>
    /// <param name="room">Floor left behind it.</param>
    public void Begin(int away, float gap, float room)
    {
        _hops++;
        _way = room > def.Distance ? away * def.Distance : -away * (gap + def.Distance);
    }

    public float VelocityX(int ticks) => ticks <= def.SquatTicks ? 0 : _way / def.HopTicks * TicksPerSecond;

    /// <summary>0 on the floor, 1 at the top.</summary>
    public float Height(int ticks)
    {
        var share = Math.Clamp((ticks - def.SquatTicks) / (float)def.HopTicks, 0, 1);
        return 4 * share * (1 - share);
    }

    public void CatchBreath() => _hops = 0;
}
