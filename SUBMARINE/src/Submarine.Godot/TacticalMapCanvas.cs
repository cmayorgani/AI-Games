using System;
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
    private SubPalette _palette = GameTheme.SonarP31;
    private SubmarineSnapshot? _snapshot;
    private string? _selectedContactDesignator;
    private StationView _view = StationView.CicMap;
    private double _zoomMetersRadius = 5500.0;
    private bool _reducedMotion;
    private double _animTime;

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
        _snapshot = snapshot;
        _animTime += dt;
        QueueRedraw();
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
            var p = WorldToScreen(c.TmaSolutionQuality >= 0.35 ? c.EstimatedPosition : (_snapshot.Player.Position + SimVec2.FromBearingDegrees(c.LastBearingDeg) * 1800.0));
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
    private float MapRadiusPx => Math.Max(40f, (Math.Min(Size.X, Size.Y) * 0.5f) - 18f);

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
        Color dim = new(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f);

        // Anillos de alcance sonar
        for (int i = 1; i <= 4; i++)
        {
            float r = rad * (i / 4f);
            DrawArc(center, r, 0f, Mathf.Tau, 64, i == 4 ? _palette.Border : dim, i == 4 ? 2f : 1f);
            if (font != null)
            {
                double km = (_zoomMetersRadius * (i / 4.0)) / 1000.0;
                DrawString(font, new GodotVec2(center.X + 4f, center.Y - r + 13f), $"{km:0.0} km", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
            }
        }

        // Ejes N/E/S/O
        DrawLine(new GodotVec2(center.X, center.Y - rad), new GodotVec2(center.X, center.Y + rad), dim, 1f);
        DrawLine(new GodotVec2(center.X - rad, center.Y), new GodotVec2(center.X + rad, center.Y), dim, 1f);
        if (font != null)
        {
            DrawString(font, new GodotVec2(center.X - 6f, center.Y - rad - 4f), "N", HorizontalAlignment.Left, -1, 11, _palette.Primary);
        }

        // Barrido sonar sutil
        if (!_reducedMotion)
        {
            double ang = ((_animTime * 0.65) % Math.Tau) - (Math.PI * 0.5);
            GodotVec2 end = center + new GodotVec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rad;
            DrawLine(center, end, new Color(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, 0.24f), 2f);
        }

        // Waypoint de misión si existe
        if (snap.Mission?.ReachWaypointMeters is SimVec2 wp)
        {
            GodotVec2 wpPx = WorldToScreen(wp);
            DrawArc(wpPx, 12f, 0f, Mathf.Tau, 20, _palette.Secondary, 2f);
            if (font != null)
            {
                DrawString(font, wpPx + new GodotVec2(14f, 4f), "OBJETIVO", HorizontalAlignment.Left, -1, 11, _palette.Secondary);
            }
        }

        // Señuelos acústicos
        foreach (var d in snap.Decoys)
        {
            GodotVec2 dp = WorldToScreen(d.Position);
            DrawCircle(dp, 5f, _palette.Warning);
            DrawArc(dp, 10f, 0f, Mathf.Tau, 12, _palette.Warning, 1.2f);
        }

        // Contactos detectados (línea de marcación + símbolo TMA)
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
            GodotVec2 dirPx = new((float)SimVec2.FromBearingDegrees(c.LastBearingDeg).X, (float)SimVec2.FromBearingDegrees(c.LastBearingDeg).Y);
            DrawDashedLine(center, center + (dirPx * rad), new Color(col.R, col.G, col.B, selected ? 0.55f : 0.22f), 1.1f, 7f);

            if (c.TmaSolutionQuality >= 0.20 || c.DetectedVisual || c.Allegiance == ContactAllegiance.Peligro)
            {
                GodotVec2 cp = WorldToScreen(c.EstimatedPosition);
                if (cp.DistanceTo(center) <= rad + 40f)
                {
                    if (selected)
                    {
                        DrawArc(cp, 14f, 0f, Mathf.Tau, 20, _palette.Primary, 2f);
                    }
                    if (c.Kind == ContactKind.Mina)
                    {
                        DrawCircle(cp, 5f, _palette.Warning);
                    }
                    else if (c.Kind == ContactKind.Tempano)
                    {
                        DrawRect(new Rect2(cp - new GodotVec2(7, 7), new GodotVec2(14, 14)), _palette.Neutral, filled: false, width: 2f);
                    }
                    else if (c.Kind == ContactKind.SubmarinoEnemigo)
                    {
                        DrawRect(new Rect2(cp - new GodotVec2(7, 4), new GodotVec2(14, 8)), col, filled: true);
                    }
                    else
                    {
                        // Rombo de superficie
                        GodotVec2[] diamond =
                        {
                            cp + new GodotVec2(0, -7),
                            cp + new GodotVec2(7, 0),
                            cp + new GodotVec2(0, 7),
                            cp + new GodotVec2(-7, 0)
                        };
                        DrawColoredPolygon(diamond, col);
                    }

                    if (font != null)
                    {
                        string tag = $"{c.Designator} ({c.TmaSolutionQuality * 100:0}%)";
                        DrawString(font, cp + new GodotVec2(10f, 4f), tag, HorizontalAlignment.Left, -1, 10, col);
                    }
                }
            }
        }

        // Torpedos y cables filoguiados
        foreach (var t in snap.Torpedoes.Where(x => x.Alive))
        {
            GodotVec2 tp = WorldToScreen(t.Position);
            Color tc = t.FromPlayer ? _palette.Primary : _palette.Danger;
            if (t.FromPlayer && t.WireConnected)
            {
                DrawLine(center, tp, new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.45f), 1.2f);
            }
            SimVec2 dir = SimVec2.FromBearingDegrees(t.HeadingDeg);
            GodotVec2 tip = tp + new GodotVec2((float)dir.X * 10f, (float)dir.Y * 10f);
            DrawLine(tp, tip, tc, 3f);
            if (font != null && t.FromPlayer)
            {
                DrawString(font, tp + new GodotVec2(6f, -5f), $"T#{t.Id}", HorizontalAlignment.Left, -1, 9, tc);
            }
        }

        // Submarino propio centrado con vector de rumbo
        SimVec2 pDir = SimVec2.FromBearingDegrees(snap.Player.HeadingDeg);
        GodotVec2 pVec = new((float)pDir.X, (float)pDir.Y);
        DrawLine(center, center + (pVec * 28f), _palette.Primary, 2.2f);
        DrawCircle(center, 6f, _palette.Primary);

        // Regla táctica RBL (clic derecho)
        if (_isRblDragging)
        {
            DrawLine(_rblStart, _rblEnd, _palette.Warning, 1.5f);
            if (font != null)
            {
                GodotVec2 diff = _rblEnd - _rblStart;
                double distMeters = diff.Length() * (_zoomMetersRadius / MapRadiusPx);
                double brg = SimVec2.NormalizeDegrees(Math.Atan2(diff.X, -diff.Y) * (180.0 / Math.PI));
                DrawString(font, _rblEnd + new GodotVec2(8f, -6f), $"{brg:000}° · {distMeters / 1000.0:0.2} km", HorizontalAlignment.Left, -1, 11, _palette.Warning);
            }
        }
    }

    private void DrawWaterfall(SubmarineSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        float padL = 42f, padR = 16f, padT = 36f, padB = 22f;
        float w = Math.Max(100f, Size.X - padL - padR);
        float h = Math.Max(100f, Size.Y - padT - padB);
        var area = new Rect2(padL, padT, w, h);

        DrawRect(area, _palette.Surface, filled: true);
        DrawRect(area, _palette.Border, filled: false, width: 1.5f);

        if (font != null)
        {
            DrawString(font, new GodotVec2(padL, 22f), "CASCADA DE SONAR PASIVO (0° – 360° · últimos 120 s)", HorizontalAlignment.Left, -1, 13, _palette.Primary);
            for (int deg = 0; deg <= 360; deg += 45)
            {
                float x = padL + (w * (deg / 360f));
                DrawLine(new GodotVec2(x, padT), new GodotVec2(x, area.End.Y), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f), 1f);
                DrawString(font, new GodotVec2(x - 12f, area.End.Y + 15f), $"{deg:000}°", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
            }
        }

        // Línea de rumbo propio
        float ownX = padL + (w * ((float)snap.Player.HeadingDeg / 360f));
        DrawLine(new GodotVec2(ownX, padT), new GodotVec2(ownX, area.End.Y), new Color(_palette.Secondary.R, _palette.Secondary.G, _palette.Secondary.B, 0.55f), 1.5f);

        // Trazas acústicas
        foreach (var tr in snap.WaterfallTraces)
        {
            double age = snap.ElapsedSeconds - tr.TimeSeconds;
            if (age < 0.0 || age > 120.0) continue;
            float x = padL + (w * ((float)tr.BearingDeg / 360f));
            float y = padT + (h * (float)(age / 120.0));
            Color col = tr.IsTorpedoOrPing ? _palette.Danger : _palette.Primary;
            float alpha = (float)Math.Clamp(tr.Strength * (1.0 - (age / 140.0)), 0.15, 1.0);
            DrawCircle(new GodotVec2(x, y), tr.IsTorpedoOrPing ? 4.2f : 2.8f, new Color(col.R, col.G, col.B, alpha));
        }

        // Clasificador LOFAR / DEMON sobre contactos detectados
        if (font != null)
        {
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
                DrawLine(new GodotVec2(x, padT), new GodotVec2(x, padT + 14f), col, 2f);
                string label = $"{c.Designator} {sig.BladeCount}P/{sig.EstimatedRpm:0}rpm ({sig.ClassHint})";
                float tx = Math.Clamp(x - 42f, padL + 2f, area.End.X - 180f);
                float ty = padT + 26f + ((row++ % 3) * 14f);
                DrawString(font, new GodotVec2(tx, ty), label, HorizontalAlignment.Left, -1, 10, col);
            }

            if (detected.Length > 0)
            {
                var summaryParts = detected.Take(4).Select(c =>
                {
                    var sig = SubmarineSession.GetAcousticSignature(c);
                    return $"{c.Designator}: {sig.BladeCount}P·{sig.EstimatedRpm:0}RPM ({sig.ClassHint})";
                });
                DrawString(font, new GodotVec2(padL, area.End.Y + 29f), "LOFAR/DEMON · " + string.Join("  |  ", summaryParts), HorizontalAlignment.Left, -1, 10, _palette.Secondary);
            }
        }
    }

    private void DrawPeriscope(SubmarineSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 c = MapCenter;
        float r = Math.Min(Size.X, Size.Y) * 0.44f;

        if (snap.Player.DepthMeters > SubmarineSession.PeriscopeMaxDepthMeters + 2.0)
        {
            DrawArc(c, r, 0f, Mathf.Tau, 48, _palette.Border, 2f);
            if (font != null)
            {
                DrawString(font, new GodotVec2(0, c.Y - 8f), $"SUMERGIDO ({snap.Player.DepthMeters:0} m)", HorizontalAlignment.Center, Size.X, 18, _palette.Warning);
                DrawString(font, new GodotVec2(0, c.Y + 18f), "Sube a ≤ 18 m (comando: PERI) para usar el periscopio óptico.", HorizontalAlignment.Center, Size.X, 13, _palette.TextMuted);
            }
            return;
        }

        // Cielo y mar
        DrawCircle(c, r, new Color("#0D1D2E"));
        DrawRect(new Rect2(c.X - r, c.Y, r * 2f, r), new Color("#08131A"), filled: true);

        // Retícula estadimétrica
        Color ret = new(_palette.Primary.R, _palette.Primary.G, _palette.Primary.B, 0.72f);
        DrawLine(new GodotVec2(c.X - r, c.Y), new GodotVec2(c.X + r, c.Y), ret, 1.2f);
        DrawLine(new GodotVec2(c.X, c.Y - r * 0.65f), new GodotVec2(c.X, c.Y + r * 0.65f), ret, 1.2f);
        for (int tick = -4; tick <= 4; tick++)
        {
            if (tick == 0) continue;
            float tx = c.X + (tick * (r * 0.16f));
            DrawLine(new GodotVec2(tx, c.Y - 8f), new GodotVec2(tx, c.Y + 8f), ret, 1.2f);
        }

        // Siluetas de buques visibles dentro del arco de periscopio ±45°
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

            if (Math.Abs(rel) < reticleBestAbsRel)
            {
                reticleBestAbsRel = Math.Abs(rel);
                reticleContact = contact;
                reticleDist = dist;
                reticleAob = aobText;
            }

            float sx = c.X + ((float)(rel / 45.0) * r * 0.85f);
            float scale = (float)Math.Clamp(2200.0 / Math.Max(400.0, dist), 0.35, 2.0);
            float hullW = 36f * scale;
            float hullH = 9f * scale;
            Color col = contact.Allegiance == ContactAllegiance.Neutral ? _palette.Neutral : _palette.Danger;
            DrawRect(new Rect2(sx - hullW * 0.5f, c.Y - hullH, hullW, hullH), col, filled: true);
            DrawRect(new Rect2(sx - hullW * 0.16f, c.Y - hullH * 2.1f, hullW * 0.32f, hullH * 1.1f), col, filled: true);
            if (font != null)
            {
                DrawString(font, new GodotVec2(sx - 44f, c.Y + 18f), $"{contact.Designator} {dist / 1000.0:0.1}km · {aobText}", HorizontalAlignment.Left, -1, 10, col);
            }
        }

        DrawArc(c, r, 0f, Mathf.Tau, 64, _palette.Border, 4f);
        if (font != null)
        {
            DrawString(font, new GodotVec2(0, c.Y - r + 24f), $"PERISCOPIO · BRG {snap.Player.PeriscopeBearingDeg:000}° · HDG {snap.Player.HeadingDeg:000}° · PROF {snap.Player.DepthMeters:0} m", HorizontalAlignment.Center, Size.X, 12, _palette.Primary);
            string stadia = reticleContact != null
                ? $"ESTADÍMETRO · {reticleContact.Designator}  DIST {reticleDist:0} m ({reticleDist / 1000.0:0.2} km)  ·  AOB {reticleAob}"
                : "ESTADÍMETRO · Sin blanco en arco (←/→ o VER <deg|+d|-d> para girar)";
            DrawString(font, new GodotVec2(0, c.Y + r - 18f), stadia, HorizontalAlignment.Center, Size.X, 11, _palette.Secondary);
        }
    }
}
