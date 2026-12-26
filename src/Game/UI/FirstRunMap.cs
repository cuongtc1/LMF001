using System.Linq;
using Godot;
using LumiFeast.Game.Gameplay.Duel.Run;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.UI;

/// <summary>The rooms of the first run in the corner: where she is, where she was, and what comes next. No words.</summary>
public partial class FirstRunMap : CanvasLayer
{
    private const float Right = 52;
    private const float Top = 100;
    private const float Column = 62;
    private const float Row = 58;
    private const float IconSize = 44;
    private const float HereSize = 60;
    private const float DotSize = 9;
    private const float LineWidth = 5;
    private const float BeatSpeed = 0.09f;
    private static readonly Color Line = new(0.12f, 0.07f, 0.14f, 0.75f);
    private static readonly Color Dot = new("fff4dc");
    private static readonly Color Here = new("ffd84a");
    private static readonly Color Done = new(0.62f, 0.6f, 0.68f, 0.85f);
    private static readonly Color Closed = new(1, 1, 1, 0.25f);

    private readonly Canvas _canvas = new();

    public RunMap Map { get; set; } = null!;

    public override void _Ready()
    {
        AddChild(_canvas);
        _canvas.Draw += Paint;
    }

    public void Step()
    {
        _canvas.Tick++;
        _canvas.QueueRedraw();
    }

    private void Paint()
    {
        var known = Map.Rooms.Where(room => room.Kind != RunRoomKind.Secret || Map.IsKnown(room)).ToList();
        foreach (var room in known)
        {
            foreach (var exit in room.Exits.Where(exit => exit.Side > 0 && known.Any(other => other.Id == exit.To)))
            {
                _canvas.DrawLine(At(room), At(Map.Room(exit.To)), Line, LineWidth, true);
            }
        }

        foreach (var room in known)
        {
            Paint(room);
        }
    }

    private void Paint(RunRoomDef room)
    {
        var at = At(room);
        var here = room == Map.Current;
        var state = Map.StateOf(room);
        var icon = RoomView.IconOf(room.Kind);
        var size = icon is null ? DotSize * 2 : here ? HereSize + (3 * Mathf.Sin(_canvas.Tick * BeatSpeed)) : IconSize;
        if (here)
        {
            _canvas.DrawCircle(at, (size / 2) + 5, Here);
        }

        if (icon is not null)
        {
            var color = !Map.IsReachable(room) && !state.Visited ? Closed : state.Visited && !here ? Done : Colors.White;
            _canvas.DrawTextureRect(icon, new Rect2(at - (Vector2.One * size / 2), Vector2.One * size), false, color);
            return;
        }

        _canvas.DrawCircle(at, DotSize + 4, Line);
        _canvas.DrawCircle(at, DotSize, here || !state.Visited ? Dot : Done);
    }

    private Vector2 At(RunRoomDef room) =>
        new(UiCommon.ScreenWidth - Right - ((Map.Rooms.Max(other => other.MapX) - room.MapX) * Column), Top + (room.MapY * Row));

    private sealed partial class Canvas : Node2D
    {
        public int Tick { get; set; }
    }
}
