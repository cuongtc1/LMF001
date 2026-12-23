using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Draws one duel monster: pose pictures, body language, hit flash, red warning, health and posture bars.</summary>
public partial class DuelMonsterView : Node2D
{
    private const float HitFlash = 0.55f;
    private const float FlashFade = 0.09f;
    private const float RedGlow = 0.52f;
    private const float RedPulse = 0.14f;
    private const float CueGlow = 0.58f;
    private const int HealedTicks = 75;
    private const float HopHeight = 60;
    private const float BarGap = 26;
    /// <summary>Above the picture, also when the body swells.</summary>
    private const float WarningRise = 1.25f;

    private static readonly Color Red = new("ff2a3c");
    private static readonly Color CueColor = new("fff2b0");

    private readonly Dictionary<string, Texture2D> _pictures = [];
    private readonly Node2D _body = new();
    private readonly FlashSprite _sprite = new() { Centered = false };
    private readonly DuelBars _bars = new();
    private Label _warning = null!;
    private DuelMonster _monster = null!;
    private DuelPose _pose = null!;
    private float _flash;
    private int _healedTicks;

    public void Setup(DuelMonster monster, MonsterPoseDef pose)
    {
        _monster = monster;
        _pose = new DuelPose(pose, monster.Id * 17);
        AddChild(_body);
        _body.AddChild(_sprite);
        AddChild(_bars);
        _bars.Setup(monster);
        _bars.Position = new Vector2(0, BarGap);
        _warning = UiCommon.OutlinedLabel(72, "!");
        _warning.AddThemeColorOverride("font_color", Red);
        _warning.Position = new Vector2(-12, -(monster.Def.View.Height * WarningRise) - 100);
        _warning.Visible = false;
        AddChild(_warning);
        ShowPicture(monster.Def.View.Idle);
    }

    public void Hit()
    {
        _flash = HitFlash;
        _pose.Hit();
    }

    /// <summary>One tick. Call it only while the fight is not frozen, so a hitstop holds the whole picture.</summary>
    public void Step(float groundY)
    {
        Position = new Vector2(_monster.X, groundY);
        _flash = Mathf.Max(0, _flash - FlashFade);
        if (!_monster.IsAlive)
        {
            StepHealed();
            return;
        }

        var pose = _pose.Step(_monster);
        _body.Position = new Vector2(pose.OffsetX, pose.OffsetY);
        _body.Rotation = pose.Rotation;
        _body.Scale = new Vector2(pose.ScaleX, pose.ScaleY);
        ShowPicture(Picture());
        ShowGlow();
        Modulate = _monster.State == DuelMonsterState.Appear ? new Color(1, 1, 1, _monster.StateTicks / (float)_monster.Def.AppearTicks) : Colors.White;
        _bars.QueueRedraw();
    }

    private void StepHealed()
    {
        // the corruption leaves: a happy hop, then it fades away
        _healedTicks++;
        var share = _healedTicks / (float)HealedTicks;
        ShowPicture(_monster.Def.View.Healed);
        _body.Rotation = 0;
        _body.Scale = Vector2.One;
        _body.Position = new Vector2(0, -HopHeight * Mathf.Abs(Mathf.Sin(share * Mathf.Pi * 2)));
        _sprite.Flash(Colors.White, _flash);
        _bars.Visible = false;
        _warning.Visible = false;
        Modulate = new Color(1, 1, 1, Mathf.Min(1, (1 - share) * 3));
        if (_healedTicks >= HealedTicks)
        {
            QueueFree();
        }
    }

    private string Picture() => _monster.State switch
    {
        DuelMonsterState.Windup => _monster.Move!.WindupImage,
        DuelMonsterState.Attack => _monster.Move!.ActiveImage,
        // the clouds stay a moment longer than they hurt, so the player sees what it was; then out of breath
        DuelMonsterState.Recover when _monster.Move is { RushSpeed: 0 } move => _monster.StateTicks < DuelPose.BurstTicks ? move.ActiveImage : _monster.Def.View.Broken,
        DuelMonsterState.Broken or DuelMonsterState.Recoil => _monster.Def.View.Broken,
        _ => _monster.Def.View.Idle,
    };

    private void ShowGlow()
    {
        var red = _monster is { Move.Red: true, State: DuelMonsterState.Windup or DuelMonsterState.Attack };
        _warning.Visible = red && _monster.State == DuelMonsterState.Windup;
        if (_flash > 0)
        {
            _sprite.Flash(Colors.White, _flash);
        }
        else if (red)
        {
            _sprite.Flash(Red, RedGlow + (RedPulse * Mathf.Sin(_monster.StateTicks * 0.5f)));
        }
        else
        {
            _sprite.Flash(CueColor, _monster.InCue ? CueGlow : 0);
        }
    }

    private void ShowPicture(string file)
    {
        if (!_pictures.TryGetValue(file, out var texture))
        {
            texture = GameServices.Texture($"{_monster.Def.View.Folder}/{file}");
            _pictures[file] = texture;
        }

        var scale = _monster.Def.View.Height / texture.GetHeight();
        _sprite.Texture = texture;
        _sprite.Scale = Vector2.One * scale;
        _sprite.Position = new Vector2(-texture.GetWidth() * scale / 2, -_monster.Def.View.Height);
        _sprite.FlipH = _monster.Facing > 0; // the pictures look left
    }
}
