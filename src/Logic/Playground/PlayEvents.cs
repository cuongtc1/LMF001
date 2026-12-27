namespace LumiFeast.Logic.Playground;

public enum PlayEventKind
{
    Swing,
    Jump,
    Land,
    Dash,

    /// <summary>The sword met a monster; the name is the slash.</summary>
    Hit,

    /// <summary>She bounced off a monster, a seed, a lantern or the bell; the name says which.</summary>
    Bounce,

    /// <summary>The floor after a plunge; the amount is its strength from 0 to 100.</summary>
    Stomp,

    /// <summary>A flying monster knocked another one over; the amount is how many this throw has met.</summary>
    Bowled,

    /// <summary>A flying monster met the floor or a wall.</summary>
    Thud,

    /// <summary>A yellow flash: the attack comes now.</summary>
    Cue,
    Attack,
    Spat,
    SeedBack,
    SeedGone,

    /// <summary>The last hit: it flies off, and becomes friendly when it lands.</summary>
    LastHit,
    Healed,

    /// <summary>A dash went through an attack.</summary>
    CleanDodge,
    Hurt,
    Down,
    Up,
    Appeared,
}

/// <summary>What a bounce came from.</summary>
public static class BounceNames
{
    public const string Seed = "seed";
    public const string Lantern = "lantern";
    public const string Bell = "bell";
}

/// <param name="Id">The monster, or the number of the lantern, or -1.</param>
public readonly record struct PlayEvent(PlayEventKind Kind, float X, float Y, int Amount = 0, int Id = -1, string Name = "");
