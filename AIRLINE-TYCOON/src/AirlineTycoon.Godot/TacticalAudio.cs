using System;
using System.Collections.Generic;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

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
            Stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.25f },
            VolumeDb = -10f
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

    public void PlayEvent(AirlineAudioEvent evt)
    {
        if (Muted) return;
        switch (evt)
        {
            case AirlineAudioEvent.RouteOpened:
                Tone(523f, 659f, 0.08f, 0.16f);
                break;
            case AirlineAudioEvent.AircraftBought:
                Tone(440f, 880f, 0.12f, 0.18f);
                break;
            case AirlineAudioEvent.EventAlert:
                Tone(740f, 520f, 0.14f, 0.18f);
                break;
            case AirlineAudioEvent.ScenarioWon:
                Tone(523f, 784f, 0.14f, 0.20f);
                Tone(784f, 1046f, 0.20f, 0.22f);
                break;
            case AirlineAudioEvent.ScenarioLost:
                Tone(260f, 150f, 0.24f, 0.22f);
                break;
        }
    }

    private void Tone(float f0, float f1, float dur, float vol)
    {
        int n = (int)(SampleRate * dur);
        if (_buffer.Count + n > SampleRate * 0.5f) return;
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            phase += Math.Tau * Mathf.Lerp(f0, f1, t) / SampleRate;
            _buffer.Enqueue((float)Math.Sin(phase) * (1f - t) * vol);
        }
    }
}
