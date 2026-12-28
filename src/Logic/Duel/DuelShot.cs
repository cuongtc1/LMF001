using LumiFeast.Logic.Combat;

namespace LumiFeast.Logic.Duel;

/// <summary>A seed on its way to the hero, or back.</summary>
public sealed class DuelShot
{
    private const float TickSeconds = 1f / 60f;

    private readonly DuelMonster _monster;
    private readonly DuelMoveDef _move;
    private float _travelled;

    public DuelShot(DuelMonster monster)
    {
        _monster = monster;
        _move = monster.Move!;
        Def = _move.Shot!;
        Direction = monster.Facing;
        X = monster.X + (Direction * monster.HalfWidth);
    }

    public DuelShotDef Def { get; }

    /// <summary>Whose it is: the view takes the picture from there.</summary>
    public DuelMonsterDef Monster => _monster.Def;

    public float X { get; private set; }

    public int Direction { get; private set; }

    /// <summary>The sword sent it back; now it looks for a monster.</summary>
    public bool IsBack { get; private set; }

    public bool IsOver { get; private set; }

    private int Damage => DamageCalculator.Compute(_monster.Def.Attack, _move.DamageMultiplier, 0);

    /// <summary>Ticks until it meets a hero who stands still; null when it does not come this way.</summary>
    public int? ContactIn(DuelHero hero)
    {
        var body = hero.Body;
        var space = ((hero.X - X) * Direction) - Def.Radius - ((body.Right - body.Left) / 2);
        return IsBack || space < -(body.Right - body.Left) || space > Def.Range - _travelled ? null : (int)(MathF.Max(0, space) / (Def.Speed * TickSeconds));
    }

    /// <returns>Freeze ticks when it hit something or the sword caught it.</returns>
    public int Step(DuelHero hero, IReadOnlyList<DuelMonster> monsters, float arenaWidth, List<DuelEvent> events)
    {
        if (!IsBack && !_monster.IsAlive)
        {
            IsOver = true; // a healed monster hurts nobody any more
            return 0;
        }

        var step = (IsBack ? Def.BackSpeed : Def.Speed) * TickSeconds;
        X += Direction * step;
        _travelled += step;
        IsOver = _travelled >= Def.Range || X < 0 || X > arenaWidth;
        if (IsBack)
        {
            return HitMonster(monsters, events);
        }

        if (hero.IsCutting(Box(Def.Radius + Def.CutReach)))
        {
            if (hero.CalmBefore < Def.CalmTicks)
            {
                IsOver = true;
                events.Add(new DuelEvent(DuelEventKind.ShotSpilled, X, -Def.Height, 0, _monster.Id));
                hero.TakeHit(Damage, _move.Red, Direction, out _);
                return _move.HitstopTicks;
            }

            IsBack = true;
            IsOver = false;
            _travelled = 0;
            Direction = hero.Facing;
            events.Add(new DuelEvent(DuelEventKind.ShotCut, X, -Def.Height, 0, _monster.Id));
            return Def.HitstopTicks;
        }

        if (!Box(Def.Radius).Overlaps(hero.Body))
        {
            return 0;
        }

        hero.TakeHit(Damage, _move.Red, Direction, out var landed);
        IsOver |= landed;
        return landed ? _move.HitstopTicks : 0;
    }

    private int HitMonster(IReadOnlyList<DuelMonster> monsters, List<DuelEvent> events)
    {
        var target = monsters.FirstOrDefault(monster => monster.IsAlive && Box(Def.Radius).Overlaps(monster.Body));
        if (target is null)
        {
            return 0;
        }

        IsOver = true;
        events.Add(new DuelEvent(DuelEventKind.ShotBack, X, -Def.Height, 0, target.Id));
        target.TakeShotBack(Def, Direction);
        return Def.HitstopTicks;
    }

    private DuelBox Box(float radius) => new(X - radius, -Def.Height - radius, X + radius, -Def.Height + radius);
}
