using Godot;

namespace LumiFeast.Game.Common;

/// <summary>One piece of music at a time; the next one fades in over the last.</summary>
public partial class MusicPlayer : Node
{
    private const float Loud = -7;
    private const float Silent = -50;
    private const float FadeSeconds = 1.6f;

    private AudioStreamPlayer? _playing;
    private string? _name;

    /// <param name="path">Without its ending; the same piece just goes on.</param>
    public void Play(string path)
    {
        if (path == _name)
        {
            return;
        }

        _name = path;
        Fade(_playing, Silent, last: true);
        var stream = GD.Load<AudioStreamOggVorbis>($"{GameConstants.ResourceRoot}{path}.ogg");
        stream.Loop = true;
        _playing = new AudioStreamPlayer { Stream = stream, VolumeDb = _playing is null ? Loud : Silent };
        AddChild(_playing);
        _playing.Play();
        Fade(_playing, Loud, last: false);
    }

    private void Fade(AudioStreamPlayer? player, float volume, bool last)
    {
        if (player is null)
        {
            return;
        }

        var tween = player.CreateTween();
        tween.TweenProperty(player, "volume_db", volume, FadeSeconds).SetEase(last ? Tween.EaseType.In : Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        if (last)
        {
            tween.TweenCallback(Callable.From(player.QueueFree));
        }
    }
}
