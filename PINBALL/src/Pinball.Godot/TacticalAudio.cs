using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Pinball.GodotUi;

/// <summary>
/// Sintetizador procedural arcade con AudioStreamGenerator (sin archivos .wav externos).
/// </summary>
public partial class TacticalAudio : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private const float SampleRate = 22050.0f;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.28f;

    public override void _Ready()
    {
        var generator = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.45f
        };
        _player = new AudioStreamPlayer { Stream = generator };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void PlayFlipperClack()
    {
        if (Muted || _playback == null) return;
        PushSweep(240f, 95f, 0.032f, Volume * 0.65f, square: true);
    }

    public void PlayBumperPop()
    {
        if (Muted || _playback == null) return;
        PushSweep(560f, 980f, 0.065f, Volume * 0.72f);
    }

    public void PlaySlingshotBoing()
    {
        if (Muted || _playback == null) return;
        PushSweep(220f, 640f, 0.085f, Volume * 0.70f);
    }

    public void PlayDropTargetSnap()
    {
        if (Muted || _playback == null) return;
        PushSweep(880f, 340f, 0.055f, Volume * 0.68f, square: true);
    }

    public void PlaySpringLaunch()
    {
        if (Muted || _playback == null) return;
        PushSweep(160f, 720f, 0.16f, Volume * 0.75f);
    }

    public void PlayRolloverPing()
    {
        if (Muted || _playback == null) return;
        PushTone(1046f, 0.07f, Volume * 0.55f);
    }

    public void PlayMultiballFanfare()
    {
        if (Muted || _playback == null) return;
        PushTone(523.25f, 0.07f, Volume * 0.75f);
        PushTone(659.25f, 0.07f, Volume * 0.75f);
        PushTone(783.99f, 0.07f, Volume * 0.75f);
        PushTone(1046.5f, 0.16f, Volume * 0.85f);
    }

    public void PlayBallSaveChime()
    {
        if (Muted || _playback == null) return;
        PushTone(660f, 0.07f, Volume * 0.72f);
        PushTone(990f, 0.12f, Volume * 0.78f);
    }

    public void PlayTiltBuzzer()
    {
        if (Muted || _playback == null) return;
        PushSweep(120f, 88f, 0.28f, Volume * 0.88f, square: true);
    }

    public void PlayDrainTone()
    {
        if (Muted || _playback == null) return;
        PushSweep(340f, 95f, 0.26f, Volume * 0.70f);
    }

    public void PlayWarningBlip()
    {
        if (Muted || _playback == null) return;
        PushTone(440f, 0.09f, Volume * 0.70f);
        PushTone(330f, 0.09f, Volume * 0.70f);
    }

    private void PushTone(float frequency, float durationSeconds, float gain)
    {
        if (_playback == null) return;
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = Mathf.Sin(t * frequency * Mathf.Tau) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushSweep(float fStart, float fEnd, float durationSeconds, float gain, bool square = false)
    {
        if (_playback == null) return;
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float frac = (float)i / Math.Max(1, frames);
            float freq = fStart + (fEnd - fStart) * frac;
            phase += freq / SampleRate;
            float raw = square
                ? (Mathf.Sin(phase * Mathf.Tau) >= 0f ? 0.8f : -0.8f)
                : Mathf.Sin(phase * Mathf.Tau);
            float env = 1.0f - frac;
            float sample = raw * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
