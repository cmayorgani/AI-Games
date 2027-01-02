using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MiniMetro.Simulation;
using GodotVec2 = global::Godot.Vector2;
using SimGeometry2D = MiniMetro.Simulation.Geometry2D;

namespace MiniMetro.GodotUi;

public enum CanvasTool
{
    EditLines = 0,
    AddLocomotive = 1,
    AddCarriage = 2,
    AddInterchange = 3,
    ToggleExpress = 4,
    CreativeAddStation = 5
}

public sealed partial class MetroCanvas : Control
{
    private const float StationHitRadius = 28f;
    private const float SegmentHitDistance = 16f;
    private const float MinZoom = 0.55f;
    private const float MaxZoom = 2.6f;

    public MetroSession? Session { get; set; }
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];
    public int SelectedLineId { get; set; }
    public CanvasTool ActiveTool { get; set; } = CanvasTool.EditLines;
    public StationShape CreativeNextShape { get; set; } = StationShape.Circle;
    public bool ReducedMotion { get; set; }
    public bool AllowInput { get; set; } = true;
    public bool SimulationPaused { get; set; }

    public Action<string>? OnStatusMessage { get; set; }
    public Action? OnWorldChanged { get; set; }
    public Action? OnLineConnectAudio { get; set; }
    public Action? OnLineRemoveAudio { get; set; }
    public Action? OnErrorAudio { get; set; }
    public Action? OnClickAudio { get; set; }

    // Camera state
    private float _zoom = 1.0f;
    private GodotVec2 _panOffset = GodotVec2.Zero;
    private bool _panning;
    private GodotVec2 _lastMouseScreen;

    // Hover & drag editing state
    private int _hoverStationId = -1;
    private int _hoverLineId = -1;
    private int _hoverSegmentIndex = -1;
    private int _dragFromStationId = -1;
    private int _dragInsertLineId = -1;
    private int _dragInsertSegIndex = -1;
    private GodotVec2 _dragMouseWorld;
    private bool _isDraggingLine;
    private bool _isDraggingSegmentInsert;

    private float _animTime;
    private double _lastLeftClickTime;
    private GodotVec2 _lastLeftClickPos;
    private readonly List<(GodotVec2 Pos, float Age, Color Color)> _ripples = new();

    public override void _Ready()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
    }

    public void ResetCamera()
    {
        _zoom = 1.0f;
        _panOffset = GodotVec2.Zero;
        QueueRedraw();
    }

    public void TriggerRipple(float worldX, float worldY, Color color)
    {
        if (ReducedMotion) return;
        _ripples.Add((new GodotVec2(worldX, worldY), 0f, color));
        if (_ripples.Count > 24) _ripples.RemoveAt(0);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _animTime += dt;

        for (int i = _ripples.Count - 1; i >= 0; i--)
        {
            var r = _ripples[i];
            r.Age += dt;
            if (r.Age >= 0.7f) _ripples.RemoveAt(i);
            else _ripples[i] = r;
        }

        QueueRedraw();
    }

    private float BaseScale => MathF.Min(
        MathF.Max(1f, Size.X) / CityCatalog.WorldWidth,
        MathF.Max(1f, Size.Y) / CityCatalog.WorldHeight);

    private GodotVec2 WorldToScreen(float wx, float wy)
    {
        float s = BaseScale * _zoom;
        GodotVec2 worldCenter = new(CityCatalog.WorldWidth * 0.5f, CityCatalog.WorldHeight * 0.5f);
        GodotVec2 screenCenter = Size * 0.5f;
        return screenCenter + _panOffset + ((new GodotVec2(wx, wy) - worldCenter) * s);
    }

    private GodotVec2 ScreenToWorld(GodotVec2 sp)
    {
        float s = MathF.Max(0.01f, BaseScale * _zoom);
        GodotVec2 worldCenter = new(CityCatalog.WorldWidth * 0.5f, CityCatalog.WorldHeight * 0.5f);
        GodotVec2 screenCenter = Size * 0.5f;
        return worldCenter + ((sp - screenCenter - _panOffset) / s);
    }

    private static GodotVec2[] BuildOctilinearPath(GodotVec2 a, GodotVec2 b)
    {
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float adx = MathF.Abs(dx);
        float ady = MathF.Abs(dy);

        if (adx < 4f || ady < 4f || MathF.Abs(adx - ady) < 4f)
        {
            return new[] { a, b };
        }

        // Harry Beck 45-degree + 90-degree octilinear elbow
        float diag = MathF.Min(adx, ady);
        float sx = dx >= 0f ? 1f : -1f;
        float sy = dy >= 0f ? 1f : -1f;

        if (adx > ady)
        {
            float straight = (adx - diag) * 0.5f;
            var p1 = new GodotVec2(a.X + (sx * straight), a.Y);
            var p2 = new GodotVec2(p1.X + (sx * diag), b.Y);
            return new[] { a, p1, p2, b };
        }
        else
        {
            float straight = (ady - diag) * 0.5f;
            var p1 = new GodotVec2(a.X, a.Y + (sy * straight));
            var p2 = new GodotVec2(b.X, p1.Y + (sy * diag));
            return new[] { a, p1, p2, b };
        }
    }

    private static GodotVec2[] OffsetPolyline(GodotVec2[] pts, float offset)
    {
        if (MathF.Abs(offset) < 0.01f || pts.Length < 2) return pts;
        var outPts = new GodotVec2[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            GodotVec2 dir;
            if (i == 0) dir = (pts[1] - pts[0]).Normalized();
            else if (i == pts.Length - 1) dir = (pts[^1] - pts[^2]).Normalized();
            else
            {
                var d1 = (pts[i] - pts[i - 1]).Normalized();
                var d2 = (pts[i + 1] - pts[i]).Normalized();
                var sum = d1 + d2;
                dir = sum.LengthSquared() > 0.001f ? sum.Normalized() : d1;
            }
            var normal = new GodotVec2(-dir.Y, dir.X);
            outPts[i] = pts[i] + (normal * offset);
        }
        return outPts;
    }

    private static GodotVec2 SamplePolyline(GodotVec2[] pts, float t, out GodotVec2 tangent)
    {
        tangent = GodotVec2.Right;
        if (pts.Length == 0) return GodotVec2.Zero;
        if (pts.Length == 1) return pts[0];

        float total = 0f;
        var segLens = new float[pts.Length - 1];
        for (int i = 0; i < pts.Length - 1; i++)
        {
            float len = pts[i].DistanceTo(pts[i + 1]);
            segLens[i] = len;
            total += len;
        }
        if (total < 0.01f) return pts[0];

        float target = Math.Clamp(t, 0f, 1f) * total;
        float acc = 0f;
        for (int i = 0; i < segLens.Length; i++)
        {
            if (acc + segLens[i] >= target || i == segLens.Length - 1)
            {
                float localT = segLens[i] > 0.001f ? (target - acc) / segLens[i] : 0f;
                tangent = (pts[i + 1] - pts[i]).Normalized();
                return pts[i].Lerp(pts[i + 1], Math.Clamp(localT, 0f, 1f));
            }
            acc += segLens[i];
        }
        return pts[^1];
    }

    private static string MakeCanonicalEdgeKey(int a, int b) => a < b ? $"{a}:{b}" : $"{b}:{a}";

    private Dictionary<string, List<int>> ComputeSharedEdgeMap(MetroSession session)
    {
        var map = new Dictionary<string, List<int>>();
        for (int l = 0; l < session.Lines.Count; l++)
        {
            var line = session.Lines[l];
            if (!line.Active) continue;
            for (int s = 0; s < line.SegmentCount; s++)
            {
                var (u, v) = line.GetSegment(s);
                string key = MakeCanonicalEdgeKey(u, v);
                if (!map.TryGetValue(key, out var list))
                {
                    list = new List<int>();
                    map[key] = list;
                }
                if (!list.Contains(line.Id)) list.Add(line.Id);
            }
        }
        return map;
    }

    private float GetParallelOffset(Dictionary<string, List<int>> sharedMap, int lineId, int u, int v, float scale)
    {
        string key = MakeCanonicalEdgeKey(u, v);
        if (!sharedMap.TryGetValue(key, out var list) || list.Count <= 1) return 0f;
        int idx = list.IndexOf(lineId);
        if (idx < 0) return 0f;
        float center = (list.Count - 1) * 0.5f;
        float signFlip = u > v ? -1f : 1f;
        return (idx - center) * 8.5f * MathF.Max(0.75f, scale) * signFlip;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!AllowInput || Session == null) return;

        if (@event is InputEventMouseButton mb)
        {
            var worldPos = ScreenToWorld(mb.Position);

            // Zoom with mouse wheel
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                ApplyZoomAt(mb.Position, 1.12f);
                return;
            }
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                ApplyZoomAt(mb.Position, 0.89f);
                return;
            }

            // Middle button panning
            if (mb.ButtonIndex == MouseButton.Middle)
            {
                _panning = mb.Pressed;
                _lastMouseScreen = mb.Position;
                return;
            }

            // Right button: disconnect station/segment (respecting Extreme mode)
            if (mb.ButtonIndex == MouseButton.Right && mb.Pressed)
            {
                HandleRightClick(worldPos);
                return;
            }

            // Left button press
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                double now = Time.GetTicksMsec() * 0.001;
                if (now - _lastLeftClickTime < 0.30 && mb.Position.DistanceTo(_lastLeftClickPos) < 12f)
                {
                    ResetCamera();
                    _lastLeftClickTime = 0;
                    return;
                }
                _lastLeftClickTime = now;
                _lastLeftClickPos = mb.Position;

                HandleLeftPress(worldPos);
                return;
            }

            // Left button release (complete drag connection or segment insert)
            if (mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                HandleLeftRelease(worldPos);
                return;
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_panning)
            {
                _panOffset += mm.Position - _lastMouseScreen;
                _lastMouseScreen = mm.Position;
                QueueRedraw();
                return;
            }

            var worldPos = ScreenToWorld(mm.Position);
            _dragMouseWorld = worldPos;
            UpdateHover(worldPos);
            QueueRedraw();
        }
    }

    private void ApplyZoomAt(GodotVec2 screenPos, float factor)
    {
        var worldBefore = ScreenToWorld(screenPos);
        _zoom = Math.Clamp(_zoom * factor, MinZoom, MaxZoom);
        var screenAfter = WorldToScreen(worldBefore.X, worldBefore.Y);
        _panOffset += screenPos - screenAfter;
        QueueRedraw();
    }

    private int FindStationAt(GodotVec2 worldPos)
    {
        if (Session == null) return -1;
        float bestDist = StationHitRadius;
        int bestId = -1;
        for (int i = 0; i < Session.Stations.Count; i++)
        {
            var st = Session.Stations[i];
            float d = worldPos.DistanceTo(new GodotVec2(st.X, st.Y));
            if (d <= bestDist)
            {
                bestDist = d;
                bestId = st.Id;
            }
        }
        return bestId;
    }

    private (int LineId, int SegmentIndex) FindSegmentAt(GodotVec2 worldPos)
    {
        if (Session == null) return (-1, -1);
        float bestDist = SegmentHitDistance;
        int bestLine = -1;
        int bestSeg = -1;

        for (int l = 0; l < Session.Lines.Count; l++)
        {
            var line = Session.Lines[l];
            if (!line.Active) continue;
            for (int s = 0; s < line.SegmentCount; s++)
            {
                var (u, v) = line.GetSegment(s);
                var a = Session.GetStation(u);
                var b = Session.GetStation(v);
                if (a == null || b == null) continue;
                var poly = BuildOctilinearPath(new GodotVec2(a.X, a.Y), new GodotVec2(b.X, b.Y));
                for (int k = 0; k < poly.Length - 1; k++)
                {
                    float d = SimGeometry2D.PointToSegmentDistance(
                        new Vec2f(worldPos.X, worldPos.Y),
                        new Vec2f(poly[k].X, poly[k].Y),
                        new Vec2f(poly[k + 1].X, poly[k + 1].Y));
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestLine = line.Id;
                        bestSeg = s;
                    }
                }
            }
        }
        return (bestLine, bestSeg);
    }

    private void UpdateHover(GodotVec2 worldPos)
    {
        _hoverStationId = FindStationAt(worldPos);
        if (_hoverStationId >= 0)
        {
            _hoverLineId = -1;
            _hoverSegmentIndex = -1;
        }
        else
        {
            var (lid, sidx) = FindSegmentAt(worldPos);
            _hoverLineId = lid;
            _hoverSegmentIndex = sidx;
        }
    }

    private void HandleLeftPress(GodotVec2 worldPos)
    {
        if (Session == null) return;
        int stId = FindStationAt(worldPos);

        // Creative mode: place a new station on empty land or cycle shape on existing station
        if (ActiveTool == CanvasTool.CreativeAddStation)
        {
            if (stId >= 0)
            {
                if (Session.CycleCreativeStationShape(stId))
                {
                    var st = Session.GetStation(stId);
                    OnClickAudio?.Invoke();
                    OnStatusMessage?.Invoke($"Estación #{stId} cambiada a {st?.Shape.ToSpanishName()}.");
                    OnWorldChanged?.Invoke();
                }
            }
            else
            {
                var added = Session.AddCreativeStation(worldPos.X, worldPos.Y, CreativeNextShape);
                if (added != null)
                {
                    TriggerRipple(added.X, added.Y, Palette.Accent);
                    OnLineConnectAudio?.Invoke();
                    OnStatusMessage?.Invoke($"Estación {added.Shape.ToSpanishName()} creada en modo Creativo.");
                    OnWorldChanged?.Invoke();
                }
                else if (!string.IsNullOrWhiteSpace(Session.LastError))
                {
                    OnErrorAudio?.Invoke();
                    OnStatusMessage?.Invoke(Session.LastError);
                }
            }
            QueueRedraw();
            return;
        }

        // Interchange upgrade tool
        if (ActiveTool == CanvasTool.AddInterchange)
        {
            if (stId >= 0)
            {
                if (Session.UpgradeStationToInterchange(stId))
                {
                    var st = Session.GetStation(stId)!;
                    TriggerRipple(st.X, st.Y, Palette.Success);
                    OnLineConnectAudio?.Invoke();
                    OnStatusMessage?.Invoke($"Intercambiador instalado en #{stId} (capacidad 12).");
                    ActiveTool = CanvasTool.EditLines;
                    OnWorldChanged?.Invoke();
                }
                else
                {
                    OnErrorAudio?.Invoke();
                    OnStatusMessage?.Invoke(Session.LastError);
                }
            }
            return;
        }

        // Express bypass toggle tool
        if (ActiveTool == CanvasTool.ToggleExpress)
        {
            if (stId >= 0 && Session.ToggleStationExpressBypass(stId))
            {
                var st = Session.GetStation(stId)!;
                OnClickAudio?.Invoke();
                OnStatusMessage?.Invoke(st.ExpressBypass
                    ? $"Estación #{stId}: bypass exprés ACTIVADO (trenes bala la omiten)."
                    : $"Estación #{stId}: bypass exprés desactivado.");
                OnWorldChanged?.Invoke();
            }
            else
            {
                var (segLine, _) = FindSegmentAt(worldPos);
                if (segLine >= 0 && Session.ToggleLineExpress(segLine))
                {
                    var l = Session.GetLine(segLine)!;
                    OnClickAudio?.Invoke();
                    OnStatusMessage?.Invoke($"{GameTheme.GetLineLabel(segLine)}: modo Exprés {(l.IsExpressLine ? "ACTIVADO" : "desactivado")}.");
                    OnWorldChanged?.Invoke();
                }
            }
            return;
        }

        // Add Locomotive or Carriage directly onto a clicked line segment
        if (ActiveTool == CanvasTool.AddLocomotive)
        {
            var (segLine, _) = FindSegmentAt(worldPos);
            int targetLine = segLine >= 0 ? segLine : SelectedLineId;
            if (Session.AddLocomotiveToLine(targetLine, preferShinkansen: Session.AvailableExpressTrains > 0 && Session.AvailableLocomotives == 0))
            {
                OnLineConnectAudio?.Invoke();
                OnStatusMessage?.Invoke($"Locomotora añadida a {GameTheme.GetLineLabel(targetLine)}.");
                ActiveTool = CanvasTool.EditLines;
                OnWorldChanged?.Invoke();
            }
            else
            {
                OnErrorAudio?.Invoke();
                OnStatusMessage?.Invoke(Session.LastError);
            }
            return;
        }

        if (ActiveTool == CanvasTool.AddCarriage)
        {
            var (segLine, _) = FindSegmentAt(worldPos);
            int targetLine = segLine >= 0 ? segLine : SelectedLineId;
            if (Session.AddCarriageToLine(targetLine))
            {
                OnLineConnectAudio?.Invoke();
                OnStatusMessage?.Invoke($"Vagón añadido (+6 plazas) en {GameTheme.GetLineLabel(targetLine)}.");
                ActiveTool = CanvasTool.EditLines;
                OnWorldChanged?.Invoke();
            }
            else
            {
                OnErrorAudio?.Invoke();
                OnStatusMessage?.Invoke(Session.LastError);
            }
            return;
        }

        // Default: EditLines drag from station or drag segment to insert station
        if (stId >= 0)
        {
            _isDraggingLine = true;
            _dragFromStationId = stId;
            _dragMouseWorld = worldPos;
            OnClickAudio?.Invoke();
            QueueRedraw();
            return;
        }

        var (hitLine, hitSeg) = FindSegmentAt(worldPos);
        if (hitLine >= 0 && hitSeg >= 0)
        {
            SelectedLineId = hitLine;
            if (Session.AllowsLineEditing)
            {
                _isDraggingSegmentInsert = true;
                _dragInsertLineId = hitLine;
                _dragInsertSegIndex = hitSeg;
                _dragMouseWorld = worldPos;
                OnWorldChanged?.Invoke();
            }
            else
            {
                OnStatusMessage?.Invoke("Modo Extremo: no se pueden redirigir tramos existentes.");
            }
            QueueRedraw();
        }
    }

    private void HandleLeftRelease(GodotVec2 worldPos)
    {
        if (Session == null) return;
        int targetStId = FindStationAt(worldPos);

        if (_isDraggingLine)
        {
            int fromId = _dragFromStationId;
            _isDraggingLine = false;
            _dragFromStationId = -1;

            if (targetStId >= 0 && targetStId != fromId)
            {
                if (Session.ConnectStations(SelectedLineId, fromId, targetStId))
                {
                    var target = Session.GetStation(targetStId);
                    if (target != null) TriggerRipple(target.X, target.Y, GameTheme.GetLineColor(SelectedLineId, Palette));
                    OnLineConnectAudio?.Invoke();
                    var line = Session.GetLine(SelectedLineId)!;
                    OnStatusMessage?.Invoke(line.IsLoop
                        ? $"{GameTheme.GetLineLabel(SelectedLineId)} cerrada en bucle ({line.StationIds.Count} estaciones)."
                        : $"{GameTheme.GetLineLabel(SelectedLineId)} actualizada ({line.StationIds.Count} estaciones).");
                    OnWorldChanged?.Invoke();
                }
                else if (!string.IsNullOrWhiteSpace(Session.LastError))
                {
                    OnErrorAudio?.Invoke();
                    OnStatusMessage?.Invoke(Session.LastError);
                }
            }
            QueueRedraw();
            return;
        }

        if (_isDraggingSegmentInsert)
        {
            int lineId = _dragInsertLineId;
            int segIdx = _dragInsertSegIndex;
            _isDraggingSegmentInsert = false;
            _dragInsertLineId = -1;
            _dragInsertSegIndex = -1;

            if (targetStId >= 0)
            {
                if (Session.InsertStationOnSegment(lineId, segIdx, targetStId))
                {
                    var target = Session.GetStation(targetStId);
                    if (target != null) TriggerRipple(target.X, target.Y, GameTheme.GetLineColor(lineId, Palette));
                    OnLineConnectAudio?.Invoke();
                    OnStatusMessage?.Invoke($"Estación #{targetStId} insertada en {GameTheme.GetLineLabel(lineId)}.");
                    OnWorldChanged?.Invoke();
                }
                else if (!string.IsNullOrWhiteSpace(Session.LastError))
                {
                    OnErrorAudio?.Invoke();
                    OnStatusMessage?.Invoke(Session.LastError);
                }
            }
            QueueRedraw();
        }
    }

    private void HandleRightClick(GodotVec2 worldPos)
    {
        if (Session == null) return;
        if (!Session.AllowsLineEditing)
        {
            OnErrorAudio?.Invoke();
            OnStatusMessage?.Invoke("Modo Extremo: no se pueden borrar ni redirigir líneas.");
            return;
        }

        var (hitLine, hitSeg) = FindSegmentAt(worldPos);
        if (hitLine >= 0 && hitSeg >= 0)
        {
            var line = Session.GetLine(hitLine)!;
            var (u, v) = line.GetSegment(hitSeg);
            if (Session.RemoveSegment(hitLine, u, v))
            {
                OnLineRemoveAudio?.Invoke();
                OnStatusMessage?.Invoke($"Tramo eliminado en {GameTheme.GetLineLabel(hitLine)}. Túneles reembolsados.");
                OnWorldChanged?.Invoke();
                QueueRedraw();
                return;
            }
        }

        int stId = FindStationAt(worldPos);
        if (stId >= 0 && Session.RemoveEndpoint(SelectedLineId, stId))
        {
            OnLineRemoveAudio?.Invoke();
            OnStatusMessage?.Invoke($"Extremo #{stId} desconectado de {GameTheme.GetLineLabel(SelectedLineId)}.");
            OnWorldChanged?.Invoke();
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), Palette.MapBg);

        if (Session == null)
        {
            DrawEmptyCityHint();
            return;
        }

        // 1. Cached map backdrop (water bodies + shorelines + subtle cartographic grid)
        var tex = MetroVisuals.GetBackdropTexture(Session.City, Palette);
        var topLeft = WorldToScreen(0f, 0f);
        var bottomRight = WorldToScreen(CityCatalog.WorldWidth, CityCatalog.WorldHeight);
        DrawTextureRect(tex, new Rect2(topLeft, bottomRight - topLeft), false);

        var sharedMap = ComputeSharedEdgeMap(Session);
        float scale = BaseScale * _zoom;

        // 2. Metro lines (Harry Beck octilinear 45/90 degrees with parallel offset)
        DrawMetroLines(Session, sharedMap, scale);

        // 3. Active drag preview (dashed + tunnel cost badge in green/red)
        DrawDragPreview(Session, scale);

        // 4. Ripple animations
        for (int i = 0; i < _ripples.Count; i++)
        {
            var r = _ripples[i];
            float u = r.Age / 0.7f;
            var sp = WorldToScreen(r.Pos.X, r.Pos.Y);
            float rad = (18f + (u * 42f)) * scale;
            DrawArc(sp, rad, 0f, Mathf.Tau, 32, new Color(r.Color, (1f - u) * 0.75f), MathF.Max(1.5f, 3f * scale), true);
        }

        // 5. Trains (multi-carriage + Shinkansen)
        DrawTrains(Session, sharedMap, scale);

        // 6. Stations (8 geometric shapes + overcrowd ring + interchange double halo + EXP badge + passengers)
        DrawStations(Session, scale);

        // 7. Subtle city watermark (bottom-left)
        DrawCityWatermark(Session);

        // 8. Off-screen overcrowd radar arrow
        DrawOvercrowdRadar(Session);
    }

    private void DrawCityWatermark(MetroSession session)
    {
        var font = ThemeDB.FallbackFont;
        string cityLabel = session.City.Name.ToUpperInvariant();
        string subLabel = $"{session.City.Country} · {session.Stations.Count} estaciones";
        Color mainCol = new(Palette.TextPrimary.R, Palette.TextPrimary.G, Palette.TextPrimary.B, Palette.IsDark ? 0.22f : 0.26f);
        Color subCol = new(Palette.TextMuted.R, Palette.TextMuted.G, Palette.TextMuted.B, Palette.IsDark ? 0.30f : 0.38f);
        DrawString(font, new GodotVec2(24f, Size.Y - 36f), cityLabel, HorizontalAlignment.Left, -1, 28, mainCol);
        DrawString(font, new GodotVec2(24f, Size.Y - 16f), subLabel, HorizontalAlignment.Left, -1, 14, subCol);
    }

    private void DrawRoundedPolyline(GodotVec2[] pts, Color color, float width)
    {
        if (pts.Length < 2) return;
        DrawPolyline(pts, color, width, true);
        float r = width * 0.5f;
        for (int i = 0; i < pts.Length; i++)
        {
            DrawCircle(pts[i], r, color);
        }
    }

    private void DrawEmptyCityHint()
    {
        var font = ThemeDB.FallbackFont;
        string msg = "Selecciona una ciudad y modo en el menú principal.";
        var ts = font.GetStringSize(msg, HorizontalAlignment.Center, -1, 22);
        DrawString(font, (Size - ts) * 0.5f, msg, HorizontalAlignment.Left, -1, 22, Palette.TextMuted);
    }

    private void DrawMetroLines(MetroSession session, Dictionary<string, List<int>> sharedMap, float scale)
    {
        float lineWidth = MathF.Max(5.0f, 9.5f * scale);
        bool dimOthers = _hoverLineId >= 0;

        for (int l = 0; l < session.Lines.Count; l++)
        {
            var line = session.Lines[l];
            if (!line.Active) continue;

            var color = GameTheme.GetLineColor(line.Id, Palette);
            bool isHighlighted = line.Id == SelectedLineId || line.Id == _hoverLineId;
            if (dimOthers && line.Id != _hoverLineId)
            {
                color = new Color(color, 0.28f);
            }
            else if (isHighlighted && !Palette.IsDark)
            {
                color = color.Lightened(0.05f);
            }

            float width = isHighlighted ? lineWidth * 1.18f : lineWidth;
            int segCount = line.SegmentCount;

            for (int s = 0; s < segCount; s++)
            {
                var (u, v) = line.GetSegment(s);
                var a = session.GetStation(u);
                var b = session.GetStation(v);
                if (a == null || b == null) continue;

                var sa = WorldToScreen(a.X, a.Y);
                var sb = WorldToScreen(b.X, b.Y);
                float off = GetParallelOffset(sharedMap, line.Id, u, v, scale);
                var poly = OffsetPolyline(BuildOctilinearPath(sa, sb), off);

                // Dark-mode subtle glow behind active/hovered line
                if (Palette.IsDark && isHighlighted && (!dimOthers || line.Id == _hoverLineId))
                {
                    DrawRoundedPolyline(poly, new Color(color.R, color.G, color.B, 0.22f), width + MathF.Max(8f, 12f * scale));
                }

                // Crisp casing separating overlapping lines & water crossings
                float outlineW = width + MathF.Max(2.5f, 3.6f * scale);
                DrawRoundedPolyline(poly, new Color(Palette.MapBg, 0.88f), outlineW);
                DrawRoundedPolyline(poly, color, width);

                // Express line dashed center accent
                if (line.IsExpressLine)
                {
                    DrawDashedPolyline(poly, Palette.StationFill, MathF.Max(1.6f, 2.4f * scale), 10f * scale, 8f * scale);
                }

                // Iconic Mini Metro T-cap handles at both ends of non-loop lines
                if (!line.IsLoop && poly.Length >= 2)
                {
                    if (s == 0)
                    {
                        var dir = (poly[0] - poly[1]).Normalized();
                        DrawTerminalCap(poly[0], dir, color, width, scale);
                    }
                    if (s == segCount - 1)
                    {
                        var dir = (poly[^1] - poly[^2]).Normalized();
                        DrawTerminalCap(poly[^1], dir, color, width, scale);
                    }
                }
            }
        }
    }

    private void DrawTerminalCap(GodotVec2 stationPos, GodotVec2 outDir, Color color, float lineWidth, float scale)
    {
        if (outDir.LengthSquared() < 0.001f) return;
        float dist = 24f * scale;
        float halfBar = 9.5f * scale;
        var capCenter = stationPos + (outDir * dist);
        var perp = new GodotVec2(-outDir.Y, outDir.X);
        var p1 = capCenter - (perp * halfBar);
        var p2 = capCenter + (perp * halfBar);

        DrawLine(stationPos, capCenter, new Color(Palette.MapBg, 0.85f), lineWidth + (2.5f * scale), true);
        DrawLine(stationPos, capCenter, color, lineWidth * 0.92f, true);
        DrawLine(p1, p2, new Color(Palette.MapBg, 0.90f), lineWidth + (2.5f * scale), true);
        DrawLine(p1, p2, color, MathF.Max(3.5f, lineWidth * 0.88f), true);
        DrawCircle(p1, lineWidth * 0.42f, color);
        DrawCircle(p2, lineWidth * 0.42f, color);
    }

    private void DrawDragPreview(MetroSession session, float scale)
    {
        var lineColor = GameTheme.GetLineColor(
            _isDraggingSegmentInsert ? _dragInsertLineId : SelectedLineId, Palette);

        if (_isDraggingLine && _dragFromStationId >= 0)
        {
            var fromSt = session.GetStation(_dragFromStationId);
            if (fromSt == null) return;
            var sa = WorldToScreen(fromSt.X, fromSt.Y);
            var endWorld = _hoverStationId >= 0 && _hoverStationId != _dragFromStationId
                ? session.GetStation(_hoverStationId)!.Position
                : new Vec2f(_dragMouseWorld.X, _dragMouseWorld.Y);
            var sb = WorldToScreen(endWorld.X, endWorld.Y);

            int tunnelCost = SimGeometry2D.CountWaterCrossings(fromSt.Position, endWorld, session.City.WaterRivers);
            bool affordable = session.CanAffordTunnels(tunnelCost);

            var previewColor = affordable ? lineColor : Palette.Danger;
            var poly = BuildOctilinearPath(sa, sb);
            DrawDashedPolyline(poly, previewColor, MathF.Max(3f, 6f * scale), 12f * scale, 8f * scale);

            if (tunnelCost > 0)
            {
                var mid = SamplePolyline(poly, 0.5f, out _);
                string badge = $"Túnel: {tunnelCost}";
                var badgeBg = affordable ? Palette.Success : Palette.Danger;
                DrawBadge(mid + new GodotVec2(0, -18), badge, badgeBg, new Color("#FFFFFF"));
            }
        }
        else if (_isDraggingSegmentInsert && _dragInsertLineId >= 0)
        {
            var line = session.GetLine(_dragInsertLineId);
            if (line == null || _dragInsertSegIndex < 0 || _dragInsertSegIndex >= line.SegmentCount) return;
            var (u, v) = line.GetSegment(_dragInsertSegIndex);
            var a = session.GetStation(u);
            var b = session.GetStation(v);
            if (a == null || b == null) return;

            var midWorld = _hoverStationId >= 0
                ? session.GetStation(_hoverStationId)!.Position
                : new Vec2f(_dragMouseWorld.X, _dragMouseWorld.Y);

            var sa = WorldToScreen(a.X, a.Y);
            var sm = WorldToScreen(midWorld.X, midWorld.Y);
            var sb = WorldToScreen(b.X, b.Y);

            int newCost = SimGeometry2D.CountWaterCrossings(a.Position, midWorld, session.City.WaterRivers)
                        + SimGeometry2D.CountWaterCrossings(midWorld, b.Position, session.City.WaterRivers);
            int oldCost = SimGeometry2D.CountWaterCrossings(a.Position, b.Position, session.City.WaterRivers);
            int delta = Math.Max(0, newCost - oldCost);
            bool affordable = session.CanAffordTunnels(delta);
            var c = affordable ? lineColor : Palette.Danger;

            DrawDashedPolyline(BuildOctilinearPath(sa, sm), c, MathF.Max(3f, 5f * scale), 10f * scale, 7f * scale);
            DrawDashedPolyline(BuildOctilinearPath(sm, sb), c, MathF.Max(3f, 5f * scale), 10f * scale, 7f * scale);

            if (delta > 0)
            {
                DrawBadge(sm + new GodotVec2(0, -24), $"+{delta} túnel", affordable ? Palette.Success : Palette.Danger, new Color("#FFFFFF"));
            }
        }
    }

    private void DrawTrains(MetroSession session, Dictionary<string, List<int>> sharedMap, float scale)
    {
        for (int l = 0; l < session.Lines.Count; l++)
        {
            var line = session.Lines[l];
            if (!line.Active || line.Trains.Count == 0) continue;
            var lineColor = GameTheme.GetLineColor(line.Id, Palette);

            for (int t = 0; t < line.Trains.Count; t++)
            {
                var train = line.Trains[t];
                var (u, v) = line.GetSegment(train.SegmentIndex);
                var a = session.GetStation(u);
                var b = session.GetStation(v);
                if (a == null || b == null) continue;

                var sa = WorldToScreen(a.X, a.Y);
                var sb = WorldToScreen(b.X, b.Y);
                float off = GetParallelOffset(sharedMap, line.Id, u, v, scale);
                var poly = OffsetPolyline(BuildOctilinearPath(sa, sb), off);

                float carLen = 22f * scale;
                float carWid = 12.5f * scale;
                float gap = 5f * scale;
                int totalUnits = 1 + Math.Clamp(train.Carriages, 0, 3);

                // Compute polyline length for proper carriage spacing
                float segLen = 1f;
                for (int k = 0; k < poly.Length - 1; k++) segLen += poly[k].DistanceTo(poly[k + 1]);
                float stepT = (carLen + gap) / segLen;

                int drawnPassengers = 0;
                for (int c = 0; c < totalUnits; c++)
                {
                    float sampleT = Math.Clamp(train.SegmentT - (c * stepT * train.Direction), 0.02f, 0.98f);
                    var pos = SamplePolyline(poly, sampleT, out var tangent);
                    float angle = MathF.Atan2(tangent.Y, tangent.X);
                    if (train.Direction < 0) angle += MathF.PI;

                    bool isLead = c == 0;
                    var fill = isLead && train.IsShinkansen ? Palette.ShinkansenGold : lineColor;

                    DrawSetTransform(pos, angle, GodotVec2.One);
                    var rect = new Rect2(-carLen * 0.5f, -carWid * 0.5f, carLen, carWid);
                    DrawRect(rect, fill);
                    DrawRect(rect, Palette.Ink, false, MathF.Max(1f, 1.8f * scale));

                    // Aerodynamic nose cone on Shinkansen lead locomotive
                    if (isLead && train.IsShinkansen)
                    {
                        var nose = new[]
                        {
                            new GodotVec2(carLen * 0.5f, -carWid * 0.5f),
                            new GodotVec2((carLen * 0.5f) + (8f * scale), 0f),
                            new GodotVec2(carLen * 0.5f, carWid * 0.5f)
                        };
                        DrawColoredPolygon(nose, Palette.ShinkansenGold);
                        DrawPolyline(nose, Palette.Ink, MathF.Max(1f, 1.4f * scale), true);
                    }

                    // Draw up to 6 tiny passenger pips per car
                    int perCar = Math.Min(6, Math.Max(0, train.Passengers.Count - drawnPassengers));
                    for (int p = 0; p < perCar; p++)
                    {
                        int col = p % 3;
                        int row = p / 3;
                        float px = (-carLen * 0.30f) + (col * carLen * 0.30f);
                        float py = (row == 0 ? -carWid * 0.22f : carWid * 0.22f);
                        DrawShape(train.Passengers[drawnPassengers + p], new GodotVec2(px, py), 2.5f * scale, new Color("#FFFFFF"), Palette.Ink, 0.7f);
                    }
                    drawnPassengers += perCar;
                    DrawSetTransform(GodotVec2.Zero, 0f, GodotVec2.One);
                }
            }
        }
    }

    private void DrawStations(MetroSession session, float scale)
    {
        float baseRadius = 15.5f * scale;
        var font = ThemeDB.FallbackFont;

        for (int i = 0; i < session.Stations.Count; i++)
        {
            var st = session.Stations[i];
            var pos = WorldToScreen(st.X, st.Y);
            float pop = ReducedMotion ? 1f : EaseOutBack(st.SpawnAnim);
            float r = baseRadius * pop;

            // Hover highlight halo
            if (st.Id == _hoverStationId || st.Id == _dragFromStationId)
            {
                DrawCircle(pos, r + (8f * scale), new Color(Palette.Accent, 0.28f));
            }

            // Overcrowd radial countdown ring (outer arc when timer is active)
            if (st.IsOvercrowded || st.OvercrowdTimer > 0.1f)
            {
                float frac = st.GetOvercrowdFraction(session.City.OvercrowdSeconds);
                float timerRingR = r + ((st.HasInterchange ? 21f : 17f) * scale);
                Color timerColor = frac >= 0.65f ? Palette.Danger : Palette.Warning;
                DrawArc(pos, timerRingR, -MathF.PI * 0.5f, (-MathF.PI * 0.5f) + (MathF.Tau * Math.Max(0.05f, frac)), 36, timerColor, MathF.Max(2.8f, 4.4f * scale), true);
            }

            // 3-tier rotating dashed red alert ring around stations nearing/in saturation
            var alert = st.GetAlertLevel(session.City.OvercrowdSeconds);
            if (alert != StationAlertLevel.None)
            {
                DrawStationAlertRing(pos, r, st.HasInterchange, alert, scale);
            }

            // Interchange double halo
            if (st.HasInterchange)
            {
                DrawCircle(pos, r + (8.5f * scale), new Color(Palette.MapBg, 0.85f));
                DrawCircle(pos, r + (7.5f * scale), Palette.StationFill);
                DrawArc(pos, r + (7.5f * scale), 0f, Mathf.Tau, 32, Palette.Ink, MathF.Max(2f, 3f * scale), true);
            }
            else
            {
                // Subtle outer contrast halo so stations pop cleanly over intersecting lines
                DrawCircle(pos, r + (4.0f * scale), new Color(Palette.MapBg, 0.78f));
            }

            // Main station geometric shape
            DrawShape(st.Shape, pos, r, Palette.StationFill, Palette.Ink, MathF.Max(2.6f, 4.0f * scale));

            // EXP bypass indicator badge
            if (st.ExpressBypass)
            {
                DrawBadge(pos + new GodotVec2(0, -r - (14f * scale)), "EXP", Palette.ShinkansenGold, new Color("#1F242D"));
            }

            // Waiting passengers row next to station
            if (st.Passengers.Count > 0)
            {
                int maxCols = 6;
                float pSize = 5.4f * scale;
                float spacing = 12.5f * scale;
                GodotVec2 origin = pos + new GodotVec2(r + (12f * scale), -r * 0.55f);
                for (int p = 0; p < st.Passengers.Count; p++)
                {
                    int col = p % maxCols;
                    int row = p / maxCols;
                    var pp = origin + new GodotVec2(col * spacing, row * spacing);
                    Color pFill = st.IsOvercrowded ? Palette.Danger : Palette.Ink;
                    DrawShape(st.Passengers[p], pp, pSize, pFill, Palette.MapBg, 0.8f);
                }
            }

            // Small capacity label for interchange or overcrowded
            if (st.HasInterchange || st.IsOvercrowded)
            {
                string countTxt = $"{st.Passengers.Count}/{st.Capacity}";
                int fs = Math.Max(10, (int)(11 * scale));
                DrawString(font, pos + new GodotVec2(-14f * scale, r + (16f * scale)), countTxt, HorizontalAlignment.Left, -1, fs, st.IsOvercrowded ? Palette.Danger : Palette.TextMuted);
            }
        }
    }

    private void DrawStationAlertRing(GodotVec2 pos, float stationRadius, bool hasInterchange, StationAlertLevel alert, float scale)
    {
        float baseR = stationRadius + ((hasInterchange ? 13.5f : 9.5f) * scale);
        Color red = Palette.IsDark ? new Color("#FF3B3B") : new Color("#EF4444");

        if (ReducedMotion)
        {
            // Accessible static fallback differentiating levels by thickness and opacity
            float staticAlpha = alert switch
            {
                StationAlertLevel.WarningSpin => 0.72f,
                StationAlertLevel.EscalatingMediumBlink => 0.88f,
                _ => 1.0f
            };
            float staticW = alert switch
            {
                StationAlertLevel.WarningSpin => MathF.Max(2.2f, 2.8f * scale),
                StationAlertLevel.EscalatingMediumBlink => MathF.Max(2.8f, 3.6f * scale),
                _ => MathF.Max(3.6f, 4.6f * scale)
            };
            if (alert == StationAlertLevel.CriticalIntenseBlink)
            {
                DrawCircle(pos, baseR + (5f * scale), new Color(red.R, red.G, red.B, 0.22f));
            }
            DrawDashedSpinningRing(pos, baseR, 0f, 12, 0.56f, new Color(red.R, red.G, red.B, staticAlpha), staticW);
            return;
        }

        switch (alert)
        {
            case StationAlertLevel.WarningSpin:
            {
                // Level 1: gently spinning dashed red ring, steady opacity (no blink)
                float angle = _animTime * 1.4f;
                float w = MathF.Max(2.2f, 2.8f * scale);
                DrawDashedSpinningRing(pos, baseR, angle, 12, 0.55f, new Color(red.R, red.G, red.B, 0.88f), w);
                break;
            }

            case StationAlertLevel.EscalatingMediumBlink:
            {
                // Level 2: faster spin + medium blink (3.2 Hz) + soft halo
                float angle = _animTime * 2.6f;
                float wave = 0.5f + (0.5f * MathF.Sin(_animTime * MathF.Tau * 3.2f));
                float alpha = 0.30f + (0.70f * wave);
                float r = baseR * (0.95f + (0.10f * wave));
                float w = MathF.Max(2.8f, 3.5f * scale);
                DrawCircle(pos, r + (4f * scale), new Color(red.R, red.G, red.B, 0.14f * wave));
                DrawDashedSpinningRing(pos, r, angle, 12, 0.56f, new Color(red.R, red.G, red.B, alpha), w);
                break;
            }

            case StationAlertLevel.CriticalIntenseBlink:
            {
                // Level 3: fast spin + intense rapid blink (7.5 Hz) + strong pulsing halo + counter-rotating outer ring
                float angle = _animTime * 4.6f;
                float wave = 0.5f + (0.5f * MathF.Sin(_animTime * MathF.Tau * 7.5f));
                float alpha = 0.15f + (0.85f * wave);
                float r = baseR * (0.91f + (0.18f * wave));
                float w = MathF.Max(3.6f, 4.6f * scale);
                DrawCircle(pos, r + (7f * scale), new Color(red.R, red.G, red.B, 0.30f * wave));
                DrawDashedSpinningRing(pos, r, angle, 12, 0.58f, new Color(red.R, red.G, red.B, alpha), w);
                DrawDashedSpinningRing(pos, r + (6.5f * scale), -angle * 0.75f, 8, 0.42f, new Color(red.R, red.G, red.B, 0.20f + (0.75f * wave)), MathF.Max(1.6f, 2.2f * scale));
                break;
            }
        }
    }

    private void DrawDashedSpinningRing(GodotVec2 center, float radius, float startAngle, int dashCount, float dashDuty, Color color, float width)
    {
        float step = Mathf.Tau / dashCount;
        float arcLen = step * Math.Clamp(dashDuty, 0.15f, 0.85f);
        for (int i = 0; i < dashCount; i++)
        {
            float a0 = startAngle + (i * step);
            DrawArc(center, radius, a0, a0 + arcLen, 6, color, width, true);
        }
    }

    private void DrawOvercrowdRadar(MetroSession session)
    {
        var vpRect = new Rect2(GodotVec2.Zero, Size).Grow(-28f);
        for (int i = 0; i < session.Stations.Count; i++)
        {
            var st = session.Stations[i];
            if (!st.IsOvercrowded) continue;
            var sp = WorldToScreen(st.X, st.Y);
            if (vpRect.HasPoint(sp)) continue;

            // Clamp indicator to edge pointing toward overcrowded station
            var center = Size * 0.5f;
            var dir = (sp - center).Normalized();
            var edge = center + (dir * (MathF.Min(Size.X, Size.Y) * 0.43f));
            edge.X = Math.Clamp(edge.X, 34f, Size.X - 34f);
            edge.Y = Math.Clamp(edge.Y, 34f, Size.Y - 34f);

            float angle = MathF.Atan2(dir.Y, dir.X);
            DrawSetTransform(edge, angle, GodotVec2.One);
            var arrow = new[]
            {
                new GodotVec2(14f, 0f),
                new GodotVec2(-10f, -9f),
                new GodotVec2(-6f, 0f),
                new GodotVec2(-10f, 9f)
            };
            DrawColoredPolygon(arrow, Palette.Danger);
            DrawSetTransform(GodotVec2.Zero, 0f, GodotVec2.One);
        }
    }

    private void DrawBadge(GodotVec2 center, string text, Color bg, Color fg)
    {
        var font = ThemeDB.FallbackFont;
        const int fs = 12;
        var ts = font.GetStringSize(text, HorizontalAlignment.Left, -1, fs);
        var rect = new Rect2(center.X - (ts.X * 0.5f) - 6f, center.Y - 10f, ts.X + 12f, 20f);
        DrawRect(rect, bg);
        DrawRect(rect, Palette.Ink, false, 1f);
        DrawString(font, new GodotVec2(rect.Position.X + 6f, rect.Position.Y + 14f), text, HorizontalAlignment.Left, -1, fs, fg);
    }

    private void DrawDashedPolyline(GodotVec2[] pts, Color color, float width, float dashLen, float gapLen)
    {
        for (int i = 0; i < pts.Length - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            float len = a.DistanceTo(b);
            if (len < 1f) continue;
            var dir = (b - a) / len;
            float dist = 0f;
            while (dist < len)
            {
                float end = MathF.Min(dist + dashLen, len);
                DrawLine(a + (dir * dist), a + (dir * end), color, width, true);
                dist = end + gapLen;
            }
        }
    }

    private void DrawShape(StationShape shape, GodotVec2 c, float r, Color fill, Color stroke, float strokeW)
    {
        switch (shape)
        {
            case StationShape.Circle:
                DrawCircle(c, r, fill);
                DrawArc(c, r, 0f, Mathf.Tau, 28, stroke, strokeW, true);
                break;

            case StationShape.Triangle:
                DrawPolygonShape(c, r * 1.18f, 3, -MathF.PI * 0.5f, fill, stroke, strokeW);
                break;

            case StationShape.Square:
            {
                float s = r * 0.92f;
                var rect = new Rect2(c.X - s, c.Y - s, s * 2f, s * 2f);
                DrawRect(rect, fill);
                DrawRect(rect, stroke, false, strokeW);
                break;
            }

            case StationShape.Diamond:
                DrawPolygonShape(c, r * 1.15f, 4, 0f, fill, stroke, strokeW);
                break;

            case StationShape.Pentagon:
                DrawPolygonShape(c, r * 1.12f, 5, -MathF.PI * 0.5f, fill, stroke, strokeW);
                break;

            case StationShape.Star:
            {
                var pts = new GodotVec2[10];
                for (int i = 0; i < 10; i++)
                {
                    float ang = (-MathF.PI * 0.5f) + (i * Mathf.Tau / 10f);
                    float rad = i % 2 == 0 ? r * 1.2f : r * 0.54f;
                    pts[i] = c + new GodotVec2(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad);
                }
                DrawColoredPolygon(pts, fill);
                var closed = pts.Concat(new[] { pts[0] }).ToArray();
                DrawPolyline(closed, stroke, strokeW, true);
                break;
            }

            case StationShape.Cross:
            {
                float arm = r * 1.05f;
                float t = r * 0.40f;
                var pts = new[]
                {
                    c + new GodotVec2(-t, -arm), c + new GodotVec2(t, -arm),
                    c + new GodotVec2(t, -t), c + new GodotVec2(arm, -t),
                    c + new GodotVec2(arm, t), c + new GodotVec2(t, t),
                    c + new GodotVec2(t, arm), c + new GodotVec2(-t, arm),
                    c + new GodotVec2(-t, t), c + new GodotVec2(-arm, t),
                    c + new GodotVec2(-arm, -t), c + new GodotVec2(-t, -t)
                };
                DrawColoredPolygon(pts, fill);
                var closed = pts.Concat(new[] { pts[0] }).ToArray();
                DrawPolyline(closed, stroke, strokeW, true);
                break;
            }

            case StationShape.Gem:
            {
                var pts = new[]
                {
                    c + new GodotVec2(-r * 0.62f, -r * 0.90f),
                    c + new GodotVec2(r * 0.62f, -r * 0.90f),
                    c + new GodotVec2(r * 1.10f, -r * 0.15f),
                    c + new GodotVec2(0f, r * 1.12f),
                    c + new GodotVec2(-r * 1.10f, -r * 0.15f)
                };
                DrawColoredPolygon(pts, fill);
                var closed = pts.Concat(new[] { pts[0] }).ToArray();
                DrawPolyline(closed, stroke, strokeW, true);
                break;
            }
        }
    }

    private void DrawPolygonShape(GodotVec2 c, float r, int sides, float startAngle, Color fill, Color stroke, float strokeW)
    {
        var pts = new GodotVec2[sides];
        for (int i = 0; i < sides; i++)
        {
            float ang = startAngle + (i * Mathf.Tau / sides);
            pts[i] = c + new GodotVec2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
        }
        DrawColoredPolygon(pts, fill);
        var closed = pts.Concat(new[] { pts[0] }).ToArray();
        DrawPolyline(closed, stroke, strokeW, true);
    }

    private static float EaseOutBack(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + (c3 * u * u * u) + (c1 * u * u);
    }
}
