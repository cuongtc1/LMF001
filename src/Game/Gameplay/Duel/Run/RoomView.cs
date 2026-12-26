using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>
/// One room of the first run: floor, ledges, and what stands on them. (0, 0) is the left end of its floor line. The floor
/// runs on a little into the room on its left and fades there, so two rooms never meet in a hard edge.
/// </summary>
public partial class RoomView : Node2D
{
    private const float FloorScale = 1.1f;

    /// <summary>Pixels of grass above the line the feet stand on.</summary>
    private const float Grass = 24;
    private const float Blend = 420;
    private const int FloorLayer = -7;
    private const int ArchLayer = -6;
    private const int ThingLayer = -5;
    private const float FadePerTick = 0.06f;
    private const string Arch = "assets/backgrounds/chapter_01/honey_labyrinth/door.png";
    private const float ArchSink = 10;
    private const string Chest = "assets/props/common/chest.png";
    private const string ChestOpen = "assets/props/common/chest_open.png";
    private const float ChestWidth = 150;
    private const string IconFolder = "assets/ui/icons/map";
    private const float IconSize = 116;
    private const float IconInset = 300;
    private const float IconRise = 265;
    private const float Bob = 7;

    private readonly RunMap _map;
    private readonly Texture2D _floor;
    private readonly float _phase;
    private readonly List<GateView> _gates = [];
    private readonly List<Sprite2D> _icons = [];
    private Sprite2D? _chest;
    private int _tick;

    /// <param name="way">How far the room is from the start of the run: the floor pattern goes on from room to room.</param>
    public RoomView(RunMap map, RunRoomDef room, RunLookDef look, float way)
    {
        _map = map;
        Room = room;
        _phase = way;
        Modulate = Colors.Transparent;
        TextureRepeat = TextureRepeatEnum.Enabled;
        _floor = GameServices.Texture(look.Floor);
        AddChild(new Floor(this) { ZIndex = FloorLayer, Modulate = new Color(look.FloorTint) });
        foreach (var ledge in room.Ledges ?? [])
        {
            AddLedge(ledge, look);
        }

        foreach (var exit in room.Exits)
        {
            AddExit(exit, look);
        }

        if (room.Chest is { } chest)
        {
            _chest = AddThing(Chest, new Vector2(chest.X, chest.Y), ChestWidth);
        }

        if (room.CampX is { } fire)
        {
            AddChild(new CampfireView { Position = new Vector2(fire, 0), ZIndex = ThingLayer });
        }

        foreach (var sign in room.Signs ?? [])
        {
            AddChild(new SignView(sign) { Position = new Vector2(sign.X, 0), ZIndex = ThingLayer });
        }
    }

    public RunRoomDef Room { get; }

    /// <summary>False: it fades away and is gone.</summary>
    public bool Near { get; set; } = true;

    /// <param name="shut">The gates of the room Lumi fights in.</param>
    public void Step(bool shut)
    {
        _tick++;
        Modulate = new Color(1, 1, 1, Mathf.MoveToward(Modulate.A, Near ? 1 : 0, FadePerTick));
        if (!Near && Modulate.A <= 0)
        {
            QueueFree();
            return;
        }

        foreach (var gate in _gates)
        {
            gate.Step(shut);
        }

        for (var i = 0; i < _icons.Count; i++)
        {
            _icons[i].Offset = new Vector2(0, Bob * Mathf.Sin((_tick * 0.06f) + i) / _icons[i].Scale.Y);
        }

        if (_chest is not null && _map.StateOf(Room).ChestOpen)
        {
            var at = Room.Chest!;
            _chest.QueueFree();
            AddThing(ChestOpen, new Vector2(at.X, at.Y), ChestWidth);
            _chest = null;
        }
    }

    public void ShowAtOnce() => Modulate = Colors.White;

    /// <summary>A picture that stands on its feet.</summary>
    private Sprite2D AddThing(string file, Vector2 feet, float width)
    {
        var texture = GameServices.Texture(file);
        var scale = width / texture.GetWidth();
        var sprite = new Sprite2D { Texture = texture, Scale = Vector2.One * scale, Position = feet - new Vector2(0, texture.GetHeight() * scale / 2), ZIndex = ThingLayer };
        AddChild(sprite);
        return sprite;
    }

    private void AddLedge(DuelLedgeDef ledge, RunLookDef look)
    {
        var art = look.Ledges.MinBy(item => Mathf.Abs(Mathf.Log(ledge.Width / (item.Right - item.Left))))!;
        var scale = ledge.Width / (art.Right - art.Left);
        AddChild(new Sprite2D
        {
            Texture = GameServices.Texture(art.Sprite),
            Centered = false,
            Scale = Vector2.One * scale,
            Position = new Vector2(ledge.X - (ledge.Width / 2) - (art.Left * scale), ledge.Y - (art.Top * scale)),
            Modulate = new Color(look.FloorTint),
            ZIndex = FloorLayer,
        });
    }

    /// <summary>An arch over the way to the right, gates on both sides, and a picture of what waits there when it is worth a choice.</summary>
    private void AddExit(RunExitDef exit, RunLookDef look)
    {
        var x = exit.Side < 0 ? 0 : Room.Width;
        if (exit.Hidden)
        {
            return;
        }

        if (exit is { Side: > 0, Y: 0 })
        {
            var arch = GameServices.Texture(Arch);
            AddChild(new Sprite2D { Texture = arch, Position = new Vector2(x, ArchSink - (arch.GetHeight() / 2f)), Modulate = new Color(look.FloorTint), ZIndex = ArchLayer });
        }

        if (Room.Waves is not null)
        {
            var gate = new GateView(new Color(look.FloorTint)) { Position = new Vector2(x, exit.Y), ZIndex = ThingLayer };
            AddChild(gate);
            _gates.Add(gate);
        }

        var to = _map.Room(exit.To);
        if (exit.Side > 0 && to.Kind is RunRoomKind.Treasure or RunRoomKind.Elite or RunRoomKind.Boss)
        {
            var picture = IconOf(to.Kind)!;
            var icon = new Sprite2D { Texture = picture, Scale = Vector2.One * IconSize / picture.GetWidth(), Position = new Vector2(x - IconInset, exit.Y - IconRise), ZIndex = ThingLayer };
            AddChild(icon);
            _icons.Add(icon);
        }
    }

    /// <returns>Null for rooms without a picture of their own.</returns>
    public static Texture2D? IconOf(RunRoomKind kind) => kind switch
    {
        RunRoomKind.Fight => GameServices.Texture($"{IconFolder}/fight.png"),
        RunRoomKind.Treasure or RunRoomKind.Secret => GameServices.Texture($"{IconFolder}/treasure.png"),
        RunRoomKind.Elite => GameServices.Texture($"{IconFolder}/elite.png"),
        RunRoomKind.Camp => GameServices.Texture($"{IconFolder}/campfire.png"),
        RunRoomKind.Boss => GameServices.Texture($"{IconFolder}/boss.png"),
        _ => null,
    };

    private sealed partial class Floor(RoomView room) : Node2D
    {
        public override void _Draw()
        {
            Strip(-Blend, 0, new Color(1, 1, 1, 0), Colors.White);
            Strip(0, room.Room.Width, Colors.White, Colors.White);
        }

        private void Strip(float left, float right, Color from, Color to)
        {
            var size = room._floor.GetSize() * FloorScale;
            Vector2[] corners = [new(left, -Grass), new(right, -Grass), new(right, size.Y - Grass), new(left, size.Y - Grass)];
            Vector2[] marks = [.. corners.Select(corner => new Vector2((corner.X + room._phase) / size.X, (corner.Y + Grass) / size.Y))];
            Color[] colors = [from, to, to, from];
            DrawPolygon(corners, colors, marks, room._floor);
        }
    }
}
