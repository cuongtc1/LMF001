using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>A wooden board on a post: one key, a few words, read while running past.</summary>
public partial class SignView : Node2D
{
    private const float Rise = 250;
    private const float BoardHeight = 84;
    private const float Side = 34;
    private const float PostWidth = 20;
    private const float Line = 6;
    private const int FontSize = 38;
    private static readonly Color Wood = new("b9793f");
    private static readonly Color Light = new("d99a58");
    private static readonly Color Ink = new("4a2338");
    private static readonly Color Words = new("fff4dc");

    private readonly Label _label;

    public SignView(RunSignDef sign)
    {
        _label = UiCommon.OutlinedLabel(FontSize, GameServices.Messages.Get(sign.Text));
        _label.AddThemeColorOverride("font_color", sign.Color is null ? Words : new Color(sign.Color));
        AddChild(_label);
    }

    public override void _Ready()
    {
        var size = _label.GetMinimumSize();
        _label.Position = new Vector2(-size.X / 2, -Rise + ((BoardHeight - size.Y) / 2));
    }

    public override void _Draw()
    {
        var width = _label.GetMinimumSize().X + (Side * 2);
        var post = new Rect2(-PostWidth / 2, -Rise + BoardHeight - 4, PostWidth, Rise - BoardHeight + 10);
        DrawRect(post.Grow(Line), Ink);
        DrawRect(post, Wood);
        var board = new Rect2(-width / 2, -Rise, width, BoardHeight);
        DrawStyleBox(new StyleBoxFlat { BgColor = Wood, BorderColor = Ink, AntiAliasing = true, CornerRadiusTopLeft = 14, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 16, BorderWidthTop = 6, BorderWidthBottom = 6, BorderWidthLeft = 6, BorderWidthRight = 6 }, board);
        DrawLine(board.Position + new Vector2(14, 14), board.Position + new Vector2(width - 14, 14), Light, 7);
    }
}
