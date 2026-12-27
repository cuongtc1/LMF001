using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Run;
using LumiFeast.Logic.Duel.Run;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>The tall garden: sky, a far wall that sinks away while she climbs, floor, ledges, lanterns and signs. (0, 0) is the left end of the floor line.</summary>
public partial class GardenView : Node2D
{
    private const float Grass = 12;
    private const float FloorScale = 1.04f;
    private const float FloorBeyond = 1200;
    private const int SkyLayer = -30;
    private const int WallLayer = -28;
    private const int LedgeLayer = -5;
    private const int FloorLayer = -7;
    private const float WallScale = 1.5f;
    private const float WallScroll = 0.55f;
    private const float WallScrollUp = 0.42f;
    private const float WallSink = 90;
    private static readonly Vector2 Screen = new(2000, 1160); // a little more than the camera shows
    private static readonly Color High = new("ffc9b8"); // evening light at the top

    private readonly Sprite2D _sky;
    private readonly Sprite2D _wall;
    private readonly float _height;
    private readonly List<LanternView> _lanterns = [];

    public GardenView(PlaceDef place, RunArtDef art)
    {
        _height = place.Height;
        _sky = new Sprite2D { Texture = GameServices.Texture(art.Sky), ZIndex = SkyLayer };
        _wall = new Sprite2D { Texture = GameServices.Texture(art.Wall), ZIndex = WallLayer, Centered = false, RegionEnabled = true, TextureRepeat = TextureRepeatEnum.Enabled, Scale = Vector2.One * WallScale };
        AddChild(_sky);
        AddChild(_wall);
        AddChild(new Floor(GameServices.Texture(art.Floor), place.Width) { ZIndex = FloorLayer, TextureRepeat = TextureRepeatEnum.Enabled });
        foreach (var ledge in place.Ledges)
        {
            AddChild(LedgePicture.Create(ledge, art, Colors.White, LedgeLayer, FloorLayer - 1));
        }

        foreach (var sign in place.Signs ?? [])
        {
            var board = SignView.Words(sign);
            board.Position = new Vector2(sign.X, 0);
            board.ZIndex = LedgeLayer;
            AddChild(board);
        }

        foreach (var lantern in place.Lanterns)
        {
            Hang(lantern, false);
        }

        if (place.Bell is { } bell)
        {
            Hang(bell, true);
        }
    }

    /// <summary>In the order of the data, the bell last.</summary>
    public IReadOnlyList<LanternView> Lanterns => _lanterns;

    /// <param name="camera">The middle of the screen.</param>
    public void Step(Vector2 camera)
    {
        _lanterns.ForEach(lantern => lantern.Step());
        var up = Mathf.Clamp(-camera.Y / _height, 0, 1);
        var size = _sky.Texture.GetSize();
        _sky.Scale = Vector2.One * Mathf.Max(Screen.X / size.X, Screen.Y * 1.25f / size.Y);
        // the sky is higher than the screen: its lower part is seen from the floor, its upper part from the top
        var spare = (size.Y * _sky.Scale.Y) - Screen.Y;
        _sky.Position = camera + new Vector2(0, (up - 0.5f) * spare);
        _sky.Modulate = Colors.White.Lerp(High, up);
        _wall.Modulate = Colors.White.Lerp(High, up);
        _wall.RegionRect = new Rect2(camera.X * WallScroll / WallScale, 0, Screen.X / WallScale, _wall.Texture.GetHeight());
        var bottom = WallSink + ((camera.Y + 270) * (1 - WallScrollUp));
        _wall.Position = new Vector2(camera.X - (Screen.X / 2), bottom - (_wall.Texture.GetHeight() * WallScale));
    }

    private void Hang(PlayLanternDef def, bool bell)
    {
        var view = new LanternView(def, bell) { Position = new Vector2(def.X, def.Y) };
        _lanterns.Add(view);
        AddChild(view);
    }

    private sealed partial class Floor(Texture2D texture, float width) : Node2D
    {
        private static readonly Color Deep = new("221c30");

        public override void _Draw()
        {
            var size = texture.GetSize() * FloorScale;
            var (left, right) = (-FloorBeyond, width + FloorBeyond);
            Vector2[] corners = [new(left, -Grass), new(right, -Grass), new(right, size.Y - Grass), new(left, size.Y - Grass)];
            Vector2[] marks = [new(left / size.X, 0), new(right / size.X, 0), new(right / size.X, 1), new(left / size.X, 1)];
            DrawPolygon(corners, new[] { Colors.White }, marks, texture);
            DrawRect(new Rect2(left, size.Y - Grass - 1, right - left, 800), Deep);
        }
    }
}
