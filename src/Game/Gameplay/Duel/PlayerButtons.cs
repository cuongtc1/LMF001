using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>What the player presses in this tick, on the keyboard or a pad.</summary>
public static class PlayerButtons
{
    private static readonly string[] Held = [InputActions.MoveLeft, InputActions.MoveRight, InputActions.Jump, InputActions.AttackHeavy, InputActions.AttackLight, InputActions.MoveDown];

    /// <summary>For a window that comes back: it never heard the keys come up, and from the second time on Godot does not let go of them itself, so the guard would stay up.</summary>
    public static void LetGo()
    {
        foreach (var key in Held.SelectMany(action => InputMap.ActionGetEvents(action)).OfType<InputEventKey>())
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key.PhysicalKeycode, Pressed = false });
        }
    }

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
