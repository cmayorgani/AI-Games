using System;
using System.Collections.Generic;
using System.Linq;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;
using SimVec2 = Atc.Simulation.Vector2;

namespace Atc.GodotUi;

public partial class RadarCanvas : Control
{
    private readonly ColorRect _sweepRect = new();
    private readonly List<(Flight Flight, Rect2 Rect)> _dataBlockHitRects = new();
    private ShaderMaterial? _sweepMaterial;

    private AtcSession? _session;
    private Flight? _selected;
    private RadarPalette _palette = RadarTheme.MilitaryP31;
    private double _zoom = 1.0;
    private GodotVec2 _panOffset = GodotVec2.Zero;
    private bool _isPanning;
    private bool _isVectorDragging;
    private bool _isRblDragging;
    private GodotVec2 _rblStart;
    private GodotVec2 _rblEnd;
    private GodotVec2 _dragMousePos;
    private string? _hoverFixId;
    private string? _overlayProcedureId;
    private bool _showJRings = true;
    private bool _showLabels = true;
    private bool _showNavaids = true;
    private bool _showAirspaces = true;
    private bool _sweepEnabled = true;
    private bool _reducedMotion;
    private float _sweepOpacity = 0.22f;
    private float _selectionRingAngleRad;
    private GodotVec2 _rblPressPos;
    private PopupMenu _contextMenu = null!;
    private Flight? _contextFlight;
    private ReplayFrame? _activeReplayFrame;
    private double _replaySecondsBack;

    public event Action<Flight?>? FlightSelected;
    public event Action<Flight, FlightCommand>? CommandRequested;
    public event Action<Flight>? CorrectReadbackRequested;
    public event Action? FocusCommandConsoleRequested;

    public bool ShowNavaids
    {
        get => _showNavaids;
        set { _showNavaids = value; QueueRedraw(); }
    }

    public bool ShowAirspaces
    {
        get => _showAirspaces;
        set { _showAirspaces = value; QueueRedraw(); }
    }

    public void SetReplayFrame(ReplayFrame? frame, double secondsBack = 0.0)
    {
        _activeReplayFrame = frame;
        _replaySecondsBack = secondsBack;
        QueueRedraw();
    }

    public bool ShowJRings
    {
        get => _showJRings;
        set { _showJRings = value; QueueRedraw(); }
    }

    public bool ShowLabels
    {
        get => _showLabels;
        set { _showLabels = value; QueueRedraw(); }
    }

    public bool SweepEnabled
    {
        get => _sweepEnabled;
        set
        {
            _sweepEnabled = value;
            _sweepRect.Visible = value;
            _sweepMaterial?.SetShaderParameter("reduced_motion", (!value || _reducedMotion) ? 1.0f : 0.0f);
            QueueRedraw();
        }
    }

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            _sweepMaterial?.SetShaderParameter("reduced_motion", (value || !_sweepEnabled) ? 1.0f : 0.0f);
            QueueRedraw();
        }
    }

    public float SweepOpacity
    {
        get => _sweepOpacity;
        set
        {
            _sweepOpacity = Mathf.Clamp(value, 0f, 0.45f);
            _sweepMaterial?.SetShaderParameter("sweep_opacity", _sweepOpacity);
        }
    }

    public string? HighlightedFixId
    {
        get => _hoverFixId;
        set { _hoverFixId = value; QueueRedraw(); }
    }

    public string? OverlayProcedureId
    {
        get => _overlayProcedureId;
        set { _overlayProcedureId = value; QueueRedraw(); }
    }

    public override void _Ready()
    {
        ClipContents = true;
        FocusMode = FocusModeEnum.Click;
        MouseFilter = MouseFilterEnum.Stop;

        _sweepRect.SetAnchorsPreset(LayoutPreset.FullRect);
        _sweepRect.MouseFilter = MouseFilterEnum.Ignore;
        var shader = GD.Load<Shader>("res://shaders/radar_ppi.gdshader");
        if (shader != null)
        {
            _sweepMaterial = new ShaderMaterial { Shader = shader };
            _sweepMaterial.SetShaderParameter("sweep_color", _palette.PrimaryPhosphor);
            _sweepMaterial.SetShaderParameter("sweep_opacity", _sweepOpacity);
            _sweepMaterial.SetShaderParameter("reduced_motion", _reducedMotion ? 1.0f : 0.0f);
            _sweepRect.Material = _sweepMaterial;
        }
        AddChild(_sweepRect);

        _contextMenu = new PopupMenu();
        _contextMenu.AddItem("HDG -15°", 1);
        _contextMenu.AddItem("HDG +15°", 2);
        _contextMenu.AddSeparator();
        _contextMenu.AddItem("HOLD en VOR/Fix cercano", 5);
        _contextMenu.AddItem("Autorizar ILS (APP)", 6);
        _contextMenu.AddItem("Motor y al aire (G/A)", 7);
        _contextMenu.AddItem("Pulso IDENT", 8);
        _contextMenu.AddSeparator();
        _contextMenu.AddItem("Corregir Colación (+75 pts)", 9);
        _contextMenu.AddItem("Escribir comando por texto (/)", 10);
        _contextMenu.IdPressed += OnContextMenuItemPressed;
        AddChild(_contextMenu);
    }

    private void OnContextMenuItemPressed(long id)
    {
        if (_session == null || _contextFlight == null || !_contextFlight.IsActive)
        {
            return;
        }
        var f = _contextFlight;
        switch (id)
        {
            case 1:
                CommandRequested?.Invoke(f, new HeadingCommand(SimVec2.NormalizeDegrees(f.TargetHeadingDegrees - 15)));
                break;
            case 2:
                CommandRequested?.Invoke(f, new HeadingCommand(SimVec2.NormalizeDegrees(f.TargetHeadingDegrees + 15)));
                break;
            case 5:
                {
                    var proj = _session.Projection;
                    var nearest = _session.Airport.Fixes
                        .OrderByDescending(fx => fx.IsVor ? 1 : 0)
                        .ThenBy(fx => proj.ToLocalNm(fx.Coordinate).DistanceTo(f.Position))
                        .FirstOrDefault();
                    if (nearest != null)
                    {
                        var pos = proj.ToLocalNm(nearest.Coordinate);
                        CommandRequested?.Invoke(f, new HoldAtFixCommand(nearest.Id, pos, proj.BearingMagnetic(f.Position, pos)));
                    }
                    break;
                }
            case 6:
                {
                    string rwyId = f.AssignedRunwayId ?? _session.UnlockedArrivalRunways.FirstOrDefault() ?? _session.ActiveConfiguration.Arrivals[0];
                    var rwy = _session.Airport.FindRunway(rwyId);
                    if (rwy != null)
                    {
                        CommandRequested?.Invoke(f, new ClearApproachCommand(rwy.Id, _session.Projection.ToLocalNm(rwy.ThresholdCoordinate), rwy.HeadingMag, rwy.TdzeFeet));
                    }
                    break;
                }
            case 7:
                {
                    var rwy = _session.Airport.FindRunway(f.AssignedRunwayId);
                    double missedHdg = rwy?.Ils?.MissedHeadingMag ?? f.HeadingDegrees;
                    double missedAlt = rwy?.Ils?.MissedAltitudeFeet ?? (_session.Airport.ElevationFeet + 4000);
                    CommandRequested?.Invoke(f, new GoAroundCommand(missedHdg, missedAlt));
                    break;
                }
            case 8:
                CommandRequested?.Invoke(f, new IdentCommand());
                break;
            case 9:
                CorrectReadbackRequested?.Invoke(f);
                break;
            case 10:
                FocusCommandConsoleRequested?.Invoke();
                break;
        }
    }

    public void Bind(AtcSession session, Flight? selected)
    {
        _session = session;
        _selected = selected;
        QueueRedraw();
    }

    public void SetSelected(Flight? flight)
    {
        _selected = flight;
        QueueRedraw();
    }

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        _sweepMaterial?.SetShaderParameter("sweep_color", palette.PrimaryPhosphor);
        QueueRedraw();
    }

    public void ResetView()
    {
        _zoom = 1.0;
        _panOffset = GodotVec2.Zero;
        QueueRedraw();
    }

    public void AdjustZoom(double factor)
    {
        _zoom = Math.Clamp(_zoom * factor, 0.45, 6.0);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_reducedMotion)
        {
            _selectionRingAngleRad = (_selectionRingAngleRad + (float)delta * 1.4f) % Mathf.Tau;
        }

        if (_session != null && _sweepMaterial != null)
        {
            var center = Size * 0.5f + _panOffset;
            float maxR = ScopeRadiusPx();
            var centerUv = new GodotVec2(
                Size.X > 1 ? center.X / Size.X : 0.5f,
                Size.Y > 1 ? center.Y / Size.Y : 0.5f);
            float radiusUv = Math.Max(0.1f, maxR / Math.Max(1f, Math.Min(Size.X, Size.Y)));

            _sweepMaterial.SetShaderParameter("sweep_angle_deg", (float)_session.RadarSweepAngleDegrees);
            _sweepMaterial.SetShaderParameter("center_uv", centerUv);
            _sweepMaterial.SetShaderParameter("max_radius_uv", radiusUv);
        }

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_session == null)
        {
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            // La rueda dentro del radar hace zoom EXCLUSIVAMENTE al radar
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                AdjustZoom(1.15);
                AcceptEvent();
                return;
            }

            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                AdjustZoom(1.0 / 1.15);
                AcceptEvent();
                return;
            }

            // Doble clic izquierdo dentro del radar regresa al zoom activo por defecto (1.0x centrado)
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed && mb.DoubleClick)
            {
                _isVectorDragging = false;
                _isPanning = false;
                ResetView();
                AcceptEvent();
                return;
            }

            if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed)
                {
                    _isRblDragging = true;
                    _rblPressPos = mb.Position;
                    _rblStart = mb.Position;
                    _rblEnd = mb.Position;
                }
                else
                {
                    bool shortClick = _rblPressPos.DistanceTo(mb.Position) < 12f;
                    _isRblDragging = false;
                    if (shortClick)
                    {
                        var hit = FindFlightAt(mb.Position);
                        if (hit != null)
                        {
                            _selected = hit;
                            _contextFlight = hit;
                            QueueRedraw();
                            FlightSelected?.Invoke(hit);
                            _contextMenu.SetItemDisabled(_contextMenu.GetItemIndex(9), !_session.HasPendingReadbackError(hit));
                            var screenPt = GetScreenPosition() + mb.Position;
                            _contextMenu.Position = new Vector2I((int)screenPt.X, (int)screenPt.Y);
                            _contextMenu.Popup();
                        }
                    }
                }
                AcceptEvent();
                return;
            }

            if (mb.ButtonIndex == MouseButton.Middle)
            {
                _isPanning = mb.Pressed;
                AcceptEvent();
                return;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    var hit = FindFlightAt(mb.Position);
                    if (hit != null)
                    {
                        _selected = hit;
                        QueueRedraw();
                        FlightSelected?.Invoke(hit);
                        _isVectorDragging = true;
                        _dragMousePos = mb.Position;
                    }
                    else
                    {
                        _isPanning = true;
                    }
                }
                else
                {
                    if (_isVectorDragging && _selected != null)
                    {
                        FinishVectorDrag(mb.Position);
                    }
                    _isVectorDragging = false;
                    _isPanning = false;
                }
                AcceptEvent();
                return;
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_isRblDragging)
            {
                _rblEnd = mm.Position;
                QueueRedraw();
            }
            else if (_isVectorDragging)
            {
                _dragMousePos = mm.Position;
                QueueRedraw();
            }
            else if (_isPanning)
            {
                _panOffset += mm.Relative;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.RadarBackground);
        if (_session == null)
        {
            return;
        }

        var font = ThemeDB.FallbackFont;
        var airport = _session.Airport;
        var proj = _session.Projection;
        var center = ScopeCenter();
        float maxR = ScopeRadiusPx();

        // Capa 0: Anillos de rango, rosa acimutal, videoMap, espacios aéreos, pistas, ILS y balizas VOR
        DrawScopeGrid(font, center, maxR, airport.RadarRangeNm);
        DrawVideoMap(airport, proj);
        if (_showAirspaces)
        {
            DrawNearbyAirspaces(airport, proj, font);
        }
        DrawExclusionZones(airport, proj, font);
        DrawWeatherCells(font);
        DrawOverlayProcedure(airport, proj, font);
        DrawRunwaysAndIls(airport, proj, font);
        DrawFixes(airport, proj, font);

        if (_activeReplayFrame != null)
        {
            DrawReplayFrame(font, _activeReplayFrame, proj);
        }
        else
        {
            // Capa 3: Alertas CA y vectores de conflicto
            DrawConflictLines(font);

            // Capa 3: Blancos (PSR vs SSR/IFF) + estelas + Data Blocks con leader lines
            DrawFlights(font);
        }

        // Capa 4: Drag-to-vector preview y línea táctica RBL
        if (_isVectorDragging && _selected != null)
        {
            DrawVectorDragPreview(font, _selected, _dragMousePos);
        }

        if (_isRblDragging)
        {
            DrawRbl(font, _rblStart, _rblEnd);
        }

        // Indicador sutil en esquina inferior izquierda del PPI (incluye zoom del radar)
        string scaleText = $"PPI · {_session.Airport.Icao} · {_session.Airport.RadarRangeNm:0} NM · ZOOM {_zoom:0.0}x (doble clic = 1.0x) · MAG VAR {_session.Airport.MagneticVariation:+0.0;-0.0}°";
        DrawString(font, new GodotVec2(14, Size.Y - 12), scaleText, HorizontalAlignment.Left, -1, 12, _palette.TextMuted);
    }

    private void FinishVectorDrag(GodotVec2 dropPos)
    {
        if (_session == null || _selected == null)
        {
            return;
        }

        var origin = WorldToScreen(_selected.Position);
        if (origin.DistanceTo(dropPos) < 24f)
        {
            return;
        }

        // ¿Soltó sobre un fix? => Directo a FIX (DCT)
        foreach (var fix in _session.Airport.Fixes)
        {
            var fixNm = _session.Projection.ToLocalNm(fix.Coordinate);
            if (WorldToScreen(fixNm).DistanceTo(dropPos) < 18f)
            {
                CommandRequested?.Invoke(_selected, new DirectToFixCommand(fix.Id, fixNm));
                return;
            }
        }

        // Rumbo magnético desde el avión hasta el cursor
        var targetNm = ScreenToWorld(dropPos);
        double headingMag = _session.Projection.BearingMagnetic(_selected.Position, targetNm);
        CommandRequested?.Invoke(_selected, new HeadingCommand(Math.Round(headingMag)));
    }

    private void DrawScopeGrid(Font font, GodotVec2 center, float maxR, double rangeNm)
    {
        float pxPerNm = PixelsPerNm();
        double step = rangeNm <= 25 ? 5 : 10;

        for (double nm = step; nm <= rangeNm + 0.01; nm += step)
        {
            float r = (float)(nm * pxPerNm);
            DrawArc(center, r, 0, Mathf.Tau, 96, _palette.GridRing, 1.0f, true);
            DrawString(font, center + new GodotVec2(4, -r + 13), $"{nm:0} NM", HorizontalAlignment.Left, -1, 11, _palette.TextMuted);
        }

        // Cruz cardinal tenue
        DrawLine(center + new GodotVec2(0, -maxR), center + new GodotVec2(0, maxR), _palette.GridAxis, 1.0f);
        DrawLine(center + new GodotVec2(-maxR, 0), center + new GodotVec2(maxR, 0), _palette.GridAxis, 1.0f);

        // Anillo acimutal exterior (ticks cada 10° / etiquetas cada 30°)
        DrawArc(center, maxR, 0, Mathf.Tau, 128, _palette.PrimaryPhosphor with { A = 0.48f }, 1.5f, true);
        for (int deg = 0; deg < 360; deg += 10)
        {
            float rad = Mathf.DegToRad(deg);
            var dir = new GodotVec2(Mathf.Sin(rad), -Mathf.Cos(rad));
            float inner = deg % 30 == 0 ? maxR - 12 : maxR - 6;
            DrawLine(center + dir * inner, center + dir * maxR, _palette.GridAxis, deg % 30 == 0 ? 1.5f : 1.0f);
            if (deg % 30 == 0)
            {
                var labelPos = center + dir * (maxR + 14) + new GodotVec2(-12, 4);
                DrawString(font, labelPos, $"{deg:000}", HorizontalAlignment.Left, -1, 11, _palette.TextMuted);
            }
        }
    }

    private void DrawVideoMap(AirportDefinition airport, GeoProjection proj)
    {
        if (airport.VideoMap?.Coastlines != null)
        {
            foreach (var line in airport.VideoMap.Coastlines)
            {
                var pts = line.Select(p => WorldToScreen(proj.ToLocalNm(new GeoCoordinate(p[0], p[1])))).ToArray();
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    DrawLine(pts[i], pts[i + 1], _palette.MapCoast, 1.4f);
                }
            }
        }

        if (airport.VideoMap?.TerrainContours != null)
        {
            foreach (var line in airport.VideoMap.TerrainContours)
            {
                var pts = line.Select(p => WorldToScreen(proj.ToLocalNm(new GeoCoordinate(p[0], p[1])))).ToArray();
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    DrawDashedLineSegment(pts[i], pts[i + 1], _palette.MapTerrain, 1.2f, 6f, 5f);
                }
            }
        }
    }

    private void DrawNearbyAirspaces(AirportDefinition airport, GeoProjection proj, Font font)
    {
        foreach (var zone in airport.EffectiveNearbyAirspaces)
        {
            Color col = zone.Kind switch
            {
                "Ctr" => new Color(0.18f, 0.85f, 0.95f, 0.42f),
                "ClassB" or "ClassC" or "Tma" => new Color(0.45f, 0.65f, 0.92f, 0.28f),
                "MilitaryMoa" => new Color(0.96f, 0.68f, 0.14f, 0.36f),
                "AdjacentAirport" => new Color(0.65f, 0.80f, 0.95f, 0.40f),
                _ => _palette.TextMuted with { A = 0.28f }
            };
            string freq = !string.IsNullOrWhiteSpace(zone.Frequency) ? $" {zone.Frequency}" : "";
            string label = $"{zone.Id} {zone.FloorFeet / 100:000}-{zone.CeilingFeet / 100:000}{freq}";

            if (zone.Center is { Length: 2 } && zone.RadiusNm is > 0)
            {
                var c = WorldToScreen(proj.ToLocalNm(new GeoCoordinate(zone.Center[0], zone.Center[1])));
                float r = (float)(zone.RadiusNm.Value * PixelsPerNm());
                DrawArc(c, r, 0, Mathf.Tau, 56, col, zone.Kind == "Ctr" ? 1.5f : 1.0f, true);
                if (zone.Kind == "AdjacentAirport")
                {
                    // Cruz de aeropuerto adyacente
                    DrawLine(c + new GodotVec2(-6, 0), c + new GodotVec2(6, 0), col with { A = 0.85f }, 1.6f);
                    DrawLine(c + new GodotVec2(0, -6), c + new GodotVec2(0, 6), col with { A = 0.85f }, 1.6f);
                    DrawString(font, c + new GodotVec2(8, 3), label, HorizontalAlignment.Left, -1, 9, col with { A = 0.82f });
                }
                else
                {
                    DrawString(font, c + new GodotVec2(-36, -r + 12), label, HorizontalAlignment.Left, -1, 9, col with { A = 0.78f });
                }
            }
            else if (zone.Polygon is { Length: >= 3 })
            {
                var pts = zone.Polygon.Select(p => WorldToScreen(proj.ToLocalNm(new GeoCoordinate(p[0], p[1])))).ToArray();
                for (int i = 0; i < pts.Length; i++)
                {
                    DrawDashedLineSegment(pts[i], pts[(i + 1) % pts.Length], col, 1.1f, 8f, 5f);
                }
                var avg = pts.Aggregate(GodotVec2.Zero, (acc, p) => acc + p) / pts.Length;
                DrawString(font, avg + new GodotVec2(-36, 4), label, HorizontalAlignment.Left, -1, 9, col with { A = 0.78f });
            }
        }
    }

    private void DrawReplayFrame(Font font, ReplayFrame frame, GeoProjection proj)
    {
        var bannerRect = new Rect2(Size.X * 0.5f - 150, 12, 300, 26);
        DrawRect(bannerRect, new Color(0.55f, 0.22f, 0.05f, 0.88f));
        DrawRect(bannerRect, _palette.Warning, false, 1.8f);
        DrawString(font, bannerRect.Position + new GodotVec2(14, 18), $"REPLAY TÁCTICO (-{_replaySecondsBack:0}s)",
            HorizontalAlignment.Center, bannerRect.Size.X - 28, 12, Colors.White);

        foreach (var pose in frame.Flights)
        {
            var pt = WorldToScreen(pose.PositionNm);
            Color col = pose.InEmergency
                ? _palette.Critical
                : pose.Role == FlightRole.Departure
                    ? Colors.White
                    : _palette.Warning;
            DrawArc(pt, 6.0f, 0, Mathf.Tau, 16, col, 1.8f);
            double trueHdg = proj.MagneticToTrue(pose.HeadingDeg);
            var end = pt + new GodotVec2((float)Math.Sin(trueHdg * Math.PI / 180.0), -(float)Math.Cos(trueHdg * Math.PI / 180.0)) * 18f;
            DrawLine(pt, end, col, 1.4f);
            DrawString(font, pt + new GodotVec2(8, -4), $"{pose.Callsign} FL{pose.AltitudeFeet / 100:000}",
                HorizontalAlignment.Left, -1, 10, col);
        }
    }

    private void DrawExclusionZones(AirportDefinition airport, GeoProjection proj, Font font)
    {
        foreach (var zone in airport.ExclusionZones)
        {
            if (!zone.Active)
            {
                continue;
            }

            Color fill = zone.Kind switch
            {
                "Prohibited" => _palette.ExclusionProhibited,
                "Restricted" => _palette.ExclusionRestricted,
                _ => _palette.ExclusionDanger
            };
            Color border = fill with { A = 0.85f };
            string label = $"{zone.Id}  {zone.FloorFeet / 100:000}-{zone.CeilingFeet / 100:000}";

            if (zone.Center is { Length: 2 } && zone.RadiusNm is > 0)
            {
                var c = WorldToScreen(proj.ToLocalNm(new GeoCoordinate(zone.Center[0], zone.Center[1])));
                float r = (float)(zone.RadiusNm.Value * PixelsPerNm());
                DrawCircle(c, r, fill);
                DrawArc(c, r, 0, Mathf.Tau, 48, border, 1.4f, true);
                DrawString(font, c + new GodotVec2(-28, 4), label, HorizontalAlignment.Left, -1, 10, border);
            }
            else if (zone.Polygon is { Length: >= 3 })
            {
                var pts = zone.Polygon.Select(p => WorldToScreen(proj.ToLocalNm(new GeoCoordinate(p[0], p[1])))).ToArray();
                DrawColoredPolygon(pts, fill);
                for (int i = 0; i < pts.Length; i++)
                {
                    DrawDashedLineSegment(pts[i], pts[(i + 1) % pts.Length], border, 1.4f, 6f, zone.Kind == "Prohibited" ? 3f : 6f);
                }
                var avg = pts.Aggregate(GodotVec2.Zero, (acc, p) => acc + p) / pts.Length;
                DrawString(font, avg + new GodotVec2(-32, 4), label, HorizontalAlignment.Left, -1, 10, border);
            }
        }
    }

    private void DrawWeatherCells(Font font)
    {
        if (_session == null)
        {
            return;
        }

        foreach (var cell in _session.WeatherCells)
        {
            var c = WorldToScreen(cell.CenterNm);
            float r = (float)(cell.RadiusNm * PixelsPerNm());
            Color inner = cell.Intensity switch
            {
                WeatherIntensity.Severa => new Color(0.94f, 0.27f, 0.27f, 0.28f),
                WeatherIntensity.Moderada => new Color(0.98f, 0.80f, 0.08f, 0.22f),
                _ => new Color(0.29f, 0.87f, 0.50f, 0.16f)
            };
            DrawCircle(c, r, inner);
            DrawCircle(c, r * 0.55f, inner with { A = inner.A + 0.14f });
            DrawString(font, c + new GodotVec2(-18, 4), $"WX {cell.Id}", HorizontalAlignment.Left, -1, 10, _palette.Warning);
        }
    }

    private void DrawOverlayProcedure(AirportDefinition airport, GeoProjection proj, Font font)
    {
        var proc = airport.FindProcedure(_overlayProcedureId);
        if (proc == null)
        {
            return;
        }

        var color = _palette.Selected with { A = 0.6f };
        GodotVec2? prev = null;
        foreach (var leg in proc.Legs)
        {
            var fix = airport.FindFix(leg.FixId);
            if (fix == null)
            {
                continue;
            }
            var pt = WorldToScreen(proj.ToLocalNm(fix.Coordinate));
            if (prev.HasValue)
            {
                DrawDashedLineSegment(prev.Value, pt, color, 2.0f, 8f, 5f);
            }
            string tag = leg.AltitudeFeet.HasValue ? $"{fix.Id} {leg.AltitudeFeet.Value / 100:000}" : fix.Id;
            DrawString(font, pt + new GodotVec2(6, -6), tag, HorizontalAlignment.Left, -1, 11, color);
            prev = pt;
        }
    }

    private void DrawRunwaysAndIls(AirportDefinition airport, GeoProjection proj, Font font)
    {
        var openArr = _session!.UnlockedArrivalRunways.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var openDep = _session.UnlockedDepartureRunways.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Marcador del centro del aeropuerto (ARP en 0,0 NM)
        var arp = WorldToScreen(SimVec2.Zero);
        DrawArc(arp, 5.5f, 0, Mathf.Tau, 16, _palette.PrimaryPhosphor with { A = 0.85f }, 1.4f);
        DrawLine(arp + new GodotVec2(-8, 0), arp + new GodotVec2(8, 0), _palette.PrimaryPhosphor with { A = 0.6f }, 1.0f);
        DrawLine(arp + new GodotVec2(0, -8), arp + new GodotVec2(0, 8), _palette.PrimaryPhosphor with { A = 0.6f }, 1.0f);
        DrawString(font, arp + new GodotVec2(9, -8), airport.Icao, HorizontalAlignment.Left, -1, 11, _palette.PrimaryPhosphor);

        foreach (var rwy in airport.Runways)
        {
            var thrNm = proj.ToLocalNm(rwy.ThresholdCoordinate);
            double trueHdg = proj.MagneticToTrue(rwy.HeadingMag);
            var endNm = thrNm + SimVec2.FromHeading(trueHdg, rwy.LengthNm);
            var thrPx = WorldToScreen(thrNm);
            var endPx = WorldToScreen(endNm);

            bool isArrival = openArr.Contains(rwy.Id);
            bool isDeparture = openDep.Contains(rwy.Id);
            bool isOpen = isArrival || isDeparture;

            Color rwyColor = isArrival
                ? _palette.TextPrimary
                : isDeparture
                    ? _palette.PrimaryPhosphor
                    : _palette.TextMuted with { A = 0.35f };
            DrawLine(thrPx, endPx, rwyColor, isOpen ? 3.0f : 1.4f);

            string statusTag = (isArrival, isDeparture) switch
            {
                (true, true) => "ARR/DEP",
                (true, false) => "ARR",
                (false, true) => "DEP",
                _ => "CERRADA"
            };
            DrawString(font, thrPx + new GodotVec2(6, -6), $"{rwy.Id} [{statusTag}]", HorizontalAlignment.Left, -1, 9,
                isOpen ? _palette.TextPrimary : _palette.TextMuted with { A = 0.55f });

            if (isArrival)
            {
                // Eje extendido del localizador (14 NM) con marcas de puerta de altitud cada 4 NM
                var inboundFromNm = thrNm - SimVec2.FromHeading(trueHdg, 14.0);
                DrawDashedLineSegment(thrPx, WorldToScreen(inboundFromNm), _palette.PrimaryPhosphor with { A = 0.55f }, 1.2f, 6f, 6f);

                // Pluma / cono ILS estilo carta aeronáutica (±2.5° hasta 12 NM) cuando capas VOR/ILS están activas
                if (_showNavaids && rwy.Ils != null)
                {
                    var farLeft = WorldToScreen(thrNm - SimVec2.FromHeading(trueHdg - 2.6, 12.0));
                    var farRight = WorldToScreen(thrNm - SimVec2.FromHeading(trueHdg + 2.6, 12.0));
                    var farCenter = WorldToScreen(thrNm - SimVec2.FromHeading(trueHdg, 12.0));
                    DrawColoredPolygon(new[] { thrPx, farLeft, farCenter }, _palette.Selected with { A = 0.20f });
                    DrawLine(thrPx, farLeft, _palette.Selected with { A = 0.55f }, 1.0f);
                    DrawLine(thrPx, farRight, _palette.Selected with { A = 0.55f }, 1.0f);
                    DrawLine(farLeft, farRight, _palette.Selected with { A = 0.45f }, 1.0f);

                    // Outer Marker (azul) y Middle Marker (ámbar)
                    var omPx = WorldToScreen(thrNm - SimVec2.FromHeading(trueHdg, rwy.Ils.OuterMarkerNm));
                    var mmPx = WorldToScreen(thrNm - SimVec2.FromHeading(trueHdg, rwy.Ils.MiddleMarkerNm));
                    DrawCircle(omPx, 4.0f, new Color("#38BDF8"));
                    DrawString(font, omPx + new GodotVec2(6, -3), "OM", HorizontalAlignment.Left, -1, 8, new Color("#38BDF8"));
                    DrawCircle(mmPx, 3.0f, _palette.Warning);
                    DrawString(font, mmPx + new GodotVec2(5, -3), "MM", HorizontalAlignment.Left, -1, 8, _palette.Warning);

                    // Etiqueta ILS con identificador, frecuencia, senda de planeo y categoría
                    DrawString(font, farCenter + new GodotVec2(8, 4),
                        $"{rwy.Ils.Ident} {rwy.Ils.FrequencyMhz:0.00} · {rwy.Ils.GlideslopeDeg:0.0}° ({rwy.Ils.Category})",
                        HorizontalAlignment.Left, -1, 9, _palette.Selected with { A = 0.88f });
                }

                for (int nm = 4; nm <= 12; nm += 4)
                {
                    var gateNm = thrNm - SimVec2.FromHeading(trueHdg, nm);
                    var gatePx = WorldToScreen(gateNm);
                    DrawCircle(gatePx, 2.5f, _palette.PrimaryPhosphor with { A = 0.65f });
                    double alt = rwy.TdzeFeet + nm * 318.0;
                    DrawString(font, gatePx + new GodotVec2(4, 11), $"{alt / 100:000}", HorizontalAlignment.Left, -1, 9, _palette.TextMuted);
                }
            }

            // Temporizador RECAT-EU de estela turbulenta activa en pista
            double wakeRem = _session.GetRunwayWakeRemainingSeconds(rwy.Id);
            if (wakeRem > 0.0)
            {
                DrawString(font, endPx + new GodotVec2(6, 10), $"WAKE {wakeRem:0}s", HorizontalAlignment.Left, -1, 9, _palette.Warning);
            }
        }
    }

    private void DrawFixes(AirportDefinition airport, GeoProjection proj, Font font)
    {
        foreach (var fix in airport.Fixes)
        {
            bool isVor = fix.IsVor;
            if (isVor && !_showNavaids)
            {
                continue;
            }

            var pt = WorldToScreen(proj.ToLocalNm(fix.Coordinate));
            bool highlighted = string.Equals(fix.Id, _hoverFixId, StringComparison.OrdinalIgnoreCase);
            Color c = highlighted
                ? _palette.Selected
                : isVor
                    ? new Color("#38BDF8") with { A = 0.90f }
                    : _palette.TextMuted;
            float s = highlighted ? 7.5f : (isVor ? 6.0f : 4.0f);

            if (highlighted)
            {
                float pulse = _reducedMotion ? 13f : 12f + MathF.Sin((float)Time.GetTicksMsec() * 0.008f) * 3f;
                DrawArc(pt, pulse, 0, Mathf.Tau, 24, _palette.Selected, 1.5f);
            }

            if (isVor)
            {
                // Rosa sutil del VOR (ticks cada 30° en zoom suficiente)
                float roseR = Math.Clamp((float)(3.2 * PixelsPerNm()), 14f, 34f);
                DrawArc(pt, roseR, 0, Mathf.Tau, 24, c with { A = 0.20f }, 1.0f);
                for (int deg = 0; deg < 360; deg += 30)
                {
                    float rad = Mathf.DegToRad(deg);
                    var dir = new GodotVec2(Mathf.Sin(rad), -Mathf.Cos(rad));
                    DrawLine(pt + dir * (roseR - 3f), pt + dir * roseR, c with { A = 0.35f }, 1.0f);
                }

                // Hexágono OACI + punto central + rectángulo exterior para VOR-DME / VORTAC
                var hex = Enumerable.Range(0, 6)
                    .Select(k => pt + new GodotVec2(Mathf.Cos(k * Mathf.Pi / 3f), Mathf.Sin(k * Mathf.Pi / 3f)) * s)
                    .ToArray();
                for (int i = 0; i < 6; i++)
                {
                    DrawLine(hex[i], hex[(i + 1) % 6], c, highlighted ? 2.2f : 1.5f);
                }
                DrawCircle(pt, 1.6f, c);

                if (string.Equals(fix.Kind, "VorDme", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fix.Kind, "Vortac", StringComparison.OrdinalIgnoreCase))
                {
                    var box = new Rect2(pt.X - s - 1.5f, pt.Y - s - 1.5f, (s + 1.5f) * 2f, (s + 1.5f) * 2f);
                    DrawRect(box, c with { A = 0.78f }, false, 1.1f);
                }

                string label = !string.IsNullOrWhiteSpace(fix.Frequency) ? $"{fix.Id} {fix.Frequency}" : fix.Id;
                DrawString(font, pt + new GodotVec2(s + 5, 3), label, HorizontalAlignment.Left, -1, highlighted ? 12 : 10, c);
            }
            else
            {
                // Triángulo waypoint
                var a = pt + new GodotVec2(0, -s);
                var b = pt + new GodotVec2(-s * 0.85f, s * 0.7f);
                var d = pt + new GodotVec2(s * 0.85f, s * 0.7f);
                DrawLine(a, b, c, highlighted ? 2f : 1f);
                DrawLine(b, d, c, highlighted ? 2f : 1f);
                DrawLine(d, a, c, highlighted ? 2f : 1f);
                DrawString(font, pt + new GodotVec2(7, 3), fix.Id, HorizontalAlignment.Left, -1, highlighted ? 12 : 10, c);
            }
        }
    }

    private void DrawConflictLines(Font font)
    {
        if (_session == null)
        {
            return;
        }

        foreach (var conflict in _session.ActiveConflicts)
        {
            var p1 = WorldToScreen(conflict.First.Position);
            var p2 = WorldToScreen(conflict.Second.Position);
            Color c = conflict.Severity == ConflictSeverity.Critico ? _palette.Critical : _palette.Warning;
            DrawDashedLineSegment(p1, p2, c, conflict.Severity == ConflictSeverity.Critico ? 2.2f : 1.5f, 5f, 4f);
            var mid = (p1 + p2) * 0.5f;
            string label = conflict.IsWakeTurbulence
                ? $"WAKE {conflict.ClosestHorizontalDistance:0.0}NM"
                : $"{(conflict.Severity == ConflictSeverity.Critico ? "CA" : "PROX")} {conflict.TimeToClosestSeconds:0}s";
            DrawString(font, mid + new GodotVec2(-18, -6), label, HorizontalAlignment.Left, -1, 11, c);
        }
    }

    private void DrawFlights(Font font)
    {
        _dataBlockHitRects.Clear();
        if (_session == null)
        {
            return;
        }

        var usedLabelRects = new List<Rect2>();
        var alertFlights = _session.ActiveConflicts
            .ToDictionary(c => c.First, c => c.Severity)
            .Concat(_session.ActiveConflicts.Select(c => new KeyValuePair<Flight, ConflictSeverity>(c.Second, c.Severity)))
            .GroupBy(kv => kv.Key)
            .ToDictionary(g => g.Key, g => g.Max(x => x.Value));

        foreach (var flight in _session.Flights)
        {
            if (!flight.IsActive)
            {
                continue;
            }

            var pt = WorldToScreen(flight.Position);
            bool selected = ReferenceEquals(flight, _selected);
            bool onGround = flight.State == FlightState.EnTierraListo;
            bool hasCritical = alertFlights.TryGetValue(flight, out var sev) && sev == ConflictSeverity.Critico;
            bool hasWarn = sev == ConflictSeverity.Atencion;
            bool isEmergency = flight.InEmergency || flight.Transponder.Kind is SquawkKind.Nordo7600 or SquawkKind.Hijack7500;

            Color symbolColor = isEmergency || hasCritical
                ? _palette.Critical
                : selected
                    ? _palette.Selected
                    : onGround
                        ? new Color("#F8FAFC")
                        : hasWarn || flight.Transponder.Kind is SquawkKind.Uas7400
                            ? _palette.Warning
                            : _palette.PrimaryPhosphor;

            // Ruta completa recorrida cuando el vuelo está seleccionado (en aire)
            if (!onGround && selected && flight.PathHistory.Count >= 1)
            {
                var pathColor = _palette.Selected with { A = 0.72f };
                for (int p = 0; p < flight.PathHistory.Count - 1; p++)
                {
                    DrawLine(
                        WorldToScreen(flight.PathHistory[p].PositionNm),
                        WorldToScreen(flight.PathHistory[p + 1].PositionNm),
                        pathColor,
                        1.8f);
                }
                var lastPt = WorldToScreen(flight.PathHistory[^1].PositionNm);
                DrawLine(lastPt, pt, pathColor, 1.8f);
                var originPt = WorldToScreen(flight.PathHistory[0].PositionNm);
                DrawCircle(originPt, 4.0f, pathColor);
                DrawArc(originPt, 6.5f, 0, Mathf.Tau, 16, _palette.Selected, 1.2f);
            }

            // History dots (persistencia de fósforo)
            if (!onGround)
            {
                for (int h = 0; h < flight.HistoryTrail.Count; h++)
                {
                    float alpha = (h + 1f) / (flight.HistoryTrail.Count + 1f) * 0.45f;
                    var hPt = WorldToScreen(flight.HistoryTrail[h].PositionNm);
                    DrawCircle(hPt, 2.2f, symbolColor with { A = alpha });
                }
            }

            // Eco primario (PSR skin paint flash al cruzar el haz)
            if (!onGround && _sweepEnabled && flight.SweepFlash > 0.05 && !_reducedMotion)
            {
                DrawCircle(pt, 9f + (float)flight.SweepFlash * 6f, _palette.PrimaryPhosphor with { A = (float)flight.SweepFlash * 0.28f });
            }

            // IDENT SPI ring
            if (flight.Transponder.IsIdentActive)
            {
                DrawArc(pt, 16f, 0, Mathf.Tau, 24, _palette.Selected, 2.0f);
            }

            // J-Ring (anillo de separación 3 NM) para seleccionado o conflicto
            if (!onGround && ((_showJRings && selected) || hasCritical))
            {
                float ringPx = (float)(3.0 * PixelsPerNm());
                DrawArc(pt, ringPx, 0, Mathf.Tau, 48, symbolColor with { A = selected ? 0.35f : 0.65f }, selected ? 1.2f : 1.8f, true);
            }

            // Círculo punteado giratorio para identificar de inmediato el avión seleccionado
            if (selected)
            {
                DrawRotatingSelectionRing(pt, _palette.Selected);
            }

            // Símbolo direccional por rol/squawk
            double trueHdg = _session.Projection.MagneticToTrue(flight.HeadingDegrees);
            DrawFlightSymbol(pt, trueHdg, flight, symbolColor, selected);

            // Vector de velocidad (60 segundos)
            if (!onGround && !flight.Transponder.PsrOnly)
            {
                var vecEnd = WorldToScreen(flight.Position + SimVec2.FromHeading(trueHdg, flight.CurrentTrueAirspeedKnots / 60.0));
                DrawLine(pt, vecEnd, symbolColor with { A = 0.78f }, selected ? 2.0f : 1.3f);
            }

            // Trayectoria directa a fix o procedimiento para seleccionado
            if (!onGround && selected && flight.DirectFixPositionNm.HasValue)
            {
                DrawDashedLineSegment(pt, WorldToScreen(flight.DirectFixPositionNm.Value), _palette.Selected, 1.5f, 6f, 4f);
            }

            // Óvalo de patrón de espera (HOLD) cuando el vuelo está en espera
            if (!onGround && flight.State == FlightState.EnEspera && flight.DirectFixPositionNm.HasValue)
            {
                var holdFixPx = WorldToScreen(flight.DirectFixPositionNm.Value);
                float ovalR = Math.Max(14f, (float)(2.4 * PixelsPerNm()));
                DrawArc(holdFixPx, ovalR, 0, Mathf.Tau, 28, _palette.Warning with { A = 0.75f }, 1.4f);
                DrawString(font, holdFixPx + new GodotVec2(-14, -ovalR - 4), "HOLD", HorizontalAlignment.Left, -1, 9, _palette.Warning);
            }

            // Anillo visual de estela turbulenta (RECAT-EU) detrás de Heavy/Super en aproximación final
            if (!onGround && flight.State == FlightState.EnAproximacion &&
                flight.Performance.WakeCategory is WakeCategory.Heavy or WakeCategory.Super)
            {
                double wakeNm = flight.Performance.WakeCategory == WakeCategory.Super ? 6.0 : 5.0;
                double wakeTrueHdg = _session.Projection.MagneticToTrue(flight.HeadingDegrees + 180.0);
                var trailPt = WorldToScreen(flight.Position + SimVec2.FromHeading(wakeTrueHdg, wakeNm));
                DrawDashedLineSegment(pt, trailPt, _palette.Warning with { A = 0.50f }, 1.5f, 6f, 5f);
                DrawArc(trailPt, 6.0f, 0, Mathf.Tau, 12, _palette.Warning with { A = 0.65f }, 1.2f);
            }

            // Data Block con leader line anti-solapamiento en 8 cuadrantes
            if ((!onGround && (_showLabels || isEmergency || hasCritical)) || selected)
            {
                DrawDataBlock(font, pt, flight, symbolColor, usedLabelRects, selected);
            }

            // Insignia brillante pulsante MAYDAY sobre el eco radar
            if (flight.IsMayday)
            {
                float pulse = _reducedMotion ? 1.0f : 0.55f + 0.45f * MathF.Abs(MathF.Sin((float)Time.GetTicksMsec() * 0.007f));
                Color maydayBg = new Color(0.88f, 0.10f, 0.10f, 0.78f + pulse * 0.22f);
                Color maydayBorder = new Color(1.0f, 0.75f, 0.75f, pulse);
                string badgeText = flight.EmergencyKind switch
                {
                    EmergencyKind.EngineFailure => "MAYDAY ENG",
                    EmergencyKind.LowFuel => "MAYDAY FUEL",
                    EmergencyKind.Medical => "MAYDAY MED",
                    _ => "MAYDAY"
                };
                var badgeRect = new Rect2(pt + new GodotVec2(-40, -34), new GodotVec2(80, 16));
                DrawArc(pt, _reducedMotion ? 15f : 14f + pulse * 6f, 0, Mathf.Tau, 24, maydayBg, 2.2f);
                DrawRect(badgeRect, maydayBg);
                DrawRect(badgeRect, maydayBorder, false, 1.4f);
                DrawString(font, badgeRect.Position + new GodotVec2(4, 12), badgeText, HorizontalAlignment.Center, badgeRect.Size.X - 8, 10, Colors.White);
            }
        }
    }

    private void DrawRotatingSelectionRing(GodotVec2 pt, Color color)
    {
        // Halo interior suave para alto contraste
        DrawCircle(pt, 15.0f, color with { A = 0.18f });

        // Círculo punteado giratorio (10 segmentos de arco con huecos claros)
        const int segments = 10;
        const float outerR = 23.0f;
        float step = Mathf.Tau / segments;
        float dashArc = step * 0.56f;
        for (int i = 0; i < segments; i++)
        {
            float start = _selectionRingAngleRad + i * step;
            DrawArc(pt, outerR, start, start + dashArc, 10, color, 2.8f, true);
        }

        // 4 muescas cardinales giratorias exteriores para hacer evidente la rotación
        for (int k = 0; k < 4; k++)
        {
            float ang = _selectionRingAngleRad + k * (Mathf.Tau * 0.25f);
            var dir = new GodotVec2(Mathf.Cos(ang), Mathf.Sin(ang));
            DrawLine(pt + dir * outerR, pt + dir * (outerR + 6.0f), color, 2.4f);
        }
    }

    private void DrawFlightSymbol(GodotVec2 pt, double trueHeadingDeg, Flight flight, Color color, bool selected)
    {
        float r = selected ? 10.5f : 6.5f;
        float rad = Mathf.DegToRad((float)trueHeadingDeg);
        var fwd = new GodotVec2(Mathf.Sin(rad), -Mathf.Cos(rad));
        var right = new GodotVec2(-fwd.Y, fwd.X);

        if (flight.Transponder.PsrOnly)
        {
            // Eco crudo primario: bloque rectangular verde
            DrawRect(new Rect2(pt - new GodotVec2(4, 4), new GodotVec2(8, 8)), _palette.PrimaryPhosphor with { A = 0.4f + (float)flight.SweepFlash * 0.55f });
            return;
        }

        if (flight.Role == FlightRole.VfrTraffic)
        {
            var a = pt + fwd * r;
            var b = pt - fwd * r * 0.7f + right * r * 0.8f;
            var c = pt - fwd * r * 0.7f - right * r * 0.8f;
            DrawLine(a, b, color, 1.6f);
            DrawLine(b, c, color, 1.6f);
            DrawLine(c, a, color, 1.6f);
            return;
        }

        if (flight.Transponder.Kind == SquawkKind.Military7777)
        {
            // Doble diamante táctico militar
            DrawDiamond(pt, r + 2, color);
            DrawDiamond(pt, r - 1.5f, color);
            return;
        }

        // Chevron comercial (sólido llegada / hueco salida)
        var nose = pt + fwd * (r + 1);
        var leftWing = pt - fwd * (r * 0.7f) - right * (r * 0.8f);
        var rightWing = pt - fwd * (r * 0.7f) + right * (r * 0.8f);
        if (flight.Role == FlightRole.Arrival)
        {
            DrawColoredPolygon(new[] { nose, rightWing, leftWing }, color);
        }
        else
        {
            DrawLine(nose, rightWing, color, 1.8f);
            DrawLine(rightWing, leftWing, color, 1.8f);
            DrawLine(leftWing, nose, color, 1.8f);
        }

        if (selected || flight.InEmergency)
        {
            DrawArc(pt, r + 5f, 0, Mathf.Tau, 24, color, 1.5f);
        }
    }

    private void DrawDataBlock(Font font, GodotVec2 pt, Flight flight, Color color, List<Rect2> usedRects, bool selected)
    {
        string line1;
        string line2;
        string line3;

        if (flight.Transponder.PsrOnly)
        {
            line1 = $"{flight.Callsign} [PSR]";
            line2 = "ALT ???  NO-C";
            line3 = "NO COOP.";
        }
        else if (flight.State == FlightState.EnTierraListo)
        {
            line1 = $"{flight.Callsign} [LISTO]";
            line2 = $"RWY {flight.AssignedRunwayId ?? "---"} · SALIENTE";
            line3 = $"{flight.Performance.TypeCode} · SQWK {flight.Transponder.Code}";
        }
        else
        {
            string wake = flight.Performance.WakeCategory.ToString()[..1];
            string trend = flight.VerticalSpeedFpm > 120 ? "↑" : flight.VerticalSpeedFpm < -120 ? "↓" : "=";
            line1 = $"{flight.Callsign} [{wake}] {flight.Transponder.Code}";
            line2 = $"{flight.AltitudeFeet / 100:000}{trend}{flight.TargetAltitudeFeet / 100:000} {flight.SpeedKnots:000}";
            line3 = flight.Transponder.BadgeText ?? $"{flight.AssignedRunwayId ?? "---"} {flight.NavMode.ToString()[..Math.Min(4, flight.NavMode.ToString().Length)].ToUpperInvariant()}";
        }

        var boxSize = new GodotVec2(136, 46);
        var offsets = new[]
        {
            new GodotVec2(20, -52), new GodotVec2(20, 14),
            new GodotVec2(-156, -52), new GodotVec2(-156, 14),
            new GodotVec2(-68, -68), new GodotVec2(-68, 24),
            new GodotVec2(32, -22), new GodotVec2(-166, -22)
        };

        var chosen = offsets[0];
        foreach (var off in offsets)
        {
            var candidate = new Rect2(pt + off, boxSize);
            if (!usedRects.Any(r => r.Intersects(candidate)))
            {
                chosen = off;
                break;
            }
        }

        var rect = new Rect2(pt + chosen, boxSize);
        usedRects.Add(rect);
        _dataBlockHitRects.Add((flight, rect));

        // Leader line
        var anchor = rect.Position + new GodotVec2(chosen.X >= 0 ? 0 : boxSize.X, boxSize.Y * 0.5f);
        DrawLine(pt, anchor, color with { A = selected ? 0.95f : 0.65f }, selected ? 1.8f : 1.0f);
        DrawRect(rect, _palette.RadarBackground with { A = selected ? 0.92f : 0.80f });
        DrawRect(rect, selected ? _palette.Selected : color with { A = 0.42f }, false, selected ? 2.2f : 1.0f);

        DrawString(font, rect.Position + new GodotVec2(5, 14), line1, HorizontalAlignment.Left, -1, 12, color);
        DrawString(font, rect.Position + new GodotVec2(5, 29), line2, HorizontalAlignment.Left, -1, 12, _palette.TextPrimary);
        DrawString(font, rect.Position + new GodotVec2(5, 42), line3, HorizontalAlignment.Left, -1, 10, flight.Transponder.BadgeText != null ? _palette.Warning : _palette.TextMuted);
    }

    private void DrawVectorDragPreview(Font font, Flight flight, GodotVec2 mousePos)
    {
        if (_session == null)
        {
            return;
        }

        var origin = WorldToScreen(flight.Position);
        var targetNm = ScreenToWorld(mousePos);
        double headingMag = _session.Projection.BearingMagnetic(flight.Position, targetNm);
        double distNm = flight.Position.DistanceTo(targetNm);

        string text = $"HDG {headingMag:000}° · {distNm:0.0} NM";
        foreach (var fix in _session.Airport.Fixes)
        {
            if (WorldToScreen(_session.Projection.ToLocalNm(fix.Coordinate)).DistanceTo(mousePos) < 18f)
            {
                text = $"DCT {fix.Id}";
                break;
            }
        }

        DrawDashedLineSegment(origin, mousePos, _palette.Selected, 2.0f, 7f, 4f);
        DrawString(font, mousePos + new GodotVec2(10, -8), text, HorizontalAlignment.Left, -1, 12, _palette.Selected);
    }

    private void DrawRbl(Font font, GodotVec2 start, GodotVec2 end)
    {
        if (_session == null)
        {
            return;
        }

        var aNm = ScreenToWorld(start);
        var bNm = ScreenToWorld(end);
        double dist = aNm.DistanceTo(bNm);
        double brg = _session.Projection.BearingMagnetic(aNm, bNm);

        DrawLine(start, end, _palette.Warning, 1.6f);
        DrawCircle(start, 3.5f, _palette.Warning);
        DrawCircle(end, 3.5f, _palette.Warning);
        DrawString(font, end + new GodotVec2(10, 4), $"RBL {brg:000}° / {dist:0.1} NM", HorizontalAlignment.Left, -1, 12, _palette.Warning);
    }

    private void DrawDiamond(GodotVec2 center, float r, Color color)
    {
        var top = center + new GodotVec2(0, -r);
        var right = center + new GodotVec2(r, 0);
        var bot = center + new GodotVec2(0, r);
        var left = center + new GodotVec2(-r, 0);
        DrawLine(top, right, color, 1.6f);
        DrawLine(right, bot, color, 1.6f);
        DrawLine(bot, left, color, 1.6f);
        DrawLine(left, top, color, 1.6f);
    }

    private void DrawDashedLineSegment(GodotVec2 a, GodotVec2 b, Color color, float width, float dash, float gap)
    {
        var delta = b - a;
        float len = delta.Length();
        if (len < 1f)
        {
            return;
        }
        var dir = delta / len;
        for (float t = 0; t < len; t += dash + gap)
        {
            float end = Math.Min(t + dash, len);
            DrawLine(a + dir * t, a + dir * end, color, width);
        }
    }

    private Flight? FindFlightAt(GodotVec2 screenPos)
    {
        if (_session == null)
        {
            return null;
        }

        Flight? nearest = null;
        float best = 30f;
        foreach (var flight in _session.Flights)
        {
            if (!flight.IsActive)
            {
                continue;
            }
            float d = screenPos.DistanceTo(WorldToScreen(flight.Position));
            if (d < best)
            {
                best = d;
                nearest = flight;
            }
        }
        if (nearest != null)
        {
            return nearest;
        }

        for (int i = _dataBlockHitRects.Count - 1; i >= 0; i--)
        {
            var (flight, rect) = _dataBlockHitRects[i];
            if (flight.IsActive && rect.Grow(4f).HasPoint(screenPos))
            {
                return flight;
            }
        }
        return null;
    }

    private GodotVec2 ScopeCenter() => Size * 0.5f + _panOffset;

    private float ScopeRadiusPx()
    {
        float baseR = Math.Min(Size.X, Size.Y) * 0.44f;
        return Math.Max(120f, baseR);
    }

    private float PixelsPerNm()
    {
        double range = _session?.Airport.RadarRangeNm ?? 35.0;
        return (float)(ScopeRadiusPx() / range * _zoom);
    }

    private GodotVec2 WorldToScreen(SimVec2 nm) =>
        ScopeCenter() + new GodotVec2((float)nm.X, (float)nm.Y) * PixelsPerNm();

    private SimVec2 ScreenToWorld(GodotVec2 px)
    {
        var d = (px - ScopeCenter()) / PixelsPerNm();
        return new SimVec2(d.X, d.Y);
    }
}
