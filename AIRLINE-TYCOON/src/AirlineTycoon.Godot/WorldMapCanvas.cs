using System;
using System.Collections.Generic;
using System.Linq;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public partial class WorldMapCanvas : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private AirlineSnapshot? _snapshot;
    private string? _selectedOrigin;
    private string? _selectedDest;
    private double _zoom = 1.0;
    private GodotVec2 _pan = GodotVec2.Zero;
    private bool _dragging;

    // Siluetas continentales simplificadas (lon, lat) para lectura rápida
    private static readonly (double Lon, double Lat)[][] Continents =
    {
        // América del Norte
        new[] { (-168.0, 66.0), (-140.0, 70.0), (-95.0, 68.0), (-58.0, 52.0), (-67.0, 44.0), (-81.0, 25.0), (-97.0, 26.0), (-105.0, 20.0), (-124.0, 49.0), (-162.0, 58.0) },
        // América Central y Sur
        new[] { (-105.0, 20.0), (-88.0, 21.0), (-78.0, 9.0), (-62.0, 10.0), (-35.0, -6.0), (-42.0, -23.0), (-58.0, -38.0), (-69.0, -55.0), (-75.0, -42.0), (-81.0, -4.0), (-85.0, 11.0) },
        // Europa
        new[] { (-9.0, 37.0), (-10.0, 43.0), (-4.0, 48.0), (5.0, 53.0), (10.0, 58.0), (24.0, 67.0), (42.0, 64.0), (42.0, 46.0), (28.0, 41.0), (16.0, 38.0), (4.0, 42.0) },
        // África
        new[] { (-17.0, 15.0), (-6.0, 35.0), (12.0, 37.0), (33.0, 31.0), (43.0, 12.0), (50.0, 11.0), (40.0, -15.0), (32.0, -30.0), (18.0, -35.0), (12.0, -16.0), (9.0, 4.0), (-8.0, 5.0) },
        // Asia
        new[] { (28.0, 41.0), (42.0, 64.0), (95.0, 72.0), (145.0, 68.0), (142.0, 45.0), (128.0, 35.0), (122.0, 23.0), (108.0, 10.0), (97.0, 16.0), (80.0, 8.0), (67.0, 25.0), (56.0, 22.0), (43.0, 13.0), (35.0, 31.0) },
        // Australia / NZ
        new[] { (114.0, -22.0), (130.0, -12.0), (142.0, -11.0), (153.0, -28.0), (148.0, -38.0), (132.0, -32.0), (115.0, -34.0) },
        new[] { (167.0, -45.0), (178.0, -36.0), (174.0, -42.0) }
    };

    public event Action<string>? AirportClicked;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public void ApplyPalette(AirlinePalette palette) { _palette = palette; QueueRedraw(); }
    public void SetSelection(string? origin, string? dest) { _selectedOrigin = origin; _selectedDest = dest; QueueRedraw(); }
    public void UpdateSnapshot(AirlineSnapshot snap) { _snapshot = snap; QueueRedraw(); }
    public void ResetView() { _zoom = 1.0; _pan = GodotVec2.Zero; QueueRedraw(); }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) { _zoom = Math.Clamp(_zoom * 1.15, 0.9, 4.5); QueueRedraw(); AcceptEvent(); }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) { _zoom = Math.Clamp(_zoom / 1.15, 0.9, 4.5); QueueRedraw(); AcceptEvent(); }
            else if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                if (mb.DoubleClick) ResetView();
                else if (!TryPickAirport(mb.Position)) _dragging = true;
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                _dragging = false;
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                _dragging = mb.Pressed;
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mm && _dragging)
        {
            _pan += mm.Relative;
            QueueRedraw();
            AcceptEvent();
        }
    }

    private bool TryPickAirport(GodotVec2 pos)
    {
        WorldAirport? best = null;
        float bestD = 16f;
        foreach (var a in WorldCatalog.Airports)
        {
            float d = Project(a.LonDeg, a.LatDeg).DistanceTo(pos);
            if (d < bestD) { bestD = d; best = a; }
        }
        if (best != null)
        {
            AirportClicked?.Invoke(best.Icao);
            return true;
        }
        return false;
    }

    private GodotVec2 Project(double lon, double lat)
    {
        float w = Math.Max(100f, Size.X);
        float h = Math.Max(100f, Size.Y);
        float x = ((float)((lon + 180.0) / 360.0) - 0.5f) * w * (float)_zoom + (w * 0.5f) + _pan.X;
        float y = ((float)((82.0 - lat) / 145.0) - 0.5f) * h * (float)_zoom + (h * 0.5f) + _pan.Y;
        return new GodotVec2(x, y);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Ocean, filled: true);

        // Retícula lat/lon sutil
        Color grid = new(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.14f);
        for (int lon = -150; lon <= 150; lon += 30)
            DrawLine(Project(lon, 80), Project(lon, -60), grid, 1f);
        for (int lat = -60; lat <= 75; lat += 30)
            DrawLine(Project(-180, lat), Project(180, lat), grid, 1f);

        // Continentes
        foreach (var poly in Continents)
        {
            var pts = poly.Select(p => Project(p.Lon, p.Lat)).ToArray();
            DrawColoredPolygon(pts, _palette.Land);
            DrawPolyline(pts.Append(pts[0]).ToArray(), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.30f), 1.2f);
        }

        if (_snapshot == null) return;
        Font? font = ThemeDB.FallbackFont;

        // Rutas activas (arcos curvos coloreados por rentabilidad)
        foreach (var r in _snapshot.Routes)
        {
            var o = WorldCatalog.FindAirport(r.OriginIcao);
            var d = WorldCatalog.FindAirport(r.DestIcao);
            if (o == null || d == null) continue;
            GodotVec2 p0 = Project(o.LonDeg, o.LatDeg);
            GodotVec2 p2 = Project(d.LonDeg, d.LatDeg);
            GodotVec2 mid = ((p0 + p2) * 0.5f) + new GodotVec2(0, -Math.Min(65f, p0.DistanceTo(p2) * 0.16f));

            Color rCol = r.DailyProfitUsd > 15_000 ? _palette.Profit : r.DailyProfitUsd >= 0 ? _palette.Warn : _palette.Loss;
            var arcPts = new GodotVec2[17];
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                float u = 1f - t;
                arcPts[i] = (u * u * p0) + (2f * u * t * mid) + (t * t * p2);
            }
            DrawPolyline(arcPts, rCol, 2.2f);

            // Aeronaves volando sobre la ruta
            foreach (var ac in _snapshot.Fleet.Where(f => f.AssignedRouteId == r.Id))
            {
                float t = (float)(ac.Outbound ? ac.FlightProgress : 1.0 - ac.FlightProgress);
                float u = 1f - t;
                GodotVec2 ap = (u * u * p0) + (2f * u * t * mid) + (t * t * p2);
                DrawCircle(ap, 4.2f, _palette.Accent);
            }
        }

        // Aeropuertos
        foreach (var a in WorldCatalog.Airports)
        {
            GodotVec2 pt = Project(a.LonDeg, a.LatDeg);
            if (pt.X < -20 || pt.X > Size.X + 20 || pt.Y < -20 || pt.Y > Size.Y + 20) continue;
            bool isHub = _snapshot.Hubs.Contains(a.Icao);
            bool isSel = a.Icao == _selectedOrigin || a.Icao == _selectedDest;
            float r = isHub ? 6.5f : a.IsMegaHub ? 4.8f : 3.4f;
            Color col = isHub ? _palette.Profit : isSel ? _palette.Warn : a.IsMegaHub ? _palette.Accent : _palette.TextMuted;
            DrawCircle(pt, r, col);
            if (isHub || isSel) DrawArc(pt, r + 3.5f, 0f, Mathf.Tau, 16, col, 1.5f);
            if (font != null && (isHub || isSel || _zoom >= 1.5 || a.IsMegaHub))
            {
                DrawString(font, pt + new GodotVec2(6f, 4f), a.Iata, HorizontalAlignment.Left, -1, 10, _palette.Text);
            }
        }
    }
}
