using Godot;

namespace LumiFeast.Game.UI;

/// <summary>What somebody says, over the head. It never leaves the screen.</summary>
public partial class SpeechBubble : Node2D
{
    private const int FontSize = 34;
    private const float Side = 30;
    private const float Edge = 18;
    private const float KeySize = 42;
    private const float Tail = 26;
    private const float ScreenEdge = 40;
    private const float MaxWidth = 620;
    private const int PopTicks = 9;
    private static readonly Color Ink = new("3a1c28");

    private readonly Label _label = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Label _next = UiCommon.OutlinedLabel(30, "Z");
    private Color _paper = Colors.White;
    private Vector2 _size;
    private float _mouthX;
    private int _age;
    private string? _text;

    public SpeechBubble()
    {
        ZIndex = 60;
        Visible = false;
        _label.AddThemeFontSizeOverride("font_size", FontSize);
        _label.AddThemeColorOverride("font_color", Ink);
        AddChild(_label);
        AddChild(_next);
    }

    /// <param name="text">Null: silence.</param>
    /// <param name="waits">Z goes on to the next line.</param>
    public void Say(string? text, Color paper, bool waits)
    {
        Visible = text is not null;
        _text = text;
        _paper = paper;
        _age = 0;
        _next.Visible = waits;
        if (text is null)
        {
            return;
        }

        _label.AutowrapMode = TextServer.AutowrapMode.Off;
        _label.Text = text;
        _label.Size = Vector2.Zero;
        var words = _label.GetCombinedMinimumSize();
        if (words.X > MaxWidth)
        {
            // two lines of about the same length
            _label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _label.CustomMinimumSize = new Vector2(Mathf.Max(MaxWidth * 0.6f, (words.X / 2) + 60), 0);
            _label.Size = _label.CustomMinimumSize;
            words = new Vector2(_label.CustomMinimumSize.X, _label.GetMinimumSize().Y);
        }
        else
        {
            _label.CustomMinimumSize = Vector2.Zero;
        }

        _size = words + new Vector2(Side * 2, Edge * 2);
    }

    /// <param name="mouth">Over the head of the speaker.</param>
    /// <param name="middle">Of the screen, in the same measure.</param>
    /// <param name="view">What the camera shows.</param>
    public void Step(Vector2 mouth, Vector2 middle, Vector2 view)
    {
        if (_text is null)
        {
            return;
        }

        _age++;
        var room = (view.X / 2) - (_size.X / 2) - ScreenEdge;
        var x = Mathf.Clamp(mouth.X, middle.X - room, middle.X + room);
        var y = Mathf.Max(mouth.Y - Tail, middle.Y - (view.Y / 2) + _size.Y + ScreenEdge);
        Position = new Vector2(x, y);
        _mouthX = Mathf.Clamp(mouth.X - x, -(_size.X / 2) + 40, (_size.X / 2) - 40);
        var pop = Mathf.Min(1, _age / (float)PopTicks);
        Scale = Vector2.One * (1 + (0.12f * Mathf.Sin(pop * Mathf.Pi))) * Mathf.Lerp(0.6f, 1, pop);
        _label.Position = new Vector2(-(_size.X / 2) + Side, -_size.Y + Edge);
        _label.Size = _size - new Vector2(Side * 2, Edge * 2);
        _next.Position = new Vector2((_size.X / 2) - KeySize + 8, -KeySize + 16);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var box = new Rect2(-_size.X / 2, -_size.Y, _size);
        DrawPolygon([new(_mouthX - 22, -8), new(_mouthX + 22, -8), new(_mouthX, Tail + 2)], [Ink]);
        DrawStyleBox(new StyleBoxFlat { BgColor = _paper, BorderColor = Ink, AntiAliasing = true, CornerRadiusTopLeft = 26, CornerRadiusTopRight = 26, CornerRadiusBottomLeft = 26, CornerRadiusBottomRight = 26, BorderWidthTop = 5, BorderWidthBottom = 5, BorderWidthLeft = 5, BorderWidthRight = 5 }, box);
        if (_next.Visible)
        {
            var dip = 3 * Mathf.Sin(_age * 0.12f);
            DrawStyleBox(new StyleBoxFlat { BgColor = Ink, AntiAliasing = true, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12 }, new Rect2((_size.X / 2) - KeySize + 2, -KeySize + 14 + dip, KeySize, KeySize));
        }

        DrawPolygon([new(_mouthX - 14, -7), new(_mouthX + 14, -7), new(_mouthX, Tail - 8)], [_paper]);
    }
}
