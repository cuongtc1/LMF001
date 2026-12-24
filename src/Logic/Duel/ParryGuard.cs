using LumiFeast.Logic.Combat;

namespace LumiFeast.Logic.Duel;

/// <summary>
/// One button, two meanings: the first ticks after the guard goes up parry, holding on blocks. A missed parry closes
/// the window for a while, so pressing the button again and again is not a shield.
/// </summary>
public sealed class ParryGuard(DuelGuardDef def)
{
    private int _ticks;
    private bool _window;
    private bool _parried;
    private int _missed;

    public bool IsUp { get; private set; }

    public bool ParryOpen => IsUp && _window;

    /// <summary>A parry was tried a moment ago and nothing came.</summary>
    public bool JustMissed => _missed > 0;

    /// <summary>A tap keeps the guard up for the whole parry window, so letting go early does not cut it.</summary>
    public bool Committed => IsUp && !_parried && _ticks < def.PerfectTicks;

    /// <param name="parry">False: this guard only blocks.</param>
    public void Raise(bool parry = true)
    {
        if (Committed)
        {
            return; // a nervous second tap does not spoil the first one
        }

        Drop();
        IsUp = true;
        _ticks = 0;
        _parried = false;
        _window = parry && _missed == 0;
    }

    /// <summary>Advances one tick; call before <see cref="Raise"/> so the first tick counts fully.</summary>
    public void Step(bool held)
    {
        _missed = Math.Max(0, _missed - 1);
        if (!IsUp)
        {
            return;
        }

        _ticks++;
        if (_ticks >= def.PerfectTicks)
        {
            CloseWindow();
            if (!held)
            {
                IsUp = false;
            }
        }
        else if (_parried && !held)
        {
            IsUp = false;
        }
    }

    public void Drop()
    {
        CloseWindow();
        IsUp = false;
    }

    /// <param name="hitDirection">The way the hit travels: 1 is to the right.</param>
    public GuardResult Resolve(bool red, int hitDirection, int facing)
    {
        if (!IsUp || red || hitDirection == facing)
        {
            return GuardResult.None;
        }

        if (!_window)
        {
            return _parried && _ticks < def.PerfectTicks ? GuardResult.Perfect : GuardResult.Blocked;
        }

        _window = false;
        _parried = true;
        _missed = 0;
        return GuardResult.Perfect;
    }

    private void CloseWindow()
    {
        if (_window)
        {
            _window = false;
            _missed = def.MissTicks;
        }
    }
}
