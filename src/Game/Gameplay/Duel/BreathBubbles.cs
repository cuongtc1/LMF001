using Godot;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>One bubble of air per slash that is still needed; the next one trembles. It says "cut me" where the red "!" says "leave".</summary>
public partial class BreathBubbles : Node2D
{
    private const float Radius = 21;
    private const float Spacing = 56;
    private const float Outline = 5;
    private const float Tremble = 3;
    private const float TrembleSpeed = 0.9f;

    private static readonly Color Fill = new("fbe3ff");
    private static readonly Color Line = new("a3123a");
    private static readonly Color Popped = new(0.64f, 0.07f, 0.23f, 0.45f);

    private int _total;
    private int _left;
    private int _tick;

    public void Show(int total, int left)
    {
        Visible = true;
        _total = total;
        _left = left;
        _tick++;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (var i = 0; i < _total; i++)
        {
            var at = new Vector2((i - ((_total - 1) / 2f)) * Spacing, 0);
            if (i >= _left)
            {
                DrawArc(at, Radius * 0.55f, 0, Mathf.Tau, 20, Popped, Outline / 2, true);
                continue;
            }

            if (i == _left - 1)
            {
                at += new Vector2(Mathf.Sin(_tick * TrembleSpeed), Mathf.Cos(_tick * TrembleSpeed * 1.3f)) * Tremble;
            }

            DrawCircle(at, Radius + Outline, Line);
            DrawCircle(at, Radius, Fill);
            DrawCircle(at - (Vector2.One * Radius * 0.35f), Radius * 0.25f, Colors.White);
        }
    }
}
