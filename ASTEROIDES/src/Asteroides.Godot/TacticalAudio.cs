using System;
using Asteroides.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Asteroides.GodotUi;

/// <summary>
/// Sintetizador procedural táctico con AudioStreamGenerator (sin archivos externos).
/// </summary>
public partial class TacticalAudio : Node
{
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private const float SampleRate = 22050.0f;
    private readonly Random _noiseRng = new(42);
    private float _thrustTickCooldown;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.24f;

    public override void _Ready()
    {
        var generator = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.4f
        };
        _player = new AudioStreamPlayer { Stream = generator };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void UpdateThruster(float dt, bool active)
    {
        if (Muted || !active || _playback == null)
        {
            _thrustTickCooldown = 0f;
            return;
        }

        _thrustTickCooldown -= dt;
        if (_thrustTickCooldown <= 0f)
        {
            _thrustTickCooldown = 0.055f;
            PushNoise(0.045f, Volume * 0.14f, lowPass: 0.22f);
        }
    }

    public void PlayEvent(AudioEvent ev)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        switch (ev.Kind)
        {
            case AudioEventKind.Laser:
                PushSweep(ev.Intensity > 1.1f ? 1180f : 940f, 240f, 0.08f, Volume * 0.48f);
                break;
            case AudioEventKind.MetalHit:
                PushTone(520f, 0.045f, Volume * 0.45f);
                PushTone(1040f, 0.03f, Volume * 0.30f);
                break;
            case AudioEventKind.ExplosionPequena:
                PushNoise(0.11f, Volume * 0.42f, lowPass: 0.40f);
                break;
            case AudioEventKind.ExplosionMediana:
                PushNoise(0.18f, Volume * 0.56f, lowPass: 0.28f);
                break;
            case AudioEventKind.ExplosionGrande:
                PushNoise(0.26f, Volume * 0.72f, lowPass: 0.18f);
                break;
            case AudioEventKind.ExplosionVolatil:
                PushSweep(280f, 55f, 0.26f, Volume * 0.75f);
                PushNoise(0.22f, Volume * 0.65f, lowPass: 0.22f);
                break;
            case AudioEventKind.ShieldHit:
                PushSweep(640f, 180f, 0.14f, Volume * 0.55f);
                break;
            case AudioEventKind.ShipDestroyed:
                PushNoise(0.32f, Volume * 0.8f, lowPass: 0.14f);
                break;
            case AudioEventKind.PowerUp:
                PushTone(523f, 0.06f, Volume * 0.45f);
                PushTone(659f, 0.06f, Volume * 0.45f);
                PushTone(784f, 0.09f, Volume * 0.50f);
                break;
            case AudioEventKind.Pulse:
                PushSweep(340f, 95f, 0.20f, Volume * 0.62f);
                break;
            case AudioEventKind.WaveCleared:
                PushTone(587f, 0.08f, Volume * 0.45f);
                PushTone(880f, 0.14f, Volume * 0.50f);
                break;
            case AudioEventKind.WaveStart:
                PushTone(440f, 0.07f, Volume * 0.35f);
                PushTone(554f, 0.09f, Volume * 0.40f);
                break;
        }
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
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushSweep(float startFreq, float endFreq, float durationSeconds, float gain)
    {
        if (_playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        float phase = 0f;
        for (int i = 0; i < frames; i++)
        {
            float u = (float)i / Math.Max(1, frames);
            float freq = Mathf.Lerp(startFreq, endFreq, u);
            phase += freq * Mathf.Tau / SampleRate;
            float env = 1.0f - u;
            float sample = Mathf.Sin(phase) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushNoise(float durationSeconds, float gain, float lowPass)
    {
        if (_playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        float filtered = 0f;
        for (int i = 0; i < frames; i++)
        {
            float white = (float)(_noiseRng.NextDouble() * 2.0 - 1.0);
            filtered += lowPass * (white - filtered);
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = filtered * gain * env * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
