using LumiFeast.Logic.Common;

namespace LumiFeast.Logic.Data;

/// <summary>Everything loaded from data/. Lookups by id fail with a clear error, never a null.</summary>
public sealed class GameData
{
    public required DifficultySetDef Difficulties { get; init; }

    public required ScalingDef Scaling { get; init; }

    public required GameFeelDef Feel { get; init; }

    public required InputSetDef Input { get; init; }

    public required VfxSetDef Vfx { get; init; }

    public required SoundSetDef Sounds { get; init; }

    public required IReadOnlyDictionary<string, CharacterDef> Characters { get; init; }

    public required IReadOnlyDictionary<string, AttackSetDef> AttackSets { get; init; }

    public required IReadOnlyDictionary<string, MonsterDef> Monsters { get; init; }

    public required IReadOnlyDictionary<string, StageDef> Stages { get; init; }

    public required IReadOnlyDictionary<string, RunDef> Runs { get; init; }

    public required IReadOnlyDictionary<string, SkillSetDef> SkillSets { get; init; }

    public required IReadOnlyDictionary<string, AmuletSetDef> AmuletSets { get; init; }

    /// <summary>The combat test (round 95), separate from the run.</summary>
    public required Duel.DuelDef Duel { get; init; }

    /// <summary>Dishes, sword techniques and friends of a run.</summary>
    public required Duel.Boons.BoonsDef Boons { get; init; }

    /// <summary>Rooms from the meadow to the boss.</summary>
    public required Duel.Run.FirstRunDef FirstRun { get; init; }

    /// <summary>The first minutes of the story.</summary>
    public required Duel.Opening.OpeningDef Opening { get; init; }

    public CharacterDef Character(string id) => Find(Characters, id);

    public AttackSetDef AttackSet(string id) => Find(AttackSets, id);

    public MonsterDef Monster(string id) => Find(Monsters, id);

    public StageDef Stage(string id) => Find(Stages, id);

    public RunDef Run(string id) => Find(Runs, id);

    public SkillSetDef SkillSet(string id) => Find(SkillSets, id);

    public AmuletSetDef AmuletSet(string id) => Find(AmuletSets, id);

    public DifficultyDef Difficulty(string id) =>
        Difficulties.Modes.FirstOrDefault(mode => mode.Id == id) ?? throw new GameDataException(MessageKeys.DataUnknownId, id);

    private static T Find<T>(IReadOnlyDictionary<string, T> items, string id) =>
        items.TryGetValue(id, out var item) ? item : throw new GameDataException(MessageKeys.DataUnknownId, id);
}
