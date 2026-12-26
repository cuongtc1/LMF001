namespace LumiFeast.Logic.Duel;

/// <summary>Where the hero can stand and walk: a flat floor between two walls, with ledges above it.</summary>
public sealed class DuelSpace
{
    /// <summary>Through an open side the hero may walk this far, so the next room can take over in the middle of a step.</summary>
    private const float Doorstep = 60;

    public float Width { get; private set; }

    public IReadOnlyList<DuelLedgeDef> Ledges { get; private set; } = [];

    /// <summary>The way out on the left, or on the right, is open.</summary>
    public bool OpenLeft { get; set; }

    public bool OpenRight { get; set; }

    public void Enter(float width, IReadOnlyList<DuelLedgeDef>? ledges = null)
    {
        Width = width;
        Ledges = ledges ?? [];
        OpenLeft = false;
        OpenRight = false;
    }

    /// <summary>The first thing to stand on at or below these feet.</summary>
    public float FloorBelow(float x, float y) => Ledges
        .Where(ledge => ledge.Y >= y && MathF.Abs(ledge.X - x) <= ledge.Width / 2)
        .Select(ledge => ledge.Y)
        .DefaultIfEmpty(0)
        .Min();

    /// <param name="half">Half of the hero's width.</param>
    public float ClampHero(float x, float half) => Math.Clamp(x, OpenLeft ? -Doorstep : half, OpenRight ? Width + Doorstep : Width - half);
}
