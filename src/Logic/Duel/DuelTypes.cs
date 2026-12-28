namespace LumiFeast.Logic.Duel;

/// <summary>The buttons of one tick.</summary>
/// <param name="SlashHeld">Z is down: a technique loads the third slash with it.</param>
/// <param name="DownHeld">Drops from a ledge.</param>
public readonly record struct DuelInput(float MoveX = 0, bool JumpPressed = false, bool JumpHeld = false, bool DashPressed = false, bool SlashPressed = false, bool GuardPressed = false, bool GuardHeld = false, bool SlashHeld = false, bool DownHeld = false);

public enum DuelEventKind
{
    WaveStarted,
    Swing,
    SlashHit,
    Dash,
    Jump,
    Land,
    GuardUp,
    Blocked,
    Parried,

    /// <summary>A dash went through an attack at the moment it landed.</summary>
    CleanDodge,
    HeroHurt,
    HeroHealed,

    /// <summary>Why the guard failed; the name is one of <see cref="GuardMistakes"/>.</summary>
    GuardFailed,
    HeroDown,
    Cue,
    Rush,
    Broken,
    Shove,
    Healed,
    Cleared,

    /// <summary>A monster starts to breathe in.</summary>
    Breath,

    /// <summary>A slash let some of that air out; the amount is how many slashes are still needed.</summary>
    AirOut,

    /// <summary>All the air is out: the burst never comes.</summary>
    Deflated,
    Leap,

    /// <summary>A leap landed and sends waves along the floor.</summary>
    Stomp,

    /// <summary>A new phase begins; the amount is its number.</summary>
    Phase,

    /// <summary>A slash is charged: let go of Z.</summary>
    Charged,

    /// <summary>A hit in the air threw her up again.</summary>
    Bounce,

    /// <summary>A dish was eaten or a technique learned; the name is its id.</summary>
    BoonTaken,

    /// <summary>The blue warning: it will rain on the whole room, so the guard goes up.</summary>
    RainWarning,
    RainStarted,
    RainEnded,

    /// <summary>The rain hurt an open hero; the amount is the damage.</summary>
    Drenched,

    /// <summary>The guard caught enough: the next slash is a big one.</summary>
    SwordLoaded,

    /// <summary>The big slash landed.</summary>
    LoadedHit,

    /// <summary>A seed left the mouth.</summary>
    Spat,

    /// <summary>The sword sent a seed back.</summary>
    ShotCut,

    /// <summary>A seed that was sent back hit a monster.</summary>
    ShotBack,

    /// <summary>A shy monster jumps away from the hero.</summary>
    Hopped,

    /// <summary>It is out of breath: now it can be caught.</summary>
    Tired,

    /// <summary>A charge ended in a wall or in another monster; it lies on its back.</summary>
    Toppled,

    /// <summary>Two fists came down on the floor.</summary>
    Slammed,

    /// <summary>A slash from the front hit bark.</summary>
    FrontHit,

    /// <summary>It knew that slash and hit back.</summary>
    Outwitted,

    /// <summary>A hurried slash met a seed: it bursts over the hero.</summary>
    ShotSpilled,

    /// <summary>A dish did something; the name is the dish.</summary>
    BoonWorked,

    /// <summary>The friend joins in; the name is the monster it was.</summary>
    FriendRush,

    /// <summary>The friend has rested.</summary>
    FriendReady,

    /// <summary>A monster that stood around has seen the hero.</summary>
    Noticed,
}

/// <summary>Something the view or the sound must show. X and Y are where it happened.</summary>
/// <param name="MonsterId">The monster involved, or -1.</param>
public readonly record struct DuelEvent(DuelEventKind Kind, float X, float Y, int Amount = 0, int MonsterId = -1, string Name = "");

/// <summary>The reasons shown to the player when a press of X did not help.</summary>
public static class GuardMistakes
{
    public const string Red = "red";
    public const string Behind = "behind";
    public const string Early = "early";
    public const string Late = "late";
}

/// <summary>New branches of the slash chain, learned at a campfire.</summary>
public static class SwordTechniques
{
    /// <summary>Z out of a dash.</summary>
    public const string DashCut = "dash_cut";

    /// <summary>Z right after a clean dodge.</summary>
    public const string AnswerCut = "answer_cut";

    /// <summary>Z in the air; a hit throws her up again.</summary>
    public const string AirCut = "air_cut";

    /// <summary>The third Z held down: a charged slash.</summary>
    public const string HeavyCut = "heavy_cut";

    public static readonly IReadOnlyList<string> All = [DashCut, AnswerCut, AirCut, HeavyCut];
}

public enum DuelState
{
    Fighting,
    Lost,
    Won,
}

/// <summary>An axis-aligned box in world pixels; Y grows downward and the floor is 0.</summary>
public readonly record struct DuelBox(float Left, float Top, float Right, float Bottom)
{
    public bool Overlaps(in DuelBox other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    public static DuelBox Body(float x, float y, Data.BodyDef body) => new(x - body.Width / 2, y - body.Height, x + body.Width / 2, y);

    /// <summary>A box given for facing right, turned to the real facing.</summary>
    public static DuelBox Attack(float x, float y, int facing, Data.RectDef box)
    {
        var near = x + box.X * facing;
        var far = x + (box.X + box.Width) * facing;
        return new DuelBox(Math.Min(near, far), y + box.Y, Math.Max(near, far), y + box.Y + box.Height);
    }
}
