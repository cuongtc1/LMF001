using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Draws the waves on the floor as curling crests, just as wide and high as they hurt. Neither yellow nor red: nothing to dash through, nothing to run from.</summary>
public partial class FloorWaveView : Node2D
{
    private const float Outline = 7;
    private const float TailLength = 1.5f;
    private const int TrailTicks = 3;
    private const float TrailRadius = 9;
    private const int TrailLife = 16;
    private const int EndPuffs = 5;

    private static readonly Color Fill = new("d6b4ff");
    private static readonly Color Foam = new("ffffff");
    private static readonly Color Line = new("4a2370");

    /// <summary>The crest running right, in shares of the wave's width and height; the front stands at 0.5.</summary>
    private static readonly Vector2[] Crest =
    [
        new(-TailLength, 0), new(-0.9f, -0.22f), new(-0.45f, -0.62f), new(-0.05f, -0.95f), new(0.3f, -1.05f), new(0.55f, -0.88f),
        new(0.62f, -0.64f), new(0.42f, -0.72f), new(0.27f, -0.55f), new(0.34f, -0.28f), new(0.6f, 0),
    ];

    /// <summary>The white edge follows the back of the crest.</summary>
    private const int FoamPoints = 7;

    private readonly Dictionary<DuelFloorWave, Vector2> _shown = [];
    private Puffs _puffs = null!;
    private IReadOnlyList<DuelFloorWave> _waves = [];
    private float _groundY;
    private int _tick;

    public void Setup(Puffs puffs, float groundY)
    {
        _puffs = puffs;
        _groundY = groundY;
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step(IReadOnlyList<DuelFloorWave> waves)
    {
        _tick++;
        _waves = waves;
        foreach (var gone in _shown.Keys.Where(wave => !waves.Contains(wave)).ToList())
        {
            _puffs.Blow(_shown[gone], new Vector2(gone.Direction * 160, -160), 0.6f, EndPuffs, TrailRadius, TrailLife, Puffs.Spore);
            _shown.Remove(gone);
        }

        foreach (var wave in waves.Where(wave => wave.IsRunning))
        {
            _shown[wave] = new Vector2(wave.X, _groundY - (wave.Height / 2));
            if (_tick % TrailTicks == 0)
            {
                _puffs.Blow(new Vector2(wave.X - (wave.Direction * wave.Width), _groundY - 6), new Vector2(-wave.Direction * 60, -90), 0.5f, 1, TrailRadius, TrailLife, Puffs.Dust);
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var wave in _waves)
        {
            var size = new Vector2(wave.Direction * wave.Width, wave.Height * wave.Risen);
            if (size.Y < 1)
            {
                continue; // a flat shape cannot be filled
            }

            var points = Crest.Select(point => new Vector2(wave.X, _groundY) + (point * size)).ToArray();
            DrawPolyline([.. points, points[0]], Line, Outline, true);
            DrawColoredPolygon(points, Fill);
            DrawPolyline(points[1..FoamPoints], Foam, Outline / 2, true);
        }
    }
}
