using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>The picture for a ledge: the one whose own width comes nearest, scaled so its grass carries the feet.</summary>
public static class LedgePicture
{
    /// <param name="layer">For a ledge that hangs in the air.</param>
    /// <param name="rootLayer">For a root that reaches the floor: it comes out of the grass.</param>
    public static Sprite2D Create(DuelLedgeDef ledge, RunArtDef pictures, Color tint, int layer, int rootLayer)
    {
        var art = pictures.Ledges.MinBy(item => Mathf.Abs(Mathf.Log(ledge.Width / (item.Right - item.Left))))!;
        var scale = ledge.Width / (art.Right - art.Left);
        var texture = GameServices.Texture(art.Sprite);
        var grows = ledge.Y + ((texture.GetHeight() - art.Top) * scale) > 0;
        return new Sprite2D
        {
            Texture = texture,
            Centered = false,
            Scale = Vector2.One * scale,
            Position = new Vector2(ledge.X - (ledge.Width / 2) - (art.Left * scale), ledge.Y - (art.Top * scale)),
            Modulate = tint,
            ZIndex = grows ? rootLayer : layer,
        };
    }
}
