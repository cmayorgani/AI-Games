using System;
using System.Collections.Generic;
using FlightSim.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace FlightSim.GodotUi;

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
    private readonly Random _rng = new(2026);
    private double _tonePhase;
    private double _enginePhase;
    private double _engineHarmPhase;
    private double _stallPhase;

    public bool Muted { get; set; }
    public bool EngineActive { get; set; }
    public double EngineRpm { get; set; }
    public bool Afterburner { get; set; }
    public bool IsJet { get; set; }
    public bool StallWarning { get; set; }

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
        _player = new AudioStreamPlayer { Stream = gen, VolumeDb = -7.0f };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public void UpdateFlightState(FlightSession? sim)
    {
        if (sim == null || sim.Crashed)
        {
            EngineActive = false;
            StallWarning = false;
            Afterburner = false;
            return;
        }
        EngineActive = !sim.EngineFailed;
        EngineRpm = sim.EngineRpm;
        Afterburner = sim.AfterburnerActive;
        IsJet = sim.Spec.Id is AircraftId.CommercialJet or AircraftId.TacticalFighter;
        StallWarning = sim.IsStalling;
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

            // Continuous procedural engine / turbine bed
            if (EngineActive && EngineRpm > 0.02)
            {
                double baseFreq = IsJet ? (110.0 + EngineRpm * 240.0) : (48.0 + EngineRpm * 92.0);
                _enginePhase += baseFreq * dt * Math.PI * 2.0;
                _engineHarmPhase += baseFreq * (IsJet ? 2.15 : 2.0) * dt * Math.PI * 2.0;

                double engineVol = 0.045 + EngineRpm * 0.075;
                if (IsJet)
                {
                    double hiss = ((_rng.NextDouble() * 2.0) - 1.0) * (Afterburner ? 0.11 : 0.045) * EngineRpm;
                    sample += (Math.Sin(_enginePhase) * 0.55 + Math.Sin(_engineHarmPhase) * 0.25) * engineVol + hiss;
                }
                else
                {
                    double prop = Math.Sin(_enginePhase) * 0.72 + Math.Sin(_engineHarmPhase) * 0.28;
                    sample += prop * engineVol;
                }
            }

            // Stall warning horn
            if (StallWarning)
            {
                _stallPhase += 760.0 * dt * Math.PI * 2.0;
                double pulse = Math.Sin(Time.GetTicksMsec() * 0.018) > 0.0 ? 1.0 : 0.15;
                sample += Math.Sin(_stallPhase) * 0.16 * pulse;
            }

            // Discrete event tones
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
                    _tonePhase += freq * dt * Math.PI * 2.0;
                    sample += Math.Sin(_tonePhase) * env * tone.Gain;
                }

                _tones[t] = tone.Step(dt);
            }

            float clamped = (float)Math.Clamp(sample, -0.85, 0.85);
            _playback.PushFrame(new GodotVec2(clamped, clamped));
        }
    }

    private void Enqueue(double f0, double f1, double duration, double gain, bool noise = false)
    {
        if (Muted || _playback == null || _tones.Count >= 10) return;
        _tones.Add(new ActiveTone(f0, f1, duration, gain, noise));
    }

    public void PlayClick() => Enqueue(680, 940, 0.05, 0.12);
    public void PlayGearFlap() => Enqueue(190, 115, 0.18, 0.18, noise: true);
    public void PlayTouchdown() => Enqueue(260, 75, 0.16, 0.24, noise: true);
    public void PlayAtcBeep() => Enqueue(1180, 1180, 0.075, 0.10);
    public void PlayGpwsAlert()
    {
        Enqueue(880, 440, 0.22, 0.24);
        Enqueue(660, 330, 0.22, 0.20);
    }
    public void PlayTargetLock() => Enqueue(920, 1320, 0.11, 0.16);
    public void PlayTargetIntercept()
    {
        Enqueue(520, 1480, 0.20, 0.22);
        Enqueue(140, 42, 0.32, 0.24, noise: true);
    }
    public void PlayVictory()
    {
        Enqueue(523.25, 523.25, 0.14, 0.16);
        Enqueue(659.25, 659.25, 0.16, 0.16);
        Enqueue(783.99, 1046.5, 0.28, 0.18);
    }
    public void PlayCrash() => Enqueue(130, 28, 0.55, 0.36, noise: true);
}
