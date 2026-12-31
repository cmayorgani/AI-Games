using System;
using System.Collections.Generic;
using Godot;
using Submarine.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Submarine.GodotUi;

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
            Stream = new AudioStreamGenerator { MixRate = SampleRate, BufferLength = 0.35f },
            VolumeDb = -7f
        };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public override void _Process(double delta)
    {
        if (_playback == null || _buffer.Count == 0)
        {
            return;
        }
        int avail = _playback.GetFramesAvailable();
        for (int i = 0; i < avail && _buffer.Count > 0; i++)
        {
            float s = _buffer.Dequeue();
            _playback.PushFrame(new GodotVec2(s, s));
        }
    }

    public void PlayEvent(SubAudioEvent evt)
    {
        if (Muted)
        {
            return;
        }

        switch (evt)
        {
            case SubAudioEvent.SonarPing:
                EnqueueTone(1480f, 1460f, 0.38f, 0.30f, decayPower: 2.2f);
                break;
            case SubAudioEvent.PingEcho:
                EnqueueSilence(0.18f);
                EnqueueTone(1420f, 1400f, 0.28f, 0.16f, decayPower: 2.6f);
                break;
            case SubAudioEvent.DiveKlaxon:
                EnqueueTone(420f, 680f, 0.20f, 0.24f, square: true);
                EnqueueTone(680f, 420f, 0.20f, 0.24f, square: true);
                break;
            case SubAudioEvent.TorpedoLaunch:
                EnqueueNoise(0.28f, 0.24f, lowPass: true);
                EnqueueTone(180f, 95f, 0.22f, 0.20f);
                break;
            case SubAudioEvent.DecoyLaunch:
                EnqueueTone(520f, 240f, 0.14f, 0.18f);
                break;
            case SubAudioEvent.HullCreak:
                EnqueueTone(95f, 62f, 0.36f, 0.24f, square: true);
                break;
            case SubAudioEvent.Explosion:
                EnqueueNoise(0.42f, 0.34f, lowPass: true);
                EnqueueTone(85f, 38f, 0.35f, 0.28f);
                break;
            case SubAudioEvent.AlertAsw:
                EnqueueTone(880f, 880f, 0.08f, 0.22f, square: true);
                EnqueueSilence(0.05f);
                EnqueueTone(660f, 660f, 0.10f, 0.22f, square: true);
                break;
            case SubAudioEvent.DamageHit:
                EnqueueNoise(0.25f, 0.32f, lowPass: true);
                EnqueueTone(120f, 55f, 0.22f, 0.26f);
                break;
            case SubAudioEvent.MissionVictory:
                EnqueueTone(440f, 554.37f, 0.12f, 0.22f);
                EnqueueTone(659.25f, 880f, 0.22f, 0.25f);
                break;
            case SubAudioEvent.MissionFailure:
                EnqueueTone(280f, 190f, 0.18f, 0.24f, square: true);
                EnqueueTone(165f, 90f, 0.32f, 0.26f, square: true);
                break;
            case SubAudioEvent.CommandOk:
                EnqueueTone(620f, 760f, 0.05f, 0.14f);
                break;
            case SubAudioEvent.CommandErr:
                EnqueueTone(220f, 180f, 0.09f, 0.18f, square: true);
                break;
        }
    }

    private void EnqueueTone(float startFreq, float endFreq, float duration, float volume, bool square = false, float decayPower = 1.6f)
    {
        int n = (int)(SampleRate * duration);
        if (_buffer.Count + n > SampleRate * 1.1f) return;
        double phase = 0.0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float f = Mathf.Lerp(startFreq, endFreq, t);
            phase += Math.Tau * f / SampleRate;
            float env = MathF.Pow(1f - t, decayPower);
            float w = square ? (Math.Sin(phase) >= 0 ? 0.8f : -0.8f) : (float)Math.Sin(phase);
            _buffer.Enqueue(w * env * volume);
        }
    }

    private void EnqueueNoise(float duration, float volume, bool lowPass)
    {
        int n = (int)(SampleRate * duration);
        if (_buffer.Count + n > SampleRate * 1.1f) return;
        var rng = new Random(1943);
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float raw = (float)((rng.NextDouble() * 2.0) - 1.0);
            if (lowPass)
            {
                prev = (prev * 0.84f) + (raw * 0.16f);
                raw = prev * 1.8f;
            }
            _buffer.Enqueue(raw * (1f - t) * volume);
        }
    }

    private void EnqueueSilence(float duration)
    {
        int n = (int)(SampleRate * duration);
        if (_buffer.Count + n > SampleRate * 1.1f) return;
        for (int i = 0; i < n; i++) _buffer.Enqueue(0f);
    }
}
