using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Duel;

/// <summary>Keeps the promises of the combat test: readable tells, and damage on the exact picture where the sword touches.</summary>
public static class DuelValidator
{
    private const int MinTell = 24;
    private const int MinRedTell = 36;

    /// <summary>A new question with a new button: time to look, think and press.</summary>
    private const int MinRainTell = 75;

    /// <summary>A person answers a sign after about 11 to 19 ticks; the first version had 8 and nobody could parry.</summary>
    private const int MinCue = 16;

    public static void Validate(DuelDef duel, GameData data)
    {
        Require(duel.Hero.MaxHp > 0 && duel.Hero.Dodge.SafeTo < duel.Hero.Movement.DashTicks, "duel.hero");
        Require(duel.Arena.Waves.Count > 0 && duel.Arena.MaxAttackers > 0, "duel.waves");
        foreach (var spawn in duel.Arena.Waves.SelectMany(wave => wave.Spawns))
        {
            Require(duel.Monsters.ContainsKey(spawn.Monster), $"duel.waves.{spawn.Monster}");
        }

        foreach (var clip in duel.Hero.View.Clips)
        {
            Require(clip.Frames.Count == clip.Ticks.Count && clip.Ticks.All(ticks => ticks > 0), $"duel.clip.{clip.Id}");
        }

        foreach (var attack in data.AttackSet(duel.Hero.AttackSet).Attacks)
        {
            var clip = duel.Hero.View.Clips.FirstOrDefault(item => item.Id == (attack.ViewClip ?? attack.Id));
            Require(clip is not null, $"duel.clip.{attack.Id}");
            Require(clip!.TotalTicks == attack.TotalTicks && clip.ContactStart == attack.StartupTicks && clip.ContactTicks == attack.ActiveTicks, $"duel.clip.{attack.Id}.contact");
        }

        Require(data.AttackSet(duel.Hero.AttackSet).Attacks.Any(attack => attack.Id == duel.Hero.Load.Attack), "duel.hero.load");
        foreach (var monster in duel.Monsters.Values)
        {
            Require(monster.MaxHp > 0 && monster.Posture.Max > 0 && monster.CooldownMaxTicks >= monster.CooldownMinTicks && monster.Moves.Count > 0, $"duel.{monster.Id}");
            foreach (var phase in monster.Phases ?? [])
            {
                Require(monster.Moves.Any(move => move.Id == phase.Opener), $"duel.{monster.Id}.phase");
            }

            foreach (var move in monster.Moves)
            {
                Require(move.Then is null || monster.Moves.Any(item => item.Id == move.Then && item.Then is null), $"duel.{monster.Id}.{move.Id}.then");
                Require(move.Stomp is null || (move.Stomp.FlightTicks < move.WindupTicks && move.Stomp.FlightTicks / 2 >= MinCue), $"duel.{monster.Id}.{move.Id}.stomp");
                Require(move.Shot is null || (move.Shot.Count > 0 && move.Shot.GapTicks > 0 && move.ActiveTicks > (move.Shot.Count - 1) * move.Shot.GapTicks), $"duel.{monster.Id}.{move.Id}.shot");
                Require(move.Rain is null || move.WindupTicks >= MinRainTell, $"duel.{monster.Id}.{move.Id}.rain");
                Require(move.WindupTicks >= (move.Red ? MinRedTell : MinTell) && move.CueTicks >= MinCue && move.CueTicks < move.WindupTicks, $"duel.{monster.Id}.{move.Id}.tell");
            }
        }
    }

    private static void Require(bool condition, string where)
    {
        if (!condition)
        {
            throw new GameDataException(MessageKeys.DataBadValue, where);
        }
    }
}
