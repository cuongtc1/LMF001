using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Duel.Run;
using LumiFeast.Game.Gameplay.Enemies;
using LumiFeast.Game.UI;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Data;
using LumiFeast.Logic.Duel;
using LumiFeast.Logic.Duel.Opening;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>The first six minutes on screen. All rules live in <see cref="OpeningStory"/>; the rooms are drawn like those of the first run.</summary>
public partial class OpeningStage : Node2D
{
    private const string SitPose = "camp_sit";
    private const string ReportFile = "user://opening_results.txt";
    private const string Orin = "orin";
    private const string Thief = "thief";
    private const float LumiHead = 215;
    private const float OrinHead = 365;
    private const float WallHeight = 480;
    private const float MealReach = 84;
    private const float MealHeight = 44;
    private const int AgainAfter = 100;

    /// <summary>The keys of the new move leave when the third wall is down, or a room later.</summary>
    private const int WallsToLearn = 2;
    private static readonly Color LumiPaper = new("fff7e6");
    private static readonly Color OrinPaper = new("dcefff");
    private static readonly Color ThiefPaper = new("ecdcff");
    private static readonly Color Gold = new("ffd36b");
    private static readonly Color ThornDust = new("8a4fb0");

    private readonly Camera2D _camera = new();
    private readonly Backdrop _backdrop = new();
    private readonly FightView _fight = new();
    private readonly OpeningHud _hud = new();
    private readonly SpeechBubble _bubble = new();
    private readonly ThiefView _thief = new();
    private readonly ThornFrontView _front = new();
    private readonly MusicPlayer _music = new();
    private readonly Dictionary<string, OpeningPlaceView> _places = [];
    private readonly HashSet<int> _risen = [];
    private readonly List<Node2D> _meal = [];
    private OpeningScript? _script;
    private RunCamera _view = null!;
    private RoomStrip? _strip;
    private OpeningStory _story = null!;
    private float _groundY;
    private bool _shrineAwake;

    private static GameData Data => GameServices.Data;

    private Vector2 View => new Vector2(UiCommon.ScreenWidth, UiCommon.ScreenHeight) / Data.Duel.Arena.CameraZoom;

    public override void _Ready()
    {
        if (GameServices.Data is null)
        {
            GameServices.Load();
        }

        _script = OpeningScript.FromArguments();
        _groundY = Data.Duel.Arena.GroundY;
        _view = new RunCamera(_camera, _groundY);
        AddChild(_music);
        AddChild(_backdrop);
        AddChild(_thief);
        AddChild(_fight);
        AddChild(_front);
        AddChild(_bubble);
        AddChild(_camera);
        _camera.Zoom = Vector2.One * Data.Duel.Arena.CameraZoom;
        _camera.MakeCurrent();
        _fight.Setup(Data, _camera, Data.Opening.AttackSet);
        AddChild(_hud);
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
        if (_story.EndTicks > AgainAfter && _script is null && Input.IsActionJustPressed(InputActions.AttackLight))
        {
            Begin(GameServices.FreshSeed());
            return;
        }

        _story.Step(_script?.Decide(_story) ?? PlayerButtons.Read());
        foreach (var item in _story.Events)
        {
            Show(item);
        }

        if (_story.EndTicks == 1)
        {
            ShowEnd();
        }

        _fight.Hero.Pose = _story.IsSitting ? SitPose : null;
        ShowRising();
        _fight.Step();
        _strip!.Step(shut: false);
        foreach (var (id, place) in _places.Where(pair => IsInstanceValid(pair.Value)))
        {
            place.Step(_shrineAwake && id == _story.Room.Id);
        }

        var (left, right) = _strip.Edges(_story.Place.Def.NoWayBack && !_story.ThiefHealed);
        _view.Step(_story.Sim, _story.Place.Def.NoWayBack ? 0 : left, right, _story.Front is not null);
        _backdrop.Step(_view.Center, _groundY, _strip.Way);
        _thief.Step(_story.Thief, _story.ThiefHealed, _groundY);
        _front.Step(_story.Front?.X, _groundY);
        _bubble.Step(Mouth(), _view.Center, View);
        _hud.Show(_story.Sim.Hero.Health, _story.Rival?.Health, _story.HasBox, _story.ThiefHealed, _story.Rice, _story.Talk is { Hold: true } || _story.Phase == OpeningPhase.Done);
        _script?.Step(this, _story);
    }

    private void Begin(ulong seed)
    {
        _story = new OpeningStory(Data.Opening, Data.Duel, Data.AttackSet(Data.Opening.AttackSet), seed, _script?.From ?? StartRoom());
        _risen.Clear();
        _places.Clear();
        _meal.ForEach(ball => ball.QueueFree());
        _meal.Clear();
        _shrineAwake = false;
        _fight.Watch(_story.Sim);
        _strip?.QueueFree();
        _strip = new RoomStrip(_story.Map, _story.LookOf, ArtOf, _groundY) { Furnish = Furnish };
        AddChild(_strip);
        MoveChild(_strip, 0);
        _strip.Begin();
        _hud.Clear();
        _bubble.Say(null, LumiPaper, false);
        ShowBackdrop(atOnce: true);
        PlayMusic();
        JumpCamera();
    }

    /// <summary>--room=chase starts there, for a quick look at one part.</summary>
    private static string? StartRoom()
    {
        const string argument = "--room=";
        return OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith(argument, System.StringComparison.Ordinal))?[argument.Length..];
    }

    private void JumpCamera()
    {
        var (left, right) = _strip!.Edges(shut: false);
        _view.JumpTo(_story.Sim, _story.Place.Def.NoWayBack ? 0 : left, right);
    }

    private void Furnish(RoomView room)
    {
        var place = new OpeningPlaceView(_story.PlaceOf(room.Room));
        room.AddChild(place);
        _places[room.Room.Id] = place;
    }

    private RunArtDef ArtOf(RunRoomDef room) => _story.Def.Arts[_story.LookOf(room).Art];

    private void ShowBackdrop(bool atOnce) => _backdrop.Show(_story.LookOf(_story.Room), ArtOf(_story.Room), atOnce);

    private void PlayMusic() => _music.Play(OpeningArt.Music + _story.Place.Def.Music);

    private void Show(in OpeningEvent item)
    {
        var at = new Vector2(item.X, _groundY + item.Y);
        switch (item.Kind)
        {
            case OpeningEventKind.Entered:
                EnterRoom();
                break;
            case OpeningEventKind.Again:
                _fight.Watch(_story.Sim);
                _hud.Dark(false);
                JumpCamera();
                break;
            case OpeningEventKind.Said:
                ShowLine();
                ShowAct();
                break;
            case OpeningEventKind.Rice:
                AudioService.Play(SoundIds.Rice);
                _fight.Puffs.Blow(at - new Vector2(0, 60), new Vector2(0, -260), Mathf.Pi, 7, 7, 26, Puffs.Air);
                break;
            case OpeningEventKind.RiceFell:
                _places[_story.Room.Id].Drop(item.X, item.Y);
                break;
            case OpeningEventKind.Heart:
                AudioService.Play(SoundIds.NewMove);
                _fight.Feel.ShowText(at - new Vector2(120, 330), GameServices.Messages.Get(MessageKeys.OpeningHeart), Gold, 3);
                _fight.Puffs.Blow(at - new Vector2(0, 80), new Vector2(0, -420), Mathf.Pi, 16, 10, 40, Puffs.Air);
                break;
            case OpeningEventKind.WallCut:
                CutWall(item, at);
                break;
            case OpeningEventKind.WallNo:
                AudioService.Play(SoundIds.ThornNo);
                _places[_story.Room.Id].WallAt(item.X).Hit();
                _fight.Puffs.Blow(new Vector2(_story.Sim.Hero.X + (_story.Sim.Hero.Facing * 90), at.Y - 95), new Vector2(-_story.Sim.Hero.Facing * 260, -120), 0.7f, 3, 6, 18, ThornDust);
                break;
            case OpeningEventKind.WallGrew:
                AudioService.Play(SoundIds.ThornGrow);
                _fight.Feel.Shake(6);
                break;
            case OpeningEventKind.Caught:
                AudioService.Play(SoundIds.ThornGrow);
                _fight.Feel.Shake(12);
                break;
            case OpeningEventKind.ShrineReady:
                AudioService.Play(SoundIds.Shrine);
                _shrineAwake = true;
                break;
            case OpeningEventKind.ThiefFled:
                AudioService.Play(SoundIds.ThiefLaugh);
                break;
        }

        if (_story.Phase == OpeningPhase.Down && item.Kind == OpeningEventKind.Said)
        {
            _hud.Dark(true);
        }
    }

    private void EnterRoom()
    {
        var shift = _strip!.Enter();
        _view.Shift(shift);
        _fight.EnterRoom(shift);
        ShowBackdrop(atOnce: false);
        _shrineAwake = false;
        PlayMusic();
        if (_story.Front is not null)
        {
            _hud.ShowKeys(false);
        }
    }

    private void CutWall(in OpeningEvent item, Vector2 at)
    {
        AudioService.Play(SoundIds.ThornCut);
        _fight.Feel.Shake(9);
        var side = _story.Sim.Hero.Facing;
        AddChild(new ThornPieces(WallHeight, side) { Position = at, ZIndex = GameConstants.PlayerZIndex + 1 });
        _fight.Puffs.Blow(at - new Vector2(0, 130), new Vector2(side * 620, -120), 0.8f, 9, 13, 30, ThornDust);
        if (_story.Stats.WallsCut >= WallsToLearn)
        {
            _hud.ShowKeys(false);
        }
    }

    private void ShowLine()
    {
        var line = _story.Talk?.Now;
        var text = line?.Text is { } key ? GameServices.Messages.Get(key, _story.Rice) : null;
        _bubble.Say(text, line?.Who switch { Orin => OrinPaper, Thief => ThiefPaper, _ => LumiPaper }, _story.Talk is { Hold: true });
        if (_places.GetValueOrDefault(_story.Room.Id) is { } place)
        {
            place.OrinSmiles = line is null;
        }
    }

    private void ShowAct()
    {
        switch (_story.Talk?.Now?.Act)
        {
            case OpeningAct.Steal:
                AudioService.Play(SoundIds.Steal);
                _fight.Feel.Shake(6);
                _fight.Puffs.Blow(new Vector2(_story.Sim.Hero.X, _groundY - 90), new Vector2(300, -200), Mathf.Pi, 9, 11, 26, Puffs.Dust);
                break;
            case OpeningAct.Laugh when !_story.ThiefHealed:
                AudioService.Play(SoundIds.ThiefLaugh);
                break;
            case OpeningAct.Learn:
                AudioService.Play(SoundIds.NewMove);
                foreach (var room in _story.Room.Exits.Select(exit => _story.Map.Room(exit.To)).Where(room => _story.PlaceOf(room).Def.CutLook is not null))
                {
                    _strip!.Renew(room);
                }

                _hud.ShowKeys(true);
                _fight.Hero.Flash(Gold);
                _fight.Puffs.Blow(new Vector2(_story.Sim.Hero.X, _groundY - 100), new Vector2(0, -420), Mathf.Pi, 18, 10, 44, Puffs.Air);
                break;
            case OpeningAct.Wither:
                AudioService.Play(SoundIds.RoomHealed);
                if (_story.Place.Def.HealedLook is not null)
                {
                    _strip!.Renew(_story.Room);
                    ShowBackdrop(atOnce: false);
                }

                break;
            case OpeningAct.Share when _story.Rice > 0:
                AudioService.Play(SoundIds.Rice);
                foreach (var x in new[] { _story.Sim.Hero.X + MealReach, _story.Thief.X - MealReach })
                {
                    var ball = new FootSprite(OpeningArt.RiceBall, MealHeight) { Position = new Vector2(x, _groundY - 28), ZIndex = GameConstants.PlayerZIndex + 1 };
                    AddChild(ball);
                    _meal.Add(ball);
                }

                break;
        }
    }

    /// <summary>A column of light shows where a monster comes out of the ground; one that stood there needs none.</summary>
    private void ShowRising()
    {
        foreach (var monster in _story.Sim.Monsters.Where(monster => _risen.Add(monster.Id) && monster.State == DuelMonsterState.Appear && monster != _story.Rival))
        {
            var portal = new SpawnPortal { Position = new Vector2(monster.X, _groundY) };
            portal.Setup(monster.Def.AppearTicks + 10);
            AddChild(portal);
        }
    }

    /// <summary>Over the head of whoever speaks.</summary>
    private Vector2 Mouth() => _story.Talk?.Now?.Who switch
    {
        Orin => new Vector2(_story.Place.Def.OrinX ?? 0, _groundY - OrinHead),
        Thief => _thief.Mouth,
        _ => new Vector2(_story.Sim.Hero.X, _groundY + _story.Sim.Hero.Y - LumiHead),
    };

    private void ShowEnd()
    {
        var stats = _story.Stats;
        var messages = GameServices.Messages;
        AudioService.Play(SoundIds.RunClear);
        _hud.End(
            messages.Get(MessageKeys.OpeningEnd),
            messages.Get(MessageKeys.OpeningEndLine),
            messages.Get(MessageKeys.OpeningAgain),
            _story.Rice,
            _story.Def.RiceTotal);
        if (_script is not null)
        {
            return; // the list is for a person's plays
        }

        using var file = FileAccess.FileExists(ReportFile) ? FileAccess.Open(ReportFile, FileAccess.ModeFlags.ReadWrite) : FileAccess.Open(ReportFile, FileAccess.ModeFlags.Write);
        file.SeekEnd();
        file.StoreLine($"{Time.GetDatetimeStringFromSystem()}  {Clock(stats.Ticks)}, rice {_story.Rice}, hits {stats.Hits}, falls {stats.Downs}, dodges {stats.Dodges}, dash cuts {stats.DashCuts}, walls {stats.WallsCut}, caught {stats.Caught}; {string.Join(' ', stats.RoomTicks.Select(pair => $"{pair.Key} {pair.Value / 60}"))}");
    }

    private static string Clock(int ticks) => $"{ticks / 3600}:{ticks / 60 % 60:00}";
}
