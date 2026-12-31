using System;
using System.Collections.Generic;
using Godot;
using Paratrooper.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Paratrooper.GodotUi;

public partial class TacticalAudio : Node
{
    private const float MixRate = 22050f;

    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly Queue<ToneBurst> _queue = new();
    private readonly Random _noiseRng = new(1982);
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

    public void PlayEvent(ParatrooperAudioEvent evt)
    {
        if (Muted)
        {
            return;
        }

        switch (evt)
        {
            case ParatrooperAudioEvent.Fire:
                Enqueue(780f, 220f, 0.055f, 0.14f, false);
                break;
            case ParatrooperAudioEvent.FireFlak:
                Enqueue(520f, 120f, 0.10f, 0.20f, true);
                break;
            case ParatrooperAudioEvent.HelicopterDestroyed:
                Enqueue(220f, 55f, 0.24f, 0.24f, true);
                break;
            case ParatrooperAudioEvent.ParatrooperHit:
                Enqueue(480f, 190f, 0.09f, 0.16f, false);
                break;
            case ParatrooperAudioEvent.ChuteCut:
                Enqueue(920f, 340f, 0.14f, 0.14f, false);
                break;
            case ParatrooperAudioEvent.FallImpact:
                Enqueue(190f, 75f, 0.12f, 0.18f, true);
                break;
            case ParatrooperAudioEvent.LandedCrushed:
                Enqueue(320f, 110f, 0.16f, 0.22f, true);
                Enqueue(620f, 880f, 0.09f, 0.14f, false);
                break;
            case ParatrooperAudioEvent.UnitLanded:
                Enqueue(160f, 120f, 0.07f, 0.11f, false);
                break;
            case ParatrooperAudioEvent.PyramidAlarm:
                Enqueue(660f, 880f, 0.14f, 0.20f, false);
                Enqueue(880f, 660f, 0.14f, 0.20f, false);
                Enqueue(660f, 880f, 0.14f, 0.20f, false);
                break;
            case ParatrooperAudioEvent.JetSiren:
                Enqueue(440f, 920f, 0.18f, 0.14f, false);
                Enqueue(920f, 520f, 0.18f, 0.14f, false);
                break;
            case ParatrooperAudioEvent.JetDestroyed:
                Enqueue(260f, 48f, 0.30f, 0.26f, true);
                break;
            case ParatrooperAudioEvent.BombIntercepted:
                Enqueue(740f, 320f, 0.11f, 0.18f, true);
                break;
            case ParatrooperAudioEvent.ShieldAbsorb:
                Enqueue(380f, 780f, 0.14f, 0.20f, false);
                break;
            case ParatrooperAudioEvent.BaseDestroyed:
                Enqueue(180f, 38f, 0.42f, 0.30f, true);
                break;
            case ParatrooperAudioEvent.PowerUpCollected:
                Enqueue(523f, 659f, 0.09f, 0.16f, false);
                Enqueue(659f, 1046f, 0.14f, 0.18f, false);
                break;
            case ParatrooperAudioEvent.WaveCleared:
                Enqueue(440f, 554f, 0.09f, 0.15f, false);
                Enqueue(554f, 659f, 0.09f, 0.15f, false);
                Enqueue(659f, 880f, 0.18f, 0.18f, false);
                break;
            case ParatrooperAudioEvent.GameOver:
                Enqueue(330f, 220f, 0.18f, 0.20f, false);
                Enqueue(220f, 95f, 0.34f, 0.24f, false);
                break;
        }
    }

    private void Enqueue(float fStart, float fEnd, float duration, float gain, bool noise)
    {
        if (_queue.Count < 20)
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
                    _playback.PushFrame(GodotVec2.Zero);
                    continue;
                }
            }

            float t = 1f - (float)(_remaining / _duration);
            float env = Math.Clamp(1f - t, 0f, 1f);
            float sample;
            if (_noise)
            {
                float n = ((float)_noiseRng.NextDouble() * 2f) - 1f;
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
            _playback.PushFrame(new GodotVec2(sample, sample));
        }
    }
}
