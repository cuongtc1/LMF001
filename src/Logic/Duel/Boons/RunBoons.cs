using LumiFeast.Logic.Common;

namespace LumiFeast.Logic.Duel.Boons;

/// <summary>
/// What Lumi has found in this run, on top of <see cref="DuelSim"/>: dishes change what a move does, techniques give
/// the sword new moves, and one friend helps. Lives as long as the run; the fights come and go.
/// </summary>
public sealed class RunBoons
{
    /// <summary>The name of a friend's hit in <see cref="DuelEventKind.SlashHit"/>.</summary>
    public const string FriendHit = "friend";
    private const string ThirdSlash = "z3";
    private const int Choices = 3;

    /// <summary>A friend farther away than this was left in another room.</summary>
    private const float LostDistance = 1000;

    private readonly BoonsDef _def;
    private readonly SeededRandom _random;
    private readonly List<string> _taken = [];
    private readonly List<DishDef> _dishes = [];
    private readonly List<ExtraHit> _extraHits = [];
    private readonly List<DuelEvent> _news = [];
    private DuelHero? _hero;
    private string? _friendId;
    private bool _frozen;

    public RunBoons(BoonsDef def, ulong seed)
    {
        _def = def;
        _random = new SeededRandom(seed);
    }

    /// <summary>Dishes and techniques in the order they were found.</summary>
    public IReadOnlyList<string> Taken => _taken;

    /// <summary>Follows Lumi from the first <see cref="Step"/> after <see cref="SetFriend"/>.</summary>
    public Friend? Friend { get; private set; }

    /// <summary>Counts at once; the next <see cref="Step"/> reports it to the view.</summary>
    public void Take(string id, DuelSim sim)
    {
        if (_taken.Contains(id))
        {
            Heal(sim, _def.AgainHeal);
        }
        else
        {
            _taken.Add(id);
            _dishes.AddRange(_def.Dishes.Where(dish => dish.Id == id));
        }

        _news.Add(new DuelEvent(DuelEventKind.BoonTaken, sim.Hero.X, sim.Hero.Y, 0, -1, id));
    }

    /// <summary>For a treasure chest. Only when every dish is eaten one comes again, and then it heals.</summary>
    public string RandomDish()
    {
        var left = Left(_def.Dishes.Select(dish => dish.Id));
        return Pick(left.Count > 0 ? left : [.. _def.Dishes.Select(dish => dish.Id)]);
    }

    /// <summary>A new draw on every call: ask once per campfire.</summary>
    public IReadOnlyList<string> CampfireChoices()
    {
        var techniques = Left(_def.Techniques);
        var all = techniques.Concat(Left(_def.Dishes.Select(dish => dish.Id))).ToList();
        var choices = new List<string>();
        while (choices.Count < Choices && all.Count > 0)
        {
            var next = Pick(choices.Count == 0 && techniques.Count > 0 ? techniques : all);
            choices.Add(next);
            all.Remove(next);
        }

        return choices;
    }

    /// <param name="monsterId">Null: nobody.</param>
    public void SetFriend(string? monsterId)
    {
        _friendId = monsterId;
        Friend = null;
    }

    /// <summary>Call it right after every <see cref="DuelSim.Step"/>: it answers the events of that step.</summary>
    public void Step(DuelSim sim)
    {
        foreach (var item in _news)
        {
            sim.Report(item);
        }

        _news.Clear();
        if (_hero != sim.Hero)
        {
            _hero = sim.Hero;
            _extraHits.Clear();
            _frozen = false;
        }

        if (!_frozen && sim.State == DuelState.Fighting)
        {
            StepFriend(sim);
            StepExtraHits(sim);
        }

        // by index: a hit of a dish or the friend can break a monster, and that is news too
        for (var i = 0; i < sim.Events.Count; i++)
        {
            Answer(sim.Events[i], sim);
        }

        _frozen = sim.Hitstop > 0;
    }

    private static void Heal(DuelSim sim, int amount)
    {
        sim.Hero.Health.Heal(amount);
        sim.Report(new DuelEvent(DuelEventKind.HeroHealed, sim.Hero.X, sim.Hero.Y, amount));
    }

    private List<string> Left(IEnumerable<string> ids) => [.. ids.Where(id => !_taken.Contains(id))];

    private string Pick(List<string> ids) => ids[_random.NextInt(0, ids.Count)];

    private void Answer(DuelEvent item, DuelSim sim)
    {
        if (sim.Monsters.FirstOrDefault(found => found.Id == item.MonsterId) is not { } monster)
        {
            return;
        }

        switch (item.Kind)
        {
            case DuelEventKind.SlashHit when item.Name == ThirdSlash:
                Trigger(DishTriggers.ThirdSlash, monster);
                break;
            case DuelEventKind.CleanDodge:
                Trigger(DishTriggers.CleanDodge, monster);
                if (Friend is { IsReady: true } friend)
                {
                    friend.Join(monster);
                    sim.Report(new DuelEvent(DuelEventKind.FriendRush, friend.X, 0, 0, -1, friend.Monster.Id));
                }

                break;
            case DuelEventKind.Broken:
                Trigger(DishTriggers.Break, monster);
                break;
        }
    }

    private void Trigger(string trigger, DuelMonster monster) =>
        _extraHits.AddRange(_dishes.Where(dish => dish.Trigger == trigger).Select(dish => new ExtraHit(monster, dish) { Left = dish.DelayTicks }));

    private void StepExtraHits(DuelSim sim)
    {
        foreach (var hit in _extraHits)
        {
            hit.Left--;
        }

        foreach (var hit in _extraHits.Where(hit => hit.Left <= 0 && hit.Monster.IsAlive))
        {
            hit.Monster.TakeSlash(hit.Dish.Damage, hit.Dish.Posture, sim.Hero.X < hit.Monster.X ? 1 : -1, hit.Dish.Id);
        }

        _extraHits.RemoveAll(hit => hit.Left <= 0);
    }

    private void StepFriend(DuelSim sim)
    {
        if (_friendId is null)
        {
            return;
        }

        var hero = sim.Hero;
        var monster = sim.Def.Monsters[_friendId];
        var near = sim.Monsters.Where(other => other.IsAlive).MinBy(other => MathF.Abs(other.X - hero.X));
        var ahead = near is null ? hero.Facing : near.X < hero.X ? -1 : 1;
        var half = monster.Body.Width / 2;
        var place = Math.Clamp(hero.X - (ahead * _def.FriendRules.Spacing), half, sim.Def.Arena.Width - half);
        Friend ??= new Friend(monster, _def.Friends[_friendId], _def.FriendRules, place, ahead);
        if (Friend.State == FriendState.Follow && MathF.Abs(Friend.X - place) > LostDistance)
        {
            Friend.Place(place, ahead);
        }

        var resting = !Friend.IsReady;
        foreach (var hit in Friend.Step(place, ahead, sim.Monsters))
        {
            var boss = _def.FriendRules.NeverStops.Contains(hit.Def.Id);
            hit.TakeFriendHit(Friend.Help.Damage, boss ? Friend.Help.BossPosture : Friend.Help.Posture, Friend.Facing, Friend.Help.Push, !boss, FriendHit);
            sim.Freeze(_def.FriendRules.HitstopTicks);
        }

        if (resting && Friend.IsReady)
        {
            sim.Report(new DuelEvent(DuelEventKind.FriendReady, Friend.X, 0, 0, -1, Friend.Monster.Id));
        }
    }

    private sealed class ExtraHit(DuelMonster monster, DishDef dish)
    {
        public DuelMonster Monster => monster;

        public DishDef Dish => dish;

        public int Left { get; set; }
    }
}
