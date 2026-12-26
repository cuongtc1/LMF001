namespace LumiFeast.Logic.Duel.Boons;

/// <summary>Everything Lumi can find in a run (data/duel/boons.json): dishes, sword techniques and a friend.</summary>
/// <param name="AgainHeal">Health from a dish she has already eaten in this run.</param>
public sealed record BoonsDef(int AgainHeal, IReadOnlyList<DishDef> Dishes, IReadOnlyList<string> Techniques, FriendRulesDef FriendRules, IReadOnlyDictionary<string, FriendDef> Friends);

/// <summary>The moments that wake a dish.</summary>
public static class DishTriggers
{
    public const string CleanDodge = "clean_dodge";

    /// <summary>The third slash lands.</summary>
    public const string ThirdSlash = "third_slash";

    /// <summary>The third slash is swung, also into thin air.</summary>
    public const string ThirdSwing = "third_swing";
    public const string Break = "break";

    /// <summary>A dash goes through a body, whatever that body is doing.</summary>
    public const string DashThrough = "dash_through";
    public const string Hurt = "hurt";

    public static readonly IReadOnlyList<string> All = [CleanDodge, ThirdSlash, ThirdSwing, Break, DashThrough, Hurt];
}

/// <summary>One rule for the rest of the run: at a certain moment something extra happens.</summary>
/// <param name="Damage">Of the extra hit; 0: no hit.</param>
/// <param name="Posture">Filled by the extra hit, on top of what the moment itself fills.</param>
/// <param name="DelayTicks">The extra hit comes a moment later, so it can be seen on its own.</param>
/// <param name="Range">Above 0: the hit reaches every monster this near, not only the one it is about.</param>
/// <param name="Heal">Health for Lumi.</param>
/// <param name="SlowTicks">Monsters move at half speed for this long.</param>
/// <param name="Wave">The hit flies along the floor instead.</param>
public sealed record DishDef(string Id, string Trigger, int Damage = 0, float Posture = 0, int DelayTicks = 0, float Range = 0, int Heal = 0, int SlowTicks = 0, SlashWaveDef? Wave = null);

/// <summary>A slash that leaves the sword and cuts every monster on its way once.</summary>
public sealed record SlashWaveDef(float Speed, float Range, float Width, float Height);

/// <param name="WindupTicks">The friend crouches this long before it runs.</param>
/// <param name="Spacing">It walks this far behind Lumi.</param>
/// <param name="RestTicks">Back in its place it needs this long before it joins in again.</param>
/// <param name="NeverStops">Bosses: the friend pushes them toward breaking and stops nothing.</param>
public sealed record FriendRulesDef(int WindupTicks, float WalkSpeed, float ReturnSpeed, float Spacing, int HitstopTicks, int RestTicks, IReadOnlyList<string> NeverStops);

/// <summary>The friend runs with the move it had as an enemy.</summary>
/// <param name="BossPosture">The same as <paramref name="Posture"/>, against a boss.</param>
/// <param name="Push">See <see cref="DuelMonster.TakeFriendHit"/>.</param>
/// <param name="Overrun">How far it runs on behind its target; a move that stops on a hit ends there.</param>
public sealed record FriendDef(string Move, int Damage, float Posture, float BossPosture, float Push, float Overrun);
