using System;
using System.Collections.Generic;
using CarrierOps.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace CarrierOps.GodotUi;

public partial class TacticalAudio : Node
{
    private const float SampleRate = 22050f;
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly Queue<float> _buffer = new();

    public bool Muted { get; set; }

    public override void _Ready()
    {
        _player = new AudioStreamPlayer
        {
            Stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.30f },
            VolumeDb = -8f
        };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public override void _Process(double delta)
    {
        if (_playback == null || _buffer.Count == 0) return;
        int avail = _playback.GetFramesAvailable();
        for (int i = 0; i < avail && _buffer.Count > 0; i++)
        {
            float s = _buffer.Dequeue();
            _playback.PushFrame(new GodotVec2(s, s));
        }
    }

    public void PlayEvent(CarrierAudioEvent evt)
    {
        if (Muted) return;
        switch (evt)
        {
            case CarrierAudioEvent.CatapultLaunch:
                Noise(0.32f, 0.25f); Tone(160f, 360f, 0.25f, 0.22f);
                break;
            case CarrierAudioEvent.ArrestorTrap:
                Tone(130f, 65f, 0.14f, 0.26f, square: true);
                break;
            case CarrierAudioEvent.BolterAlert:
            case CarrierAudioEvent.WaveOffAlert:
                Tone(720f, 940f, 0.12f, 0.24f, square: true);
                Tone(940f, 720f, 0.12f, 0.24f, square: true);
                break;
            case CarrierAudioEvent.DeckFireAlarm:
            case CarrierAudioEvent.CombatAlert:
                Tone(880f, 620f, 0.16f, 0.24f, square: true);
                break;
            case CarrierAudioEvent.SamLaunch:
                Noise(0.22f, 0.22f);
                break;
            case CarrierAudioEvent.ThreatDestroyed:
                Tone(180f, 55f, 0.25f, 0.26f);
                break;
            case CarrierAudioEvent.MissionWon:
                Tone(523f, 659f, 0.10f, 0.22f); Tone(784f, 1046f, 0.18f, 0.24f);
                break;
            case CarrierAudioEvent.MissionLost:
                Tone(260f, 110f, 0.28f, 0.24f, square: true);
                break;
            case CarrierAudioEvent.CommandOk:
                Tone(620f, 780f, 0.05f, 0.14f);
                break;
            case CarrierAudioEvent.CommandErr:
                Tone(220f, 175f, 0.08f, 0.16f, square: true);
                break;
            case CarrierAudioEvent.LsoCall:
                Tone(540f, 660f, 0.06f, 0.12f);
                break;
            case CarrierAudioEvent.CapDispatch:
                Tone(680f, 880f, 0.07f, 0.16f);
                Tone(880f, 1040f, 0.08f, 0.14f);
                break;
        }
    }

    private void Tone(float f0, float f1, float dur, float vol, bool square = false)
    {
        int n = (int)(SampleRate * dur);
        if (_buffer.Count + n > SampleRate * 0.8f) return;
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            phase += Math.Tau * Mathf.Lerp(f0, f1, t) / SampleRate;
            float w = square ? (Math.Sin(phase) >= 0 ? 0.8f : -0.8f) : (float)Math.Sin(phase);
            _buffer.Enqueue(w * (1f - t) * vol);
        }
    }

    private void Noise(float dur, float vol)
    {
        int n = (int)(SampleRate * dur);
        if (_buffer.Count + n > SampleRate * 0.8f) return;
        var rng = new Random(1986);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            _buffer.Enqueue((float)((rng.NextDouble() * 2.0) - 1.0) * (1f - t) * vol);
        }
    }
}
