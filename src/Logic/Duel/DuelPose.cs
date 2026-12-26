using LumiFeast.Logic.Data;
using LumiFeast.Logic.Enemies;

namespace LumiFeast.Logic.Duel;

/// <summary>
/// Body language of a duel monster on top of its still pictures. The windup is the important part: the lean arrives
/// early and holds (so a long windup looks "held"), then the cue dips forward just before the attack leaves.
/// </summary>
public sealed class DuelPose(MonsterPoseDef def, int phaseTicks)
{
    private const int LeanInTicks = 12;
    private const float CueSquash = 0.2f;
    private const float BurstSize = 1.15f;
    private const float LandSquash = 0.24f;
    private const float SlamSquash = 0.32f;
    private const int LandTicks = 16;
    private const float EmptySquash = 0.18f;
    private const float EmptyFlutter = 7;
    private const int EmptyTicks = 24;
    private const float ShoveStretch = 0.14f;
    private const float HopStretch = 0.16f;
    private const float HopTilt = 0.22f;
    private const float PantSquash = 0.09f;
    private const float PantSpeed = 0.3f;
    private const int FlipTicks = 12;
    private const float FlipHeight = 90;
    private const float RockSpeed = 0.32f;
    private const float Rock = 0.35f;
    private const float RockCalm = 0.035f;

    /// <summary>Where the middle of the body is, in shares of the picture's height.</summary>
    private const float BodyMiddle = 0.4f;

    private readonly MonsterPose _body = new(def, 1, phaseTicks);
    private int _age = phaseTicks;
    private int _sinceLanding;

    public void Hit() => _body.Hit();

    public Pose Step(DuelMonster monster)
    {
        _age++;
        var state = monster.State switch
        {
            DuelMonsterState.Attack when monster.Move is { RushSpeed: > 0 } => MonsterState.Attack,
            DuelMonsterState.Broken or DuelMonsterState.Recoil or DuelMonsterState.Tired => MonsterState.Dizzy,
            _ => MonsterState.Idle,
        };
        var pose = _body.Step(state, monster.TicksLeft, monster.VelocityX, true, 0, monster.Facing);
        if (monster is { State: DuelMonsterState.Windup, Move: { } move })
        {
            return Windup(pose, monster, move);
        }

        if (monster is { State: DuelMonsterState.Attack or DuelMonsterState.Recover, Move.Stomp: not null })
        {
            _sinceLanding = monster is { State: DuelMonsterState.Attack, StateTicks: 0 } ? 0 : _sinceLanding + 1;
            return Squash(pose, LandSquash * Math.Max(0, 1 - (_sinceLanding / (float)LandTicks)));
        }

        if (monster is { State: DuelMonsterState.Recover, Move.Slam: true })
        {
            return Squash(pose, SlamSquash * Math.Max(0, 1 - (monster.StateTicks / (float)LandTicks)));
        }

        if (monster.State == DuelMonsterState.Hop)
        {
            return Hop(pose, monster, monster.Def.Shy!);
        }

        if (monster.State == DuelMonsterState.Tired)
        {
            return Squash(pose, PantSquash * MathF.Sin(monster.StateTicks * PantSpeed));
        }

        if (monster.State == DuelMonsterState.Toppled)
        {
            return OnItsBack(monster);
        }

        if (monster is { State: DuelMonsterState.Recoil, Move.Breath: not null })
        {
            // like a balloon that lost its air: flat and fluttering, then it finds its shape again
            var empty = Math.Max(0, 1 - (monster.StateTicks / (float)EmptyTicks));
            return Squash(pose with { OffsetX = pose.OffsetX + (MathF.Sin(_age * def.ShakeSpeed) * EmptyFlutter * empty) }, EmptySquash * empty);
        }

        if (monster is { State: DuelMonsterState.Attack, Move: { RushSpeed: 0 } })
        {
            // a burst: the drawn clouds reach as far as the hit box, and stay exactly as long as they hurt
            return pose with { ScaleX = BurstSize, ScaleY = BurstSize };
        }

        if (monster.State == DuelMonsterState.Shove)
        {
            var left = monster.TicksLeft / (float)Math.Max(1, monster.Def.Posture.ShoveTicks);
            return pose with { ScaleX = pose.ScaleX + (ShoveStretch * left), ScaleY = pose.ScaleY + (ShoveStretch * left) };
        }

        return pose;
    }

    private static Pose Squash(Pose pose, float squash) => pose with { ScaleX = pose.ScaleX + squash, ScaleY = pose.ScaleY - squash };

    /// <summary>A duck, then a stretched jump that lands with a squash.</summary>
    private static Pose Hop(Pose pose, DuelMonster monster, DuelShyDef shy)
    {
        if (monster.StateTicks <= shy.SquatTicks)
        {
            return Squash(pose, LandSquash * monster.StateTicks / shy.SquatTicks);
        }

        var share = (monster.StateTicks - shy.SquatTicks) / (float)shy.HopTicks;
        return new Pose(0, -monster.HopHeight, 1 - (HopStretch * MathF.Cos(share * MathF.PI)), 1 + (HopStretch * MathF.Cos(share * MathF.PI)), HopTilt * MathF.Sign(monster.VelocityX) * (1 - (2 * share)));
    }

    /// <summary>Thrown up and over, then rocking on its back; at the end it rolls onto its feet again.</summary>
    private static Pose OnItsBack(DuelMonster monster)
    {
        var height = monster.Def.View.Height;
        var over = Math.Min(1, monster.StateTicks / (float)FlipTicks) * Math.Min(1, monster.TicksLeft / (float)FlipTicks);
        var air = 4 * over * (1 - over) * FlipHeight;
        var rock = MathF.Sin(monster.StateTicks * RockSpeed) * Rock * over * MathF.Exp(-monster.StateTicks * RockCalm);

        // turned about the middle of the body, so the pivot at the feet has to move along
        var turn = (MathF.PI * over * monster.Facing) + rock;
        var middle = height * BodyMiddle;
        return new Pose(-MathF.Sin(turn) * middle, -air - middle + (MathF.Cos(turn) * middle), 1, 1, turn);
    }

    private Pose Windup(Pose pose, DuelMonster monster, DuelMoveDef move)
    {
        if (move.Stomp is { } stomp)
        {
            return Leap(pose, monster, move, stomp);
        }

        var swell = move.Swell * (move.Breath is { } breath ? 1 - (monster.AirLost / (float)breath.Slashes) : 1);
        if (monster.TicksLeft <= move.CueTicks)
        {
            var cue = 1 - (monster.TicksLeft / (float)move.CueTicks);
            var grown = 1 + swell;
            var dip = CueSquash * MathF.Sin(cue * MathF.PI / 2);
            return new Pose(0, 0, grown * (1 + dip), grown * (1 - dip), -move.Lean * (1 - cue) * monster.Facing);
        }

        var ready = Math.Min(1, monster.StateTicks / (float)LeanInTicks);
        var held = Math.Min(1, monster.StateTicks / (float)(move.WindupTicks - move.CueTicks));
        var shake = MathF.Sin(_age * def.ShakeSpeed) * def.WindupShake * held;
        var size = 1 + (swell * held);
        return new Pose(pose.OffsetX + shake, pose.OffsetY, size, size, -move.Lean * ready * monster.Facing);
    }

    /// <summary>A deep crouch, then up and down on the spot.</summary>
    private static Pose Leap(Pose pose, DuelMonster monster, DuelMoveDef move, DuelStompDef stomp)
    {
        if (monster.TicksLeft > stomp.FlightTicks)
        {
            return Squash(pose, LandSquash * monster.StateTicks / (move.WindupTicks - stomp.FlightTicks));
        }

        var flight = 1 - (monster.TicksLeft / (float)stomp.FlightTicks);
        return Squash(Pose.Rest with { OffsetY = -stomp.LeapHeight * 4 * flight * (1 - flight) }, -CueSquash / 2);
    }
}
