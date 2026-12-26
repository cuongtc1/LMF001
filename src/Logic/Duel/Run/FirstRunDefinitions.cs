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
/// <param name="SpawnGap">No monster rises nearer to Lumi than this.</param>
/// <param name="ReachDistance">A chest opens when she is this near.</param>
/// <param name="EndTicks">Time to watch the end before the result shows.</param>
public sealed record FirstRunDef(
    float StartX,
    float WakeDistance,
    int WaveDelayTicks,
    float SpawnGap,
    float ReachDistance,
    int EndTicks,
    RunCampDef Camp,
    IReadOnlyDictionary<string, RunLookDef> Looks,
    IReadOnlyList<RunRoomDef> Rooms);

/// <param name="Reach">Lumi sits down when she comes this near.</param>
/// <param name="Heal">Health from the rest.</param>
/// <param name="ReadTicks">A Z that is still being mashed chooses nothing for this long.</param>
/// <param name="StandTicks">Getting up after the choice.</param>
/// <param name="Lines">How many sentences Orin knows (run.orin.1 and so on).</param>
public sealed record RunCampDef(float Reach, int Heal, int ReadTicks, int StandTicks, int Lines);

/// <summary>The pictures of a room. The rules never read this.</summary>
/// <param name="Tint">Colour of everything behind the fighters, so rooms differ in light and bodies stand out.</param>
/// <param name="Floor">The picture Lumi walks on; it repeats over the whole width.</param>
/// <param name="Ledges">The ledge picture whose width fits best is used.</param>
public sealed record RunLookDef(string Tint, IReadOnlyList<RunLayerDef> Back, string Floor, IReadOnlyList<RunLedgeArtDef> Ledges, string? FloorTint = null);

/// <param name="Scroll">0 stands still, 1 moves with the floor.</param>
public sealed record RunLayerDef(string Sprite, float Scroll);

/// <param name="TopInset">Pixels of grass above the line the feet stand on, in the picture at its drawn size.</param>
public sealed record RunLedgeArtDef(string Sprite, float Width, float TopInset);

/// <param name="MapX">Column on the small map.</param>
/// <param name="Waves">Fights in this room, one after the other; the x of a monster is its distance from Lumi, forward when positive.</param>
/// <param name="Chest">Holds one dish.</param>
/// <param name="CampX">Where the fire burns.</param>
/// <param name="Rival">Whoever has seen that room cannot enter this one any more, and the other way round.</param>
/// <param name="Friend">The monster that comes along after the fight.</param>
/// <param name="Props">Decoration and signs.</param>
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
    IReadOnlyList<RunPropDef>? Props = null)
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

/// <param name="Text">A message key: a sign with a few words.</param>
public sealed record RunPropDef(string Sprite, float X, float Height, float Y = 0, string? Text = null, bool Flip = false);
