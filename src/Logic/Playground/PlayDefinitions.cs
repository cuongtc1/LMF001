using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Logic.Playground;

/// <summary>
/// The playground (data/playground/playground.json): one tall garden without a goal. It asks one question: is it fun to
/// throw a crowd around and to jump on it?
/// </summary>
public sealed record PlayDef(PlayHeroDef Hero, PlayRulesDef Rules, IReadOnlyList<PlayMonsterDef> Monsters, PlaceDef Garden)
{
    public PlayMonsterDef Monster(string id) => Monsters.First(monster => monster.Id == id);
}

/// <param name="DashCutTicks">So long after a dash Z still starts the dash cut.</param>
/// <param name="ReviveTicks">She lies down for a moment and gets up with full health: nothing is lost here.</param>
public sealed record PlayHeroDef(int MaxHp, int Attack, string AttackSet, int AttackBufferTicks, BodyDef Body, MovementDef Movement, int DashCutTicks, int DashSafeTicks,
    PlayPlungeDef Plunge, PlayHurtDef Hurt, int ReviveTicks);

/// <summary>Down + Z in the air: she falls sword first and bounces off whatever it meets.</summary>
/// <param name="Attack">The slash of <see cref="PlayHeroDef.AttackSet"/>.</param>
/// <param name="Wind">Speed upward for the few ticks before she drops.</param>
/// <param name="AimReach">Something to bounce on this far to the side pulls her over it.</param>
/// <param name="AimSpeed">At most so fast.</param>
/// <param name="SafeTicks">After a bounce.</param>
/// <param name="SeedBounce">Speed upward from a seed; monsters and lanterns bring their own.</param>
/// <param name="Stomp">When there was only the floor.</param>
public sealed record PlayPlungeDef(string Attack, float Wind, float Speed, float AimReach, float AimSpeed, int SafeTicks, float SeedBounce, int HitstopTicks, PlayStompDef Stomp);

/// <summary>The floor shakes and everything near is thrown up; from <paramref name="FullFall"/> pixels up it is the big one.</summary>
/// <param name="ShockFrom">A fall this strong (0 to 1) shakes the floor even when she lands on a head.</param>
public sealed record PlayStompDef(int Damage, float Reach, float FullReach, float Launch, float FullLaunch, float FullFall, int HitstopTicks, float ShockFrom);

public sealed record PlayHurtDef(int StunTicks, int SafeTicks, float PushSpeed, float HopSpeed);

/// <param name="ThrowSpeed">A body faster than this knocks over what it meets.</param>
/// <param name="ThrowDamage">To both.</param>
/// <param name="ThrowKeep">Share of the speed that stays with the thrower; the other one gets <paramref name="ThrowGive"/>.</param>
/// <param name="ThrowLift">Whoever is knocked over leaves the floor at least this fast.</param>
/// <param name="FloorBounce">Share of the fall speed kept on the first landing.</param>
/// <param name="DownTicks">Lying on the back before it gets up.</param>
/// <param name="GoneSpeed">The last hit throws at least this fast, up and away.</param>
/// <param name="GoneTicks">Then it bursts, if it has not met a floor or wall before.</param>
/// <param name="MaxAttackers">At the same time, in the whole garden.</param>
/// <param name="AttackGapTicks">Between the starts of two attacks.</param>
/// <param name="RoomSpeed">Walkers that overlap move apart at most so fast.</param>
/// <param name="RowTicks">Without a hit for so long the row of hits is over.</param>
public sealed record PlayRulesDef(float Gravity, float MaxFallSpeed, float ThrowSpeed, int ThrowDamage, float ThrowKeep, float ThrowGive, float ThrowLift, float WallBounce, float FloorBounce, float FloorBounceFrom,
    float SlideDecay, int DownTicks, float GoneSpeed, int GoneTicks, int MaxAttackers, int AttackGapTicks, float RingDistance, float RingSpacing, float RoomSpeed, int RowTicks);

public enum PlayMoveKind
{
    /// <summary>A short jump at her with the head.</summary>
    Lunge,

    /// <summary>A long run that does not stop at the edge and knocks over its own friends.</summary>
    Charge,

    /// <summary>A seed that flies straight at her.</summary>
    Spit,
}

/// <param name="Bounce">Speed upward she gets from jumping on it.</param>
/// <param name="CarrySpeed">Jumping on it in the middle of its attack also throws her forward this fast.</param>
public sealed record PlayMonsterDef(string Id, int MaxHp, BodyDef Body, float WalkSpeed, float Bounce, float CarrySpeed, int AppearTicks, PlayMoveDef Move, DuelMonsterViewDef View);

/// <param name="Reach">It starts from this far away; <paramref name="ReachUp"/> is the same for the height.</param>
/// <param name="CueTicks">The yellow flash is the end of the windup.</param>
/// <param name="Hop">Speed upward at the start.</param>
/// <param name="Steady">Light slashes hurt it but do not stop the attack; a throw or a jump on its back does.</param>
/// <param name="RestMin">Ticks before it may attack again.</param>
public sealed record PlayMoveDef(PlayMoveKind Kind, int Damage, float Reach, float ReachUp, int WindupTicks, int CueTicks, int ActiveTicks, int RecoverTicks, float Speed, float Hop, int RestMin, int RestMax,
    string WindupImage, string ActiveImage, bool Steady = false, PlaySeedDef? Seed = null);

/// <param name="BackSpeed">After the sword sent it back.</param>
public sealed record PlaySeedDef(string Image, float Size, float Radius, float Height, int Ticks, float BackSpeed, int BackDamage);

/// <param name="Ledges">Same rules as everywhere: up through them, down with the Down key.</param>
/// <param name="Bell">At the top. Nothing depends on it.</param>
public sealed record PlaceDef(float Width, float Height, float StartX, IReadOnlyList<DuelLedgeDef> Ledges, IReadOnlyList<PlayLanternDef> Lanterns, IReadOnlyList<PlayGroupDef> Groups, PlayLanternDef? Bell = null, IReadOnlyList<RunSignDef>? Signs = null);

/// <summary>Hangs in the air and throws her up when she bounces on it.</summary>
public sealed record PlayLanternDef(float X, float Y, float Radius, float Bounce);

/// <param name="X">The middle of the group, on the floor or ledge at or below <paramref name="Y"/>.</param>
/// <param name="ReturnTicks">When all of them are healed the next ones come after this time.</param>
public sealed record PlayGroupDef(string Id, float X, float Y, float Spacing, IReadOnlyList<string> Monsters, int ReturnTicks);
