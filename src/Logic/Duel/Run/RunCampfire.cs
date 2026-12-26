using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Logic.Duel.Run;

/// <summary>The only stop of a run: Lumi sits, points at one of three cards and takes it.</summary>
public sealed class RunCampfire(RunCampDef def, IReadOnlyList<string> choices, int line, float moveX)
{
    private int _lastSide = MathF.Sign(moveX); // still walking is not choosing

    /// <summary>Dishes and techniques to choose from; empty when she has everything.</summary>
    public IReadOnlyList<string> Choices => choices;

    /// <summary>Which of Orin's sentences comes over the necklace.</summary>
    public int Line => line;

    /// <summary>The middle card at first, so left and right are both one press away.</summary>
    public int Pointed { get; private set; } = choices.Count / 2;

    public int Ticks { get; private set; }

    /// <summary>She has chosen and gets up.</summary>
    public bool IsLeaving { get; private set; }

    public bool IsOver { get; private set; }

    /// <summary>Z counts now.</summary>
    public bool IsListening => !IsLeaving && Ticks > def.ReadTicks;

    /// <returns>What happened: the pointer moved, or the card was taken.</returns>
    public RunEventKind? Step(in DuelInput input)
    {
        Ticks++;
        if (IsLeaving)
        {
            IsOver = Ticks >= def.StandTicks;
            return null;
        }

        var side = MathF.Sign(input.MoveX);
        var moved = side != 0 && side != _lastSide && choices.Count > 1;
        _lastSide = side;
        if (moved)
        {
            Pointed = (Pointed + side + choices.Count) % choices.Count;
            return RunEventKind.Pointed;
        }

        if (!IsListening || !input.SlashPressed)
        {
            return null;
        }

        IsLeaving = true;
        Ticks = 0;
        return RunEventKind.Chosen;
    }

    public void Take(RunBoons boons, DuelSim sim)
    {
        if (choices.Count > 0)
        {
            boons.Take(choices[Pointed], sim);
        }
    }
}
