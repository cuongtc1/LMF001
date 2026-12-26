using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>One of the still pictures of a creature, standing on its feet at (0, 0).</summary>
public partial class StandingSprite : FlashSprite
{
    private readonly Dictionary<string, Texture2D> _pictures = [];

    public StandingSprite() => Centered = false;

    /// <param name="facing">1 looks right; the pictures are drawn looking left.</param>
    public void Show(DuelMonsterViewDef view, string file, int facing)
    {
        if (!_pictures.TryGetValue(file, out var texture))
        {
            texture = GameServices.Texture($"{view.Folder}/{file}");
            _pictures[file] = texture;
        }

        var scale = view.Height / texture.GetHeight();
        Texture = texture;
        Scale = Vector2.One * scale;
        Position = new Vector2(-texture.GetWidth() * scale / 2, -view.Height);
        FlipH = facing > 0;
    }
}
