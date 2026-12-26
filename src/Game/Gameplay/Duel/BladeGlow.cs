using Godot;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>A soft blue-white light around the blade, drawn behind the hero: the sword has stored something.</summary>
public partial class BladeGlow : Node2D
{
    private const float Width = 40;
    private const float PulseSpeed = 0.3f;
    private const float From = 0.22f; // the light starts at the cross-guard
    private const float To = 0.86f;
    private const float PastTip = 0.12f;
    private static readonly Color Light = new(0.88f, 0.97f, 1f);
    private static readonly Color Rim = new(0.3f, 0.62f, 1f);

    private Vector2 _hand;
    private Vector2 _tip;
    private float _strength;
    private float _pulse;

    /// <param name="strength">0..1</param>
    public void Step(Vector2 hand, Vector2 tip, float strength)
    {
        (_hand, _tip, _strength) = (hand, tip, strength);
        _pulse += PulseSpeed;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_strength <= 0)
        {
            return;
        }

        var beat = 0.85f + (0.15f * Mathf.Sin(_pulse));
        Halo(Width * (0.6f + (0.4f * _strength)) * beat, Rim, _strength * 0.75f);
        Halo(Width * 0.55f * beat, Light, _strength);
    }

    private void Halo(float width, Color color, float alpha)
    {
        var side = (_tip - _hand).Normalized().Orthogonal() * width;
        var (start, end, point) = (_hand.Lerp(_tip, From), _hand.Lerp(_tip, To), _hand.Lerp(_tip, 1 + PastTip));
        var (light, none) = (new Color(color, alpha), new Color(color, 0));
        foreach (var way in (Vector2[])[side, -side])
        {
            DrawPrimitive([start, end, end + way, start + way], [light, light, none, none], []);
            DrawPrimitive([end, point, end + way], [light, none, none], []);
        }
    }
}
