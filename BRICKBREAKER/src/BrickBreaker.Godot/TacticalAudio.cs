using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace BrickBreaker.GodotUi;

/// <summary>
/// Audio procedural con AudioStreamGenerator: escala musical ascendente según fila del ladrillo,
/// rebote de paleta, choque metálico, explosión en cadena, láser, cápsulas y pérdida de vida.
/// </summary>
public partial class TacticalAudio : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private const float SampleRate = 22050.0f;
    private uint _noiseSeed = 0x7A21C5B3u;

    // Escala pentatónica ascendente (filas bajas -> agudas en filas altas)
    private static readonly float[] RowScaleHz =
    {
        1046.50f, // C6 (fila superior)
        880.00f,  // A5
        783.99f,  // G5
        659.25f,  // E5
        587.33f,  // D5
        523.25f,  // C5
        440.00f,  // A4
        392.00f,  // G4
        329.63f,  // E4
        293.66f   // D4 (fila inferior)
    };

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

    public void PlayWallBounce() => PushTone(280f, 0.025f, Volume * 0.25f);

    public void PlayPaddleBounce(float intensity)
    {
        float f = Mathf.Lerp(210f, 340f, Mathf.Clamp(intensity, 0f, 1f));
        PushSweep(f, f * 1.25f, 0.045f, Volume * 0.45f, square: false);
    }

    public void PlayBrickHit(int row, bool destroyed)
    {
        int idx = Math.Clamp(row, 0, RowScaleHz.Length - 1);
        float freq = RowScaleHz[idx];
        if (destroyed)
        {
            PushTone(freq, 0.065f, Volume * 0.48f);
        }
        else
        {
            PushSweep(freq * 0.72f, freq * 0.62f, 0.045f, Volume * 0.35f, square: true);
        }
    }

    public void PlayIndestructibleClang()
    {
        PushSweep(1680f, 1120f, 0.05f, Volume * 0.36f, square: true);
    }

    public void PlayExplosion()
    {
        PushNoiseBurst(0.18f, Volume * 0.72f, 130f);
        PushSweep(240f, 65f, 0.20f, Volume * 0.55f, square: true);
    }

    public void PlayLaser()
    {
        PushSweep(1560f, 440f, 0.055f, Volume * 0.42f, square: true);
    }

    public void PlayCapsuleCaught()
    {
        PushTone(523.25f, 0.05f, Volume * 0.45f);
        PushTone(659.25f, 0.05f, Volume * 0.45f);
        PushTone(783.99f, 0.07f, Volume * 0.50f);
    }

    public void PlayExtraLife()
    {
        PushTone(523.25f, 0.06f, Volume * 0.52f);
        PushTone(659.25f, 0.06f, Volume * 0.52f);
        PushTone(783.99f, 0.06f, Volume * 0.52f);
        PushTone(1046.50f, 0.14f, Volume * 0.60f);
    }

    public void PlayLifeLost()
    {
        PushNoiseBurst(0.12f, Volume * 0.55f, 180f);
        PushSweep(340f, 88f, 0.24f, Volume * 0.58f, square: true);
    }

    public void PlayLevelCleared()
    {
        PushTone(440.00f, 0.06f, Volume * 0.50f);
        PushTone(554.37f, 0.06f, Volume * 0.50f);
        PushTone(659.25f, 0.06f, Volume * 0.50f);
        PushTone(880.00f, 0.14f, Volume * 0.58f);
    }

    public void PlayBallLaunched() => PushSweep(340f, 680f, 0.06f, Volume * 0.35f, square: false);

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
