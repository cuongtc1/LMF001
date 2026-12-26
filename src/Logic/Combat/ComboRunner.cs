using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Combat;

/// <summary>How the current attack press starts a combo.</summary>
public enum ComboEntry
{
    Ground,
    Air,
    AirUp,
    Sprint,
    Counter,
}

public enum AttackPhase
{
    None,
    Startup,
    Active,
    Recovery,
}

/// <summary>Runs an attack chain tick by tick: startup, active, recovery, with a buffered next press.</summary>
public sealed class ComboRunner(AttackSetDef set, int bufferTicks)
{
    private int _buffer;
    private float _tickRemainder;
    private bool _airStringSpent;
    private bool _heavyBuffered;

    /// <summary>Attack ticks that pass per game tick.</summary>
    public float AttackSpeed { get; set; } = 1;

    public AttackDef? Current { get; private set; }

    public int Tick { get; private set; }

    public bool JustStarted { get; private set; }

    /// <summary>Changes on every swing, so a hitbox hits each target once per swing.</summary>
    public int SwingId { get; private set; }

    public bool IsAttacking => Current is not null;

    public bool CanCancel => Current is { } attack && Tick >= attack.CancelFromTick;

    public AttackPhase Phase
    {
        get
        {
            if (Current is not { } attack)
            {
                return AttackPhase.None;
            }

            if (Tick < attack.StartupTicks)
            {
                return AttackPhase.Startup;
            }

            return Tick < attack.StartupTicks + attack.ActiveTicks ? AttackPhase.Active : AttackPhase.Recovery;
        }
    }

    /// <summary>0 to 1 across the whole attack.</summary>
    public float Progress => Current is { } attack ? (float)Tick / attack.TotalTicks : 0;

    public void PressAttack(bool heavy = false)
    {
        _buffer = bufferTicks;
        _heavyBuffered = heavy;
    }

    /// <summary>A press waits for its turn.</summary>
    public bool HasPress => _buffer > 0;

    /// <summary>Forgets a remembered press (a dodge or a guard replaces it).</summary>
    public void ClearBuffer() => _buffer = 0;

    /// <summary>Another air attack before the next landing.</summary>
    public void RefillAir() => _airStringSpent = false;

    /// <summary>A skill replaces whatever attack is playing.</summary>
    public void StartSkill(string attackId)
    {
        _buffer = 0;
        Start(attackId);
    }

    public void Cancel()
    {
        Current = null;
        Tick = 0;
    }

    /// <summary>The sword stays where it is: the current attack does not go on (a slash being charged).</summary>
    public bool IsHeld { get; set; }

    /// <summary>One air attack per jump; the next one waits for the ground.</summary>
    public void Advance(ComboEntry entry = ComboEntry.Ground)
    {
        JustStarted = false;
        var inAir = entry is ComboEntry.Air or ComboEntry.AirUp;
        if (!inAir)
        {
            _airStringSpent = false;
        }

        if (Current is { } attack && !IsHeld)
        {
            _tickRemainder += AttackSpeed;
            Tick += (int)_tickRemainder;
            _tickRemainder -= (int)_tickRemainder;
            if (Tick >= attack.ChainFromTick && _buffer > 0 && FollowOf(attack) is { } next)
            {
                Start(next);
            }
            else if (Tick >= attack.TotalTicks)
            {
                Cancel();
            }
        }

        if (Current is null && _buffer > 0 && !(inAir && _airStringSpent) && FirstAttack(entry) is { Length: > 0 } first)
        {
            _airStringSpent = inAir;
            Start(first);
        }

        _buffer = Math.Max(0, _buffer - 1);
    }

    private string FirstAttack(ComboEntry entry) => (entry, _heavyBuffered) switch
    {
        (ComboEntry.Counter, _) => set.FirstCounter,
        (ComboEntry.Air, false) => set.FirstAir,
        (ComboEntry.AirUp, false) => set.FirstAirUp,
        (ComboEntry.AirUp, true) => set.FirstAirUpHeavy ?? set.FirstAirHeavy,
        (ComboEntry.Air, true) => set.FirstAirHeavy,
        (ComboEntry.Sprint, true) => set.FirstSprintHeavy ?? set.FirstHeavy,
        (_, true) => set.FirstHeavy,
        (ComboEntry.Sprint, false) => set.FirstSprint,
        _ => set.First,
    };

    private string? FollowOf(AttackDef attack) => _heavyBuffered ? attack.NextHeavy : attack.Next;

    private void Start(string id)
    {
        Current = set.Attacks.First(attack => attack.Id == id);
        Tick = 0;
        _tickRemainder = 0;
        SwingId++;
        JustStarted = true;
        _buffer = 0;
    }
}
