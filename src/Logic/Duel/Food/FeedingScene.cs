namespace LumiFeast.Logic.Duel.Food;

/// <summary>The steps of the feeding moment, in this order.</summary>
public enum FeedingStep
{
    /// <summary>It drops onto its bottom. Quiet.</summary>
    Sit,

    /// <summary>The bowl flies over.</summary>
    Bowl,

    /// <summary>Red and swelling, just like before the burst.</summary>
    Swell,

    /// <summary>But it was only its belly.</summary>
    Rumble,
    Eat,

    /// <summary>Healed, it slides the bowl to the little ones.</summary>
    GiveAway,

    /// <summary>The bowl comes back: this one is its own.</summary>
    GiveBack,

    /// <summary>Everybody eats.</summary>
    Supper,
}

/// <param name="Ticks">One length for each <see cref="FeedingStep"/>.</param>
/// <param name="Lines">Steps with words on the screen; the text is a message with this name.</param>
/// <param name="SkipTicks">Jump held this long ends the scene.</param>
/// <param name="Distance">The hero steps back this far, so the bowl has room.</param>
public sealed record FeedingDef(IReadOnlyDictionary<string, int> Ticks, IReadOnlyList<string> Lines, int SkipTicks, float Distance);

/// <summary>A short scene that plays by itself after the big mushroom.</summary>
public sealed class FeedingScene(FeedingDef def, float bossX, float heroX)
{
    private int _skip;
    private bool _released;

    public float BossX => bossX;

    /// <summary>Where the hero stands and watches.</summary>
    public float HeroX => heroX;

    /// <summary>The way it looks, toward the hero.</summary>
    public int BossFacing => heroX < bossX ? -1 : 1;

    public FeedingStep Step { get; private set; }

    public int StepTicks { get; private set; }

    public float Share => StepTicks / (float)def.Ticks[Step.ToString()];

    public bool HasLine => def.Lines.Contains(Step.ToString());

    public float SkipShare => _skip / (float)def.SkipTicks;

    public bool IsOver { get; private set; }

    /// <returns>True when a new step begins.</returns>
    public bool Advance(bool skipHeld)
    {
        _released |= !skipHeld; // Up still held from the last jump does not count
        _skip = skipHeld && _released ? _skip + 1 : 0;
        StepTicks++;
        if (_skip >= def.SkipTicks)
        {
            Step = FeedingStep.Supper; // whoever skips still sees it healed
            IsOver = true;
            return false;
        }

        IsOver = Step == FeedingStep.Supper && Share >= 1;
        if (IsOver || Share < 1)
        {
            return false;
        }

        Step++;
        StepTicks = 0;
        return true;
    }
}
