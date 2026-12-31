using System;
using Godot;
using Pinball.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Pinball.GodotUi;

/// <summary>
/// Renderizador vectorial 2D de la mesa de Pinball centrado en el viewport,
/// con iluminación reactiva, estela metálica, resorte del émbolo, sacudida de nudge
/// y control opcional de flippers por clic/toque en mitades izquierda/derecha.
/// </summary>
public partial class TableCanvas : Control
{
    private PinballSession? _session;
    private PinballPalette _palette = GameTheme.NeonArcade1985;
    private double _pulseTime;
    private bool _mouseLeftHeld;
    private bool _mouseRightHeld;

    public bool ReducedMotion { get; set; }
    public event Action<bool>? MouseLeftFlipper;
    public event Action<bool>? MouseRightFlipper;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        ClipContents = true;
        FocusMode = FocusModeEnum.None;
    }

    public void BindSession(PinballSession? session)
    {
        _session = session;
        QueueRedraw();
    }

    public void ApplyPalette(PinballPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _pulseTime += delta;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                if (mb.Position.X < Size.X * 0.5f)
                {
                    _mouseLeftHeld = true;
                    MouseLeftFlipper?.Invoke(true);
                }
                else
                {
                    _mouseRightHeld = true;
                    MouseRightFlipper?.Invoke(true);
                }
            }
            else
            {
                if (_mouseLeftHeld)
                {
                    _mouseLeftHeld = false;
                    MouseLeftFlipper?.Invoke(false);
                }
                if (_mouseRightHeld)
                {
                    _mouseRightHeld = false;
                    MouseRightFlipper?.Invoke(false);
                }
            }
        }
    }

    public override void _Draw()
    {
        // Fondo general del área de juego
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);

        if (_session == null) return;

        var table = _session.Table;
        float pad = 14f;
        float scaleX = (Size.X - pad * 2f) / (float)table.Width;
        float scaleY = (Size.Y - pad * 2f) / (float)table.Height;
        float scale = Math.Max(0.25f, Math.Min(scaleX, scaleY));

        float drawW = (float)table.Width * scale;
        float drawH = (float)table.Height * scale;
        float originX = (Size.X - drawW) * 0.5f;
        float originY = (Size.Y - drawH) * 0.5f;

        // Sutil sacudida de cámara al golpear (Nudge), desactivada en Movimiento Reducido
        if (!ReducedMotion && _session.NudgeShakeTimer > 0.0)
        {
            float fade = (float)(_session.NudgeShakeTimer / 0.16);
            float osc = Mathf.Sin((float)_pulseTime * 90f);
            originX += (float)_session.NudgeShakeVector.X * fade * osc;
            originY += (float)_session.NudgeShakeVector.Y * fade * osc;
        }

        GodotVec2 ToScreen(Vec2 v) => new(originX + (float)v.X * scale, originY + (float)v.Y * scale);
        float S(double d) => (float)d * scale;

        // Mueble exterior y fondo del playfield
        var cabinetRect = new Rect2(originX - 8f, originY - 8f, drawW + 16f, drawH + 16f);
        DrawRect(cabinetRect, _palette.CabinetOuter);
        DrawRect(cabinetRect, _palette.Border, filled: false, width: 2.5f);

        var playRect = new Rect2(originX + S(16), originY + S(16), S(568), S(928));
        DrawRect(playRect, _palette.PlayfieldBg);

        // Cuadrícula decorativa sutil
        for (double gx = 60; gx < 560; gx += 60)
        {
            DrawLine(ToScreen(new Vec2(gx, 40)), ToScreen(new Vec2(gx, 920)), _palette.PlayfieldGrid, 1f);
        }
        for (double gy = 80; gy < 920; gy += 80)
        {
            DrawLine(ToScreen(new Vec2(20, gy)), ToScreen(new Vec2(532, gy)), _palette.PlayfieldGrid, 1f);
        }

        // Arte geométrico central de la mesa adaptado a cada temática
        DrawTableMotif(table.Id, ToScreen, S);

        // Carriles superiores A-I-G
        DrawRollovers(ToScreen, S);

        // Indicador luminoso de BALL SAVE en el centro bajo
        DrawBallSaveBadge(ToScreen, S);

        // Kickback en el outlane izquierdo
        DrawKickback(ToScreen, S);

        // Indicador TILT sobre el playfield
        if (_session.IsTilted)
        {
            var tiltPos = ToScreen(new Vec2(276, 548));
            float blink = ReducedMotion ? 1f : (Mathf.Sin((float)_pulseTime * 12f) > 0f ? 1f : 0.45f);
            DrawCircle(tiltPos, S(68), new Color(_palette.Critical, 0.18f * blink));
            DrawString(
                ThemeDB.FallbackFont,
                tiltPos + new GodotVec2(-S(52), S(12)),
                "TILT!",
                HorizontalAlignment.Center,
                S(104),
                Math.Max(16, (int)S(36)),
                _palette.Critical);
        }

        // Slingshots triangulares
        DrawSlingshots(ToScreen, S);

        // 4 Drop Targets
        DrawDropTargets(ToScreen, S);

        // Paredes y arco superior
        foreach (var wall in table.Walls)
        {
            Color wallCol = wall.IsDecorativeGate
                ? new Color(_palette.Warning, 0.72f)
                : _palette.Border.Lightened(0.28f);
            float width = wall.IsDecorativeGate ? Math.Max(1.5f, S(2.5)) : Math.Max(2f, S(4.2));
            DrawLine(ToScreen(wall.A), ToScreen(wall.B), wallCol, width, antialiased: true);
        }

        // Émbolo / Plunger visible en el carril derecho
        DrawPlunger(ToScreen, S);

        // Pop Bumpers con iluminación reactiva
        DrawBumpers(ToScreen, S);

        // Flippers
        DrawFlipper(_session.LeftFlipper, ToScreen, S);
        DrawFlipper(_session.RightFlipper, ToScreen, S);

        // Estela y bolas metálicas
        DrawBalls(ToScreen, S);

        // Nombre sutil de mesa grabado en la parte baja
        DrawString(
            ThemeDB.FallbackFont,
            ToScreen(new Vec2(170, 932)),
            table.Name.ToUpperInvariant(),
            HorizontalAlignment.Center,
            S(212),
            Math.Max(10, (int)S(12)),
            new Color(_palette.TextMuted, 0.65f));
    }

    private void DrawTableMotif(string tableId, Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        var centerMark = toScreen(new Vec2(276, 540));
        if (tableId == "space-p31")
        {
            // Órbitas y estrellas sutiles de Estación Espacial (cyan/violeta)
            DrawArc(centerMark, s(112), 0f, Mathf.Tau, 48, new Color(_palette.SecondaryAccent, 0.18f), Math.Max(1.5f, s(2.5)));
            DrawArc(centerMark, s(74), 0f, Mathf.Tau, 36, new Color(_palette.PrimaryAccent, 0.22f), Math.Max(1.5f, s(2)));
            DrawArc(toScreen(new Vec2(276, 355)), s(118), 0f, Mathf.Tau, 48, new Color(_palette.PrimaryAccent, 0.14f), Math.Max(1f, s(1.8)));
            double[,] stars = { { 110, 230 }, { 430, 225 }, { 145, 515 }, { 415, 520 }, { 276, 125 } };
            for (int i = 0; i < stars.GetLength(0); i++)
            {
                DrawCircle(toScreen(new Vec2(stars[i, 0], stars[i, 1])), s(3), new Color(_palette.PrimaryAccent, 0.35f));
            }
        }
        else if (tableId == "faro-retro")
        {
            // Haz de luz y rosa náutica de Faro Retro (ámbar/azul marino)
            var lantern = toScreen(new Vec2(276, 540));
            var beamLeft = new[]
            {
                lantern,
                toScreen(new Vec2(90, 210)),
                toScreen(new Vec2(215, 210))
            };
            var beamRight = new[]
            {
                lantern,
                toScreen(new Vec2(337, 210)),
                toScreen(new Vec2(462, 210))
            };
            DrawColoredPolygon(beamLeft, new Color(_palette.PrimaryAccent, 0.08f));
            DrawColoredPolygon(beamRight, new Color(_palette.PrimaryAccent, 0.08f));
            DrawArc(lantern, s(86), 0f, Mathf.Tau, 48, new Color(_palette.PrimaryAccent, 0.20f), Math.Max(1.5f, s(2.5)));
            DrawArc(lantern, s(48), 0f, Mathf.Tau, 32, new Color(_palette.SecondaryAccent, 0.20f), Math.Max(1.5f, s(2)));
        }
        else
        {
            DrawArc(centerMark, s(92), 0f, Mathf.Tau, 48, new Color(_palette.PrimaryAccent, 0.16f), Math.Max(1.5f, s(3)));
            DrawArc(centerMark, s(58), 0f, Mathf.Tau, 36, new Color(_palette.SecondaryAccent, 0.18f), Math.Max(1.5f, s(2)));
        }
    }

    private void DrawKickback(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        bool lit = _session.KickbackLit && !_session.IsTilted;
        bool flashing = _session.KickbackFlashTimer > 0.0;

        float pulse = (!ReducedMotion && lit)
            ? (0.60f + 0.40f * Mathf.Sin((float)_pulseTime * 9f))
            : (lit ? 1f : 0.25f);

        // Haz de disparo vertical al activarse el kickback
        if (flashing)
        {
            float alpha = Mathf.Clamp((float)(_session.KickbackFlashTimer / 0.45), 0f, 1f);
            var beamRect = new Rect2(toScreen(new Vec2(28, 560)), new GodotVec2(s(32), s(210)));
            DrawRect(beamRect, new Color(_palette.PrimaryAccent, 0.35f * alpha));
        }

        // Pistón/indicador en la base del outlane izquierdo (x=22..66, y=732..778)
        var baseRect = new Rect2(toScreen(new Vec2(24, 742)), new GodotVec2(s(40), s(28)));
        Color fill = flashing
            ? _palette.BallHighlight
            : (lit ? new Color(_palette.PrimaryAccent, 0.42f * pulse) : new Color(_palette.SurfaceElevated, 0.35f));
        Color border = (lit || flashing) ? _palette.PrimaryAccent : _palette.Border;
        DrawRect(baseRect, fill);
        DrawRect(baseRect, border, filled: false, width: Math.Max(1.5f, s(2.2)));

        // Flecha hacia arriba dentro del carril
        var tip = toScreen(new Vec2(44, 722));
        var bl = toScreen(new Vec2(30, 740));
        var br = toScreen(new Vec2(58, 740));
        DrawColoredPolygon(new[] { tip, bl, br }, (lit || flashing) ? border : new Color(_palette.Border, 0.45f));

        DrawString(
            ThemeDB.FallbackFont,
            toScreen(new Vec2(24, 762)),
            "KB",
            HorizontalAlignment.Center,
            s(40),
            Math.Max(9, (int)s(11)),
            (lit || flashing) ? _palette.BallHighlight : _palette.TextMuted);
    }

    private void DrawRollovers(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        foreach (var lane in _session.Rollovers)
        {
            var p = toScreen(lane.Position);
            float r = s(lane.Radius);
            bool lit = lane.IsLit || lane.FlashTimer > 0.0;
            Color fill = lit
                ? new Color(_palette.RolloverLit, lane.FlashTimer > 0 ? 0.95f : 0.72f)
                : new Color(_palette.SurfaceElevated, 0.85f);
            DrawCircle(p, r, fill);
            DrawArc(p, r, 0f, Mathf.Tau, 24, lit ? _palette.BallHighlight : _palette.Border, Math.Max(1.5f, s(2)));
            DrawString(
                ThemeDB.FallbackFont,
                p + new GodotVec2(-r, s(6)),
                lane.Label.ToString(),
                HorizontalAlignment.Center,
                r * 2f,
                Math.Max(11, (int)s(18)),
                lit ? _palette.DmdBg : _palette.TextMuted);
        }
    }

    private void DrawBallSaveBadge(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        bool active = _session.BallSaveTimer > 0.0 && !_session.IsTilted;
        var pos = toScreen(new Vec2(276, 682));
        float pulse = (!ReducedMotion && active)
            ? (0.55f + 0.45f * Mathf.Sin((float)_pulseTime * 10f))
            : (active ? 1f : 0.22f);

        Color fill = active ? new Color(_palette.PrimaryAccent, 0.35f * pulse) : new Color(_palette.SurfaceElevated, 0.35f);
        Color border = active ? _palette.PrimaryAccent : _palette.Border;
        DrawCircle(pos, s(26), fill);
        DrawArc(pos, s(26), 0f, Mathf.Tau, 24, border, Math.Max(1.5f, s(2.2)));
        DrawString(
            ThemeDB.FallbackFont,
            pos + new GodotVec2(-s(24), s(4)),
            active ? "SAVE" : "SAFE",
            HorizontalAlignment.Center,
            s(48),
            Math.Max(9, (int)s(11)),
            active ? _palette.BallHighlight : _palette.TextMuted);
    }

    private void DrawBumpers(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        foreach (var b in _session.Bumpers)
        {
            var p = toScreen(b.Position);
            float r = s(b.Radius);
            bool flashing = b.FlashTimer > 0.0;
            float ringBoost = (!ReducedMotion && flashing) ? s(5.0 * (b.FlashTimer / 0.22)) : 0f;

            // Halo exterior
            if (flashing)
            {
                DrawCircle(p, r + ringBoost + s(6), new Color(_palette.BumperLit, 0.38f));
            }
            // Cuerpo
            DrawCircle(p, r + ringBoost * 0.4f, flashing ? _palette.BumperLit : _palette.SurfaceElevated);
            DrawArc(p, r + ringBoost * 0.4f, 0f, Mathf.Tau, 32, _palette.SecondaryAccent, Math.Max(2f, s(4)));
            DrawCircle(p, r * 0.56f, flashing ? _palette.BallHighlight : _palette.SecondaryAccent.Darkened(0.25f));
            DrawArc(p, r * 0.56f, 0f, Mathf.Tau, 24, _palette.PrimaryAccent, Math.Max(1.5f, s(2)));
        }
    }

    private void DrawSlingshots(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        foreach (var sl in _session.Slingshots)
        {
            bool flashing = sl.FlashTimer > 0.0;
            var pts = new[] { toScreen(sl.A), toScreen(sl.B), toScreen(sl.C) };
            var fill = flashing ? new Color(_palette.SlingshotLit, 0.85f) : new Color(_palette.SurfaceElevated, 0.9f);
            DrawColoredPolygon(pts, fill);
            DrawLine(pts[0], pts[1], _palette.Border.Lightened(0.2f), Math.Max(2f, s(3)));
            DrawLine(pts[1], pts[2], _palette.Border.Lightened(0.2f), Math.Max(2f, s(3)));
            // Cara activa brillante
            DrawLine(pts[0], pts[2], flashing ? _palette.BallHighlight : _palette.SlingshotLit, Math.Max(2.5f, s(5.5)));
        }
    }

    private void DrawDropTargets(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        foreach (var dt in _session.DropTargets)
        {
            Color col = dt.IsDown
                ? new Color(_palette.Border, 0.35f)
                : (dt.FlashTimer > 0.0 ? _palette.BallHighlight : _palette.TargetColor);
            float width = dt.IsDown ? Math.Max(1.5f, s(2.5)) : Math.Max(4f, s(8.0));
            DrawLine(toScreen(dt.A), toScreen(dt.B), col, width, antialiased: true);
        }
    }

    private void DrawPlunger(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        double compress = _session.PlungerCharge * 34.0;
        var headTopLeft = new Vec2(540, 892 + compress);
        var headSize = new GodotVec2(s(28), s(10));
        DrawRect(new Rect2(toScreen(headTopLeft), headSize), _palette.PrimaryAccent);

        // Resorte en zigzag
        double springTop = 902 + compress;
        double springBottom = 944;
        int coils = 5;
        for (int i = 0; i < coils; i++)
        {
            double y0 = springTop + (springBottom - springTop) * (i / (double)coils);
            double y1 = springTop + (springBottom - springTop) * ((i + 1) / (double)coils);
            double x0 = (i % 2 == 0) ? 544 : 564;
            double x1 = (i % 2 == 0) ? 564 : 544;
            DrawLine(toScreen(new Vec2(x0, y0)), toScreen(new Vec2(x1, y1)), _palette.Warning, Math.Max(1.5f, s(2.2)));
        }
    }

    private void DrawFlipper(FlipperState f, Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        var p0 = toScreen(f.Pivot);
        var p1 = toScreen(f.Tip);
        float r = s(f.Radius);

        DrawLine(p0, p1, _palette.FlipperColor, r * 2f, antialiased: true);
        DrawCircle(p0, r, _palette.PrimaryAccent);
        DrawCircle(p1, r * 0.85f, _palette.FlipperTip);
        DrawCircle(p0, r * 0.42f, _palette.DmdBg);
    }

    private void DrawBalls(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        if (_session == null) return;
        foreach (var ball in _session.Balls)
        {
            if (!ball.Active) continue;

            // Estela de movimiento (desactivada en Movimiento Reducido)
            if (!ReducedMotion && ball.Trail.Count > 1)
            {
                for (int i = 0; i < ball.Trail.Count; i++)
                {
                    float frac = (float)(i + 1) / (ball.Trail.Count + 1);
                    DrawCircle(
                        toScreen(ball.Trail[i]),
                        s(ball.Radius * (0.28 + 0.55 * frac)),
                        new Color(_palette.PrimaryAccent, frac * 0.24f));
                }
            }

            var pos = toScreen(ball.Position);
            float r = s(ball.Radius);
            DrawCircle(pos + new GodotVec2(s(2), s(3)), r, new Color(0, 0, 0, 0.35f));
            DrawCircle(pos, r, _palette.BallBase);
            DrawCircle(pos + new GodotVec2(-r * 0.32f, -r * 0.32f), r * 0.34f, _palette.BallHighlight);
            DrawArc(pos, r, 0f, Mathf.Tau, 20, _palette.Border, 1.0f);
        }
    }
}
