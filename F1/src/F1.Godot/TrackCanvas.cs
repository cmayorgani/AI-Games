using System;
using System.Collections.Generic;
using F1.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Lienzo principal de F1 con 4 vistas intercambiables (tecla V):
/// 1) Arcade3D (defecto): vista trasera pseudo-3D estilo Super Monaco GP / OutRun.
/// 2) TopDown2DRacing: vista cenital nítida estilo Ultimate Racing 2D / GeneRally con look-ahead,
///    encuadre dinámico 2P, marcas de neumático, estela de rebufo y coche fantasma.
/// 3) Arcade2D: vista cenital arcade cercana (~10.5 px/m) con monoplazas grandes y pianos nítidos.
/// 4) MapaCircuito: panorámica completa del trazado con los 20 coches.
/// </summary>
public partial class TrackCanvas : Control
{
    private const int RoadSegments = 110;
    private const float SegmentStepM = 4.5f;
    private const float Close2DPixelsPerMeter = 10.5f;
    private const float TopDown2DRacingPixelsPerMeter = 7.4f;
    private const int MaxSkidSegments = 900;

    private struct SkidSegment
    {
        public Vec2 From;
        public Vec2 To;
        public float Intensity;
    }

    private struct ProjectedStrip
    {
        public float ScreenY;
        public float CenterX;
        public float HalfRoadW;
        public float Scale;
        public double DistM;
        public double NormalizedT;
        public double Curvature;
        public bool InDrs;
        public bool IsStartFinish;
        public bool IsPitWindow;
    }

    private struct SkyTheme
    {
        public Color SkyTop;
        public Color SkyBottom;
        public Color HorizonAccent;
        public Color GrassA;
        public Color GrassB;
        public Color HillA;
        public Color HillB;
        public bool IsNight;
        public bool HasBuildings;
        public bool HasWater;
    }

    private F1Session? _session;
    private F1Palette _palette = GameTheme.BroadcastTv;
    private CarState? _focusedCar;
    private Font _font = ThemeDB.FallbackFont;
    private float _dashAngle;
    private float _rainPhase;
    private float _wheelPhase;
    private float _speedLinePhase;
    private float _blinkTimer;
    private float _zoom = 1.0f;
    private float _dynamic2PZoom = 1.0f;
    private float _skyParallax;
    private GodotVec2 _camCenter;
    private float _basePixelsPerMeter = 1.0f;
    private GodotVec2[] _rainSeeds = Array.Empty<GodotVec2>();
    private readonly ProjectedStrip[] _strips = new ProjectedStrip[RoadSegments];
    private readonly List<SkidSegment> _skidMarks = new(MaxSkidSegments);
    private readonly Dictionary<string, (Vec2 RearLeft, Vec2 RearRight)> _lastRearTirePos = new();

    public bool ShowRacingLine { get; set; } = true;
    public CameraViewMode CameraMode { get; set; } = CameraViewMode.Arcade3D;
    public bool ReducedMotion { get; set; }
    public float CameraZoom => _zoom;

    public event Action<CarState>? CarSelected;
    public event Action<float>? ZoomChanged;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;
        ClipContents = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var rng = new Random(1337);
        _rainSeeds = new GodotVec2[90];
        for (int i = 0; i < _rainSeeds.Length; i++)
        {
            _rainSeeds[i] = new GodotVec2((float)rng.NextDouble(), (float)rng.NextDouble());
        }
    }

    public void AttachSession(F1Session? session)
    {
        _session = session;
        _focusedCar = session?.PlayerCar;
        _zoom = 1.0f;
        _dynamic2PZoom = 1.0f;
        _skyParallax = 0.0f;
        _skidMarks.Clear();
        _lastRearTirePos.Clear();
        RecomputeBaseScale();
        QueueRedraw();
    }

    public void ApplyPalette(F1Palette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void SetFocusedCar(CarState? car)
    {
        _focusedCar = car;
        QueueRedraw();
    }

    public void SetCameraMode(CameraViewMode mode)
    {
        CameraMode = mode;
        _zoom = 1.0f;
        _dynamic2PZoom = 1.0f;
        RecomputeBaseScale();
        QueueRedraw();
    }

    public void ResetCameraZoom()
    {
        _zoom = 1.0f;
        ZoomChanged?.Invoke(_zoom);
        QueueRedraw();
    }

    public void AdjustZoom(float factor)
    {
        float minZ = CameraMode is CameraViewMode.Arcade2D or CameraViewMode.TopDown2DRacing ? 0.35f : 0.4f;
        float maxZ = CameraMode is CameraViewMode.Arcade2D or CameraViewMode.TopDown2DRacing ? 2.2f : 3.0f;
        _zoom = Mathf.Clamp(_zoom * factor, minZ, maxZ);
        ZoomChanged?.Invoke(_zoom);
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
        {
            RecomputeBaseScale();
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        float dt = (float)delta;
        if (!ReducedMotion)
        {
            _dashAngle = (_dashAngle + dt * 1.4f) % Mathf.Tau;
            _rainPhase = (_rainPhase + dt * 1.35f) % 1.0f;
            _wheelPhase = (_wheelPhase + dt * (float)(_session.PlayerCar.SpeedKmh * 0.09)) % 1.0f;
            _speedLinePhase = (_speedLinePhase + dt * 2.8f) % 1.0f;
            _blinkTimer = (_blinkTimer + dt) % 1.0f;

            var pProj = _session.Spline.ProjectPoint(_session.PlayerCar.Position);
            _skyParallax += (float)(pProj.Curvature * _session.PlayerCar.SpeedKmh * dt * 1.15);
            if (_skyParallax > 2000f || _skyParallax < -2000f)
            {
                _skyParallax %= 2000f;
            }
        }

        RecordSkidMarks();
        UpdateCameraTarget(dt);
        QueueRedraw();
    }

    private void RecordSkidMarks()
    {
        if (_session == null || !_session.LightsOut || _session.Paused)
        {
            return;
        }

        const double rearAxleOffsetM = -1.65;
        const double rearHalfTrackM = 0.92;
        for (int i = 0; i < _session.Cars.Count; i++)
        {
            var car = _session.Cars[i];
            if (car.InPitLane || car.PitTimer > 0.0)
            {
                _lastRearTirePos.Remove(car.Code);
                continue;
            }

            var fwd = Vec2.FromAngle(car.HeadingRad);
            var right = fwd.PerpRight;
            var rl = car.Position + fwd * rearAxleOffsetM - right * rearHalfTrackM;
            var rr = car.Position + fwd * rearAxleOffsetM + right * rearHalfTrackM;

            bool isSkidding = car.SpeedKmh > 48.0 && (car.SlipAngleDeg > 6.5 || (car.Brake > 0.58 && car.SpeedKmh > 70.0));
            if (isSkidding && _lastRearTirePos.TryGetValue(car.Code, out var prev))
            {
                double distSq = rl.DistanceSquaredTo(prev.RearLeft);
                if (distSq > 0.25 && distSq < 180.0)
                {
                    float intensity = Mathf.Clamp((float)(car.SlipAngleDeg / 22.0 + car.Brake * 0.45), 0.18f, 0.56f);
                    AddSkidSegment(prev.RearLeft, rl, intensity);
                    AddSkidSegment(prev.RearRight, rr, intensity);
                }
            }

            _lastRearTirePos[car.Code] = (rl, rr);
        }
    }

    private void AddSkidSegment(Vec2 from, Vec2 to, float intensity)
    {
        if (_skidMarks.Count >= MaxSkidSegments)
        {
            _skidMarks.RemoveAt(0);
        }
        _skidMarks.Add(new SkidSegment { From = from, To = to, Intensity = intensity });
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_session == null)
        {
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                AdjustZoom(1.12f);
                AcceptEvent();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                AdjustZoom(1.0f / 1.12f);
                AcceptEvent();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.DoubleClick)
                {
                    ResetCameraZoom();
                    AcceptEvent();
                    return;
                }

                if (CameraMode != CameraViewMode.Arcade3D)
                {
                    var picked = PickCarAtScreen(mb.Position);
                    if (picked != null)
                    {
                        _focusedCar = picked;
                        CarSelected?.Invoke(picked);
                        AcceptEvent();
                    }
                }
            }
        }
    }

    private CarState? PickCarAtScreen(GodotVec2 screenPos)
    {
        if (_session == null) return null;
        CarState? best = null;
        float bestDist = CameraMode is CameraViewMode.Arcade2D or CameraViewMode.TopDown2DRacing ? 42f : 26f;
        for (int i = 0; i < _session.Cars.Count; i++)
        {
            var car = _session.Cars[i];
            var p = WorldToScreen(car.Position);
            float d = p.DistanceTo(screenPos);
            if (d < bestDist)
            {
                bestDist = d;
                best = car;
            }
        }
        return best;
    }

    private void RecomputeBaseScale()
    {
        if (_session == null || Size.X < 10f || Size.Y < 10f)
        {
            _basePixelsPerMeter = 1.0f;
            return;
        }

        var (min, max) = _session.Spline.ComputeBounds();
        float trackW = Math.Max(100f, (float)(max.X - min.X) + 120f);
        float trackH = Math.Max(100f, (float)(max.Y - min.Y) + 120f);
        float sx = (Size.X - 48f) / trackW;
        float sy = (Size.Y - 48f) / trackH;
        _basePixelsPerMeter = Math.Clamp(Math.Min(sx, sy), 0.12f, 4.0f);
        _camCenter = new GodotVec2((float)(min.X + max.X) * 0.5f, (float)(min.Y + max.Y) * 0.5f);
    }

    private void UpdateCameraTarget(float dt)
    {
        if (_session == null) return;
        var (min, max) = _session.Spline.ComputeBounds();
        var fullCenter = new GodotVec2((float)(min.X + max.X) * 0.5f, (float)(min.Y + max.Y) * 0.5f);
        var focusCar = _focusedCar ?? _session.PlayerCar;

        GodotVec2 desired;
        float desired2PZoom = 1.0f;

        if (CameraMode == CameraViewMode.TopDown2DRacing)
        {
            if (_session.Local2PEnabled && _session.Player2Car != null)
            {
                var p1 = _session.PlayerCar;
                var p2 = _session.Player2Car;
                var midX = (float)(p1.Position.X + p2.Position.X) * 0.5f;
                var midY = (float)(p1.Position.Y + p2.Position.Y) * 0.5f;
                var avgVx = (float)(p1.Velocity.X + p2.Velocity.X) * 0.5f;
                var avgVy = (float)(p1.Velocity.Y + p2.Velocity.Y) * 0.5f;
                var lookAhead = new GodotVec2(avgVx * 0.34f, avgVy * 0.34f);
                if (lookAhead.Length() > 70f) lookAhead = lookAhead.Normalized() * 70f;
                desired = new GodotVec2(midX, midY) + lookAhead;

                float spanX = Math.Abs((float)(p1.Position.X - p2.Position.X)) + 165f;
                float spanY = Math.Abs((float)(p1.Position.Y - p2.Position.Y)) + 145f;
                float fitPpmX = Math.Max(80f, Size.X - 80f) / Math.Max(120f, spanX);
                float fitPpmY = Math.Max(80f, Size.Y - 80f) / Math.Max(120f, spanY);
                float fitZoom = Math.Min(fitPpmX, fitPpmY) / TopDown2DRacingPixelsPerMeter;
                desired2PZoom = Mathf.Clamp(fitZoom, 0.24f, 1.15f);
            }
            else
            {
                // Look-ahead suave anticipando el vector de velocidad del coche
                var velLook = new GodotVec2((float)focusCar.Velocity.X * 0.44f, (float)focusCar.Velocity.Y * 0.44f);
                if (velLook.Length() > 95f) velLook = velLook.Normalized() * 95f;
                desired = new GodotVec2((float)focusCar.Position.X, (float)focusCar.Position.Y) + velLook;
            }
        }
        else if (CameraMode == CameraViewMode.Arcade2D)
        {
            desired = new GodotVec2((float)focusCar.Position.X, (float)focusCar.Position.Y);
        }
        else
        {
            desired = fullCenter;
        }

        float lerp = ReducedMotion ? 1.0f : Mathf.Clamp(dt * 7.5f, 0.0f, 1.0f);
        _camCenter = _camCenter.Lerp(desired, lerp);
        _dynamic2PZoom = Mathf.Lerp(_dynamic2PZoom, desired2PZoom, ReducedMotion ? 1.0f : Mathf.Clamp(dt * 5.0f, 0.0f, 1.0f));
    }

    private float PixelsPerMeter => CameraMode switch
    {
        CameraViewMode.TopDown2DRacing => TopDown2DRacingPixelsPerMeter * _dynamic2PZoom * _zoom,
        CameraViewMode.Arcade2D => Close2DPixelsPerMeter * _zoom,
        _ => _basePixelsPerMeter * _zoom
    };

    private GodotVec2 WorldToScreen(Vec2 world)
    {
        float ppm = PixelsPerMeter;
        return new GodotVec2(
            Size.X * 0.5f + ((float)world.X - _camCenter.X) * ppm,
            Size.Y * 0.5f + ((float)world.Y - _camCenter.Y) * ppm);
    }

    public override void _Draw()
    {
        if (_session == null)
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Grass, true);
            DrawString(_font, Size * 0.5f - new GodotVec2(150, 0), "Selecciona un circuito y pulsa INICIAR", HorizontalAlignment.Left, -1, 18, _palette.TextMuted);
            return;
        }

        switch (CameraMode)
        {
            case CameraViewMode.Arcade3D:
                DrawArcade3D(_session);
                break;
            case CameraViewMode.TopDown2DRacing:
                DrawTopDown(_session, isCloseArcade: true, is2DRacingStyle: true);
                break;
            case CameraViewMode.Arcade2D:
                DrawTopDown(_session, isCloseArcade: true, is2DRacingStyle: false);
                break;
            default:
                DrawTopDown(_session, isCloseArcade: false, is2DRacingStyle: false);
                break;
        }

        // Elementos comunes: lluvia, semáforo de salida, bandera y minimapa
        if (_session.Wetness > 0.15 && !ReducedMotion)
        {
            DrawRainStreaks((float)_session.Wetness);
        }

        if (!_session.LightsOut)
        {
            DrawStartLights(_session.RedLightsCount);
        }

        if (_session.Flag != RaceFlag.Green)
        {
            DrawFlagBadge(_session.Flag);
        }

        if (CameraMode != CameraViewMode.MapaCircuito)
        {
            DrawMinimap(_session);
        }
    }

    // =========================================================================
    // MODO 1: ARCADE 3D (Pseudo-3D rear view estilo Super Monaco GP / OutRun)
    // =========================================================================
    private SkyTheme ResolveSkyTheme(string circuitId)
    {
        if (_palette.Id == F1PaletteId.HighContrast)
        {
            return new SkyTheme
            {
                SkyTop = new Color("#000000"),
                SkyBottom = new Color("#111827"),
                HorizonAccent = new Color("#FACC15"),
                GrassA = new Color("#0A0A0A"),
                GrassB = new Color("#1A1A1A"),
                HillA = new Color("#18181B"),
                HillB = new Color("#27272A"),
                IsNight = true,
                HasBuildings = true
            };
        }

        if (_palette.Id == F1PaletteId.PitWallP31)
        {
            return new SkyTheme
            {
                SkyTop = new Color("#020A05"),
                SkyBottom = new Color("#0A2414"),
                HorizonAccent = new Color("#4ADE80"),
                GrassA = new Color("#06170C"),
                GrassB = new Color("#0B2614"),
                HillA = new Color("#072010"),
                HillB = new Color("#0E321A"),
                IsNight = true,
                HasBuildings = true
            };
        }

        return circuitId switch
        {
            "singapore" or "lasvegas" => new SkyTheme
            {
                SkyTop = new Color("#050918"),
                SkyBottom = new Color("#1A2348"),
                HorizonAccent = new Color("#38BDF8"),
                GrassA = new Color("#121A24"),
                GrassB = new Color("#1A2532"),
                HillA = new Color("#0E1529"),
                HillB = new Color("#182240"),
                IsNight = true,
                HasBuildings = true
            },
            "bahrain" or "jeddah" or "lusail" or "abudhabi" => new SkyTheme
            {
                SkyTop = new Color("#2D1640"),
                SkyBottom = new Color("#D96B27"),
                HorizonAccent = new Color("#FBBF24"),
                GrassA = new Color("#9E774B"),
                GrassB = new Color("#8A663D"),
                HillA = new Color("#5A343B"),
                HillB = new Color("#74443F"),
                IsNight = false,
                HasBuildings = circuitId is "abudhabi" or "jeddah"
            },
            "monaco" or "miami" or "melbourne" or "zandvoort" => new SkyTheme
            {
                SkyTop = new Color("#1E64B7"),
                SkyBottom = new Color("#7DD3FC"),
                HorizonAccent = new Color("#38BDF8"),
                GrassA = new Color("#206E3A"),
                GrassB = new Color("#195B2F"),
                HillA = new Color("#1B4E6E"),
                HillB = new Color("#2A6F4E"),
                IsNight = false,
                HasWater = true,
                HasBuildings = circuitId is "monaco" or "miami"
            },
            _ => new SkyTheme
            {
                SkyTop = new Color("#1E4E8C"),
                SkyBottom = new Color("#78B6E8"),
                HorizonAccent = new Color("#CBD5E1"),
                GrassA = new Color("#1F6B33"),
                GrassB = new Color("#175627"),
                HillA = new Color("#1E4D2F"),
                HillB = new Color("#2A633C"),
                IsNight = false,
                HasBuildings = circuitId is "baku" or "shanghai" or "montreal"
            }
        };
    }

    private void DrawArcade3D(F1Session session)
    {
        var circuit = session.Circuit;
        var spline = session.Spline;
        var player = session.PlayerCar;
        var proj = spline.ProjectPoint(player.Position);
        var sky = ResolveSkyTheme(circuit.Id);

        float w = Size.X;
        float h = Size.Y;
        float horizonY = h * 0.44f;
        float roadHalfBase = w * 0.48f;
        float camHeight = 1.0f;
        float bottomY = h;
        float roadScreenH = bottomY - horizonY;

        // 1. Cielo con degradado
        int skyBands = 14;
        for (int i = 0; i < skyBands; i++)
        {
            float f0 = (float)i / skyBands;
            float f1 = (float)(i + 1) / skyBands;
            var col = sky.SkyTop.Lerp(sky.SkyBottom, f0);
            DrawRect(new Rect2(0, horizonY * f0, w, horizonY * (f1 - f0) + 1f), col, true);
        }

        // Estrellas sutiles o nubes suaves
        if (sky.IsNight)
        {
            var rng = new Random(77);
            for (int i = 0; i < 40; i++)
            {
                float sx = ((float)rng.NextDouble() * w * 1.4f - _skyParallax * 0.6f) % w;
                if (sx < 0) sx += w;
                float sy = (float)rng.NextDouble() * horizonY * 0.72f;
                DrawCircle(new GodotVec2(sx, sy), (i % 3 == 0) ? 2.0f : 1.2f, new Color(1, 1, 1, 0.72f));
            }
        }
        else
        {
            for (int i = 0; i < 6; i++)
            {
                float cx = ((i * 290f) - _skyParallax * 0.45f) % (w + 300f);
                if (cx < -150f) cx += w + 300f;
                float cy = horizonY * (0.22f + (i % 3) * 0.14f);
                DrawCircle(new GodotVec2(cx, cy), 30f, new Color(1, 1, 1, 0.22f));
                DrawCircle(new GodotVec2(cx + 28f, cy + 4f), 24f, new Color(1, 1, 1, 0.20f));
                DrawCircle(new GodotVec2(cx - 26f, cy + 6f), 22f, new Color(1, 1, 1, 0.18f));
            }
        }

        // Agua en circuitos costeros
        if (sky.HasWater)
        {
            DrawRect(new Rect2(0, horizonY - 22f, w, 24f), new Color("#0284C7") with { A = 0.75f }, true);
        }

        // 2. Siluetas de colinas y edificios con paralaje
        DrawHorizonSilhouette(w, horizonY, sky);

        // 3. Proyección de los 110 segmentos pseudo-3D
        float lateralNorm = (float)Math.Clamp(proj.LateralOffsetM / (circuit.TrackWidthM * 0.5), -1.8, 1.8);
        double trackHeading = proj.Tangent.AngleRad;
        double yawDiff = WrapAngleRad(player.HeadingRad - trackHeading);
        float headingShift = (float)Math.Clamp(yawDiff, -0.55, 0.55) * w * 0.36f;

        float curveX = 0.0f;
        float dx = 0.0f;
        float baseArcM = (float)(proj.NormalizedT * spline.TotalLengthM);

        for (int i = 0; i < RoadSegments; i++)
        {
            float distM = (i + 1) * SegmentStepM;
            float z = 1.0f + distM * 0.042f;
            float scale = camHeight / z;
            float screenY = horizonY + roadScreenH * scale;
            double segT = TrackSpline.WrapT(proj.NormalizedT + distM / spline.TotalLengthM);
            var sample = spline.SampleAt(segT);

            // Curvatura acumulada (clásico OutRun)
            float curveForce = (float)(sample.Curvature * 14500.0);
            dx += curveForce * scale * 0.015f;
            curveX += dx;

            float centerX = w * 0.5f - lateralNorm * roadHalfBase * scale * 0.72f - headingShift * (1.0f - scale * 0.55f) + curveX;
            float halfRoadW = roadHalfBase * scale * (float)Math.Clamp(circuit.TrackWidthM / 14.0, 0.82, 1.22);

            bool inDrs = false;
            foreach (var zRange in circuit.DrsRanges)
            {
                if (IsTInRange(segT, zRange.StartT, zRange.EndT))
                {
                    inDrs = true;
                    break;
                }
            }

            double distToStart = TrackSpline.ForwardDeltaT(segT, 0.0) * spline.TotalLengthM;
            double distFromStart = TrackSpline.ForwardDeltaT(0.0, segT) * spline.TotalLengthM;
            bool isStart = Math.Min(distToStart, distFromStart) < SegmentStepM * 0.9f;
            bool isPitWindow = IsTInRange(segT, circuit.PitEntryT, TrackSpline.WrapT(circuit.PitEntryT + 0.03));

            _strips[i] = new ProjectedStrip
            {
                ScreenY = screenY,
                CenterX = centerX,
                HalfRoadW = halfRoadW,
                Scale = scale,
                DistM = distM,
                NormalizedT = segT,
                Curvature = sample.Curvature,
                InDrs = inDrs,
                IsStartFinish = isStart,
                IsPitWindow = isPitWindow
            };
        }

        // Dibujar carretera de lejos a cerca (painter's algorithm)
        Color asphaltLight = _palette.Id == F1PaletteId.BroadcastTv ? new Color("#333844") : _palette.Asphalt.Lightened(0.08f);
        Color asphaltDark = _palette.Id == F1PaletteId.BroadcastTv ? new Color("#262A34") : _palette.Asphalt;
        Color lineWhite = _palette.Id == F1PaletteId.PitWallP31 ? _palette.TextPrimary : new Color("#F8FAFC");

        for (int i = RoadSegments - 1; i >= 1; i--)
        {
            var far = _strips[i];
            var near = _strips[i - 1];
            float y0 = far.ScreenY;
            float y1 = near.ScreenY;
            if (y1 <= y0 + 0.1f) continue;

            // Bandas alternadas sincronizadas con el avance real del coche
            int stripeIdx = (int)Math.Floor((baseArcM + far.DistM) / (SegmentStepM * 2.2f));
            bool alt = (stripeIdx & 1) == 0;

            // 1) Césped / arena lateral completo
            DrawRect(new Rect2(0, y0, w, y1 - y0 + 1f), alt ? sky.GrassA : sky.GrassB, true);

            // 2) Escapatoria / pianos en ambos lados
            float kerbW0 = far.HalfRoadW * 0.14f;
            float kerbW1 = near.HalfRoadW * 0.14f;
            Color kerbCol = alt ? _palette.KerbRed : _palette.KerbWhite;

            DrawTrap(far.CenterX - far.HalfRoadW - kerbW0, y0, far.CenterX + far.HalfRoadW + kerbW0,
                     near.CenterX - near.HalfRoadW - kerbW1, y1, near.CenterX + near.HalfRoadW + kerbW1,
                     kerbCol);

            // 3) Asfalto principal
            Color roadCol = alt ? asphaltLight : asphaltDark;
            if (ShowRacingLine && Math.Abs(far.Curvature) > 0.0085 && alt)
            {
                roadCol = roadCol.Lerp(_palette.Critical, 0.22f);
            }
            DrawTrap(far.CenterX - far.HalfRoadW, y0, far.CenterX + far.HalfRoadW,
                     near.CenterX - near.HalfRoadW, y1, near.CenterX + near.HalfRoadW,
                     roadCol);

            // 4) Huella oscura de goma / trazada ideal
            if (ShowRacingLine)
            {
                float grooveOffFar = (float)Math.Clamp(far.Curvature * 130.0, -0.55, 0.55) * far.HalfRoadW;
                float grooveOffNear = (float)Math.Clamp(near.Curvature * 130.0, -0.55, 0.55) * near.HalfRoadW;
                float gw0 = far.HalfRoadW * 0.12f;
                float gw1 = near.HalfRoadW * 0.12f;
                Color gCol = Math.Abs(far.Curvature) > 0.0085
                    ? new Color(_palette.Critical, 0.42f)
                    : (Math.Abs(far.Curvature) > 0.0045 ? new Color(_palette.Warning, 0.35f) : new Color(_palette.SecondaryAccent, 0.18f));
                DrawTrap(far.CenterX + grooveOffFar - gw0, y0, far.CenterX + grooveOffFar + gw0,
                         near.CenterX + grooveOffNear - gw1, y1, near.CenterX + grooveOffNear + gw1,
                         gCol);
            }

            // 5) Franjas blancas de borde
            float e0 = Math.Max(1.0f, far.HalfRoadW * 0.045f);
            float e1 = Math.Max(1.2f, near.HalfRoadW * 0.045f);
            Color edgeCol = far.InDrs ? _palette.DrsGreen : lineWhite;
            DrawTrap(far.CenterX - far.HalfRoadW, y0, far.CenterX - far.HalfRoadW + e0,
                     near.CenterX - near.HalfRoadW, y1, near.CenterX - near.HalfRoadW + e1,
                     edgeCol);
            DrawTrap(far.CenterX + far.HalfRoadW - e0, y0, far.CenterX + far.HalfRoadW,
                     near.CenterX + near.HalfRoadW - e1, y1, near.CenterX + near.HalfRoadW,
                     edgeCol);

            // 6) Línea central discontinua
            if (alt)
            {
                float c0 = Math.Max(1.0f, far.HalfRoadW * 0.028f);
                float c1 = Math.Max(1.2f, near.HalfRoadW * 0.028f);
                DrawTrap(far.CenterX - c0, y0, far.CenterX + c0,
                         near.CenterX - c1, y1, near.CenterX + c1,
                         new Color(lineWhite, 0.65f));
            }

            // 7) Meta a cuadros
            if (far.IsStartFinish)
            {
                int squares = 10;
                for (int sq = 0; sq < squares; sq++)
                {
                    float fA = -1.0f + 2.0f * sq / squares;
                    float fB = -1.0f + 2.0f * (sq + 1) / squares;
                    Color sqCol = (sq % 2 == 0) ? Colors.White : new Color("#111827");
                    DrawTrap(far.CenterX + far.HalfRoadW * fA, y0, far.CenterX + far.HalfRoadW * fB,
                             near.CenterX + near.HalfRoadW * fA, y1, near.CenterX + near.HalfRoadW * fB,
                             sqCol);
                }
            }

            // 8) Decoración lateral 3D: vallas, arcos DRS, pórtico de meta y carteles de frenada
            if (stripeIdx % 4 == 0)
            {
                DrawRoadsidePosts(far, circuit);
            }
            if (far.IsStartFinish)
            {
                DrawGantry(far, "META · F1", new Color("#111827"), _palette.PrimaryAccent);
            }
            else if (far.InDrs && !near.InDrs)
            {
                DrawGantry(far, "ZONA DRS", new Color("#052E16"), _palette.DrsGreen);
            }
            else if (Math.Abs(far.Curvature) > 0.0082 && stripeIdx % 6 == 0 && i < 65)
            {
                float boardSide = far.Curvature >= 0 ? -1.28f : 1.28f;
                float bx = far.CenterX + far.HalfRoadW * boardSide;
                float bw = Math.Max(10f, 36f * far.Scale);
                float bh = Math.Max(8f, 24f * far.Scale);
                DrawRect(new Rect2(bx - bw * 0.5f, far.ScreenY - bh, bw, bh), _palette.Warning, true);
                DrawRect(new Rect2(bx - bw * 0.5f, far.ScreenY - bh, bw, bh), new Color("#111827"), false, 1.5f);
                if (bw >= 18f)
                {
                    string chevron = far.Curvature >= 0 ? "▶" : "◀";
                    DrawString(_font, new GodotVec2(bx - bw * 0.3f, far.ScreenY - bh * 0.25f), chevron, HorizontalAlignment.Left, -1, Math.Max(10, (int)(bh * 0.72f)), new Color("#111827"));
                }
            }
        }

        // 4. Rivales proyectados en perspectiva (de lejos a cerca)
        var rivals = new List<(CarState Car, double DistM, double LatOffsetM)>();
        for (int i = 0; i < session.Cars.Count; i++)
        {
            var c = session.Cars[i];
            if (c.IsPlayer) continue;
            double distM = TrackSpline.ForwardDeltaT(proj.NormalizedT, c.NormalizedT) * spline.TotalLengthM;
            if (distM > 2.5 && distM < RoadSegments * SegmentStepM - 8.0)
            {
                var cProj = spline.ProjectPoint(c.Position);
                rivals.Add((c, distM, cProj.LateralOffsetM));
            }
        }
        rivals.Sort((a, b) => b.DistM.CompareTo(a.DistM));

        foreach (var (car, distM, latM) in rivals)
        {
            int idx = Math.Clamp((int)(distM / SegmentStepM) - 1, 0, RoadSegments - 1);
            var st = _strips[idx];
            float latFactor = (float)Math.Clamp(latM / (circuit.TrackWidthM * 0.5), -1.25, 1.25);
            float sx = st.CenterX + st.HalfRoadW * latFactor;
            float sy = st.ScreenY;
            float carW = Math.Clamp(235f * st.Scale, 14f, 195f);
            float carH = carW * 0.52f;
            DrawRearF1Car(new GodotVec2(sx, sy), carW, carH, car, isPlayerCar: false);
        }

        // 5. Líneas arcade de velocidad periféricas (> 260 km/h)
        if (player.SpeedKmh > 255.0 && !ReducedMotion)
        {
            DrawSpeedLines(w, h, (float)Math.Clamp((player.SpeedKmh - 255.0) / 100.0, 0.15, 0.85));
        }

        // 6. Monoplaza grande del jugador en primer plano (abajo centro)
        float pWidth = Math.Clamp(w * 0.25f, 165f, 265f);
        float pHeight = pWidth * 0.50f;
        float steerOffset = (float)player.Steer * 24f;
        float bounce = ReducedMotion ? 0f : MathF.Sin(_wheelPhase * Mathf.Tau * 2f) * (player.SpeedKmh > 120 ? 1.8f : 0.4f);
        var playerScreen = new GodotVec2(w * 0.5f + steerOffset, h - 16f + bounce);
        DrawRearF1Car(playerScreen, pWidth, pHeight, player, isPlayerCar: true);

        // Chispas en frenada fuerte o al pisar pianos
        bool onKerb = Math.Abs(proj.LateralOffsetM) > circuit.TrackWidthM * 0.43;
        if ((player.Brake > 0.35 || onKerb) && player.SpeedKmh > 90.0 && !ReducedMotion)
        {
            DrawRearSparks(playerScreen, pWidth, pHeight);
        }

        // 7. Aviso arcade superior de próxima curva
        DrawUpcomingCornerSign(session, proj.NormalizedT);

        // 8. Aviso claro de recuperación cuando el coche está fuera de pista
        if (!player.InPitLane && Math.Abs(proj.LateralOffsetM) > circuit.TrackWidthM * 0.5 + 1.0)
        {
            string hint = proj.LateralOffsetM > 0.0
                ? "◀ FUERA DE PISTA — GIRA IZQUIERDA (←/A) · R: REINCORPORAR"
                : "FUERA DE PISTA — GIRA DERECHA (→/D) · R: REINCORPORAR ▶";
            float bw = Math.Min(w - 32f, 640f);
            float bh = 38f;
            var box = new Rect2((w - bw) * 0.5f, h * 0.22f, bw, bh);
            DrawRect(box, new Color("#7F1D1D", 0.90f), true);
            DrawRect(box, _palette.Warning, false, 2.5f);
            DrawString(_font, new GodotVec2(box.Position.X + 8f, box.Position.Y + 25f), hint,
                HorizontalAlignment.Center, bw - 16f, 15, Colors.White);
        }
    }

    private void DrawHorizonSilhouette(float w, float horizonY, SkyTheme sky)
    {
        float shiftA = -_skyParallax * 0.9f;
        // Colinas lejanas
        var hillPts = new List<GodotVec2> { new(0, horizonY) };
        int steps = 28;
        for (int i = 0; i <= steps; i++)
        {
            float x = w * i / steps;
            float phase = (x - shiftA) * 0.0085f;
            float y = horizonY - 22f - MathF.Abs(MathF.Sin(phase)) * 46f - MathF.Abs(MathF.Cos(phase * 0.6f)) * 22f;
            hillPts.Add(new GodotVec2(x, y));
        }
        hillPts.Add(new GodotVec2(w, horizonY));
        DrawColoredPolygon(hillPts.ToArray(), sky.HillA);

        // Edificios / gradas en circuitos urbanos o nocturnos
        if (sky.HasBuildings)
        {
            int bCount = 22;
            for (int i = 0; i < bCount; i++)
            {
                float bx = ((i * 96f) - _skyParallax * 1.15f) % (w + 180f);
                if (bx < -80f) bx += w + 180f;
                float bw = 34f + (i * 19 % 34);
                float bh = 24f + (i * 37 % 78);
                DrawRect(new Rect2(bx, horizonY - bh, bw, bh), sky.HillB, true);
                if (sky.IsNight)
                {
                    for (float wy = horizonY - bh + 8f; wy < horizonY - 8f; wy += 12f)
                    {
                        for (float wx = bx + 6f; wx < bx + bw - 6f; wx += 10f)
                        {
                            if (((int)(wx + wy + i) % 3) != 0)
                            {
                                DrawRect(new Rect2(wx, wy, 4f, 5f), new Color(sky.HorizonAccent, 0.55f), true);
                            }
                        }
                    }
                }
            }
        }

        // Franja de gradas sobre la línea del horizonte
        DrawLine(new GodotVec2(0, horizonY), new GodotVec2(w, horizonY), sky.HorizonAccent with { A = 0.55f }, 2.5f);
    }

    private void DrawRoadsidePosts(ProjectedStrip st, CircuitDefinition circuit)
    {
        float postH = Math.Max(4f, 34f * st.Scale);
        float postW = Math.Max(1.8f, 6.5f * st.Scale);
        float off = st.HalfRoadW * 1.32f;
        Color col = st.InDrs ? _palette.DrsGreen : (circuit.RainProbability > 0.35 ? new Color("#CBD5E1") : _palette.PrimaryAccent);

        DrawRect(new Rect2(st.CenterX - off - postW * 0.5f, st.ScreenY - postH, postW, postH), col, true);
        DrawRect(new Rect2(st.CenterX + off - postW * 0.5f, st.ScreenY - postH, postW, postH), col, true);
    }

    private void DrawGantry(ProjectedStrip st, string label, Color bg, Color accent)
    {
        float pillarH = Math.Max(14f, 92f * st.Scale);
        float pillarW = Math.Max(3f, 12f * st.Scale);
        float span = st.HalfRoadW * 2.38f;
        float leftX = st.CenterX - span * 0.5f;
        float rightX = st.CenterX + span * 0.5f;
        float topY = st.ScreenY - pillarH;

        DrawRect(new Rect2(leftX, topY, pillarW, pillarH), accent, true);
        DrawRect(new Rect2(rightX - pillarW, topY, pillarW, pillarH), accent, true);

        float beamH = Math.Max(6f, 22f * st.Scale);
        DrawRect(new Rect2(leftX, topY, span, beamH), bg, true);
        DrawRect(new Rect2(leftX, topY, span, beamH), accent, false, Math.Max(1.0f, 2.0f * st.Scale));

        if (beamH >= 11f)
        {
            int fs = Math.Clamp((int)(beamH * 0.65f), 9, 18);
            DrawString(_font, new GodotVec2(leftX, topY + beamH * 0.78f), label, HorizontalAlignment.Center, span, fs, Colors.White);
        }
    }

    private void DrawRearF1Car(GodotVec2 bottomCenter, float w, float h, CarState car, bool isPlayerCar)
    {
        var primary = GameTheme.ParseHex(car.PrimaryHex, _palette.PrimaryAccent);
        var secondary = GameTheme.ParseHex(car.SecondaryHex, Colors.White);
        var accent = GameTheme.ParseHex(car.AccentHex, secondary);
        var tireCol = GameTheme.CompoundColor(car.Compound);
        float cx = bottomCenter.X;
        float by = bottomCenter.Y;

        // Sombra en el asfalto
        DrawRect(new Rect2(cx - w * 0.52f, by - h * 0.14f, w * 1.04f, h * 0.18f), new Color(0, 0, 0, 0.52f), true);

        // Neumáticos traseros anchos con banda del compuesto
        float tw = w * 0.21f;
        float th = h * 0.54f;
        float ty = by - th;
        DrawRect(new Rect2(cx - w * 0.49f, ty, tw, th), new Color("#0E1015"), true);
        DrawRect(new Rect2(cx + w * 0.49f - tw, ty, tw, th), new Color("#0E1015"), true);

        // Aro del compuesto y banda animada en ruedas traseras
        DrawRect(new Rect2(cx - w * 0.49f, ty + th * 0.12f, tw * 0.20f, th * 0.76f), tireCol, true);
        DrawRect(new Rect2(cx + w * 0.49f - tw * 0.20f, ty + th * 0.12f, tw * 0.20f, th * 0.76f), tireCol, true);

        if (isPlayerCar && !ReducedMotion && car.SpeedKmh > 15.0)
        {
            float treadY = ty + (_wheelPhase * th * 0.85f);
            DrawLine(new GodotVec2(cx - w * 0.47f, treadY), new GodotVec2(cx - w * 0.30f, treadY), new Color(1, 1, 1, 0.16f), 2f);
            DrawLine(new GodotVec2(cx + w * 0.30f, treadY), new GodotVec2(cx + w * 0.47f, treadY), new Color(1, 1, 1, 0.16f), 2f);
        }

        // Difusor trasero
        DrawRect(new Rect2(cx - w * 0.28f, by - h * 0.24f, w * 0.56f, h * 0.20f), new Color("#111318"), true);

        // Luz trasera roja parpadeante (frenada / lluvia / ERS)
        bool blink = car.Brake > 0.25 || (!ReducedMotion && _blinkTimer > 0.5f && _session?.Wetness > 0.2);
        var tailLightCol = car.Brake > 0.25 ? new Color("#FF2222") : (blink ? new Color("#DC2626") : new Color("#551111"));
        DrawRect(new Rect2(cx - w * 0.045f, by - h * 0.22f, w * 0.09f, h * 0.10f), tailLightCol, true);

        // Pontones y cubierta motor en 3 tonos reales
        var sidepodPts = new[]
        {
            new GodotVec2(cx - w * 0.31f, by - h * 0.24f),
            new GodotVec2(cx - w * 0.25f, by - h * 0.56f),
            new GodotVec2(cx + w * 0.25f, by - h * 0.56f),
            new GodotVec2(cx + w * 0.31f, by - h * 0.24f)
        };
        DrawColoredPolygon(sidepodPts, primary);

        // Franjas de acento en pontones
        DrawRect(new Rect2(cx - w * 0.28f, by - h * 0.45f, w * 0.13f, h * 0.14f), accent, true);
        DrawRect(new Rect2(cx + w * 0.15f, by - h * 0.45f, w * 0.13f, h * 0.14f), accent, true);

        // Cubierta motor central y toma de aire
        var engineCover = new[]
        {
            new GodotVec2(cx - w * 0.12f, by - h * 0.48f),
            new GodotVec2(cx - w * 0.05f, by - h * 0.78f),
            new GodotVec2(cx + w * 0.05f, by - h * 0.78f),
            new GodotVec2(cx + w * 0.12f, by - h * 0.48f)
        };
        DrawColoredPolygon(engineCover, primary);
        DrawLine(new GodotVec2(cx, by - h * 0.48f), new GodotVec2(cx, by - h * 0.78f), secondary, Math.Max(1.5f, w * 0.03f), true);

        // Casco del piloto y halo
        DrawCircle(new GodotVec2(cx, by - h * 0.70f), Math.Max(3f, w * 0.065f), isPlayerCar ? _palette.Warning : accent);
        DrawArc(new GodotVec2(cx, by - h * 0.66f), Math.Max(4f, w * 0.10f), MathF.PI, MathF.Tau, 10, secondary, Math.Max(1.5f, w * 0.02f), true);

        // Endplates y alerón trasero (con flap DRS que se abre y brilla en verde)
        float wingTopY = by - h * 0.90f;
        float wingW = w * 0.72f;
        float flapOffset = car.DrsActive ? h * 0.11f : 0.0f;
        Color wingColor = car.DrsActive ? _palette.DrsGreen : secondary;

        // Soportes
        DrawRect(new Rect2(cx - w * 0.37f, by - h * 0.95f, Math.Max(2f, w * 0.04f), h * 0.68f), primary, true);
        DrawRect(new Rect2(cx + w * 0.33f, by - h * 0.95f, Math.Max(2f, w * 0.04f), h * 0.68f), primary, true);

        // Plano inferior
        DrawRect(new Rect2(cx - wingW * 0.5f, wingTopY + h * 0.16f, wingW, Math.Max(2f, h * 0.10f)), primary, true);
        // Plano DRS superior
        DrawRect(new Rect2(cx - wingW * 0.5f, wingTopY - flapOffset, wingW, Math.Max(2.5f, h * 0.14f)), wingColor, true);
        DrawRect(new Rect2(cx - wingW * 0.5f, wingTopY - flapOffset, wingW, Math.Max(2.5f, h * 0.14f)), new Color("#111827"), false, 1.2f);

        // Etiqueta flotante para rivales cercanos o número en el alerón del jugador
        if (isPlayerCar)
        {
            string tag = car.DrsActive ? $"{car.Code} · DRS" : $"{car.Code} #{car.Number}";
            DrawString(_font, new GodotVec2(cx - w * 0.5f, wingTopY - flapOffset - 8f), tag, HorizontalAlignment.Center, w, 13, _palette.Warning);
        }
        else if (w >= 28f)
        {
            var tagColor = car.HasFastestLap ? _palette.PurpleFastest : Colors.White;
            DrawString(_font, new GodotVec2(cx - 40f, wingTopY - flapOffset - 6f), $"P{car.PositionOrder} {car.Code}", HorizontalAlignment.Center, 80f, 11, tagColor);
        }
    }

    private void DrawRearSparks(GodotVec2 bottomCenter, float w, float h)
    {
        var rng = new Random((int)(_speedLinePhase * 100f));
        for (int i = 0; i < 8; i++)
        {
            float sx = bottomCenter.X + ((float)rng.NextDouble() - 0.5f) * w * 0.62f;
            float sy = bottomCenter.Y - h * 0.08f;
            float ex = sx + (sx - bottomCenter.X) * 0.25f;
            float ey = sy + 12f + (float)rng.NextDouble() * 14f;
            DrawLine(new GodotVec2(sx, sy), new GodotVec2(ex, ey), new Color("#FDE047"), 2.0f, true);
        }
    }

    private void DrawSpeedLines(float w, float h, float intensity)
    {
        var col = new Color(1, 1, 1, 0.28f * intensity);
        for (int i = 0; i < 12; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float y = h * (0.48f + ((i * 0.07f + _speedLinePhase) % 0.50f));
            float x0 = w * 0.5f + side * (w * 0.34f + (i % 3) * 35f);
            float x1 = x0 + side * (55f + 45f * intensity);
            DrawLine(new GodotVec2(x0, y), new GodotVec2(x1, y + 18f), col, 2.0f, true);
        }
    }

    private void DrawUpcomingCornerSign(F1Session session, double currentT)
    {
        var circuit = session.Circuit;
        CornerLabel? soon = null;
        double bestDist = 260.0;
        foreach (var cl in circuit.CornerLabels)
        {
            double d = TrackSpline.ForwardDeltaT(currentT, cl.NormalizedT) * session.Spline.TotalLengthM;
            if (d > 25.0 && d < bestDist)
            {
                bestDist = d;
                soon = cl;
            }
        }

        // Comprobar curvatura máxima adelante
        double maxCurv = 0.0;
        for (int i = 5; i < 55; i++)
        {
            double c = _strips[i].Curvature;
            if (Math.Abs(c) > Math.Abs(maxCurv))
            {
                maxCurv = c;
            }
        }

        if (soon == null && Math.Abs(maxCurv) < 0.0068)
        {
            return;
        }

        string dir = Math.Abs(maxCurv) < 0.003 ? "▲" : (maxCurv > 0 ? "▶" : "◀");
        string title = soon != null ? $"{dir} {soon.Name} · {bestDist:0}m" : $"{dir} CURVA CERRADA";
        Color col = Math.Abs(maxCurv) > 0.009 ? _palette.Critical : _palette.Warning;

        float bw = 260f;
        var rect = new Rect2((Size.X - bw) * 0.5f, _session!.LightsOut ? 14f : 98f, bw, 32f);
        DrawRect(rect, new Color(0.05f, 0.07f, 0.11f, 0.86f), true);
        DrawRect(rect, col, false, 2.2f);
        DrawString(_font, rect.Position + new GodotVec2(0, 21), title, HorizontalAlignment.Center, bw, 13, col);
    }

    // =========================================================================
    // MODOS 2, 3 Y 4: 2D RACING (CENITAL UR2D/GENERALLY), ARCADE 2D Y MAPA
    // =========================================================================
    private void DrawTopDown(F1Session session, bool isCloseArcade, bool is2DRacingStyle)
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Grass, true);

        var spline = session.Spline;
        var circuit = session.Circuit;
        float ppm = PixelsPerMeter;
        float trackPxW = isCloseArcade
            ? Math.Max(is2DRacingStyle ? 48f : 80f, (float)circuit.TrackWidthM * ppm)
            : Math.Max(14f, (float)circuit.TrackWidthM * ppm);

        if (is2DRacingStyle)
        {
            DrawGrassStripes(ppm);
        }

        int n = spline.Samples.Count;
        var centerPts = new GodotVec2[n + 1];
        for (int i = 0; i < n; i++)
        {
            centerPts[i] = WorldToScreen(spline.Samples[i].Position);
        }
        centerPts[n] = centerPts[0];

        // Escapatoria de grava (más ancha y arenosa en modo 2D Racing) + borde blanco
        if (is2DRacingStyle)
        {
            Color gravelCol = _palette.Id == F1PaletteId.HighContrast
                ? new Color("#333333")
                : new Color("#B39C74").Darkened(_palette.Id == F1PaletteId.PitWallP31 ? 0.55f : 0.14f);
            DrawPolyline(centerPts, gravelCol, trackPxW + Math.Max(22f, 12.0f * ppm), true);
            DrawPolyline(centerPts, _palette.Border, trackPxW + Math.Max(12f, 2.2f * ppm), true);
        }
        else
        {
            DrawPolyline(centerPts, _palette.AsphaltEdge, trackPxW + (isCloseArcade ? 28f : 8f), true);
        }

        DrawPitLaneRibbon(spline, circuit, trackPxW, is2DRacingStyle);
        DrawPolyline(centerPts, _palette.Asphalt, trackPxW, true);
        if (is2DRacingStyle)
        {
            DrawCenterDashedLine(spline, ppm);
        }
        DrawKerbs(spline, circuit, ppm, trackPxW, is2DRacingStyle);
        DrawDrsZones(spline, circuit, trackPxW);

        if (ShowRacingLine)
        {
            DrawRacingLine(spline, circuit, ppm);
        }

        DrawStartFinishLine(spline, trackPxW);

        // Marcas persistentes de neumático (skid marks)
        if (_skidMarks.Count > 0 && (is2DRacingStyle || isCloseArcade))
        {
            DrawSkidMarks(ppm);
        }

        DrawCornerLabels(spline, circuit);

        // Coche fantasma translúcido en modo Contrarreloj
        if (session.Mode == RaceMode.Contrarreloj && session.BestGhostLap.Count > 1 && session.PlayerCar.TotalProgress >= 0.0)
        {
            var ghost = session.SampleGhostFrame(session.PlayerCar.CurrentLapTime);
            if (ghost.HasValue)
            {
                DrawGhostCar2D(ghost.Value, ppm, isCloseArcade);
            }
        }

        // Estelas de rebufo aerodinámico
        if (is2DRacingStyle || isCloseArcade)
        {
            DrawSlipstreamTrails(session, ppm);
        }

        DrawCars2D(session, ppm, isCloseArcade, is2DRacingStyle);
    }

    private void DrawGrassStripes(float ppm)
    {
        float stripeWorldM = 28f;
        float stripePx = stripeWorldM * ppm;
        if (stripePx < 8f) return;

        Color stripeCol = _palette.Grass.Lightened(0.055f);
        float offsetX = ((-_camCenter.X * ppm + Size.X * 0.5f) % (stripePx * 2f));
        if (offsetX > 0) offsetX -= stripePx * 2f;
        for (float x = offsetX; x < Size.X + stripePx; x += stripePx * 2f)
        {
            DrawRect(new Rect2(x, 0, stripePx, Size.Y), stripeCol, true);
        }
    }

    private void DrawCenterDashedLine(TrackSpline spline, float ppm)
    {
        var col = new Color(1, 1, 1, 0.22f);
        float w = Math.Max(1.2f, 0.35f * ppm);
        int n = spline.Samples.Count;
        for (int i = 0; i < n; i += 4)
        {
            var p1 = WorldToScreen(spline.Samples[i].Position);
            var p2 = WorldToScreen(spline.Samples[(i + 2) % n].Position);
            DrawLine(p1, p2, col, w, true);
        }
    }

    private void DrawSkidMarks(float ppm)
    {
        float w = Math.Max(1.5f, 0.42f * ppm);
        for (int i = 0; i < _skidMarks.Count; i++)
        {
            var sk = _skidMarks[i];
            var p1 = WorldToScreen(sk.From);
            if (p1.X < -40 || p1.X > Size.X + 40 || p1.Y < -40 || p1.Y > Size.Y + 40) continue;
            var p2 = WorldToScreen(sk.To);
            DrawLine(p1, p2, new Color(0.04f, 0.04f, 0.05f, sk.Intensity), w, true);
        }
    }

    private void DrawSlipstreamTrails(F1Session session, float ppm)
    {
        float alphaPulse = ReducedMotion ? 0.42f : (0.28f + 0.16f * MathF.Sin(_speedLinePhase * Mathf.Tau));
        var col = new Color(_palette.SecondaryAccent, alphaPulse);
        for (int i = 0; i < session.Cars.Count; i++)
        {
            var car = session.Cars[i];
            if (!car.SlipstreamActive || car.InPitLane) continue;
            var fwd = new GodotVec2((float)Math.Cos(car.HeadingRad), (float)Math.Sin(car.HeadingRad));
            var right = new GodotVec2(-fwd.Y, fwd.X);
            var pos = WorldToScreen(car.Position);
            float streakLen = Math.Max(22f, 8.5f * ppm);
            float spread = Math.Max(6f, 1.4f * ppm);
            float dashShift = ReducedMotion ? 0f : (_speedLinePhase * streakLen * 0.45f);

            var l0 = pos + fwd * (streakLen * 0.85f + dashShift * 0.5f) - right * spread;
            var l1 = pos + fwd * (streakLen * 0.18f) - right * spread;
            var r0 = pos + fwd * (streakLen * 0.85f + dashShift * 0.5f) + right * spread;
            var r1 = pos + fwd * (streakLen * 0.18f) + right * spread;

            DrawLine(l0, l1, col, Math.Max(1.8f, 0.35f * ppm), true);
            DrawLine(r0, r1, col, Math.Max(1.8f, 0.35f * ppm), true);
        }
    }

    private void DrawGhostCar2D(GhostFrame ghost, float ppm, bool isCloseArcade)
    {
        var center = WorldToScreen(ghost.Position);
        if (center.X < -80 || center.X > Size.X + 80 || center.Y < -80 || center.Y > Size.Y + 80) return;

        float len = isCloseArcade ? Math.Max(34f, 5.2f * ppm) : Math.Max(14f, 5.2f * ppm);
        float wid = len * 0.44f;
        var fwd = new GodotVec2((float)Math.Cos(ghost.HeadingRad), (float)Math.Sin(ghost.HeadingRad));
        var right = new GodotVec2(-fwd.Y, fwd.X);

        var body = new[]
        {
            center + fwd * (len * 0.58f),
            center + fwd * (len * 0.22f) + right * (wid * 0.26f),
            center - fwd * (len * 0.10f) + right * (wid * 0.50f),
            center - fwd * (len * 0.46f) + right * (wid * 0.34f),
            center - fwd * (len * 0.46f) - right * (wid * 0.34f),
            center - fwd * (len * 0.10f) - right * (wid * 0.50f),
            center + fwd * (len * 0.22f) - right * (wid * 0.26f)
        };
        DrawColoredPolygon(body, new Color(0.22f, 0.74f, 0.97f, 0.36f));
        DrawPolyline(new[] { body[0], body[1], body[2], body[3], body[4], body[5], body[6], body[0] },
            new Color(0.85f, 0.96f, 1.0f, 0.78f), 1.6f, true);
        DrawLine(center + fwd * (len * 0.52f) - right * (wid * 0.64f),
            center + fwd * (len * 0.52f) + right * (wid * 0.64f),
            new Color(0.85f, 0.96f, 1.0f, 0.70f), Math.Max(1.6f, len * 0.08f), true);
        DrawString(_font, center + new GodotVec2(-20, -Math.Max(14f, len * 0.65f)), "GHOST",
            HorizontalAlignment.Left, -1, 11, new Color(0.75f, 0.92f, 1.0f, 0.90f));
    }

    private void DrawPitLaneRibbon(TrackSpline spline, CircuitDefinition circuit, float trackPxW, bool is2DRacingStyle)
    {
        var pts = new List<GodotVec2>();
        double start = circuit.PitEntryT;
        double span = TrackSpline.ForwardDeltaT(circuit.PitEntryT, circuit.PitExitT);
        double pitOffset = circuit.TrackWidthM * 0.92 * circuit.PitLaneSide;

        int steps = 28;
        for (int i = 0; i <= steps; i++)
        {
            double frac = (double)i / steps;
            double t = TrackSpline.WrapT(start + span * frac);
            double blend = Math.Sin(frac * Math.PI);
            double off = pitOffset * (0.35 + 0.65 * Math.Min(1.0, blend * 1.8));
            pts.Add(WorldToScreen(spline.PointAtOffset(t, off)));
        }

        var arr = pts.ToArray();
        float pitW = Math.Max(6f, trackPxW * 0.44f);
        DrawPolyline(arr, _palette.Border, pitW + 3f, true);
        DrawPolyline(arr, _palette.PitRibbon, pitW, true);

        // Marcas de cajas de boxes en 2D Racing
        if (is2DRacingStyle && arr.Length > 10)
        {
            for (int i = 6; i <= 22; i += 4)
            {
                DrawCircle(arr[i], Math.Max(2.2f, pitW * 0.14f), new Color(_palette.Warning, 0.65f));
            }
        }
    }

    private void DrawKerbs(TrackSpline spline, CircuitDefinition circuit, float ppm, float trackPxW, bool is2DRacingStyle)
    {
        double half = circuit.TrackWidthM * 0.5;
        int n = spline.Samples.Count;
        float kerbW = Math.Max(is2DRacingStyle ? 4.0f : 3.0f, (is2DRacingStyle ? 2.8f : 2.2f) * ppm);
        double threshold = is2DRacingStyle ? 0.0028 : 0.0042;

        for (int i = 0; i < n; i++)
        {
            var s = spline.Samples[i];
            if (Math.Abs(s.Curvature) < threshold) continue;
            var next = spline.Samples[(i + 1) % n];
            double side = s.Curvature >= 0 ? 1.0 : -1.0;
            var p1 = WorldToScreen(s.Position + s.Normal * (half * side));
            var p2 = WorldToScreen(next.Position + next.Normal * (half * side));
            DrawLine(p1, p2, (i % 2 == 0) ? _palette.KerbRed : _palette.KerbWhite, kerbW, true);
            if (is2DRacingStyle && Math.Abs(s.Curvature) > 0.0072)
            {
                var p1o = WorldToScreen(s.Position - s.Normal * (half * side));
                var p2o = WorldToScreen(next.Position - next.Normal * (half * side));
                DrawLine(p1o, p2o, (i % 2 == 0) ? _palette.KerbRed : _palette.KerbWhite, kerbW * 0.8f, true);
            }
        }
        _ = trackPxW;
    }

    private void DrawDrsZones(TrackSpline spline, CircuitDefinition circuit, float trackPxW)
    {
        double sideOffset = circuit.TrackWidthM * 0.52;
        foreach (var zone in circuit.DrsRanges)
        {
            var pts = new List<GodotVec2>();
            double span = TrackSpline.ForwardDeltaT(zone.StartT, zone.EndT);
            int steps = Math.Max(8, (int)(span * 140));
            for (int i = 0; i <= steps; i++)
            {
                double t = TrackSpline.WrapT(zone.StartT + span * i / steps);
                var s = spline.SampleAt(t);
                pts.Add(WorldToScreen(s.Position + s.Normal * sideOffset));
            }
            if (pts.Count >= 2)
            {
                var arr = pts.ToArray();
                DrawPolyline(arr, new Color(_palette.DrsGreen, 0.35f), Math.Max(5f, trackPxW * 0.24f), true);
                DrawPolyline(arr, _palette.DrsGreen, Math.Max(2.6f, 3.5f), true);
            }
        }
    }

    private void DrawRacingLine(TrackSpline spline, CircuitDefinition circuit, float ppm)
    {
        int n = spline.Samples.Count;
        double maxOffset = circuit.TrackWidthM * 0.28;
        for (int i = 0; i < n; i += 2)
        {
            var s = spline.Samples[i];
            var next = spline.Samples[(i + 1) % n];
            double offsetA = Math.Clamp(s.Curvature * 160.0, -1.0, 1.0) * maxOffset;
            double offsetB = Math.Clamp(next.Curvature * 160.0, -1.0, 1.0) * maxOffset;
            var p1 = WorldToScreen(s.Position + s.Normal * offsetA);
            var p2 = WorldToScreen(next.Position + next.Normal * offsetB);
            double absC = Math.Abs(s.Curvature);
            Color col = absC > 0.0085
                ? new Color(_palette.Critical, 0.80f)
                : (absC > 0.0045 ? new Color(_palette.Warning, 0.65f) : new Color(_palette.SecondaryAccent, 0.46f));
            DrawLine(p1, p2, col, Math.Max(2.0f, 0.7f * ppm), true);
        }
    }

    private void DrawStartFinishLine(TrackSpline spline, float trackPxW)
    {
        var s = spline.SampleAt(0.0);
        var pLeft = WorldToScreen(s.Position - s.Normal * (trackPxW * 0.5f / Math.Max(0.01f, PixelsPerMeter)));
        var pRight = WorldToScreen(s.Position + s.Normal * (trackPxW * 0.5f / Math.Max(0.01f, PixelsPerMeter)));
        var lineVec = pRight - pLeft;
        int squares = 8;
        var sqVec = lineVec / squares;
        var tangPx = new GodotVec2((float)s.Tangent.X, (float)s.Tangent.Y) * Math.Max(5f, trackPxW * 0.10f);

        for (int i = 0; i < squares; i++)
        {
            var basePt = pLeft + sqVec * i;
            var c1 = i % 2 == 0 ? Colors.White : new Color("#111827");
            var c2 = i % 2 == 0 ? new Color("#111827") : Colors.White;
            DrawColoredPolygon(new[] { basePt - tangPx, basePt + sqVec - tangPx, basePt + sqVec, basePt }, c1);
            DrawColoredPolygon(new[] { basePt, basePt + sqVec, basePt + sqVec + tangPx, basePt + tangPx }, c2);
        }
    }

    private void DrawCornerLabels(TrackSpline spline, CircuitDefinition circuit)
    {
        int fontSize = CameraMode == CameraViewMode.Arcade2D ? 14 : 11;
        double offset = circuit.TrackWidthM * 1.15 + 16.0 / Math.Max(0.25, PixelsPerMeter);
        foreach (var label in circuit.CornerLabels)
        {
            var s = spline.SampleAt(label.NormalizedT);
            double side = s.Curvature >= 0 ? -1.0 : 1.0;
            var pos = WorldToScreen(s.Position + s.Normal * (offset * side));
            if (pos.X < -40 || pos.X > Size.X + 40 || pos.Y < -20 || pos.Y > Size.Y + 20) continue;
            DrawString(_font, pos + new GodotVec2(1, 1), label.Name, HorizontalAlignment.Center, -1, fontSize, new Color(0, 0, 0, 0.72f));
            DrawString(_font, pos, label.Name, HorizontalAlignment.Center, -1, fontSize, new Color(_palette.TextPrimary, 0.92f));
        }
    }

    private void DrawCars2D(F1Session session, float ppm, bool isCloseArcade, bool is2DRacingStyle)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < session.Cars.Count; i++)
            {
                var car = session.Cars[i];
                bool isHighlight = car.IsPlayer || car.IsPlayer2 || ReferenceEquals(car, _focusedCar);
                if ((pass == 0 && isHighlight) || (pass == 1 && !isHighlight)) continue;
                DrawSingleCar2D(car, ppm, isHighlight, isCloseArcade, is2DRacingStyle);
            }
        }
    }

    private void DrawSingleCar2D(CarState car, float ppm, bool isHighlight, bool isCloseArcade, bool is2DRacingStyle)
    {
        var center = WorldToScreen(car.Position);
        if (center.X < -80 || center.X > Size.X + 80 || center.Y < -80 || center.Y > Size.Y + 80) return;

        float len = is2DRacingStyle
            ? Math.Max(22f, 5.2f * ppm)
            : (isCloseArcade ? Math.Max(46f, 5.2f * ppm) : Math.Max(14f, 5.2f * ppm));
        float wid = len * 0.44f;

        if (car.IsPlayer)
        {
            DrawRotatingDashedRing(center, Math.Max(18f, len * 0.78f), _palette.SecondaryAccent, 2.4f);
        }
        else if (car.IsPlayer2)
        {
            DrawRotatingDashedRing(center, Math.Max(18f, len * 0.78f), new Color("#FB923C"), 2.4f);
        }
        else if (ReferenceEquals(car, _focusedCar))
        {
            DrawRotatingDashedRing(center, Math.Max(18f, len * 0.72f), _palette.Warning, 2.0f);
        }

        var fwd = new GodotVec2((float)Math.Cos(car.HeadingRad), (float)Math.Sin(car.HeadingRad));
        var right = new GodotVec2(-fwd.Y, fwd.X);

        var primary = GameTheme.ParseHex(car.PrimaryHex, _palette.PrimaryAccent);
        var secondary = GameTheme.ParseHex(car.SecondaryHex, Colors.White);
        var accent = GameTheme.ParseHex(car.AccentHex, secondary);
        float pLum = 0.299f * primary.R + 0.587f * primary.G + 0.114f * primary.B;
        var chassisOutline = pLum > 0.65f ? new Color("#111827") : new Color(0.95f, 0.97f, 1.0f, 0.60f);

        // Sombra
        var shadowOffset = new GodotVec2(2.5f, 3.0f);
        DrawColoredPolygon(new[]
        {
            center + shadowOffset + fwd * (len * 0.55f),
            center + shadowOffset + right * (wid * 0.55f),
            center + shadowOffset - fwd * (len * 0.55f) + right * (wid * 0.42f),
            center + shadowOffset - fwd * (len * 0.55f) - right * (wid * 0.42f),
            center + shadowOffset - right * (wid * 0.55f)
        }, new Color(0, 0, 0, 0.46f));

        // 4 ruedas con aro del compuesto
        float wx = len * 0.29f;
        float wy = wid * 0.60f;
        var tireCol = GameTheme.CompoundColor(car.Compound);
        DrawCircle(center + fwd * wx + right * wy, Math.Max(2.2f, wid * 0.24f), new Color("#0B0D12"));
        DrawCircle(center + fwd * wx - right * wy, Math.Max(2.2f, wid * 0.24f), new Color("#0B0D12"));
        DrawCircle(center - fwd * wx + right * wy, Math.Max(2.5f, wid * 0.27f), new Color("#0B0D12"));
        DrawCircle(center - fwd * wx - right * wy, Math.Max(2.5f, wid * 0.27f), new Color("#0B0D12"));
        if (len >= 16f)
        {
            DrawCircle(center + fwd * wx + right * wy, Math.Max(1.0f, wid * 0.11f), tireCol);
            DrawCircle(center + fwd * wx - right * wy, Math.Max(1.0f, wid * 0.11f), tireCol);
        }

        // Chasis F1 de 3 tonos
        var body = new[]
        {
            center + fwd * (len * 0.58f),
            center + fwd * (len * 0.22f) + right * (wid * 0.26f),
            center - fwd * (len * 0.10f) + right * (wid * 0.50f),
            center - fwd * (len * 0.46f) + right * (wid * 0.34f),
            center - fwd * (len * 0.46f) - right * (wid * 0.34f),
            center - fwd * (len * 0.10f) - right * (wid * 0.50f),
            center + fwd * (len * 0.22f) - right * (wid * 0.26f)
        };
        DrawColoredPolygon(body, primary);
        DrawPolyline(new[] { body[0], body[1], body[2], body[3], body[4], body[5], body[6], body[0] }, chassisOutline, 1.2f, true);

        // Pontones
        DrawLine(center + fwd * (len * 0.06f) + right * (wid * 0.34f), center - fwd * (len * 0.34f) + right * (wid * 0.28f), accent, Math.Max(1.8f, wid * 0.18f), true);
        DrawLine(center + fwd * (len * 0.06f) - right * (wid * 0.34f), center - fwd * (len * 0.34f) - right * (wid * 0.28f), accent, Math.Max(1.8f, wid * 0.18f), true);

        // Morro y cubierta motor
        DrawLine(center + fwd * (len * 0.54f), center + fwd * (len * 0.18f), secondary, Math.Max(1.8f, wid * 0.22f), true);
        DrawLine(center - fwd * (len * 0.14f), center - fwd * (len * 0.46f), secondary, Math.Max(1.4f, wid * 0.16f), true);

        // Alerones (alerón delantero muestra alerta si está dañado)
        Color frontWingCol = car.FrontWingHealth < 0.72
            ? _palette.Critical
            : (car.FrontWingHealth < 0.90 ? _palette.Warning : secondary);
        DrawLine(center + fwd * (len * 0.52f) - right * (wid * 0.64f), center + fwd * (len * 0.52f) + right * (wid * 0.64f), frontWingCol, Math.Max(2.0f, len * 0.10f), true);
        var wingCol = car.DrsActive ? _palette.DrsGreen : secondary;
        float wingThickness = car.DrsActive ? Math.Max(1.6f, len * 0.07f) : Math.Max(2.4f, len * 0.13f);
        DrawLine(center - fwd * (len * 0.52f) - right * (wid * 0.56f), center - fwd * (len * 0.52f) + right * (wid * 0.56f), wingCol, wingThickness, true);

        // Casco
        DrawCircle(center - fwd * (len * 0.02f), Math.Max(2.2f, wid * 0.23f), car.IsPlayer ? _palette.Warning : (car.IsPlayer2 ? new Color("#FB923C") : accent));

        var tagColor = car.HasFastestLap
            ? _palette.PurpleFastest
            : (car.IsPlayer ? _palette.Warning : (car.IsPlayer2 ? new Color("#FB923C") : _palette.TextPrimary));
        string label = car.IsPlayer && _session?.Local2PEnabled == true
            ? $"P1 {car.Code}"
            : (car.IsPlayer2 ? $"P2 {car.Code}" : car.Code);
        DrawString(_font, center + new GodotVec2(-20, -Math.Max(14f, len * 0.65f)), label, HorizontalAlignment.Left, -1, isCloseArcade ? 13 : 11, tagColor);
    }

    // =========================================================================
    // UTILIDADES Y OVERLAYS
    // =========================================================================
    private void DrawTrap(float x0L, float y0, float x0R, float x1L, float y1, float x1R, Color color)
    {
        DrawColoredPolygon(new[]
        {
            new GodotVec2(x0L, y0),
            new GodotVec2(x0R, y0),
            new GodotVec2(x1R, y1 + 0.6f),
            new GodotVec2(x1L, y1 + 0.6f)
        }, color);
    }

    private static bool IsTInRange(double t, double start, double end) =>
        start <= end ? (t >= start && t <= end) : (t >= start || t <= end);

    private static double WrapAngleRad(double angle)
    {
        while (angle > Math.PI) angle -= Math.Tau;
        while (angle < -Math.PI) angle += Math.Tau;
        return angle;
    }

    private void DrawRotatingDashedRing(GodotVec2 center, float radius, Color color, float width)
    {
        int segments = 12;
        float step = Mathf.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float a0 = _dashAngle + i * step;
            float a1 = a0 + step * 0.56f;
            DrawArc(center, radius, a0, a1, 5, color, width, true);
        }
    }

    private void DrawRainStreaks(float wetness)
    {
        var col = new Color(0.75f, 0.88f, 1.0f, Math.Clamp(wetness * 0.36f, 0.06f, 0.34f));
        for (int i = 0; i < _rainSeeds.Length; i++)
        {
            var s = _rainSeeds[i];
            float y = ((s.Y + _rainPhase * (0.8f + (i % 5) * 0.12f)) % 1.0f) * Size.Y;
            float x = ((s.X + _rainPhase * 0.15f) % 1.0f) * Size.X;
            DrawLine(new GodotVec2(x, y), new GodotVec2(x - 5f, y + 16f), col, 1.2f, true);
        }
    }

    private void DrawStartLights(int redLightsCount)
    {
        float boxW = 300f;
        float boxH = 72f;
        var rect = new Rect2((Size.X - boxW) * 0.5f, 18f, boxW, boxH);
        DrawRect(rect, new Color(0.04f, 0.05f, 0.07f, 0.94f), true);
        DrawRect(rect, _palette.Border, false, 2.0f);

        for (int i = 0; i < 5; i++)
        {
            bool lit = i < redLightsCount;
            var center = new GodotVec2(rect.Position.X + 38f + i * 56f, rect.Position.Y + 36f);
            DrawCircle(center, 19f, new Color("#1A1F28"));
            DrawCircle(center, 14f, lit ? new Color("#FF1E1E") : new Color("#331215"));
            if (lit)
            {
                DrawCircle(center, 20f, new Color(1.0f, 0.12f, 0.12f, 0.28f));
            }
        }
    }

    private void DrawFlagBadge(RaceFlag flag)
    {
        (string text, Color bg, Color fg) = flag switch
        {
            RaceFlag.Yellow => ("BANDERA AMARILLA", new Color("#FACC15"), new Color("#111827")),
            RaceFlag.Vsc => ("VIRTUAL SAFETY CAR", new Color("#F59E0B"), new Color("#111827")),
            RaceFlag.SafetyCar => ("SAFETY CAR EN PISTA", new Color("#FACC15"), new Color("#111827")),
            RaceFlag.Blue => ("BANDERA AZUL", new Color("#2563EB"), Colors.White),
            RaceFlag.Checkered => ("BANDERA A CUADROS", Colors.White, new Color("#111827")),
            _ => ("VERDE", _palette.DrsGreen, new Color("#111827"))
        };

        var rect = new Rect2(16f, 16f, 210f, 30f);
        DrawRect(rect, bg, true);
        DrawString(_font, rect.Position + new GodotVec2(12, 20), text, HorizontalAlignment.Left, -1, 13, fg);
    }

    private void DrawMinimap(F1Session session)
    {
        float mapW = Math.Clamp(Size.X * 0.20f, 150f, 230f);
        float mapH = Math.Clamp(Size.Y * 0.22f, 110f, 160f);
        var rect = new Rect2(Size.X - mapW - 14f, Size.Y - mapH - 14f, mapW, mapH);

        DrawRect(rect, _palette.MinimapBg, true);
        DrawRect(rect, _palette.Border, false, 1.5f);

        var (min, max) = session.Spline.ComputeBounds();
        float bw = Math.Max(10f, (float)(max.X - min.X));
        float bh = Math.Max(10f, (float)(max.Y - min.Y));
        float scale = Math.Min((mapW - 24f) / bw, (mapH - 24f) / bh);
        var centerWorld = new GodotVec2((float)(min.X + max.X) * 0.5f, (float)(min.Y + max.Y) * 0.5f);
        var centerMap = rect.Position + rect.Size * 0.5f;

        GodotVec2 ToMap(Vec2 w) => centerMap + new GodotVec2((float)w.X - centerWorld.X, (float)w.Y - centerWorld.Y) * scale;

        var samples = session.Spline.Samples;
        var pts = new GodotVec2[samples.Count + 1];
        for (int i = 0; i < samples.Count; i++) pts[i] = ToMap(samples[i].Position);
        pts[samples.Count] = pts[0];
        DrawPolyline(pts, _palette.TextMuted, 2.2f, true);

        for (int i = 0; i < session.Cars.Count; i++)
        {
            var c = session.Cars[i];
            var p = ToMap(c.Position);
            if (c.IsPlayer)
            {
                DrawCircle(p, 5.2f, _palette.Warning);
                DrawArc(p, 6.8f, 0, Mathf.Tau, 12, _palette.SecondaryAccent, 1.4f, true);
            }
            else
            {
                DrawCircle(p, 3.0f, GameTheme.ParseHex(c.PrimaryHex, _palette.PrimaryAccent));
            }
        }
    }
}
