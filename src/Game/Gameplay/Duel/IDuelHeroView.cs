using Godot;
using LumiFeast.Game.Gameplay.Player;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>What the combat test needs from a picture of the hero: the stand-in strips or Lumi's Spine rig.</summary>
public interface IDuelHeroView : ICharacterView
{
    /// <summary>What is on screen, for checks and logs.</summary>
    string Picture { get; }

    /// <summary>Cannot be hit right now (the middle of a dodge): shown see-through.</summary>
    bool Ghost { get; set; }

    /// <summary>A clip to stay in while nothing happens (camp_sit, victory); null lets go. A stand-in without the clip ignores it.</summary>
    string? Pose { get; set; }

    /// <summary>The sword is held over the head like an umbrella.</summary>
    bool Umbrella { set; }

    /// <summary>0..1: how much the sword has stored for the big slash.</summary>
    float Charge { set; }

    /// <summary>Something burst on the raised sword.</summary>
    void CatchDrop();

    void Flash(Color color);
}
