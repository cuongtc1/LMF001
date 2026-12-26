using System.Linq;
using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>The pot over the fire, with a warm light on everything around it.</summary>
public partial class CampfireView : Node2D
{
    private const string Folder = "assets/props/first_run/campfire_";
    private const int Pictures = 3;
    private const int PictureTicks = 8;
    private const float Height = 290;
    private const float Sink = 14;
    private const float LightSize = 620;
    private static readonly Color Warm = new(1f, 0.62f, 0.25f, 0.42f);

    private readonly Texture2D[] _pictures = [.. Enumerable.Range(0, Pictures).Select(i => GameServices.Texture($"{Folder}{i}.png"))];
    private readonly Sprite2D _fire = new();
    private readonly Sprite2D _light = new();
    private int _tick;

    public override void _Ready()
    {
        _light.Texture = new GradientTexture2D
        {
            Width = 256,
            Height = 256,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1, 0.5f),
            Gradient = new Gradient { Offsets = [0, 1], Colors = [Warm, Warm with { A = 0 }] },
        };
        _light.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        _light.Position = new Vector2(0, -Height * 0.3f);
        AddChild(_light);
        _fire.Scale = Vector2.One * Height / _pictures[0].GetHeight();
        _fire.Position = new Vector2(0, Sink - (Height / 2));
        AddChild(_fire);
    }

    public override void _PhysicsProcess(double delta)
    {
        _tick++;
        _fire.Texture = _pictures[_tick / PictureTicks % Pictures];
        _light.Scale = Vector2.One * LightSize / 128 * (1 + (0.04f * Mathf.Sin(_tick * 0.19f)) + (0.03f * Mathf.Sin(_tick * 0.47f)));
    }
}
