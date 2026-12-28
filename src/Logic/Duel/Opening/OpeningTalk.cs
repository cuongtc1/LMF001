namespace LumiFeast.Logic.Duel.Opening;

/// <summary>A scene or a remark that is going on: one step after the other.</summary>
public sealed class OpeningTalk
{
    /// <summary>A Z that is still being mashed does not eat a line.</summary>
    private const int ReadTicks = 16;

    /// <summary>A walk that cannot end does not hold the story up.</summary>
    private const int LongestWalk = 300;

    private readonly List<OpeningStepDef> _steps;
    private int _index = -1;

    /// <param name="rice">Rice balls she has now; some lines depend on it.</param>
    public OpeningTalk(string id, OpeningTalkDef def, int rice)
    {
        Id = id;
        Hold = def.Hold;
        _steps = [.. def.Steps.Where(step => rice >= step.RiceFrom && rice <= step.RiceTo)];
    }

    public string Id { get; }

    /// <summary>Lumi stands still meanwhile.</summary>
    public bool Hold { get; }

    public OpeningStepDef? Now => _index >= 0 && _index < _steps.Count ? _steps[_index] : null;

    /// <summary>Of the present step.</summary>
    public int Ticks { get; private set; }

    public bool IsOver => _index >= _steps.Count;

    /// <param name="next">Z or a jump: on with it.</param>
    /// <param name="arrived">She is where the step wants her.</param>
    /// <returns>True when another step has just begun, or the talk ended.</returns>
    public bool Step(bool next, bool arrived)
    {
        Ticks++;
        if (Now is { } now)
        {
            var skipped = next && Hold && now.Text is not null && Ticks >= ReadTicks;
            if ((!skipped && Ticks < now.Ticks) || (!arrived && Ticks < LongestWalk))
            {
                return false;
            }
        }

        _index++;
        Ticks = 0;
        return true;
    }
}
