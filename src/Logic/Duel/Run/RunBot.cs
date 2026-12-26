namespace LumiFeast.Logic.Duel.Run;

/// <summary>
/// Plays whole runs: fights like the given player and walks the rest of the way. For balance, and to show that no room
/// can be a dead end.
/// </summary>
/// <param name="way">The room it takes at a fork.</param>
/// <param name="explores">Goes into hidden rooms too.</param>
public sealed class RunBot(DuelBot fighter, string way, bool explores)
{
    /// <summary>A jump reaches a ledge this far up.</summary>
    private const float JumpHeight = 235;
    private const float EdgeRoom = 45;
    private const float Near = 12;
    private const float Doorway = 40;

    /// <summary>Reading three cards.</summary>
    private const int ThinkTicks = 150;

    /// <summary>The ledge it jumps to; it does not change its mind in the air.</summary>
    private DuelLedgeDef? _next;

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
            return GoTo(run, chest.X, chest.Y);
        }

        if (run.Room.CampX is { } fire && !run.Map.State.Rested)
        {
            return GoTo(run, fire, 0);
        }

        if (!run.Map.State.Cleared)
        {
            return GoTo(run, run.Room.Width / 2, 0);
        }

        var exit = NextExit(run);
        return GoTo(run, exit.Side < 0 ? -Doorway : run.Room.Width + Doorway, exit.Y);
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

    /// <summary>Up over one ledge after the other: to a place under or beside the next one, then a jump.</summary>
    private DuelInput GoTo(FirstRun run, float x, float y)
    {
        var hero = run.Sim.Hero;
        if (hero.Y <= y + 1)
        {
            return new DuelInput(hero.Y < y - 1 && hero.OnFloor ? 0 : Toward(hero.X, x), JumpHeld: !hero.OnFloor, DownHeld: hero.Y < y - 1);
        }

        if (hero.OnFloor)
        {
            _next = run.Sim.Space.Ledges
                .Where(ledge => ledge.Y >= y - 1 && ledge.Y < hero.Y - 1 && ledge.Y > hero.Y - JumpHeight)
                .MinBy(ledge => MathF.Abs(ledge.X - x));
        }

        if (_next is not { } next)
        {
            return new DuelInput(Toward(hero.X, x));
        }

        var land = Math.Clamp(hero.X, next.X - (next.Width / 2) + EdgeRoom, next.X + (next.Width / 2) - EdgeRoom);
        var here = run.Sim.Space.Ledges.FirstOrDefault(ledge => ledge.Y == hero.Y && MathF.Abs(ledge.X - hero.X) <= ledge.Width / 2);
        var atEdge = here is not null && (here.Width / 2) - MathF.Abs(hero.X - here.X) < EdgeRoom && Toward(hero.X, land) == MathF.Sign(hero.X - here.X);
        var jump = hero.OnFloor && (atEdge || MathF.Abs(land - hero.X) < Near);
        return new DuelInput(Toward(hero.X, land), JumpPressed: jump, JumpHeld: true);
    }

    private static float Toward(float from, float to) => MathF.Abs(to - from) < Near ? 0 : MathF.Sign(to - from);
}
