using System;
using System.Collections.Generic;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace MiniMetro.GodotUi;

public sealed partial class TacticalAudio : Node
{
    // Pentatonic scale: C4, D4, E4, G4, A4, C5, D5, E5
    private static readonly double[] Pentatonic =
    {
        261.63, 293.66, 329.63, 392.00, 440.00, 523.25, 587.33, 659.25
    };

    private readonly struct ActiveTone
    {
        public readonly double StartFreq;
        public readonly double EndFreq;
        public readonly double Duration;
        public readonly double Gain;
        public readonly double Delay;
        public readonly double Age;
        public readonly bool SoftTriangle;

        public ActiveTone(double startFreq, double endFreq, double duration, double gain, double delay = 0.0, double age = 0.0, bool softTriangle = false)
        {
            StartFreq = startFreq;
            EndFreq = endFreq;
            Duration = duration;
            Gain = gain;
            Delay = delay;
            Age = age;
            SoftTriangle = softTriangle;
        }

        public ActiveTone Step(double dt) => new(StartFreq, EndFreq, Duration, Gain, Delay, Age + dt, SoftTriangle);
    }

    private const float SampleRate = 22050f;
    private AudioStreamPlayer? _player;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly List<ActiveTone> _tones = new();
    private double _phase;
    private int _noteCounter;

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

                // Smooth bell-like envelope characteristic of minimalist transit audio
                double attack = Math.Min(1.0, u * 18.0);
                double decay = Math.Pow(1.0 - u, 1.45);
                double env = Math.Sin(attack * Math.PI * 0.5) * decay;

                double freq = tone.StartFreq + ((tone.EndFreq - tone.StartFreq) * u);
                _phase += freq * dt * Math.PI * 2.0;

                double wave = tone.SoftTriangle
                    ? (2.0 / Math.PI) * Math.Asin(Math.Sin(_phase))
                    : Math.Sin(_phase);

                sample += wave * env * tone.Gain;
                _tones[t] = tone.Step(dt);
            }

            float clamped = (float)Math.Clamp(sample, -0.82, 0.82);
            _playback.PushFrame(new GodotVec2(clamped, clamped));
        }
    }

    private void Enqueue(double f0, double f1, double duration, double gain, double delay = 0.0, bool softTriangle = false)
    {
        if (Muted || _playback == null || _tones.Count >= 16) return;
        _tones.Add(new ActiveTone(f0, f1, duration, gain, delay, 0.0, softTriangle));
    }

    public void PlayClick() => Enqueue(Pentatonic[5], Pentatonic[5], 0.055, 0.12);

    public void PlayPickup(int shapeIndex = 0)
    {
        double f = Pentatonic[Math.Abs(shapeIndex + _noteCounter++) % 5];
        Enqueue(f, f, 0.14, 0.13);
    }

    public void PlayDelivery(int shapeIndex = 0)
    {
        int idx = 3 + (Math.Abs(shapeIndex + _noteCounter++) % 5);
        double f = Pentatonic[Math.Clamp(idx, 0, Pentatonic.Length - 1)];
        Enqueue(f, f, 0.22, 0.15);
    }

    public void PlayStationSpawn()
    {
        Enqueue(Pentatonic[0], Pentatonic[0], 0.30, 0.16, softTriangle: true);
        Enqueue(Pentatonic[3], Pentatonic[3], 0.34, 0.12, delay: 0.06);
    }

    public void PlayLineConnect()
    {
        Enqueue(Pentatonic[2], Pentatonic[3], 0.10, 0.14);
    }

    public void PlayLineRemove()
    {
        Enqueue(Pentatonic[3], Pentatonic[1], 0.11, 0.13);
    }

    public void PlayOvercrowdPulse()
    {
        Enqueue(Pentatonic[0] * 0.5, Pentatonic[0] * 0.5, 0.22, 0.18, softTriangle: true);
        Enqueue(Pentatonic[0], Pentatonic[0], 0.16, 0.10, delay: 0.10);
    }

    public void PlayWeeklyUpgradeChord()
    {
        // Warm pentatonic arpeggio chord (C4 - E4 - G4 - C5)
        Enqueue(Pentatonic[0], Pentatonic[0], 0.48, 0.14, delay: 0.00);
        Enqueue(Pentatonic[2], Pentatonic[2], 0.46, 0.13, delay: 0.07);
        Enqueue(Pentatonic[3], Pentatonic[3], 0.44, 0.13, delay: 0.14);
        Enqueue(Pentatonic[5], Pentatonic[5], 0.55, 0.16, delay: 0.22);
    }

    public void PlayError()
    {
        Enqueue(196.0, 164.8, 0.12, 0.14, softTriangle: true);
    }

    public void PlayGameOver()
    {
        Enqueue(Pentatonic[4], Pentatonic[4], 0.32, 0.16, delay: 0.00);
        Enqueue(Pentatonic[2], Pentatonic[2], 0.36, 0.15, delay: 0.18);
        Enqueue(Pentatonic[0], Pentatonic[0], 0.58, 0.18, delay: 0.36);
    }
}
