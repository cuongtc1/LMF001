using Godot;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Health, and right under it the posture bar that fills up. A broken monster shows how long it stays down.</summary>
public partial class DuelBars : Node2D
{
    private const float MinWidth = 150;
    private const float LightWidth = 100;
    private const float HealthHeight = 10;
    private const float PostureHeight = 12;
    private const float Gap = 5;
    private const float Border = 3;
    private const float NearlyFull = 0.75f;

    private const float MarkWidth = 4;

    private static readonly Color Back = new(0.1f, 0.06f, 0.12f, 0.85f);
    private static readonly Color Health = new("e2506a");
    private static readonly Color Posture = new("ffcf4a");
    private static readonly Color Full = new("ff8a2a");
    private static readonly Color Broken = new("fffbe0");

    private DuelMonster _monster = null!;
    private float _width;

    public void Setup(DuelMonster monster)
    {
        _monster = monster;
        _width = Mathf.Max(monster.Def.Light ? LightWidth : MinWidth, monster.Def.Body.Width);
    }

    public override void _Draw()
    {
        var left = -_width / 2;
        var top = _monster.Def.View.BigBar ? HealthHeight + Gap : 0;
        DrawRect(new Rect2(left - Border, top - Border, _width + (Border * 2), HealthHeight + Gap + PostureHeight - top + (Border * 2)), Back);
        if (top == 0)
        {
            DrawHealth(left);
        }

        // posture grows from the middle to both ends, so it never reads as a second health bar
        var broken = _monster.State == DuelMonsterState.Broken;
        var share = broken ? _monster.TicksLeft / (float)_monster.Def.Posture.BreakTicks : _monster.Posture.Share;
        var color = broken ? Broken : share >= NearlyFull ? Full : Posture;
        DrawRect(new Rect2(-_width * share / 2, HealthHeight + Gap, _width * share, PostureHeight), color);
    }

    private void DrawHealth(float left)
    {
        DrawRect(new Rect2(left, 0, _width * _monster.Health.Current / _monster.Health.Max, HealthHeight), Health);
        foreach (var phase in _monster.Def.Phases ?? [])
        {
            DrawRect(new Rect2(left + (_width * phase.HpShare) - (MarkWidth / 2), 0, MarkWidth, HealthHeight), Back);
        }
    }
}
