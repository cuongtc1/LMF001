using Godot;
using LumiFeast.Logic.Duel.Opening;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>One wall of thorns: it shoots up, shakes when it is hit, falls to pieces, or comes into flower.</summary>
public partial class ThornWallView : Node2D
{
    private const float Height = 500;
    private const float GrowPerTick = 0.055f;
    private const float FadePerTick = 0.02f;
    private const float Shake = 9;
    private const float ShakeFade = 0.85f;
    private const float Sway = 0.012f;

    private readonly ThornWall _wall;
    private readonly FootSprite _sick = new(OpeningArt.ThornWall, Height);
    private readonly FootSprite _well = new(OpeningArt.ThornBloom, Height) { Modulate = Colors.Transparent };
    private float _grown;
    private float _shake;
    private int _tick;

    public ThornWallView(ThornWall wall)
    {
        _wall = wall;
        Position = new Vector2(wall.Def.X, wall.Def.Y + 8);
        _grown = wall.State == ThornWallState.Seed ? 0 : 1;
        AddChild(_sick);
        AddChild(_well);
    }

    public ThornWall Wall => _wall;

    public void Hit() => _shake = Shake;

    public void Step()
    {
        _tick++;
        _shake *= ShakeFade;
        Visible = _wall.State is ThornWallState.Standing or ThornWallState.Bloom;
        _grown = Mathf.MoveToward(_grown, Visible ? 1 : 0, Visible ? GrowPerTick : 1);
        var bloom = Mathf.MoveToward(_well.Modulate.A, _wall.State == ThornWallState.Bloom ? 1 : 0, FadePerTick);
        _well.Modulate = new Color(1, 1, 1, bloom);
        _sick.Modulate = new Color(1, 1, 1, Mathf.Min(1, (1 - bloom) * 2));
        ZIndex = _wall.State == ThornWallState.Bloom ? -5 : 3; // she runs in front of the flowers
        var over = 1 + (0.18f * Mathf.Sin(_grown * Mathf.Pi)); // a little too high, then back
        Scale = new Vector2(1, _grown * over);
        Rotation = Sway * Mathf.Sin((_tick * 0.05f) + _wall.Def.X);
        _sick.Position = new Vector2(_shake * Mathf.Sin(_tick * 2.2f), 0);
    }
}
