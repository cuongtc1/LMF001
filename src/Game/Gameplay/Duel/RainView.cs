using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LumiFeast.Game.Common;
using LumiFeast.Game.Gameplay.Combat;
using LumiFeast.Logic.Common;
using LumiFeast.Logic.Duel;

namespace LumiFeast.Game.Gameplay.Duel;

/// <summary>
/// The blue attack: during the warning the light goes and a blue glow rises from the whole floor, then drops fall
/// everywhere, behind the bodies and the signs. They burst on the raised guard and leave a dry place under it. Only a
/// picture: the rule is <see cref="DuelHero.StandInRain"/>.
/// </summary>
public partial class RainView : Node2D
{
    private const float ViewHeight = 1000;
    private const float DropSpeed = 1500;
    private const float Slant = -130;
    private const int DropsPerTick = 2;
    private const int FallTicks = (int)(ViewHeight / DropSpeed / TickSeconds);
    private const float DomeWidth = 105;
    private const float DomeTop = 205;
    private const float DarkTo = 0.4f;
    private const float GlowTo = 0.55f;
    private const float Fade = 0.04f;
    private const float GlowHeight = 230;

    /// <summary>The glow is strongest at the floor line, which lies this far down in it.</summary>
    private const float GlowLine = 0.86f;
    private const int CaughtSoundTicks = 7;
    private const int FallSoundTicks = 24;
    private const float DropHeight = 44;
    private const int BurstEvery = 4;
    private const string DropPicture = "assets/vfx/common/spore_drop.png";
    private const string Burst = "spore_burst";
    private const float TickSeconds = 1f / 60f;
    private const int BehindSigns = -6;

    private static readonly Color Dark = new("0a1c4a");
    private static readonly Color Glow = new("4f9dff");
    private static readonly Color Tail = new("bfe4ff");
    private static readonly Color Pale = new(1, 1, 1, 0.75f);

    private readonly List<Vector2> _drops = [];
    private readonly RandomNumberGenerator _random = new();
    private readonly ColorRect _dark = new() { Color = Dark, MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly TextureRect _glow = new()
    {
        Texture = new GradientTexture2D { Width = 4, Height = 128, FillFrom = Vector2.Zero, FillTo = Vector2.Down, Gradient = new Gradient { Offsets = [0, GlowLine, 1], Colors = [new Color(Glow, 0), Glow, new Color(Glow, 0)] } },
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    private readonly Node2D _falling = new();
    private Puffs _puffs = null!;
    private GameFeel _feel = null!;

    /// <summary>A drop burst on the guard; not for every single one, so it stays a beat.</summary>
    public event Action? Caught;

    private float _shown;
    private int _tick;
    private int _landed;

    public void Setup(Puffs puffs, GameFeel feel)
    {
        _feel = feel;
        _puffs = puffs;
        ZIndex = BehindSigns;
        AddChild(_dark);
        AddChild(_glow);
        AddChild(_falling);
        _falling.Draw += DrawDrops;
    }

    /// <summary>One tick. Call it only while the fight is not frozen.</summary>
    public void Step(DuelSim sim, float groundY)
    {
        _tick++;
        var monster = sim.Monsters.FirstOrDefault(found => found is { IsAttacking: true, Move.Rain: not null });
        _shown = Mathf.MoveToward(_shown, monster is null ? 0 : 1, Fade);
        ShowLight(sim.Space.Width, groundY);
        // a drop is on its way for a while: the first ones land when the rain starts to count, the last ones when it ends
        if (monster is not null && (monster.IsRaining ? monster.TicksLeft > FallTicks : monster.TicksLeft <= FallTicks))
        {
            Pour(groundY);
        }

        Fall(sim.Hero, groundY);
        _falling.QueueRedraw();
    }

    private void DrawDrops()
    {
        var way = new Vector2(Slant, DropSpeed).Normalized();
        var picture = GameServices.Texture(DropPicture);
        var size = picture.GetSize() * (DropHeight / picture.GetHeight());
        foreach (var drop in _drops)
        {
            _falling.DrawSetTransform(drop, way.Angle() - (Mathf.Pi / 2), Vector2.One);
            _falling.DrawLine(new Vector2(0, -DropHeight * 1.9f), new Vector2(0, -DropHeight * 0.8f), new Color(Tail, 0.45f), 3);
            _falling.DrawTextureRect(picture, new Rect2(-size.X / 2, -size.Y, size), false, Pale);
        }
    }

    private void ShowLight(float width, float groundY)
    {
        _dark.Position = new Vector2(-400, groundY - 1400);
        _dark.Size = new Vector2(width + 800, 1400);
        _dark.Color = new Color(Dark, _shown * DarkTo);
        var beat = 0.75f + (0.25f * Mathf.Sin(_tick * 0.21f));
        _glow.Position = new Vector2(-400, groundY - (GlowHeight * GlowLine));
        _glow.Size = new Vector2(width + 800, GlowHeight);
        _glow.Modulate = new Color(1, 1, 1, _shown * GlowTo * beat);
    }

    private void Pour(float groundY)
    {
        var view = GetViewport().GetCamera2D();
        var half = GetViewportRect().Size.X / view.Zoom.X / 2;
        for (var i = 0; i < DropsPerTick; i++)
        {
            _drops.Add(new Vector2(view.GetScreenCenterPosition().X + _random.RandfRange(-half - 100, half + 200), groundY - ViewHeight + _random.RandfRange(-60, 60)));
        }

        if (_tick % FallSoundTicks == 0)
        {
            AudioService.Play(SoundIds.RainFall);
        }
    }

    private void Fall(DuelHero hero, float groundY)
    {
        for (var i = _drops.Count - 1; i >= 0; i--)
        {
            _drops[i] += new Vector2(Slant, DropSpeed) * TickSeconds;
            var side = _drops[i].X - hero.X;
            var caught = hero.Guard.IsUp && Mathf.Abs(side) < DomeWidth && _drops[i].Y > groundY + hero.Y - DomeTop + (Mathf.Abs(side) * 0.6f);
            if (!caught && _drops[i].Y < groundY)
            {
                continue;
            }

            if (caught)
            {
                _puffs.Blow(_drops[i], new Vector2(side * 5, -420), 0.7f, 2, 6, 16, Puffs.Blue);
                if (_tick % CaughtSoundTicks == 0)
                {
                    AudioService.Play(SoundIds.DropCaught);
                    Caught?.Invoke();
                }
            }
            else if (_landed++ % BurstEvery == 0)
            {
                _feel.PlayEffect(Burst, _drops[i], 1);
            }
            else
            {
                _puffs.Blow(_drops[i], new Vector2(0, -190), 0.9f, 1, 7, 13, Puffs.Blue);
            }

            _drops.RemoveAt(i);
        }
    }
}
