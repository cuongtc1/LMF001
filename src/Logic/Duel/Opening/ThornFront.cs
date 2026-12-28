namespace LumiFeast.Logic.Duel.Opening;

/// <summary>The thorns that grow shut behind her in the chase. Everything left of their edge is gone.</summary>
public sealed class ThornFront(OpeningChaseDef def, float width)
{
    private const float TickSeconds = 1f / 60f;

    private int _rest;

    public float X { get; private set; } = -def.FallBack;

    public bool IsMoving { get; private set; }

    /// <summary>She got away: they stop.</summary>
    public bool IsOver { get; private set; }

    /// <returns>Damage when they caught her.</returns>
    public int Step(DuelHero hero, float half)
    {
        IsOver |= hero.X > width - def.Until;
        IsMoving = !IsOver && (IsMoving || hero.X >= def.From);
        if (!IsMoving || _rest-- > 0)
        {
            return 0;
        }

        X = Math.Max(X + (def.Speed * TickSeconds), hero.X - def.MaxGap);
        var edge = hero.X - half;
        if (X < edge)
        {
            return 0;
        }

        X = edge;
        if (hero.IsSafe)
        {
            return 0;
        }

        X -= def.FallBack;
        _rest = def.RestTicks;
        return def.Damage;
    }
}
