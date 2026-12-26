namespace LumiFeast.Logic.Duel.Run;

/// <summary>What the player can tell afterwards.</summary>
public sealed class FirstRunStats
{
    /// <summary>From the first step to the last hit.</summary>
    public int Ticks { get; private set; }

    /// <summary>Ticks per kind of room.</summary>
    public Dictionary<RunRoomKind, int> TicksIn { get; } = [];

    /// <summary>Hits taken in each room that hurt, in the order of the run.</summary>
    public Dictionary<string, int> HitsIn { get; } = [];

    public int Hits => HitsIn.Values.Sum();

    /// <summary>Drops that hurt because the guard was down.</summary>
    public int RainHits { get; private set; }

    public int Dodges { get; private set; }

    /// <summary>The longest row of clean dodges without a hit in between.</summary>
    public int BestRow { get; private set; }

    public int Healed { get; private set; }

    private int _row;

    public void Step(RunRoomDef room, IReadOnlyList<DuelEvent> events)
    {
        Ticks++;
        TicksIn[room.Kind] = TicksIn.GetValueOrDefault(room.Kind) + 1;
        foreach (var item in events)
        {
            switch (item.Kind)
            {
                case DuelEventKind.HeroHurt:
                    HitsIn[room.Id] = HitsIn.GetValueOrDefault(room.Id) + 1;
                    _row = 0;
                    break;
                case DuelEventKind.Drenched:
                    RainHits++;
                    break;
                case DuelEventKind.CleanDodge:
                    Dodges++;
                    BestRow = Math.Max(BestRow, ++_row);
                    break;
                case DuelEventKind.Healed:
                    Healed++;
                    break;
            }
        }
    }
}
