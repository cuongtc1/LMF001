using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Logic.Duel.Opening;
using LumiFeast.Logic.Duel.Run;

namespace LumiFeast.Game.Gameplay.Duel.Opening;

/// <summary>What stands in one room of the opening: thorns, rice balls, the shining heart, the shrine and Orin.</summary>
public partial class OpeningPlaceView : Node2D
{
    private const int ThingLayer = -4;
    private const int PatchLayer = 3;
    private const float RiceHeight = 66;
    private const float HeartHeight = 92;
    private const float ShrineHeight = 380;
    private const float OrinHeight = 350;
    private const float PatchHeight = 78;
    private const float PatchSink = 14;
    private const float PatchFade = 0.02f;
    private const float Float = 9;
    private const float FloatSpeed = 0.06f;
    private const float Lift = 34;
    private const int FallTicks = 34;
    private const float Bounce = 60;
    private const float HandHeight = 120;
    private static readonly Color Asleep = new(0.55f, 0.42f, 0.7f);
    private static readonly Color Shine = new("fff3b0");

    private readonly OpeningPlace _place;
    private readonly Dictionary<OpeningRiceDef, FootSprite> _rice = [];
    private readonly Dictionary<OpeningRiceDef, (float Height, int Tick)> _falling = [];
    private readonly List<ThornWallView> _walls = [];
    private readonly Node2D _patches = new() { ZIndex = PatchLayer };
    private readonly FootSprite? _heart;
    private readonly FootSprite? _shrine;
    private readonly FootSprite? _orin;
    private int _tick;

    public OpeningPlaceView(OpeningPlace place)
    {
        _place = place;
        foreach (var ball in place.Rice)
        {
            _rice[ball] = Add(OpeningArt.RiceBall, RiceHeight, ball.X, ball.Y);
        }

        if (place.Heart is { } heart)
        {
            _heart = Add(OpeningArt.Heart, HeartHeight, heart.X, heart.Y);
        }

        if (place.Def.ShrineX is { } shrine)
        {
            _shrine = Add(OpeningArt.Shrine, ShrineHeight, shrine, 6);
            _shrine.Modulate = Asleep;
        }

        if (place.Def.OrinX is { } orin)
        {
            _orin = Add(OpeningArt.OrinSits, OrinHeight, orin, 16);
            _orin.LooksRight = true;
        }

        AddChild(_patches);
        foreach (var patch in place.Def.Patches ?? [])
        {
            AddPatch(patch);
        }

        foreach (var wall in place.Walls)
        {
            var view = new ThornWallView(wall);
            AddChild(view);
            _walls.Add(view);
        }
    }

    public bool OrinSmiles { get; set; }

    public ThornWallView WallAt(float x) => _walls.First(wall => wall.Wall.Def.X == x);

    /// <summary>The Raccoon loses one here.</summary>
    /// <param name="height">Where he runs.</param>
    public void Drop(float x, float height)
    {
        var ball = _place.Rice.First(ball => ball.X == x);
        _rice[ball] = Add(OpeningArt.RiceBall, RiceHeight, ball.X, ball.Y);
        _falling[ball] = (height - HandHeight, _tick);
    }

    /// <param name="shrineAwake">She can take what is in it.</param>
    public void Step(bool shrineAwake)
    {
        _tick++;
        foreach (var (ball, view) in _rice.Where(pair => IsInstanceValid(pair.Value)).ToList())
        {
            view.Position = new Vector2(ball.X, RiceY(ball));
            if (!_place.Rice.Contains(ball))
            {
                view.QueueFree();
                _rice.Remove(ball);
            }
        }

        if (_heart is not null)
        {
            _heart.Visible = _place.Heart is not null;
            _heart.Position = new Vector2(_heart.Position.X, _place.Def.Heart!.Y - Lift + (Float * Mathf.Sin(_tick * FloatSpeed)));
        }

        if (_shrine is not null)
        {
            _shrine.Show(_place.ShrineUsed ? OpeningArt.ShrineUsed : OpeningArt.Shrine);
            var awake = shrineAwake && !_place.ShrineUsed ? 1 + (0.18f * Mathf.Sin(_tick * 0.12f)) : 1;
            _shrine.Modulate = _shrine.Modulate.Lerp(shrineAwake || _place.ShrineUsed ? new Color(awake, awake, awake) : Asleep, 0.08f);
        }

        if (_orin is not null)
        {
            _orin.Show(OrinSmiles ? OpeningArt.OrinSmiles : OpeningArt.OrinSits);
            _orin.Scale = new Vector2(1, 1 + (0.008f * Mathf.Sin(_tick * 0.035f))); // he breathes
        }

        _patches.Modulate = new Color(1, 1, 1, Mathf.MoveToward(_patches.Modulate.A, _place.Withered ? 0 : 1, PatchFade));
        _walls.ForEach(wall => wall.Step());
        QueueRedraw();
    }

    /// <summary>Light behind the thing that is worth a second visit.</summary>
    public override void _Draw()
    {
        if (_heart is not { Visible: true })
        {
            return;
        }

        var middle = _heart.Position - new Vector2(0, HeartHeight / 2);
        const int rays = 9;
        for (var i = 0; i < rays; i++)
        {
            var turn = (_tick * 0.008f) + (i * Mathf.Tau / rays);
            var far = 120 + (18 * Mathf.Sin((_tick * 0.07f) + (i * 2)));
            DrawPolygon([middle, middle + (Vector2.Right.Rotated(turn - 0.12f) * far), middle + (Vector2.Right.Rotated(turn + 0.12f) * far)], [new Color(Shine, 0.65f), new Color(Shine, 0), new Color(Shine, 0)]);
        }

        DrawCircle(middle, 58, new Color(Shine, 0.28f));
    }

    private float RiceY(OpeningRiceDef ball)
    {
        var rest = ball.Y - Lift + (Float * Mathf.Sin((_tick * FloatSpeed) + ball.X));
        if (!_falling.TryGetValue(ball, out var fall) || _tick - fall.Tick >= FallTicks * 2)
        {
            return rest;
        }

        var way = (_tick - fall.Tick) / (float)FallTicks;
        return way < 1 ? Mathf.Lerp(fall.Height, ball.Y, way * way) : Mathf.Lerp(ball.Y, rest, way - 1) - (Bounce * Mathf.Sin((way - 1) * Mathf.Pi));
    }

    private FootSprite Add(string file, float height, float x, float y)
    {
        var sprite = new FootSprite(file, height) { Position = new Vector2(x, y), ZIndex = ThingLayer };
        AddChild(sprite);
        return sprite;
    }

    /// <summary>As many pictures side by side as fit, a little over each other.</summary>
    private void AddPatch(OpeningPatchDef patch)
    {
        var texture = GameServices.Texture(OpeningArt.ThornPatch);
        var wide = texture.GetWidth() * PatchHeight / texture.GetHeight();
        var count = Mathf.Max(1, Mathf.CeilToInt(patch.Width / (wide * 0.8f)));
        var scale = new Vector2((patch.Width + 30) / count / texture.GetWidth() * (count > 1 ? 1.15f : 1), PatchHeight / texture.GetHeight());
        for (var i = 0; i < count; i++)
        {
            _patches.AddChild(new Sprite2D
            {
                Texture = texture,
                Scale = scale,
                FlipH = i % 2 == 1,
                Position = new Vector2(patch.X - (patch.Width / 2) + (patch.Width * (i + 0.5f) / count), PatchSink - (PatchHeight / 2)),
            });
        }
    }
}
