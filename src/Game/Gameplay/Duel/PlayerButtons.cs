using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>What the player presses in this tick, on the keyboard or a pad.</summary>
public static class PlayerButtons
{
    public static DuelInput Read() => new(
        Input.GetAxis(InputActions.MoveLeft, InputActions.MoveRight),
        Input.IsActionJustPressed(InputActions.Jump),
        Input.IsActionPressed(InputActions.Jump),
        Input.IsActionJustPressed(InputActions.Dash),
        Input.IsActionJustPressed(InputActions.AttackLight),
        Input.IsActionJustPressed(InputActions.AttackHeavy),
        Input.IsActionPressed(InputActions.AttackHeavy),
        Input.IsActionPressed(InputActions.AttackLight),
        Input.IsActionPressed(InputActions.MoveDown));
}
