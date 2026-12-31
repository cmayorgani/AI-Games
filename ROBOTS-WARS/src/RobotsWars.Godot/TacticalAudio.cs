using System;
using Godot;
using RobotsWars.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RobotsWars.GodotUi;

/// <summary>
/// Sintetizador procedural de audio táctico (AudioStreamGenerator) sin assets externos.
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
            BufferLength = 0.4f
        };
        _player = new AudioStreamPlayer { Stream = generator };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void PlayEvent(AudioEventKind kind)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        switch (kind)
        {
            case AudioEventKind.PlayerPlasma:
                PushSweep(760f, 320f, 0.055f, Volume * 0.45f);
                break;
            case AudioEventKind.PlayerLaser:
                PushSweep(1380f, 420f, 0.095f, Volume * 0.55f);
                break;
            case AudioEventKind.PlayerSpread:
                PushNoiseBurst(0.08f, Volume * 0.48f, 0.5f);
                break;
            case AudioEventKind.EmpPulse:
                PushSweep(980f, 120f, 0.22f, Volume * 0.65f);
                break;
            case AudioEventKind.EnemyShot:
                PushSweep(460f, 220f, 0.05f, Volume * 0.28f);
                break;
            case AudioEventKind.SniperTelegraph:
                PushTone(1120f, 0.055f, Volume * 0.30f);
                break;
            case AudioEventKind.ShieldCrack:
                PushSweep(1480f, 260f, 0.14f, Volume * 0.60f);
                break;
            case AudioEventKind.HullHit:
                PushNoiseBurst(0.11f, Volume * 0.65f, 0.2f);
                break;
            case AudioEventKind.BarrierCrack:
                PushTone(280f, 0.035f, Volume * 0.26f);
                break;
            case AudioEventKind.BarrierDestroy:
                PushNoiseBurst(0.10f, Volume * 0.50f, 0.3f);
                break;
            case AudioEventKind.EnemyDestroy:
                PushNoiseBurst(0.15f, Volume * 0.60f, 0.22f);
                break;
            case AudioEventKind.BossDestroy:
                PushNoiseBurst(0.28f, Volume * 0.78f, 0.15f);
                break;
            case AudioEventKind.Pickup:
                PushTone(660f, 0.05f, Volume * 0.38f);
                PushTone(990f, 0.07f, Volume * 0.42f);
                break;
            case AudioEventKind.Dash:
                PushSweep(340f, 880f, 0.075f, Volume * 0.38f);
                break;
            case AudioEventKind.GateUnlock:
                PushTone(523.25f, 0.06f, Volume * 0.40f);
                PushTone(659.25f, 0.06f, Volume * 0.40f);
                PushTone(783.99f, 0.10f, Volume * 0.45f);
                break;
            case AudioEventKind.RoomTransition:
                PushSweep(420f, 760f, 0.10f, Volume * 0.35f);
                break;
            case AudioEventKind.Overheat:
                PushSweep(620f, 240f, 0.12f, Volume * 0.42f);
                break;
            case AudioEventKind.GameOver:
                PushSweep(360f, 110f, 0.30f, Volume * 0.65f);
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
            float ratio = (float)i / Math.Max(1, frames);
            float freq = Mathf.Lerp(startFreq, endFreq, ratio);
            phase += freq / SampleRate;
            float env = 1.0f - ratio;
            float sample = Mathf.Sin(phase * Mathf.Tau) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }

    private void PushNoiseBurst(float durationSeconds, float gain, float toneMix)
    {
        if (_playback == null)
        {
            return;
        }
        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        uint state = 0x12345678u;
        for (int i = 0; i < frames; i++)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            float noise = ((state & 0xFFFF) / 32768.0f) - 1.0f;
            float tone = Mathf.Sin((i / SampleRate) * 110f * Mathf.Tau);
            float env = 1.0f - (float)i / Math.Max(1, frames);
            float sample = (noise * (1f - toneMix) + tone * toneMix) * gain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
