using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>All seeds in the air: in a bubble while they come, bare and spinning once the sword sent them back.</summary>
public partial class PlaySeedView : Node2D
{
    private const float BubbleRoom = 1.5f;
    private const float Wobble = 0.07f;
    private const float PictureShare = 0.8f;
    private const float Spin = 0.5f;
    private static readonly Color Fill = new(0.98f, 0.89f, 1f, 0.42f);
    private static readonly Color Line = new("a3123a");
    private static readonly Color Rim = new("fff4ff");

    private PlaySim _sim = null!;
    private int _tick;

    public PlaySeedView() => ZIndex = GameConstants.PlayerZIndex + 2;

    public void Watch(PlaySim sim) => _sim = sim;

    /// <summary>One tick. Call it only while nothing is frozen.</summary>
    public void Step()
    {
        _tick++;
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var seed in _sim.Seeds)
        {
            var at = new Vector2(seed.X, seed.Y);
            var radius = seed.Def.Radius;
            if (!seed.IsBack)
            {
                var wobble = Wobble * Mathf.Sin((_tick + seed.Id) * 0.4f);
                DrawSetTransform(at, 0, new Vector2(1 + wobble, 1 - wobble));
                DrawCircle(Vector2.Zero, radius * BubbleRoom, Fill, true, -1, true);
                DrawArc(Vector2.Zero, radius * BubbleRoom, 0, Mathf.Tau, 32, Line, 9, true);
                DrawArc(Vector2.Zero, radius * BubbleRoom, 0, Mathf.Tau, 32, Rim, 4, true);
            }

            var picture = GameServices.Texture($"{seed.Folder}/{seed.Def.Image}");
            var scale = seed.Def.Size * PictureShare / picture.GetHeight();
            var turn = seed.IsBack ? _tick * Spin : new Vector2(-seed.VelocityX, -seed.VelocityY).Angle(); // the picture flies to the left
            DrawSetTransform(at, turn, Vector2.One * scale);
            DrawTexture(picture, -picture.GetSize() / 2);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }
}
