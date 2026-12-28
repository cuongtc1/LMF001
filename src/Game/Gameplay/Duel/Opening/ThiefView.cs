using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel.Opening;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>The Raccoon outside of the duel.</summary>
public partial class ThiefView : Node2D
{
    private const float Height = 225;
    private const int StepTicks = 6;
    private const float Bounce = 26;
    private const float FadePerTick = 0.08f;

    private readonly FootSprite _sprite = new(OpeningArt.Raccoon + "idle.png", Height);
    private int _tick;

    public ThiefView()
    {
        ZIndex = GameConstants.PlayerZIndex - 1;
        AddChild(_sprite);
    }

    /// <summary>Over his head.</summary>
    public Vector2 Mouth => Position - new Vector2(0, Height + 10);

    public void Step(OpeningThief thief, bool healed, float groundY)
    {
        _tick++;
        var hidden = thief.Pose == ThiefPose.Hidden;
        Modulate = new Color(1, 1, 1, Mathf.MoveToward(Modulate.A, hidden ? 0 : 1, hidden ? 1 : FadePerTick));
        Visible = Modulate.A > 0;
        Position = new Vector2(thief.X, groundY + thief.Y + 6);
        _sprite.Show(OpeningArt.Raccoon + Picture(thief, healed) + ".png");
        _sprite.LooksRight = thief.Facing > 0;
        var hop = thief.Pose switch
        {
            ThiefPose.Run => Bounce * Mathf.Abs(Mathf.Sin(_tick * Mathf.Pi / (StepTicks * 2))),
            ThiefPose.Laugh or ThiefPose.Wave => Bounce * 0.4f * Mathf.Abs(Mathf.Sin(_tick * 0.16f)),
            _ => 0,
        };
        _sprite.Position = new Vector2(0, -hop);
        _sprite.Scale = new Vector2(1, thief.Pose is ThiefPose.Idle or ThiefPose.Sorry ? 1 + (0.012f * Mathf.Sin(_tick * 0.06f)) : 1);
    }

    private string Picture(OpeningThief thief, bool healed) => thief.Pose switch
    {
        ThiefPose.Sorry => "sorry",
        _ when healed => "wave",
        ThiefPose.Laugh => "laugh",
        ThiefPose.Threat => "windup",
        ThiefPose.Run when thief.HasBox || thief.Facing > 0 => $"run_{_tick / StepTicks % 2}",
        ThiefPose.Run => "windup",
        _ => "idle",
    };
}
