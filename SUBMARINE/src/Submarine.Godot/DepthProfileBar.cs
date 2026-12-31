using System;
using Godot;
using Submarine.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Submarine.GodotUi;

public partial class DepthProfileBar : Control
{
    private SubPalette _palette = GameTheme.SonarP31;
    private SubmarineSnapshot? _snapshot;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(96, 120);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void ApplyPalette(SubPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void UpdateSnapshot(SubmarineSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Surface, filled: true);
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Border, filled: false, width: 1.5f);

        Font? font = ThemeDB.FallbackFont;
        if (_snapshot == null || font == null)
        {
            return;
        }

        float top = 26f;
        float bottom = Size.Y - 14f;
        float h = Math.Max(40f, bottom - top);
        double maxD = Math.Max(_snapshot.Theater.SeabedDepthMeters, _snapshot.SubSpec.CrushDepthMeters) + 20.0;

        float MapY(double meters) => top + ((float)Math.Clamp(meters / maxD, 0.0, 1.0) * h);

        DrawString(font, new GodotVec2(4f, 16f), "PERFIL (m)", HorizontalAlignment.Center, Size.X - 8f, 11, _palette.Primary);

        // Superficie
        DrawLine(new GodotVec2(6f, top), new GodotVec2(Size.X - 6f, top), _palette.Secondary, 2f);

        // Cota periscópica (18 m)
        float periY = MapY(SubmarineSession.PeriscopeMaxDepthMeters);
        DrawDashedLine(new GodotVec2(6f, periY), new GodotVec2(Size.X - 6f, periY), _palette.Neutral, 1f, 4f);
        DrawString(font, new GodotVec2(6f, periY - 2f), "PERI", HorizontalAlignment.Left, -1, 9, _palette.Neutral);

        // Banda de termoclina
        float tTop = MapY(_snapshot.Theater.ThermoclineTopMeters);
        float tBot = MapY(_snapshot.Theater.ThermoclineBottomMeters);
        DrawRect(new Rect2(6f, tTop, Size.X - 12f, Math.Max(4f, tBot - tTop)), _palette.ThermoclineTint, filled: true);
        DrawString(font, new GodotVec2(6f, (tTop + tBot) * 0.5f + 3f), "CAPA", HorizontalAlignment.Center, Size.X - 12f, 9, _palette.Secondary);

        // Cota de prueba y colapso
        float testY = MapY(_snapshot.SubSpec.TestDepthMeters);
        float crushY = MapY(_snapshot.SubSpec.CrushDepthMeters);
        DrawDashedLine(new GodotVec2(6f, testY), new GodotVec2(Size.X - 6f, testY), _palette.Warning, 1.2f, 5f);
        DrawString(font, new GodotVec2(6f, testY - 2f), $"{_snapshot.SubSpec.TestDepthMeters:0}", HorizontalAlignment.Right, Size.X - 12f, 9, _palette.Warning);
        DrawDashedLine(new GodotVec2(6f, crushY), new GodotVec2(Size.X - 6f, crushY), _palette.Danger, 1.4f, 4f);
        DrawString(font, new GodotVec2(6f, crushY - 2f), "COLAP", HorizontalAlignment.Left, -1, 9, _palette.Danger);

        // Fondo marino
        float bedY = MapY(_snapshot.Theater.SeabedDepthMeters);
        DrawRect(new Rect2(4f, bedY, Size.X - 8f, bottom - bedY + 10f), _palette.SurfaceAlt, filled: true);
        DrawLine(new GodotVec2(4f, bedY), new GodotVec2(Size.X - 4f, bedY), _palette.TextMuted, 2f);

        // Objetivo de profundidad del jugador
        float targetY = MapY(_snapshot.Player.TargetDepthMeters);
        DrawLine(new GodotVec2(14f, targetY), new GodotVec2(Size.X - 14f, targetY), new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, 0.55f), 1.5f);

        // Marcador actual del submarino
        float curY = MapY(_snapshot.Player.DepthMeters);
        Color subCol = _snapshot.Player.DepthMeters > _snapshot.SubSpec.CrushDepthMeters
            ? _palette.Danger
            : _snapshot.Player.DepthMeters > _snapshot.SubSpec.TestDepthMeters
                ? _palette.Warning
                : _palette.Primary;
        DrawRect(new Rect2(Size.X * 0.5f - 14f, curY - 4f, 28f, 8f), subCol, filled: true);
        DrawString(font, new GodotVec2(4f, curY - 7f), $"{_snapshot.Player.DepthMeters:0}m", HorizontalAlignment.Center, Size.X - 8f, 10, subCol);
    }
}
