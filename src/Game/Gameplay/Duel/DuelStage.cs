using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Boons;
using LumiFeast.Game.Gameplay.World;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Boons;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// The combat test "dodge, parry, unleash" (round 95): three fights on a plain floor. All rules live in
/// <see cref="DuelSim"/>; this scene reads the buttons, steps the fight 60 times a second and shows it.
/// </summary>
public partial class DuelStage : Node2D
{
    private const string Background = "assets/backgrounds/chapter_01/honey_forest/far.png";
    private const float BackgroundScroll = 0.15f;
    private const int BackgroundZ = -30;
    private const float CameraRise = 270;
    private const int RetryWaitTicks = 40;

    /// <summary>A number key still held down does not start the same fight again and again.</summary>
    private const int KeyRestTicks = 30;
    private static readonly Color BackgroundTint = new(0.62f, 0.68f, 0.8f);
    private static readonly Color FloorColor = new("5b7a52");
    private static readonly Color FloorEdge = new("86a86f");
    private static readonly Color WallColor = new("3c4a4f");

    private readonly Camera2D _camera = new() { PositionSmoothingEnabled = true, PositionSmoothingSpeed = 7 };
    private readonly FightView _fight = new();
    private readonly DuelHud _hud = new();
    private DuelSim _sim = null!;
    private DuelScript? _script;
    private RunBoons _boons = null!;
    private BoonsView _boonsView = null!;
    private readonly BoonCards _cards = new();
    private int _shownWave = -1;
    private DuelState _shownState;
    private int _resultTicks;
    private bool _guardKeyHeld;

    private DuelArenaDef Arena => _sim.Def.Arena;

    public override void _Ready()
    {
        if (GameServices.Data is null)
        {
            GameServices.Load();
        }

        var data = GameServices.Data!;
        _script = DuelScript.FromArguments();
        var duel = _script is { Spawns.Count: > 0 } ? data.Duel with { Arena = data.Duel.Arena with { Waves = [new DuelWaveDef("test", _script.Spawns)] } } : data.Duel;
        var seed = _script?.Seed ?? GameServices.FreshSeed();
        _sim = new DuelSim(duel, data.AttackSet(data.Duel.Hero.AttackSet), seed, _script?.Wave ?? 0);
        if (_script is { NeedsGuard: true })
        {
            _sim.GuardAllowed = true;
            _sim.StartWave(_script.Wave);
        }

        BuildArena();
        AddChild(_fight);
        AddChild(_camera);
        _camera.LimitLeft = 0;
        _camera.LimitRight = (int)Arena.Width;
        _camera.Zoom = Vector2.One * Arena.CameraZoom;
        _camera.MakeCurrent();
        _fight.Setup(data, _camera);
        _fight.Watch(_sim);
        AddChild(_hud);
        _hud.Setup();
        _hud.ShowMode(_sim.GuardAllowed);
        _boons = new RunBoons(data.Boons, seed);
        _boonsView = new BoonsView(_boons, _fight.Feel, _fight.Puffs, Arena.GroundY);
        AddChild(_boonsView);
        if (_script is not null)
        {
            _script.Equip(_boons, _sim);
            _boonsView.FriendSleeps = _script.HasCards;
            AddChild(_cards);
        }

        MoveCamera();
        _camera.ResetSmoothing();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusIn)
        {
            PlayerButtons.LetGo();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        var device = _script is not { UsesKeys: false };
        var restarted = device && ReadMenuKeys();
        _sim.Step(restarted ? default : device ? PlayerButtons.Read() : _script!.Decide(_sim));
        _boons.Step(_sim);
        _script?.PressKeys();
        _fight.Step();
        _boonsView.Step(_sim);
        _script?.StepCards(_cards);
        ShowState();
        MoveCamera();
        RunScript();
    }

    /// <summary>1, 2, 3 choose a wave at any time, 4 switches the guard on or off; Z fights again once a fight is over.</summary>
    /// <returns>True when a fight just started.</returns>
    private bool ReadMenuKeys()
    {
        for (var wave = 0; wave < Arena.Waves.Count; wave++)
        {
            if (Input.IsPhysicalKeyPressed(Key.Key1 + wave) && (_sim.Wave != wave || _sim.Tick > KeyRestTicks))
            {
                StartWave(wave);
                return true;
            }
        }

        if (Input.IsPhysicalKeyPressed(Key.Key4) && !_guardKeyHeld)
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

        StartWave(_sim.State == DuelState.Won ? 0 : _sim.Wave);
        return true;
    }

    private void StartWave(int wave)
    {
        _sim.StartWave(wave);
        _fight.Watch(_sim);
        _shownWave = -1;
        _hud.ShowMode(_sim.GuardAllowed);
    }

    private void BuildArena()
    {
        var (width, groundY) = (Arena.Width, Arena.GroundY);
        var background = StageBuilder.AddLayer(this, new LayerDef(Background, BackgroundScroll, BackgroundZ));
        background.Modulate = BackgroundTint; // quiet, so bodies stand out
        AddChild(new ColorRect { Color = FloorColor, Position = new Vector2(-400, groundY), Size = new Vector2(width + 800, 600), ZIndex = -5 });
        AddChild(new ColorRect { Color = FloorEdge, Position = new Vector2(-400, groundY), Size = new Vector2(width + 800, 10), ZIndex = -5 });
        AddChild(new ColorRect { Color = WallColor, Position = new Vector2(-400, groundY - 1400), Size = new Vector2(400, 1400), ZIndex = -5 });
        AddChild(new ColorRect { Color = WallColor, Position = new Vector2(width, groundY - 1400), Size = new Vector2(400, 1400), ZIndex = -5 });
    }

    private void ShowState()
    {
        _hud.ShowHealth(_sim.Hero.Health);
        if (_shownWave != _sim.Wave)
        {
            _shownWave = _sim.Wave;
            _hud.ShowWave(_sim.Wave, Arena.Waves.Count, Arena.Waves[_sim.Wave].Title);
        }

        if (_shownState != _sim.State)
        {
            _shownState = _sim.State;
            if (_sim.State != DuelState.Fighting)
            {
                _hud.ShowResult(_sim.State == DuelState.Won);
                AudioService.Play(_sim.State == DuelState.Won ? SoundIds.RunClear : SoundIds.RunDefeat);
            }
        }
    }

    /// <summary>Between the hero and the nearest monster, so both are on screen.</summary>
    private void MoveCamera()
    {
        var hero = _sim.Hero.X;
        var alive = _sim.Monsters.Where(monster => monster.IsAlive).ToList();
        var other = alive.Count > 0 ? alive.Average(monster => monster.X) : hero;
        _camera.Position = new Vector2((hero * 0.65f) + (other * 0.35f), Arena.GroundY - CameraRise);
    }

    private void RunScript()
    {
        if (_script is null)
        {
            return;
        }

        if (_script.Shot(_sim.Events) is { } name)
        {
            GD.Print($"[duel] {name} hero={_fight.Hero.Picture} tick={_sim.Hero.AttackTick} phase={_sim.Hero.Phase}");
            Screenshots.Take(this, name);
        }

        if (_script.Finished)
        {
            GD.Print($"[duel] end wave={_sim.Wave + 1} state={_sim.State} hp={_sim.Hero.Health.Current} monsters={string.Join(' ', _sim.Monsters.Select(monster => monster.Health.Current))}");
            GetTree().Quit();
        }
    }
}
