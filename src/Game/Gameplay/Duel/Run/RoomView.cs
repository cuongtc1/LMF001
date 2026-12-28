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
    private const float FloorScale = 1.04f;

    /// <summary>Pixels of grass above the line the feet stand on.</summary>
    private const float Grass = 12;
    private const float Blend = 420;
    private const int FloorLayer = -7;
    private const int ArchLayer = -6;

    /// <summary>Behind everything of the room below, which fades away in front of it.</summary>
    private const int EarthLayer = -9;
    private const int LedgeLayer = -5;
    private const int ThingLayer = -5;
    private const float FadePerTick = 0.06f;
    private const string Arch = "assets/backgrounds/chapter_01/honey_labyrinth/door.png";
    private const float ArchSink = 10;

    /// <summary>Under a higher way its top would stick out of that floor.</summary>
    private const float LowArch = 0.94f;
    private const string Chest = "assets/props/first_run/chest_closed.png";
    private const string ChestOpen = "assets/props/first_run/chest_open.png";
    private const float ChestWidth = 150;
    private const string IconFolder = "assets/ui/icons/map";
    private const float PostInset = 330;
    private const float FloorThickness = 105;

    /// <summary>What lies under a room that is higher than the last one.</summary>
    private const float EarthDepth = 900;

    /// <summary>How uneven the lower edge of a floor is.</summary>
    private const float RockDepth = 30;
    private const float RockStep = 12;
    private static readonly Color RockLine = new("241c33");

    private readonly RunMap _map;
    private readonly Texture2D _floor;
    private readonly float _phase;
    private readonly List<(GateView Gate, RunRoomDef To)> _gates = [];
    private readonly Earth _earth;
    private readonly Seam _seam;
    private Sprite2D? _chest;

    /// <param name="hangs">It lies higher than the room that is seen now: its floor shows its lower side.</param>
    /// <param name="way">How far the room is from the start of the run: the floor pattern goes on from room to room.</param>
    public RoomView(RunMap map, RunRoomDef room, RunLookDef look, RunArtDef art, float way, bool hangs = false)
    {
        _map = map;
        Room = room;
        _phase = way;
        Modulate = Colors.Transparent;
        TextureRepeat = TextureRepeatEnum.Enabled;
        _floor = GameServices.Texture(art.Floor);
        AddChild(new Floor(this, hangs) { ZIndex = FloorLayer, Modulate = new Color(look.FloorTint) });
        _earth = new Earth(this) { ZIndex = EarthLayer, Modulate = new Color(look.FloorTint) with { A = 0 } };
        AddChild(_earth);
        _seam = new Seam(this) { ZIndex = FloorLayer, Modulate = new Color(look.FloorTint), Visible = false };
        AddChild(_seam);
        foreach (var ledge in room.Ledges ?? [])
        {
            AddLedge(ledge, art, look);
        }

        foreach (var exit in room.Exits)
        {
            AddExit(exit, look, art);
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
            var board = SignView.Words(sign);
            board.Position = new Vector2(sign.X, 0);
            board.ZIndex = ThingLayer;
            AddChild(board);
        }
    }

    public RunRoomDef Room { get; }

    /// <summary>False: it fades away and is gone.</summary>
    public bool Near { get; set; } = true;

    /// <param name="here">Lumi is in this room.</param>
    /// <param name="shut">The gates are. The way to a room whose rival she has seen stays shut.</param>
    /// <param name="mayFade">Not while another room still fades in: together they would show the sky through both.</param>
    public void Step(bool here, bool shut, bool mayFade)
    {
        _seam.Visible = here;
        _earth.Modulate = _earth.Modulate with { A = here ? 1 : Mathf.MoveToward(_earth.Modulate.A, 0, FadePerTick) };
        Modulate = new Color(1, 1, 1, Mathf.MoveToward(Modulate.A, Near || !mayFade ? 1 : 0, FadePerTick));
        if (!Near && Modulate.A <= 0)
        {
            QueueFree();
            return;
        }

        foreach (var (gate, to) in _gates)
        {
            gate.Step(shut || !_map.IsReachable(to));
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

    private void AddLedge(DuelLedgeDef ledge, RunArtDef pictures, RunLookDef look)
    {
        var art = pictures.Ledges.MinBy(item => Mathf.Abs(Mathf.Log(ledge.Width / (item.Right - item.Left))))!;
        var scale = ledge.Width / (art.Right - art.Left);
        var texture = GameServices.Texture(art.Sprite);
        var grows = ledge.Y + ((texture.GetHeight() - art.Top) * scale) > 0; // a root that reaches the floor comes out of the grass
        AddChild(new Sprite2D
        {
            Texture = texture,
            Centered = false,
            Scale = Vector2.One * scale,
            Position = new Vector2(ledge.X - (ledge.Width / 2) - (art.Left * scale), ledge.Y - (art.Top * scale)),
            Modulate = new Color(look.FloorTint),
            ZIndex = grows ? FloorLayer - 1 : LedgeLayer,
        });
    }

    /// <summary>An arch over the way to the right, gates on both sides, and a post with a picture of what waits there when it is worth a choice.</summary>
    private void AddExit(RunExitDef exit, RunLookDef look, RunArtDef art)
    {
        var x = exit.Side < 0 ? 0 : Room.Width;
        if (exit.Hidden)
        {
            return;
        }

        if (exit is { Side: > 0, Y: 0 } && art.Arch)
        {
            var arch = GameServices.Texture(Arch);
            var scale = Room.Exits.Any(other => other.Side == exit.Side && other.Y < 0) ? LowArch : 1;
            AddChild(new Sprite2D { Texture = arch, Scale = Vector2.One * scale, Position = new Vector2(x, ArchSink - (arch.GetHeight() * scale / 2)), Modulate = new Color(look.FloorTint), ZIndex = ArchLayer });
        }

        var to = _map.Room(exit.To);
        if (Room.Waves is not null)
        {
            // under a higher way the pillar ends below that floor, or it would seem to block both
            var roof = Room.Exits.Where(other => other.Side == exit.Side && other.Y < exit.Y).Select(other => exit.Y - other.Y - FloorThickness).DefaultIfEmpty(GateView.FullHeight).Min();
            var gate = new GateView(new Color(look.FloorTint), roof) { Position = new Vector2(x, exit.Y), ZIndex = ThingLayer };
            AddChild(gate);
            _gates.Add((gate, to));
        }

        if (exit.Side > 0 && to.Kind is RunRoomKind.Treasure or RunRoomKind.Elite or RunRoomKind.Boss)
        {
            var post = SignView.Picture(IconOf(to.Kind)!);
            post.Position = new Vector2(x - PostInset, exit.Y);
            post.ZIndex = ThingLayer;
            AddChild(post);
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

    /// <summary>Stone under the floor, darker with every step down; only seen in a room that lies higher than the last one.</summary>
    private sealed partial class Earth(RoomView room) : Node2D
    {
        private static readonly Color Deep = new("221c30");

        public override void _Draw()
        {
            var size = room._floor.GetSize() * FloorScale;
            var top = size.Y - Grass - 1;
            var width = room.Room.Width;
            var bottom = top + (size.Y * 0.55f);
            Vector2[] corners = [new(0, top), new(width, top), new(width, bottom), new(0, bottom)];
            // the stones go on as in a mirror, so they fit to the floor above
            Vector2[] marks = [.. corners.Select(corner => new Vector2((corner.X + room._phase) / size.X, corner.Y > top ? 0.45f : 1))];
            Color[] colors = [Colors.White, Colors.White, Deep, Deep];
            DrawRect(new Rect2(0, bottom, width, EarthDepth), Deep);
            DrawPolygon(corners, colors, marks, room._floor);
        }
    }

    /// <summary>Covers the uneven lower edge of a floor once Lumi stands on it and the earth is there.</summary>
    private sealed partial class Seam(RoomView room) : Node2D
    {
        public override void _Draw()
        {
            var size = room._floor.GetSize() * FloorScale;
            var (top, bottom) = (size.Y - Grass - RockDepth, size.Y - Grass);
            Vector2[] corners = [new(0, top), new(room.Room.Width, top), new(room.Room.Width, bottom), new(0, bottom)];
            DrawPolygon(corners, new[] { Colors.White }, corners.Select(corner => new Vector2((corner.X + room._phase) / size.X, (corner.Y + Grass) / size.Y)).ToArray(), room._floor);
        }
    }

    private sealed partial class Floor(RoomView room, bool hangs) : Node2D
    {
        public override void _Draw()
        {
            Strip(-Blend, 0, new Color(1, 1, 1, 0), Colors.White);
            Strip(0, room.Room.Width, Colors.White, Colors.White);
        }

        /// <summary>Hanging stones instead of a straight cut.</summary>
        private static Vector2[] Rocks(float left, float right, float bottom)
        {
            var points = new List<Vector2>();
            for (var x = left; x < right; x += RockStep)
            {
                var stone = Mathf.Abs(Mathf.Sin((x * 0.021f) + (0.9f * Mathf.Sin(x * 0.0067f))));
                points.Add(new Vector2(x, bottom - RockDepth + (RockDepth * 0.95f * Mathf.Sqrt(stone))));
            }

            points.Add(new Vector2(right, bottom - (RockDepth / 2)));
            return [.. points];
        }

        private void Strip(float left, float right, Color from, Color to)
        {
            var size = room._floor.GetSize() * FloorScale;
            var rocks = hangs ? Rocks(left, right, size.Y - Grass) : [new(left, size.Y - Grass), new(right, size.Y - Grass)];
            Vector2[] corners = [new(left, -Grass), new(right, -Grass), .. rocks.Reverse()];
            Vector2[] marks = [.. corners.Select(corner => new Vector2((corner.X + room._phase) / size.X, (corner.Y + Grass) / size.Y))];
            Color[] colors = [.. corners.Select(corner => from.Lerp(to, (corner.X - left) / (right - left)))];
            DrawPolygon(corners, colors, marks, room._floor);
            if (!hangs)
            {
                return;
            }

            DrawPolylineColors(rocks, rocks.Select(point => RockLine * from.Lerp(to, (point.X - left) / (right - left))).ToArray(), 5, antialiased: true);
        }
    }
}
