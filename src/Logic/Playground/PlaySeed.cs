using LumiFeast.Logic.Duel;

namespace LumiFeast.Logic.Playground;

/// <summary>A seed on its way: a danger, a step in the air, and a ball for the sword.</summary>
public sealed class PlaySeed
{
    private const float TickSeconds = 1f / 60f;

    public PlaySeed(int id, PlayMonster from, PlayHero hero)
    {
        Id = id;
        Def = from.Def.Move.Seed!;
        Folder = from.Def.View.Folder;
        Damage = from.Def.Move.Damage;
        X = from.X + (from.Facing * from.Def.Body.Width / 2);
        Y = from.Y - Def.Height;
        var (x, y) = (hero.X - X, hero.Y - (hero.Body.Bottom - hero.Body.Top) / 2 - Y);
        var length = Math.Max(1, MathF.Sqrt((x * x) + (y * y)));
        VelocityX = x / length * from.Def.Move.Speed;
        VelocityY = y / length * from.Def.Move.Speed;
    }

    public int Id { get; }

    public PlaySeedDef Def { get; }

    public string Folder { get; }

    public int Damage { get; }

    public float X { get; private set; }

    public float Y { get; private set; }

    public float VelocityX { get; private set; }

    public float VelocityY { get; private set; }

    public int Ticks { get; private set; }

    /// <summary>The sword sent it back: now it is hers.</summary>
    public bool IsBack { get; private set; }

    public bool IsOver { get; private set; }

    public DuelBox Body => new(X - Def.Radius, Y - Def.Radius, X + Def.Radius, Y + Def.Radius);

    public void Step(float width)
    {
        Ticks++;
        X += VelocityX * TickSeconds;
        Y += VelocityY * TickSeconds;
        IsOver |= Ticks >= Def.Ticks || X < 0 || X > width || Y > 0;
    }

    /// <param name="x">Where it should fly to.</param>
    public void SendBack(float x, float y)
    {
        var length = Math.Max(1, MathF.Sqrt(((x - X) * (x - X)) + ((y - Y) * (y - Y))));
        VelocityX = (x - X) / length * Def.BackSpeed;
        VelocityY = (y - Y) / length * Def.BackSpeed;
        IsBack = true;
        Ticks = 0;
    }

    public void End() => IsOver = true;
}
