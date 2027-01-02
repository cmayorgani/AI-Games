using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Submarine.Simulation;
using GodotVec2 = global::Godot.Vector2;
using SimVec2 = Submarine.Simulation.Vec2;

namespace Submarine.GodotUi;

public enum StationView
{
    CicMap = 0,
    Waterfall = 1,
    Periscope = 2
}

public partial class TacticalMapCanvas : Control
{
    private const double TrailSampleIntervalSec = 1.6;
    private const int MaxContactTrailPoints = 18;
    private const double TorpedoTrailSampleIntervalSec = 0.25;
    private const int MaxTorpedoTrailPoints = 14;
    private const double WaterfallWindowSec = 120.0;

    private readonly SubmarineVisuals _visuals = new();
    private readonly Dictionary<int, List<SimVec2>> _contactTrails = new();
    private readonly Dictionary<int, List<SimVec2>> _torpedoTrails = new();

    private SubPalette _palette = GameTheme.SonarP31;
    private SubmarineSnapshot? _snapshot;
    private string? _selectedContactDesignator;
    private StationView _view = StationView.CicMap;
    private double _zoomMetersRadius = 5500.0;
    private bool _reducedMotion;
    private double _animTime;
    private double _lastElapsed = -1.0;
    private double _lastContactTrailSample = -10.0;
    private double _lastTorpedoTrailSample = -10.0;
    private TheaterId _lastTheaterId;

    private bool _isRblDragging;
    private GodotVec2 _rblStart;
    private GodotVec2 _rblEnd;

    public event Action<string?>? ContactSelected;

    public StationView CurrentView
    {
        get => _view;
        set { _view = value; QueueRedraw(); }
    }

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set { _reducedMotion = value; QueueRedraw(); }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;
        ClipContents = true;
    }

    public void ApplyPalette(SubPalette palette)
    {
        _palette = palette;
        _visuals.ResetCaches();
        QueueRedraw();
    }

    public void SetSelectedContact(string? designator)
    {
        _selectedContactDesignator = designator;
        QueueRedraw();
    }

    public void ResetZoom()
    {
        _zoomMetersRadius = 5500.0;
        QueueRedraw();
    }

    public void UpdateSnapshot(SubmarineSnapshot snapshot, double dt)
    {
        if (snapshot.ElapsedSeconds < _lastElapsed - 0.1 || snapshot.Theater.Id != _lastTheaterId)
        {
            _contactTrails.Clear();
            _torpedoTrails.Clear();
            _lastContactTrailSample = -10.0;
            _lastTorpedoTrailSample = -10.0;
            _visuals.ResetCaches();
        }

        _snapshot = snapshot;
        _lastElapsed = snapshot.ElapsedSeconds;
        _lastTheaterId = snapshot.Theater.Id;
        _animTime += dt;

        RecordTrails(snapshot);
        QueueRedraw();
    }

    private void RecordTrails(SubmarineSnapshot snap)
    {
        if (snap.ElapsedSeconds - _lastContactTrailSample >= TrailSampleIntervalSec)
        {
            _lastContactTrailSample = snap.ElapsedSeconds;
            var activeIds = new HashSet<int>();
            foreach (var c in snap.Contacts)
            {
                if (!c.Alive || (!c.DetectedPassive && !c.DetectedVisual))
                {
                    continue;
                }
                activeIds.Add(c.Id);
                if (c.TmaSolutionQuality >= 0.25 || c.DetectedVisual)
                {
                    if (!_contactTrails.TryGetValue(c.Id, out var list))
                    {
                        list = new List<SimVec2>(MaxContactTrailPoints);
                        _contactTrails[c.Id] = list;
                    }
                    if (list.Count == 0 || list[^1].DistanceTo(c.EstimatedPosition) >= 18.0)
                    {
                        list.Add(c.EstimatedPosition);
                        if (list.Count > MaxContactTrailPoints)
                        {
                            list.RemoveAt(0);
                        }
                    }
                }
            }
            var stale = _contactTrails.Keys.Where(id => !activeIds.Contains(id)).ToArray();
            foreach (int id in stale)
            {
                _contactTrails.Remove(id);
            }
        }

        if (snap.ElapsedSeconds - _lastTorpedoTrailSample >= TorpedoTrailSampleIntervalSec)
        {
            _lastTorpedoTrailSample = snap.ElapsedSeconds;
            var aliveTorps = new HashSet<int>();
            foreach (var t in snap.Torpedoes)
            {
                if (!t.Alive) continue;
                aliveTorps.Add(t.Id);
                if (!_torpedoTrails.TryGetValue(t.Id, out var list))
                {
                    list = new List<SimVec2>(MaxTorpedoTrailPoints);
                    _torpedoTrails[t.Id] = list;
                }
                if (list.Count == 0 || list[^1].DistanceTo(t.Position) >= 8.0)
                {
                    list.Add(t.Position);
                    if (list.Count > MaxTorpedoTrailPoints)
                    {
                        list.RemoveAt(0);
                    }
                }
            }
            var staleTorps = _torpedoTrails.Keys.Where(id => !aliveTorps.Contains(id)).ToArray();
            foreach (int id in staleTorps)
            {
                _torpedoTrails.Remove(id);
            }
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_view != StationView.CicMap || _snapshot == null)
        {
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                _zoomMetersRadius = Math.Clamp(_zoomMetersRadius * 0.85, 1800.0, 14000.0);
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                _zoomMetersRadius = Math.Clamp(_zoomMetersRadius * 1.18, 1800.0, 14000.0);
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                if (mb.DoubleClick)
                {
                    ResetZoom();
                }
                else
                {
                    PickContactAt(mb.Position);
                }
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed)
                {
                    _isRblDragging = true;
                    _rblStart = mb.Position;
                    _rblEnd = mb.Position;
                }
                else
                {
                    _isRblDragging = false;
                }
                QueueRedraw();
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mm && _isRblDragging)
        {
            _rblEnd = mm.Position;
            QueueRedraw();
            AcceptEvent();
        }
    }

    private void PickContactAt(GodotVec2 screenPos)
    {
        if (_snapshot == null) return;
        string? best = null;
        float bestDist = 26f;
        foreach (var c in _snapshot.Contacts.Where(x => x.Alive && (x.DetectedPassive || x.DetectedVisual)))
        {
            var p = WorldToScreen(c.TmaSolutionQuality >= 0.35
                ? c.EstimatedPosition
                : (_snapshot.Player.Position + SimVec2.FromBearingDegrees(c.LastBearingDeg) * 1800.0));
            float d = p.DistanceTo(screenPos);
            if (d < bestDist)
            {
                bestDist = d;
                best = c.Designator;
            }
        }
        _selectedContactDesignator = best;
        ContactSelected?.Invoke(best);
        QueueRedraw();
    }

    private GodotVec2 MapCenter => Size * 0.5f;
    private float MapRadiusPx => Math.Max(40f, (Math.Min(Size.X, Size.Y) * 0.5f) - 22f);

    private GodotVec2 WorldToScreen(SimVec2 world)
    {
        if (_snapshot == null) return MapCenter;
        SimVec2 rel = world - _snapshot.Player.Position;
        float scale = MapRadiusPx / (float)_zoomMetersRadius;
        return new GodotVec2(MapCenter.X + ((float)rel.X * scale), MapCenter.Y + ((float)rel.Y * scale));
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Bg, filled: true);
        if (_snapshot == null)
        {
            return;
        }

        switch (_view)
        {
            case StationView.CicMap:
                DrawCicMap(_snapshot);
                break;
            case StationView.Waterfall:
                DrawWaterfall(_snapshot);
                break;
            case StationView.Periscope:
                DrawPeriscope(_snapshot);
                break;
        }
    }

    private void DrawCicMap(SubmarineSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 center = MapCenter;
        float rad = MapRadiusPx;
        float metersToPx = rad / (float)_zoomMetersRadius;
        bool highContrast = _palette.Id == SubPaletteId.AltoContraste;

        // 1. Fondo oceánico batimétrico cacheado recortado en disco circular
        int texSize = Math.Clamp((int)(rad * 1.4f), 256, 512);
        ImageTexture bathy = _visuals.GetBathymetryTexture(_palette, snap.Theater.Id, texSize, texSize);
        DrawTexturedCircle(center, rad, bathy, segments: 72);

        // 2. Bafle ciego de popa (±25° detrás del rumbo propio)
        float sternDeg = (float)SimVec2.NormalizeDegrees(snap.Player.HeadingDeg + 180.0);
        Color baffleFill = new(_palette.Danger.R, _palette.Danger.G, _palette.Danger.B, highContrast ? 0.14f : 0.08f);
        Color baffleEdge = new(_palette.Danger.R, _palette.Danger.G, _palette.Danger.B, highContrast ? 0.50f : 0.28f);
        DrawBearingSector(center, rad * 0.96f, sternDeg - 25f, sternDeg + 25f, baffleFill, baffleEdge);
        if (font != null)
        {
            GodotVec2 bPos = center + BearingToScreenDir(sternDeg) * (rad * 0.62f);
            DrawString(font, bPos - new GodotVec2(24f, 0f), "BAFLE", HorizontalAlignment.Left, -1, 9, new Color(_palette.Danger.R, _palette.Danger.G, _palette.Danger.B, 0.58f));
        }

        // 3. Anillos de alcance sonar y cruz de ejes
        Color dim = new(_palette.Border.R, _palette.Border.G, _palette.Border.B, highContrast ? 0.38f : 0.22f);
        for (int i = 1; i <= 4; i++)
        {
            float r = rad * (i / 4f);
            DrawArc(center, r, 0f, Mathf.Tau, 72, i == 4 ? _palette.Border : dim, i == 4 ? 2.2f : 1f);
            if (font != null)
            {
                double km = (_zoomMetersRadius * (i / 4.0)) / 1000.0;
                DrawTag(font, new GodotVec2(center.X + 5f, center.Y - r + 13f), $"{km:0.0} km", _palette.TextMuted, 10, 0.55f);
            }
        }

        DrawLine(new GodotVec2(center.X, center.Y - rad), new GodotVec2(center.X, center.Y + rad), dim, 1f);
        DrawLine(new GodotVec2(center.X - rad, center.Y), new GodotVec2(center.X + rad, center.Y), dim, 1f);

        // Marcas de rosa de compás en el bisel exterior
        for (int deg = 0; deg < 360; deg += 10)
        {
            GodotVec2 dir = BearingToScreenDir(deg);
            bool major = deg % 30 == 0;
            bool cardinal = deg % 90 == 0;
            float tickIn = cardinal ? 9f : major ? 6f : 3f;
            DrawLine(center + (dir * (rad - tickIn)), center + (dir * rad), major ? _palette.Border : dim, cardinal ? 1.8f : 1.0f);
            if (font != null && major)
            {
                string label = deg switch
                {
                    0 => "N",
                    90 => "E",
                    180 => "S",
                    270 => "O",
                    _ => $"{deg:000}"
                };
                GodotVec2 lp = center + (dir * (rad + 12f));
                DrawString(font, lp - new GodotVec2(cardinal ? 4f : 10f, -4f), label, HorizontalAlignment.Left, -1, cardinal ? 11 : 9, cardinal ? _palette.Primary : _palette.TextMuted);
            }
        }

        // 4. Barrido de sonar suave con estela fosforescente
        if (!_reducedMotion)
        {
            float sweepDeg = (float)((_animTime * 42.0) % 360.0);
            int slices = 10;
            float wedgeSpan = 34f;
            for (int s = 0; s < slices; s++)
            {
                float a0 = sweepDeg - (wedgeSpan * ((s + 1f) / slices));
                float a1 = sweepDeg - (wedgeSpan * (s / (float)slices));
                float fade = (1f - (s / (float)slices));
                Color wc = new(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, fade * fade * (highContrast ? 0.16f : 0.13f));
                DrawBearingSector(center, rad, a0, a1, wc, null);
            }
            GodotVec2 beamEnd = center + (BearingToScreenDir(sweepDeg) * rad);
            DrawLine(center, beamEnd, new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, 0.55f), 1.8f);
        }

        // 5. Indicador de termoclina alrededor del submarino propio
        double depth = snap.Player.DepthMeters;
        double thermoTop = snap.Theater.ThermoclineTopMeters;
        double thermoBot = snap.Theater.ThermoclineBottomMeters;
        bool inLayer = depth >= thermoTop && depth <= thermoBot;
        bool belowLayer = depth > thermoBot;
        bool crossingEdge = Math.Abs(depth - thermoTop) <= 8.0 || Math.Abs(depth - thermoBot) <= 8.0;

        if (inLayer || belowLayer || crossingEdge)
        {
            float pulse = _reducedMotion ? 1f : 0.85f + 0.15f * MathF.Sin((float)_animTime * 3.0f);
            float ringR = (inLayer || crossingEdge) ? 38f * pulse : 34f;
            Color ringCol = inLayer || crossingEdge
                ? new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.62f)
                : new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.34f);
            DrawArc(center, ringR, 0f, Mathf.Tau, 40, ringCol, inLayer || crossingEdge ? 2.0f : 1.2f);
            if (crossingEdge)
            {
                DrawArc(center, ringR + 7f, 0f, Mathf.Tau, 40, new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.25f), 1.0f);
            }
        }

        // 6. Waypoint de misión
        if (snap.Mission?.ReachWaypointMeters is SimVec2 wp)
        {
            GodotVec2 wpPx = WorldToScreen(wp);
            double distKm = snap.Player.Position.DistanceTo(wp) / 1000.0;
            double brg = snap.Player.Position.BearingDegreesTo(wp);
            float wpPulse = _reducedMotion ? 1f : 1f + 0.12f * MathF.Sin((float)_animTime * 2.5f);
            DrawArc(wpPx, 13f * wpPulse, 0f, Mathf.Tau, 24, _palette.Secondary, 1.8f);
            DrawLine(wpPx - new GodotVec2(17f, 0), wpPx + new GodotVec2(17f, 0), new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.65f), 1f);
            DrawLine(wpPx - new GodotVec2(0, 17f), wpPx + new GodotVec2(0, 17f), new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.65f), 1f);
            if (font != null)
            {
                DrawTag(font, wpPx + new GodotVec2(16f, 4f), $"OBJETIVO · {brg:000}° {distKm:0.1}km", _palette.Secondary, 10, 0.72f);
            }
        }

        // 7. Cargas de profundidad activas
        foreach (var dc in snap.DepthCharges.Where(x => x.Alive))
        {
            GodotVec2 dp = WorldToScreen(dc.Position);
            float pulse = _reducedMotion ? 1f : 0.7f + 0.3f * MathF.Sin((float)_animTime * 9.0f);
            DrawCircle(dp, 3.5f, _palette.Danger);
            DrawArc(dp, 9f * pulse, 0f, Mathf.Tau, 14, _palette.Danger, 1.4f);
        }

        // 8. Señuelos acústicos con ondas de expansión
        foreach (var d in snap.Decoys)
        {
            GodotVec2 dp = WorldToScreen(d.Position);
            float phase = _reducedMotion ? 0.5f : (float)((_animTime * 0.8 + d.Id * 0.3) % 1.0);
            DrawCircle(dp, 4.5f, _palette.Warning);
            DrawArc(dp, 7f + (phase * 18f), 0f, Mathf.Tau, 18, new Color(_palette.Warning.R, _palette.Warning.G, _palette.Warning.B, (1f - phase) * 0.75f), 1.4f);
            if (font != null)
            {
                DrawTag(font, dp + new GodotVec2(8f, -5f), $"SEÑUELO {d.LifeRemainingSeconds:0}s", _palette.Warning, 9, 0.65f);
            }
        }

        // 9. Contactos detectados: línea de marcación, rastro histórico, elipse TMA, vector y símbolo
        foreach (var c in snap.Contacts.Where(x => x.Alive && (x.DetectedPassive || x.DetectedVisual)))
        {
            Color col = c.Allegiance switch
            {
                ContactAllegiance.Neutral => _palette.Neutral,
                ContactAllegiance.Peligro => _palette.Warning,
                _ => _palette.Danger
            };
            bool selected = string.Equals(c.Designator, _selectedContactDesignator, StringComparison.OrdinalIgnoreCase);

            // Línea de marcación pasiva
            GodotVec2 dirPx = BearingToScreenDir((float)c.LastBearingDeg);
            DrawDashedLine(center, center + (dirPx * rad), new Color(col.R, col.G, col.B, selected ? 0.62f : 0.22f), selected ? 1.4f : 1.0f, 7f);

            if (!(c.TmaSolutionQuality >= 0.20 || c.DetectedVisual || c.Allegiance == ContactAllegiance.Peligro))
            {
                continue;
            }

            // Rastro histórico tenue del contacto
            if (c.Allegiance != ContactAllegiance.Peligro && _contactTrails.TryGetValue(c.Id, out var trail))
            {
                for (int ti = 0; ti < trail.Count; ti++)
                {
                    GodotVec2 tp = WorldToScreen(trail[ti]);
                    if (tp.DistanceTo(center) > rad + 25f) continue;
                    float alpha = ((ti + 1f) / trail.Count) * 0.42f;
                    DrawCircle(tp, 1.8f, new Color(col.R, col.G, col.B, alpha));
                }
            }

            GodotVec2 cp = WorldToScreen(c.EstimatedPosition);
            if (cp.DistanceTo(center) > rad + 42f)
            {
                continue;
            }

            // Elipse de incertidumbre TMA discontinua + vector de rumbo estimado
            if (c.Allegiance != ContactAllegiance.Peligro && c.TmaSolutionQuality < 0.99)
            {
                double uncFactor = 1.0 - c.TmaSolutionQuality;
                float semiMajor = Math.Clamp((float)(uncFactor * 1450.0 * metersToPx), 10f, 96f);
                float semiMinor = Math.Clamp(semiMajor * 0.36f, 6f, 34f);
                DrawDashedRotatedEllipse(cp, semiMajor, semiMinor, (float)c.LastBearingDeg, new Color(col.R, col.G, col.B, selected ? 0.72f : 0.38f), selected ? 1.4f : 1.0f);
            }

            if (c.Allegiance != ContactAllegiance.Peligro && c.EstimatedSpeedKnots > 0.5)
            {
                GodotVec2 cDir = BearingToScreenDir((float)c.EstimatedHeadingDeg);
                float vecLen = Math.Clamp((float)(c.EstimatedSpeedKnots * 1.9), 12f, 34f);
                DrawLine(cp, cp + (cDir * vecLen), new Color(col.R, col.G, col.B, 0.72f), 1.4f);
                // Punta sutil del vector
                GodotVec2 cPerp = new(-cDir.Y, cDir.X);
                GodotVec2 tip = cp + (cDir * vecLen);
                DrawLine(tip, tip - (cDir * 4.5f) + (cPerp * 2.5f), new Color(col.R, col.G, col.B, 0.72f), 1.2f);
                DrawLine(tip, tip - (cDir * 4.5f) - (cPerp * 2.5f), new Color(col.R, col.G, col.B, 0.72f), 1.2f);
            }

            // Retícula de contacto seleccionado
            if (selected)
            {
                float sPulse = _reducedMotion ? 1f : 1f + 0.08f * MathF.Sin((float)_animTime * 4.0f);
                DrawArc(cp, 15f * sPulse, 0f, Mathf.Tau, 24, _palette.Primary, 2.0f);
                DrawLine(cp + new GodotVec2(-20f, 0), cp + new GodotVec2(-11f, 0), _palette.Primary, 1.5f);
                DrawLine(cp + new GodotVec2(11f, 0), cp + new GodotVec2(20f, 0), _palette.Primary, 1.5f);
                DrawLine(cp + new GodotVec2(0, -20f), cp + new GodotVec2(0, -11f), _palette.Primary, 1.5f);
                DrawLine(cp + new GodotVec2(0, 11f), cp + new GodotVec2(0, 20f), _palette.Primary, 1.5f);
            }

            DrawContactTacticalIcon(cp, c.Kind, col);

            if (font != null)
            {
                string tag = c.Allegiance == ContactAllegiance.Peligro
                    ? $"{c.Designator}"
                    : $"{c.Designator} · {c.TmaSolutionQuality * 100:0}%";
                DrawTag(font, cp + new GodotVec2(11f, 4f), tag, col, 10, 0.70f);
            }
        }

        // 10. Torpedos con estela de burbujas, cable y cono buscador activo
        foreach (var t in snap.Torpedoes.Where(x => x.Alive))
        {
            GodotVec2 tp = WorldToScreen(t.Position);
            Color tc = t.FromPlayer ? _palette.Primary : _palette.Danger;

            // Cable filoguiado
            if (t.FromPlayer && t.WireConnected)
            {
                DrawDashedLine(center, tp, new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.48f), 1.2f, 5f);
            }

            // Cono acústico de búsqueda del cabezal activo
            if (t.HomingActive)
            {
                float coneLen = Math.Clamp(1100f * metersToPx, 28f, 92f);
                Color coneFill = new(tc.R, tc.G, tc.B, highContrast ? 0.16f : 0.11f);
                Color coneEdge = new(tc.R, tc.G, tc.B, 0.38f);
                DrawBearingSector(tp, coneLen, (float)t.HeadingDeg - 22f, (float)t.HeadingDeg + 22f, coneFill, coneEdge);
            }

            // Estela de burbujas animada
            if (_torpedoTrails.TryGetValue(t.Id, out var tTrail))
            {
                for (int ti = 0; ti < tTrail.Count; ti++)
                {
                    GodotVec2 bp = WorldToScreen(tTrail[ti]);
                    float u = (ti + 1f) / tTrail.Count;
                    float jitter = _reducedMotion ? 0f : MathF.Sin((float)(_animTime * 9.0 + ti * 1.4)) * 1.2f;
                    GodotVec2 perp = BearingToScreenDir((float)t.HeadingDeg + 90f);
                    DrawCircle(bp + (perp * jitter), 1.2f + ((1f - u) * 1.6f), new Color(tc.R, tc.G, tc.B, u * 0.42f));
                }
            }

            GodotVec2 tDir = BearingToScreenDir((float)t.HeadingDeg);
            GodotVec2 tip = tp + (tDir * 11f);
            DrawLine(tp - (tDir * 3f), tip, tc, 3.2f);
            DrawCircle(tip, 2.0f, _palette.Text);
            if (font != null)
            {
                DrawTag(font, tp + new GodotVec2(7f, -6f), t.FromPlayer ? $"T#{t.Id}" : "TORP!", tc, 9, 0.72f);
            }
        }

        // 11. Submarino propio esculpido con vector de rumbo
        GodotVec2 pDir = BearingToScreenDir((float)snap.Player.HeadingDeg);
        DrawLine(center, center + (pDir * 34f), new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, 0.72f), 1.6f);
        SubmarineVisuals.DrawOwnSubmarineHull(this, center, snap.Player.HeadingDeg, snap.SubSpec.Id, _palette);

        // 12. Cabecera compacta de estado táctico y capa termoclina
        if (font != null)
        {
            string layerLabel = crossingEdge
                ? $"CRUZANDO TERMOCLINA ({depth:0} m)"
                : inLayer
                    ? $"EN CAPA TÉRMICA (-{snap.Theater.ThermoclineAttenuationDb:0} dB)"
                    : belowLayer
                        ? $"BAJO TERMOCLINA ({thermoBot:0} m)"
                        : $"SOBRE TERMOCLINA (<{thermoTop:0} m)";
            Color layerCol = (inLayer || belowLayer || crossingEdge) ? _palette.Secondary : _palette.TextMuted;
            DrawTag(font, new GodotVec2(12f, 20f), $"CIC · {snap.Theater.Name.ToUpperInvariant()} · ZOOM {_zoomMetersRadius / 1000.0:0.1} km", _palette.Primary, 11, 0.78f);
            DrawTag(font, new GodotVec2(12f, 38f), layerLabel, layerCol, 10, 0.76f);
            DrawTag(font, new GodotVec2(12f, Size.Y - 12f), "Rueda: zoom · Clic izq.: seleccionar · Clic der.+arrastrar: regla RBL", _palette.TextMuted, 10, 0.65f);
        }

        // 13. Regla táctica RBL (clic derecho)
        if (_isRblDragging)
        {
            DrawLine(_rblStart, _rblEnd, _palette.Warning, 1.8f);
            DrawCircle(_rblStart, 3.5f, _palette.Warning);
            DrawCircle(_rblEnd, 3.5f, _palette.Warning);
            if (font != null)
            {
                GodotVec2 diff = _rblEnd - _rblStart;
                double distMeters = diff.Length() * (_zoomMetersRadius / rad);
                double brg = SimVec2.NormalizeDegrees(Math.Atan2(diff.X, -diff.Y) * (180.0 / Math.PI));
                DrawTag(font, _rblEnd + new GodotVec2(10f, -6f), $"{brg:000}° · {distMeters / 1000.0:0.2} km", _palette.Warning, 11, 0.85f);
            }
        }
    }

    private void DrawContactTacticalIcon(GodotVec2 cp, ContactKind kind, Color col)
    {
        switch (kind)
        {
            case ContactKind.Mina:
                DrawCircle(cp, 4.5f, col);
                DrawLine(cp + new GodotVec2(-7f, 0), cp + new GodotVec2(7f, 0), col, 1.3f);
                DrawLine(cp + new GodotVec2(0, -7f), cp + new GodotVec2(0, 7f), col, 1.3f);
                break;

            case ContactKind.Tempano:
                DrawColoredPolygon(new[]
                {
                    cp + new GodotVec2(0, -7.5f),
                    cp + new GodotVec2(6.5f, -1f),
                    cp + new GodotVec2(4f, 6.5f),
                    cp + new GodotVec2(-5f, 6f),
                    cp + new GodotVec2(-7f, -2f)
                }, new Color(col.R, col.G, col.B, 0.25f));
                DrawPolyline(new[]
                {
                    cp + new GodotVec2(0, -7.5f),
                    cp + new GodotVec2(6.5f, -1f),
                    cp + new GodotVec2(4f, 6.5f),
                    cp + new GodotVec2(-5f, 6f),
                    cp + new GodotVec2(-7f, -2f),
                    cp + new GodotVec2(0, -7.5f)
                }, col, 1.6f);
                break;

            case ContactKind.SubmarinoEnemigo:
                // Semicírculo inferior táctico submarino
                DrawArc(cp, 7.5f, 0f, Mathf.Pi, 16, col, 2.2f);
                DrawLine(cp + new GodotVec2(-7.5f, 0), cp + new GodotVec2(7.5f, 0), col, 1.8f);
                DrawCircle(cp + new GodotVec2(0, 2.5f), 2.2f, col);
                break;

            case ContactKind.HelicopterAsw:
                // Contacto aéreo ASW con aspas de rotor en X
                DrawLine(cp + new GodotVec2(-8f, -8f), cp + new GodotVec2(8f, 8f), col, 2.0f);
                DrawLine(cp + new GodotVec2(-8f, 8f), cp + new GodotVec2(8f, -8f), col, 2.0f);
                DrawArc(cp, 4.5f, 0f, Mathf.Tau, 12, col, 1.6f);
                break;

            case ContactKind.DestructorAsw:
            case ContactKind.FragataAsw:
                DrawColoredPolygon(new[]
                {
                    cp + new GodotVec2(0, -8f),
                    cp + new GodotVec2(7.5f, 0),
                    cp + new GodotVec2(0, 8f),
                    cp + new GodotVec2(-7.5f, 0)
                }, new Color(col.R, col.G, col.B, 0.35f));
                DrawPolyline(new[]
                {
                    cp + new GodotVec2(0, -8f),
                    cp + new GodotVec2(7.5f, 0),
                    cp + new GodotVec2(0, 8f),
                    cp + new GodotVec2(-7.5f, 0),
                    cp + new GodotVec2(0, -8f)
                }, col, 2.0f);
                break;

            default:
                // Mercante / Petrolero / Neutral
                DrawRect(new Rect2(cp - new GodotVec2(6.5f, 6.5f), new GodotVec2(13f, 13f)), new Color(col.R, col.G, col.B, 0.25f), filled: true);
                DrawRect(new Rect2(cp - new GodotVec2(6.5f, 6.5f), new GodotVec2(13f, 13f)), col, filled: false, width: 1.8f);
                break;
        }
    }

    private void DrawWaterfall(SubmarineSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        float padL = 52f, padR = 20f, padT = 46f, padB = 46f;
        float w = Math.Max(140f, Size.X - padL - padR);
        float h = Math.Max(120f, Size.Y - padT - padB);
        var area = new Rect2(padL, padT, w, h);

        // Marco de instrumento sonar
        DrawRect(area.Grow(2f), _palette.SurfaceAlt, filled: true);
        ImageTexture wfTex = _visuals.GetWaterfallTexture(snap, _palette, _reducedMotion);
        DrawTextureRect(wfTex, area, tile: false);
        DrawRect(area, _palette.Border, filled: false, width: 1.8f);

        // Línea sutil de rumbo propio (superpuesta nítida)
        float ownX = padL + (w * ((float)snap.Player.HeadingDeg / 360f));
        DrawLine(new GodotVec2(ownX, padT), new GodotVec2(ownX, area.End.Y), new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.65f), 1.4f);

        if (font != null)
        {
            DrawString(font, new GodotVec2(padL, 20f), "ESPECTROGRAMA PASIVO LOFAR / DEMON  (000° – 360° · últimos 120 s)", HorizontalAlignment.Left, -1, 12, _palette.Primary);
            DrawString(font, new GodotVec2(padL, 36f), $"Ruido ambiente: {snap.Theater.AmbientNoiseDb:0} dB  ·  Ruido propio: {snap.Player.OwnNoiseDb:0} dB  ·  Rumbo propio: {snap.Player.HeadingDeg:000}°", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);

            // Eje horizontal de marcación con cardinales
            for (int deg = 0; deg <= 360; deg += 45)
            {
                float x = padL + (w * (deg / 360f));
                DrawLine(new GodotVec2(x, area.End.Y), new GodotVec2(x, area.End.Y + 5f), _palette.Border, 1.3f);
                string txt = deg switch
                {
                    0 or 360 => $"{deg:000}° N",
                    90 => "090° E",
                    180 => "180° S",
                    270 => "270° O",
                    _ => $"{deg:000}°"
                };
                float tx = Math.Clamp(x - 18f, padL - 6f, area.End.X - 38f);
                DrawString(font, new GodotVec2(tx, area.End.Y + 17f), txt, HorizontalAlignment.Left, -1, 10, deg % 90 == 0 ? _palette.Primary : _palette.TextMuted);
            }

            // Eje vertical de tiempo (0s arriba -> -120s abajo)
            for (int s = 0; s <= 120; s += 30)
            {
                float y = padT + (h * (s / (float)WaterfallWindowSec));
                DrawLine(new GodotVec2(padL - 5f, y), new GodotVec2(padL, y), _palette.Border, 1.2f);
                DrawString(font, new GodotVec2(6f, y + 4f), s == 0 ? "0 s" : $"-{s} s", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
            }

            // Etiquetas LOFAR/DEMON escalonadas sobre contactos detectados
            var detected = snap.Contacts
                .Where(x => x.Alive && (x.DetectedPassive || x.DetectedVisual) && x.Allegiance != ContactAllegiance.Peligro)
                .OrderBy(x => x.LastBearingDeg)
                .ToArray();

            int row = 0;
            foreach (var c in detected)
            {
                var sig = SubmarineSession.GetAcousticSignature(c);
                float x = padL + (w * ((float)c.LastBearingDeg / 360f));
                Color col = c.Allegiance == ContactAllegiance.Neutral ? _palette.Neutral : _palette.Warning;
                DrawLine(new GodotVec2(x, padT), new GodotVec2(x, padT + 14f), col, 2.2f);
                string label = $"{c.Designator} · {sig.BladeCount}P/{sig.EstimatedRpm:0}RPM ({sig.ClassHint})";
                float tx = Math.Clamp(x - 52f, padL + 4f, area.End.X - 188f);
                float ty = padT + 26f + ((row++ % 3) * 18f);
                DrawTag(font, new GodotVec2(tx, ty), label, col, 10, 0.80f);
            }

            // Pie resumen LOFAR/DEMON
            if (detected.Length > 0)
            {
                var summaryParts = detected.Take(4).Select(c =>
                {
                    var sig = SubmarineSession.GetAcousticSignature(c);
                    return $"{c.Designator}: {sig.BladeCount}P·{sig.EstimatedRpm:0}RPM ({sig.ClassHint})";
                });
                DrawString(font, new GodotVec2(padL, area.End.Y + 36f), "DEMON · " + string.Join("   |   ", summaryParts), HorizontalAlignment.Left, -1, 10, _palette.Secondary);
            }
            else
            {
                DrawString(font, new GodotVec2(padL, area.End.Y + 36f), "LOFAR/DEMON · Escuchando espectro pasivo... sin contactos acústicos clasificados.", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
            }
        }
    }

    private void DrawPeriscope(SubmarineSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 c = MapCenter;
        float r = Math.Max(60f, Math.Min(Size.X, Size.Y) * 0.44f);
        bool highContrast = _palette.Id == SubPaletteId.AltoContraste;

        // Fondo exterior del ocular
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Bg.Darkened(0.45f), filled: true);

        if (snap.Player.DepthMeters > SubmarineSession.PeriscopeMaxDepthMeters + 2.0)
        {
            DrawCircle(c, r, _palette.Surface);
            DrawArc(c, r * 0.84f, 0f, Mathf.Tau, 48, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f), 1.5f);
            DrawArc(c, r, 0f, Mathf.Tau, 64, _palette.Border, 4f);
            if (font != null)
            {
                DrawString(font, new GodotVec2(0, c.Y - 10f), $"SUMERGIDO ({snap.Player.DepthMeters:0} m)", HorizontalAlignment.Center, Size.X, 18, _palette.Warning);
                DrawString(font, new GodotVec2(0, c.Y + 18f), "Sube a ≤ 18 m (comando: PERI) para usar el periscopio óptico.", HorizontalAlignment.Center, Size.X, 13, _palette.TextMuted);
            }
            return;
        }

        // 1. Gradiente atmosférico cielo -> horizonte -> océano recortado en círculo óptico
        int texSize = Math.Clamp((int)(r * 1.4f), 256, 512);
        ImageTexture backdrop = _visuals.GetPeriscopeBackdropTexture(_palette, texSize, texSize);
        DrawTexturedCircle(c, r, backdrop, segments: 72);

        // 2. Bandas multicapa de olas animadas con destellos en perspectiva
        DrawPeriscopeWaveBands(c, r, snap.Theater.SeaState, snap.Player.PeriscopeBearingDeg, highContrast);

        // 3. Siluetas de buques visibles dentro del arco ±45° (ordenadas de lejos a cerca)
        var visible = new List<(ContactState contact, double dist, double rel, double aob, string aobText)>();
        ContactState? reticleContact = null;
        double reticleBestAbsRel = double.MaxValue;
        double reticleDist = 0.0;
        string reticleAob = "";

        foreach (var contact in snap.Contacts.Where(x => x.Alive && x.DepthMeters < 15.0))
        {
            double dist = snap.Player.Position.DistanceTo(contact.Position);
            if (dist > 7500.0) continue;
            double brg = snap.Player.Position.BearingDegreesTo(contact.Position);
            double rel = SimVec2.AngleDeltaDegrees(snap.Player.PeriscopeBearingDeg, brg);
            if (Math.Abs(rel) > 45.0) continue;

            double brgFromTarget = contact.Position.BearingDegreesTo(snap.Player.Position);
            double aob = SimVec2.AngleDeltaDegrees(contact.HeadingDeg, brgFromTarget);
            string aobText = Math.Abs(aob) < 6.0 ? "PROA"
                : Math.Abs(aob) > 174.0 ? "POPA"
                : aob > 0.0 ? $"EST {Math.Abs(aob):0}°" : $"BAB {Math.Abs(aob):0}°";

            visible.Add((contact, dist, rel, aob, aobText));

            if (Math.Abs(rel) < reticleBestAbsRel)
            {
                reticleBestAbsRel = Math.Abs(rel);
                reticleContact = contact;
                reticleDist = dist;
                reticleAob = aobText;
            }
        }

        visible.Sort((a, b) => b.dist.CompareTo(a.dist));

        foreach (var item in visible)
        {
            float sx = c.X + ((float)(item.rel / 45.0) * r * 0.85f);
            // Leve desplazamiento vertical por perspectiva (más lejos = clavado en el horizonte; más cerca = ligeramente abajo)
            float nearDrop = (float)Math.Clamp((1.0 - (item.dist / 7500.0)) * r * 0.04f, 0.0, r * 0.045f);
            GodotVec2 wl = new(sx, c.Y + nearDrop);

            SubmarineVisuals.DrawPeriscopeSilhouette(this, item.contact, wl, item.dist, item.aob, _palette, _animTime, _reducedMotion);

            if (font != null)
            {
                Color col = item.contact.Allegiance switch
                {
                    ContactAllegiance.Neutral => _palette.Neutral,
                    ContactAllegiance.Peligro => _palette.Warning,
                    _ => _palette.Danger
                };
                string label = $"{item.contact.Designator} · {item.dist / 1000.0:0.1}km · {item.aobText}";
                DrawTag(font, new GodotVec2(sx - 48f, wl.Y + 24f), label, col, 10, 0.68f);
            }
        }

        // 4. Retícula de cristal grabada y ticks estadimétricos
        Color ret = new(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, highContrast ? 0.90f : 0.72f);
        Color retDim = new(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, highContrast ? 0.55f : 0.36f);

        DrawLine(new GodotVec2(c.X - r, c.Y), new GodotVec2(c.X - 10f, c.Y), ret, 1.2f);
        DrawLine(new GodotVec2(c.X + 10f, c.Y), new GodotVec2(c.X + r, c.Y), ret, 1.2f);
        DrawLine(new GodotVec2(c.X, c.Y - r * 0.66f), new GodotVec2(c.X, c.Y - 10f), ret, 1.2f);
        DrawLine(new GodotVec2(c.X, c.Y + 10f), new GodotVec2(c.X, c.Y + r * 0.66f), ret, 1.2f);

        // Micro-cuadro central de precisión
        DrawRect(new Rect2(c - new GodotVec2(5f, 5f), new GodotVec2(10f, 10f)), ret, filled: false, width: 1.0f);

        // Marcas milimétricas horizontales (deflexión / AOB)
        for (int tick = -5; tick <= 5; tick++)
        {
            if (tick == 0) continue;
            float tx = c.X + (tick * (r * 0.15f));
            float th = (tick % 2 == 0) ? 10f : 6f;
            DrawLine(new GodotVec2(tx, c.Y - th), new GodotVec2(tx, c.Y + th), ret, 1.2f);
            if (font != null && tick % 2 == 0)
            {
                DrawString(font, new GodotVec2(tx - 10f, c.Y - 14f), $"{Math.Abs(tick * 8)}", HorizontalAlignment.Left, -1, 8, retDim);
            }
        }

        // Marcas estadimétricas verticales (altura mástil)
        for (int vtick = -4; vtick <= 4; vtick++)
        {
            if (vtick == 0) continue;
            float ty = c.Y + (vtick * (r * 0.11f));
            float tw = (vtick % 2 == 0) ? 10f : 5f;
            DrawLine(new GodotVec2(c.X - tw, ty), new GodotVec2(c.X + tw, ty), retDim, 1.1f);
        }

        // 5. Viñeta circular óptica y borde del objetivo
        DrawOpticalLensVignette(c, r, highContrast);

        // 6. Cinta de compás de marcación en la parte superior
        DrawPeriscopeCompassTape(font, c, r, snap.Player.PeriscopeBearingDeg, ret, retDim);

        // 7. Telemetría estadimétrica superior e inferior
        if (font != null)
        {
            DrawTagCentered(font, c.X, c.Y - r + 19f, Math.Min(Size.X - 40f, 380f), $"PERISCOPIO · BRG {snap.Player.PeriscopeBearingDeg:000}° · HDG {snap.Player.HeadingDeg:000}° · PROF {snap.Player.DepthMeters:0} m", _palette.Primary, 11, 0.72f);
            string stadia = reticleContact != null
                ? $"ESTADÍMETRO · {reticleContact.Designator}  DIST {reticleDist:0} m ({reticleDist / 1000.0:0.2} km)  ·  AOB {reticleAob}"
                : "ESTADÍMETRO · Sin blanco en arco (←/→ o VER <deg|+d|-d> para girar)";
            float stadiaW = Math.Min(Size.X - 40f, 440f);
            DrawTagCentered(font, c.X, c.Y + r - 20f, stadiaW, stadia, _palette.Secondary, 11, 0.78f);
        }
    }

    private void DrawPeriscopeWaveBands(GodotVec2 c, float r, int seaState, double periBearingDeg, bool highContrast)
    {
        int bands = 7;
        float driftPhase = _reducedMotion ? 0f : (float)_animTime;
        float bearingShift = (float)(periBearingDeg * 0.08);
        float seaAmp = Math.Clamp(0.6f + (seaState * 0.35f), 0.7f, 2.2f);

        for (int i = 0; i < bands; i++)
        {
            // Espaciado en perspectiva (más junto cerca del horizonte)
            float t = (i + 0.6f) / bands;
            float yOff = t * t * r * 0.94f;
            float y = c.Y + yOff;
            float halfChord = MathF.Sqrt(Math.Max(0f, (r * r) - (yOff * yOff)));
            if (halfChord < 12f) continue;

            float waveAlpha = highContrast ? 0.14f + (t * 0.16f) : 0.08f + (t * 0.14f);
            Color crestCol = new(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, waveAlpha);
            Color glintCol = new(_palette.Text.R, _palette.Text.G, _palette.Text.B, waveAlpha * 0.9f);

            int segs = 16;
            GodotVec2[] pts = new GodotVec2[segs + 1];
            for (int s = 0; s <= segs; s++)
            {
                float u = ((float)s / segs) * 2f - 1f;
                float px = c.X + (u * halfChord);
                float ripple = MathF.Sin((u * 7.5f) + (i * 1.9f) + (driftPhase * (0.9f + i * 0.18f)) + bearingShift) * seaAmp * (0.5f + t * 1.1f);
                pts[s] = new GodotVec2(px, y + ripple);
            }
            DrawPolyline(pts, crestCol, 1.0f + (t * 0.9f));

            // Pequeños destellos superficiales espaciados sobre las crestas
            for (int g = 0; g < 3; g++)
            {
                float gxSeed = MathF.Sin((i * 11.3f) + (g * 7.1f) + (driftPhase * 0.6f) + bearingShift);
                float gx = c.X + (gxSeed * halfChord * 0.78f);
                float glen = (6f + (t * 14f));
                DrawLine(new GodotVec2(gx - glen * 0.5f, y), new GodotVec2(gx + glen * 0.5f, y), glintCol, 1.0f);
            }
        }
    }

    private void DrawOpticalLensVignette(GodotVec2 c, float r, bool highContrast)
    {
        float outerAlpha = highContrast ? 0.55f : 0.70f;
        // Tres anillos suaves de oscurecimiento óptico interior
        DrawArc(c, r * 0.96f, 0f, Mathf.Tau, 72, new Color(0f, 0f, 0f, outerAlpha * 0.42f), r * 0.08f);
        DrawArc(c, r * 0.90f, 0f, Mathf.Tau, 72, new Color(0f, 0f, 0f, outerAlpha * 0.18f), r * 0.06f);
        // Reflejo especular fino en el borde del lente
        DrawArc(c, r - 3f, -Mathf.Pi * 0.85f, -Mathf.Pi * 0.35f, 24, new Color(_palette.Text.R, _palette.Text.G, _palette.Text.B, 0.16f), 2.0f);
        // Bisel del ocular
        DrawArc(c, r, 0f, Mathf.Tau, 72, _palette.Border, 4.0f);
        DrawArc(c, r + 4f, 0f, Mathf.Tau, 72, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f), 2.0f);
    }

    private void DrawPeriscopeCompassTape(Font? font, GodotVec2 c, float r, double periBearingDeg, Color ret, Color retDim)
    {
        float tapeY = c.Y - r + 42f;
        float halfW = Math.Min(r * 0.62f, 200f);

        DrawRect(new Rect2(c.X - halfW, tapeY - 12f, halfW * 2f, 24f), new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.68f), filled: true);
        DrawLine(new GodotVec2(c.X - halfW, tapeY + 12f), new GodotVec2(c.X + halfW, tapeY + 12f), retDim, 1.0f);

        int baseDeg = (int)Math.Round(periBearingDeg);
        for (int rel = -45; rel <= 45; rel += 5)
        {
            int deg = (int)SimVec2.NormalizeDegrees(baseDeg + rel);
            double offset = SimVec2.AngleDeltaDegrees(periBearingDeg, deg);
            if (Math.Abs(offset) > 45.0) continue;
            float tx = c.X + ((float)(offset / 45.0) * halfW);

            bool major = deg % 15 == 0;
            bool cardinal = deg % 45 == 0;
            float tickH = cardinal ? 9f : major ? 6f : 3f;
            DrawLine(new GodotVec2(tx, tapeY + 12f - tickH), new GodotVec2(tx, tapeY + 12f), major ? ret : retDim, cardinal ? 1.5f : 1.0f);

            if (font != null && (deg % 30 == 0 || cardinal))
            {
                string lbl = deg switch
                {
                    0 => "N",
                    45 => "NE",
                    90 => "E",
                    135 => "SE",
                    180 => "S",
                    225 => "SO",
                    270 => "O",
                    315 => "NO",
                    _ => $"{deg:000}"
                };
                DrawString(font, new GodotVec2(tx - 10f, tapeY), lbl, HorizontalAlignment.Left, -1, cardinal ? 10 : 9, cardinal ? _palette.Secondary : _palette.Primary);
            }
        }

        // Índice central triangular del periscopio
        DrawColoredPolygon(new[]
        {
            new GodotVec2(c.X, tapeY + 13f),
            new GodotVec2(c.X - 4f, tapeY + 19f),
            new GodotVec2(c.X + 4f, tapeY + 19f)
        }, _palette.Secondary);
    }

    private void DrawTexturedCircle(GodotVec2 center, float radius, Texture2D texture, int segments)
    {
        GodotVec2[] pts = new GodotVec2[segments];
        GodotVec2[] uvs = new GodotVec2[segments];
        Color[] cols = new Color[segments];
        for (int i = 0; i < segments; i++)
        {
            float ang = (i / (float)segments) * Mathf.Tau;
            float ca = MathF.Cos(ang);
            float sa = MathF.Sin(ang);
            pts[i] = new GodotVec2(center.X + (ca * radius), center.Y + (sa * radius));
            uvs[i] = new GodotVec2(0.5f + (ca * 0.5f), 0.5f + (sa * 0.5f));
            cols[i] = Colors.White;
        }
        DrawPolygon(pts, cols, uvs, texture);
    }

    private void DrawBearingSector(GodotVec2 center, float radius, float startBearingDeg, float endBearingDeg, Color fillCol, Color? edgeCol)
    {
        int steps = Math.Max(4, (int)Math.Ceiling(Math.Abs(endBearingDeg - startBearingDeg) / 4f));
        GodotVec2[] pts = new GodotVec2[steps + 2];
        pts[0] = center;
        for (int i = 0; i <= steps; i++)
        {
            float deg = Mathf.Lerp(startBearingDeg, endBearingDeg, i / (float)steps);
            pts[i + 1] = center + (BearingToScreenDir(deg) * radius);
        }
        DrawColoredPolygon(pts, fillCol);
        if (edgeCol.HasValue)
        {
            DrawLine(center, pts[1], edgeCol.Value, 1.0f);
            DrawLine(center, pts[^1], edgeCol.Value, 1.0f);
        }
    }

    private void DrawDashedRotatedEllipse(GodotVec2 center, float semiMajor, float semiMinor, float bearingDeg, Color color, float width)
    {
        int segments = 24;
        float rad = (float)((bearingDeg - 90.0) * (Math.PI / 180.0));
        float cr = MathF.Cos(rad);
        float sr = MathF.Sin(rad);
        for (int i = 0; i < segments; i += 2)
        {
            float a0 = (i / (float)segments) * Mathf.Tau;
            float a1 = ((i + 1) / (float)segments) * Mathf.Tau;
            GodotVec2 p0 = RotateEllipsePoint(center, semiMajor, semiMinor, a0, cr, sr);
            GodotVec2 p1 = RotateEllipsePoint(center, semiMajor, semiMinor, a1, cr, sr);
            DrawLine(p0, p1, color, width);
        }
    }

    private static GodotVec2 RotateEllipsePoint(GodotVec2 center, float a, float b, float theta, float cosRot, float sinRot)
    {
        float lx = MathF.Cos(theta) * a;
        float ly = MathF.Sin(theta) * b;
        return new GodotVec2(
            center.X + (lx * cosRot) - (ly * sinRot),
            center.Y + (lx * sinRot) + (ly * cosRot));
    }

    private void DrawTag(Font font, GodotVec2 baselineLeft, string text, Color fg, int fontSize, float bgAlpha)
    {
        GodotVec2 sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        DrawRect(new Rect2(baselineLeft.X - 3f, baselineLeft.Y - sz.Y + 1f, sz.X + 6f, sz.Y + 3f), new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, bgAlpha), filled: true);
        DrawString(font, baselineLeft, text, HorizontalAlignment.Left, -1, fontSize, fg);
    }

    private void DrawTagCentered(Font font, float centerX, float baselineY, float boxWidth, string text, Color fg, int fontSize, float bgAlpha)
    {
        GodotVec2 sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float w = Math.Min(boxWidth, sz.X + 12f);
        DrawRect(new Rect2(centerX - (w * 0.5f), baselineY - sz.Y + 1f, w, sz.Y + 4f), new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, bgAlpha), filled: true);
        DrawString(font, new GodotVec2(centerX - (boxWidth * 0.5f), baselineY), text, HorizontalAlignment.Center, boxWidth, fontSize, fg);
    }

    private static GodotVec2 BearingToScreenDir(float bearingDeg)
    {
        float rad = bearingDeg * (MathF.PI / 180f);
        return new GodotVec2(MathF.Sin(rad), -MathF.Cos(rad));
    }
}
