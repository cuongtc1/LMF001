namespace LumiFeast.Logic.Duel.Run;

/// <summary>Walking from one room into the next without a cut.</summary>
public static class RunDoors
{
    /// <summary>A side is open where a way leads on from the height the hero is at.</summary>
    public static void Set(DuelSim sim, RunMap map, bool open)
    {
        sim.Space.OpenLeft = open && map.ExitAt(-1, sim.Hero.Y) is not null;
        sim.Space.OpenRight = open && map.ExitAt(1, sim.Hero.Y) is not null;
    }

    /// <summary>Over the threshold: the hero is measured from the corner of the next room from now on.</summary>
    /// <param name="side">The end she left through.</param>
    /// <param name="moved">How far everything that comes along moves.</param>
    public static bool Walk(DuelSim sim, RunMap map, out int side, out float moved)
    {
        var hero = sim.Hero;
        side = hero.X < 0 ? -1 : hero.X > map.Current.Width ? 1 : 0;
        moved = 0;
        if (side == 0 || map.ExitAt(side, hero.Y) is not { } exit)
        {
            return false;
        }

        var (from, to) = (map.Current, map.Room(exit.To));
        var way = to.ExitTo(from.Id)!;
        map.Enter(to);
        moved = side > 0 ? -from.Width : to.Width;
        sim.EnterRoom(to.Width, to.Ledges ?? [], hero.X + moved, MathF.Min(0, hero.Y - exit.Y + way.Y));
        return true;
    }
}
