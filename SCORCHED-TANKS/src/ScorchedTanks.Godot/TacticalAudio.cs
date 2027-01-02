using System;
using System.Collections.Generic;
using Godot;

namespace ScorchedTanks.GodotUi;

public sealed partial class TacticalAudio : Node
{
    private readonly struct ActiveTone
    {
        public readonly double StartFreq;
        public readonly double EndFreq;
        public readonly double Duration;
        public readonly double Gain;
        public readonly bool Noise;
        public readonly double Age;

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
    private readonly Random _rng = new(2121);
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
        _player = new AudioStreamPlayer { Stream = gen, VolumeDb = -5.5f };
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

                double env = Math.Sin(Math.Min(1.0, u * 14.0) * Math.PI * 0.5) * (1.0 - u);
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
        if (Muted || _playback == null || _tones.Count >= 12) return;
        _tones.Add(new ActiveTone(f0, f1, duration, gain, noise));
    }

    public void PlayClick() => Enqueue(680, 920, 0.05, 0.14);
    public void PlayCashChime()
    {
        Enqueue(880, 1175, 0.09, 0.16);
        Enqueue(1175, 1568, 0.14, 0.14);
    }
    public void PlayCannonBoom()
    {
        Enqueue(200, 48, 0.24, 0.30);
        Enqueue(180, 50, 0.20, 0.20, noise: true);
    }
    public void PlayMortarThump()
    {
        Enqueue(145, 38, 0.34, 0.36);
        Enqueue(110, 35, 0.28, 0.22, noise: true);
    }
    public void PlayLaserZap() => Enqueue(1420, 340, 0.28, 0.26);
    public void PlayRailCrack()
    {
        Enqueue(980, 190, 0.16, 0.28, noise: true);
        Enqueue(620, 140, 0.18, 0.24);
    }
    public void PlayMirvPop()
    {
        Enqueue(520, 780, 0.11, 0.20);
        Enqueue(420, 180, 0.14, 0.18, noise: true);
    }
    public void PlayDirtRumble() => Enqueue(95, 42, 0.32, 0.20, noise: true);
    public void PlayExplosion() => Enqueue(125, 38, 0.32, 0.30, noise: true);
    public void PlayNuclearRumble()
    {
        Enqueue(88, 22, 0.95, 0.42, noise: true);
        Enqueue(110, 28, 0.85, 0.32);
    }
    public void PlayShieldPing() => Enqueue(520, 1080, 0.18, 0.20);
    public void PlayTeleportHum() => Enqueue(280, 960, 0.30, 0.22);
    public void PlayParachuteDeploy() => Enqueue(260, 120, 0.22, 0.16, noise: true);
    public void PlayNapalmBurn() => Enqueue(320, 160, 0.24, 0.15, noise: true);
}
