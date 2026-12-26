namespace LumiFeast.Logic.Duel.Boons;

/// <summary>Leaves the fighting to another bot and adds the sword techniques Lumi knows, the way a player who likes them would.</summary>
public sealed class TechniqueBot(DuelBot fighter) : DuelBot
{
    private const float Reach = 90;
    private const float NearDash = 150;
    private const float FarDash = 420;
    private const int PressRhythm = 8;
    private const int JumpTicks = 40;
    private const int Taps = 14;

    /// <summary>With less time than this before the next hit nobody starts a jump.</summary>
    private const int CalmTicks = 30;
    private const float WorthLetting = 0.4f;
    private int _jump;

    public override DuelInput Decide(DuelSim sim)
    {
        var input = fighter.Decide(sim);
        var hero = sim.Hero;
        if (input.DashPressed || input.JumpPressed || Nearest(sim) is not { } target)
        {
            _jump = 0;
            return input;
        }

        var press = sim.Tick % PressRhythm == 0;
        var calm = sim.Monsters.All(monster => !monster.IsAlive || !monster.IsAttacking);
        if (hero.Attack?.Id == sim.Def.Hero.Techniques.ChargeAttack && Knows(hero, SwordTechniques.HeavyCut))
        {
            // greedy while nobody attacks, then let go: when it is full and somebody is near, or when a sign shows
            var ready = Gap(sim, target) < Reach && (hero.ChargeShare >= 1 || (!calm && hero.ChargeShare >= WorthLetting));
            return input with { SlashHeld = !ready, SlashPressed = false };
        }

        if (!hero.OnFloor && Knows(hero, SwordTechniques.AirCut))
        {
            _jump--;
            return input with { MoveX = _jump > 0 && Gap(sim, target) > 0 ? Toward(sim, target) : input.MoveX, JumpHeld = _jump > JumpTicks - Taps, SlashPressed = press && Gap(sim, target) < Reach };
        }

        if (!calm || !hero.IsAtEase)
        {
            return hero.IsDashing ? input with { SlashPressed = press } : input;
        }

        if (Knows(hero, SwordTechniques.AirCut) && Gap(sim, target) < Reach && target.State is DuelMonsterState.Recover or DuelMonsterState.Recoil && target.TicksLeft > CalmTicks)
        {
            _jump = JumpTicks;
            return new DuelInput(Toward(sim, target), JumpPressed: true, JumpHeld: true);
        }

        return Knows(hero, SwordTechniques.DashCut) && Gap(sim, target) is > NearDash and < FarDash && hero.CanDash && hero.Facing == Toward(sim, target)
            ? new DuelInput(Toward(sim, target), DashPressed: true)
            : input;
    }

    private static bool Knows(DuelHero hero, string technique) => hero.Techniques.Contains(technique);
}
