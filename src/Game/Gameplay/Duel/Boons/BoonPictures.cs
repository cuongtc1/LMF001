using System;
using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Boons;

/// <summary>The small pictures of dishes and sword techniques, by id.</summary>
public static class BoonPictures
{
    public const string EmptyBowl = "bowl";
    private const string Folder = "assets/ui/icons/food";

    public static Texture2D Get(string id) => GameServices.Texture($"{Folder}/{id}.png");

    /// <summary>A small picture that flies in an arc and disappears at the end.</summary>
    public static void Fly(Node2D parent, string id, float size, Vector2 from, Vector2 to, float seconds, float height)
    {
        var texture = Get(id);
        var sprite = new Sprite2D { Texture = texture, Scale = Vector2.One * size / texture.GetWidth(), Position = from, ZIndex = 12 };
        parent.AddChild(sprite);
        var tween = sprite.CreateTween();
        tween.TweenMethod(Callable.From<float>(share => sprite.Position = Arc(from, to, share, height)), 0f, 1f, seconds);
        tween.TweenCallback(Callable.From(sprite.QueueFree));
    }

    public static Vector2 Arc(Vector2 from, Vector2 to, float share, float height) =>
        from.Lerp(to, share) + new Vector2(0, -height * MathF.Sin(share * MathF.PI));
}
