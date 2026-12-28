namespace LumiFeast.Logic.Duel.Opening;

/// <summary>Numbers of one play, for the talk about it afterwards.</summary>
public sealed class OpeningStats
{
    private readonly Dictionary<string, int> _roomTicks = [];

    public int Ticks { get; private set; }

    public int Hits { get; private set; }

    public int Downs { get; private set; }

    public int Dodges { get; private set; }

    public int DashCuts { get; private set; }

    public int WallsCut { get; set; }

    /// <summary>The thorns behind her caught her.</summary>
    public int Caught { get; set; }

    public int DamageTaken { get; private set; }

    public IReadOnlyDictionary<string, int> RoomTicks => _roomTicks;

    public void Step(string room, IReadOnlyList<DuelEvent> events)
    {
        Ticks++;
        _roomTicks[room] = _roomTicks.GetValueOrDefault(room) + 1;
        foreach (var item in events)
        {
            Hits += item.Kind == DuelEventKind.HeroHurt ? 1 : 0;
            DamageTaken += item.Kind == DuelEventKind.HeroHurt ? item.Amount : 0;
            Downs += item.Kind == DuelEventKind.HeroDown ? 1 : 0;
            Dodges += item.Kind == DuelEventKind.CleanDodge ? 1 : 0;
            DashCuts += item is { Kind: DuelEventKind.Swing, Name: SwordTechniques.DashCut } ? 1 : 0;
        }
    }
}
