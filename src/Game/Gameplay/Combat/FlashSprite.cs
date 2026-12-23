using Godot;

namespace LumiFeast.Game.Gameplay.Combat;

/// <summary>A sprite that can turn toward one color for a moment, keeping its shape.</summary>
public partial class FlashSprite : Sprite2D
{
    private const string ShaderPath = "res://assets/shaders/flash.gdshader";
    private static readonly StringName ColorParameter = "flash_color";
    private static readonly StringName AmountParameter = "amount";

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>(ShaderPath) };

    public FlashSprite() => Material = _material;

    public void Flash(Color color, float amount)
    {
        _material.SetShaderParameter(ColorParameter, color);
        _material.SetShaderParameter(AmountParameter, amount);
    }
}
