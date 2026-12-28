namespace LumiFeast.Logic.Common;

/// <summary>Sound ids the code plays. Each must exist in data/audio/sfx.json (checked at boot); files and volume live there.</summary>
public static class SoundIds
{
    public const string SwingLight = "swing_light";
    public const string SwingHeavy = "swing_heavy";
    public const string HitLight = "hit_light";
    public const string HitHeavy = "hit_heavy";
    public const string Jump = "jump";
    public const string Land = "land";
    public const string Dash = "dash";
    public const string GuardBlock = "guard_block";
    public const string GuardPerfect = "guard_perfect";
    public const string Hurt = "hurt";
    public const string Skill = "skill";
    public const string MonsterAttack = "monster_attack";
    public const string MonsterHealed = "monster_healed";
    public const string CrateHit = "crate_hit";
    public const string CrateBreak = "crate_break";
    public const string ChestOpen = "chest_open";
    public const string TokenPickup = "token_pickup";
    public const string Coin = "coin";
    public const string Lever = "lever";
    public const string GateShut = "gate_shut";
    public const string GateOpen = "gate_open";
    public const string Shrine = "shrine";
    public const string UiMove = "ui_move";
    public const string UiConfirm = "ui_confirm";
    public const string UiBack = "ui_back";
    public const string MapOpen = "map_open";
    public const string RoomHealed = "room_healed";
    public const string RunClear = "run_clear";
    public const string RunDefeat = "run_defeat";
    public const string BreathIn = "breath_in";
    public const string AirOut = "air_out";
    public const string Deflated = "deflated";
    public const string Burst = "burst";
    public const string Leap = "leap";
    public const string Stomp = "stomp";
    public const string Phase = "phase";
    public const string RainWarning = "rain_warning";
    public const string RainFall = "rain_fall";
    public const string DropCaught = "drop_caught";
    public const string SwordLoaded = "sword_loaded";
    public const string LoadedHit = "loaded_hit";
    public const string Spit = "spit";
    public const string ShotCut = "shot_cut";
    public const string ShotBack = "shot_back";
    public const string Hop = "hop";
    public const string Pant = "pant";
    public const string Topple = "topple";
    public const string Bark = "bark";
    public const string Bite = "bite";
    public const string BoonHit = "boon_hit";
    public const string Slow = "slow";
    public const string FriendJoins = "friend_joins";
    public const string Charged = "charged";
    public const string NewMove = "new_move";
    public const string Rice = "rice";
    public const string ThornCut = "thorn_cut";
    public const string ThornGrow = "thorn_grow";
    public const string ThornNo = "thorn_no";
    public const string Steal = "steal";
    public const string ThiefLaugh = "thief_laugh";

    public static readonly IReadOnlyList<string> All =
    [
        SwingLight, SwingHeavy, HitLight, HitHeavy, Jump, Land, Dash, GuardBlock, GuardPerfect, Hurt, Skill,
        MonsterAttack, MonsterHealed, CrateHit, CrateBreak, ChestOpen, TokenPickup, Coin, Lever, GateShut, GateOpen, Shrine,
        UiMove, UiConfirm, UiBack, MapOpen, RoomHealed, RunClear, RunDefeat,
        BreathIn, AirOut, Deflated, Burst, Leap, Stomp, Phase,
        RainWarning, RainFall, DropCaught, SwordLoaded, LoadedHit, Spit, ShotCut, ShotBack, Hop, Pant, Topple, Bark,
        Bite, BoonHit, Slow, FriendJoins, Charged,
        NewMove, Rice, ThornCut, ThornGrow, ThornNo, Steal, ThiefLaugh,
    ];
}
