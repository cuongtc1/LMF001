using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Duel;

/// <summary>The combat test "dodge, parry, unleash" (round 95): everything it needs lives in data/duel.</summary>
public sealed record DuelDef(DuelArenaDef Arena, DuelHeroDef Hero, IReadOnlyDictionary<string, DuelMonsterDef> Monsters);

/// <param name="Width">Flat floor length in pixels.</param>
/// <param name="AttackGapTicks">The attacks of two monsters reach the hero at least this far apart, so each can be answered.</param>
/// <param name="ShotGapTicks">The same when one of them is a flying seed.</param>
/// <param name="WaitSpacing">A monster waiting behind another one keeps this distance to it.</param>
/// <param name="GuardAtStart">X parries and blocks from the start. Off: the dash is the only defence (play test 3 compares both).</param>
/// <param name="CameraZoom">1 shows 1920 pixels across.</param>
/// <param name="FaceReach">After going through a monster the hero turns to it when it is at most this far away.</param>
public sealed record DuelArenaDef(
    float Width,
    float GroundY,
    float HeroX,
    int WaveDelayTicks,
    int MaxAttackers,
    int AttackGapTicks,
    int ShotGapTicks,
    float WaitSpacing,
    bool GuardAtStart,
    float FaceReach,
    float CameraZoom,
    IReadOnlyList<DuelWaveDef> Waves);

public sealed record DuelWaveDef(string Title, IReadOnlyList<DuelSpawnDef> Spawns);

/// <param name="Wake">It stands around until the hero is this near, or hits it. 0: it rises out of the ground and comes at once.</param>
public sealed record DuelSpawnDef(string Monster, float X, float Wake = 0);

/// <summary>One fight outside the list of the combat test.</summary>
/// <param name="Width">Flat floor length in pixels.</param>
public sealed record FightDef(IReadOnlyList<DuelSpawnDef> Spawns, float Width);

/// <summary>A ledge the hero jumps up onto from below and drops down from; monsters stay on the floor.</summary>
/// <param name="X">Its middle.</param>
/// <param name="Y">Its top; the floor is 0 and up is negative.</param>
public sealed record DuelLedgeDef(float X, float Y, float Width);

/// <summary>Something solid on the floor or on a ledge. Bodies stop at it, also in the air above it.</summary>
/// <param name="Y">Its foot.</param>
public sealed record DuelWall(float X, float Y, float HalfWidth, float Height);

public sealed record DuelHeroDef(
    int MaxHp,
    int Attack,
    string AttackSet,
    int AttackBufferTicks,
    BodyDef Body,
    MovementDef Movement,
    DuelDodgeDef Dodge,
    DuelGuardDef Guard,
    DuelLoadDef Load,
    DuelHurtDef Hurt,
    DuelTechniquesDef Techniques,
    DuelHeroViewDef View);

/// <param name="SafeFrom">First dash tick that cannot be hit.</param>
/// <param name="SafeTo">Last dash tick that cannot be hit.</param>
/// <param name="CleanHitstopTicks">Freeze when a dash goes through a landing attack.</param>
public sealed record DuelDodgeDef(int BufferTicks, int SafeFrom, int SafeTo, int CleanHitstopTicks);

/// <param name="DamageScale">What a blocked hit still costs.</param>
/// <param name="ShortestTicks">A tap of X still shows a whole guard.</param>
/// <param name="PerfectTicks">A hit in the first ticks after the guard goes up is a parry.</param>
/// <param name="MissTicks">After a missed parry the next guard has no parry window for this long.</param>
/// <param name="BufferTicks">X pressed while the blade is live is remembered this long.</param>
public sealed record DuelGuardDef(float DamageScale, int ShortestTicks, int PerfectTicks, int MissTicks, int BufferTicks, float PushSpeed, int PerfectHitstopTicks, int HitTicks);

/// <summary>What the guard catches from a blue attack goes into the sword.</summary>
/// <param name="CatchTicks">So long under the rain, and the sword is loaded.</param>
/// <param name="KeepTicks">How long the load lasts once the guard is down.</param>
/// <param name="Attack">The big slash that Z does while the sword is loaded.</param>
public sealed record DuelLoadDef(int CatchTicks, int KeepTicks, string Attack);

public sealed record DuelHurtDef(int StunTicks, int SafeTicks, float PushSpeed, float PushDecay, float HopSpeed);

/// <summary>Numbers of the sword techniques; their slashes are attacks like any other (first_sprint, first_counter, first_air).</summary>
/// <param name="AnswerTicks">Z this soon after a clean dodge is the answer cut.</param>
/// <param name="DashCutTicks">Z during a dash or this soon after it is the dash cut.</param>
/// <param name="Bounces">So many hits in the air throw her up again before she has to land.</param>
/// <param name="ChargeAttack">The slash that can be charged.</param>
/// <param name="ChargeFromTick">Z still down at this tick of it: the sword waits up there.</param>
/// <param name="ChargeTicks">Until it is full. It may be held longer.</param>
/// <param name="ChargeDamageScale">Damage of a full one.</param>
/// <param name="ChargePosture">Added by a full one.</param>
public sealed record DuelTechniquesDef(int AnswerTicks, int DashCutTicks, float BounceSpeed, int Bounces, string ChargeAttack, int ChargeFromTick, int ChargeTicks, float ChargeDamageScale, float ChargePosture);

/// <summary>Sprite strips of the stand-in fighter. One clip is a list of frames and how long each one stays.</summary>
/// <param name="PivotX">The x of the feet inside one frame.</param>
public sealed record DuelHeroViewDef(string Folder, int FrameWidth, int FrameHeight, float PivotX, float Scale, IReadOnlyList<DuelClipDef> Clips);

/// <param name="ContactFrame">For slashes: index in <paramref name="Frames"/> of the first picture where the sword touches.</param>
/// <param name="ContactFrames">How many pictures the blade is live for.</param>
public sealed record DuelClipDef(string Id, string File, IReadOnlyList<int> Frames, IReadOnlyList<int> Ticks, bool Loop = false, int ContactFrame = -1, int ContactFrames = 0)
{
    public int TotalTicks => Ticks.Sum();

    public int ContactStart => Ticks.Take(ContactFrame).Sum();

    public int ContactTicks => Ticks.Skip(ContactFrame).Take(ContactFrames).Sum();

    /// <summary>The picture shown at a tick; past the end a looping clip starts again and the others hold the last one.</summary>
    public int FrameAt(int tick)
    {
        var left = Loop ? tick % TotalTicks : Math.Min(tick, TotalTicks - 1);
        for (var i = 0; i < Ticks.Count; i++)
        {
            if (left < Ticks[i])
            {
                return Frames[i];
            }

            left -= Ticks[i];
        }

        return Frames[^1];
    }
}

/// <param name="KeepAway">Between attacks the monster likes to stand this far from the hero.</param>
/// <param name="KnockScale">How much of the knockback of a slash it feels.</param>
/// <param name="Light">A slash with knockback also stops its attack.</param>
public sealed record DuelMonsterDef(
    string Id,
    int MaxHp,
    int Attack,
    BodyDef Body,
    float WalkSpeed,
    float KeepAway,
    int AppearTicks,
    int CooldownMinTicks,
    int CooldownMaxTicks,
    float FlinchPixels,
    DuelPostureDef Posture,
    IReadOnlyList<DuelMoveDef> Moves,
    DuelMonsterViewDef View,
    IReadOnlyList<DuelPhaseDef>? Phases = null,
    DuelShyDef? Shy = null,
    DuelBarkDef? Bark = null,
    float KnockScale = 0,
    bool Light = false,
    DuelWaryDef? Wary = null);

/// <summary>It learns: the same strong slash again too soon meets a monster that waits for it and hits back. An open monster cannot.</summary>
/// <param name="Attack">The slash it remembers.</param>
/// <param name="Ticks">For so long.</param>
/// <param name="AnswerScale">Damage of its answer, as a share of its attack.</param>
public sealed record DuelWaryDef(string Attack, int Ticks, float AnswerScale);

/// <summary>It hops away when the hero comes near, but only so often: then it is tired and gets caught.</summary>
/// <param name="Range">Closer than this scares it.</param>
/// <param name="PanicRange">Closer than this it even forgets the seed in its mouth: nobody gets one from point-blank.</param>
/// <param name="SquatTicks">It ducks before each hop, so a hop can be seen coming.</param>
/// <param name="Hops">So many in a row.</param>
public sealed record DuelShyDef(float Range, float PanicRange, int SquatTicks, int HopTicks, float Distance, float Height, int Hops, int TiredTicks);

/// <summary>Closed from the front: go through it and hit the back.</summary>
/// <param name="FrontScale">What is left of a slash from the front.</param>
/// <param name="TurnTicks">So long the back stays open after the hero went behind it.</param>
public sealed record DuelBarkDef(float FrontScale, int TurnTicks);

/// <summary>A new phase asks a new question, it does not raise the numbers. The start of the fight is phase 0 and is not listed.</summary>
/// <param name="HpShare">The phase starts when health falls to this share.</param>
/// <param name="Opener">Its first attack, so the new question is seen once for sure.</param>
public sealed record DuelPhaseDef(float HpShare, string Opener);

/// <param name="ParryGain">Posture filled by one parry.</param>
/// <param name="DodgeGain">Posture filled by one clean dodge.</param>
/// <param name="FollowUpRecoveryTicks">Recovery after missing a hero who ran away: the monster attacks again at once.</param>
/// <param name="DecayDelayTicks">Without a hit for this long the bar starts to empty.</param>
/// <param name="BreakTicks">How long the broken monster stands still.</param>
/// <param name="BreakDamageScale">Damage taken while broken.</param>
/// <param name="ArmorTicks">After the break nothing fills the bar for this long.</param>
/// <param name="ShoveRange">At the end of the break the hero is pushed away when this close.</param>
/// <param name="RecoilTicks">A parried monster stumbles this long: the opening the parry earns.</param>
public sealed record DuelPostureDef(
    float Max,
    float ParryGain,
    float DodgeGain,
    int FollowUpRecoveryTicks,
    int DecayDelayTicks,
    float DecayPerSecond,
    int BreakTicks,
    float BreakDamageScale,
    int ArmorTicks,
    int ShoveTicks,
    float ShoveRange,
    float ShoveSpeed,
    int RecoilTicks);

/// <param name="Red">Cannot be guarded or parried.</param>
/// <param name="CueTicks">The last part of the windup: the monster flashes and dips. The same length for every move of a monster, and long enough for a human to react.</param>
/// <param name="StopsOnHit">The rush ends when it touches the hero (headbutt) instead of running through (charge).</param>
/// <param name="FollowsUp">When it misses a hero who ran away, the next attack comes at once (never twice in a row).</param>
/// <param name="Lean">How far the body leans back during the windup, in radians.</param>
/// <param name="Swell">How much the body grows during the windup.</param>
/// <param name="FromPhase">Used from this phase of the monster on.</param>
/// <param name="Then">The move that follows at once, with its own windup.</param>
/// <param name="ThenFromPhase">... from this phase on.</param>
/// <param name="Duet">When one monster starts this move, another one of its kind that is free joins in one beat later.</param>
/// <param name="ToppleTicks">Running into a wall or into another monster puts it on its back for this long; 0: it does not care.</param>
/// <param name="RestTicks">Not again before this long after its last use.</param>
public sealed record DuelMoveDef(
    string Id,
    bool Red,
    float MinRange,
    float MaxRange,
    float Weight,
    int WindupTicks,
    int CueTicks,
    int ActiveTicks,
    int RecoveryTicks,
    float RushSpeed,
    bool StopsOnHit,
    bool FollowsUp,
    float DamageMultiplier,
    RectDef Hitbox,
    int HitstopTicks,
    float Lean,
    float Swell,
    string WindupImage,
    string ActiveImage,
    int FromPhase = 0,
    string? Then = null,
    int ThenFromPhase = 0,
    DuelBreathDef? Breath = null,
    DuelStompDef? Stomp = null,
    DuelRainDef? Rain = null,
    DuelShotDef? Shot = null,
    int RestTicks = 0,
    bool Duet = false,
    int ToppleTicks = 0,
    bool Slam = false)
{
    /// <summary>The yellow flash means "dash through me", so only a body that comes flying flashes.</summary>
    public bool Flashes => Stomp is null && Rain is null && Shot is null;

    /// <summary>It asks its own question for a long time: no other attack may come in between.</summary>
    public bool WantsSilence => Red || Rain is not null;
}

/// <summary>A windup that slashes can stop: they let the air out.</summary>
/// <param name="Slashes">So many during the windup, and the attack never comes.</param>
/// <param name="Posture">What the stopped monster loses on top of the slashes.</param>
/// <param name="StumbleTicks">How long it stands there without air.</param>
public sealed record DuelBreathDef(int Slashes, float Posture, int StumbleTicks);

/// <summary>A leap on the spot; the landing sends waves along the floor to both sides. No yellow flash: there is nothing to dash through.</summary>
/// <param name="FlightTicks">The last part of the windup is spent in the air, half of it coming down.</param>
/// <param name="GapTicks">Ticks between two waves: longer than a dash is safe, and so short that a tapped jump toward the monster clears both.</param>
/// <param name="Range">How far a wave runs.</param>
public sealed record DuelStompDef(int FlightTicks, float LeapHeight, int Waves, int GapTicks, float Speed, float Width, float Height, float Range);

/// <summary>
/// A seed in a bubble that flies in a straight line. Bubbles mean "slash" here too: the sword sends it back, faster. A dash
/// gets through, but earns nothing.
/// </summary>
/// <param name="Size">Of the picture; the radius is the part that touches.</param>
/// <param name="CutReach">The sword catches it this much more easily than the body does.</param>
/// <param name="GapTicks">Between two seeds of one attack: as long as from one slash of the combo to the next.</param>
/// <param name="CalmTicks">Only a slash that was not hurried sends it back: so long the sword must have rested before. On a hurried one it bursts.</param>
/// <param name="TiredTicks">The one who spat it and gets it back is dizzy for this long.</param>
public sealed record DuelShotDef(
    string Image,
    float Size,
    float Radius,
    float CutReach,
    float Height,
    int Count,
    int GapTicks,
    float Speed,
    float Range,
    float BackSpeed,
    int BackDamage,
    float BackPosture,
    int TiredTicks,
    int HitstopTicks,
    int CalmTicks = 0);

/// <summary>Drops fall on the whole room while the attack is live. Longer than any dash; only the raised guard keeps dry.</summary>
/// <param name="EveryTicks">An open hero is hurt once per this many ticks, never out of a combo and never to death.</param>
/// <param name="ClosedScale">Damage the monster takes meanwhile: it hides under its own cap.</param>
public sealed record DuelRainDef(int EveryTicks, int Damage, float ClosedScale);

/// <param name="BigBar">Its health is shown large on the screen, so not again under its feet.</param>
/// <param name="Spent">Shown while it recovers from an attack, e.g. fists still in the ground: the open moment.</param>
public sealed record DuelMonsterViewDef(string Folder, float Height, string Idle, string Broken, string Healed, string? Toppled = null, string? Hop = null, string? Spent = null, bool BigBar = false);
