using Godot;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

/// <summary>
/// Superposición puramente visual que dibuja un borde punteado animado (o estático en ReducedMotion).
/// </summary>
public partial class DashedBorderOverlay : Control
{
    private bool _active;
    private bool _reducedMotion;
    private float _phase;
    private Color _color = new("#38BDF8");
    private float _strokeWidth = 3.0f;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
    }

    public void Configure(bool active, Color color, bool reducedMotion, float strokeWidth = 3.0f)
    {
        _active = active;
        _color = color;
        _reducedMotion = reducedMotion;
        _strokeWidth = strokeWidth;
        Visible = active;
        QueueRedraw();
    }

    public void SetReducedMotion(bool reducedMotion)
    {
        _reducedMotion = reducedMotion;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_active || _reducedMotion)
        {
            return;
        }

        _phase = (_phase + (float)delta * 42.0f) % 24.0f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_active)
        {
            return;
        }

        float pad = _strokeWidth * 0.5f + 1.0f;
        var rect = new Rect2(pad, pad, Size.X - pad * 2f, Size.Y - pad * 2f);
        if (rect.Size.X <= 4f || rect.Size.Y <= 4f)
        {
            return;
        }

        DrawDashedLine(rect.Position, new GodotVec2(rect.End.X, rect.Position.Y), _color, _strokeWidth, 10f, 6f, _phase);
        DrawDashedLine(new GodotVec2(rect.End.X, rect.Position.Y), rect.End, _color, _strokeWidth, 10f, 6f, _phase);
        DrawDashedLine(rect.End, new GodotVec2(rect.Position.X, rect.End.Y), _color, _strokeWidth, 10f, 6f, _phase);
        DrawDashedLine(new GodotVec2(rect.Position.X, rect.End.Y), rect.Position, _color, _strokeWidth, 10f, 6f, _phase);
    }

    private void DrawDashedLine(
        GodotVec2 from,
        GodotVec2 to,
        Color color,
        float width,
        float dash,
        float gap,
        float phase)
    {
        var delta = to - from;
        float length = delta.Length();
        if (length < 1f)
        {
            return;
        }

        var dir = delta / length;
        float cycle = dash + gap;
        float offset = _reducedMotion ? 0f : phase % cycle;
        float dist = -offset;

        while (dist < length)
        {
            float start = Mathf.Max(0f, dist);
            float end = Mathf.Min(length, dist + dash);
            if (end > start)
            {
                DrawLine(from + dir * start, from + dir * end, color, width, antialiased: true);
            }
            dist += cycle;
        }
    }
}
