using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.UI;

/// <summary>Health, the row of hits, and how long she has not touched the floor. No goal and no score to reach.</summary>
public partial class PlaygroundHud : CanvasLayer
{
    private const float Left = 48;
    private const float Top = 44;
    private const float RowTop = 190;
    private const int RowSize = 84;
    private const int AirSize = 44;
    private const int BestSize = 30;
    private const int RowFrom = 3;
    private const int AirFrom = 2;
    private const float Pop = 0.35f;
    private const float PopFade = 0.85f;
    private const float Fade = 0.05f;
    private const int AirStay = 80;
    private static readonly Color Fill = new("66d17a");
    private static readonly Color Calm = new("fff4dc");
    private static readonly Color Hot = new("ff9a3d");
    private static readonly Color Air = new("9fe3ff");

    private readonly HealthBar _health = new(new Vector2(420, 24), Fill) { Position = new Vector2(Left, Top) };
    private readonly Label _row = UiCommon.OutlinedLabel(RowSize);
    private readonly Label _air = UiCommon.OutlinedLabel(AirSize);
    private readonly Label _best = UiCommon.OutlinedLabel(BestSize);
    private int _lastRow;
    private int _lastAir;
    private int _airStay;
    private float _rowPop;
    private float _airPop;

    public override void _Ready()
    {
        AddChild(_health);
        _row.Position = new Vector2(Left, RowTop);
        _air.Position = new Vector2(Left, RowTop + 124);
        _air.AddThemeColorOverride("font_color", Air);
        _best.Position = new Vector2(Left, Top + 38);
        _best.Modulate = Colors.Transparent;
        _row.Modulate = Colors.Transparent;
        _air.Modulate = Colors.Transparent;
        AddChild(_row);
        AddChild(_air);
        AddChild(_best);
    }

    /// <summary>Once per tick.</summary>
    public void Show(PlaySim sim)
    {
        _health.Show(sim.Hero.Health);
        _rowPop *= PopFade;
        _airPop *= PopFade;
        if (sim.Row > _lastRow)
        {
            _rowPop = Pop;
            _row.Text = GameServices.Messages.Get(MessageKeys.PlayRow, sim.Row);
            _row.AddThemeColorOverride("font_color", Calm.Lerp(Hot, Mathf.Min(1, sim.Row / 40f)));
        }

        var air = sim.Hero.AirRow;
        if (air > _lastAir && air >= AirFrom)
        {
            _airPop = Pop;
            _airStay = AirStay;
            _air.Text = GameServices.Messages.Get(MessageKeys.PlayAir, air);
        }

        _airStay--;
        (_lastRow, _lastAir) = (sim.Row, air);
        _row.Scale = Vector2.One * (1 + _rowPop);
        _air.Scale = Vector2.One * (1 + _airPop);
        _row.Modulate = Toward(_row.Modulate, sim.Row >= RowFrom);
        _air.Modulate = Toward(_air.Modulate, _airStay > 0);
        if (sim.BestAir >= AirFrom)
        {
            _best.Text = GameServices.Messages.Get(MessageKeys.PlayBest, GameServices.Messages.Get(MessageKeys.PlayAir, sim.BestAir));
            _best.Modulate = Colors.White;
        }
    }

    private static Color Toward(Color color, bool visible) => color with { R = 1, G = 1, B = 1, A = Mathf.MoveToward(color.A, visible ? 1 : 0, visible ? 1 : Fade) };
}
