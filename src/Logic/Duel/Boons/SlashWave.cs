namespace LumiFeast.Logic.Duel.Boons;

/// <summary>A slash on its own way along the floor. It cuts every monster it passes once and stops nothing.</summary>
public sealed class SlashWave(DishDef dish, float x, int direction)
{
    private const float TickSeconds = 1f / 60f;

    private readonly SlashWaveDef _def = dish.Wave!;
    private readonly HashSet<int> _hit = [];
    private float _travelled;

    /// <summary>The dish it comes from.</summary>
    public string Dish => dish.Id;

    public float X { get; private set; } = x;

    public int Direction => direction;

    public float Width => _def.Width;

    public float Height => _def.Height;

    /// <summary>0 when it leaves the sword, 1 when it is gone.</summary>
    public float Share => Math.Min(1, _travelled / _def.Range);

    public bool IsOver => _travelled >= _def.Range;

    public void Step(IReadOnlyList<DuelMonster> monsters)
    {
        var step = _def.Speed * TickSeconds;
        X += Direction * step;
        _travelled += step;
        var box = new DuelBox(X - (Width / 2), -Height, X + (Width / 2), 0);
        foreach (var monster in monsters.Where(monster => monster.IsAlive && box.Overlaps(monster.Body) && _hit.Add(monster.Id)))
        {
            monster.TakeSlash(dish.Damage, dish.Posture, Direction, dish.Id);
        }
    }
}
