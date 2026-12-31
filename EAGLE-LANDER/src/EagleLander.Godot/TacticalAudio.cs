using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace EagleLander.GodotUi;

/// <summary>
/// Sintetizador procedural de audio lunar sin archivos externos:
/// motor proporcional al empuje, ráfagas RCS, ping de altímetro, alarma 1201/1202,
/// fanfarria de aterrizaje y estruendo de impacto.
/// </summary>
public partial class TacticalAudio : Node
{
    private const float SampleRate = 22050.0f;

    private AudioStreamPlayer _sfxPlayer = null!;
    private AudioStreamGeneratorPlayback? _sfxPlayback;
    private AudioStreamPlayer _enginePlayer = null!;
    private AudioStreamGeneratorPlayback? _enginePlayback;
    private readonly Random _noiseRng = new(1969);
    private float _enginePhase;
    private float _currentThrottle;
    private float _pingCooldown;
    private float _alarmCooldown;

    public bool Muted { get; set; }
    public float Volume { get; set; } = 0.24f;

    public override void _Ready()
    {
        var sfxGen = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.45f
        };
        _sfxPlayer = new AudioStreamPlayer { Stream = sfxGen };
        AddChild(_sfxPlayer);
        _sfxPlayer.Play();
        _sfxPlayback = _sfxPlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;

        var engineGen = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.20f
        };
        _enginePlayer = new AudioStreamPlayer { Stream = engineGen };
        AddChild(_enginePlayer);
        _enginePlayer.Play();
        _enginePlayback = _enginePlayer.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void UpdateFlightAudio(float dt, bool running, float throttle, bool rcsActive, float altitudeMeters, bool alarmActive)
    {
        _currentThrottle = running ? Mathf.Clamp(throttle, 0.0f, 1.0f) : 0.0f;
        FillEngineBuffer();

        if (!running || Muted)
        {
            return;
        }

        if (rcsActive && _pingCooldown <= 0.15f)
        {
            PlayRcsPuff();
        }

        _pingCooldown -= dt;
        if (altitudeMeters < 65.0f && _pingCooldown <= 0.0f)
        {
            PlayAltimeterPing(altitudeMeters);
            _pingCooldown = Mathf.Clamp(altitudeMeters / 55.0f, 0.28f, 1.35f);
        }

        _alarmCooldown -= dt;
        if (alarmActive && _alarmCooldown <= 0.0f)
        {
            PlayAlarmChirp();
            _alarmCooldown = 1.15f;
        }
    }

    public void PlayRcsPuff()
    {
        if (Muted || _sfxPlayback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * 0.035f), _sfxPlayback.GetFramesAvailable());
        for (int i = 0; i < frames; i++)
        {
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float noise = (float)(_noiseRng.NextDouble() * 2.0 - 1.0);
            float sample = noise * Volume * 0.26f * env;
            _sfxPlayback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    public void PlayAltimeterPing(float altitudeMeters)
    {
        float freq = Mathf.Lerp(1180.0f, 640.0f, Mathf.Clamp(altitudeMeters / 70.0f, 0.0f, 1.0f));
        PushTone(freq, 0.045f, Volume * 0.30f);
    }

    public void PlayAlarmChirp()
    {
        if (Muted || _sfxPlayback == null)
        {
            return;
        }
        PushTone(1240.0f, 0.07f, Volume * 0.65f);
        PushTone(920.0f, 0.07f, Volume * 0.65f);
    }

    public void PlayTouchdownFanfare()
    {
        if (Muted || _sfxPlayback == null)
        {
            return;
        }
        PushTone(523.25f, 0.09f, Volume * 0.65f);
        PushTone(659.25f, 0.09f, Volume * 0.65f);
        PushTone(783.99f, 0.14f, Volume * 0.72f);
        PushTone(1046.50f, 0.20f, Volume * 0.72f);
    }

    public void PlayCrashBurst()
    {
        if (Muted || _sfxPlayback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * 0.38f), _sfxPlayback.GetFramesAvailable());
        float low = 0.0f;
        for (int i = 0; i < frames; i++)
        {
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float noise = (float)(_noiseRng.NextDouble() * 2.0 - 1.0);
            low = low * 0.85f + noise * 0.15f;
            float sample = (noise * 0.45f + low * 0.85f) * Volume * 0.95f * env * env;
            _sfxPlayback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void FillEngineBuffer()
    {
        if (_enginePlayback == null)
        {
            return;
        }

        int available = _enginePlayback.GetFramesAvailable();
        if (available <= 0)
        {
            return;
        }

        float gain = Muted ? 0.0f : _currentThrottle * Volume * 0.55f;
        float baseFreq = 58.0f + _currentThrottle * 44.0f;
        for (int i = 0; i < available; i++)
        {
            if (gain <= 0.001f)
            {
                _enginePlayback.PushFrame(GodotVec2.Zero);
                continue;
            }
            _enginePhase = (_enginePhase + baseFreq / SampleRate) % 1.0f;
            float rumble = Mathf.Sin(_enginePhase * Mathf.Tau);
            float hiss = (float)(_noiseRng.NextDouble() * 2.0 - 1.0) * 0.55f;
            float sample = (rumble * 0.48f + hiss * 0.52f) * gain;
            _enginePlayback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushTone(float frequency, float durationSeconds, float gain)
    {
        if (Muted || _sfxPlayback == null)
        {
            return;
        }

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
