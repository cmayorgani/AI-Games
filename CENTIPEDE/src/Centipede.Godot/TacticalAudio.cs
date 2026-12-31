using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Centipede.GodotUi;

/// <summary>
/// Sintetizador procedural arcade con AudioStreamGenerator (sin archivos externos).
/// </summary>
public partial class TacticalAudio : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private const float SampleRate = 22050.0f;
    private uint _noiseSeed = 0x51A7B3C9u;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.24f;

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

    public void PlayLaserPip() => PushSweep(1380f, 520f, 0.045f, Volume * 0.45f, square: true);

    public void PlayMushroomCrunch(bool destroyed)
    {
        if (destroyed)
        {
            PushNoiseBurst(0.06f, Volume * 0.40f, 340f);
        }
        else
        {
            PushTone(290f, 0.032f, Volume * 0.30f);
        }
    }

    public void PlaySegmentSplit(bool isHead)
    {
        if (isHead)
        {
            PushSweep(520f, 1140f, 0.075f, Volume * 0.55f, square: false);
        }
        else
        {
            PushSweep(740f, 380f, 0.055f, Volume * 0.42f, square: true);
        }
    }

    public void PlaySpiderWarble()
    {
        PushWarble(420f, 880f, 0.14f, Volume * 0.48f);
    }

    public void PlayFleaDrop(bool destroyed)
    {
        if (destroyed)
        {
            PushSweep(980f, 240f, 0.12f, Volume * 0.55f, square: false);
        }
        else
        {
            PushSweep(880f, 1280f, 0.055f, Volume * 0.42f, square: true);
        }
    }

    public void PlayScorpionHiss()
    {
        PushNoiseBurst(0.16f, Volume * 0.45f, 1240f);
    }

    public void PlayPoisonDive() => PushSweep(660f, 210f, 0.12f, Volume * 0.42f, square: true);

    public void PlayLifeLostBurst()
    {
        PushNoiseBurst(0.14f, Volume * 0.65f, 180f);
        PushSweep(340f, 95f, 0.22f, Volume * 0.55f, square: true);
    }

    public void PlayExtraLifeChime()
    {
        PushTone(523.25f, 0.07f, Volume * 0.55f);
        PushTone(659.25f, 0.07f, Volume * 0.55f);
        PushTone(783.99f, 0.07f, Volume * 0.55f);
        PushTone(1046.5f, 0.12f, Volume * 0.60f);
    }

    public void PlayWaveFanfare()
    {
        PushTone(440f, 0.06f, Volume * 0.50f);
        PushTone(554.37f, 0.06f, Volume * 0.50f);
        PushTone(659.25f, 0.06f, Volume * 0.50f);
        PushTone(880f, 0.11f, Volume * 0.55f);
    }

    public void PlayMushroomRegen() => PushTone(620f, 0.025f, Volume * 0.20f);

    private void PushTone(float frequency, float durationSeconds, float gain)
    {
        if (Muted || _playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = Mathf.Sin(t * frequency * Mathf.Tau) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushSweep(float startFreq, float endFreq, float durationSeconds, float gain, bool square)
    {
        if (Muted || _playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float p = (float)i / Math.Max(1, frames);
            float freq = Mathf.Lerp(startFreq, endFreq, p);
            phase += freq * Mathf.Tau / SampleRate;
            float raw = square ? (Mathf.Sin(phase) >= 0f ? 0.65f : -0.65f) : Mathf.Sin(phase);
            float env = 1.0f - p;
            float sample = raw * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushWarble(float minFreq, float maxFreq, float durationSeconds, float gain)
    {
        if (Muted || _playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float p = (float)i / Math.Max(1, frames);
            float freq = Mathf.Lerp(minFreq, maxFreq, 0.5f + 0.5f * Mathf.Sin(t * 48f * Mathf.Tau));
            phase += freq * Mathf.Tau / SampleRate;
            float env = 1.0f - p;
            float sample = Mathf.Sin(phase) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushNoiseBurst(float durationSeconds, float gain, float baseToneFreq)
    {
        if (Muted || _playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float p = (float)i / Math.Max(1, frames);
            float noise = NextNoise();
            float tone = Mathf.Sin(t * baseToneFreq * Mathf.Tau);
            float env = 1.0f - p;
            float sample = (noise * 0.55f + tone * 0.45f) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private float NextNoise()
    {
        _noiseSeed ^= _noiseSeed << 13;
        _noiseSeed ^= _noiseSeed >> 17;
        _noiseSeed ^= _noiseSeed << 5;
        return ((_noiseSeed & 0xFFFFu) / 32767.5f) - 1.0f;
    }
}
