using System;
using Godot;

namespace Atc.GodotUi;

/// <summary>
/// Sintetizador procedural de tonos tácticos sin archivos .wav externos.
/// </summary>
public partial class TacticalAudio : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private const float SampleRate = 22050.0f;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.25f;

    public override void _Ready()
    {
        var generator = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.35f
        };
        _player = new AudioStreamPlayer { Stream = generator };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void PlaySelect() => PlayTone(640, 0.045f, 0.35f);
    public void PlayReadback() => PlayTone(880, 0.06f, 0.4f);
    public void PlayWarning() => PlayTwoTone(780, 620, 0.09f);
    public void PlayCriticalAlert() => PlayTwoTone(1180, 880, 0.14f);
    public void PlayTrafficWarning() => PlayTwoTone(740, 587, 0.08f);
    public void PlayStcaAlert() => PlayTwoTone(1320, 990, 0.12f);
    public void PlayMsawAlert() => PlayTwoTone(920, 460, 0.13f);
    public void PlayMaydayAlert()
    {
        PlayTwoTone(1480, 880, 0.12f);
        PlayTwoTone(1480, 880, 0.12f);
    }
    public void PlayReadbackError() => PlayTwoTone(520, 420, 0.10f);

    private void PlayTwoTone(float f1, float f2, float segmentSeconds)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        PushTone(f1, segmentSeconds, Volume * 0.8f);
        PushTone(f2, segmentSeconds, Volume * 0.8f);
    }

    private void PlayTone(float frequency, float durationSeconds, float gain)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        PushTone(frequency, durationSeconds, gain * Volume);
    }

    private void PushTone(float frequency, float durationSeconds, float gain)
    {
        if (_playback == null)
        {
            return;
        }

        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = Mathf.Sin(t * frequency * Mathf.Tau) * gain * env;
            _playback.PushFrame(new Godot.Vector2(sample, sample));
        }
    }
}
