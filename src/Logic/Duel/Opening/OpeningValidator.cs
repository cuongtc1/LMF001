using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Logic.Duel.Opening;

/// <summary>Everything the opening names exists, and nothing stands where it cannot be reached.</summary>
public static class OpeningValidator
{
    private const float Height = 205;

    public static void Validate(OpeningDef opening, GameData data)
    {
        Require(opening.Rooms.Select(room => room.Id).ToHashSet().SetEquals(opening.Places.Keys), "opening.places");
        Require(opening.Looks.Values.All(look => opening.Arts.ContainsKey(look.Art)), "opening.looks");
        Require(data.Duel.Monsters.ContainsKey(opening.Thief.Monster), "opening.thief");
        var slashes = data.AttackSet(opening.AttackSet).Attacks.Select(attack => attack.Id).ToHashSet();
        Require(slashes.Contains(SwordTechniques.DashCut) && slashes.Contains(SwordTechniques.AirCut), "opening.attack_set");
        foreach (var room in opening.Rooms)
        {
            var where = $"opening.{room.Id}";
            var place = opening.Places[room.Id];
            Require(opening.Looks.ContainsKey(room.Look), $"{where}.look");
            Require(room.Exits.All(exit => opening.Rooms.FirstOrDefault(other => other.Id == exit.To)?.ExitTo(room.Id)?.Side == -exit.Side), $"{where}.exits");
            Require((place.Groups ?? []).SelectMany(group => group.Spawns).All(spawn => data.Duel.Monsters.ContainsKey(spawn.Monster) && Inside(spawn.X, room)), $"{where}.groups");
            Require((place.Cues ?? []).All(cue => opening.Talks.ContainsKey(cue.Talk) && cue.From < cue.To), $"{where}.cues");
            Require((place.Walls ?? []).All(wall => Inside(wall.X, room) && Carries(room, wall.X, wall.Y)), $"{where}.walls");
            Require(place.HealedLook is null || opening.Looks.ContainsKey(place.HealedLook), $"{where}.healed_look");
            Require((place.Rice ?? []).All(ball => Inside(ball.X, room) && Carries(room, ball.X, ball.Y)), $"{where}.rice");
            Require((room.Ledges ?? []).All(ledge => ledge.Y % Height == 0), $"{where}.ledges");
        }
    }

    private static bool Inside(float x, RunRoomDef room) => x > 0 && x < room.Width;

    private static bool Carries(RunRoomDef room, float x, float y) => y == 0 || (room.Ledges ?? []).Any(ledge => ledge.Y == y && MathF.Abs(ledge.X - x) <= ledge.Width / 2);

    private static void Require(bool condition, string where)
    {
        if (!condition)
        {
            throw new GameDataException(MessageKeys.DataBadValue, where);
        }
    }
}
