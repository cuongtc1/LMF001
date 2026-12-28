namespace LumiFeast.Logic.Common;

/// <summary>Keys of data/messages/messages.properties. A test checks that each one exists there.</summary>
public static class MessageKeys
{
    public const string DataFileMissing = "data.file_missing";
    public const string DataFileInvalid = "data.file_invalid";
    public const string DataUnknownId = "data.unknown_id";
    public const string DataDuplicateId = "data.duplicate_id";
    public const string DataBadValue = "data.bad_value";
    public const string DataLoaded = "data.loaded";
    public const string DataReloaded = "data.reloaded";
    public const string GameBooted = "game.booted";
    public const string StageLoaded = "stage.loaded";
    public const string AssetMissing = "asset.missing";
    public const string CombatPlayerHit = "combat.player_hit";
    public const string CombatMonsterHit = "combat.monster_hit";
    public const string CombatMonsterHealed = "combat.monster_healed";
    public const string CombatStoic = "combat.stoic";
    public const string CombatDizzy = "combat.dizzy";
    public const string CombatFlank = "combat.flank";
    public const string CombatPhaseTwo = "combat.phase_two";
    public const string CombatGuardBlock = "combat.guard_block";
    public const string CombatGuardPerfect = "combat.guard_perfect";
    public const string AutoplayStarted = "debug.autoplay_started";
    public const string AutoplayFinished = "debug.autoplay_finished";
    public const string DebugTitle = "debug.title";
    public const string DebugDifficulty = "debug.difficulty";
    public const string DebugTier = "debug.tier";
    public const string DebugGodMode = "debug.god_mode";
    public const string DebugAirJump = "debug.air_jump";
    public const string DebugHeal = "debug.heal";
    public const string DebugArena = "debug.arena";
    public const string DebugRespawn = "debug.respawn";
    public const string DebugReload = "debug.reload";
    public const string DebugHelp = "debug.help";
    public const string HudCombo = "hud.combo";
    public const string HudWave = "hud.wave";
    public const string RewardSkill = "reward.skill";
    public const string RewardAmulet = "reward.amulet";
    public const string HudSkillSlot = "hud.skill_slot";
    public const string HudSkillReady = "hud.skill_ready";
    public const string HudSkillCooldown = "hud.skill_cooldown";
    public const string HudSkillEmpty = "hud.skill_empty";
    public const string BoonNamePrefix = "boon.name.";

    /// <summary>What a dish or a sword technique does, in a few words.</summary>
    public const string BoonRulePrefix = "boon.rule.";
    public const string SkillPrefix = "skill.";
    public const string AmuletPrefix = "amulet.";
    public const string DescriptionSuffix = ".desc";
    public const string HudBoss = "hud.boss";
    public const string RunArea = "run.area";
    public const string RunShrinePrompt = "run.shrine_prompt";
    public const string RunRoomHealed = "run.room_healed";
    public const string RunMoved = "run.moved";
    public const string MapHere = "map.here";
    public const string MapShrine = "map.shrine";
    public const string MapTreasure = "map.treasure";
    public const string MapLair = "map.lair";
    public const string MapElite = "map.elite";
    public const string RunChestLocked = "run.chest_locked";
    public const string RunKeyFound = "run.key_found";
    public const string RunKeyUsed = "run.key_used";
    public const string MapShop = "map.shop";
    public const string HudGold = "hud.gold";
    public const string ShopWelcome = "shop.welcome";
    public const string ShopItem = "shop.item";
    public const string ShopPoor = "shop.poor";
    public const string ShopBought = "shop.bought";
    public const string ShopSoldOut = "shop.sold_out";
    public const string ShopHeal = "shop.heal";
    public const string ShopKey = "shop.key";
    public const string ShopLeave = "shop.leave";
    public const string AreaPrefix = "area.";
    public const string AreaChoose = "area.choose";
    public const string CombatDanger = "combat.danger";
    public const string CombatDangerMove = "combat.danger_move";
    public const string LoadoutTitle = "loadout.title";
    public const string LoadoutHint = "loadout.hint";
    public const string LoadoutEquipped = "loadout.equipped";
    public const string SkillLevelName = "skill.level_name";
    public const string SkillLevelSuffix = ".lv";
    public const string AreaTitleSuffix = ".title";
    public const string AreaEntered = "run.area_entered";
    public const string ShopHealDescription = "shop.heal.desc";
    public const string ShopKeyDescription = "shop.key.desc";
    public const string MapTrial = "map.trial";
    public const string MapBoss = "map.boss";
    public const string MapHint = "map.hint";
    public const string RunStarted = "run.started";
    public const string RunCleared = "run.cleared";
    public const string RewardPicked = "run.reward_picked";
    public const string DebugPrototype = "debug.prototype";
    public const string HudClear = "hud.clear";
    public const string ArenaWave = "stage.arena_wave";
    public const string ArenaCleared = "stage.arena_cleared";
    public const string ResultDefeatTitle = "result.defeat_title";
    public const string ResultDefeatLine = "result.defeat_line";
    public const string ResultClearTitle = "result.clear_title";
    public const string ResultClearLine = "result.clear_line";
    public const string ResultTime = "result.time";
    public const string ResultRooms = "result.rooms";
    public const string ResultHealed = "result.healed";
    public const string ResultCombo = "result.combo";
    public const string ResultLoadout = "result.loadout";
    public const string ResultRetry = "result.retry";
    public const string ResultAgain = "result.again";
    public const string RunDefeated = "run.defeated";
    public const string TrialOffer = "trial.offer";
    public const string TrialStarted = "trial.started";
    public const string TrialLair = "trial.lair";
    public const string TrialNoHit = "trial.no_hit";
    public const string TrialWon = "trial.won";
    public const string TrialBonusLost = "trial.bonus_lost";

    public const string DuelKeys = "duel.keys";
    public const string DuelKeysGuard = "duel.keys.guard";
    public const string DuelSigns = "duel.signs";
    public const string DuelSignsGuard = "duel.signs.guard";
    public const string DuelCleanDodge = "duel.clean_dodge";
    public const string DuelTooHasty = "duel.too_hasty";
    public const string DuelKnownTrick = "duel.known_trick";
    public const string DuelWave = "duel.wave";
    public const string DuelWon = "duel.won";
    public const string DuelLost = "duel.lost";
    public const string DuelRetry = "duel.retry";
    public const string DuelAgain = "duel.again";
    public const string DuelMistakeRed = "duel.mistake.red";
    public const string DuelMistakeBehind = "duel.mistake.behind";
    public const string DuelMistakeEarly = "duel.mistake.early";
    public const string DuelMistakeLate = "duel.mistake.late";

    public const string FirstRunWon = "run.won";
    public const string FirstRunWonLine = "run.won_line";
    public const string FirstRunLost = "run.lost";
    public const string FirstRunLostLine = "run.lost_line";
    public const string FirstRunTime = "run.time";
    public const string FirstRunNumbers = "run.numbers";
    public const string FirstRunReport = "run.report";
    public const string FirstRunAgain = "run.again";

    public const string OpeningMoveTitle = "opening.move_title";
    public const string OpeningMoveKeys = "opening.move_keys";
    public const string OpeningHeart = "opening.heart";
    public const string OpeningEnd = "opening.end";
    public const string OpeningEndLine = "opening.end_line";
    public const string OpeningAgain = "opening.again";

    public static readonly string[] All =
    [
        DataFileMissing, DataFileInvalid, DataUnknownId, DataDuplicateId, DataBadValue, DataLoaded, DataReloaded,
        GameBooted, StageLoaded, AssetMissing, CombatPlayerHit, CombatMonsterHit, CombatMonsterHealed,
        AutoplayStarted, AutoplayFinished, DebugTitle, DebugDifficulty, DebugTier, DebugGodMode, DebugAirJump, DebugHeal, DebugArena, CombatStoic, CombatDizzy, CombatFlank, CombatPhaseTwo, CombatGuardBlock, CombatGuardPerfect, HudBoss, RunArea, RunShrinePrompt, RunRoomHealed, RunMoved, MapHere, MapShrine, MapTreasure, MapLair, MapElite, RunChestLocked, RunKeyFound, RunKeyUsed, MapShop, HudGold, ShopWelcome, ShopItem, ShopPoor, ShopBought, ShopSoldOut, ShopHeal, ShopKey, ShopLeave, ShopHealDescription, ShopKeyDescription, AreaChoose, AreaEntered, CombatDanger, CombatDangerMove, LoadoutTitle, LoadoutHint, LoadoutEquipped, SkillLevelName, MapTrial, MapBoss, MapHint, RunStarted, RunCleared, RewardPicked, DebugPrototype, RewardSkill, RewardAmulet, HudSkillSlot, HudSkillReady, HudSkillCooldown, HudSkillEmpty, HudWave, HudClear, ArenaWave, ArenaCleared,
        DebugRespawn, DebugReload, DebugHelp, HudCombo,
        ResultDefeatTitle, ResultDefeatLine, ResultClearTitle, ResultClearLine, ResultTime, ResultRooms, ResultHealed, ResultCombo, ResultLoadout, ResultRetry, ResultAgain, RunDefeated,
        TrialOffer, TrialStarted, TrialLair, TrialNoHit, TrialWon, TrialBonusLost,
        DuelKeys, DuelKeysGuard, DuelSigns, DuelSignsGuard, DuelCleanDodge, DuelTooHasty, DuelKnownTrick, DuelWave, DuelWon, DuelLost, DuelRetry, DuelAgain, DuelMistakeRed, DuelMistakeBehind, DuelMistakeEarly, DuelMistakeLate,
        FirstRunWon, FirstRunWonLine, FirstRunLost, FirstRunLostLine, FirstRunTime, FirstRunNumbers, FirstRunReport, FirstRunAgain,
        OpeningMoveTitle, OpeningMoveKeys, OpeningHeart, OpeningEnd, OpeningEndLine, OpeningAgain,
    ];
}
