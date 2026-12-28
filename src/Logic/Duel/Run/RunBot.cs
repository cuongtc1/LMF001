namespace LumiFeast.Logic.Duel.Run;

/// <summary>
/// Plays whole runs: fights like the given player and walks the rest of the way. For balance, and to show that no room
/// can be a dead end.
/// </summary>
/// <param name="way">The room it takes at a fork.</param>
/// <param name="explores">Goes into hidden rooms too.</param>
public sealed class RunBot(DuelBot fighter, string way, bool explores)
{
    private const float Doorway = 40;

    /// <summary>Reading three cards.</summary>
    private const int ThinkTicks = 150;

    private readonly LedgeWalker _walker = new();

    public DuelInput Decide(FirstRun run) => run.Phase switch
    {
        RunPhase.Fight => fighter.Decide(run.Sim),
        RunPhase.Camp => new DuelInput(SlashPressed: run.Campfire?.Ticks == ThinkTicks),
        RunPhase.Walk => Walk(run),
        _ => default,
    };

    private DuelInput Walk(FirstRun run)
    {
        if (run.Room.Chest is { } chest && !run.Map.State.ChestOpen)
        {
            return _walker.GoTo(run.Sim, chest.X, chest.Y);
        }

        if (run.Room.CampX is { } fire && !run.Map.State.Rested)
        {
            return _walker.GoTo(run.Sim, fire, 0);
        }

        if (!run.Map.State.Cleared)
        {
            return _walker.GoTo(run.Sim, run.Room.Width / 2, 0);
        }

        var exit = NextExit(run);
        return _walker.GoTo(run.Sim, exit.Side < 0 ? -Doorway : run.Room.Width + Doorway, exit.Y);
    }

    /// <summary>The first step of the shortest way to a room not seen yet; hidden rooms first, then the wanted side of a fork.</summary>
    private RunExitDef NextExit(FirstRun run)
    {
        var map = run.Map;
        var seen = new HashSet<string> { run.Room.Id };
        var ways = new Queue<(RunExitDef First, RunRoomDef Room)>(Ways(map, run.Room).Select(exit => (exit, map.Room(exit.To))));
        while (ways.TryDequeue(out var next))
        {
            if (!map.StateOf(next.Room).Visited)
            {
                return next.First;
            }

            if (seen.Add(next.Room.Id))
            {
                foreach (var exit in Ways(map, next.Room))
                {
                    ways.Enqueue((next.First, map.Room(exit.To)));
                }
            }
        }

        return run.Room.Exits[0];
    }

    private IEnumerable<RunExitDef> Ways(RunMap map, RunRoomDef room) => map.OpenExits(room)
        .Where(exit => explores || !exit.Hidden)
        .OrderByDescending(exit => exit.Hidden)
        .ThenByDescending(exit => exit.To == way);
}
