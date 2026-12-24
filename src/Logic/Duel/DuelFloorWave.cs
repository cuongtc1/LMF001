using LumiFeast.Logic.Combat;

namespace LumiFeast.Logic.Duel;

/// <summary>
/// One low wave on the floor. A jump clears it. A dash gets through one wave, but earns nothing (no posture, no dash
/// back), so the next wave still arrives.
/// </summary>
public sealed class DuelFloorWave
{
    private const float TickSeconds = 1f / 60f;

    private readonly DuelMoveDef _move;
    private readonly DuelStompDef _def;
    private readonly DuelMonster _monster;
    private int _delay;
    private float _travelled;

    /// <param name="order">0 is the first wave of the landing.</param>
    public DuelFloorWave(DuelMonster monster, int direction, int order)
    {
        _monster = monster;
        _move = monster.Move!;
        _def = _move.Stomp!;
        _delay = order * _def.GapTicks;
        Direction = direction;
        X = monster.X + (direction * monster.HalfWidth);
    }

    public float X { get; private set; }

    public int Direction { get; }

    public float Width => _def.Width;

    public float Height => _def.Height;

    /// <summary>0 while it waits for its turn at the feet of the monster, 1 once it runs.</summary>
    public float Risen => 1 - Math.Clamp(_delay / (float)_def.GapTicks, 0, 1);

    public bool IsRunning => _delay <= 0;

    public bool IsOver { get; private set; }

    private DuelBox Box => new(X - (Width / 2), -Height, X + (Width / 2), 0);

    /// <summary>Ticks until it meets a hero who stands still; null when it runs the other way or ends before.</summary>
    public int? ContactIn(DuelHero hero)
    {
        var body = hero.Body;
        var reach = (Width + body.Right - body.Left) / 2;
        var space = (hero.X - X) * Direction;
        return space < -reach || space > _def.Range - _travelled + reach
            ? null
            : _delay + (int)(MathF.Max(0, space - reach) / (_def.Speed * TickSeconds));
    }

    /// <returns>Freeze ticks when it touched the hero. A wave that landed is gone.</returns>
    public int Step(DuelHero hero, float arenaWidth, List<DuelEvent> events)
    {
        if (!_monster.IsAlive)
        {
            IsOver = true; // a healed monster hurts nobody any more
            return 0;
        }

        if (_delay-- > 0)
        {
            return 0;
        }

        var step = _def.Speed * TickSeconds;
        X += Direction * step;
        _travelled += step;
        IsOver = _travelled >= _def.Range || X < 0 || X > arenaWidth;
        if (!Box.Overlaps(hero.Body))
        {
            return 0;
        }

        var damage = DamageCalculator.Compute(_monster.Def.Attack, _move.DamageMultiplier, 0);
        var result = hero.TakeHit(damage, _move.Red, Direction, out var landed);
        if (!landed)
        {
            return 0;
        }

        IsOver = true;
        if (result == GuardResult.Perfect)
        {
            events.Add(new DuelEvent(DuelEventKind.Parried, hero.X, hero.Y));
        }

        return _move.HitstopTicks;
    }
}
