using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>A pillar that shoots up from the floor when the fight begins; when it is over its light goes out and it sinks back.</summary>
public partial class GateView : Sprite2D
{
    private const string Shut = "assets/props/first_run/gate_closed.png";
    private const string Open = "assets/props/first_run/gate_open.png";

    /// <summary>Of a pillar with nothing over it.</summary>
    public const float FullHeight = 560;
    private const float Sink = 8;
    private const float RisePerTick = 0.09f;
    private const float FallPerTick = 0.03f;
    private float _up;

    public GateView(Color tint, float height)
    {
        Texture = GameServices.Texture(Shut);
        Scale = Vector2.One * height / Texture.GetHeight();
        Modulate = tint;
        RegionEnabled = true;
        Centered = false;
        Visible = false;
    }

    public void Step(bool shut)
    {
        _up = Mathf.MoveToward(_up, shut ? 1 : 0, shut ? RisePerTick : FallPerTick);
        Visible = _up > 0;
        Texture = GameServices.Texture(shut ? Shut : Open);
        var shown = _up * (2 - _up); // fast at first
        RegionRect = new Rect2(0, 0, Texture.GetWidth(), Texture.GetHeight() * shown);
        Offset = new Vector2(-Texture.GetWidth() / 2f, (Sink / Scale.Y) - RegionRect.Size.Y);
    }
}
