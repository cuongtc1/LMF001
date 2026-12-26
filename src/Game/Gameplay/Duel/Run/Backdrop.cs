using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>
/// The sky and the garden wall behind all rooms. They follow the camera, each at its own speed, and never jump: the next
/// room's light fades in over the last one while Lumi runs.
/// </summary>
public partial class Backdrop : Node2D
{
    private const int Behind = -30;
    private const float FadePerTick = 0.03f;

    /// <summary>The light is strongest here, a little above the floor.</summary>
    private const float GlowBottom = 0.72f;
    private static readonly Vector2 View = new(1720, 1000); // a little more than the camera shows, for shakes

    private static readonly Placing Sky = new(1.03f, 0.1f, 215);
    private static readonly Placing Wall = new(1.12f, 0.5f, 172);

    private readonly List<Picture> _pictures = [];
    private readonly Sprite2D _glow = new() { ZIndex = 1, Centered = false };
    private RunLookDef? _look;

    /// <param name="Scroll">0 stands still, 1 moves with the floor.</param>
    /// <param name="Sink">So far below the floor line the picture ends.</param>
    private sealed record Placing(float Scale, float Scroll, float Sink);

    private sealed record Picture(Sprite2D Sprite, Placing Placing, Color Tint);

    public Backdrop()
    {
        ZIndex = Behind;
        var light = new GradientTexture2D { Width = 4, Height = 128, FillFrom = Vector2.Zero, FillTo = Vector2.Down, Gradient = new Gradient { Offsets = [0, GlowBottom, 1], Colors = [new Color(1, 1, 1, 0), Colors.White, Colors.White] } };
        _glow.Texture = light;
        _glow.Scale = View / light.GetSize();
        AddChild(_glow);
    }

    /// <param name="atOnce">For the first room.</param>
    public void Show(RunLookDef look, RunArtDef art, bool atOnce)
    {
        if (look == _look)
        {
            return;
        }

        _look = look;
        Add(art.Sky, look.SkyTint, Sky, atOnce);
        Add(art.Wall, look.WallTint, Wall, atOnce);
        _glow.Modulate = atOnce ? new Color(look.Glow) : _glow.Modulate;
    }

    /// <param name="camera">Middle of the screen, measured from the floor line of the room.</param>
    /// <param name="way">How far this place is from the start of the run.</param>
    public void Step(Vector2 camera, float groundY, float way)
    {
        _glow.Position = camera - (View / 2);
        _glow.Modulate = _glow.Modulate.Lerp(new Color(_look!.Glow), FadePerTick * 2);
        foreach (var (sprite, placing, tint) in _pictures)
        {
            sprite.Modulate = new Color(tint, Mathf.MoveToward(sprite.Modulate.A, 1, FadePerTick));
            var height = sprite.Texture.GetHeight();
            sprite.RegionRect = new Rect2((camera.X + way) * placing.Scroll / placing.Scale, 0, View.X / placing.Scale, height);
            var bottom = groundY + placing.Sink + ((camera.Y - groundY + (View.Y * 0.27f)) * (1 - placing.Scroll));
            sprite.Position = new Vector2(camera.X - (View.X / 2), bottom - (height * placing.Scale));
        }

        // whatever lies under a sky that is all there can go
        var sky = _pictures.FindLastIndex(picture => picture.Placing == Sky && picture.Sprite.Modulate.A >= 1);
        for (; sky > 0; sky--)
        {
            _pictures[0].Sprite.QueueFree();
            _pictures.RemoveAt(0);
        }
    }

    private void Add(string file, string tint, Placing placing, bool atOnce)
    {
        var sprite = new Sprite2D
        {
            Texture = GameServices.Texture(file),
            Centered = false,
            RegionEnabled = true,
            TextureRepeat = TextureRepeatEnum.Enabled,
            Scale = Vector2.One * placing.Scale,
            Modulate = new Color(tint) with { A = atOnce ? 1 : 0 },
        };
        AddChild(sprite);
        _pictures.Add(new Picture(sprite, placing, new Color(tint)));
    }
}
