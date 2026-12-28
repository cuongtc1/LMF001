namespace LumiFeast.Logic.Duel.Opening;

public enum ThiefPose
{
    Hidden,
    Idle,
    Run,
    Laugh,
    Threat,

    /// <summary>Healed, and ashamed.</summary>
    Sorry,
    Wave,
}

/// <summary>The Raccoon outside of the duel: he runs from place to place and cannot be touched.</summary>
public sealed class OpeningThief
{
    private const float TickSeconds = 1f / 60f;
    private const float FallPerTick = 14;

    private float _goal;
    private float _speed;
    private ThiefPose _then;

    public float X { get; private set; }

    public float Y { get; private set; }

    public int Facing { get; private set; } = -1;

    public ThiefPose Pose { get; private set; }

    public bool HasBox { get; set; }

    public bool IsRunning => Pose == ThiefPose.Run;

    public void Stand(float x, float y, int facing, ThiefPose pose)
    {
        (X, Y, Facing, Pose) = (x, y, facing, pose);
    }

    /// <param name="then">What he does when he is there.</param>
    public void RunTo(float x, float speed, ThiefPose then)
    {
        (_goal, _speed, _then) = (x, speed, then);
        Facing = x < X ? -1 : 1;
        Pose = ThiefPose.Run;
    }

    /// <summary>In the chase: he runs to the place he wants to be at and laughs at her from there. Never back.</summary>
    /// <param name="ground">Where his feet go.</param>
    /// <param name="end">Behind it he is out of sight.</param>
    public void Lead(float x, float nearest, float speed, float ground, float end)
    {
        var from = X;
        X = Math.Max(Math.Min(Math.Max(X, x), X + (speed * TickSeconds)), nearest);
        var runs = X > from;
        Facing = runs ? 1 : -1;
        Pose = X >= end ? ThiefPose.Hidden : runs ? ThiefPose.Run : ThiefPose.Laugh;
        Y += Math.Clamp(ground - Y, -FallPerTick, FallPerTick);
    }

    /// <param name="ground">What is under him; when he leaves a ledge he drops.</param>
    public void Step(float ground)
    {
        if (IsRunning)
        {
            Y = Math.Min(ground, Y + FallPerTick);
        }

        if (!IsRunning || _speed <= 0)
        {
            return;
        }

        var way = _goal - X;
        var step = _speed * TickSeconds;
        X += Math.Clamp(way, -step, step);
        if (MathF.Abs(way) <= step)
        {
            Pose = _then;
            _speed = 0;
            Facing = _then is ThiefPose.Hidden ? Facing : -Facing; // he turns to look back at her
        }
    }
}
