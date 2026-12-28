using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>A picture that stands on its lower edge at (0, 0). The first one has the given height; the others are drawn in the same measure.</summary>
public partial class FootSprite : Node2D
{
    private readonly Sprite2D _sprite = new() { Centered = false };
    private readonly float _scale;

    public FootSprite(string file, float height)
    {
        _scale = height / GameServices.Texture(file).GetHeight();
        AddChild(_sprite);
        Show(file);
    }

    public bool LooksRight
    {
        set => _sprite.FlipH = value;
    }

    public void Show(string file)
    {
        var texture = GameServices.Texture(file);
        if (_sprite.Texture == texture)
        {
            return;
        }

        _sprite.Texture = texture;
        _sprite.Scale = Vector2.One * _scale;
        _sprite.Position = new Vector2(-texture.GetWidth() * _scale / 2, -texture.GetHeight() * _scale);
    }
}
