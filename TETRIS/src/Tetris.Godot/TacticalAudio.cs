using System;
using System.Collections.Generic;
using Godot;
using Tetris.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Tetris.GodotUi;

public partial class TacticalAudio : Node
{
    private const float SampleRate = 22050f;
    private AudioStreamPlayer _player = null!;
    private AudioStreamGeneratorPlayback? _playback;
    private readonly Queue<float> _sampleBuffer = new();

    public bool Muted { get; set; }

    public override void _Ready()
    {
        _player = new AudioStreamPlayer
        {
            Stream = new AudioStreamGenerator
            {
                MixRate = SampleRate,
                BufferLength = 0.25f
            },
            VolumeDb = -8f
        };
        AddChild(_player);
        _player.Play();
        _playback = _player.GetStreamPlayback() as AudioStreamGeneratorPlayback;
    }

    public override void _Process(double delta)
    {
        if (_playback == null || _sampleBuffer.Count == 0)
        {
            return;
        }

        int frames = _playback.GetFramesAvailable();
        for (int i = 0; i < frames && _sampleBuffer.Count > 0; i++)
        {
            float s = _sampleBuffer.Dequeue();
            _playback.PushFrame(new GodotVec2(s, s));
        }
    }

    public void PlayEvent(TetrisAudioEvent evt)
    {
        if (Muted)
        {
            return;
        }

        switch (evt)
        {
            case TetrisAudioEvent.Move:
                EnqueueTone(280f, 300f, 0.025f, 0.14f, square: true);
                break;
            case TetrisAudioEvent.Rotate:
                EnqueueTone(420f, 560f, 0.045f, 0.18f, square: true);
                break;
            case TetrisAudioEvent.SoftDrop:
                EnqueueTone(190f, 160f, 0.02f, 0.10f);
                break;
            case TetrisAudioEvent.HardDrop:
                EnqueueTone(220f, 80f, 0.09f, 0.28f, square: true);
                break;
            case TetrisAudioEvent.Hold:
                EnqueueTone(360f, 520f, 0.055f, 0.18f);
                break;
            case TetrisAudioEvent.Lock:
                EnqueueTone(145f, 105f, 0.05f, 0.20f);
                break;
            case TetrisAudioEvent.LineClear:
                EnqueueTone(523.25f, 783.99f, 0.12f, 0.24f);
                break;
            case TetrisAudioEvent.TetrisClear:
                EnqueueTone(523.25f, 523.25f, 0.07f, 0.26f, square: true);
                EnqueueTone(659.25f, 659.25f, 0.07f, 0.26f, square: true);
                EnqueueTone(783.99f, 1046.5f, 0.18f, 0.28f, square: true);
                break;
            case TetrisAudioEvent.TSpinClear:
                EnqueueTone(440f, 880f, 0.11f, 0.26f, square: true);
                EnqueueTone(660f, 1174.66f, 0.14f, 0.26f);
                break;
            case TetrisAudioEvent.LevelUp:
                EnqueueTone(440f, 554.37f, 0.08f, 0.22f);
                EnqueueTone(659.25f, 880f, 0.14f, 0.25f);
                break;
            case TetrisAudioEvent.Victory:
                EnqueueTone(523.25f, 659.25f, 0.10f, 0.26f);
                EnqueueTone(659.25f, 783.99f, 0.10f, 0.26f);
                EnqueueTone(783.99f, 1046.5f, 0.22f, 0.30f);
                break;
            case TetrisAudioEvent.GameOver:
                EnqueueTone(330f, 220f, 0.14f, 0.25f, square: true);
                EnqueueTone(200f, 95f, 0.28f, 0.28f, square: true);
                break;
        }
    }

    private void EnqueueTone(float startFreq, float endFreq, float durationSec, float volume, bool square = false)
    {
        int count = (int)(SampleRate * durationSec);
        if (_sampleBuffer.Count + count > SampleRate * 0.5f)
        {
            return;
        }

        double phase = 0.0;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)count;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += (Math.Tau * freq) / SampleRate;
            float env = 1f - (t * t);
            float wave = square ? (Math.Sin(phase) >= 0 ? 0.85f : -0.85f) : (float)Math.Sin(phase);
            _sampleBuffer.Enqueue(wave * env * volume);
        }
    }
}
