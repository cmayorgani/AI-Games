using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RailDispatch.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RailDispatch.GodotUi;

public sealed partial class RailCanvas : Control
{
    private readonly struct FxParticle
    {
        public readonly GodotVec2 Pos;
        public readonly GodotVec2 Vel;
        public readonly double Age;
        public readonly double Lifetime;
        public readonly float Radius;
        public readonly Color Color;

        public FxParticle(GodotVec2 pos, GodotVec2 vel, double age, double lifetime, float radius, Color color)
        {
            Pos = pos;
            Vel = vel;
            Age = age;
            Lifetime = lifetime;
            Radius = radius;
            Color = color;
        }
    }

    private readonly struct WarningRing
    {
        public readonly GodotVec2 Pos;
        public readonly double Age;
        public readonly double Lifetime;
        public readonly Color Color;
        public readonly float MaxRadius;

        public WarningRing(GodotVec2 pos, double age, double lifetime, Color color, float maxRadius)
        {
            Pos = pos;
            Age = age;
            Lifetime = lifetime;
            Color = color;
            MaxRadius = maxRadius;
        }
    }

    public RailSession? Session { get; set; }
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];
    public bool ReducedMotion { get; set; }
    public bool AllowInput { get; set; }

    public Action<string>? OnStatusMessage { get; set; }
    public Action<GameEventKind>? OnAudioTrigger { get; set; }
    public Action? OnWorldChanged { get; set; }

    private readonly RailVisuals _visuals = new();
    private readonly HashSet<Key> _heldKeys = new();
    private readonly List<FxParticle> _particles = new();
    private readonly List<WarningRing> _rings = new();
    private readonly Random _rng = new(42);

    private GodotVec2 _camCenter = new(800, 450);
    private float _zoom = 1.0f;
    private float _baseFitZoom = 1.0f;
    private bool _needsFit = true;
    private bool _dragging;
    private GodotVec2 _lastMousePos;
    private GodotVec2 _mouseWorld;
    private string? _hoveredJunctionId;
    private string? _hoveredSignalId;
    private string? _hoverTooltip;
    private double _animTime;
    private double _particleTimer;
    private double _shakeTime;
    private double _shakeDuration;
    private double _shakeAmp;
    private ulong _lastClickMs;
    private Font _font = ThemeDB.FallbackFont;

    public override void _Ready()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;
        Resized += () =>
        {
            if (_needsFit) FitToView();
        };
    }

    public void ClearHeldKeys() => _heldKeys.Clear();

    public void RequestFit()
    {
        _needsFit = true;
        CallDeferred(nameof(FitToView));
    }

    public void FitToView()
    {
        if (Session == null) return;
        GodotVec2 sz = Size;
        if (sz.X < 20f || sz.Y < 20f) return;

        float sx = (sz.X - 24f) / (float)Session.Network.WorldWidth;
        float sy = (sz.Y - 24f) / (float)Session.Network.WorldHeight;
        _baseFitZoom = Mathf.Clamp(Mathf.Min(sx, sy), 0.35f, 2.5f);
        _zoom = _baseFitZoom;
        _camCenter = new GodotVec2((float)Session.Network.WorldWidth * 0.5f, (float)Session.Network.WorldHeight * 0.5f);
        _needsFit = false;
        QueueRedraw();
    }

    public void TriggerShake(double amp, double duration)
    {
        if (ReducedMotion) return;
        _shakeAmp = amp;
        _shakeDuration = duration;
        _shakeTime = duration;
    }

    public void SpawnWarningRing(double wx, double wy, bool isCollision)
    {
        _rings.Add(new WarningRing(
            new GodotVec2((float)wx, (float)wy),
            0.0,
            isCollision ? 1.5 : 1.0,
            isCollision ? new Color("#EF4444") : new Color("#FACC15"),
            isCollision ? 92f : 66f));
    }

    public void HandleKeyEvent(InputEventKey ke)
    {
        if (ke.Pressed) _heldKeys.Add(ke.Keycode);
        else _heldKeys.Remove(ke.Keycode);
    }

    private GodotVec2 ScreenToWorld(GodotVec2 screenPos)
    {
        return ((screenPos - (Size * 0.5f)) / _zoom) + _camCenter;
    }

    private GodotVec2 WorldToScreen(GodotVec2 worldPos)
    {
        return ((worldPos - _camCenter) * _zoom) + (Size * 0.5f);
    }

    public override void _Process(double delta)
    {
        _animTime += delta;
        if (_shakeTime > 0) _shakeTime = Math.Max(0, _shakeTime - delta);

        // Keyboard panning
        if (AllowInput && Session != null)
        {
            GodotVec2 move = GodotVec2.Zero;
            if (_heldKeys.Contains(Key.A) || _heldKeys.Contains(Key.Left)) move.X -= 1;
            if (_heldKeys.Contains(Key.D) || _heldKeys.Contains(Key.Right)) move.X += 1;
            if (_heldKeys.Contains(Key.W) || _heldKeys.Contains(Key.Up)) move.Y -= 1;
            if (_heldKeys.Contains(Key.S) || _heldKeys.Contains(Key.Down)) move.Y += 1;
            if (move.LengthSquared() > 0)
            {
                float panSpeed = 520f / Math.Max(0.45f, _zoom);
                _camCenter += move.Normalized() * panSpeed * (float)delta;
                ClampCamera();
            }
        }

        // Particles (steam puffs / electric sparks)
        if (!ReducedMotion && Session != null && !Session.IsPaused)
        {
            _particleTimer += delta;
            if (_particleTimer >= 0.08)
            {
                _particleTimer = 0;
                EmitTrainParticles();
            }

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var pt = _particles[i];
                double na = pt.Age + delta;
                if (na >= pt.Lifetime)
                {
                    _particles.RemoveAt(i);
                }
                else
                {
                    _particles[i] = new FxParticle(pt.Pos + pt.Vel * (float)delta, pt.Vel * 0.96f, na, pt.Lifetime, pt.Radius, pt.Color);
                }
            }
        }
        else if (ReducedMotion && _particles.Count > 0)
        {
            _particles.Clear();
        }

        for (int i = _rings.Count - 1; i >= 0; i--)
        {
            var r = _rings[i];
            double na = r.Age + delta;
            if (na >= r.Lifetime) _rings.RemoveAt(i);
            else _rings[i] = new WarningRing(r.Pos, na, r.Lifetime, r.Color, r.MaxRadius);
        }

        if (_needsFit && Session != null && Size.X > 20f)
        {
            FitToView();
        }

        QueueRedraw();
    }

    private void EmitTrainParticles()
    {
        if (Session == null) return;
        foreach (var tr in Session.Trains)
        {
            if (tr.State != TrainState.Running && tr.State != TrainState.DwellingAtStation) continue;
            if (tr.Type == TrainType.Freight && tr.Speed > 8.0)
            {
                // Subtle warm diesel exhaust puff above locomotive
                GodotVec2 p = ToGodot(tr.HeadPos - tr.HeadDir * 14.0);
                GodotVec2 vel = new((float)(_rng.NextDouble() * 14 - 7), (float)(-12 - _rng.NextDouble() * 10));
                _particles.Add(new FxParticle(p, vel, 0, 1.1, 4.5f, new Color(0.88f, 0.88f, 0.90f, 0.42f)));
            }
            else if (tr.Type == TrainType.Express && tr.Speed > 85.0 && _rng.NextDouble() < 0.28)
            {
                // Pantograph electric glint spark
                GodotVec2 p = ToGodot(tr.HeadPos - tr.HeadDir * 24.0);
                GodotVec2 vel = new((float)(-tr.HeadDir.X * 26 + (_rng.NextDouble() * 18 - 9)), (float)(-tr.HeadDir.Y * 26 + (_rng.NextDouble() * 18 - 9)));
                _particles.Add(new FxParticle(p, vel, 0, 0.32, 2.6f, new Color("#7DD3FC")));
            }
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!AllowInput || Session == null) return;

        if (@event is InputEventMouseMotion mm)
        {
            _lastMousePos = mm.Position;
            if (_dragging)
            {
                _camCenter -= mm.Relative / _zoom;
                ClampCamera();
            }
            _mouseWorld = ScreenToWorld(mm.Position);
            UpdateHoverState();
            AcceptEvent();
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                ZoomAround(mb.Position, 1.12f);
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                ZoomAround(mb.Position, 1.0f / 1.12f);
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex is MouseButton.Middle or MouseButton.Right)
            {
                _dragging = mb.Pressed;
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                ulong now = Time.GetTicksMsec();
                if (now - _lastClickMs < 320 && _hoveredJunctionId == null && _hoveredSignalId == null)
                {
                    FitToView();
                    _lastClickMs = 0;
                    AcceptEvent();
                    return;
                }
                _lastClickMs = now;

                _mouseWorld = ScreenToWorld(mb.Position);
                UpdateHoverState();
                HandleLeftClick();
                AcceptEvent();
            }
        }
    }

    private void ZoomAround(GodotVec2 screenPos, float factor)
    {
        GodotVec2 before = ScreenToWorld(screenPos);
        float minZ = _baseFitZoom * 0.7f;
        float maxZ = _baseFitZoom * 2.6f;
        _zoom = Mathf.Clamp(_zoom * factor, minZ, maxZ);
        GodotVec2 after = ScreenToWorld(screenPos);
        _camCenter += before - after;
        ClampCamera();
    }

    private void ClampCamera()
    {
        if (Session == null) return;
        float w = (float)Session.Network.WorldWidth;
        float h = (float)Session.Network.WorldHeight;
        _camCenter = new GodotVec2(Mathf.Clamp(_camCenter.X, -80f, w + 80f), Mathf.Clamp(_camCenter.Y, -60f, h + 60f));
    }

    private void UpdateHoverState()
    {
        _hoveredSignalId = null;
        _hoveredJunctionId = null;
        _hoverTooltip = null;
        if (Session == null) return;

        // Check signal masts first (precise hit target)
        double bestSig = 28.0;
        foreach (var s in Session.Signals)
        {
            double d = _mouseWorld.DistanceTo(ToGodot(s.Pos));
            if (d < bestSig)
            {
                bestSig = d;
                _hoveredSignalId = s.Id;
            }
        }

        if (_hoveredSignalId != null)
        {
            var sig = Session.GetSignal(_hoveredSignalId)!;
            string mode = sig.IsAutomatic ? (sig.ManualHoldRed ? "ABS (Retención Roja)" : "ABS Automático") : "Manual";
            _hoverTooltip = $"Señal {sig.Id} [{mode}] · {sig.Aspect} — Clic para cambiar";
            MouseDefaultCursorShape = CursorShape.PointingHand;
            return;
        }

        // Check clickable junctions
        double bestJunc = 34.0;
        foreach (var n in Session.Nodes.Where(n => n.Kind == NodeKind.Junction))
        {
            double d = _mouseWorld.DistanceTo(ToGodot(n.Pos));
            if (d < bestJunc)
            {
                bestJunc = d;
                _hoveredJunctionId = n.Id;
            }
        }

        if (_hoveredJunctionId != null)
        {
            var j = Session.GetNode(_hoveredJunctionId)!;
            string activeLbl = j.OutgoingTrackIds.Count > 0
                ? Session.GetTrack(j.OutgoingTrackIds[Math.Clamp(j.ActiveBranchIndex, 0, j.OutgoingTrackIds.Count - 1)])?.Label ?? "Ramal"
                : "Ramal";
            int unlockedOut = j.OutgoingTrackIds.Count(id => Session.GetTrack(id)?.IsUnlocked == true);
            _hoverTooltip = unlockedOut > 1
                ? $"Aguja {j.Name} → {activeLbl} — Clic para cambiar vía"
                : $"Empalme {j.Name} (convergente)";
            MouseDefaultCursorShape = unlockedOut > 1 ? CursorShape.PointingHand : CursorShape.Arrow;
            return;
        }

        // Check stations tooltip
        foreach (var st in Session.Nodes.Where(n => n.Kind == NodeKind.Station))
        {
            if (_mouseWorld.DistanceTo(ToGodot(st.Pos)) < 42.0)
            {
                _hoverTooltip = $"Estación {st.Name} · Andenes: {st.Platforms} · Pasajeros: {st.WaitingPassengers}/{st.MaxPassengers}";
                MouseDefaultCursorShape = CursorShape.Arrow;
                return;
            }
        }

        // Check trains tooltip
        foreach (var tr in Session.Trains)
        {
            if (_mouseWorld.DistanceTo(ToGodot(tr.HeadPos)) < 36.0)
            {
                string stLabel = tr.State switch
                {
                    TrainState.StoppedAtSignal => "Detenido en señal",
                    TrainState.DwellingAtStation => "En andén",
                    TrainState.EmergencyStopped => "Freno de emergencia",
                    _ => $"{tr.Speed:0} km/h"
                };
                _hoverTooltip = $"{tr.Callsign} ({tr.Spec.DisplayName}) · {stLabel}";
                MouseDefaultCursorShape = CursorShape.Arrow;
                return;
            }
        }

        MouseDefaultCursorShape = CursorShape.Arrow;
    }

    private void HandleLeftClick()
    {
        if (Session == null) return;

        if (_hoveredSignalId != null)
        {
            if (Session.ToggleSignal(_hoveredSignalId))
            {
                OnAudioTrigger?.Invoke(GameEventKind.SignalToggled);
                OnWorldChanged?.Invoke();
            }
            return;
        }

        if (_hoveredJunctionId != null)
        {
            if (Session.ToggleJunction(_hoveredJunctionId))
            {
                OnAudioTrigger?.Invoke(GameEventKind.SwitchToggled);
                OnWorldChanged?.Invoke();
            }
        }
    }

    public override void _Draw()
    {
        var p = Palette;
        DrawRect(new Rect2(GodotVec2.Zero, Size), p.BgWindow, true);

        if (Session == null)
        {
            DrawString(_font, Size * 0.5f - new GodotVec2(140, 0), "Selecciona una red en el menú", HorizontalAlignment.Left, -1, 20, p.TextMuted);
            return;
        }

        GodotVec2 shake = GodotVec2.Zero;
        if (_shakeTime > 0 && _shakeDuration > 0)
        {
            float amt = (float)(_shakeAmp * (_shakeTime / _shakeDuration));
            shake = new GodotVec2((float)(Math.Sin(_animTime * 55) * amt), (float)(Math.Cos(_animTime * 61) * amt));
        }

        var xform = Transform2D.Identity.Scaled(new GodotVec2(_zoom, _zoom));
        xform.Origin = (Size * 0.5f) - (_camCenter * _zoom) + shake;
        DrawSetTransformMatrix(xform);

        var net = Session.Network;

        // 1. Cached procedural topographic terrain texture
        var tex = _visuals.GetTerrainTexture(net, p);
        DrawTextureRect(tex, new Rect2(0, 0, (float)net.WorldWidth, (float)net.WorldHeight), false);

        // Subtle world border frame
        DrawRect(new Rect2(0, 0, (float)net.WorldWidth, (float)net.WorldHeight), p.Border, false, 3.0f / _zoom);

        // 2. Locked bypass tracks (dashed construction blueprint)
        foreach (var tr in Session.Tracks.Where(t => !t.IsUnlocked))
        {
            DrawLockedTrack(tr, p);
        }

        // 3. Active tracks (ballast, sleepers, steel rails, bridges)
        foreach (var tr in Session.Tracks.Where(t => t.IsUnlocked))
        {
            DrawTrackBase(tr, p);
        }

        // 4. Highlight active branch tongues at junctions
        foreach (var node in Session.Nodes.Where(n => n.Kind == NodeKind.Junction))
        {
            DrawJunctionBranchTongue(node, p);
        }

        // 5. Stations & Portals
        foreach (var node in Session.Nodes.Where(n => n.Kind == NodeKind.Station))
        {
            DrawStation(node, p);
        }
        foreach (var node in Session.Nodes.Where(n => n.Kind == NodeKind.Portal))
        {
            DrawPortal(node, p);
        }

        // 6. Articulated multi-car trains (drawn BEFORE tunnel roofs so trains visually dive under tunnels!)
        foreach (var train in Session.Trains)
        {
            DrawTrain(train, p);
        }

        // 7. Tunnel stone masonry portals & subtle dark roof overlay
        foreach (var tr in Session.Tracks.Where(t => t.IsUnlocked && t.IsTunnel))
        {
            DrawTunnelPortals(tr, p);
        }

        // 8. Clickable junction switch pads
        foreach (var node in Session.Nodes.Where(n => n.Kind == NodeKind.Junction))
        {
            DrawJunctionPad(node, p);
        }

        // 9. Clickable signal masts with LED glow halos
        foreach (var sig in Session.Signals)
        {
            DrawSignal(sig, p);
        }

        // 10. Particles & warning rings
        foreach (var pt in _particles)
        {
            float alpha = (float)(1.0 - pt.Age / pt.Lifetime);
            Color c = pt.Color;
            c.A *= alpha;
            DrawCircle(pt.Pos, pt.Radius * (1.0f + (float)(pt.Age * 0.8)), c);
        }

        foreach (var ring in _rings)
        {
            float u = (float)(ring.Age / ring.Lifetime);
            Color c = ring.Color;
            c.A = (1.0f - u) * 0.9f;
            DrawArc(ring.Pos, 10f + ring.MaxRadius * u, 0, Mathf.Tau, 32, c, 3.5f * (1.0f - u * 0.5f));
        }

        // 11. Floating train callsign badges
        foreach (var train in Session.Trains)
        {
            DrawTrainBadge(train, p);
        }

        // Reset transform for screen-space HUD tooltip & legend
        DrawSetTransformMatrix(Transform2D.Identity);

        if (!string.IsNullOrEmpty(_hoverTooltip))
        {
            DrawTooltipPill(_hoverTooltip, p);
        }
    }

    private void DrawLockedTrack(RailTrack tr, GamePalette p)
    {
        var pts = tr.SampledPoints;
        if (pts.Count < 2) return;
        Color col = p.IsHighContrast ? new Color("#FACC15", 0.55f) : new Color("#F59E0B", 0.52f);
        for (int i = 0; i < pts.Count - 1; i += 2)
        {
            DrawLine(ToGodot(pts[i]), ToGodot(pts[Math.Min(pts.Count - 1, i + 1)]), col, 4.0f, true);
        }

        var (mid, _) = tr.SampleAtDistance(tr.TotalLength * 0.5);
        GodotVec2 m = ToGodot(mid);
        string tag = $"🔒 {tr.Label}";
        var tSize = _font.GetStringSize(tag, HorizontalAlignment.Left, -1, 13);
        DrawRect(new Rect2(m - new GodotVec2(tSize.X * 0.5f + 6, 12), new GodotVec2(tSize.X + 12, 22)), new Color(0.08f, 0.11f, 0.15f, 0.85f), true);
        DrawString(_font, m + new GodotVec2(-tSize.X * 0.5f, 4), tag, HorizontalAlignment.Left, -1, 13, new Color("#FCD34D"));
    }

    private void DrawTrackBase(RailTrack tr, GamePalette p)
    {
        var pts = tr.SampledPoints;
        if (pts.Count < 2) return;

        var godotPts = pts.Select(ToGodot).ToArray();

        // Bridge shadow & truss piers underneath bridge span
        if (tr.IsBridge)
        {
            var shadowPts = godotPts.Select(v => v + new GodotVec2(4, 7)).ToArray();
            DrawPolyline(shadowPts, new Color(0, 0, 0, 0.30f), 26f, true);

            // Deck base
            DrawPolyline(godotPts, p.BridgeSteel.Darkened(0.25f), 26f, true);
        }
        else if (!tr.IsTunnel)
        {
            // Ground embankment shadow + ballast bed
            DrawPolyline(godotPts, new Color(0, 0, 0, 0.20f), tr.IsDoubleTrack ? 22f : 18f, true);
            DrawPolyline(godotPts, p.Ballast, tr.IsDoubleTrack ? 19f : 15f, true);
        }
        else
        {
            // Subtle dashed underground alignment under mountain ridge
            for (int i = 0; i < pts.Count - 1; i += 2)
            {
                DrawLine(godotPts[i], godotPts[Math.Min(pts.Count - 1, i + 1)], new Color(p.Ballast.R, p.Ballast.G, p.Ballast.B, 0.55f), 11f, true);
            }
        }

        // Sleepers (ties) spaced every 13 world units
        if (!tr.IsTunnel)
        {
            double step = 13.0;
            for (double d = 6.0; d < tr.TotalLength - 6.0; d += step)
            {
                var (pos, tan) = tr.SampleAtDistance(d);
                Vec2 perp = tan.Perp();
                float halfW = tr.IsDoubleTrack ? 8.5f : 6.8f;
                DrawLine(
                    ToGodot(pos - perp * halfW),
                    ToGodot(pos + perp * halfW),
                    p.Sleeper,
                    2.6f,
                    false);
            }
        }

        // Steel rails (twin rails with bright gleam)
        float railAlpha = tr.IsTunnel ? 0.5f : 1.0f;
        Color railCol = new(p.RailSteel.R, p.RailSteel.G, p.RailSteel.B, railAlpha);
        Color gleamCol = new(p.RailGleam.R, p.RailGleam.G, p.RailGleam.B, railAlpha * 0.7f);

        if (tr.IsDoubleTrack)
        {
            DrawOffsetPolyline(tr, -5.0, railCol, 2.2f);
            DrawOffsetPolyline(tr, -2.0, gleamCol, 1.1f);
            DrawOffsetPolyline(tr, 2.0, railCol, 2.2f);
            DrawOffsetPolyline(tr, 5.0, gleamCol, 1.1f);
        }
        else
        {
            DrawOffsetPolyline(tr, -3.2, railCol, 2.1f);
            DrawOffsetPolyline(tr, 3.2, railCol, 2.1f);
            DrawOffsetPolyline(tr, -3.2, gleamCol, 0.9f);
        }

        // Bridge steel truss side girders & diagonal X-bracing
        if (tr.IsBridge)
        {
            DrawOffsetPolyline(tr, -12.5, p.BridgeSteel.Lightened(0.28f), 2.8f);
            DrawOffsetPolyline(tr, 12.5, p.BridgeSteel.Lightened(0.28f), 2.8f);
            double trussStep = 26.0;
            for (double d = 14.0; d < tr.TotalLength - 14.0; d += trussStep)
            {
                var (p0, t0) = tr.SampleAtDistance(d);
                var (p1, t1) = tr.SampleAtDistance(Math.Min(tr.TotalLength - 8.0, d + trussStep));
                Vec2 n0 = t0.Perp() * 12.5;
                Vec2 n1 = t1.Perp() * 12.5;
                DrawLine(ToGodot(p0 - n0), ToGodot(p1 + n1), p.BridgeSteel.Lightened(0.18f), 1.4f, true);
                DrawLine(ToGodot(p0 + n0), ToGodot(p1 - n1), p.BridgeSteel.Lightened(0.18f), 1.4f, true);
            }
        }
    }

    private void DrawOffsetPolyline(RailTrack tr, double offset, Color color, float width)
    {
        var pts = tr.SampledPoints;
        if (pts.Count < 2) return;
        var off = new GodotVec2[pts.Count];
        for (int i = 0; i < pts.Count; i++)
        {
            Vec2 tan = i < pts.Count - 1
                ? (pts[i + 1] - pts[i]).Normalized()
                : (pts[i] - pts[i - 1]).Normalized();
            Vec2 perp = tan.Perp();
            off[i] = ToGodot(pts[i] + perp * offset);
        }
        DrawPolyline(off, color, width, true);
    }

    private void DrawTunnelPortals(RailTrack tr, GamePalette p)
    {
        // Draw stone masonry arch portals near both ends of the tunnel segment
        double portalA = Math.Min(tr.TotalLength * 0.22, 95.0);
        double portalB = Math.Max(tr.TotalLength * 0.78, tr.TotalLength - 95.0);

        DrawSingleTunnelPortal(tr, portalA, p);
        DrawSingleTunnelPortal(tr, portalB, p);
    }

    private void DrawSingleTunnelPortal(RailTrack tr, double dist, GamePalette p)
    {
        var (pos, tan) = tr.SampleAtDistance(dist);
        Vec2 perp = tan.Perp();
        GodotVec2 c = ToGodot(pos);
        GodotVec2 pL = ToGodot(pos - perp * 16.0);
        GodotVec2 pR = ToGodot(pos + perp * 16.0);
        GodotVec2 capA = ToGodot(pos - perp * 19.0 - tan * 6.0);
        GodotVec2 capB = ToGodot(pos + perp * 19.0 - tan * 6.0);
        GodotVec2 capC = ToGodot(pos + perp * 19.0 + tan * 6.0);
        GodotVec2 capD = ToGodot(pos - perp * 19.0 + tan * 6.0);

        DrawColoredPolygon(new[] { capA, capB, capC, capD }, p.TunnelStone);
        DrawLine(pL, pR, new Color("#111827"), 6.0f, true);
        DrawLine(capA, capB, p.TunnelStone.Lightened(0.32f), 2.0f, true);
        DrawLine(capD, capC, p.TunnelStone.Darkened(0.32f), 2.0f, true);
        _ = c;
    }

    private void DrawJunctionBranchTongue(RailNode node, GamePalette p)
    {
        if (Session == null || node.OutgoingTrackIds.Count <= 1) return;
        int activeIdx = Math.Clamp(node.ActiveBranchIndex, 0, node.OutgoingTrackIds.Count - 1);
        var activeTrack = Session.GetTrack(node.OutgoingTrackIds[activeIdx]);
        if (activeTrack == null || !activeTrack.IsUnlocked) return;

        // Draw glowing active path tongue for first 74 units along chosen outgoing track
        var seg = new List<GodotVec2>();
        double maxLen = Math.Min(74.0, activeTrack.TotalLength);
        for (double d = 0; d <= maxLen; d += 8.0)
        {
            seg.Add(ToGodot(activeTrack.SampleAtDistance(d).Pos));
        }

        Color glow = node.Id == _hoveredJunctionId ? new Color("#FEF08A") : p.Accent;
        if (seg.Count >= 2)
        {
            DrawPolyline(seg.ToArray(), new Color(glow.R, glow.G, glow.B, 0.36f), 14f, true);
            DrawPolyline(seg.ToArray(), glow, 4.2f, true);

            // Directional chevron tip
            GodotVec2 tip = seg[seg.Count - 1];
            GodotVec2 dir = (tip - seg[seg.Count - 2]).Normalized();
            GodotVec2 side = new(-dir.Y, dir.X);
            DrawColoredPolygon(new[] { tip + dir * 8f, tip - dir * 5f + side * 7f, tip - dir * 5f - side * 7f }, glow);
        }
    }

    private void DrawJunctionPad(RailNode node, GamePalette p)
    {
        if (Session == null) return;
        GodotVec2 c = ToGodot(node.Pos);
        int unlockedOut = node.OutgoingTrackIds.Count(id => Session.GetTrack(id)?.IsUnlocked == true);
        bool hovered = node.Id == _hoveredJunctionId;

        if (unlockedOut > 1)
        {
            float pulse = ReducedMotion ? 0f : (float)(Math.Sin(_animTime * 4.5) * 2.0);
            if (hovered)
            {
                DrawCircle(c, 25f, new Color(p.Accent.R, p.Accent.G, p.Accent.B, 0.32f));
                DrawArc(c, 23f, 0, Mathf.Tau, 28, new Color("#FEF08A"), 2.5f);
            }
            else
            {
                DrawArc(c, 19f + pulse * 0.4f, 0, Mathf.Tau, 24, new Color(p.Accent.R, p.Accent.G, p.Accent.B, 0.50f), 1.8f);
            }

            DrawCircle(c, 14f, new Color("#0F172A"));
            DrawArc(c, 14f, 0, Mathf.Tau, 24, p.Accent, 2.8f);
            // Switch lever icon dots
            DrawCircle(c, 5.2f, p.Accent);
        }
        else
        {
            // Converging junction housing
            DrawCircle(c, 10f, new Color("#1E293B"));
            DrawArc(c, 10f, 0, Mathf.Tau, 20, p.RailSteel, 2.2f);
        }
    }

    private void DrawStation(RailNode node, GamePalette p)
    {
        GodotVec2 c = ToGodot(node.Pos);
        Color stColor = new(node.ColorHex);

        // Shadow & concrete platform apron
        float w = node.IsSmallStop ? 64f : 88f;
        float h = 24f;
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.5f + 3, 10), new GodotVec2(w, h)), new Color(0, 0, 0, 0.32f), true);
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.5f, 8), new GodotVec2(w, h)), p.PlatformConcrete, true);

        // Yellow safety tactile edge stripe
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.5f, 8), new GodotVec2(w, 3.5f)), new Color("#FACC15"), true);

        // Station building canopy roof
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.42f, -34), new GodotVec2(w * 0.84f, 20)), new Color(0, 0, 0, 0.28f), true);
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.44f, -36), new GodotVec2(w * 0.88f, 22)), stColor, true);
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.44f, -27), new GodotVec2(w * 0.88f, 4)), stColor.Lightened(0.32f), true);
        DrawRect(new Rect2(c + new GodotVec2(-w * 0.44f, -36), new GodotVec2(w * 0.88f, 22)), new Color(1, 1, 1, 0.45f), false, 1.5f);

        // Waiting passenger pips on platform
        int pips = Math.Min(node.WaitingPassengers, 8);
        for (int i = 0; i < pips; i++)
        {
            float px = c.X - (w * 0.40f) + (i * 9.5f);
            float py = c.Y + 21f;
            DrawCircle(new GodotVec2(px, py), 3.3f, new Color("#FEF08A"));
            DrawArc(new GodotVec2(px, py), 3.3f, 0, Mathf.Tau, 10, new Color("#0F172A"), 1.0f);
        }

        // Station name badge pill
        string label = node.Name;
        var ts = _font.GetStringSize(label, HorizontalAlignment.Left, -1, 13);
        GodotVec2 badgePos = c + new GodotVec2(-ts.X * 0.5f - 7, 36);
        DrawRect(new Rect2(badgePos, new GodotVec2(ts.X + 14, 20)), new Color(0.06f, 0.10f, 0.15f, 0.90f), true);
        DrawRect(new Rect2(badgePos, new GodotVec2(ts.X + 14, 20)), stColor, false, 1.6f);
        DrawString(_font, badgePos + new GodotVec2(7, 14), label, HorizontalAlignment.Left, -1, 13, new Color("#F8FAFC"));
    }

    private void DrawPortal(RailNode node, GamePalette p)
    {
        GodotVec2 c = ToGodot(node.Pos);
        Color col = node.IsEntryPortal ? p.Success : p.Accent;
        DrawCircle(c, 15f, new Color("#0F172A"));
        DrawArc(c, 15f, 0, Mathf.Tau, 20, col, 3.0f);

        string arrow = node.IsEntryPortal ? "▶" : "⇥";
        DrawString(_font, c + new GodotVec2(-6, 6), arrow, HorizontalAlignment.Left, -1, 16, col);

        var ts = _font.GetStringSize(node.Name, HorizontalAlignment.Left, -1, 12);
        GodotVec2 lblPos = new(
            Mathf.Clamp(c.X - ts.X * 0.5f - 4, 4, (float)(Session?.Network.WorldWidth ?? 1600) - ts.X - 12),
            c.Y - 34f);
        DrawRect(new Rect2(lblPos, new GodotVec2(ts.X + 8, 17)), new Color(0.06f, 0.09f, 0.14f, 0.85f), true);
        DrawString(_font, lblPos + new GodotVec2(4, 13), node.Name, HorizontalAlignment.Left, -1, 12, col.Lightened(0.25f));
    }

    private void DrawSignal(RailSignal sig, GamePalette p)
    {
        GodotVec2 c = ToGodot(sig.Pos);
        bool hovered = sig.Id == _hoveredSignalId;

        if (hovered)
        {
            DrawCircle(c, 24f, new Color(1, 1, 1, 0.22f));
        }

        // Steel mast pole down slightly
        DrawLine(c + new GodotVec2(0, 14), c + new GodotVec2(0, 22), new Color("#64748B"), 4.0f);
        // Dark signal housing
        Rect2 box = new(c + new GodotVec2(-8.5f, -20), new GodotVec2(17, 36));
        DrawRect(box, new Color("#0B111A"), true);
        DrawRect(box, hovered ? new Color("#FFFFFF") : (sig.IsAutomatic ? new Color("#38BDF8") : p.Border), false, hovered ? 2.2f : 1.6f);

        // 3 LED lenses
        Color redOff = new("#450A0A");
        Color yelOff = new("#422006");
        Color grnOff = new("#052E16");

        GodotVec2 rPos = c + new GodotVec2(0, -11.5f);
        GodotVec2 yPos = c + new GodotVec2(0, -2.0f);
        GodotVec2 gPos = c + new GodotVec2(0, 7.5f);

        DrawCircle(rPos, 4.2f, sig.Aspect == SignalAspect.Red ? new Color("#EF4444") : redOff);
        DrawCircle(yPos, 4.2f, sig.Aspect == SignalAspect.Yellow ? new Color("#FACC15") : yelOff);
        DrawCircle(gPos, 4.2f, sig.Aspect == SignalAspect.Green ? new Color("#22C55E") : grnOff);

        // Glowing LED halo on active aspect
        GodotVec2 activePos = sig.Aspect switch
        {
            SignalAspect.Red => rPos,
            SignalAspect.Yellow => yPos,
            _ => gPos
        };
        Color activeCol = GameTheme.GetSignalColor(sig.Aspect);
        float haloPulse = ReducedMotion ? 1.0f : (float)(0.88 + 0.12 * Math.Sin(_animTime * 6.0));
        DrawCircle(activePos, 11.5f * haloPulse, new Color(activeCol.R, activeCol.G, activeCol.B, 0.28f));
        DrawCircle(activePos, 4.6f, activeCol.Lightened(0.28f));

        // ABS indicator badge
        if (sig.IsAutomatic)
        {
            GodotVec2 ab = c + new GodotVec2(11, -21);
            DrawRect(new Rect2(ab, new GodotVec2(13, 13)), new Color("#0284C7"), true);
            DrawString(_font, ab + new GodotVec2(3, 11), "A", HorizontalAlignment.Left, -1, 10, new Color("#FFFFFF"));
        }
    }

    private void DrawTrain(TrainEntity train, GamePalette p)
    {
        var spec = train.Spec;
        var poses = train.GetCarPoses();
        Color primary = GameTheme.GetTrainColor(train.Type);
        Color accent = GameTheme.GetTrainAccent(train.Type);
        if (train.State == TrainState.Collided)
        {
            primary = new Color("#450A0A");
            accent = new Color("#F97316");
        }

        // Draw cars rear-to-front so lead locomotive overlaps cleanly on top
        for (int i = poses.Count - 1; i >= 0; i--)
        {
            var pose = poses[i];
            GodotVec2 c = ToGodot(pose.Center);
            GodotVec2 fwd = ToGodot(pose.Forward).Normalized();
            GodotVec2 side = new(-fwd.Y, fwd.X);
            float halfL = (float)spec.CarLength * 0.5f;
            float halfW = train.Type == TrainType.Freight ? 7.6f : 7.0f;

            // Ground shadow
            DrawOrientedRect(c + new GodotVec2(2.5f, 3.8f), fwd, side, halfL, halfW, new Color(0, 0, 0, 0.34f));

            // Car livery body
            Color carColor = primary;
            if (train.Type == TrainType.Freight && !pose.IsLocomotive)
            {
                carColor = (pose.CarIndex % 3) switch
                {
                    1 => new Color("#475569"), // coal hopper
                    2 => new Color("#0F766E"), // container
                    _ => new Color("#64748B")  // tanker
                };
            }

            if (pose.IsLocomotive && train.Type == TrainType.Express)
            {
                // Sleek aerodynamic nose cone
                var nose = new[]
                {
                    c + fwd * (halfL + 6f),
                    c + fwd * (halfL - 6f) + side * halfW,
                    c - fwd * halfL + side * halfW,
                    c - fwd * halfL - side * halfW,
                    c + fwd * (halfL - 6f) - side * halfW
                };
                DrawColoredPolygon(nose, carColor);
                DrawPolyline(nose.Concat(new[] { nose[0] }).ToArray(), accent, 1.3f, true);
                // Windshield
                DrawOrientedRect(c + fwd * (halfL - 3.5f), fwd, side, 4.0f, halfW * 0.72f, new Color("#0F172A"));
            }
            else
            {
                DrawOrientedRect(c, fwd, side, halfL, halfW, carColor);
                DrawOrientedRect(c, fwd, side, halfL, halfW, new Color(1, 1, 1, 0.30f), filled: false);
            }

            // Roof / stripe / window details
            if (train.Type is TrainType.Commuter or TrainType.Express)
            {
                DrawOrientedRect(c, fwd, side, halfL * 0.85f, halfW * 0.32f, accent);
                if (!pose.IsLocomotive)
                {
                    // Lit warm cabin windows along sides
                    for (float o = -halfL + 6f; o <= halfL - 6f; o += 7.5f)
                    {
                        DrawCircle(c + fwd * o + side * (halfW * 0.65f), 1.6f, new Color("#FEF08A"));
                        DrawCircle(c + fwd * o - side * (halfW * 0.65f), 1.6f, new Color("#FEF08A"));
                    }
                }
            }
            else if (pose.IsLocomotive)
            {
                // Freight diesel cab roof & hazard stripe
                DrawOrientedRect(c + fwd * 4f, fwd, side, 7f, halfW * 0.85f, accent);
            }
            else if (pose.CarIndex % 3 == 0)
            {
                // Tanker cylinder gleam
                DrawOrientedRect(c, fwd, side, halfL * 0.8f, halfW * 0.4f, new Color("#E2E8F0"));
            }

            // Lead locomotive glowing twin headlights + beam cones
            if (pose.IsLocomotive && train.State != TrainState.Collided)
            {
                GodotVec2 hL = c + fwd * (halfL + 1.5f) - side * 3.8f;
                GodotVec2 hR = c + fwd * (halfL + 1.5f) + side * 3.8f;
                Color beam = new(1.0f, 0.96f, 0.72f, p.Id == "night" ? 0.28f : 0.16f);
                DrawColoredPolygon(new[] { hL, hL + fwd * 36f - side * 9f, hL + fwd * 36f + side * 4f }, beam);
                DrawColoredPolygon(new[] { hR, hR + fwd * 36f - side * 4f, hR + fwd * 36f + side * 9f }, beam);
                DrawCircle(hL, 2.2f, new Color("#FEF9C3"));
                DrawCircle(hR, 2.2f, new Color("#FEF9C3"));
            }

            // Rear car glowing red brake tail lamps
            if (i == poses.Count - 1 && (train.Braking || train.State is TrainState.StoppedAtSignal or TrainState.EmergencyStopped or TrainState.DwellingAtStation))
            {
                GodotVec2 tL = c - fwd * halfL - side * 3.8f;
                GodotVec2 tR = c - fwd * halfL + side * 3.8f;
                DrawCircle(tL, 3.8f, new Color(1.0f, 0.2f, 0.2f, 0.35f));
                DrawCircle(tR, 3.8f, new Color(1.0f, 0.2f, 0.2f, 0.35f));
                DrawCircle(tL, 2.0f, new Color("#EF4444"));
                DrawCircle(tR, 2.0f, new Color("#EF4444"));
            }
        }
    }

    private void DrawTrainBadge(TrainEntity train, GamePalette p)
    {
        if (train.State == TrainState.Collided) return;
        GodotVec2 c = ToGodot(train.HeadPos) + new GodotVec2(0, -28);
        string status = train.State switch
        {
            TrainState.StoppedAtSignal => "ALTO",
            TrainState.EmergencyStopped => "FRENO",
            TrainState.DwellingAtStation => "ANDÉN",
            _ => $"{train.Speed:0}"
        };
        string text = $"{train.Callsign} · {status}";
        Color border = train.State switch
        {
            TrainState.StoppedAtSignal or TrainState.EmergencyStopped => p.Danger,
            TrainState.DwellingAtStation => p.Success,
            _ => GameTheme.GetTrainColor(train.Type)
        };

        var ts = _font.GetStringSize(text, HorizontalAlignment.Left, -1, 11);
        Rect2 pill = new(c + new GodotVec2(-ts.X * 0.5f - 5, -9), new GodotVec2(ts.X + 10, 17));
        DrawRect(pill, new Color(0.05f, 0.08f, 0.12f, 0.88f), true);
        DrawRect(pill, border, false, 1.5f);
        DrawString(_font, pill.Position + new GodotVec2(5, 13), text, HorizontalAlignment.Left, -1, 11, new Color("#F8FAFC"));
    }

    private void DrawOrientedRect(GodotVec2 center, GodotVec2 fwd, GodotVec2 side, float halfL, float halfW, Color col, bool filled = true)
    {
        var pts = new[]
        {
            center + fwd * halfL + side * halfW,
            center + fwd * halfL - side * halfW,
            center - fwd * halfL - side * halfW,
            center - fwd * halfL + side * halfW
        };
        if (filled) DrawColoredPolygon(pts, col);
        else DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, col, 1.2f, true);
    }

    private void DrawTooltipPill(string text, GamePalette p)
    {
        var ts = _font.GetStringSize(text, HorizontalAlignment.Left, -1, 15);
        Rect2 rect = new(new GodotVec2(14, Size.Y - 40), new GodotVec2(Math.Min(Size.X - 28, ts.X + 22), 28));
        DrawRect(rect, new Color(p.BgHeader.R, p.BgHeader.G, p.BgHeader.B, 0.94f), true);
        DrawRect(rect, p.Accent, false, 1.5f);
        DrawString(_font, rect.Position + new GodotVec2(11, 20), text, HorizontalAlignment.Left, -1, 15, p.TextPrimary);
    }

    private static GodotVec2 ToGodot(Vec2 v) => new((float)v.X, (float)v.Y);
}
