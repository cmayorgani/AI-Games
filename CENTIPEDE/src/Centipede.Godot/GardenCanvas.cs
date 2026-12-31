using System;
using Centipede.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Centipede.GodotUi;

/// <summary>
/// Lienzo vectorial táctico del jardín 28×30: hongos con muescas de daño, hongos tóxicos,
/// ciempiés articulado con ojos/antenas/patas, araña, pulga, escorpión, Bug Blaster y popups.
/// </summary>
public partial class GardenCanvas : Control
{
    private CentipedeSession? _session;
    private GardenPalette _palette = GameTheme.NeonArcade1981;
    private float _animTime;
    private Rect2 _fieldRect;
    private float _cellSize = 24f;

    public bool ReducedMotion { get; set; }
    public event Action<float, float>? MouseTargetMoved;
    public event Action<bool>? MouseFireChanged;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void Bind(CentipedeSession session)
    {
        _session = session;
        QueueRedraw();
    }

    public void ApplyPalette(GardenPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!ReducedMotion)
        {
            _animTime += (float)delta;
        }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_session == null || !_session.MouseControlEnabled || _cellSize <= 0f)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            float gx = (motion.Position.X - _fieldRect.Position.X) / _cellSize - 0.5f;
            float gy = (motion.Position.Y - _fieldRect.Position.Y) / _cellSize - 0.5f;
            MouseTargetMoved?.Invoke(gx, gy);
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            MouseFireChanged?.Invoke(mb.Pressed);
        }
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(GodotVec2.Zero, size), _palette.Background, filled: true);

        const float pad = 16f;
        float availW = Math.Max(120f, size.X - pad * 2f);
        float availH = Math.Max(120f, size.Y - pad * 2f);
        _cellSize = Math.Min(availW / CentipedeSession.GridWidth, availH / CentipedeSession.GridHeight);

        float fieldW = _cellSize * CentipedeSession.GridWidth;
        float fieldH = _cellSize * CentipedeSession.GridHeight;
        float ox = (size.X - fieldW) * 0.5f;
        float oy = (size.Y - fieldH) * 0.5f;
        _fieldRect = new Rect2(ox, oy, fieldW, fieldH);

        // Fondo y borde del campo táctico
        DrawRect(_fieldRect, _palette.FieldBackground, filled: true);
        DrawGridLines();
        DrawPlayerZoneDivider();

        if (_session != null)
        {
            DrawMushrooms(_session);
            DrawScorpion(_session.Scorpion);
            DrawFlea(_session.Flea);
            DrawCentipede(_session);
            DrawSpider(_session.Spider);
            DrawProjectiles(_session);
            DrawPlayer(_session);
            DrawFloatingScores(_session);
        }

        DrawRect(_fieldRect, _palette.Border, filled: false, width: 2f);
    }

    private void DrawGridLines()
    {
        float x0 = _fieldRect.Position.X;
        float y0 = _fieldRect.Position.Y;
        float x1 = x0 + _fieldRect.Size.X;
        float y1 = y0 + _fieldRect.Size.Y;

        for (int x = 1; x < CentipedeSession.GridWidth; x++)
        {
            float px = x0 + x * _cellSize;
            DrawLine(new GodotVec2(px, y0), new GodotVec2(px, y1), _palette.GridLine, 1f);
        }
        for (int y = 1; y < CentipedeSession.GridHeight; y++)
        {
            float py = y0 + y * _cellSize;
            DrawLine(new GodotVec2(x0, py), new GodotVec2(x1, py), _palette.GridLine, 1f);
        }
    }

    private void DrawPlayerZoneDivider()
    {
        float divY = _fieldRect.Position.Y + CentipedeSession.PlayerMinY * _cellSize;
        float x0 = _fieldRect.Position.X;
        float x1 = x0 + _fieldRect.Size.X;
        float zoneH = CentipedeSession.PlayerZoneRows * _cellSize;

        var tint = new Color(_palette.ZoneDivider.R, _palette.ZoneDivider.G, _palette.ZoneDivider.B, 0.055f);
        DrawRect(new Rect2(x0, divY, _fieldRect.Size.X, zoneH), tint, filled: true);

        // Línea punteada sutil de la zona del jugador
        float dash = Math.Max(6f, _cellSize * 0.45f);
        float gap = dash * 0.65f;
        for (float px = x0; px < x1; px += dash + gap)
        {
            DrawLine(new GodotVec2(px, divY), new GodotVec2(Math.Min(px + dash, x1), divY), _palette.ZoneDivider, 1.5f);
        }
    }

    private void DrawMushrooms(CentipedeSession session)
    {
        float pulse = ReducedMotion ? 0f : 0.5f + 0.5f * Mathf.Sin(_animTime * 6f);

        foreach (var m in session.Mushrooms.Values)
        {
            var center = CellCenter(m.X, m.Y);
            float r = _cellSize * 0.42f;

            var capColor = m.IsPoisoned
                ? _palette.PoisonCap.Lerp(_palette.PoisonAccent, pulse * 0.35f)
                : _palette.MushroomCap;
            var stemColor = m.IsPoisoned ? _palette.PoisonAccent : _palette.MushroomStem;
            var outlineColor = m.IsPoisoned ? _palette.PoisonAccent : _palette.MushroomBorder;

            // Tallo del hongo
            float stemW = _cellSize * 0.34f;
            float stemH = _cellSize * 0.36f;
            DrawRect(new Rect2(center.X - stemW * 0.5f, center.Y + _cellSize * 0.02f, stemW, stemH), stemColor, true);

            // Sombrero semicircular / poligonal estilizado
            var capRect = new Rect2(center.X - r, center.Y - r * 0.92f, r * 2f, r * 1.15f);
            DrawRect(capRect, capColor, true);
            DrawRect(new Rect2(capRect.Position.X + r * 0.16f, capRect.Position.Y - r * 0.18f, capRect.Size.X - r * 0.32f, r * 0.35f), capColor, true);
            DrawRect(capRect, outlineColor, false, 1.2f);

            // Icono tóxico dentado distintivo para hongos envenenados
            if (m.IsPoisoned)
            {
                float s = r * 0.50f;
                var top = new GodotVec2(center.X, center.Y - s * 1.3f);
                var left = new GodotVec2(center.X - s, center.Y - s * 0.1f);
                var right = new GodotVec2(center.X + s, center.Y - s * 0.1f);
                DrawLine(top, left, _palette.Background, 2f);
                DrawLine(top, right, _palette.Background, 2f);
                DrawLine(left, right, _palette.Background, 2f);
                DrawCircle(new GodotVec2(center.X, center.Y - s * 0.55f), Math.Max(1.5f, _cellSize * 0.07f), _palette.Background);
            }

            // Muescas progresivas según HP (4 intacto -> 1 muy dañado)
            int damage = MushroomState.MaxHp - m.Hp;
            if (damage >= 1)
            {
                DrawRect(new Rect2(center.X - r * 0.85f, center.Y + _cellSize * 0.14f, r * 0.72f, r * 0.45f), _palette.FieldBackground, true);
            }
            if (damage >= 2)
            {
                DrawRect(new Rect2(center.X + r * 0.14f, center.Y + _cellSize * 0.10f, r * 0.72f, r * 0.50f), _palette.FieldBackground, true);
            }
            if (damage >= 3)
            {
                DrawRect(new Rect2(center.X - r * 0.30f, center.Y - r * 0.95f, r * 0.62f, r * 0.78f), _palette.FieldBackground, true);
            }
        }
    }

    private void DrawCentipede(CentipedeSession session)
    {
        float legPhase = ReducedMotion ? 0f : Mathf.Sin(_animTime * 18f);

        for (int i = session.Segments.Count - 1; i >= 0; i--)
        {
            var seg = session.Segments[i];
            var center = CellCenter(seg.X, seg.Y);
            float r = _cellSize * (seg.IsHead ? 0.44f : 0.39f);

            var bodyColor = seg.PoisonedDive
                ? _palette.PoisonAccent
                : (seg.IsHead ? _palette.CentipedeHead : _palette.CentipedeBody);

            // Patas animadas laterales
            float swing = ((i % 2 == 0) ? 1f : -1f) * legPhase * _cellSize * 0.10f;
            float legSpan = r * 1.38f;
            var legColor = seg.PoisonedDive ? _palette.PoisonCap : _palette.CentipedeHead;
            DrawLine(center + new GodotVec2(-r * 0.5f, -r * 0.2f), center + new GodotVec2(-legSpan, -r * 0.4f + swing), legColor, 2f);
            DrawLine(center + new GodotVec2(r * 0.5f, -r * 0.2f), center + new GodotVec2(legSpan, -r * 0.4f - swing), legColor, 2f);
            DrawLine(center + new GodotVec2(-r * 0.5f, r * 0.25f), center + new GodotVec2(-legSpan, r * 0.48f - swing), legColor, 2f);
            DrawLine(center + new GodotVec2(r * 0.5f, r * 0.25f), center + new GodotVec2(legSpan, r * 0.48f + swing), legColor, 2f);

            // Cuerpo circular con borde nítido
            DrawCircle(center, r, bodyColor);
            DrawArc(center, r, 0f, Mathf.Tau, 18, _palette.Background, 1.5f);

            if (seg.IsHead)
            {
                float dir = seg.DirX >= 0 ? 1f : -1f;
                float eyeOffsetX = dir * r * 0.32f;
                float eyeOffsetY = seg.PoisonedDive ? r * 0.30f : -r * 0.22f;
                float eyeR = Math.Max(2f, r * 0.22f);
                DrawCircle(center + new GodotVec2(eyeOffsetX, eyeOffsetY), eyeR, _palette.CentipedeEye);
                DrawCircle(center + new GodotVec2(eyeOffsetX, -eyeOffsetY * 0.7f), eyeR, _palette.CentipedeEye);

                // Antenas direccionales
                var antBase1 = center + new GodotVec2(dir * r * 0.65f, -r * 0.38f);
                var antTip1 = antBase1 + new GodotVec2(dir * r * 0.55f, -r * 0.45f + swing * 0.4f);
                var antBase2 = center + new GodotVec2(dir * r * 0.65f, r * 0.38f);
                var antTip2 = antBase2 + new GodotVec2(dir * r * 0.55f, r * 0.45f - swing * 0.4f);
                DrawLine(antBase1, antTip1, bodyColor, 1.8f);
                DrawLine(antBase2, antTip2, bodyColor, 1.8f);
            }
            else
            {
                // Brillo dorsal del segmento
                DrawCircle(center + new GodotVec2(0f, -r * 0.18f), r * 0.26f, bodyColor.Lightened(0.28f));
            }
        }
    }

    private void DrawSpider(SpiderState? spider)
    {
        if (spider == null)
        {
            return;
        }

        var c = CellCenter(spider.X, spider.Y);
        float r = _cellSize * 0.34f;
        float wobble = ReducedMotion ? 0f : Mathf.Sin(_animTime * 22f) * _cellSize * 0.12f;

        // 8 patas articuladas
        for (int side = -1; side <= 1; side += 2)
        {
            for (int leg = 0; leg < 4; leg++)
            {
                float yOff = (leg - 1.5f) * r * 0.42f;
                float phase = ((leg % 2 == 0) ? 1f : -1f) * wobble;
                var knee = c + new GodotVec2(side * r * 1.15f, yOff - r * 0.35f + phase);
                var foot = c + new GodotVec2(side * r * 1.65f, yOff + r * 0.35f - phase * 0.6f);
                DrawLine(c + new GodotVec2(side * r * 0.45f, yOff * 0.5f), knee, _palette.SpiderColor, 2f);
                DrawLine(knee, foot, _palette.SpiderColor, 1.8f);
            }
        }

        DrawCircle(c, r, _palette.SpiderColor);
        DrawCircle(c + new GodotVec2(-r * 0.32f, -r * 0.15f), Math.Max(1.6f, r * 0.20f), _palette.ScoreSpecial);
        DrawCircle(c + new GodotVec2(r * 0.32f, -r * 0.15f), Math.Max(1.6f, r * 0.20f), _palette.ScoreSpecial);
    }

    private void DrawFlea(FleaState? flea)
    {
        if (flea == null)
        {
            return;
        }

        var c = CellCenter(flea.X, flea.Y);
        float r = _cellSize * 0.36f;
        var bodyColor = flea.IsAccelerated ? _palette.Warning : _palette.FleaColor;

        DrawCircle(c + new GodotVec2(0f, -r * 0.1f), r * 0.85f, bodyColor);
        DrawCircle(c + new GodotVec2(-r * 0.42f, -r * 0.38f), r * 0.26f, _palette.Background);
        DrawCircle(c + new GodotVec2(r * 0.42f, -r * 0.38f), r * 0.26f, _palette.Background);
        // Patas saltarinas
        DrawLine(c + new GodotVec2(-r * 0.55f, r * 0.15f), c + new GodotVec2(-r * 1.05f, r * 0.9f), bodyColor, 2f);
        DrawLine(c + new GodotVec2(r * 0.55f, r * 0.15f), c + new GodotVec2(r * 1.05f, r * 0.9f), bodyColor, 2f);
        DrawLine(c + new GodotVec2(-r * 0.35f, r * 0.4f), c + new GodotVec2(-r * 0.5f, r * 1.0f), bodyColor, 1.8f);
        DrawLine(c + new GodotVec2(r * 0.35f, r * 0.4f), c + new GodotVec2(r * 0.5f, r * 1.0f), bodyColor, 1.8f);
    }

    private void DrawScorpion(ScorpionState? scorpion)
    {
        if (scorpion == null)
        {
            return;
        }

        var c = CellCenter(scorpion.X, scorpion.Y);
        float dir = scorpion.DirX >= 0 ? 1f : -1f;
        float r = _cellSize * 0.38f;
        var color = _palette.ScorpionColor;

        // Cuerpo alargado
        DrawRect(new Rect2(c.X - r * 0.9f, c.Y - r * 0.38f, r * 1.8f, r * 0.76f), color, true);
        // Cola arqueada con aguijón tóxico
        var tail1 = c + new GodotVec2(-dir * r * 0.95f, -r * 0.2f);
        var tail2 = c + new GodotVec2(-dir * r * 1.2f, -r * 0.95f);
        var stinger = c + new GodotVec2(-dir * r * 0.45f, -r * 1.15f);
        DrawLine(tail1, tail2, color, 2.5f);
        DrawLine(tail2, stinger, _palette.PoisonAccent, 2.5f);
        // Pinza delantera
        DrawLine(c + new GodotVec2(dir * r * 0.9f, 0f), c + new GodotVec2(dir * r * 1.45f, -r * 0.48f), color, 2.5f);
        DrawLine(c + new GodotVec2(dir * r * 0.9f, 0f), c + new GodotVec2(dir * r * 1.45f, r * 0.48f), color, 2.5f);
    }

    private void DrawProjectiles(CentipedeSession session)
    {
        float pw = Math.Max(3f, _cellSize * 0.14f);
        float ph = _cellSize * 0.65f;
        foreach (var proj in session.Projectiles)
        {
            var c = CellCenter(proj.X, proj.Y);
            DrawRect(new Rect2(c.X - pw * 0.5f, c.Y - ph * 0.5f, pw, ph), _palette.ProjectileColor, true);
        }
    }

    private void DrawPlayer(CentipedeSession session)
    {
        // Parpadeo sutil durante invulnerabilidad tras reaparecer
        if (session.IsInvulnerable && !ReducedMotion && ((int)(_animTime * 16f) % 2 == 0))
        {
            return;
        }

        var c = CellCenter(session.PlayerX, session.PlayerY);
        float r = _cellSize * 0.44f;

        // Bug Blaster vectorial con cañón central y base alada
        var pts = new[]
        {
            c + new GodotVec2(0f, -r * 1.05f),
            c + new GodotVec2(r * 0.30f, -r * 0.15f),
            c + new GodotVec2(r * 0.95f, r * 0.45f),
            c + new GodotVec2(r * 0.45f, r * 0.92f),
            c + new GodotVec2(-r * 0.45f, r * 0.92f),
            c + new GodotVec2(-r * 0.95f, r * 0.45f),
            c + new GodotVec2(-r * 0.30f, -r * 0.15f)
        };
        DrawColoredPolygon(pts, _palette.PlayerColor);
        DrawCircle(c + new GodotVec2(0f, -r * 0.05f), Math.Max(2.2f, r * 0.24f), _palette.Accent);
        DrawCircle(c + new GodotVec2(0f, -r * 0.92f), Math.Max(2.0f, r * 0.14f), _palette.ProjectileColor);
    }

    private void DrawFloatingScores(CentipedeSession session)
    {
        var font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(11, (int)(_cellSize * 0.52f));
        foreach (var fs in session.FloatingScores)
        {
            float alpha = Mathf.Clamp(fs.RemainingSeconds / Math.Max(0.1f, fs.TotalSeconds), 0f, 1f);
            var baseCol = fs.IsSpecial ? _palette.ScoreSpecial : _palette.ScorePopup;
            var col = new Color(baseCol.R, baseCol.G, baseCol.B, alpha);
            var pos = CellCenter(fs.X, fs.Y) + new GodotVec2(-fontSize, 0f);
            DrawString(font, pos, fs.Text, HorizontalAlignment.Left, -1, fontSize, col);
        }
    }

    private GodotVec2 CellCenter(float gx, float gy)
    {
        return new GodotVec2(
            _fieldRect.Position.X + (gx + 0.5f) * _cellSize,
            _fieldRect.Position.Y + (gy + 0.5f) * _cellSize);
    }
}
