using System;
using System.Collections.Generic;
using Godot;

namespace Dune2000.GodotUi;

public sealed partial class TacticalAudio : Node
{
    private readonly struct ActiveTone
    {
        public readonly double StartFreq;
        public readonly double EndFreq;
        public readonly double Duration;
        public readonly double Gain;
        public readonly bool Noise;
        public double Age { get; }

        public ActiveTone(double startFreq, double endFreq, double duration, double gain, bool noise, double age = 0.0)
        {
            StartFreq = startFreq;
            EndFreq = endFreq;
            Duration = duration;
            Gain = gain;
            Noise = noise;
            Age = age;
        }

        public ActiveTone Step(double dt) => new(StartFreq, EndFreq, Duration, Gain, Noise, Age + dt);
    }

    private const float SampleRate = 22050f;
    private AudioStreamPlayer? _player;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly List<ActiveTone> _tones = new();
    private readonly Random _rng = new(1998);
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
                double u = tone.Age / Math.Max(0.01, tone.Duration);
                if (u >= 1.0)
                {
                    _tones.RemoveAt(t);
                    continue;
                }

                double env = Math.Sin(Math.Min(1.0, u * 12.0) * Math.PI * 0.5) * (1.0 - u);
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

    private void Enqueue(double f0, double f1, double duration, double gain, bool noise = false)
    {
        if (Muted || _playback == null || _tones.Count >= 10) return;
        _tones.Add(new ActiveTone(f0, f1, duration, gain, noise));
    }

    public void PlayClick() => Enqueue(680, 920, 0.055, 0.14);
    public void PlayBuildPlaced() => Enqueue(190, 310, 0.16, 0.22);
    public void PlayUnitFire() => Enqueue(520, 140, 0.08, 0.12, noise: true);
    public void PlaySonicBeam() => Enqueue(1180, 420, 0.36, 0.26);
    public void PlayExplosion() => Enqueue(120, 42, 0.28, 0.28, noise: true);
    public void PlayBigExplosion() => Enqueue(95, 28, 0.65, 0.38, noise: true);
    public void PlayWormAlarm()
    {
        Enqueue(135, 90, 0.45, 0.32);
        Enqueue(175, 110, 0.38, 0.24);
    }
    public void PlaySuperweapon() => Enqueue(260, 740, 0.52, 0.28);
    public void PlayAlert() => Enqueue(440, 290, 0.16, 0.2);
}
