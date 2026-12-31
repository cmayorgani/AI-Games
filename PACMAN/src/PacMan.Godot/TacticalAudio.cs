using System;
using Godot;
using PacMan.Simulation;
using GodotVec2 = Godot.Vector2;

namespace PacMan.GodotUi;

/// <summary>
/// Sintetizador procedural arcade con AudioStreamGenerator (sin archivos externos).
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
            BufferLength = 0.45f
        };
        _player = new AudioStreamPlayer { Stream = generator };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void HandleEvent(AudioEventKind kind)
    {
        switch (kind)
        {
            case AudioEventKind.WakaA:
                PlayWakaA();
                break;
            case AudioEventKind.WakaB:
                PlayWakaB();
                break;
            case AudioEventKind.Energizer:
                PlayEnergizer();
                break;
            case AudioEventKind.EatGhost:
                PlayEatGhost();
                break;
            case AudioEventKind.EatFruit:
                PlayEatFruit();
                break;
            case AudioEventKind.Death:
                PlayDeath();
                break;
            case AudioEventKind.LevelClear:
                PlayLevelClear();
                break;
            case AudioEventKind.ExtraLife:
                PlayExtraLife();
                break;
            case AudioEventKind.ModeSwitch:
                PlayModeSwitch();
                break;
        }
    }

    public void PlaySelect() => PushSweep(560, 760, 0.045f, 0.30f);
    public void PlayWakaA() => PushSweep(360, 560, 0.055f, 0.34f);
    public void PlayWakaB() => PushSweep(520, 310, 0.055f, 0.30f);
    public void PlayModeSwitch() => PushSweep(280, 420, 0.06f, 0.22f);

    public void PlayEnergizer()
    {
        PushSweep(440, 880, 0.09f, 0.48f);
        PushSweep(880, 1175, 0.11f, 0.48f);
    }

    public void PlayEatGhost()
    {
        PushSweep(480, 1480, 0.16f, 0.60f);
        PushSweep(980, 1760, 0.09f, 0.42f);
    }

    public void PlayEatFruit()
    {
        PushTone(660, 0.06f, 0.42f);
        PushTone(880, 0.06f, 0.42f);
        PushTone(1175, 0.10f, 0.45f);
    }

    public void PlayExtraLife()
    {
        PushTone(523, 0.07f, 0.48f);
        PushTone(659, 0.07f, 0.48f);
        PushTone(784, 0.07f, 0.48f);
        PushTone(1047, 0.14f, 0.50f);
    }

    public void PlayDeath()
    {
        PushSweep(780, 420, 0.14f, 0.50f);
        PushSweep(460, 220, 0.18f, 0.46f);
        PushSweep(240, 110, 0.22f, 0.40f);
    }

    public void PlayLevelClear()
    {
        PushTone(523, 0.08f, 0.45f);
        PushTone(659, 0.08f, 0.45f);
        PushTone(784, 0.08f, 0.45f);
        PushTone(988, 0.08f, 0.45f);
        PushTone(1047, 0.16f, 0.52f);
    }

    private void PushTone(float frequency, float durationSeconds, float gain) =>
        PushSweep(frequency, frequency, durationSeconds, gain);

    private void PushSweep(float startFreq, float endFreq, float durationSeconds, float gain)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        int frames = Math.Min((int)(SampleRate * durationSeconds), _playback.GetFramesAvailable());
        if (frames <= 0)
        {
            return;
        }

        float phase = 0.0f;
        float scaledGain = gain * Volume;
        for (int i = 0; i < frames; i++)
        {
            float t = (float)i / Math.Max(1, frames);
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += freq * Mathf.Tau / SampleRate;
            float env = MathF.Min(1.0f, t * 14.0f) * (1.0f - t);
            float sample = (Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 2.0f) * 0.18f) * scaledGain * env;
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
