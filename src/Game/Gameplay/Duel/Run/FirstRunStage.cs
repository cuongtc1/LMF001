using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Boons;
using LumiFeast.Game.Gameplay.Enemies;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Run;

/// <summary>
/// The first run on screen. All rules live in <see cref="FirstRun"/>. When she walks into another room, everything
/// moves over by the width of a room, the camera with it, and nobody sees it (<see cref="RoomStrip"/>).
/// </summary>
public partial class FirstRunStage : Node2D
{
    private const string OrinLine = "run.orin.";
    private const string SitPose = "camp_sit";
    private const string WinPose = "victory";
    private const string ReportFile = "user://first_run_results.txt";

    private readonly Camera2D _camera = new();
    private readonly Backdrop _backdrop = new();
    private readonly FightView _fight = new();
    private readonly FirstRunHud _hud = new();
    private readonly FirstRunMap _mapView = new();
    private readonly BoonCards _cards = new();
    private readonly RunResultScreen _result = new();
    private readonly HashSet<int> _risen = [];
    private FirstRunScript? _script;
    private RunCamera _view = null!;
    private RoomStrip? _strip;
    private BoonsView? _boons;
    private FirstRun _run = null!;
    private float _groundY;
    private int _resultTicks;

    private static GameData Data => GameServices.Data;

    public override void _Ready()
    {
        if (GameServices.Data is null)
        {
            GameServices.Load();
        }

        _script = FirstRunScript.FromArguments();
        _groundY = Data.Duel.Arena.GroundY;
        _view = new RunCamera(_camera, _groundY);
        AddChild(_backdrop);
        AddChild(_fight);
        AddChild(_camera);
        _camera.Zoom = Vector2.One * Data.Duel.Arena.CameraZoom;
        _camera.MakeCurrent();
        _fight.Setup(Data, _camera);
        AddChild(_hud);
        AddChild(_mapView);
        AddChild(_cards);
        AddChild(_result);
        AddChild(new OffscreenMarkers { Targets = () => _run.Sim.Monsters.Where(monster => monster.IsAlive).Select(monster => new Vector2(monster.X, _groundY - (monster.Def.Body.Height / 2))) });
        Begin(_script?.Seed ?? GameServices.FreshSeed());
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
        if (_run.IsOver)
        {
            if (_resultTicks++ == 0)
            {
                ShowResult();
            }

            _script?.StepResult(this, _run, _resultTicks);
            if (_run.IsOver && _run.Phase == RunPhase.Lost)
            {
                return; // the picture holds still behind the result
            }
        }

        _run.Step(_script?.Decide(_run) ?? PlayerButtons.Read());
        foreach (var item in _run.Events)
        {
            Show(item);
        }

        ShowPose();
        ShowRising();
        _fight.Step();
        _boons!.Step(_run.Sim);
        var shut = _run.Phase == RunPhase.Fight;
        _strip!.Step(shut);
        var (left, right) = _strip!.Edges(shut);
        _view.Step(_run.Sim, left, right);
        _backdrop.Step(_view.Center, _groundY, _strip!.Way);
        _hud.Show(_run.Sim.Hero.Health, _run.Boons.Taken, _run.Friend, _run.Room.Kind == RunRoomKind.Boss ? _run.Sim.Monsters.FirstOrDefault(monster => monster.IsAlive) : null);
        _mapView.Step();
        _script?.Step(this, _run);
    }

    /// <summary>From the meadow, with nothing: also the quick start after a defeat.</summary>
    private void Begin(ulong seed)
    {
        _run = new FirstRun(Data.FirstRun, Data.Duel, Data.AttackSet(Data.Duel.Hero.AttackSet), Data.Boons, seed);
        _resultTicks = 0;
        _risen.Clear();
        _strip?.QueueFree();
        _strip = new RoomStrip(_run.Map, _run.Def.LookOf, _run.Def.ArtOf, _groundY);
        AddChild(_strip);
        MoveChild(_strip, 0);
        _fight.Watch(_run.Sim);
        _boons?.QueueFree();
        _boons = new BoonsView(_run.Boons, _fight.Feel, _fight.Puffs, _groundY);
        AddChild(_boons);
        _hud.Clear();
        _cards.Close();
        _mapView.Map = _run.Map;
        _strip.Begin();
        _backdrop.Show(_run.Def.LookOf(_run.Room), _run.Def.ArtOf(_run.Room), atOnce: true);
        var (left, right) = _strip!.Edges(shut: false);
        _view.JumpTo(_run.Sim, left, right);
    }

    private void Show(in RunEvent item)
    {
        switch (item.Kind)
        {
            case RunEventKind.Entered:
                EnterRoom();
                break;
            case RunEventKind.GatesShut:
                AudioService.Play(SoundIds.GateShut);
                _fight.Feel.Shake(5);
                break;
            case RunEventKind.Cleared:
                AudioService.Play(SoundIds.RoomHealed);
                AudioService.Play(SoundIds.GateOpen);
                break;
            case RunEventKind.ChestOpen:
                AudioService.Play(SoundIds.ChestOpen);
                var chest = _run.Room.Chest!;
                _fight.Puffs.Blow(new Vector2(chest.X, _groundY + chest.Y - 90), new Vector2(0, -520), 0.9f, 9, 12, 30, Puffs.Dust);
                break;
            case RunEventKind.SatDown:
                var fire = _run.Campfire!;
                AudioService.Play(SoundIds.Shrine);
                _cards.Open(fire.Choices, fire.Pointed);
                _hud.Say(GameServices.Messages.Get($"{OrinLine}{fire.Line + 1}"));
                break;
            case RunEventKind.Pointed:
                _cards.Point(_run.Campfire!.Pointed);
                break;
            case RunEventKind.Chosen:
                _cards.Choose();
                _hud.Say(null);
                break;
        }
    }

    private void EnterRoom()
    {
        var shift = _strip!.Enter();
        _view.Shift(shift);
        _fight.EnterRoom(shift);
        _backdrop.Show(_run.Def.LookOf(_run.Room), _run.Def.ArtOf(_run.Room), atOnce: false);
    }

    private void ShowPose()
    {
        _fight.Hero.Pose = _run.Campfire is { IsLeaving: false } ? SitPose : _run.Phase == RunPhase.Won && _run.Sim.Hero is { OnFloor: true, VelocityX: 0 } ? WinPose : null;
        _boons!.FriendSleeps = _run.Phase == RunPhase.Camp;
    }

    /// <summary>A column of light shows where a monster comes out of the ground.</summary>
    private void ShowRising()
    {
        foreach (var monster in _run.Sim.Monsters.Where(monster => _risen.Add(monster.Id)))
        {
            var portal = new SpawnPortal { Position = new Vector2(monster.X, _groundY) };
            portal.Setup(monster.Def.AppearTicks + 10);
            AddChild(portal);
        }
    }

    private void ShowResult()
    {
        var stats = _run.Stats;
        var won = _run.Phase == RunPhase.Won;
        var report = Report();
        AudioService.Play(won ? SoundIds.RunClear : SoundIds.RunDefeat);
        if (_script is null) // the list is for a person's runs
        {
            using var file = FileAccess.FileExists(ReportFile) ? FileAccess.Open(ReportFile, FileAccess.ModeFlags.ReadWrite) : FileAccess.Open(ReportFile, FileAccess.ModeFlags.Write);
            file.SeekEnd();
            file.StoreLine($"{Time.GetDatetimeStringFromSystem()}  {report}");
        }

        var messages = GameServices.Messages;
        var pictures = _run.Boons.Taken.Select(BoonPictures.Get).ToList();
        if (_run.Friend is { } friend)
        {
            var view = Data.Duel.Monsters[friend].View;
            pictures.Add(GameServices.Texture($"{view.Folder}/{view.Healed}"));
        }

        _result.Open(
            won,
            messages.Get(won ? MessageKeys.FirstRunWon : MessageKeys.FirstRunLost),
            messages.Get(won ? MessageKeys.FirstRunWonLine : MessageKeys.FirstRunLostLine),
            [messages.Get(MessageKeys.FirstRunTime, Clock(stats.Ticks)), messages.Get(MessageKeys.FirstRunNumbers, stats.Hits, stats.Dodges, stats.BestRow), messages.Get(MessageKeys.FirstRunReport, report)],
            messages.Get(MessageKeys.FirstRunAgain),
            () => Begin(GameServices.FreshSeed()),
            pictures);
    }

    /// <summary>One line with everything a balance talk needs.</summary>
    private string Report()
    {
        var stats = _run.Stats;
        var end = _run.Phase == RunPhase.Won ? $"won with {_run.Sim.Hero.Health.Current}" : $"lost in {_run.Room.Id}";
        var hits = stats.Hits == 0 ? "none" : string.Join(' ', stats.HitsIn.Select(pair => $"{pair.Key} {pair.Value}"));
        return $"{end}, {Clock(stats.Ticks)}, hits {hits}, dodges {stats.Dodges}/{stats.BestRow}";
    }

    private static string Clock(int ticks) => $"{ticks / 3600}:{ticks / 60 % 60:00}";
}
