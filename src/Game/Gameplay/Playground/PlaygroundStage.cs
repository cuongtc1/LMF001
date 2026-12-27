using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Playground;

namespace LumiFeast.Game.Gameplay.Playground;

/// <summary>
/// One tall garden to play in: no goal, no end, no cards. It answers one question: is it fun to move and hit here for a
/// few minutes? All rules live in <see cref="PlaySim"/>.
/// </summary>
public partial class PlaygroundStage : Node2D
{
    private const string LookId = "day";
    private const string ReportFile = "user://playground_results.txt";
    private const int ShortestReport = 60 * 20;

    private readonly Camera2D _camera = new();
    private readonly PlayView _view = new();
    private readonly PlaygroundHud _hud = new();
    private PlaygroundScript? _script;
    private PlayCamera _follow = null!;
    private GardenView _garden = null!;
    private PlaySim _sim = null!;
    private int _bells;

    private static GameData Data => GameServices.Data;

    public override void _Ready()
    {
        if (GameServices.Data is null)
        {
            GameServices.Load();
        }

        _script = PlaygroundScript.FromArguments();
        var def = Data.Playground;
        _sim = new PlaySim(def, def.Garden, Data.AttackSet(def.Hero.AttackSet), _script?.Seed ?? GameServices.FreshSeed());
        _garden = new GardenView(def.Garden, Data.FirstRun.Arts[LookId]);
        AddChild(_garden);
        AddChild(_camera);
        _camera.MakeCurrent();
        _follow = new PlayCamera(_camera);
        _follow.JumpTo(_sim);
        AddChild(_view);
        _view.Setup(Data, _camera, _sim, _garden);
        AddChild(_hud);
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
        _sim.Step(_script?.Decide(_sim) ?? PlayerButtons.Read());
        foreach (var item in _sim.Events)
        {
            _bells += item is { Kind: PlayEventKind.Bounce, Name: BounceNames.Bell } ? 1 : 0;
        }

        _view.Step();
        _follow.Step(_sim);
        _garden.Step(_follow.Center);
        _hud.Show(_sim);
        _script?.Step(this, _sim);
    }

    /// <summary>One line for each time a person played: how long is the answer this place was built for.</summary>
    public override void _ExitTree()
    {
        if (_script is not null || _sim.Tick < ShortestReport)
        {
            return;
        }

        using var file = FileAccess.FileExists(ReportFile) ? FileAccess.Open(ReportFile, FileAccess.ModeFlags.ReadWrite) : FileAccess.Open(ReportFile, FileAccess.ModeFlags.Write);
        file.SeekEnd();
        file.StoreLine($"{Time.GetDatetimeStringFromSystem()}  played {_sim.Tick / 3600}:{_sim.Tick / 60 % 60:00}, healed {_sim.HealedCount}, best in the air {_sim.BestAir}, damage {_sim.DamageTaken}, bell {_bells}");
    }
}
