using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Logic.Duel.Opening;

/// <summary>Plays the opening from the first line to the last. For balance, and to show that nobody can get stuck.</summary>
/// <param name="explores">Picks up what lies beside the way.</param>
/// <param name="reads">Waits for every line; else it hurries on with Z.</param>
public sealed class OpeningBot(DuelBot fighter, bool explores, bool reads)
{
    private const float Doorway = 40;
    private const float FightRange = 760;
    private const float WallSight = 150;
    private const float PatchSight = 60;
    private const int HurryRhythm = 24;
    private const float SlashReach = 200;
    private const int SlashRhythm = 8;
    private const int CutAfter = 12;

    private readonly LedgeWalker _walker = new();
    private int _tick;
    private int _dashedAt = -1000;

    public DuelInput Decide(OpeningStory story)
    {
        _tick++;
        if (story.Phase != OpeningPhase.Play)
        {
            return default;
        }

        if (story.Talk is { Hold: true })
        {
            return new DuelInput(SlashPressed: !reads && _tick % HurryRhythm == 0);
        }

        var hero = story.Sim.Hero;
        if (story.Front is null && story.Sim.Monsters.Any(monster => monster is { IsAlive: true, State: not DuelMonsterState.Rest } && MathF.Abs(monster.X - hero.X) < FightRange))
        {
            return fighter.Decide(story.Sim);
        }

        var (x, y) = Goal(story);
        // nobody climbs down while the thorns are behind her
        return OverThorns(story, story.Front is null ? _walker.GoTo(story.Sim, x, y) : new DuelInput(1));
    }

    private (float X, float Y) Goal(OpeningStory story)
    {
        var place = story.Place;
        if (explores && place.Heart is { } heart && story.KnowsCut)
        {
            return (heart.X, heart.Y);
        }

        if (explores && story.Front is null && place.Rice.FirstOrDefault() is { } ball)
        {
            return (ball.X, ball.Y);
        }

        if (place.Def.ShrineX is { } shrine && !place.ShrineUsed)
        {
            return (shrine, 0);
        }

        var room = story.Room;
        var exit = room.Exits.Where(exit => exit.Side > 0).OrderBy(exit => story.KnowsCut ? exit.Y : -exit.Y).FirstOrDefault() ?? (story.Place.Def.Walls is null ? new RunExitDef(string.Empty, 1) : room.Exits[0]);
        return (exit.Side < 0 ? -Doorway : room.Width + Doorway, exit.Y);
    }

    /// <summary>Dashes and cuts at a wall, jumps over a patch.</summary>
    private DuelInput OverThorns(OpeningStory story, DuelInput wanted)
    {
        var hero = story.Sim.Hero;
        var side = MathF.Sign(wanted.MoveX);
        if (story.Front is not null && _tick % SlashRhythm == 0 && story.Sim.Monsters.Any(monster => monster.IsAlive && monster.X - hero.X is > 0 and < SlashReach))
        {
            return new DuelInput(side, SlashPressed: true);
        }

        if (_tick - _dashedAt <= CutAfter + 1)
        {
            return new DuelInput(side, SlashPressed: _tick - _dashedAt == CutAfter);
        }

        if (side == 0)
        {
            return wanted;
        }

        var wall = story.Place.Walls.Any(wall => wall is { State: ThornWallState.Standing, Def.Thick: false } && (wall.Def.X - hero.X) * side is > 0 and < WallSight && MathF.Abs(wall.Def.Y - hero.Y) < 1);
        if (wall && story.KnowsCut && hero is { CanDash: true, OnFloor: true })
        {
            _dashedAt = _tick;
            return new DuelInput(side, DashPressed: true);
        }

        var patch = (story.Place.Def.Patches ?? []).Any(patch => (((patch.X - hero.X) * side) - (patch.Width / 2)) is > 0 and < PatchSight);
        if (patch && !story.Place.Withered && hero is { OnFloor: true, Y: 0 })
        {
            return new DuelInput(side, JumpPressed: true, JumpHeld: true);
        }

        // over the long patch there is only the way over the ledges
        var next = story.Sim.Space.Ledges.Where(ledge => ((ledge.X - hero.X) * side) - (ledge.Width / 2) > 0 && ledge.Y >= hero.Y - 210).MinBy(ledge => MathF.Abs(ledge.X - hero.X));
        var near = next is not null && MathF.Abs(next.X - hero.X) - (next.Width / 2) < 150;
        return near && hero.OnFloor && story.Front is not null ? new DuelInput(side, JumpPressed: true, JumpHeld: true) : wanted with { JumpHeld = wanted.JumpHeld || !hero.OnFloor };
    }
}
