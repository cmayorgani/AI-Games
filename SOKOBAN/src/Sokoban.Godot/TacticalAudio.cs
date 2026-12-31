using System;
using Godot;

namespace Sokoban.GodotUi;

/// <summary>
/// Sintetizador procedural de audio para Sokoban sin archivos externos.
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

    public void PlayStep() => PlayTone(280f, 0.032f, 0.25f);
    public void PlayPush() => PlayTone(165f, 0.075f, 0.48f);
    public void PlayBlocked() => PlayTone(110f, 0.055f, 0.35f);
    public void PlayUndo() => PlayTone(420f, 0.04f, 0.30f);

    public void PlayGoalLock()
    {
        PlaySequence(new[] { (587f, 0.05f), (880f, 0.09f) }, 0.50f);
    }

    public void PlayDeadlock()
    {
        PlaySequence(new[] { (260f, 0.09f), (195f, 0.14f) }, 0.55f);
    }

    public void PlayVictory()
    {
        PlaySequence(new[] { (523f, 0.08f), (659f, 0.08f), (784f, 0.09f), (1046f, 0.20f) }, 0.55f);
    }

    private void PlaySequence(ReadOnlySpan<(float Freq, float Dur)> notes, float gain)
    {
        if (Muted || _playback == null)
        {
            return;
        }
        foreach (var (freq, dur) in notes)
        {
            PushTone(freq, dur, gain * Volume);
        }
    }

    private void PlayTone(float frequency, float durationSeconds, float gain)
    {
        if (Muted || _playback == null)
        {
            return;
        }
        PushTone(frequency, durationSeconds, gain * Volume);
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
            _playback.PushFrame(new Godot.Vector2(sample, sample));
        }
    }
}
