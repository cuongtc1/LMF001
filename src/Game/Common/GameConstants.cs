namespace LumiFeast.Game.Common;

/// <summary>Facts about the code and scenes. Balance numbers live in data/, never here.</summary>
public static class GameConstants
{
    public const string ResourceRoot = "res://";
    public const string PrototypeScene = "res://scenes/levels/prototype/prototype_stage.tscn";
    public const string PrototypeStageId = "prototype_honey_forest";
    public const string RunScene = "res://scenes/levels/run/run_stage.tscn";
    public const string FirstRunId = "honey_labyrinth_stage_1";
    public const string RunScriptPrefix = "data/debug/run_";
    /// <summary>The combat test (round 95): its own scene, opened with this argument or a duel_* autoplay script.</summary>
    public const string CombatTestScene = "res://scenes/levels/combat_test/combat_test.tscn";
    public const string CombatTestArgument = "--combat-test";
    /// <summary>The first run: opened with this argument or a first_run_* autoplay script.</summary>
    public const string FirstRunScene = "res://scenes/levels/first_run/first_run.tscn";
    public const string FirstRunArgument = "--first-run";
    public const string FirstRunScriptPrefix = "data/debug/first_run_";
    /// <summary>The playground: opened with this argument or a playground_* autoplay script.</summary>
    public const string PlaygroundScene = "res://scenes/levels/playground/playground.tscn";
    public const string PlaygroundArgument = "--playground";
    public const string PlaygroundScriptPrefix = "data/debug/playground_";
    public const string DuelScriptPrefix = "data/debug/duel_";
    public const ulong ScriptedRunSeed = 1;
    public const string PlayerCharacterId = "lumi";
    public const string AutoplayArgument = "--autoplay=";
    public const float TicksPerSecond = 60f;
    public const int PlayerZIndex = 2;
}

/// <summary>Collision layer bits.</summary>
public static class PhysicsLayers
{
    public const uint World = 1;
    public const uint PlayerHurtbox = 2;
    public const uint EnemyHurtbox = 4;
    public const uint Platform = 8;
}

public static class InputActions
{
    public const string MoveLeft = "move_left";
    public const string MoveRight = "move_right";
    public const string MoveDown = "move_down";
    public const string Jump = "jump";
    public const string AttackLight = "attack_light";
    public const string AttackHeavy = "attack_heavy";
    public const string Dash = "dash";
    public const string Guard = "guard";
    public const string Map = "map";

    public static readonly string[] Skills = ["skill_1", "skill_2", "skill_3", "skill_4"];
    public const string DebugPanel = "debug_panel";
    public const string DebugReload = "debug_reload";
}
