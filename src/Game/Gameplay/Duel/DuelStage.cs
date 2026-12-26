using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Game.Gameplay.Duel.Food;
using LumiFeast.Game.Gameplay.Player;
using LumiFeast.Game.Gameplay.World;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Food;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// The combat test "dodge, parry, unleash" (round 95). All rules live in <see cref="DuelSim"/>; this scene reads the
/// buttons, steps the fight 60 times a second and shows it.
/// </summary>
public partial class DuelStage : Node2D
{
    private const string Background = "assets/backgrounds/chapter_01/honey_forest/far.png";
    private const float BackgroundScroll = 0.15f;
    private const int BackgroundZ = -30;
    private const float CameraRise = 270;
    private const float ChestHeight = 95;
    private const float SwordReach = 110;
    private const float BigShake = 10;
    private const float SmallShake = 3;
    private const int RetryWaitTicks = 40;

    /// <summary>A number key still held down does not start the same fight again and again.</summary>
    private const int KeyRestTicks = 30;
    private const float MistakeWidth = 90;
    private const float MistakeSlowness = 2.2f;
    private const string MistakeKeys = "duel.mistake.";
    private const string LightHit = "hit_light";
    private const string HeavyHit = "hit_heavy";
    private const string Ring = "slash_ring";
    private const float AirSpeed = 1100;
    private const float DustSpeed = 900;
    private static readonly Color BackgroundTint = new(0.62f, 0.68f, 0.8f);
    private static readonly Color FloorColor = new("5b7a52");
    private static readonly Color FloorEdge = new("86a86f");
    private static readonly Color WallColor = new("3c4a4f");
    private static readonly Color ParryColor = new("fff2b0");
    private static readonly Color MistakeColor = new("ffd7a0");
    private static readonly Color HealColor = new("9ff0a0");
    private static readonly Color BlockColor = new("9fc4ff");

    private readonly Dictionary<int, DuelMonsterView> _monsters = [];
    private const string LumiArgument = "--hero=lumi";
    private const string NoTrailArgument = "--no-trail";
    private Node2D _heroNode = null!;
    private IDuelHeroView _hero = null!;
    private readonly GuardArc _guard = new() { ZIndex = GameConstants.PlayerZIndex };
    private readonly Camera2D _camera = new() { PositionSmoothingEnabled = true, PositionSmoothingSpeed = 7 };
    private readonly GameFeel _feel = new();
    private readonly Puffs _puffs = new() { ZIndex = GameConstants.PlayerZIndex + 1 };
    private readonly FloorWaveView _floorWaves = new() { ZIndex = GameConstants.PlayerZIndex + 2 };
    private readonly AttackEffects _attacks = new();
    private readonly DuelHud _hud = new();
    private DuelSim _plain = null!;
    private DuelSim _sim = null!;
    private FoodRun? _food;
    private FoodRunView? _foodView;
    private FoodBot? _foodBot;
    private DuelScript? _script;
    private int _shownWave = -1;
    private DuelState _shownState;
    private int _resultTicks;
    private bool _guardKeyHeld;

    private DuelDef Def => _sim.Def;

    private float GroundY => Def.Arena.GroundY;

    public override void _Ready()
    {
        if (GameServices.Data is null)
        {
            GameServices.Load();
        }

        var data = GameServices.Data!;
        if (AutoplayPath() is { } path)
        {
            _script = new DuelScript(path);
            GameLog.Info(MessageKeys.AutoplayStarted, path);
        }

        var duel = _script is { Spawns.Count: > 0 } ? data.Duel with { Arena = data.Duel.Arena with { Waves = [new DuelWaveDef("test", _script.Spawns)] } } : data.Duel;
        _plain = new DuelSim(duel, data.AttackSet(data.Duel.Hero.AttackSet), Seed(), _script?.Wave ?? 0);
        _sim = _plain;
        if (_script is { NeedsGuard: true })
        {
            _sim.GuardAllowed = true;
            _sim.StartWave(_script.Wave);
        }

        BuildArena();
        BuildHero(data);
        AddChild(_heroNode);
        _heroNode.ZIndex = GameConstants.PlayerZIndex;
        AddChild(_guard);
        AddChild(_floorWaves);
        _floorWaves.Setup(_puffs, GroundY);
        AddChild(_puffs);
        AddChild(_attacks);
        _attacks.Setup(_puffs, _feel, _hero);
        AddChild(_camera);
        _camera.LimitLeft = 0;
        _camera.LimitRight = (int)Def.Arena.Width;
        _camera.Zoom = Vector2.One * Def.Arena.CameraZoom;
        _camera.MakeCurrent();
        AddChild(_feel);
        _feel.Setup(data.Feel, _camera);
        AddChild(_hud);
        _hud.Setup();
        _hud.ShowMode(_sim.GuardAllowed);
        if (_script is { FoodRun: true })
        {
            StartFoodRun(_script.FoodBot is not null);
            _foodBot = _script.FoodBot;
        }

        MoveCamera();
        _camera.ResetSmoothing();
    }

    public override void _PhysicsProcess(double delta)
    {
        var device = _script is not { UsesKeys: false };
        var restarted = device && ReadMenuKeys();
        var input = restarted ? default : device ? ReadDevice() : _foodBot is null ? _script!.Decide(_sim) : _foodBot.Decide(_food!);
        if (_food is null)
        {
            _sim.Step(input);
        }
        else
        {
            _food.Step(input);
        }

        _script?.PressKeys();
        foreach (var item in _sim.Events)
        {
            if (!_attacks.ShowEvent(_sim, item, GroundY))
            {
                ShowEvent(item);
            }

            _foodView?.ShowEvent(item);
            if (item.Kind == DuelEventKind.CallFailed)
            {
                _hud.Food.ShowNoEnergy();
            }
        }

        if (_sim.Hitstop == 0 || _sim.Events.Count > 0)
        {
            ShowBodies();
            _floorWaves.Step(_sim.FloorWaves);
            _attacks.Step(_sim, GroundY);
            _puffs.Step();
        }

        ShowState();
        MoveCamera();
        RunScript();
    }

    private static string? AutoplayPath() =>
        OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith(GameConstants.AutoplayArgument, System.StringComparison.Ordinal))?[GameConstants.AutoplayArgument.Length..];

    private static DuelInput ReadDevice() => new(
        Input.GetAxis(InputActions.MoveLeft, InputActions.MoveRight),
        Input.IsActionJustPressed(InputActions.Jump),
        Input.IsActionPressed(InputActions.Jump),
        Input.IsActionJustPressed(InputActions.Dash),
        Input.IsActionJustPressed(InputActions.AttackLight),
        Input.IsActionJustPressed(InputActions.AttackHeavy),
        Input.IsActionPressed(InputActions.AttackHeavy),
        Input.IsActionJustPressed(InputActions.Guard),
        Input.IsActionPressed(InputActions.MoveDown));

    private ulong Seed() => _script is null ? Time.GetTicksUsec() + (ulong)Time.GetUnixTimeFromSystem() : (ulong)_script.Seed;

    /// <summary>
    /// 1, 2, 3 choose a wave at any time, 4 switches the guard of these waves on or off, 5 and 6 start the food run
    /// with and without food; Z fights again once a fight is over.
    /// </summary>
    /// <returns>True when a fight just started.</returns>
    private bool ReadMenuKeys()
    {
        for (var wave = 0; wave < _plain.Def.Arena.Waves.Count; wave++)
        {
            if (Input.IsPhysicalKeyPressed(Key.Key1 + wave) && (_food is not null || _sim.Wave != wave || _sim.Tick > KeyRestTicks))
            {
                StartWave(wave);
                return true;
            }
        }

        foreach (var withFood in new[] { true, false })
        {
            if (Input.IsPhysicalKeyPressed(withFood ? Key.Key5 : Key.Key6) && (_food?.WithFood != withFood || _sim.Wave > 0 || _sim.Tick > KeyRestTicks))
            {
                StartFoodRun(withFood);
                return true;
            }
        }

        if (_food is null && Input.IsPhysicalKeyPressed(Key.Key4) && !_guardKeyHeld)
        {
            _guardKeyHeld = true;
            _sim.GuardAllowed = !_sim.GuardAllowed;
            StartWave(_sim.Wave);
            return true;
        }

        _guardKeyHeld = Input.IsPhysicalKeyPressed(Key.Key4);

        // a short wait, so mashing Z does not skip the moment that shows what went wrong
        _resultTicks = _sim.State == DuelState.Fighting ? 0 : _resultTicks + 1;
        if (_resultTicks < RetryWaitTicks || !Input.IsActionJustPressed(InputActions.AttackLight))
        {
            return false;
        }

        if (_food is not null)
        {
            StartFoodRun(_food.WithFood);
            return true;
        }

        StartWave(_sim.State == DuelState.Won ? 0 : _sim.Wave);
        return true;
    }

    private void StartWave(int wave)
    {
        ClearViews();
        _sim = _plain;
        _sim.StartWave(wave);
        _hud.ShowMode(_sim.GuardAllowed);
    }

    private void StartFoodRun(bool withFood)
    {
        ClearViews();
        var data = GameServices.Data;
        _food = new FoodRun(data.FoodRun, data.Duel, data.AttackSet(data.Duel.Hero.AttackSet), Seed(), withFood);
        _sim = _food.Sim;
        _foodView = new FoodRunView(_food, _feel, GroundY);
        AddChild(_foodView);
        _hud.Food.Show(_food);
        _hud.ShowFoodRun(withFood);
    }

    private void ClearViews()
    {
        foreach (var view in _monsters.Values.Where(IsInstanceValid))
        {
            view.QueueFree();
        }

        _monsters.Clear();
        _shownWave = -1;
        _food = null;
        _foodView?.QueueFree();
        _foodView = null;
        _hud.Food.Show(null);
    }

    /// <summary>--hero=lumi shows Lumi's Spine rig; without it the stand-in fighter plays.</summary>
    private void BuildHero(GameData data)
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains(LumiArgument))
        {
            var lumi = new SpineDuelHero { TrailOn = !args.Contains(NoTrailArgument) };
            lumi.Setup(data.Character(GameConstants.PlayerCharacterId).SpineView, data.AttackSet(data.Duel.Hero.AttackSet));
            (_hero, _heroNode) = (lumi, lumi);
            return;
        }

        var strips = new SpriteStripView();
        strips.Setup(Def.Hero.View);
        (_hero, _heroNode) = (strips, strips);
    }

    private void BuildArena()
    {
        var width = Def.Arena.Width;
        var background = StageBuilder.AddLayer(this, new LayerDef(Background, BackgroundScroll, BackgroundZ));
        background.Modulate = BackgroundTint; // quiet, so bodies stand out
        AddChild(new ColorRect { Color = FloorColor, Position = new Vector2(-400, GroundY), Size = new Vector2(width + 800, 600), ZIndex = -5 });
        AddChild(new ColorRect { Color = FloorEdge, Position = new Vector2(-400, GroundY), Size = new Vector2(width + 800, 10), ZIndex = -5 });
        AddChild(new ColorRect { Color = WallColor, Position = new Vector2(-400, GroundY - 1400), Size = new Vector2(400, 1400), ZIndex = -5 });
        AddChild(new ColorRect { Color = WallColor, Position = new Vector2(width, GroundY - 1400), Size = new Vector2(400, 1400), ZIndex = -5 });
    }

    private void ShowBodies()
    {
        var hero = _sim.Hero;
        _heroNode.Position = new Vector2(hero.X, GroundY + hero.Y);
        _hero.Ghost = hero is { IsDashing: true, IsSafe: true };
        _guard.Show(hero.Guard, hero.Guard.ParryOpen || hero.GuardHit, hero.Facing, _heroNode.Position);
        _hero.Show(new ViewState(
            hero.Facing,
            hero.VelocityX,
            hero.VelocityY,
            hero.OnFloor,
            hero.IsDashing,
            hero.IsBlinking,
            hero.IsStunned,
            hero.Attack is not null,
            hero.Attack is { } attack ? attack.ViewClip ?? attack.Id : string.Empty,
            hero.SwingId,
            hero.AttackProgress,
            hero.Guard.IsUp,
            false,
            hero.GuardHit,
            hero.Health.IsDead,
            false));
        foreach (var monster in _sim.Monsters.Where(monster => !_monsters.ContainsKey(monster.Id)))
        {
            var view = new DuelMonsterView();
            AddChild(view);
            view.Setup(monster, GameServices.Data.Feel.MonsterPose, _puffs);
            _monsters[monster.Id] = view;
        }

        foreach (var view in _monsters.Values.Where(IsInstanceValid))
        {
            view.Step(GroundY);
        }

        _foodView?.Step();
    }

    private void ShowState()
    {
        _hud.ShowHealth(_sim.Hero.Health);
        if (_shownWave != _sim.Wave)
        {
            _shownWave = _sim.Wave;
            _hud.ShowWave(_sim.Wave, Def.Arena.Waves.Count, Def.Arena.Waves[_sim.Wave].Title);
        }

        if (_shownState != _sim.State)
        {
            _shownState = _sim.State;
            if (_sim.State != DuelState.Fighting)
            {
                ShowResult();
                AudioService.Play(_sim.State == DuelState.Won ? SoundIds.RunClear : SoundIds.RunDefeat);
            }
        }
    }

    private void ShowResult()
    {
        var won = _sim.State == DuelState.Won;
        if (_food is null)
        {
            _hud.ShowResult(won);
        }
        else
        {
            _hud.ShowFoodResult(won, _food.WithFood, _food.Stats);
        }
    }

    private void ShowEvent(in DuelEvent item)
    {
        var at = new Vector2(item.X, GroundY + item.Y - ChestHeight);
        var facing = _sim.Hero.Facing;
        switch (item.Kind)
        {
            case DuelEventKind.Swing:
                AudioService.Play(item.Name is "z3" or "guard_release" ? SoundIds.SwingHeavy : SoundIds.SwingLight);
                break;
            case DuelEventKind.SlashHit:
                ShowSlashHit(item);
                break;
            case DuelEventKind.Dash:
                AudioService.Play(SoundIds.Dash);
                break;
            case DuelEventKind.Jump:
                AudioService.Play(SoundIds.Jump);
                break;
            case DuelEventKind.Land:
                AudioService.Play(SoundIds.Land);
                break;
            case DuelEventKind.Blocked:
                AudioService.Play(SoundIds.GuardBlock);
                _hero.Flash(BlockColor);
                _feel.ShowDamage(at, item.Amount, Colors.LightGray);
                break;
            case DuelEventKind.Parried:
                AudioService.Play(SoundIds.GuardPerfect);
                _hero.Flash(ParryColor);
                _feel.PlayEffect(HeavyHit, at + new Vector2(facing * SwordReach / 2, 0), facing);
                _feel.Shake(BigShake / 2);
                break;
            case DuelEventKind.CleanDodge:
                AudioService.Play(SoundIds.GuardPerfect);
                _hero.Flash(ParryColor);
                _feel.PlayEffect(LightHit, at + new Vector2(facing * SwordReach / 2, 0), facing);
                _feel.ShowText(at + new Vector2(-MistakeWidth, -ChestHeight * 1.9f), GameServices.Messages.Get(MessageKeys.DuelCleanDodge), ParryColor, MistakeSlowness);
                break;
            case DuelEventKind.HeroHurt:
                AudioService.Play(SoundIds.Hurt);
                _hero.Flash(Colors.White);
                _feel.PlayEffect(HeavyHit, at, facing);
                _feel.ShowDamage(at + new Vector2(0, -ChestHeight), item.Amount, Colors.OrangeRed);
                _feel.Shake(BigShake);
                break;
            case DuelEventKind.HeroHealed:
                AudioService.Play(SoundIds.TokenPickup);
                _hero.Flash(HealColor);
                _feel.ShowText(at + new Vector2(0, -ChestHeight), $"+{item.Amount}", HealColor, MistakeSlowness);
                break;
            case DuelEventKind.GuardFailed:
                _feel.ShowText(at + new Vector2(-MistakeWidth, -ChestHeight * 1.9f), GameServices.Messages.Get($"{MistakeKeys}{item.Name}"), MistakeColor, MistakeSlowness);
                break;
            case DuelEventKind.Cue: // the sound comes with the flash, while there is still time to answer
                AudioService.Play(SoundIds.MonsterAttack);
                break;
            case DuelEventKind.Broken:
                AudioService.Play(SoundIds.CrateBreak);
                _feel.PlayEffect(Ring, at, facing);
                _feel.Shake(BigShake);
                break;
            case DuelEventKind.Shove:
                AudioService.Play(SoundIds.SwingHeavy);
                _feel.PlayEffect(Ring, at, facing);
                break;
            case DuelEventKind.Healed:
                AudioService.Play(SoundIds.MonsterHealed);
                break;
            case DuelEventKind.Breath:
                AudioService.Play(SoundIds.BreathIn);
                break;
            case DuelEventKind.AirOut:
                AudioService.Play(SoundIds.AirOut);
                BlowAir(item, 7);
                break;
            case DuelEventKind.Deflated:
                AudioService.Play(SoundIds.Deflated);
                BlowAir(item, 16);
                _feel.PlayEffect(Ring, at, facing);
                _feel.Shake(BigShake / 2);
                break;
            case DuelEventKind.Rush when item.Amount == 1:
                AudioService.Play(SoundIds.Burst);
                _feel.Shake(BigShake / 2);
                break;
            case DuelEventKind.Leap:
                AudioService.Play(SoundIds.Leap);
                BlowDust(item, 4, 0.4f);
                break;
            case DuelEventKind.Stomp:
                AudioService.Play(SoundIds.Stomp);
                BlowDust(item, 7, 1);
                _feel.Shake(BigShake * 1.5f);
                break;
            case DuelEventKind.Phase:
                AudioService.Play(SoundIds.Phase);
                _feel.PlayEffect(Ring, at + new Vector2(0, -ChestHeight), facing);
                _feel.Shake(BigShake / 2);
                break;
        }
    }

    /// <summary>The air leaves where the sword cut: on the hero's side, up and out.</summary>
    private void BlowAir(in DuelEvent item, int count)
    {
        var id = item.MonsterId;
        var body = _sim.Monsters.First(found => found.Id == id).Def.Body;
        var side = _sim.Hero.X < item.X ? -1 : 1;
        _puffs.Blow(new Vector2(item.X + (side * body.Width / 2), GroundY - (body.Height * 0.6f)), new Vector2(side, -0.9f) * AirSpeed, 0.35f, count, body.Width * 0.15f, 40, Puffs.Air);
    }

    /// <param name="strength">1 for a landing.</param>
    private void BlowDust(in DuelEvent item, int count, float strength)
    {
        var id = item.MonsterId;
        var half = _sim.Monsters.First(found => found.Id == id).HalfWidth;
        foreach (var side in new[] { -1, 1 })
        {
            _puffs.Blow(new Vector2(item.X + (side * half * 0.8f), GroundY - 12), new Vector2(side, -0.35f) * DustSpeed * strength, 0.4f, count, half * 0.16f, 28, Puffs.Dust);
        }
    }

    private void ShowSlashHit(in DuelEvent item)
    {
        var strong = item.Name is "z3" or "x_pass" or "guard_release";
        AudioService.Play(strong ? SoundIds.HitHeavy : SoundIds.HitLight);
        if (_monsters.TryGetValue(item.MonsterId, out var view) && IsInstanceValid(view))
        {
            view.Hit();
        }

        // the spark sits where the sword meets the body, not in the middle of the monster
        var side = _sim.Hero.X < item.X ? -1 : 1;
        var id = item.MonsterId;
        var monster = _sim.Monsters.First(found => found.Id == id);
        var at = new Vector2(item.X + (side * monster.HalfWidth * 0.6f), GroundY - Mathf.Min(ChestHeight, monster.Def.Body.Height * 0.7f));
        _feel.PlayEffect(strong ? HeavyHit : LightHit, at, _sim.Hero.Facing);
        _feel.ShowDamage(new Vector2(item.X - 20, GroundY - monster.Def.Body.Height - 60), item.Amount, monster.State == DuelMonsterState.Broken ? Colors.Gold : Colors.White);
        _feel.Shake(strong ? SmallShake * 2 : SmallShake);
    }

    /// <summary>Between the hero and the nearest monster, so both are on screen.</summary>
    private void MoveCamera()
    {
        var hero = _sim.Hero.X;
        var alive = _sim.Monsters.Where(monster => monster.IsAlive).ToList();
        var other = alive.Count > 0 ? alive.Average(monster => monster.X) : _food?.FocusX ?? hero;
        _camera.Position = new Vector2((hero * 0.65f) + (other * 0.35f), GroundY - CameraRise);
    }

    private void RunScript()
    {
        if (_script is null)
        {
            return;
        }

        if (_script.Shot(_sim.Events) is { } name)
        {
            GD.Print($"[duel] {name} hero={_hero.Picture} tick={_sim.Hero.AttackTick} phase={_sim.Hero.Phase}");
            Shoot(name);
        }

        if (_script.Finished)
        {
            GD.Print($"[duel] end wave={_sim.Wave + 1} state={_sim.State} hp={_sim.Hero.Health.Current} monsters={string.Join(' ', _sim.Monsters.Select(monster => monster.Health.Current))}");
            GetTree().Quit();
        }
    }

    /// <summary>The picture of this very tick: it is drawn after the physics step.</summary>
    private async void Shoot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GetViewport().GetTexture().GetImage().SavePng($"user://{name}.png");
    }
}
