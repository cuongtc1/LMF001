using System.Collections.Generic;
using Godot;
using LumiFeast.Game.Common;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>Jagged cracks in the floor where something heavy came down. They open at once and close slowly.</summary>
public partial class GroundCracks : Node2D
{
    private const int Life = 70;
    private const int OpenTicks = 4;
    private const int Arms = 7;
    private const int Bends = 4;
    private const float Reach = 170;
    private const float Depth = 46;
    private const float Jag = 9;
    private const float Width = 9;

    private static readonly Color Dark = new("2b2030");
    private static readonly Color Edge = new("d9cfa6");

    private readonly List<(Vector2[][] Lines, int Age)> _cracks = [];
    private readonly RandomNumberGenerator _random = new();

    public override void _Ready() => ZIndex = GameConstants.PlayerZIndex - 1;

    public void Add(Vector2 at)
    {
        var lines = new Vector2[Arms][];
        for (var arm = 0; arm < Arms; arm++)
        {
            // a fan that lies on the floor: wide to the sides, short towards the viewer
            var angle = Mathf.Pi * (arm + _random.RandfRange(0.2f, 0.8f)) / Arms;
            var end = new Vector2(Mathf.Cos(angle) * Reach, Mathf.Sin(angle) * Depth) * _random.RandfRange(0.7f, 1);
            lines[arm] = new Vector2[Bends + 1];
            lines[arm][0] = at;
            for (var bend = 1; bend <= Bends; bend++)
            {
                lines[arm][bend] = at + (end * bend / Bends) + new Vector2(_random.RandfRange(-Jag, Jag), _random.RandfRange(0, Jag));
            }
        }

        _cracks.Add((lines, 0));
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step()
    {
        for (var i = _cracks.Count - 1; i >= 0; i--)
        {
            _cracks[i] = _cracks[i] with { Age = _cracks[i].Age + 1 };
            if (_cracks[i].Age >= Life)
            {
                _cracks.RemoveAt(i);
            }
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var (lines, age) in _cracks)
        {
            var open = Mathf.Min(1, age / (float)OpenTicks);
            var alpha = Mathf.Min(1, 2 * (1 - (age / (float)Life)));
            foreach (var line in lines)
            {
                for (var bend = 1; bend < line.Length; bend++)
                {
                    var thin = Width * open * (1 - ((bend - 1) / (float)Bends));
                    DrawLine(line[bend - 1] + (Vector2.Down * 3), line[bend] + (Vector2.Down * 3), new Color(Edge, alpha * 0.6f), thin);
                    DrawLine(line[bend - 1], line[bend], new Color(Dark, alpha), thin);
                }
            }
        }
    }
}
