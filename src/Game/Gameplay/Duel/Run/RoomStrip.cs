using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>
/// The room Lumi is in and the ones beside it. Hers is always drawn from (0, floor line); its neighbours stand beside
/// it, so she walks from room to room without a cut. When she does, everything moves over by the width of a room.
/// </summary>
public partial class RoomStrip(RunMap map, Func<RunRoomDef, RunLookDef> lookOf, Func<RunRoomDef, RunArtDef> artOf, float groundY) : Node2D
{
    private readonly List<RoomView> _rooms = [];

    /// <summary>How far her room is from the start of the run.</summary>
    public float Way { get; private set; }

    /// <summary>Called for every new room, to put more into it.</summary>
    public Action<RoomView> Furnish { get; init; } = _ => { };

    /// <summary>For the first room: everything is there at once.</summary>
    public void Begin()
    {
        FindRooms();
        _rooms.ForEach(room => room.ShowAtOnce());
    }

    /// <summary>She has walked into another room.</summary>
    /// <returns>How far everything on screen has to move.</returns>
    public Vector2 Enter()
    {
        var here = _rooms.FirstOrDefault(room => room.Near && room.Room == map.Current) ?? AddRoom(map.Current, HiddenPlace());
        var shift = new Vector2(0, groundY) - here.Position;
        Way -= shift.X;
        foreach (var room in _rooms)
        {
            room.Position += shift;
        }

        FindRooms();
        return shift;
    }

    /// <summary>A room on screen looks different from now on: the new picture fades in over the old one.</summary>
    public void Renew(RunRoomDef room)
    {
        if (_rooms.FirstOrDefault(view => view.Near && view.Room == room) is not { } old)
        {
            return;
        }

        old.Near = false;
        AddRoom(room, old.Position).Modulate = Colors.Transparent;
    }

    /// <param name="shut">The gates of her room are.</param>
    public void Step(bool shut)
    {
        var mayFade = _rooms.All(room => !room.Near || room.Modulate.A >= 1);
        foreach (var room in _rooms)
        {
            var here = room.Near && room.Room == map.Current;
            room.Step(here, here && shut, mayFade);
        }

        _rooms.RemoveAll(room => room.IsQueuedForDeletion());
    }

    /// <summary>The picture ends at the gates while they are shut, and at the far end of the next room while they are open.</summary>
    public (float Left, float Right) Edges(bool shut)
    {
        var (left, right) = (0f, map.Current.Width);
        if (!shut)
        {
            foreach (var exit in map.OpenExits(map.Current).Where(exit => !exit.Hidden))
            {
                var width = map.Room(exit.To).Width;
                (left, right) = exit.Side < 0 ? (-width, right) : (left, map.Current.Width + width);
            }
        }

        return (left, right);
    }

    /// <summary>A hidden room is not drawn before she is in it: only here its place is found from the room she came from.</summary>
    private Vector2 HiddenPlace()
    {
        var last = _rooms.First(room => room.Near && room.Position == new Vector2(0, groundY));
        return PlaceOf(last, last.Room.ExitTo(map.Current.Id)!);
    }

    /// <summary>Where the room behind this way stands.</summary>
    private Vector2 PlaceOf(RoomView from, RunExitDef exit)
    {
        var to = map.Room(exit.To);
        var back = to.ExitTo(from.Room.Id)!;
        return from.Position + new Vector2(exit.Side > 0 ? from.Room.Width : -to.Width, exit.Y - back.Y);
    }

    /// <summary>The room she is in and the ones beside it; the others fade away.</summary>
    private void FindRooms()
    {
        var here = _rooms.FirstOrDefault(room => room.Near && room.Room == map.Current) ?? AddRoom(map.Current, new Vector2(0, groundY));
        var open = map.OpenExits(map.Current).Where(exit => !exit.Hidden || map.StateOf(map.Room(exit.To)).Visited).ToList();
        // behind a gate that stays shut the garden goes on, unless the other room of the fork stands in the same place
        var ways = open.Concat(map.Current.Exits.Where(exit => !map.IsReachable(map.Room(exit.To)) && !open.Exists(other => (other.Side, other.Y) == (exit.Side, exit.Y)))).ToList();
        foreach (var room in _rooms)
        {
            room.Near = room == here || ways.Any(exit => exit.To == room.Room.Id);
        }

        foreach (var exit in ways.Where(exit => _rooms.All(room => !room.Near || room.Room.Id != exit.To)))
        {
            AddRoom(map.Room(exit.To), PlaceOf(here, exit), hangs: exit.Y < 0).ShowAtOnce();
        }
    }

    private RoomView AddRoom(RunRoomDef room, Vector2 place, bool hangs = false)
    {
        var view = new RoomView(map, room, lookOf(room), artOf(room), Way + place.X, hangs) { Position = place };
        AddChild(view);
        Furnish(view);
        _rooms.Add(view);
        // a floor fades out over the room on its left, so that one has to be drawn first
        _rooms.Sort((a, b) => a.Position.X.CompareTo(b.Position.X));
        for (var i = 0; i < _rooms.Count; i++)
        {
            MoveChild(_rooms[i], i);
        }

        return view;
    }
}
