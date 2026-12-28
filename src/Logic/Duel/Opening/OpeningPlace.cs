using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Logic.Duel.Opening;

public enum ThornWallState
{
    /// <summary>Not grown yet.</summary>
    Seed,
    Standing,
    Cut,

    /// <summary>The plant is well again: it stands there in flower and lets everybody through.</summary>
    Bloom,
}

/// <summary>One wall of thorns; the fight sees it as a <see cref="DuelWall"/>.</summary>
public sealed class ThornWall(OpeningWallDef def, OpeningThornsDef thorns)
{
    public OpeningWallDef Def { get; } = def;

    public DuelWall Body { get; } = new(def.X, def.Y, thorns.WallHalfWidth, thorns.WallHeight);

    public DuelBox Box => new(Body.X - Body.HalfWidth, Body.Y - Body.Height, Body.X + Body.HalfWidth, Body.Y);

    public ThornWallState State { get; set; } = def.GrowsAt is null ? ThornWallState.Standing : ThornWallState.Seed;

    /// <summary>The last swing that only scratched it, so one swing knocks once.</summary>
    public int ScratchedBy { get; set; } = -1;
}

/// <summary>A room of the opening and what Lumi changed in it. It stays that way when she comes back.</summary>
public sealed class OpeningPlace
{
    private readonly HashSet<DuelSpawnDef> _healed = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<OpeningGroupDef> _called = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<string> _said = [];
    private readonly Dictionary<int, DuelSpawnDef> _alive = [];
    private readonly List<OpeningRiceDef> _held;

    public OpeningPlace(OpeningPlaceDef def, OpeningThornsDef thorns)
    {
        Def = def;
        Walls = [.. (def.Walls ?? []).Select(wall => new ThornWall(wall, thorns))];
        Rice = [.. (def.Rice ?? []).Where(ball => !ball.Falls)];
        _held = [.. (def.Rice ?? []).Where(ball => ball.Falls)];
        Heart = def.Heart;
    }

    public OpeningPlaceDef Def { get; }

    public IReadOnlyList<ThornWall> Walls { get; }

    /// <summary>Still lying there.</summary>
    public List<OpeningRiceDef> Rice { get; }

    public RunPointDef? Heart { get; set; }

    /// <summary>He was here and is gone.</summary>
    public bool ThiefGone { get; set; }

    public bool ShrineUsed { get; set; }

    /// <summary>Patches stopped hurting.</summary>
    public bool Withered { get; private set; }

    /// <summary>Nobody sick is left here.</summary>
    public bool IsHealed(bool knowsCut) => (Def.Groups ?? []).Where(group => knowsCut || !group.AfterCut).All(group => group.Spawns.All(_healed.Contains));

    /// <returns>False when it was said here before.</returns>
    public bool Says(string talk) => _said.Add(talk);

    public bool HasSaid(string talk) => _said.Contains(talk);

    /// <summary>He runs by and loses what falls here.</summary>
    public OpeningRiceDef? Drop(float thiefX)
    {
        var ball = _held.Find(ball => ball.X <= thiefX);
        if (ball is not null)
        {
            _held.Remove(ball);
            Rice.Add(ball);
        }

        return ball;
    }

    /// <summary>She comes in, or starts again after a fall: whoever is not healed is back at his place.</summary>
    public void Enter(bool again)
    {
        _alive.Clear();
        _called.Clear();
        foreach (var wall in Walls.Where(wall => wall.State == ThornWallState.Standing || (again && Def.Chase && wall.State == ThornWallState.Cut)))
        {
            wall.State = wall.Def.GrowsAt is null ? ThornWallState.Standing : ThornWallState.Seed;
        }
    }

    /// <summary>Monsters that have to appear now.</summary>
    /// <param name="heroX">Null: she has just come in, and only those that stand around are there.</param>
    public void Call(DuelSim sim, bool knowsCut, float? heroX)
    {
        foreach (var group in Def.Groups ?? [])
        {
            if (_called.Contains(group) || (group.AfterCut && !knowsCut) || (group.At is { } at && !(heroX >= at)))
            {
                continue;
            }

            _called.Add(group);
            foreach (var spawn in group.Spawns.Where(spawn => !_healed.Contains(spawn)))
            {
                sim.Spawn([spawn]);
                _alive[sim.Monsters[^1].Id] = spawn;
            }
        }
    }

    public void Heal(int monsterId)
    {
        if (_alive.Remove(monsterId, out var spawn))
        {
            _healed.Add(spawn);
        }
    }

    public void Wither()
    {
        Withered = true;
        foreach (var wall in Walls)
        {
            wall.State = wall.State == ThornWallState.Standing ? ThornWallState.Bloom : wall.State;
        }
    }
}
