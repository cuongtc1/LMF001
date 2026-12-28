namespace LumiFeast.Logic.Duel.Run;

/// <summary>How a bot gets to a place: up over one ledge after the other, to a spot under or beside the next one, then a jump.</summary>
public sealed class LedgeWalker
{
    /// <summary>A jump reaches a ledge this far up.</summary>
    private const float JumpHeight = 235;
    private const float EdgeRoom = 45;
    private const float Near = 12;

    /// <summary>The ledge it jumps to; it does not change its mind in the air.</summary>
    private DuelLedgeDef? _next;

    public DuelInput GoTo(DuelSim sim, float x, float y)
    {
        var hero = sim.Hero;
        if (hero.Y <= y + 1)
        {
            return new DuelInput(hero.Y < y - 1 && hero.OnFloor ? 0 : Toward(hero.X, x), JumpHeld: !hero.OnFloor, DownHeld: hero.Y < y - 1);
        }

        if (hero.OnFloor)
        {
            _next = sim.Space.Ledges
                .Where(ledge => ledge.Y >= y - 1 && ledge.Y < hero.Y - 1 && ledge.Y > hero.Y - JumpHeight)
                .MinBy(ledge => MathF.Abs(ledge.X - x));
        }

        if (_next is not { } next)
        {
            return new DuelInput(Toward(hero.X, x));
        }

        var land = Math.Clamp(hero.X, next.X - (next.Width / 2) + EdgeRoom, next.X + (next.Width / 2) - EdgeRoom);
        var here = sim.Space.Ledges.FirstOrDefault(ledge => ledge.Y == hero.Y && MathF.Abs(ledge.X - hero.X) <= ledge.Width / 2);
        var atEdge = here is not null && (here.Width / 2) - MathF.Abs(hero.X - here.X) < EdgeRoom && Toward(hero.X, land) == MathF.Sign(hero.X - here.X);
        var jump = hero.OnFloor && (atEdge || MathF.Abs(land - hero.X) < Near);
        return new DuelInput(Toward(hero.X, land), JumpPressed: jump, JumpHeld: true);
    }

    public static float Toward(float from, float to) => MathF.Abs(to - from) < Near ? 0 : MathF.Sign(to - from);
}
