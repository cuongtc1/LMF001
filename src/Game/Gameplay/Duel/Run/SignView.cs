using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>A wooden board on a post, read while running past: one key with a few words, or a picture of the room behind the next door.</summary>
public partial class SignView : Node2D
{
    private const float Rise = 250;
    private const float Side = 30;
    private const float Edge = 12;
    private const float PostWidth = 22;
    private const float Line = 5;
    private const int FontSize = 38;
    private const float PictureSize = 104;
    private const float WordPictureSize = 72;
    private const int PictureGap = 14;
    private static readonly Color Wood = new("7d4b2e");
    private static readonly Color Light = new("a86a40");
    private static readonly Color Grain = new("673a24");
    private static readonly Color Ink = new("3a1c28");
    private static readonly Color Bright = new("fff4dc");

    private readonly Control _content;
    private readonly float _side;
    private Vector2 _board;

    private SignView(Control content, float side)
    {
        (_content, _side) = (content, side);
        AddChild(content);
    }

    /// <summary>Only now the words know their font and with it their size.</summary>
    public override void _Ready()
    {
        _board = _content.GetCombinedMinimumSize() + new Vector2(_side * 2, Edge * 2);
        _content.Position = new Vector2(_side - (_board.X / 2), Edge - Rise);
    }

    public static SignView Words(RunSignDef sign)
    {
        var label = UiCommon.OutlinedLabel(FontSize, GameServices.Messages.Get(sign.Text));
        label.AddThemeColorOverride("font_color", sign.Color is null ? Bright : new Color(sign.Color));
        if (sign.Picture is null)
        {
            return new SignView(label, Side);
        }

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", PictureGap);
        row.AddChild(new TextureRect { Texture = GameServices.Texture(sign.Picture), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = Vector2.One * WordPictureSize });
        row.AddChild(label);
        return new SignView(row, Side);
    }

    public static SignView Picture(Texture2D picture) => new(
        new TextureRect { Texture = picture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, CustomMinimumSize = Vector2.One * PictureSize, Size = Vector2.One * PictureSize },
        Edge);

    public override void _Draw()
    {
        var board = new Rect2(-_board.X / 2, -Rise, _board);
        var post = new Rect2(-PostWidth / 2, -Rise - 22, PostWidth, Rise + 28);
        DrawRect(post.Grow(Line), Ink);
        DrawRect(post, Grain);
        DrawRect(new Rect2(post.Position, new Vector2(6, post.Size.Y)), Wood);
        DrawStyleBox(new StyleBoxFlat { BgColor = Wood, BorderColor = Ink, AntiAliasing = true, CornerRadiusTopLeft = 14, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 16, BorderWidthTop = 5, BorderWidthBottom = 5, BorderWidthLeft = 5, BorderWidthRight = 5 }, board);
        DrawLine(board.Position + new Vector2(12, 9), board.Position + new Vector2(_board.X - 12, 9), Light, 5);
        foreach (var share in new[] { 0.4f, 0.72f })
        {
            DrawLine(board.Position + new Vector2(14, _board.Y * share), board.Position + new Vector2(_board.X - 14, _board.Y * (share + 0.03f)), Grain, 3);
        }
    }
}
