using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Logic.Duel.Run;

/// <summary>A run that can be finished: every way leads somewhere and back, and everything named exists.</summary>
public static class FirstRunValidator
{
    public static void Validate(FirstRunDef run, DuelDef duel, BoonsDef boons)
    {
        Require(run.Rooms.Count > 0 && run.Rooms.Select(room => room.Id).Distinct().Count() == run.Rooms.Count, "first_run.rooms");
        Require(run.Camp.Lines > 0, "first_run.camp");
        Require(run.Looks.Values.All(look => run.Arts.ContainsKey(look.Art)), "first_run.looks");
        foreach (var room in run.Rooms)
        {
            var where = $"first_run.{room.Id}";
            Require(run.Looks.ContainsKey(room.Look), $"{where}.look");
            Require(room.Width > run.WakeDistance * 2, $"{where}.width");
            Require(room.Exits.All(exit => run.Rooms.FirstOrDefault(other => other.Id == exit.To)?.ExitTo(room.Id)?.Side == -exit.Side), $"{where}.exits");
            Require(room.Rival is null || run.Rooms.Any(other => other.Id == room.Rival && other.Rival == room.Id), $"{where}.rival");
            Require(room.Kind is not (RunRoomKind.Fight or RunRoomKind.Elite or RunRoomKind.Boss) || room.Waves is { Count: > 0 }, $"{where}.waves");
            Require((room.Waves ?? []).SelectMany(wave => wave.Spawns).All(spawn => duel.Monsters.ContainsKey(spawn.Monster)), $"{where}.monsters");
            Require((room.Kind == RunRoomKind.Camp) == room.CampX is not null, $"{where}.camp");
            Require(room.Friend is null || boons.Friends.ContainsKey(room.Friend), $"{where}.friend");
        }

        Require(run.Rooms.Count(room => room.Kind == RunRoomKind.Boss) == 1, "first_run.boss");
    }

    private static void Require(bool condition, string where)
    {
        if (!condition)
        {
            throw new GameDataException(MessageKeys.DataBadValue, where);
        }
    }
}
