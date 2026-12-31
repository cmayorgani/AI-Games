using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

/// <summary>
/// Sintetizador procedural de audio hípico usando AudioStreamGenerator (sin archivos externos).
/// </summary>
public partial class TacticalAudio : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private const float SampleRate = 22050.0f;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.24f;

    public override void _Ready()
    {
        var generator = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.6f
        };
        _player = new AudioStreamPlayer { Stream = generator };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void PlaySelect() => PushTone(620f, 0.045f, Volume * 0.45f, waveform: 0);

    public void PlayBugleFanfare()
    {
        if (Muted || _playback == null)
        {
            return;
        }

        // Fanfarria breve de arrancadero: Do-Mi-Sol-Do
        PushTone(523.25f, 0.09f, Volume * 0.55f, waveform: 1);
        PushSilence(0.015f);
        PushTone(659.25f, 0.09f, Volume * 0.55f, waveform: 1);
        PushSilence(0.015f);
        PushTone(783.99f, 0.11f, Volume * 0.60f, waveform: 1);
        PushSilence(0.015f);
        PushTone(1046.50f, 0.16f, Volume * 0.65f, waveform: 1);
    }

    public void PlayGateClang()
    {
        if (Muted || _playback == null)
        {
            return;
        }

        // Golpe metálico de compuerta
        PushNoiseBurst(0.07f, Volume * 0.55f);
        PushTone(310f, 0.055f, Volume * 0.5f, waveform: 2);
    }

    public void PlayHoofbeat(float speedNormalized)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        float clamped = Mathf.Clamp(speedNormalized, 0.3f, 1.4f);
        float freq = 145f + clamped * 45f;
        PushTone(freq, 0.025f, Volume * 0.22f, waveform: 2);
        PushSilence(0.018f);
        PushTone(freq * 1.18f, 0.022f, Volume * 0.16f, waveform: 2);
    }

    public void PlaySprintCue()
    {
        if (Muted || _playback == null)
        {
            return;
        }

        PushTone(740f, 0.05f, Volume * 0.5f, waveform: 0);
        PushTone(987.77f, 0.08f, Volume * 0.55f, waveform: 0);
    }

    public void PlayFinishBellAndCheer()
    {
        if (Muted || _playback == null)
        {
            return;
        }

        // Campana de meta + acorde festivo
        PushTone(1320f, 0.12f, Volume * 0.60f, waveform: 0);
        PushTone(990f, 0.14f, Volume * 0.50f, waveform: 0);
        PushNoiseBurst(0.14f, Volume * 0.24f);
        PushTone(1046.50f, 0.16f, Volume * 0.45f, waveform: 1);
    }

    private void PushSilence(float seconds)
    {
        if (_playback == null)
        {
            return;
        }

        int frames = Math.Min((int)(SampleRate * seconds), _playback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            _playback.PushFrame(GodotVec2.Zero);
        }
    }

    private void PushNoiseBurst(float durationSeconds, float gain)
    {
        if (_playback == null)
        {
            return;
        }

        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        uint seed = 0x5A17F3u;
        for (int i = 0; i < frames; i++)
        {
            seed = seed * 1664525u + 1013904223u;
            float noise = ((seed & 0xFFFF) / 32768.0f) - 1.0f;
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = noise * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushTone(float frequency, float durationSeconds, float gain, int waveform)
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
            float phase = (t * frequency) % 1.0f;
            float sample = waveform switch
            {
                1 => phase < 0.5f ? 0.65f : -0.65f, // onda cuadrada suave (fanfarria)
                2 => 1.0f - 2.0f * phase,            // diente de sierra (percusión)
                _ => Mathf.Sin(t * frequency * Mathf.Tau)
            };
            sample *= gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
