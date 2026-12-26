using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Common;

namespace LumiFeast.Game.Gameplay.Duel.Boons;

/// <summary>
/// The small moment after a chest or a campfire: the picture and its rule pop up over Lumi's head and stay with her while
/// she walks on. A dish comes down to her mouth and is gone in three bites, a technique sinks into the sword.
/// </summary>
public partial class BoonMoment : Node2D
{
    private const float Size = 122;
    private const float BiteSize = 0.62f;
    private const int PopTicks = 12;
    private const int WaitTicks = 30;
    private const int BiteTicks = 13;
    private const int Bites = 3;
    private const int SinkTicks = 16;
    private const int RuleTicks = 130;
    private const float PopOver = 1.7f;
    private const float RuleHeight = 415;
    private const float RuleWidth = 800;
    private const int RuleSize = 40;
    private static readonly Vector2 OverHead = new(0, -300);

    /// <summary>In front of her face, a little below it: the eyes stay free.</summary>
    private static readonly Vector2 AtMouth = new(44, -138);
    private static readonly Vector2 InSword = new(0, -110);
    private static readonly Color RuleColor = new("fff2b0");

    private readonly Puffs _puffs;
    private readonly BoonEffects _effects;
    private readonly bool _dish;
    private readonly Sprite2D _picture = new() { Scale = Vector2.Zero };
    private readonly Label _rule;
    private int _age;
    private int _bitten;

    public BoonMoment(string id, Puffs puffs, BoonEffects effects)
    {
        _puffs = puffs;
        _effects = effects;
        _dish = BoonPictures.IsDish(id);
        ZIndex = GameConstants.PlayerZIndex + 3;
        _picture.Texture = BoonPictures.Get(id);
        _picture.Material = _dish ? new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/bites.gdshader") } : null;
        _rule = UiCommon.OutlinedLabel(RuleSize, BoonPictures.Rule(id));
        _rule.HorizontalAlignment = HorizontalAlignment.Center;
        _rule.Position = new Vector2(-RuleWidth / 2, -RuleHeight);
        _rule.Size = new Vector2(RuleWidth, RuleSize);
        _rule.AddThemeColorOverride("font_color", RuleColor);
        AddChild(_rule);
        AddChild(_picture);
    }

    /// <summary>One tick.</summary>
    /// <param name="feet">Where Lumi stands now.</param>
    public void Step(Vector2 feet, int facing)
    {
        _age++;
        Position = feet;
        _rule.Modulate = new Color(1, 1, 1, Mathf.Min(1, (RuleTicks - _age) / 20f));
        if (_age >= RuleTicks)
        {
            QueueFree();
            return;
        }

        var down = _age - WaitTicks;
        if (_dish && _bitten <= Bites)
        {
            Eat(down, facing);
        }
        else if (!_dish)
        {
            Sink(down / (float)SinkTicks);
        }
    }

    /// <summary>Past its size and back.</summary>
    private float Pop()
    {
        var share = Mathf.Min(1, _age / (float)PopTicks) - 1;
        return 1 + ((PopOver + 1) * share * share * share) + (PopOver * share * share);
    }

    private void Eat(int eating, int facing)
    {
        var mouth = AtMouth * new Vector2(facing, 1);
        var down = Mathf.SmoothStep(0, 1, Mathf.Clamp(eating / (float)BiteTicks, 0, 1));
        var since = eating % BiteTicks;
        if (eating > 0 && since == 0)
        {
            _bitten++;
            AudioService.Play(SoundIds.Bite);
            _puffs.Blow(Position + mouth, new Vector2(facing * 90, -240), 1, 5, 6, 22, Puffs.Dust);
            ((ShaderMaterial)_picture.Material).SetShaderParameter("bites", _bitten);
            if (_bitten > Bites)
            {
                _picture.Visible = false;
                _effects.Hearts(Position + OverHead + new Vector2(0, 60));
                return;
            }
        }

        // every bite tugs at the bowl
        var tug = _bitten > 0 ? Mathf.Max(0, 1 - (since / 7f)) : 0;
        _picture.Position = OverHead.Lerp(mouth, down) - new Vector2(facing * 10 * tug, 0);
        _picture.Rotation = facing * 0.16f * tug;
        SetSize(Pop() * Mathf.Lerp(1, BiteSize, down) * (1 - (0.1f * tug)));
    }

    private void Sink(float share)
    {
        var fall = Mathf.Clamp(share, 0, 1) * Mathf.Clamp(share, 0, 1);
        _picture.Position = OverHead.Lerp(InSword, fall);
        if (_picture.Visible && share >= 1)
        {
            _picture.Visible = false;
            _effects.Ring(Position + InSword, 130, BoonEffects.Gold);
        }

        SetSize(Pop() * (1 - fall));
    }

    private void SetSize(float size) => _picture.Scale = Vector2.One * Size / _picture.Texture.GetWidth() * Mathf.Max(0, size);
}
