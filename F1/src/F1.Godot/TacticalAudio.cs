using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Sintetizador procedural F1 (motor V6 turbo por RPM, cambios de marcha, piano/kerb,
/// chime de DRS, pistola neumática de boxes, 5 luces de salida y bandera a cuadros).
/// </summary>
public partial class TacticalAudio : Node
{
    private const float SampleRate = 22050.0f;
    private AudioStreamPlayer _sfxPlayer = null!;
    private AudioStreamGeneratorPlayback? _sfxPlayback;
    private AudioStreamPlayer _enginePlayer = null!;
    private AudioStreamGeneratorPlayback? _enginePlayback;
    private float _phase;
    private float _currentRpm = 4200f;
    private float _currentThrottle;
    private bool _engineRunning;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.22f;

    public override void _Ready()
    {
        var sfxGen = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.4f
        };
        _sfxPlayer = new AudioStreamPlayer { Stream = sfxGen };
        AddChild(_sfxPlayer);
        _sfxPlayer.Play();
        _sfxPlayback = _sfxPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        var engGen = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.14f
        };
        _enginePlayer = new AudioStreamPlayer { Stream = engGen };
        AddChild(_enginePlayer);
        _enginePlayer.Play();
        _enginePlayback = _enginePlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public override void _Process(double delta)
    {
        if (Muted || !_engineRunning || _enginePlayback == null)
        {
            return;
        }

        int frames = Math.Min(_enginePlayback.GetFramesAvailable(), 512);
        if (frames <= 0)
        {
            return;
        }

        // V6 turbo híbrido: frecuencia base proporcional a RPM / 60 * 3
        float baseFreq = Mathf.Clamp(_currentRpm / 60.0f * 2.1f, 95.0f, 440.0f);
        float amp = Volume * (0.14f + 0.18f * _currentThrottle);
        float phaseInc = baseFreq / SampleRate;

        for (int i = 0; i < frames; i++)
        {
            _phase += phaseInc;
            if (_phase >= 1.0f) _phase -= 1.0f;
            float s1 = Mathf.Sin(_phase * Mathf.Tau);
            float s2 = Mathf.Sin(_phase * Mathf.Tau * 2.0f) * 0.45f;
            float s3 = Mathf.Sin(_phase * Mathf.Tau * 3.0f) * 0.18f;
            float sample = (s1 + s2 + s3) * 0.58f * amp;
            _enginePlayback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    public void UpdateEngine(float rpm, float throttle, bool active)
    {
        _currentRpm = rpm;
        _currentThrottle = Mathf.Clamp(throttle, 0f, 1f);
        _engineRunning = active;
    }

    public void PlaySelect() => PlayTone(660, 0.045f, 0.30f);
    public void PlayShiftClick() => PlayTone(420, 0.025f, 0.32f);
    public void PlayKerbRumble() => PlayTone(105, 0.055f, 0.35f);
    public void PlayDrsChime() => PlayTwoTone(920, 1240, 0.055f);

    public void PlayPitWheelGun()
    {
        if (Muted || _sfxPlayback == null) return;
        PushTone(1420, 0.04f, Volume * 0.35f);
        PushTone(1680, 0.05f, Volume * 0.4f);
        PushTone(1320, 0.04f, Volume * 0.32f);
    }

    public void PlayStartLightBeep(bool lightsOut)
    {
        if (lightsOut)
        {
            PlayTone(1040, 0.20f, 0.65f);
        }
        else
        {
            PlayTone(520, 0.09f, 0.48f);
        }
    }

    public void PlayCheckeredFanfare()
    {
        if (Muted || _sfxPlayback == null) return;
        PushTone(523.25f, 0.09f, Volume * 0.55f);
        PushTone(659.25f, 0.09f, Volume * 0.55f);
        PushTone(783.99f, 0.09f, Volume * 0.60f);
        PushTone(1046.5f, 0.18f, Volume * 0.65f);
    }

    private void PlayTwoTone(float f1, float f2, float segmentSeconds)
    {
        if (Muted || _sfxPlayback == null) return;
        PushTone(f1, segmentSeconds, Volume * 0.55f);
        PushTone(f2, segmentSeconds, Volume * 0.55f);
    }

    private void PlayTone(float frequency, float durationSeconds, float gain)
    {
        if (Muted || _sfxPlayback == null) return;
        PushTone(frequency, durationSeconds, gain * Volume);
    }

    private void PushTone(float frequency, float durationSeconds, float gain)
    {
        if (_sfxPlayback == null) return;
        int frames = Math.Min((int)(SampleRate * durationSeconds), _sfxPlayback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float t = i / SampleRate;
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = Mathf.Sin(t * frequency * Mathf.Tau) * gain * env;
            _sfxPlayback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
