using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Draws the seeds in the air: in a bubble while they come ("slash me", like the bubbles of a breath), as a green streak once the sword sent them back.</summary>
public partial class ShotView : Node2D
{
    private const float BubbleRoom = 1.45f;
    private const float BubbleLine = 5;
    private const float Wobble = 0.07f;
    private const float SeedHeight = 0.7f;
    private const int StreakSteps = 7;
    private const float StreakGap = 26;
    private const int TrailTicks = 4;

    /// <summary>The middle of the seed in its picture, which flies to the left and has a trail behind.</summary>
    private static readonly Vector2 SeedMiddle = new(50, 36);

    private static readonly Color Fill = new(0.98f, 0.89f, 1f, 0.42f);
    private static readonly Color Line = new("a3123a");
    private static readonly Color Rim = new("fff4ff");
    private static readonly Color Streak = new("c9f56a");

    private Puffs _puffs = null!;
    private IReadOnlyList<DuelShot> _shots = [];
    private float _groundY;
    private int _tick;

    public void Setup(Puffs puffs)
    {
        _puffs = puffs;
        ZIndex = GameConstants.PlayerZIndex + 2;
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step(DuelSim sim, float groundY)
    {
        _tick++;
        _groundY = groundY;
        foreach (var gone in _shots.Where(shot => shot is { IsOver: true, IsBack: false }))
        {
            _puffs.Blow(At(gone), new Vector2(0, -160), Mathf.Pi, 5, 8, 18, Puffs.Air);
        }

        _shots = [.. sim.Shots];
        if (_tick % TrailTicks == 0)
        {
            foreach (var shot in _shots.Where(shot => !shot.IsBack))
            {
                _puffs.Blow(At(shot), new Vector2(-shot.Direction * 90, -40), 0.6f, 1, 5, 16, Puffs.Air);
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var shot in _shots)
        {
            var at = At(shot);
            var half = shot.Def.Size / 2;
            if (shot.IsBack)
            {
                for (var step = StreakSteps; step > 0; step--)
                {
                    var share = 1 - (step / (float)(StreakSteps + 1));
                    DrawCircle(at - new Vector2(shot.Direction * step * StreakGap, 0), half * share, new Color(Streak, share * 0.6f));
                }
            }
            else
            {
                var wobble = Wobble * Mathf.Sin(_tick * 0.4f);
                DrawSetTransform(at, 0, new Vector2(1 + wobble, 1 - wobble));
                DrawCircle(Vector2.Zero, half * BubbleRoom, Fill);
                DrawArc(Vector2.Zero, half * BubbleRoom, 0, Mathf.Tau, 32, Line, BubbleLine * 1.8f, true);
                DrawArc(Vector2.Zero, half * BubbleRoom, 0, Mathf.Tau, 32, Rim, BubbleLine * 0.7f, true);
                DrawCircle(new Vector2(-0.6f, -0.75f) * half, half * 0.2f, Colors.White);
            }

            var picture = GameServices.Texture($"{shot.Monster.View.Folder}/{shot.Def.Image}");
            var scale = shot.Def.Size * SeedHeight / picture.GetHeight();
            DrawSetTransform(at, 0, new Vector2(-shot.Direction * scale, scale));
            DrawTexture(picture, -SeedMiddle);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }
    }

    private Vector2 At(DuelShot shot) => new(shot.X, _groundY - shot.Def.Height);
}
