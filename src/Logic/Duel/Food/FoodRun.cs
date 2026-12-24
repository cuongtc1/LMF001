using LumiFeast.Logic.Data;

namespace LumiFeast.Logic.Duel.Food;

public enum FoodPhase
{
    Fight,

    /// <summary>Choosing a dish, and whether to eat it or to carry it.</summary>
    Pot,
    Cooking,

    /// <summary>The big mushroom gets its supper.</summary>
    Feeding,
}

/// <summary>A beaten monster that waits for food.</summary>
public sealed class Sitter(DuelMonster monster)
{
    public DuelMonster Monster => monster;

    public int Ticks { get; set; }

    /// <summary>How much of its patience is used up.</summary>
    public float Share { get; set; }
}

/// <summary>
/// Four fights with one health bar, on top of <see cref="DuelSim"/>. One dish at a time: eat it and get a rule for the
/// run, or give it to a monster that was finished while broken and get a friend.
/// </summary>
public sealed class FoodRun
{
    public const string FriendHit = "friend";
    private const string ThirdSlash = "z3";
    private const float StandSlack = 40;

    private readonly FoodRunDef _def;
    private readonly AttackSetDef _attacks;
    private readonly List<Sitter> _sitters = [];
    private readonly List<Friend> _friends = [];
    private readonly List<DishDef> _eaten = [];
    private readonly List<ExtraHit> _extraHits = [];
    private int _calmTicks;
    private bool _potDone;
    private bool _carry;
    private int _paidSwing = -1;
    private int _callBuffer;
    private int _eatHeld;
    private int _phaseTicks;
    private int _lastSide;

    /// <param name="withFood">False: the same fights, but a short rest heals as much as a dish would.</param>
    public FoodRun(FoodRunDef def, DuelDef duel, AttackSetDef attacks, ulong seed, bool withFood)
    {
        _def = def;
        _attacks = attacks;
        WithFood = withFood;
        Sim = new DuelSim(def.Soften(duel, withFood), attacks, seed);
        Kitchen = new Kitchen(def.Dishes, def.Dishes.First(dish => dish.Id == def.Lunch));
        Energy = new Energy(def.Energy);
    }

    public FoodRunDef Def => _def;

    public bool WithFood { get; }

    public DuelSim Sim { get; }

    public Kitchen Kitchen { get; }

    public Energy Energy { get; }

    public FoodPhase Phase { get; private set; }

    /// <summary>The front one, which answers the next call, comes first.</summary>
    public IReadOnlyList<Friend> Friends => _friends;

    public IReadOnlyList<Sitter> Sitters => _sitters;

    /// <summary>The dishes whose rules count.</summary>
    public IReadOnlyList<DishDef> Eaten => _eaten;

    public float PotX { get; private set; }

    /// <summary>The dish the player points at, or the one being cooked.</summary>
    public DishDef? Choice { get; private set; }

    /// <summary>How much of the current phase is over.</summary>
    public float CookShare => Phase == FoodPhase.Cooking ? _phaseTicks / (float)_def.Pot.CookTicks : 0;

    /// <summary>The end of the run; null before it.</summary>
    public FeedingScene? Scene { get; private set; }

    public float EatShare => IsOver ? 0 : _eatHeld / (float)_def.EatTicks;

    /// <summary>Where something happens after the last monster is beaten; null: nowhere.</summary>
    public float? FocusX => Phase switch
    {
        FoodPhase.Pot or FoodPhase.Cooking => PotX,
        FoodPhase.Feeding => Scene!.BossX,
        _ => _sitters.Count > 0 ? _sitters.Average(sitter => sitter.Monster.X) : null,
    };

    /// <summary>What the player can tell afterwards.</summary>
    public FoodStats Stats { get; } = new();

    public bool IsOver => Sim.State != DuelState.Fighting;

    /// <summary>The sitting monster that C would feed now.</summary>
    public Sitter? InReach => Kitchen.Bag is null || IsOver ? null : _sitters
        .Where(sitter => MathF.Abs(sitter.Monster.X - Sim.Hero.X) <= _def.ServeReach)
        .MinBy(sitter => MathF.Abs(sitter.Monster.X - Sim.Hero.X));

    public void Step(in DuelInput input)
    {
        var frozen = Sim.Hitstop > 0;
        var wave = Sim.Wave;
        Sim.Step(HeroInput(input));
        if (Sim.Wave != wave)
        {
            _potDone = false;
            _paidSwing = -1; // the swings are counted from the start again
        }

        if (IsOver)
        {
            return;
        }

        if (WithFood)
        {
            _callBuffer = input.FriendPressed ? _def.Friends.BufferTicks : _callBuffer;
            if (!frozen)
            {
                StepFood(input);
            }

            // by index: a hit of the food or a friend can break a monster, and that is news too
            for (var i = 0; i < Sim.Events.Count; i++)
            {
                Answer(Sim.Events[i]);
            }
        }

        _calmTicks = Sim.IsCleared && _sitters.Count == 0 && _friends.All(friend => friend.State != FriendState.Eating) ? _calmTicks + 1 : 0;
        if (!Sim.IsCleared)
        {
            Stats.FightTicks++;
        }
        else if (Stats.HealthAfterFight.Count == Sim.Wave)
        {
            EndFight();
        }

        if (Phase == FoodPhase.Fight && PotIsDue() && _calmTicks >= _def.Pot.CalmTicks && _eatHeld == 0 && Sim.Hero.IsAtEase)
        {
            OpenPot(input);
        }

        Sim.IsHeld = _sitters.Count > 0 || PotIsDue() || Phase != FoodPhase.Fight;
    }

    /// <summary>At the pot the buttons choose a dish; while eating the feet stand still.</summary>
    private DuelInput HeroInput(in DuelInput input) =>
        Phase == FoodPhase.Feeding ? StepBack() : Phase != FoodPhase.Fight ? default : WithFood && WantsToEat(input) ? input with { MoveX = 0 } : input;

    /// <summary>To the place next to the boss, then one look back at it.</summary>
    private DuelInput StepBack()
    {
        var way = Scene!.HeroX - Sim.Hero.X;
        return new DuelInput(MathF.Abs(way) > StandSlack ? MathF.Sign(way) : Sim.Hero.Facing == Scene.BossFacing ? -Scene.BossFacing : 0);
    }

    /// <summary>On the hero's own side when there is room, else on the other one.</summary>
    private float BesideBoss(float bossX)
    {
        var side = Sim.Hero.X < bossX ? -1 : 1;
        var place = bossX + (side * _def.Feeding.Distance);
        return place > StandSlack && place < Sim.Def.Arena.Width - StandSlack ? place : bossX - (side * _def.Feeding.Distance);
    }

    private bool WantsToEat(in DuelInput input) => input.EatHeld && Kitchen.Bag is not null && Sim.Hero.IsAtEase && !Sim.Hero.Health.IsDead;

    private void StepFood(in DuelInput input)
    {
        _phaseTicks++;
        _callBuffer = Math.Max(0, _callBuffer - 1);
        StepFriends();
        StepExtraHits();
        switch (Phase)
        {
            case FoodPhase.Fight:
                StepSitters();
                StepEating(input);
                if (_callBuffer > 0)
                {
                    ServeOrCall();
                }

                break;
            case FoodPhase.Pot:
                StepPot(input);
                break;
            case FoodPhase.Cooking when _phaseTicks >= _def.Pot.CookTicks:
                FinishCooking();
                break;
            case FoodPhase.Feeding when Scene!.Advance(input.JumpHeld):
                ReportScene();
                break;
            case FoodPhase.Feeding when Scene!.IsOver:
                Enter(FoodPhase.Fight);
                break;
        }
    }

    /// <summary>The food side of one event of the fight. Public so a rule can be tested on its own.</summary>
    public void Answer(DuelEvent item)
    {
        if (Sim.Monsters.FirstOrDefault(found => found.Id == item.MonsterId) is not { } monster)
        {
            return;
        }

        switch (item.Kind)
        {
            case DuelEventKind.SlashHit when _attacks.Attacks.Any(attack => attack.Id == item.Name):
                if (_paidSwing != Sim.Hero.SwingId)
                {
                    _paidSwing = Sim.Hero.SwingId;
                    Gain(_def.Energy.PerSwing);
                }

                if (item.Name == ThirdSlash)
                {
                    Trigger(DishTriggers.ThirdSlash, monster);
                }

                break;
            case DuelEventKind.CleanDodge:
                Gain(_def.Energy.PerDodge);
                Trigger(DishTriggers.CleanDodge, monster);
                break;
            case DuelEventKind.Broken:
                Trigger(DishTriggers.Break, monster);
                break;
            case DuelEventKind.SatDown when Monster(monster).IsBoss:
                monster.Feed();
                Stats.Fed.Add(monster.Def.Id);
                Scene = new FeedingScene(_def.Feeding, monster.X, BesideBoss(monster.X));
                Enter(FoodPhase.Feeding);
                ReportScene();
                break;
            case DuelEventKind.SatDown:
                _sitters.Add(new Sitter(monster));
                break;
            case DuelEventKind.Healed when Monster(monster).Drops is { } ingredient:
                Kitchen.Add(ingredient);
                Sim.Report(new DuelEvent(DuelEventKind.Dropped, monster.X, 0, 0, monster.Id, ingredient));
                break;
        }
    }

    private void ReportScene() => Sim.Report(new DuelEvent(DuelEventKind.Feeding, Scene!.BossX, 0, 0, -1, Scene.Step.ToString()));

    private FoodMonsterDef Monster(DuelMonster monster) => _def.Monsters[monster.Def.Id];

    private void Gain(int points)
    {
        if (Energy.Add(points))
        {
            Sim.Report(new DuelEvent(DuelEventKind.Pip, Sim.Hero.X, Sim.Hero.Y));
        }
    }

    private void Trigger(string trigger, DuelMonster monster) =>
        _extraHits.AddRange(_eaten.Where(dish => dish.Trigger == trigger).Select(dish => new ExtraHit(monster, dish) { Left = dish.DelayTicks }));

    private void StepExtraHits()
    {
        foreach (var hit in _extraHits)
        {
            hit.Left--;
        }

        foreach (var hit in _extraHits.Where(hit => hit.Left <= 0 && hit.Monster.IsAlive))
        {
            hit.Monster.TakeSlash(hit.Dish.Damage, hit.Dish.Posture, Sim.Hero.X < hit.Monster.X ? 1 : -1, hit.Dish.Id);
        }

        _extraHits.RemoveAll(hit => hit.Left <= 0);
    }

    private void StepFriends()
    {
        var hero = Sim.Hero;
        var near = Nearest();
        var ahead = near is null ? hero.Facing : near.X < hero.X ? -1 : 1;
        for (var i = 0; i < _friends.Count; i++)
        {
            var friend = _friends[i];
            var place = Math.Clamp(hero.X - (ahead * _def.Friends.Spacing * (i + 1)), friend.Monster.Body.Width / 2, Sim.Def.Arena.Width - (friend.Monster.Body.Width / 2));
            foreach (var monster in friend.Step(place, ahead, Sim.Monsters))
            {
                monster.TakeFriendHit(friend.Help.Damage, friend.Help.Posture, friend.Facing, friend.Help.Push, FriendHit);
                Sim.Freeze(_def.Friends.HitstopTicks);
            }
        }
    }

    private DuelMonster? Nearest() => Sim.Monsters.Where(monster => monster.IsAlive).MinBy(monster => MathF.Abs(monster.X - Sim.Hero.X));

    /// <summary>During a fight a hungry monster waits; its patience counts from the moment nobody attacks any more.</summary>
    private void StepSitters()
    {
        var patience = Kitchen.Bag is null ? _def.SitTicksEmptyBag : _def.SitTicks;
        foreach (var sitter in _sitters.Where(_ => Sim.IsCleared))
        {
            sitter.Ticks++;
            sitter.Share = Math.Min(1, sitter.Ticks / (float)patience);
        }

        foreach (var sitter in _sitters.Where(sitter => sitter.Share >= 1).ToList())
        {
            _sitters.Remove(sitter);
            sitter.Monster.Leave();
        }
    }

    private void StepEating(in DuelInput input)
    {
        _eatHeld = WantsToEat(input) ? _eatHeld + 1 : 0;
        if (_eatHeld >= _def.EatTicks)
        {
            _eatHeld = 0;
            Eat(Kitchen.TakeFromBag()!);
        }
    }

    private void Eat(DishDef dish)
    {
        Stats.Eaten.Add(dish.Id);
        if (!_eaten.Contains(dish))
        {
            _eaten.Add(dish);
        }

        Sim.Report(new DuelEvent(DuelEventKind.Ate, Sim.Hero.X, Sim.Hero.Y, 0, -1, dish.Id));
        Heal();
    }

    private void ServeOrCall()
    {
        if (InReach is { } sitter)
        {
            _callBuffer = 0;
            Serve(sitter);
            return;
        }

        if (_friends.All(friend => friend.State == FriendState.Eating) || Nearest() is not { } target || target.State == DuelMonsterState.Appear)
        {
            return;
        }

        if (Energy.Pips == 0)
        {
            _callBuffer = 0;
            Sim.Report(new DuelEvent(DuelEventKind.CallFailed, Sim.Hero.X, Sim.Hero.Y));
        }
        else if (_friends.Find(friend => friend.IsReady) is { } front && Energy.TryPay())
        {
            _callBuffer = 0;
            front.Call(target);
            _friends.Remove(front);
            _friends.Add(front); // afterwards it steps back, so the other one is in front
            Stats.Calls++;
            Sim.Report(new DuelEvent(DuelEventKind.Called, front.X, 0, 0, front.Id, front.Monster.Id));
        }
    }

    private void Serve(Sitter sitter)
    {
        var monster = sitter.Monster;
        Kitchen.TakeFromBag();
        _sitters.Remove(sitter);
        monster.Feed();
        if (_friends.Count >= _def.Friends.Max)
        {
            _friends.RemoveAt(0);
        }

        _friends.Add(new Friend(monster.Id, monster.Def, Monster(monster).Friend!, _def.Friends, monster.X, monster.Facing));
        Stats.Fed.Add(monster.Def.Id);
        Sim.Report(new DuelEvent(DuelEventKind.Served, monster.X, 0, 0, monster.Id, monster.Def.Id));
        Heal();
    }

    private void EndFight()
    {
        Stats.HealthAfterFight.Add(Sim.Hero.Health.Current);
        if (!WithFood && Sim.Wave + 1 < _def.Waves.Count)
        {
            Heal();
        }
    }

    private void Heal()
    {
        Sim.Hero.Health.Heal(_def.Heal);
        Sim.Report(new DuelEvent(DuelEventKind.HeroHealed, Sim.Hero.X, Sim.Hero.Y, _def.Heal));
    }

    private bool PotIsDue() => WithFood && !_potDone && _def.Pot.BeforeFights.Contains(Sim.Wave + 2) && Sim.IsCleared;

    private void OpenPot(in DuelInput input)
    {
        _potDone = true;
        var hero = Sim.Hero;
        var side = hero.X + (hero.Facing * _def.Pot.Distance * 2) is var far && far > 0 && far < Sim.Def.Arena.Width ? hero.Facing : -hero.Facing;
        PotX = hero.X + (side * _def.Pot.Distance);
        foreach (var found in Kitchen.FillUp(_def.Pot.MinIngredients))
        {
            Sim.Report(new DuelEvent(DuelEventKind.Dropped, PotX, 0, 0, -1, found));
        }

        Choice = Kitchen.Options.FirstOrDefault(dish => !_eaten.Contains(dish)) ?? Kitchen.Options[0];
        _lastSide = MathF.Sign(input.MoveX); // still walking is not choosing
        Enter(FoodPhase.Pot);
        Sim.Report(new DuelEvent(DuelEventKind.PotReady, PotX, 0));
    }

    private void StepPot(in DuelInput input)
    {
        var side = MathF.Sign(input.MoveX);
        var options = Kitchen.Options;
        if (side != 0 && side != _lastSide && options.Count > 1)
        {
            Choice = options[(options.ToList().IndexOf(Choice!) + side + options.Count) % options.Count];
            Sim.Report(new DuelEvent(DuelEventKind.Pointed, PotX, 0));
        }

        _lastSide = side;
        if (_phaseTicks > _def.Pot.RestTicks && (input.SlashPressed || input.GuardPressed))
        {
            _carry = !input.SlashPressed;
            Kitchen.Use(Choice!);
            Enter(FoodPhase.Cooking);
            Sim.Report(new DuelEvent(DuelEventKind.Cooking, PotX, 0, 0, -1, Choice!.Id));
        }
    }

    /// <summary>The bag holds one dish: packing a second one means eating the first.</summary>
    private void FinishCooking()
    {
        var dish = Choice!;
        Choice = null;
        Enter(FoodPhase.Fight);
        if (!_carry)
        {
            Eat(dish);
            return;
        }

        if (Kitchen.TakeFromBag() is { } old)
        {
            Eat(old);
        }

        Kitchen.Pack(dish);
        Sim.Report(new DuelEvent(DuelEventKind.Packed, Sim.Hero.X, Sim.Hero.Y, 0, -1, dish.Id));
    }

    private void Enter(FoodPhase phase)
    {
        Phase = phase;
        _phaseTicks = 0;
        _eatHeld = 0;
    }

    private sealed class ExtraHit(DuelMonster monster, DishDef dish)
    {
        public DuelMonster Monster => monster;

        public DishDef Dish => dish;

        public int Left { get; set; }
    }
}

/// <summary>The results line of a food run.</summary>
public sealed class FoodStats
{
    public List<int> HealthAfterFight { get; } = [];

    public List<string> Eaten { get; } = [];

    public List<string> Fed { get; } = [];

    public int Calls { get; set; }

    /// <summary>Time with a monster still fighting: no pot, no waiting.</summary>
    public int FightTicks { get; set; }
}
