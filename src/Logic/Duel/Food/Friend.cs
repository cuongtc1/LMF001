namespace LumiFeast.Logic.Duel.Food;

public enum FriendState
{
    Eating,
    Follow,
    Windup,
    Rush,

    /// <summary>On its way back behind the hero.</summary>
    Return,
}

/// <summary>A fed monster. It stands behind the hero and does one attack when called; nothing can hurt it.</summary>
public sealed class Friend
{
    private const float TickSeconds = 1f / 60f;
    private const float PlaceSlack = 30;
    private const int MaxRushTicks = 90;

    private readonly FriendRulesDef _rules;
    private readonly DuelMoveDef _move;
    private readonly HashSet<int> _hit = [];
    private float _rushEnd;

    public Friend(int id, DuelMonsterDef monster, FriendDef help, FriendRulesDef rules, float x, int facing)
    {
        Id = id;
        Monster = monster;
        Help = help;
        _rules = rules;
        _move = monster.Moves.First(move => move.Id == help.Move);
        X = x;
        Facing = facing;
    }

    /// <summary>The id it had as a monster.</summary>
    public int Id { get; }

    public DuelMonsterDef Monster { get; }

    public FriendDef Help { get; }

    public FriendState State { get; private set; }

    public int StateTicks { get; private set; }

    public float X { get; private set; }

    public int Facing { get; private set; }

    public bool IsWalking { get; private set; }

    /// <summary>Standing or walking behind the hero.</summary>
    public bool IsReady => State == FriendState.Follow;

    public void Call(DuelMonster target)
    {
        Facing = target.X < X ? -1 : 1;
        _rushEnd = target.X + (Facing * Help.Overrun);
        _hit.Clear();
        Enter(FriendState.Windup);
    }

    /// <param name="place">Where it wants to stand.</param>
    /// <param name="lookAt">The way it looks while it stands.</param>
    /// <returns>The monsters it runs into on this tick.</returns>
    public IReadOnlyList<DuelMonster> Step(float place, int lookAt, IReadOnlyList<DuelMonster> monsters)
    {
        StateTicks++;
        IsWalking = false;
        switch (State)
        {
            case FriendState.Eating when StateTicks >= _rules.EatTicks:
                Enter(FriendState.Follow);
                break;
            case FriendState.Follow:
                Walk(place, lookAt, _rules.WalkSpeed);
                break;
            case FriendState.Return:
                if (Walk(place, lookAt, _rules.ReturnSpeed))
                {
                    Enter(FriendState.Follow);
                }

                break;
            case FriendState.Windup when StateTicks >= _rules.WindupTicks:
                Enter(FriendState.Rush);
                break;
            case FriendState.Rush:
                return Rush(monsters);
        }

        return [];
    }

    private IReadOnlyList<DuelMonster> Rush(IReadOnlyList<DuelMonster> monsters)
    {
        X += Facing * _move.RushSpeed * TickSeconds;
        var box = DuelBox.Attack(X, 0, Facing, _move.Hitbox);
        var hits = monsters.Where(monster => monster.IsAlive && box.Overlaps(monster.Body) && _hit.Add(monster.Id)).ToList();
        if (_move.StopsOnHit && hits.Count > 1)
        {
            hits.RemoveRange(1, hits.Count - 1);
        }

        if ((_move.StopsOnHit && hits.Count > 0) || (X - _rushEnd) * Facing >= 0 || StateTicks >= MaxRushTicks)
        {
            Enter(FriendState.Return);
        }

        return hits;
    }

    /// <returns>True when it is there.</returns>
    private bool Walk(float place, int lookAt, float speed)
    {
        var way = place - X;
        if (MathF.Abs(way) <= PlaceSlack)
        {
            Facing = lookAt;
            return true;
        }

        IsWalking = true;
        Facing = MathF.Sign(way);
        X += Facing * Math.Min(speed * TickSeconds, MathF.Abs(way));
        return false;
    }

    private void Enter(FriendState state)
    {
        State = state;
        StateTicks = 0;
    }
}
