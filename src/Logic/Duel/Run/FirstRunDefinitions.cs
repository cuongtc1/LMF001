namespace LumiFeast.Logic.Duel.Run;

public enum RunRoomKind
{
    Start,
    Fight,

    /// <summary>Two ways on, each with a picture of what waits there.</summary>
    Fork,
    Treasure,

    /// <summary>One strong monster; afterwards it comes along.</summary>
    Elite,
    Camp,

    /// <summary>Not on the map until it is found.</summary>
    Secret,
    Boss,
}

/// <summary>The first run (data/duel/first_run.json): rooms next to each other, walked through from the meadow to the boss.</summary>
/// <param name="StartX">Where Lumi stands in the first room, which is the first of the list.</param>
/// <param name="WakeDistance">So far inside a room the gates close and the monsters rise.</param>
/// <param name="WaveDelayTicks">The next monsters come this soon after the last ones.</param>
/// <param name="ClearHeal">Health for a room full of healed monsters: a bad room does not decide the next one.</param>
/// <param name="SpawnGap">No monster rises nearer to Lumi than this.</param>
/// <param name="ReachDistance">A chest opens when she is this near.</param>
/// <param name="EndTicks">Time to watch the end before the result shows.</param>
/// <param name="CheerDistance">She cheers this far beside the last monster.</param>
public sealed record FirstRunDef(
    float StartX,
    float WakeDistance,
    int WaveDelayTicks,
    int ClearHeal,
    float SpawnGap,
    float ReachDistance,
    int EndTicks,
    float CheerDistance,
    RunCampDef Camp,
    IReadOnlyDictionary<string, RunArtDef> Arts,
    IReadOnlyDictionary<string, RunLookDef> Looks,
    IReadOnlyList<RunRoomDef> Rooms)
{
    public RunLookDef LookOf(RunRoomDef room) => Looks[room.Look];

    public RunArtDef ArtOf(RunRoomDef room) => Arts[LookOf(room).Art];
}

/// <param name="Reach">So near to the fire Lumi goes to her place by herself.</param>
/// <param name="Seat">Her place: this far from the fire, on the side she comes from.</param>
/// <param name="Heal">Health from the rest.</param>
/// <param name="ReadTicks">A Z that is still being mashed chooses nothing for this long.</param>
/// <param name="StandTicks">Getting up after the choice.</param>
/// <param name="Lines">How many sentences Orin knows (run.orin.1 and so on).</param>
public sealed record RunCampDef(float Reach, float Seat, int Heal, int ReadTicks, int StandTicks, int Lines);

/// <summary>The pictures of a place. The rules never read this.</summary>
/// <param name="Wall">Between the sky and the floor; null: only the sky.</param>
/// <param name="Floor">The picture Lumi walks on; it repeats over the whole width.</param>
/// <param name="Ledges">The ledge picture whose width fits best is used.</param>
/// <param name="SkyPlace">Where the sky goes, when it is not a picture of the garden.</param>
public sealed record RunArtDef(string Sky, string? Wall, string Floor, IReadOnlyList<RunLedgeArtDef> Ledges, RunPlacingDef? SkyPlace = null, RunPlacingDef? WallPlace = null, bool Arch = true);

/// <param name="Scroll">0 stands still, 1 moves with the floor.</param>
/// <param name="Sink">So far below the floor line the picture ends.</param>
public sealed record RunPlacingDef(float Scale, float Scroll, float Sink);

/// <summary>An hour of the day: a place in another light.</summary>
/// <param name="Glow">Light from the horizon up, with its strength as alpha.</param>
public sealed record RunLookDef(string Art, string SkyTint, string WallTint, string FloorTint, string Glow);

/// <summary>A ledge picture and the line in it that carries feet, in pixels of the picture.</summary>
public sealed record RunLedgeArtDef(string Sprite, float Left, float Right, float Top);

/// <param name="MapX">Column on the small map.</param>
/// <param name="Waves">Fights in this room, one after the other; the x of a monster is its distance from Lumi, forward when positive.</param>
/// <param name="Chest">Holds one dish.</param>
/// <param name="CampX">Where the fire burns.</param>
/// <param name="Rival">Whoever has seen that room cannot enter this one any more, and the other way round.</param>
/// <param name="Friend">The monster that comes along after the fight.</param>
/// <param name="Signs">Boards that teach a key or a colour.</param>
/// <param name="Wake">The fight begins this far inside; without it like everywhere (<see cref="FirstRunDef.WakeDistance"/>).</param>
public sealed record RunRoomDef(
    string Id,
    RunRoomKind Kind,
    int MapX,
    int MapY,
    float Width,
    string Look,
    IReadOnlyList<RunExitDef> Exits,
    IReadOnlyList<DuelLedgeDef>? Ledges = null,
    IReadOnlyList<RunWaveDef>? Waves = null,
    RunPointDef? Chest = null,
    float? CampX = null,
    string? Rival = null,
    string? Friend = null,
    IReadOnlyList<RunSignDef>? Signs = null,
    float? Wake = null)
{
    public RunExitDef? ExitTo(string room) => Exits.FirstOrDefault(exit => exit.To == room);
}

/// <param name="Side">-1 is the left end of the room, 1 the right one.</param>
/// <param name="Y">Height of the way out: 0 is the floor, up is negative.</param>
/// <param name="Hidden">Nothing points it out.</param>
public sealed record RunExitDef(string To, int Side, float Y = 0, bool Hidden = false);

/// <param name="Left">Comes as soon as only this many monsters are left.</param>
public sealed record RunWaveDef(IReadOnlyList<DuelSpawnDef> Spawns, int Left = 0);

public sealed record RunPointDef(float X, float Y = 0);

/// <param name="Text">A message key.</param>
/// <param name="Color">Of the words, when they are about a colour in the fight.</param>
/// <param name="Picture">The sign over the monster that these words answer, so it is known before anybody reads.</param>
public sealed record RunSignDef(float X, string Text, string? Color = null, string? Picture = null);
