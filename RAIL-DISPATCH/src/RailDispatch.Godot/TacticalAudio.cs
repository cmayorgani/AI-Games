using System;
using System.Collections.Generic;
using Godot;

namespace RailDispatch.GodotUi;

public sealed partial class TacticalAudio : Node
{
    private readonly struct ActiveTone
    {
        public readonly double StartFreq;
        public readonly double EndFreq;
        public readonly double Duration;
        public readonly double Gain;
        public readonly bool Noise;
        public readonly double Delay;
        public double Age { get; }

        public ActiveTone(double startFreq, double endFreq, double duration, double gain, bool noise = false, double delay = 0.0, double age = 0.0)
        {
            StartFreq = startFreq;
            EndFreq = endFreq;
            Duration = duration;
            Gain = gain;
            Noise = noise;
            Delay = delay;
            Age = age;
        }

        public ActiveTone Step(double dt) => new(StartFreq, EndFreq, Duration, Gain, Noise, Delay, Age + dt);
    }

    private const float SampleRate = 22050f;
    private AudioStreamPlayer? _player;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly List<ActiveTone> _tones = new();
    private readonly Random _rng = new(2026);
    private double _phase;

    public bool Muted { get; set; }

    public override void _Ready()
    {
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var gen = new AudioStreamGenerator
        {
            MixRate = SampleRate,
            BufferLength = 0.08f
        };
        _player = new AudioStreamPlayer { Stream = gen, VolumeDb = -6.0f };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public override void _Process(double delta)
    {
        if (_playback == null || Muted)
        {
            _tones.Clear();
            return;
        }

        int frames = _playback.GetFramesAvailable();
        if (frames <= 0) return;

        double dt = 1.0 / SampleRate;
        for (int i = 0; i < frames; i++)
        {
            double sample = 0.0;
            for (int t = _tones.Count - 1; t >= 0; t--)
            {
                var tone = _tones[t];
                if (tone.Age < tone.Delay)
                {
                    _tones[t] = tone.Step(dt);
                    continue;
                }

                double activeAge = tone.Age - tone.Delay;
                double u = activeAge / Math.Max(0.01, tone.Duration);
                if (u >= 1.0)
                {
                    _tones.RemoveAt(t);
                    continue;
                }

                double env = Math.Sin(Math.Min(1.0, u * 16.0) * Math.PI * 0.5) * (1.0 - u);
                if (tone.Noise)
                {
                    sample += ((_rng.NextDouble() * 2.0) - 1.0) * env * tone.Gain;
                }
                else
                {
                    double freq = tone.StartFreq + ((tone.EndFreq - tone.StartFreq) * u);
                    _phase += freq * dt * Math.PI * 2.0;
                    sample += Math.Sin(_phase) * env * tone.Gain;
                }

                _tones[t] = tone.Step(dt);
            }

            float clamped = (float)Math.Clamp(sample, -0.85, 0.85);
            _playback.PushFrame(new Vector2(clamped, clamped));
        }
    }

    private void Enqueue(double f0, double f1, double duration, double gain, bool noise = false, double delay = 0.0)
    {
        if (Muted || _playback == null || _tones.Count >= 14) return;
        _tones.Add(new ActiveTone(f0, f1, duration, gain, noise, delay));
    }

    public void PlayClick() => Enqueue(660, 880, 0.05, 0.14);
    public void PlaySwitchClack()
    {
        Enqueue(180, 95, 0.06, 0.24, noise: true);
        Enqueue(310, 220, 0.05, 0.16, delay: 0.045);
    }
    public void PlaySignalBeep() => Enqueue(920, 1080, 0.08, 0.15);
    public void PlayBellChime()
    {
        Enqueue(1046, 1046, 0.22, 0.16);
        Enqueue(1318, 1318, 0.28, 0.14, delay: 0.09);
    }
    public void PlayTrainHorn()
    {
        Enqueue(246, 240, 0.34, 0.18);
        Enqueue(311, 305, 0.34, 0.15);
    }
    public void PlayWhistle()
    {
        Enqueue(1180, 1260, 0.18, 0.13);
        Enqueue(1180, 1100, 0.16, 0.11, delay: 0.16);
    }
    public void PlayCashChime()
    {
        Enqueue(784, 784, 0.12, 0.16);
        Enqueue(1046, 1046, 0.20, 0.18, delay: 0.07);
    }
    public void PlayUpgrade()
    {
        Enqueue(523, 659, 0.12, 0.18);
        Enqueue(659, 784, 0.14, 0.18, delay: 0.08);
        Enqueue(784, 1046, 0.24, 0.20, delay: 0.16);
    }
    public void PlayNearMiss()
    {
        Enqueue(520, 390, 0.12, 0.22);
        Enqueue(520, 390, 0.12, 0.22, delay: 0.15);
    }
    public void PlayCollisionAlarm()
    {
        Enqueue(110, 40, 0.55, 0.38, noise: true);
        Enqueue(420, 280, 0.25, 0.26, delay: 0.05);
        Enqueue(380, 240, 0.32, 0.26, delay: 0.28);
    }
    public void PlayAlert() => Enqueue(440, 280, 0.15, 0.18);
}
