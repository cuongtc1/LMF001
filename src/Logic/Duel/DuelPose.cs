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
    /// <summary>How long the clouds of a burst stay on screen after it.</summary>
    public const int BurstTicks = 18;
    private const float ShoveStretch = 0.14f;

    private readonly MonsterPose _body = new(def, 1, phaseTicks);
    private int _age = phaseTicks;

    public void Hit() => _body.Hit();

    public Pose Step(DuelMonster monster)
    {
        _age++;
        var state = monster.State switch
        {
            DuelMonsterState.Attack when monster.Move is { RushSpeed: > 0 } => MonsterState.Attack,
            DuelMonsterState.Broken or DuelMonsterState.Recoil => MonsterState.Dizzy,
            _ => MonsterState.Idle,
        };
        var pose = _body.Step(state, monster.TicksLeft, monster.VelocityX, true, 0, monster.Facing);
        if (monster is { State: DuelMonsterState.Windup, Move: { } move })
        {
            return Windup(pose, monster, move);
        }

        if (monster is { State: DuelMonsterState.Attack or DuelMonsterState.Recover, Move: { RushSpeed: 0 } })
        {
            // a burst: the drawn clouds reach as far as the hit box
            var size = monster.State == DuelMonsterState.Attack || monster.StateTicks < BurstTicks ? BurstSize : 1;
            return pose with { ScaleX = size, ScaleY = size };
        }

        if (monster.State == DuelMonsterState.Shove)
        {
            var left = monster.TicksLeft / (float)Math.Max(1, monster.Def.Posture.ShoveTicks);
            return pose with { ScaleX = pose.ScaleX + (ShoveStretch * left), ScaleY = pose.ScaleY + (ShoveStretch * left) };
        }

        return pose;
    }

    private Pose Windup(Pose pose, DuelMonster monster, DuelMoveDef move)
    {
        if (monster.InCue)
        {
            var cue = 1 - (monster.TicksLeft / (float)move.CueTicks);
            var grown = 1 + move.Swell;
            var dip = CueSquash * MathF.Sin(cue * MathF.PI / 2);
            return new Pose(0, 0, grown * (1 + dip), grown * (1 - dip), -move.Lean * (1 - cue) * monster.Facing);
        }

        var ready = Math.Min(1, monster.StateTicks / (float)LeanInTicks);
        var held = Math.Min(1, monster.StateTicks / (float)(move.WindupTicks - move.CueTicks));
        var shake = MathF.Sin(_age * def.ShakeSpeed) * def.WindupShake * held;
        var size = 1 + (move.Swell * held);
        return new Pose(pose.OffsetX + shake, pose.OffsetY, size, size, -move.Lean * ready * monster.Facing);
    }
}
