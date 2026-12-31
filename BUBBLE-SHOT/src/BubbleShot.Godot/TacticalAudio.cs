using System;
using System.Collections.Generic;
using BubbleShot.Simulation;
using Godot;

namespace BubbleShot.GodotUi;

public partial class TacticalAudio : Node
{
    private const float MixRate = 22050f;
    private static readonly float[] PentatonicHz = { 330f, 392f, 440f, 523.25f, 587.33f, 659.25f, 783.99f, 880f };

    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly Queue<ToneBurst> _queue = new();
    private double _phase;
    private double _remaining;
    private float _freqStart;
    private float _freqEnd;
    private float _gain;
    private float _duration;
    private bool _noise;

    private readonly record struct ToneBurst(float FreqStart, float FreqEnd, float Duration, float Gain, bool Noise);

    public bool Muted { get; set; }

    public override void _Ready()
    {
        var gen = new AudioStreamGenerator
        {
            MixRate = MixRate,
            BufferLength = 0.25f
        };
        _player = new AudioStreamPlayer { Stream = gen };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void PlayEvent(BubbleShotAudioEvent evt, int streak = 1)
    {
        if (Muted)
        {
            return;
        }

        switch (evt)
        {
            case BubbleShotAudioEvent.Shoot:
                Enqueue(260f, 520f, 0.08f, 0.16f, false);
                break;
            case BubbleShotAudioEvent.WallBounce:
                Enqueue(620f, 760f, 0.06f, 0.12f, false);
                break;
            case BubbleShotAudioEvent.Snap:
                Enqueue(220f, 160f, 0.05f, 0.10f, false);
                break;
            case BubbleShotAudioEvent.Pop:
                float baseHz = PentatonicHz[Math.Clamp(streak - 1, 0, PentatonicHz.Length - 1)];
                Enqueue(baseHz, baseHz * 1.45f, 0.11f, 0.18f, false);
                break;
            case BubbleShotAudioEvent.Avalanche:
                Enqueue(523f, 784f, 0.12f, 0.16f, false);
                Enqueue(659f, 1046f, 0.15f, 0.16f, false);
                break;
            case BubbleShotAudioEvent.BombBlast:
                Enqueue(180f, 48f, 0.28f, 0.28f, true);
                break;
            case BubbleShotAudioEvent.LaserRow:
                Enqueue(1200f, 340f, 0.22f, 0.20f, false);
                break;
            case BubbleShotAudioEvent.ColorErase:
                Enqueue(440f, 880f, 0.18f, 0.20f, false);
                Enqueue(880f, 1320f, 0.16f, 0.18f, false);
                break;
            case BubbleShotAudioEvent.Swap:
                Enqueue(380f, 500f, 0.05f, 0.10f, false);
                break;
            case BubbleShotAudioEvent.CeilingDrop:
                Enqueue(150f, 90f, 0.22f, 0.22f, false);
                break;
            case BubbleShotAudioEvent.SpecialReady:
                Enqueue(587f, 880f, 0.10f, 0.18f, false);
                Enqueue(880f, 1175f, 0.14f, 0.18f, false);
                break;
            case BubbleShotAudioEvent.LevelClear:
                Enqueue(523f, 659f, 0.11f, 0.18f, false);
                Enqueue(659f, 784f, 0.11f, 0.18f, false);
                Enqueue(784f, 1046f, 0.22f, 0.20f, false);
                break;
            case BubbleShotAudioEvent.Victory:
                Enqueue(523f, 659f, 0.12f, 0.20f, false);
                Enqueue(659f, 784f, 0.12f, 0.20f, false);
                Enqueue(784f, 1046f, 0.14f, 0.22f, false);
                Enqueue(1046f, 1318f, 0.28f, 0.22f, false);
                break;
            case BubbleShotAudioEvent.GameOver:
                Enqueue(330f, 220f, 0.18f, 0.20f, false);
                Enqueue(220f, 120f, 0.30f, 0.22f, false);
                break;
        }
    }

    private void Enqueue(float fStart, float fEnd, float duration, float gain, bool noise)
    {
        if (_queue.Count < 16)
        {
            _queue.Enqueue(new ToneBurst(fStart, fEnd, duration, gain, noise));
        }
    }

    public override void _Process(double delta)
    {
        if (Muted || _playback == null)
        {
            return;
        }

        int frames = _playback.GetFramesAvailable();
        var rng = new Random(12345);
        for (int i = 0; i < frames; i++)
        {
            if (_remaining <= 0.0)
            {
                if (_queue.Count > 0)
                {
                    ToneBurst next = _queue.Dequeue();
                    _freqStart = next.FreqStart;
                    _freqEnd = next.FreqEnd;
                    _duration = Math.Max(0.01f, next.Duration);
                    _remaining = _duration;
                    _gain = next.Gain;
                    _noise = next.Noise;
                    _phase = 0.0;
                }
                else
                {
                    _playback.PushFrame(Vector2.Zero);
                    continue;
                }
            }

            float t = 1f - (float)(_remaining / _duration);
            float env = Math.Clamp(1f - t, 0f, 1f);
            float sample;
            if (_noise)
            {
                float n = ((float)rng.NextDouble() * 2f) - 1f;
                float sine = MathF.Sin((float)_phase);
                sample = ((n * 0.65f) + (sine * 0.35f)) * _gain * env;
                _phase += (MathF.Tau * Mathf.Lerp(_freqStart, _freqEnd, t)) / MixRate;
            }
            else
            {
                float freq = Mathf.Lerp(_freqStart, _freqEnd, t);
                _phase += (MathF.Tau * freq) / MixRate;
                sample = MathF.Sin((float)_phase) * _gain * env;
            }

            _remaining -= 1.0 / MixRate;
            _playback.PushFrame(new Vector2(sample, sample));
        }
    }
}
