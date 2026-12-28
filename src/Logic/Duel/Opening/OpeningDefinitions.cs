using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Logic.Duel.Opening;

/// <summary>The first minutes of the story (data/duel/opening.json): rooms like those of the first run, and what stands and happens in them.</summary>
/// <param name="StartX">Where Lumi stands in the first room, which is the first of the list.</param>
/// <param name="AttackSet">Her slashes here.</param>
/// <param name="Reach">A rice ball is picked up this near.</param>
/// <param name="ShrineReach">So near to the shrine she takes what is in it.</param>
/// <param name="HeartHp">Health gained for good.</param>
/// <param name="DownTicks">From the fall until she stands at the start of the room again.</param>
/// <param name="AfterDuelTicks">Time to see the last monster wake up before anybody speaks.</param>
/// <param name="Talks">Scenes and short remarks, by id.</param>
public sealed record OpeningDef(
    float StartX,
    string AttackSet,
    float Reach,
    float ShrineReach,
    int HeartHp,
    int DownTicks,
    int AfterDuelTicks,
    OpeningThornsDef Thorns,
    OpeningChaseDef Chase,
    OpeningThiefDef Thief,
    IReadOnlyDictionary<string, RunArtDef> Arts,
    IReadOnlyDictionary<string, RunLookDef> Looks,
    IReadOnlyList<RunRoomDef> Rooms,
    IReadOnlyDictionary<string, OpeningPlaceDef> Places,
    IReadOnlyDictionary<string, OpeningTalkDef> Talks)
{
    public RunLookDef LookOf(RunRoomDef room) => Looks[room.Look];

    public RunArtDef ArtOf(RunRoomDef room) => Arts[LookOf(room).Art];

    public int RiceTotal => Places.Values.Sum(place => place.Rice?.Count ?? 0);
}

/// <summary>Sick purple thorns. A wall stops everybody and only a slash out of a dash breaks it; a patch on the floor hurts.</summary>
/// <param name="WallHeight">Also of the air over a wall: nobody jumps over it.</param>
/// <param name="PatchHeight">Feet higher than this are over a patch.</param>
/// <param name="Damage">Of a patch.</param>
/// <param name="CutHitstopTicks">Freeze when a wall breaks.</param>
public sealed record OpeningThornsDef(float WallHalfWidth, float WallHeight, float PatchHeight, int Damage, int CutHitstopTicks);

/// <summary>Thorns that grow shut behind her while she runs.</summary>
/// <param name="From">They start when she is this far into the room.</param>
/// <param name="MaxGap">They are never farther behind than this, so they are always near.</param>
/// <param name="Until">They stop when she is this near to the end of the room.</param>
/// <param name="Damage">When they catch her.</param>
/// <param name="FallBack">... and then they lie this far behind her again.</param>
/// <param name="RestTicks">... and rest.</param>
/// <param name="Checkpoint">Who falls after this place starts again from here.</param>
public sealed record OpeningChaseDef(float From, float Speed, float MaxGap, float Until, int Damage, float FallBack, int RestTicks, float Checkpoint);

/// <param name="Monster">What he is in the duel.</param>
/// <param name="Speed">Of his run with the lunch box.</param>
/// <param name="SnatchSpeed">When he comes to get it.</param>
/// <param name="ChaseLead">In the chase he gets this far ahead.</param>
/// <param name="ChaseNear">Never nearer than this.</param>
/// <param name="ChaseWait">So far behind a wall of thorns he stops, laughs at her, and runs when it falls.</param>
/// <param name="Escape">How far he runs before he is out of sight.</param>
/// <param name="TiredPerLoss">Each time she loses to him he starts with this share of his health less, down to <paramref name="TiredMost"/>.</param>
public sealed record OpeningThiefDef(string Monster, float Speed, float SnatchSpeed, float ChaseLead, float ChaseNear, float ChaseWait, float Escape, float TiredPerLoss, float TiredMost);

/// <summary>What is in a room, beside its floor and ledges.</summary>
/// <param name="Music">File name without its ending.</param>
/// <param name="ShrineX">Holds the dash cut. It wakes when every monster of the room is healed.</param>
/// <param name="ThiefSpot">He waits there, laughs and runs.</param>
/// <param name="Chase">Thorns grow behind her here.</param>
/// <param name="NoWayBack">The way she came from is shut.</param>
/// <param name="CutLook">The room looks like this once she knows the dash cut: it has got late.</param>
/// <param name="HealedLook">The room looks like this once the thorns are healed.</param>
public sealed record OpeningPlaceDef(
    string Music,
    IReadOnlyList<OpeningGroupDef>? Groups = null,
    IReadOnlyList<OpeningWallDef>? Walls = null,
    IReadOnlyList<OpeningPatchDef>? Patches = null,
    IReadOnlyList<OpeningRiceDef>? Rice = null,
    RunPointDef? Heart = null,
    float? ShrineX = null,
    float? OrinX = null,
    OpeningThiefSpotDef? ThiefSpot = null,
    IReadOnlyList<OpeningCueDef>? Cues = null,
    bool Chase = false,
    bool NoWayBack = false,
    string? HealedLook = null,
    string? CutLook = null);

/// <param name="Spawns">With a wake distance they stand there from the start; without one they rise out of the ground.</param>
/// <param name="At">They rise when she is this far into the room.</param>
/// <param name="AfterCut">Only once she knows the dash cut.</param>
public sealed record OpeningGroupDef(IReadOnlyList<DuelSpawnDef> Spawns, float? At = null, bool AfterCut = false);

/// <param name="GrowsAt">Not there before she is this far into the room.</param>
/// <param name="Thick">No slash gets through; it opens only when the thorns are healed.</param>
public sealed record OpeningWallDef(float X, float Y = 0, float? GrowsAt = null, bool Thick = false);

public sealed record OpeningPatchDef(float X, float Width);

/// <param name="Falls">The Raccoon still has it and loses it when he runs over this place.</param>
public sealed record OpeningRiceDef(float X, float Y = 0, bool Falls = false);

/// <param name="Flee">He runs when she is this near.</param>
/// <param name="Returns">He is there again when she comes back with the dash cut.</param>
public sealed record OpeningThiefSpotDef(float X, float Y, float Flee, bool Returns = false);

/// <summary>Somebody speaks when she is between two places, once.</summary>
/// <param name="Cut">Only with the dash cut (true) or only without it (false).</param>
public sealed record OpeningCueDef(string Talk, float From, float To, bool? Cut = null);

/// <param name="Hold">Lumi stands still and Z goes on to the next line. Without it she plays on and the lines go by themselves.</param>
public sealed record OpeningTalkDef(bool Hold, IReadOnlyList<OpeningStepDef> Steps);

public enum OpeningAct
{
    None,

    /// <summary>He comes running at her.</summary>
    Snatch,

    /// <summary>He has the lunch box and stops a little way off.</summary>
    Steal,
    Laugh,

    /// <summary>He runs out of sight.</summary>
    Escape,

    /// <summary>The dash cut is hers.</summary>
    Learn,

    /// <summary>He fights.</summary>
    Duel,

    /// <summary>He looks at her and does not laugh any more.</summary>
    Scowl,

    /// <summary>Down on all fours, ready to jump at her.</summary>
    Threat,

    /// <summary>He is well again, and ashamed.</summary>
    Sorry,

    /// <summary>All thorns wither.</summary>
    Wither,
    Sit,

    /// <summary>The Raccoon sits down.</summary>
    Rest,

    /// <summary>The rice balls she saved are shared.</summary>
    Share,

    /// <summary>He walks along to the last place.</summary>
    Follow,
    End,
}

/// <summary>One line, or a moment without words.</summary>
/// <param name="Who">lumi, orin or thief.</param>
/// <param name="Text">A message key; {0} is the number of rice balls she saved.</param>
/// <param name="WalkTo">She walks there by herself.</param>
/// <param name="RiceFrom">Only with at least so many rice balls.</param>
/// <param name="RiceTo">Only with at most so many.</param>
public sealed record OpeningStepDef(int Ticks, string? Who = null, string? Text = null, OpeningAct Act = OpeningAct.None, float? WalkTo = null, int RiceFrom = 0, int RiceTo = 99);
