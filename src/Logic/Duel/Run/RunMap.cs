namespace LumiFeast.Logic.Duel.Run;

/// <summary>What Lumi has done in a room. It stays that way when she comes back.</summary>
public sealed class RunRoomState
{
    public bool Visited { get; set; }

    /// <summary>No monster will come any more.</summary>
    public bool Cleared { get; set; }

    public bool ChestOpen { get; set; }

    public bool Rested { get; set; }
}

/// <summary>The rooms of a run, where Lumi is, and which ways are open.</summary>
public sealed class RunMap
{
    /// <summary>Feet this little below a way still count as on it.</summary>
    private const float Step = 20;

    private readonly Dictionary<string, RunRoomState> _states;

    public RunMap(IReadOnlyList<RunRoomDef> rooms)
    {
        Rooms = rooms;
        _states = rooms.ToDictionary(room => room.Id, room => new RunRoomState { Cleared = room.Waves is null });
        Current = rooms[0];
        Enter(Current);
    }

    public IReadOnlyList<RunRoomDef> Rooms { get; }

    public RunRoomDef Current { get; private set; }

    public RunRoomState State => StateOf(Current);

    public RunRoomState StateOf(RunRoomDef room) => _states[room.Id];

    public RunRoomDef Room(string id) => Rooms.First(room => room.Id == id);

    public void Enter(RunRoomDef room)
    {
        Current = room;
        State.Visited = true;
    }

    /// <summary>Two rivals: seeing one closes the other for this run.</summary>
    public bool IsReachable(RunRoomDef room) => room.Rival is null || !_states[room.Rival].Visited;

    public IEnumerable<RunExitDef> OpenExits(RunRoomDef room) => room.Exits.Where(exit => IsReachable(Room(exit.To)));

    /// <summary>Where a step over this end of the room leads: the first way at or below the feet. Null: a wall.</summary>
    public RunExitDef? ExitAt(int side, float y) => OpenExits(Current).Where(exit => exit.Side == side && exit.Y >= y - Step).MinBy(exit => exit.Y);

    /// <summary>On the small map: seen, or next to a room that was seen. A hidden way shows only once it was walked.</summary>
    public bool IsKnown(RunRoomDef room) => StateOf(room).Visited
        || Rooms.Any(near => StateOf(near).Visited && near.Exits.Any(exit => exit.To == room.Id && !exit.Hidden));
}
