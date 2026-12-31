using System;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Borde punteado animado puramente visual (nunca intercepta ratón ni foco).
/// Se detiene cuando ReducedMotion está activado.
/// </summary>
public partial class DashedBorderOverlay : Control
{
    private float _dashOffset;
    private bool _active;
    private Color _color = new("#38BDF8");

    public bool ReducedMotion { get; set; }
    public float Thickness { get; set; } = 2.0f;
    public float DashLength { get; set; } = 8.0f;
    public float GapLength { get; set; } = 5.0f;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void Configure(bool active, Color color)
    {
        _active = active;
        _color = color;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_active || ReducedMotion)
        {
            return;
        }
        _dashOffset = (_dashOffset + (float)delta * 26.0f) % (DashLength + GapLength);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_active)
        {
            return;
        }

        float w = Size.X;
        float h = Size.Y;
        if (w <= 4f || h <= 4f)
        {
            return;
        }

        float pad = 1.5f;
        DrawDashedEdge(new GodotVec2(pad, pad), new GodotVec2(w - pad, pad));
        DrawDashedEdge(new GodotVec2(w - pad, pad), new GodotVec2(w - pad, h - pad));
        DrawDashedEdge(new GodotVec2(w - pad, h - pad), new GodotVec2(pad, h - pad));
        DrawDashedEdge(new GodotVec2(pad, h - pad), new GodotVec2(pad, pad));
    }

    private void DrawDashedEdge(GodotVec2 from, GodotVec2 to)
    {
        var delta = to - from;
        float len = delta.Length();
        if (len <= 0.01f) return;
        var dir = delta / len;
        float period = DashLength + GapLength;
        float pos = -_dashOffset;

        while (pos < len)
        {
            float start = Math.Max(0f, pos);
            float end = Math.Min(len, pos + DashLength);
            if (end > start)
            {
                DrawLine(from + dir * start, from + dir * end, _color, Thickness, true);
            }
            pos += period;
        }
    }
}
