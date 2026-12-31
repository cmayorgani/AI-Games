using System;
using global::Godot;
using GodotVec2 = global::Godot.Vector2;

namespace Pong.Godot;

/// <summary>
/// Sintetizador procedural retro con AudioStreamGenerator (sin archivos externos).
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

    public void PlayPaddleLeft(double spin = 0.0)
    {
        if (Muted || _playback == null) return;
        float pitchShift = (float)Math.Clamp(spin * 45.0, -55.0, 75.0);
        PushTone(480f + pitchShift, 0.055f, Volume * 0.72f, square: true);
    }

    public void PlayPaddleRight(double spin = 0.0)
    {
        if (Muted || _playback == null) return;
        float pitchShift = (float)Math.Clamp(spin * 45.0, -55.0, 75.0);
        PushTone(580f + pitchShift, 0.055f, Volume * 0.72f, square: true);
    }

    public void PlayWallBounce()
    {
        if (Muted || _playback == null) return;
        PushTone(240f, 0.04f, Volume * 0.52f, square: true);
    }

    public void PlayPortalWrap()
    {
        if (Muted || _playback == null) return;
        PushSweep(360f, 760f, 0.065f, Volume * 0.55f);
    }

    public void PlayBumperHit()
    {
        if (Muted || _playback == null) return;
        PushSweep(520f, 960f, 0.075f, Volume * 0.75f);
    }

    public void PlayMultiballSpawn()
    {
        if (Muted || _playback == null) return;
        PushTone(523.25f, 0.055f, Volume * 0.72f, square: true);
        PushTone(659.25f, 0.055f, Volume * 0.72f, square: true);
        PushTone(783.99f, 0.09f, Volume * 0.78f, square: true);
    }

    public void PlayServeRelease()
    {
        if (Muted || _playback == null) return;
        PushTone(330f, 0.045f, Volume * 0.45f);
    }

    public void PlayPointScored()
    {
        if (Muted || _playback == null) return;
        PushSweep(320f, 140f, 0.20f, Volume * 0.72f, square: true);
    }

    public void PlayVictory()
    {
        if (Muted || _playback == null) return;
        PushTone(523.25f, 0.08f, Volume * 0.80f, square: true);
        PushTone(659.25f, 0.08f, Volume * 0.80f, square: true);
        PushTone(783.99f, 0.08f, Volume * 0.80f, square: true);
        PushTone(1046.5f, 0.22f, Volume * 0.88f, square: true);
    }

    private void PushTone(float frequency, float durationSeconds, float gain, bool square = false)
    {
        if (_playback == null) return;
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float env = 1.0f - ((float)i / Math.Max(1, frames));
            float wave = Mathf.Sin(t * frequency * Mathf.Tau);
            float raw = square ? (wave >= 0f ? 0.75f : -0.75f) : wave;
            float sample = raw * gain * env;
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
            float freq = fStart + ((fEnd - fStart) * frac);
            phase += freq / SampleRate;
            float wave = Mathf.Sin(phase * Mathf.Tau);
            float raw = square ? (wave >= 0f ? 0.78f : -0.78f) : wave;
            float env = 1.0f - frac;
            float sample = raw * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
