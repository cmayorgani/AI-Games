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
    private const float TopDown2DRacingPixelsPerMeter = 8.8f;
    private const int MaxSkidSegments = 2200;
    private const int MaxParticles = 420;

    private struct SkidSegment
    {
        public Vec2 From;
        public Vec2 To;
        public float Intensity;
        public Color BaseColor;
    }

    private enum ParticleKind : byte
    {
        Smoke = 0,
        Dust = 1,
        Spark = 2,
        Spray = 3
    }

    private struct Particle
    {
        public Vec2 Pos;
        public Vec2 Vel;
        public float Age;
        public float Life;
        public float Size;
        public Color Color;
        public ParticleKind Kind;
    }

    private struct DecorDot
    {
        public Vec2 Pos;
        public float Size;
        public bool Alt;
    }

    private struct GrandstandDef
    {
        public Vec2 Center;
        public Vec2 Tangent;
        public Vec2 Normal;
        public float LengthM;
        public float DepthM;
        public int Seed;
    }

    private struct GarageDef
    {
        public Vec2 Center;
        public Vec2 BoxCenter;
        public Vec2 Tangent;
        public Vec2 Normal;
        public int TeamIndex;
        public float LengthM;
        public float DepthM;
    }

    private struct TireStackDef
    {
        public Vec2 Pos;
        public bool IsRed;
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
    private float _speedZoom = 1.0f;
    private float _dynamic2PZoom = 1.0f;
    private float _camAngleRad;
    private float _skyParallax;
    private GodotVec2 _camCenter;
    private float _basePixelsPerMeter = 1.0f;
    private GodotVec2[] _rainSeeds = Array.Empty<GodotVec2>();
    private readonly ProjectedStrip[] _strips = new ProjectedStrip[RoadSegments];
    private readonly List<SkidSegment> _skidMarks = new(MaxSkidSegments);
    private readonly Dictionary<string, (Vec2 RearLeft, Vec2 RearRight)> _lastRearTirePos = new();
    private readonly List<Particle> _particles = new(MaxParticles);
    private readonly List<DecorDot> _asphaltGrain = new();
    private readonly List<DecorDot> _gravelPebbles = new();
    private readonly List<DecorDot> _grassTufts = new();
    private readonly List<GrandstandDef> _grandstands = new();
    private readonly List<GarageDef> _garages = new();
    private readonly List<TireStackDef> _tireStacks = new();
    private readonly Random _fxRng = new(4242);
    private float _fxAccum;
    private int _lastRadioSeenCount;
    private float _raceBannerTimer;
    private string _raceBannerText = "";
    private Color _raceBannerColor = Colors.White;

    public bool ShowRacingLine { get; set; } = true;
    public bool GhostEnabled { get; set; } = true;
    public CameraViewMode CameraMode { get; set; } = CameraViewMode.TopDown2DRacing;
    public bool RotateWithCar { get; set; }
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
        _speedZoom = 1.0f;
        _dynamic2PZoom = 1.0f;
        _camAngleRad = 0.0f;
        _skyParallax = 0.0f;
        _skidMarks.Clear();
        _particles.Clear();
        _lastRearTirePos.Clear();
        _lastRadioSeenCount = 0;
        _raceBannerTimer = 0.0f;
        _raceBannerText = "";
        BuildDecorCache(session);
        RecomputeBaseScale();
        if (session != null && _focusedCar != null)
        {
            _camCenter = new GodotVec2((float)_focusedCar.Position.X, (float)_focusedCar.Position.Y);
        }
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
        _speedZoom = 1.0f;
        _dynamic2PZoom = 1.0f;
        if (mode != CameraViewMode.TopDown2DRacing)
        {
            _camAngleRad = 0.0f;
        }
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
        UpdateEffects(dt);
        UpdateRaceBanner(dt);
        UpdateCameraTarget(dt);
        QueueRedraw();
    }

    private void UpdateRaceBanner(float dt)
    {
        if (_session == null) return;
        if (_session.RadioLog.Count > _lastRadioSeenCount)
        {
            var latest = _session.RadioLog[_session.RadioLog.Count - 1];
            _lastRadioSeenCount = _session.RadioLog.Count;
            _raceBannerText = $"{latest.Sender}: {latest.Text}";
            _raceBannerColor = latest.Severity == "WARN" ? _palette.Warning : _palette.SecondaryAccent;
            _raceBannerTimer = 4.0f;
        }
        else if (_raceBannerTimer > 0.0f)
        {
            _raceBannerTimer = Math.Max(0.0f, _raceBannerTimer - dt);
        }
    }

    private void BuildDecorCache(F1Session? session)
    {
        _asphaltGrain.Clear();
        _gravelPebbles.Clear();
        _grassTufts.Clear();
        _grandstands.Clear();
        _garages.Clear();
        _tireStacks.Clear();
        if (session == null) return;

        var spline = session.Spline;
        var circuit = session.Circuit;
        var rng = new Random(circuit.Id.GetHashCode(StringComparison.Ordinal) ^ 0x2D5F);
        double halfTrack = circuit.TrackWidthM * 0.5;
        int n = spline.Samples.Count;

        // 1. Grano sutil de asfalto, piedrecillas de grava y mata de césped
        for (int i = 0; i < n; i++)
        {
            var s = spline.Samples[i];
            for (int k = 0; k < 2; k++)
            {
                double off = (rng.NextDouble() * 2.0 - 1.0) * (halfTrack * 0.88);
                double along = (rng.NextDouble() - 0.5) * 6.0;
                _asphaltGrain.Add(new DecorDot
                {
                    Pos = s.Position + s.Normal * off + s.Tangent * along,
                    Size = 0.25f + (float)rng.NextDouble() * 0.35f,
                    Alt = rng.NextDouble() > 0.45
                });
            }

            if (i % 2 == 0)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    double gOff = side * (halfTrack + 1.8 + rng.NextDouble() * 5.2);
                    double gAlong = (rng.NextDouble() - 0.5) * 8.0;
                    _gravelPebbles.Add(new DecorDot
                    {
                        Pos = s.Position + s.Normal * gOff + s.Tangent * gAlong,
                        Size = 0.32f + (float)rng.NextDouble() * 0.42f,
                        Alt = rng.NextDouble() > 0.5
                    });

                    double grOff = side * (halfTrack + 12.0 + rng.NextDouble() * 24.0);
                    _grassTufts.Add(new DecorDot
                    {
                        Pos = s.Position + s.Normal * grOff + s.Tangent * gAlong,
                        Size = 0.55f + (float)rng.NextDouble() * 0.70f,
                        Alt = rng.NextDouble() > 0.5
                    });
                }
            }

            // 2. Barreras de neumáticos en curvas pronunciadas
            if (Math.Abs(s.Curvature) > 0.0052 && i % 2 == 0)
            {
                double outerSide = s.Curvature >= 0 ? -1.0 : 1.0;
                _tireStacks.Add(new TireStackDef
                {
                    Pos = s.Position + s.Normal * (outerSide * (halfTrack + 9.2)),
                    IsRed = ((i / 2) % 2) == 0
                });
            }
        }

        // 3. Garajes de los 10 equipos junto a la calle de boxes
        double pitStart = circuit.PitEntryT;
        double pitSpan = TrackSpline.ForwardDeltaT(circuit.PitEntryT, circuit.PitExitT);
        double pitSide = circuit.PitLaneSide;
        double pitLaneDist = circuit.TrackWidthM * 0.92;
        for (int t = 0; t < TeamCatalog.Teams.Count; t++)
        {
            double frac = 0.20 + 0.60 * ((double)t / Math.Max(1, TeamCatalog.Teams.Count - 1));
            double normT = TrackSpline.WrapT(pitStart + pitSpan * frac);
            var s = spline.SampleAt(normT);
            double boxDist = pitLaneDist;
            double garageDist = pitLaneDist + Math.Max(7.0, circuit.TrackWidthM * 0.48);
            _garages.Add(new GarageDef
            {
                Center = s.Position + s.Normal * (pitSide * garageDist),
                BoxCenter = s.Position + s.Normal * (pitSide * boxDist),
                Tangent = s.Tangent,
                Normal = s.Normal * pitSide,
                TeamIndex = t,
                LengthM = 8.4f,
                DepthM = 5.4f
            });
        }

        // 4. Tribunas en la recta de meta y en 3 curvas destacadas
        double oppositeSide = -circuit.PitLaneSide;
        var sMain = spline.SampleAt(0.015);
        _grandstands.Add(new GrandstandDef
        {
            Center = sMain.Position + sMain.Normal * (oppositeSide * (halfTrack + 17.5)),
            Tangent = sMain.Tangent,
            Normal = sMain.Normal * oppositeSide,
            LengthM = 62.0f,
            DepthM = 11.5f,
            Seed = 101
        });
        var sMain2 = spline.SampleAt(0.955);
        _grandstands.Add(new GrandstandDef
        {
            Center = sMain2.Position + sMain2.Normal * (oppositeSide * (halfTrack + 17.5)),
            Tangent = sMain2.Tangent,
            Normal = sMain2.Normal * oppositeSide,
            LengthM = 46.0f,
            DepthM = 10.5f,
            Seed = 202
        });

        double[] probeTs = { 0.24, 0.52, 0.76 };
        for (int g = 0; g < probeTs.Length; g++)
        {
            var sg = spline.SampleAt(probeTs[g]);
            double side = sg.Curvature >= 0 ? -1.0 : 1.0;
            _grandstands.Add(new GrandstandDef
            {
                Center = sg.Position + sg.Normal * (side * (halfTrack + 18.0)),
                Tangent = sg.Tangent,
                Normal = sg.Normal * side,
                LengthM = 38.0f,
                DepthM = 9.5f,
                Seed = 303 + g * 71
            });
        }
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

            bool offTrack = SurfaceModel.IsOffTrack(car.Surface);
            bool isSkidding = (offTrack && car.SpeedKmh > 18.0) ||
                              (car.SpeedKmh > 42.0 && (car.SlipAngleDeg > 5.8 || (car.Brake > 0.52 && car.SpeedKmh > 65.0)));
            if (isSkidding && _lastRearTirePos.TryGetValue(car.Code, out var prev))
            {
                double distSq = rl.DistanceSquaredTo(prev.RearLeft);
                if (distSq > 0.22 && distSq < 180.0)
                {
                    Color baseCol = car.Surface switch
                    {
                        SurfaceType.Gravel => new Color("#5A492C"),
                        SurfaceType.Grass => new Color("#2B2616"),
                        _ => new Color("#0A0A0D")
                    };
                    float intensity = offTrack
                        ? 0.42f
                        : Mathf.Clamp((float)(car.SlipAngleDeg / 20.0 + car.Brake * 0.45), 0.20f, 0.58f);
                    AddSkidSegment(prev.RearLeft, rl, intensity, baseCol);
                    AddSkidSegment(prev.RearRight, rr, intensity, baseCol);
                }
            }

            _lastRearTirePos[car.Code] = (rl, rr);
        }
    }

    private void AddSkidSegment(Vec2 from, Vec2 to, float intensity, Color baseColor)
    {
        if (_skidMarks.Count >= MaxSkidSegments)
        {
            _skidMarks.RemoveAt(0);
        }
        _skidMarks.Add(new SkidSegment { From = from, To = to, Intensity = intensity, BaseColor = baseColor });
    }

    private void UpdateEffects(float dt)
    {
        if (_session == null || _session.Paused) return;

        // Actualizar partículas activas
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Pos += p.Vel * dt;
            p.Vel *= Math.Max(0.0, 1.0 - (p.Kind == ParticleKind.Spark ? 1.8 : 2.8) * dt);
            if (p.Kind is ParticleKind.Smoke or ParticleKind.Dust or ParticleKind.Spray)
            {
                p.Size += dt * (p.Kind == ParticleKind.Smoke ? 2.6f : 1.9f);
            }
            _particles[i] = p;
        }

        if (ReducedMotion || !_session.LightsOut || CameraMode is CameraViewMode.MapaCircuito or CameraViewMode.Arcade3D)
        {
            return;
        }

        _fxAccum += dt;
        if (_fxAccum < 0.032f) return;
        _fxAccum = 0.0f;

        bool isWet = _session.Wetness > 0.16;
        for (int i = 0; i < _session.Cars.Count; i++)
        {
            var car = _session.Cars[i];
            if (car.PitTimer > 0.0) continue;

            // Ignorar coches muy lejos del foco en vistas cenitales
            if (car.Position.DistanceSquaredTo(new Vec2(_camCenter.X, _camCenter.Y)) > 260.0 * 260.0)
            {
                continue;
            }

            var fwd = Vec2.FromAngle(car.HeadingRad);
            var right = fwd.PerpRight;
            var rearL = car.Position - fwd * 1.9 - right * 0.9;
            var rearR = car.Position - fwd * 1.9 + right * 0.9;

            // Humo de neumático al bloquear o derrapar en asfalto/piano
            bool drifting = !car.InPitLane && !SurfaceModel.IsOffTrack(car.Surface) &&
                            car.SpeedKmh > 48.0 && (car.SlipAngleDeg > 6.5 || (car.Brake > 0.55 && car.SpeedKmh > 65.0));
            if (drifting)
            {
                var smokeCol = new Color(0.92f, 0.93f, 0.96f, 0.42f);
                SpawnParticle(rearL, -fwd * 2.5 + right * Jitter(2.0), 0.55f, 0.85f, smokeCol, ParticleKind.Smoke);
                SpawnParticle(rearR, -fwd * 2.5 + right * Jitter(2.0), 0.55f, 0.85f, smokeCol, ParticleKind.Smoke);
            }

            // Polvo fuera de pista (grava / césped)
            if (SurfaceModel.IsOffTrack(car.Surface) && car.SpeedKmh > 18.0)
            {
                Color dustCol = car.Surface == SurfaceType.Gravel
                    ? new Color(0.76f, 0.66f, 0.47f, 0.54f)
                    : new Color(0.45f, 0.54f, 0.30f, 0.46f);
                SpawnParticle(rearL, -fwd * 3.8 + right * Jitter(3.0), 0.62f, 1.0f, dustCol, ParticleKind.Dust);
                SpawnParticle(rearR, -fwd * 3.8 + right * Jitter(3.0), 0.62f, 1.0f, dustCol, ParticleKind.Dust);
            }

            // Estela de lluvia
            if (isWet && car.SpeedKmh > 55.0 && !car.InPitLane)
            {
                float sprayA = Mathf.Clamp((float)_session.Wetness * 0.38f, 0.14f, 0.38f);
                var sprayCol = new Color(0.78f, 0.90f, 1.0f, sprayA);
                SpawnParticle(rearL, -fwd * 6.5 + right * Jitter(2.6), 0.38f, 0.72f, sprayCol, ParticleKind.Spray);
                SpawnParticle(rearR, -fwd * 6.5 + right * Jitter(2.6), 0.38f, 0.72f, sprayCol, ParticleKind.Spray);
            }

            // Chispas al rozar o impactar
            if (car.ImpactFlash > 0.15)
            {
                int count = car.ImpactFlash > 0.6 ? 5 : 2;
                for (int s = 0; s < count; s++)
                {
                    double ang = _fxRng.NextDouble() * Math.Tau;
                    double spd = 8.0 + _fxRng.NextDouble() * 16.0;
                    var sparkCol = s % 2 == 0 ? new Color("#FDE047") : new Color("#FB923C");
                    SpawnParticle(car.Position + Vec2.FromAngle(ang) * 1.4, Vec2.FromAngle(ang) * spd, 0.24f, 0.55f, sparkCol, ParticleKind.Spark);
                }
            }
            else if (car.Surface == SurfaceType.Kerb && car.SpeedKmh > 140.0 && _fxRng.NextDouble() < 0.35)
            {
                SpawnParticle(car.Position - fwd * 1.4, -fwd * 10.0 + right * Jitter(4.5), 0.18f, 0.45f, new Color("#FDE047"), ParticleKind.Spark);
            }
        }
    }

    private double Jitter(double amp) => (_fxRng.NextDouble() * 2.0 - 1.0) * amp;

    private void SpawnParticle(Vec2 pos, Vec2 vel, float life, float size, Color color, ParticleKind kind)
    {
        if (_particles.Count >= MaxParticles)
        {
            _particles.RemoveAt(0);
        }
        _particles.Add(new Particle
        {
            Pos = pos,
            Vel = vel,
            Age = 0.0f,
            Life = life,
            Size = size,
            Color = color,
            Kind = kind
        });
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
        float desiredSpeedZoom = 1.0f;
        float desiredAngle = 0.0f;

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
                // Look-ahead suave anticipando la velocidad del coche
                var velLook = new GodotVec2((float)focusCar.Velocity.X * 0.42f, (float)focusCar.Velocity.Y * 0.42f);
                if (velLook.Length() > 88f) velLook = velLook.Normalized() * 88f;
                desired = new GodotVec2((float)focusCar.Position.X, (float)focusCar.Position.Y) + velLook;

                // Zoom dinámico con la velocidad: más cerca en curva lenta, más amplio a fondo en recta
                desiredSpeedZoom = Mathf.Clamp(1.16f - (float)(focusCar.SpeedKmh / 350.0) * 0.36f, 0.78f, 1.16f);

                if (RotateWithCar)
                {
                    desiredAngle = -(float)(focusCar.HeadingRad + Math.PI * 0.5);
                }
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
        float zoomLerp = ReducedMotion ? 1.0f : Mathf.Clamp(dt * 3.8f, 0.0f, 1.0f);
        _camCenter = _camCenter.Lerp(desired, lerp);
        _speedZoom = Mathf.Lerp(_speedZoom, desiredSpeedZoom, zoomLerp);
        _dynamic2PZoom = Mathf.Lerp(_dynamic2PZoom, desired2PZoom, ReducedMotion ? 1.0f : Mathf.Clamp(dt * 5.0f, 0.0f, 1.0f));
        float angleDiff = (float)WrapAngleRad(desiredAngle - _camAngleRad);
        _camAngleRad += angleDiff * (ReducedMotion ? 1.0f : Mathf.Clamp(dt * 6.5f, 0.0f, 1.0f));
    }

    private float PixelsPerMeter => CameraMode switch
    {
        CameraViewMode.TopDown2DRacing => TopDown2DRacingPixelsPerMeter * _speedZoom * _dynamic2PZoom * _zoom,
        CameraViewMode.Arcade2D => Close2DPixelsPerMeter * _zoom,
        _ => _basePixelsPerMeter * _zoom
    };

    /// <summary>Coordenada relativa al centro de cámara en píxeles (sin rotación).</summary>
    private GodotVec2 WorldToLocal(Vec2 world)
    {
        float ppm = PixelsPerMeter;
        return new GodotVec2(
            ((float)world.X - _camCenter.X) * ppm,
            ((float)world.Y - _camCenter.Y) * ppm);
    }

    private GodotVec2 WorldToScreen(Vec2 world)
    {
        var local = WorldToLocal(world);
        if (MathF.Abs(_camAngleRad) > 0.0001f)
        {
            local = local.Rotated(_camAngleRad);
        }
        return Size * 0.5f + local;
    }

    private float VisibleWorldRadiusM()
    {
        float halfDiag = Size.Length() * 0.5f + 90f;
        return halfDiag / Math.Max(0.05f, PixelsPerMeter);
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

        // Elementos comunes en espacio de pantalla (siempre derechos): lluvia, semáforo, bandera, avisos, HUD UR2D y minimapa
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

        if (CameraMode is CameraViewMode.TopDown2DRacing or CameraViewMode.Arcade2D)
        {
            DrawUr2DHud(_session);
            DrawOffTrackWarning(_session);
        }

        if (_raceBannerTimer > 0.0f && !string.IsNullOrEmpty(_raceBannerText))
        {
            DrawRaceBanner();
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
        SafeDrawColoredPolygon(hillPts.ToArray(), sky.HillA);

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
        SafeDrawColoredPolygon(sidepodPts, primary);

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
        SafeDrawColoredPolygon(engineCover, primary);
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
        float visRadM = VisibleWorldRadiusM();
        float visRadSq = visRadM * visRadM;
        var camWorld = new Vec2(_camCenter.X, _camCenter.Y);
        float trackPxW = isCloseArcade
            ? Math.Max(is2DRacingStyle ? 52f : 80f, (float)circuit.TrackWidthM * ppm)
            : Math.Max(14f, (float)circuit.TrackWidthM * ppm);

        bool rotating = MathF.Abs(_camAngleRad) > 0.0001f;
        DrawSetTransform(Size * 0.5f, _camAngleRad, GodotVec2.One);

        if (is2DRacingStyle)
        {
            DrawGrassStripesLocal(ppm, rotating);
            DrawDecorDots(_grassTufts, camWorld, visRadSq, ppm,
                _palette.Id == F1PaletteId.HighContrast ? new Color("#1A1A1A") : _palette.Grass.Darkened(0.18f),
                _palette.Id == F1PaletteId.HighContrast ? new Color("#262626") : _palette.Grass.Lightened(0.12f));
        }

        int n = spline.Samples.Count;
        var centerPts = new GodotVec2[n + 1];
        for (int i = 0; i < n; i++)
        {
            centerPts[i] = WorldToLocal(spline.Samples[i].Position);
        }
        centerPts[n] = centerPts[0];

        // Escapatoria de grava (más ancha y arenosa en modo 2D Racing) + muros / barreras exteriores + borde blanco
        if (is2DRacingStyle)
        {
            Color gravelCol = _palette.Id == F1PaletteId.HighContrast
                ? new Color("#333333")
                : (_palette.Id == F1PaletteId.PitWallP31
                    ? new Color("#183222")
                    : new Color("#B9A276").Darkened(0.10f));
            Color barrierCol = _palette.Id == F1PaletteId.HighContrast ? _palette.Warning : new Color("#E2E8F0");
            float barrierW = trackPxW + Math.Max(28f, 19.2f * ppm);
            SafeDrawPolyline(centerPts, barrierCol, barrierW + Math.Max(4f, 1.8f * ppm), true);
            SafeDrawPolyline(centerPts, gravelCol, trackPxW + Math.Max(24f, 16.5f * ppm), true);
            DrawDecorDots(_gravelPebbles, camWorld, visRadSq, ppm,
                gravelCol.Darkened(0.18f), gravelCol.Lightened(0.14f));
            SafeDrawPolyline(centerPts, _palette.Border, trackPxW + Math.Max(8f, 2.4f * ppm), true);
        }
        else
        {
            SafeDrawPolyline(centerPts, _palette.AsphaltEdge, trackPxW + (isCloseArcade ? 28f : 8f), true);
        }

        DrawPitLaneRibbonLocal(spline, circuit, trackPxW, ppm, is2DRacingStyle);

        // Borde exterior blanco nítido del asfalto + asfalto principal + grano procedural
        if (is2DRacingStyle)
        {
            Color edgeWhite = _palette.Id == F1PaletteId.PitWallP31 ? _palette.TextPrimary : new Color("#F1F5F9");
            SafeDrawPolyline(centerPts, edgeWhite, trackPxW + Math.Max(4f, 0.9f * ppm), true);
        }
        SafeDrawPolyline(centerPts, _palette.Asphalt, trackPxW, true);

        if (is2DRacingStyle)
        {
            DrawDecorDots(_asphaltGrain, camWorld, visRadSq, ppm,
                _palette.Asphalt.Darkened(0.16f), _palette.Asphalt.Lightened(0.12f));
            DrawRubberGrooveLocal(spline, circuit, ppm);
            DrawCenterDashedLineLocal(spline, ppm);
        }

        DrawKerbsLocal(spline, circuit, ppm, trackPxW, is2DRacingStyle);
        DrawDrsZonesLocal(spline, circuit, trackPxW);

        if (ShowRacingLine)
        {
            DrawRacingLineLocal(spline, circuit, ppm);
        }

        if (is2DRacingStyle)
        {
            DrawStartingGridBoxesLocal(spline, circuit, ppm);
            DrawOuterBarriersAndTireStacksLocal(spline, circuit, camWorld, visRadSq, ppm);
            DrawGaragesLocal(camWorld, visRadSq, ppm);
            DrawGrandstandsLocal(camWorld, visRadSq, ppm);
        }

        DrawStartFinishLineLocal(spline, circuit, ppm, trackPxW);

        // Marcas persistentes de neumático (skid marks / surcos de grava y césped)
        if (_skidMarks.Count > 0 && (is2DRacingStyle || isCloseArcade))
        {
            DrawSkidMarksLocal(camWorld, visRadSq, ppm);
        }

        // Partículas bajo/detrás de los coches (humo, polvo, agua)
        if (is2DRacingStyle || isCloseArcade)
        {
            DrawParticlesLocal(camWorld, visRadSq, ppm, sparksOnly: false);
        }

        // Coche fantasma translúcido de la mejor vuelta (cualquier modo si está activado)
        if (GhostEnabled && session.PlayerCar.TotalProgress >= 0.0 &&
            (session.BestLapGhost.Count > 1 || session.BestGhostLap.Count > 1))
        {
            var sample = session.SampleBestLapGhost(session.PlayerCar.CurrentLapTime);
            if (sample.HasValue)
            {
                var ghostFrame = new GhostFrame(sample.Value.LapTime, new Vec2(sample.Value.X, sample.Value.Y), sample.Value.Heading, 0.0, false);
                DrawGhostCar2DLocal(ghostFrame, ppm, isCloseArcade);
            }
            else
            {
                var ghost = session.SampleGhostFrame(session.PlayerCar.CurrentLapTime);
                if (ghost.HasValue)
                {
                    DrawGhostCar2DLocal(ghost.Value, ppm, isCloseArcade);
                }
            }
        }

        // Estelas de rebufo aerodinámico
        if (is2DRacingStyle || isCloseArcade)
        {
            DrawSlipstreamTrailsLocal(session, ppm);
        }

        DrawCars2DLocal(session, ppm, isCloseArcade, is2DRacingStyle);

        // Chispas brillantes sobre los coches
        if (is2DRacingStyle || isCloseArcade)
        {
            DrawParticlesLocal(camWorld, visRadSq, ppm, sparksOnly: true);
        }

        // Restaurar transformación para dibujar etiquetas y HUD siempre derechos
        DrawSetTransform(GodotVec2.Zero, 0.0f, GodotVec2.One);

        DrawCornerLabels(spline, circuit);
        DrawCarTagsScreenSpace(session, ppm, isCloseArcade, is2DRacingStyle);
    }

    private void DrawGrassStripesLocal(float ppm, bool rotating)
    {
        float stripeWorldM = 30f;
        float stripePx = stripeWorldM * ppm;
        if (stripePx < 8f) return;

        float span = rotating ? Size.Length() * 0.85f : Math.Max(Size.X, Size.Y) * 0.65f;
        Color stripeCol = _palette.Id == F1PaletteId.HighContrast
            ? new Color("#0D0D0D")
            : _palette.Grass.Lightened(0.055f);

        float startWorldX = MathF.Floor((_camCenter.X - span / ppm) / (stripeWorldM * 2f)) * (stripeWorldM * 2f);
        float endWorldX = _camCenter.X + span / ppm + stripeWorldM * 2f;
        for (float wx = startWorldX; wx < endWorldX; wx += stripeWorldM * 2f)
        {
            float lx = (wx - _camCenter.X) * ppm;
            DrawRect(new Rect2(lx, -span, stripePx, span * 2f), stripeCol, true);
        }
    }

    private void DrawDecorDots(List<DecorDot> dots, Vec2 camWorld, float visRadSq, float ppm, Color colA, Color colB)
    {
        if (ppm < 1.2f) return;
        for (int i = 0; i < dots.Count; i++)
        {
            var d = dots[i];
            if (d.Pos.DistanceSquaredTo(camWorld) > visRadSq) continue;
            var lp = WorldToLocal(d.Pos);
            float r = Math.Max(0.9f, d.Size * ppm);
            DrawCircle(lp, r, d.Alt ? colB : colA);
        }
    }

    private void DrawRubberGrooveLocal(TrackSpline spline, CircuitDefinition circuit, float ppm)
    {
        int n = spline.Samples.Count;
        double maxOffset = circuit.TrackWidthM * 0.24;
        var grooveCol = _palette.Id == F1PaletteId.HighContrast
            ? new Color(1f, 1f, 1f, 0.08f)
            : new Color(0.04f, 0.05f, 0.07f, 0.24f);
        float grooveW = Math.Max(4f, (float)circuit.TrackWidthM * 0.34f * ppm);
        for (int i = 0; i < n; i += 2)
        {
            var s = spline.Samples[i];
            var next = spline.Samples[(i + 2) % n];
            double offA = Math.Clamp(s.Curvature * 140.0, -1.0, 1.0) * maxOffset;
            double offB = Math.Clamp(next.Curvature * 140.0, -1.0, 1.0) * maxOffset;
            DrawLine(
                WorldToLocal(s.Position + s.Normal * offA),
                WorldToLocal(next.Position + next.Normal * offB),
                grooveCol, grooveW, true);
        }
    }

    private void DrawCenterDashedLineLocal(TrackSpline spline, float ppm)
    {
        var col = new Color(1, 1, 1, _palette.Id == F1PaletteId.HighContrast ? 0.42f : 0.22f);
        float w = Math.Max(1.2f, 0.32f * ppm);
        int n = spline.Samples.Count;
        for (int i = 0; i < n; i += 4)
        {
            var p1 = WorldToLocal(spline.Samples[i].Position);
            var p2 = WorldToLocal(spline.Samples[(i + 2) % n].Position);
            DrawLine(p1, p2, col, w, true);
        }
    }

    private void DrawStartingGridBoxesLocal(TrackSpline spline, CircuitDefinition circuit, float ppm)
    {
        if (ppm < 1.8f) return;
        Color paint = _palette.Id == F1PaletteId.PitWallP31 ? _palette.TextPrimary : new Color(0.96f, 0.98f, 1.0f, 0.90f);
        float stroke = Math.Max(1.4f, 0.24f * ppm);
        float boxLen = 4.6f * ppm;
        float boxWid = 2.6f * ppm;

        for (int i = 0; i < 20; i++)
        {
            double slotDistM = 14.0 + i * 9.5;
            double startT = TrackSpline.WrapT(1.0 - slotDistM / spline.TotalLengthM);
            double lateral = (i % 2 == 0 ? -1.0 : 1.0) * Math.Min(3.4, circuit.TrackWidthM * 0.24);
            var s = spline.SampleAt(startT);
            var c = WorldToLocal(s.Position + s.Normal * lateral);
            var fwd = new GodotVec2((float)s.Tangent.X, (float)s.Tangent.Y);
            var right = new GodotVec2((float)s.Normal.X, (float)s.Normal.Y);

            var fl = c + fwd * (boxLen * 0.5f) - right * (boxWid * 0.5f);
            var fr = c + fwd * (boxLen * 0.5f) + right * (boxWid * 0.5f);
            var bl = c - fwd * (boxLen * 0.35f) - right * (boxWid * 0.5f);
            var br = c - fwd * (boxLen * 0.35f) + right * (boxWid * 0.5f);
            SafeDrawPolyline(new[] { bl, fl, fr, br }, paint, stroke, true);
        }
    }

    private void DrawOuterBarriersAndTireStacksLocal(TrackSpline spline, CircuitDefinition circuit, Vec2 camWorld, float visRadSq, float ppm)
    {
        if (ppm < 1.8f) return;
        double half = circuit.TrackWidthM * 0.5;
        int n = spline.Samples.Count;
        float wallDist = (float)(half + 9.4);
        float wallW = Math.Max(2.5f, 1.0f * ppm);
        Color colA = _palette.Id == F1PaletteId.HighContrast ? _palette.Warning : _palette.KerbRed;
        Color colB = _palette.Id == F1PaletteId.HighContrast ? new Color("#111111") : _palette.KerbWhite;

        for (int i = 0; i < n; i += 2)
        {
            var s = spline.Samples[i];
            if (s.Position.DistanceSquaredTo(camWorld) > visRadSq) continue;
            var next = spline.Samples[(i + 2) % n];
            Color segCol = ((i / 2) % 2 == 0) ? colA : colB;
            DrawLine(WorldToLocal(s.Position + s.Normal * wallDist), WorldToLocal(next.Position + next.Normal * wallDist), segCol, wallW, true);
            DrawLine(WorldToLocal(s.Position - s.Normal * wallDist), WorldToLocal(next.Position - next.Normal * wallDist), segCol, wallW, true);
        }

        // Pilas de neumáticos en curvas cerradas
        float tireR = Math.Max(2.2f, 1.15f * ppm);
        for (int i = 0; i < _tireStacks.Count; i++)
        {
            var ts = _tireStacks[i];
            if (ts.Pos.DistanceSquaredTo(camWorld) > visRadSq) continue;
            var lp = WorldToLocal(ts.Pos);
            DrawCircle(lp + new GodotVec2(1.5f, 1.5f), tireR, new Color(0, 0, 0, 0.35f));
            DrawCircle(lp, tireR, new Color("#111318"));
            DrawCircle(lp, tireR * 0.58f, ts.IsRed ? _palette.KerbRed : _palette.KerbWhite);
        }
    }

    private void DrawGaragesLocal(Vec2 camWorld, float visRadSq, float ppm)
    {
        if (ppm < 1.8f) return;
        for (int i = 0; i < _garages.Count; i++)
        {
            var g = _garages[i];
            if (g.Center.DistanceSquaredTo(camWorld) > visRadSq) continue;
            var team = TeamCatalog.Teams[g.TeamIndex];
            var primary = GameTheme.ParseHex(team.PrimaryHex, _palette.PrimaryAccent);
            var secondary = GameTheme.ParseHex(team.SecondaryHex, Colors.White);

            var c = WorldToLocal(g.Center);
            var tang = new GodotVec2((float)g.Tangent.X, (float)g.Tangent.Y);
            var norm = new GodotVec2((float)g.Normal.X, (float)g.Normal.Y);
            float hw = g.LengthM * 0.5f * ppm;
            float hd = g.DepthM * 0.5f * ppm;

            var shadow = new GodotVec2(3f, 3f);
            var p0 = c - tang * hw - norm * hd;
            var p1 = c + tang * hw - norm * hd;
            var p2 = c + tang * hw + norm * hd;
            var p3 = c - tang * hw + norm * hd;

            SafeDrawColoredPolygon(new[] { p0 + shadow, p1 + shadow, p2 + shadow, p3 + shadow }, new Color(0, 0, 0, 0.42f));
            SafeDrawColoredPolygon(new[] { p0, p1, p2, p3 }, new Color("#1E242D"));
            // Toldo/franja frontal con el color de la escudería
            DrawLine(p0, p1, primary, Math.Max(3.0f, 1.4f * ppm), true);
            DrawLine(p0 - norm * (0.2f * ppm), p1 - norm * (0.2f * ppm), secondary, Math.Max(1.4f, 0.45f * ppm), true);
            SafeDrawPolyline(new[] { p0, p1, p2, p3, p0 }, _palette.Border, Math.Max(1.0f, 0.2f * ppm), true);

            // Cajón blanco pintado en el carril de boxes frente al garaje
            var bc = WorldToLocal(g.BoxCenter);
            float bw = 3.2f * ppm;
            float bd = 1.6f * ppm;
            var b0 = bc - tang * bw - norm * bd;
            var b1 = bc + tang * bw - norm * bd;
            var b2 = bc + tang * bw + norm * bd;
            var b3 = bc - tang * bw + norm * bd;
            SafeDrawPolyline(new[] { b0, b1, b2, b3, b0 }, new Color(1, 1, 1, 0.72f), Math.Max(1.0f, 0.18f * ppm), true);
        }
    }

    private void DrawGrandstandsLocal(Vec2 camWorld, float visRadSq, float ppm)
    {
        if (ppm < 1.2f) return;
        for (int i = 0; i < _grandstands.Count; i++)
        {
            var g = _grandstands[i];
            if (g.Center.DistanceSquaredTo(camWorld) > visRadSq) continue;

            var c = WorldToLocal(g.Center);
            var tang = new GodotVec2((float)g.Tangent.X, (float)g.Tangent.Y);
            var norm = new GodotVec2((float)g.Normal.X, (float)g.Normal.Y);
            float hl = g.LengthM * 0.5f * ppm;
            float hd = g.DepthM * 0.5f * ppm;

            var p0 = c - tang * hl - norm * hd;
            var p1 = c + tang * hl - norm * hd;
            var p2 = c + tang * hl + norm * hd;
            var p3 = c - tang * hl + norm * hd;

            // Sombra
            var shadow = new GodotVec2(4f, 4f);
            SafeDrawColoredPolygon(new[] { p0 + shadow, p1 + shadow, p2 + shadow, p3 + shadow }, new Color(0, 0, 0, 0.45f));

            // Base de gradas
            SafeDrawColoredPolygon(new[] { p0, p1, p2, p3 }, _palette.Id == F1PaletteId.HighContrast ? new Color("#1F1F1F") : new Color("#334155"));

            // Filas escalonadas con puntos de público
            int rows = 4;
            var crowdRng = new Random(g.Seed);
            Color[] crowdColors = { new("#EF4444"), new("#FACC15"), new("#38BDF8"), new("#F8FAFC"), new("#22C55E"), new("#FB923C") };
            for (int r = 0; r < rows; r++)
            {
                float frac = -0.82f + r * 0.52f;
                var rowA = c - tang * (hl * 0.94f) + norm * (hd * frac);
                var rowB = c + tang * (hl * 0.94f) + norm * (hd * frac);
                DrawLine(rowA, rowB, new Color(0.10f, 0.14f, 0.20f, 0.85f), Math.Max(1.0f, 0.28f * ppm), true);

                if (ppm >= 2.2f)
                {
                    int seats = Math.Clamp((int)(g.LengthM / 2.2f), 8, 28);
                    for (int s = 0; s < seats; s++)
                    {
                        if (crowdRng.NextDouble() < 0.22) continue;
                        float tf = -0.88f + 1.76f * (float)s / Math.Max(1, seats - 1);
                        var sp = c + tang * (hl * tf) + norm * (hd * frac);
                        DrawCircle(sp, Math.Max(1.0f, 0.58f * ppm), crowdColors[crowdRng.Next(crowdColors.Length)]);
                    }
                }
            }

            // Borde del techo/pabellón
            DrawLine(p0, p1, _palette.PrimaryAccent, Math.Max(2.0f, 0.7f * ppm), true);
            SafeDrawPolyline(new[] { p0, p1, p2, p3, p0 }, _palette.Border, Math.Max(1.2f, 0.25f * ppm), true);
        }
    }

    private void DrawSkidMarksLocal(Vec2 camWorld, float visRadSq, float ppm)
    {
        float w = Math.Max(1.5f, 0.44f * ppm);
        int count = _skidMarks.Count;
        for (int i = 0; i < count; i++)
        {
            var sk = _skidMarks[i];
            if (sk.From.DistanceSquaredTo(camWorld) > visRadSq) continue;
            float ageFade = count > 200 ? Math.Clamp((float)(i + 150) / count, 0.22f, 1.0f) : 1.0f;
            var col = new Color(sk.BaseColor.R, sk.BaseColor.G, sk.BaseColor.B, sk.Intensity * ageFade);
            DrawLine(WorldToLocal(sk.From), WorldToLocal(sk.To), col, w, true);
        }
    }

    private void DrawParticlesLocal(Vec2 camWorld, float visRadSq, float ppm, bool sparksOnly)
    {
        for (int i = 0; i < _particles.Count; i++)
        {
            var p = _particles[i];
            bool isSpark = p.Kind == ParticleKind.Spark;
            if (isSpark != sparksOnly) continue;
            if (p.Pos.DistanceSquaredTo(camWorld) > visRadSq) continue;

            float lifeFrac = Math.Clamp(1.0f - p.Age / p.Life, 0.0f, 1.0f);
            var lp = WorldToLocal(p.Pos);
            if (isSpark)
            {
                var velLocal = new GodotVec2((float)p.Vel.X, (float)p.Vel.Y) * (ppm * 0.045f);
                DrawLine(lp, lp + velLocal, new Color(p.Color.R, p.Color.G, p.Color.B, lifeFrac), Math.Max(1.6f, 0.24f * ppm), true);
            }
            else
            {
                float r = Math.Max(2.0f, p.Size * ppm);
                DrawCircle(lp, r, new Color(p.Color.R, p.Color.G, p.Color.B, p.Color.A * lifeFrac));
            }
        }
    }

    private void DrawSlipstreamTrailsLocal(F1Session session, float ppm)
    {
        float alphaPulse = ReducedMotion ? 0.42f : (0.28f + 0.16f * MathF.Sin(_speedLinePhase * Mathf.Tau));
        var col = new Color(_palette.SecondaryAccent, alphaPulse);
        for (int i = 0; i < session.Cars.Count; i++)
        {
            var car = session.Cars[i];
            if (!car.SlipstreamActive || car.InPitLane) continue;
            var fwd = new GodotVec2((float)Math.Cos(car.HeadingRad), (float)Math.Sin(car.HeadingRad));
            var right = new GodotVec2(-fwd.Y, fwd.X);
            var pos = WorldToLocal(car.Position);
            float streakLen = Math.Max(22f, 8.5f * ppm);
            float spread = Math.Max(6f, 1.4f * ppm);
            float dashShift = ReducedMotion ? 0f : (_speedLinePhase * streakLen * 0.45f);

            DrawLine(pos + fwd * (streakLen * 0.85f + dashShift * 0.5f) - right * spread,
                pos + fwd * (streakLen * 0.18f) - right * spread, col, Math.Max(1.8f, 0.35f * ppm), true);
            DrawLine(pos + fwd * (streakLen * 0.85f + dashShift * 0.5f) + right * spread,
                pos + fwd * (streakLen * 0.18f) + right * spread, col, Math.Max(1.8f, 0.35f * ppm), true);
        }
    }

    private void DrawGhostCar2DLocal(GhostFrame ghost, float ppm, bool isCloseArcade)
    {
        var center = WorldToLocal(ghost.Position);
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
        bool hc = _palette.Id == F1PaletteId.HighContrast;
        float pulse = ReducedMotion ? 1.0f : (0.85f + 0.15f * MathF.Sin(_dashAngle * 2.0f));
        Color fillCol = hc
            ? new Color(0.0f, 1.0f, 1.0f, 0.28f)
            : new Color(0.22f, 0.74f, 0.97f, 0.30f * pulse);
        Color wireCol = hc
            ? new Color(1.0f, 1.0f, 1.0f, 0.95f)
            : new Color(0.85f, 0.96f, 1.0f, 0.78f * pulse);
        SafeDrawColoredPolygon(body, fillCol);
        SafeDrawPolyline(new[] { body[0], body[1], body[2], body[3], body[4], body[5], body[6], body[0] },
            wireCol, hc ? 2.2f : 1.6f, true);
        DrawLine(center + fwd * (len * 0.52f) - right * (wid * 0.64f),
            center + fwd * (len * 0.52f) + right * (wid * 0.64f),
            wireCol, Math.Max(1.6f, len * 0.08f), true);
    }

    private void DrawPitLaneRibbonLocal(TrackSpline spline, CircuitDefinition circuit, float trackPxW, float ppm, bool is2DRacingStyle)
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
            pts.Add(WorldToLocal(spline.PointAtOffset(t, off)));
        }

        var arr = pts.ToArray();
        float pitW = Math.Max(6f, trackPxW * 0.48f);
        SafeDrawPolyline(arr, _palette.Border, pitW + 3f, true);
        SafeDrawPolyline(arr, _palette.PitRibbon, pitW, true);

        if (is2DRacingStyle && arr.Length > 6)
        {
            // Línea amarilla de límite de velocidad de boxes
            SafeDrawPolyline(arr, new Color(_palette.Warning, 0.45f), Math.Max(1.2f, 0.25f * ppm), true);
        }
    }

    private void DrawKerbsLocal(TrackSpline spline, CircuitDefinition circuit, float ppm, float trackPxW, bool is2DRacingStyle)
    {
        double half = circuit.TrackWidthM * 0.5;
        int n = spline.Samples.Count;
        float kerbW = Math.Max(is2DRacingStyle ? 4.5f : 3.0f, (is2DRacingStyle ? 2.6f : 2.2f) * ppm);
        double threshold = is2DRacingStyle ? SurfaceModel.KerbCurvatureThreshold : 0.0042;

        for (int i = 0; i < n; i++)
        {
            var s = spline.Samples[i];
            if (Math.Abs(s.Curvature) < threshold) continue;
            var next = spline.Samples[(i + 1) % n];
            double side = s.Curvature >= 0 ? 1.0 : -1.0;
            var p1 = WorldToLocal(s.Position + s.Normal * (half * side));
            var p2 = WorldToLocal(next.Position + next.Normal * (half * side));
            DrawLine(p1, p2, (i % 2 == 0) ? _palette.KerbRed : _palette.KerbWhite, kerbW, true);
            if (is2DRacingStyle && Math.Abs(s.Curvature) > 0.0062)
            {
                var p1o = WorldToLocal(s.Position - s.Normal * (half * side));
                var p2o = WorldToLocal(next.Position - next.Normal * (half * side));
                DrawLine(p1o, p2o, (i % 2 == 0) ? _palette.KerbRed : _palette.KerbWhite, kerbW * 0.85f, true);
            }
        }
        _ = trackPxW;
    }

    private void DrawDrsZonesLocal(TrackSpline spline, CircuitDefinition circuit, float trackPxW)
    {
        double sideOffset = circuit.TrackWidthM * 0.54;
        foreach (var zone in circuit.DrsRanges)
        {
            var pts = new List<GodotVec2>();
            double span = TrackSpline.ForwardDeltaT(zone.StartT, zone.EndT);
            int steps = Math.Max(8, (int)(span * 140));
            for (int i = 0; i <= steps; i++)
            {
                double t = TrackSpline.WrapT(zone.StartT + span * i / steps);
                var s = spline.SampleAt(t);
                pts.Add(WorldToLocal(s.Position + s.Normal * sideOffset));
            }
            if (pts.Count >= 2)
            {
                var arr = pts.ToArray();
                SafeDrawPolyline(arr, new Color(_palette.DrsGreen, 0.34f), Math.Max(5f, trackPxW * 0.22f), true);
                SafeDrawPolyline(arr, _palette.DrsGreen, Math.Max(2.6f, 3.4f), true);
            }
        }
    }

    private void DrawRacingLineLocal(TrackSpline spline, CircuitDefinition circuit, float ppm)
    {
        int n = spline.Samples.Count;
        double maxOffset = circuit.TrackWidthM * 0.28;
        for (int i = 0; i < n; i += 2)
        {
            var s = spline.Samples[i];
            var next = spline.Samples[(i + 1) % n];
            double offsetA = Math.Clamp(s.Curvature * 160.0, -1.0, 1.0) * maxOffset;
            double offsetB = Math.Clamp(next.Curvature * 160.0, -1.0, 1.0) * maxOffset;
            var p1 = WorldToLocal(s.Position + s.Normal * offsetA);
            var p2 = WorldToLocal(next.Position + next.Normal * offsetB);
            double absC = Math.Abs(s.Curvature);
            Color col = absC > 0.0085
                ? new Color(_palette.Critical, 0.78f)
                : (absC > 0.0045 ? new Color(_palette.Warning, 0.62f) : new Color(_palette.SecondaryAccent, 0.40f));
            DrawLine(p1, p2, col, Math.Max(2.0f, 0.62f * ppm), true);
        }
    }

    private void DrawStartFinishLineLocal(TrackSpline spline, CircuitDefinition circuit, float ppm, float trackPxW)
    {
        var s = spline.SampleAt(0.0);
        double halfM = circuit.TrackWidthM * 0.5;
        var pLeft = WorldToLocal(s.Position - s.Normal * halfM);
        var pRight = WorldToLocal(s.Position + s.Normal * halfM);
        var lineVec = pRight - pLeft;
        int squares = 10;
        var sqVec = lineVec / squares;
        var tangPx = new GodotVec2((float)s.Tangent.X, (float)s.Tangent.Y) * Math.Max(5f, trackPxW * 0.09f);

        for (int i = 0; i < squares; i++)
        {
            var basePt = pLeft + sqVec * i;
            var c1 = i % 2 == 0 ? Colors.White : new Color("#111827");
            var c2 = i % 2 == 0 ? new Color("#111827") : Colors.White;
            SafeDrawColoredPolygon(new[] { basePt - tangPx, basePt + sqVec - tangPx, basePt + sqVec, basePt }, c1);
            SafeDrawColoredPolygon(new[] { basePt, basePt + sqVec, basePt + sqVec + tangPx, basePt + tangPx }, c2);
        }
        // Sombra sutil de arco de meta
        if (ppm >= 2.0f)
        {
            DrawLine(pLeft - tangPx * 0.35f, pRight - tangPx * 0.35f, new Color(0, 0, 0, 0.32f), Math.Max(2.0f, 0.6f * ppm), true);
        }
    }

    private void DrawCornerLabels(TrackSpline spline, CircuitDefinition circuit)
    {
        int fontSize = CameraMode == CameraViewMode.Arcade2D ? 14 : 11;
        double offset = circuit.TrackWidthM * 1.25 + 16.0 / Math.Max(0.25, PixelsPerMeter);
        foreach (var label in circuit.CornerLabels)
        {
            var s = spline.SampleAt(label.NormalizedT);
            double side = s.Curvature >= 0 ? -1.0 : 1.0;
            var pos = WorldToScreen(s.Position + s.Normal * (offset * side));
            if (pos.X < -40 || pos.X > Size.X + 40 || pos.Y < -20 || pos.Y > Size.Y + 20) continue;
            DrawString(_font, pos + new GodotVec2(1, 1), label.Name, HorizontalAlignment.Center, -1, fontSize, new Color(0, 0, 0, 0.78f));
            DrawString(_font, pos, label.Name, HorizontalAlignment.Center, -1, fontSize, new Color(_palette.TextPrimary, 0.92f));
        }
    }

    private void DrawCars2DLocal(F1Session session, float ppm, bool isCloseArcade, bool is2DRacingStyle)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < session.Cars.Count; i++)
            {
                var car = session.Cars[i];
                bool isHighlight = car.IsPlayer || car.IsPlayer2 || ReferenceEquals(car, _focusedCar);
                if ((pass == 0 && isHighlight) || (pass == 1 && !isHighlight)) continue;
                DrawSingleCar2DLocal(car, ppm, isHighlight, isCloseArcade, is2DRacingStyle);
            }
        }
    }

    private void DrawWheelRect(GodotVec2 center, GodotVec2 wFwd, GodotVec2 wRight, float wheelLen, float wheelWid, Color compoundCol, bool showStripe)
    {
        float hl = wheelLen * 0.5f;
        float hw = wheelWid * 0.5f;
        var p0 = center + wFwd * hl - wRight * hw;
        var p1 = center + wFwd * hl + wRight * hw;
        var p2 = center - wFwd * hl + wRight * hw;
        var p3 = center - wFwd * hl - wRight * hw;
        SafeDrawColoredPolygon(new[] { p0, p1, p2, p3 }, new Color("#0D0F14"));
        if (showStripe)
        {
            DrawLine(center - wFwd * (hl * 0.72f), center + wFwd * (hl * 0.72f), compoundCol, Math.Max(1.0f, wheelWid * 0.28f), true);
        }
    }

    private void DrawSingleCar2DLocal(CarState car, float ppm, bool isHighlight, bool isCloseArcade, bool is2DRacingStyle)
    {
        var center = WorldToLocal(car.Position);
        float cull = Math.Max(Size.X, Size.Y) * 0.85f + 120f;
        if (center.Length() > cull) return;

        float len = is2DRacingStyle
            ? Math.Max(26f, 5.4f * ppm)
            : (isCloseArcade ? Math.Max(46f, 5.4f * ppm) : Math.Max(14f, 5.4f * ppm));
        float wid = len * 0.45f;

        if (car.IsPlayer)
        {
            DrawRotatingDashedRing(center, Math.Max(20f, len * 0.78f), _palette.SecondaryAccent, 2.4f);
        }
        else if (car.IsPlayer2)
        {
            DrawRotatingDashedRing(center, Math.Max(20f, len * 0.78f), new Color("#FB923C"), 2.4f);
        }
        else if (ReferenceEquals(car, _focusedCar))
        {
            DrawRotatingDashedRing(center, Math.Max(20f, len * 0.72f), _palette.Warning, 2.0f);
        }

        var fwd = new GodotVec2((float)Math.Cos(car.HeadingRad), (float)Math.Sin(car.HeadingRad));
        var right = new GodotVec2(-fwd.Y, fwd.X);

        // Ruedas delanteras giran con el volante
        float steerVis = (float)(car.Steer * CarPhysics.MaxSteerAngleRad * 0.88);
        var fWheelFwd = fwd.Rotated(steerVis);
        var fWheelRight = new GodotVec2(-fWheelFwd.Y, fWheelFwd.X);

        var primary = GameTheme.ParseHex(car.PrimaryHex, _palette.PrimaryAccent);
        var secondary = GameTheme.ParseHex(car.SecondaryHex, Colors.White);
        var accent = GameTheme.ParseHex(car.AccentHex, secondary);
        float pLum = 0.299f * primary.R + 0.587f * primary.G + 0.114f * primary.B;
        var chassisOutline = pLum > 0.65f ? new Color("#0F172A") : new Color(0.96f, 0.98f, 1.0f, 0.78f);
        var tireCol = GameTheme.CompoundColor(car.Compound);

        // Sombra proyectada fija en mundo
        var shadowOffset = new GodotVec2(Math.Max(2.2f, 0.42f * ppm), Math.Max(2.6f, 0.50f * ppm));
        SafeDrawColoredPolygon(new[]
        {
            center + shadowOffset + fwd * (len * 0.56f),
            center + shadowOffset + right * (wid * 0.62f),
            center + shadowOffset - fwd * (len * 0.56f) + right * (wid * 0.50f),
            center + shadowOffset - fwd * (len * 0.56f) - right * (wid * 0.50f),
            center + shadowOffset - right * (wid * 0.62f)
        }, new Color(0, 0, 0, 0.48f));

        // 4 ruedas rectangulares con dirección en eje delantero y banda de compuesto
        float fWx = len * 0.29f;
        float rWx = -len * 0.29f;
        float wy = wid * 0.60f;
        bool stripe = len >= 18f;
        DrawWheelRect(center + fwd * fWx + right * wy, fWheelFwd, fWheelRight, len * 0.21f, wid * 0.24f, tireCol, stripe);
        DrawWheelRect(center + fwd * fWx - right * wy, fWheelFwd, fWheelRight, len * 0.21f, wid * 0.24f, tireCol, stripe);
        DrawWheelRect(center + fwd * rWx + right * wy, fwd, right, len * 0.24f, wid * 0.29f, tireCol, stripe);
        DrawWheelRect(center + fwd * rWx - right * wy, fwd, right, len * 0.24f, wid * 0.29f, tireCol, stripe);

        // Trapecios de suspensión
        if (len >= 22f)
        {
            var suspCol = new Color("#1E293B");
            DrawLine(center + fwd * fWx, center + fwd * fWx + right * wy, suspCol, Math.Max(1.0f, wid * 0.08f), true);
            DrawLine(center + fwd * fWx, center + fwd * fWx - right * wy, suspCol, Math.Max(1.0f, wid * 0.08f), true);
            DrawLine(center + fwd * rWx, center + fwd * rWx + right * wy, suspCol, Math.Max(1.1f, wid * 0.09f), true);
            DrawLine(center + fwd * rWx, center + fwd * rWx - right * wy, suspCol, Math.Max(1.1f, wid * 0.09f), true);
        }

        // Chasis F1 de 3 tonos
        var body = new[]
        {
            center + fwd * (len * 0.57f),
            center + fwd * (len * 0.24f) + right * (wid * 0.24f),
            center + fwd * (len * 0.06f) + right * (wid * 0.48f),
            center - fwd * (len * 0.16f) + right * (wid * 0.48f),
            center - fwd * (len * 0.44f) + right * (wid * 0.30f),
            center - fwd * (len * 0.44f) - right * (wid * 0.30f),
            center - fwd * (len * 0.16f) - right * (wid * 0.48f),
            center + fwd * (len * 0.06f) - right * (wid * 0.48f),
            center + fwd * (len * 0.24f) - right * (wid * 0.24f)
        };
        SafeDrawColoredPolygon(body, primary);
        SafeDrawPolyline(new[] { body[0], body[1], body[2], body[3], body[4], body[5], body[6], body[7], body[8], body[0] },
            chassisOutline, Math.Max(1.1f, isHighlight ? 1.5f : 1.1f), true);

        // Tomas de aire y franjas laterales en pontones
        DrawLine(center + fwd * (len * 0.05f) + right * (wid * 0.34f), center - fwd * (len * 0.32f) + right * (wid * 0.26f), accent, Math.Max(1.8f, wid * 0.18f), true);
        DrawLine(center + fwd * (len * 0.05f) - right * (wid * 0.34f), center - fwd * (len * 0.32f) - right * (wid * 0.26f), accent, Math.Max(1.8f, wid * 0.18f), true);

        // Morro y cubierta motor
        DrawLine(center + fwd * (len * 0.54f), center + fwd * (len * 0.16f), secondary, Math.Max(1.8f, wid * 0.22f), true);
        DrawLine(center - fwd * (len * 0.12f), center - fwd * (len * 0.46f), secondary, Math.Max(1.5f, wid * 0.17f), true);

        // Alerón delantero con endplates (indica daño)
        Color frontWingCol = car.FrontWingHealth < 0.72
            ? _palette.Critical
            : (car.FrontWingHealth < 0.90 ? _palette.Warning : secondary);
        float fwSpan = wid * 0.68f;
        var fwL = center + fwd * (len * 0.52f) - right * fwSpan;
        var fwR = center + fwd * (len * 0.52f) + right * fwSpan;
        DrawLine(fwL, fwR, frontWingCol, Math.Max(2.2f, len * 0.10f), true);
        if (len >= 20f)
        {
            DrawLine(fwL - fwd * (len * 0.06f), fwL + fwd * (len * 0.06f), primary, Math.Max(1.5f, wid * 0.09f), true);
            DrawLine(fwR - fwd * (len * 0.06f), fwR + fwd * (len * 0.06f), primary, Math.Max(1.5f, wid * 0.09f), true);
        }

        // Alerón trasero con endplates + flap DRS
        var rwCol = car.DrsActive ? _palette.DrsGreen : secondary;
        float rwSpan = wid * 0.56f;
        float rwThickness = car.DrsActive ? Math.Max(1.8f, len * 0.07f) : Math.Max(2.6f, len * 0.13f);
        var rwL = center - fwd * (len * 0.52f) - right * rwSpan;
        var rwR = center - fwd * (len * 0.52f) + right * rwSpan;
        DrawLine(rwL, rwR, rwCol, rwThickness, true);
        if (len >= 20f)
        {
            DrawLine(rwL - fwd * (len * 0.05f), rwL + fwd * (len * 0.05f), primary, Math.Max(1.5f, wid * 0.09f), true);
            DrawLine(rwR - fwd * (len * 0.05f), rwR + fwd * (len * 0.05f), primary, Math.Max(1.5f, wid * 0.09f), true);
        }

        // Luz trasera roja de lluvia/frenada
        if (car.Brake > 0.25 || (_session?.Wetness > 0.2 && !ReducedMotion && _blinkTimer > 0.5f))
        {
            DrawCircle(center - fwd * (len * 0.53f), Math.Max(1.8f, wid * 0.11f), new Color("#FF2222"));
        }

        // Cockpit oscuro, halo y casco del piloto con visera
        var helmetPos = center - fwd * (len * 0.01f);
        DrawCircle(center - fwd * (len * 0.03f), Math.Max(2.6f, wid * 0.25f), new Color("#111318"));
        var helmetCol = car.IsPlayer ? _palette.Warning : (car.IsPlayer2 ? new Color("#FB923C") : accent);
        DrawCircle(helmetPos, Math.Max(2.2f, wid * 0.20f), helmetCol);
        if (len >= 22f)
        {
            // Visera oscura apuntando hacia adelante
            DrawCircle(helmetPos + fwd * (wid * 0.09f), Math.Max(1.2f, wid * 0.10f), new Color("#0F172A"));
            // Halo sutil
            DrawArc(center - fwd * (len * 0.02f), wid * 0.25f, (float)car.HeadingRad - 1.15f, (float)car.HeadingRad + 1.15f, 8, secondary, Math.Max(1.0f, wid * 0.05f), true);
        }

        // Destello breve de impacto
        if (car.ImpactFlash > 0.25 && !ReducedMotion)
        {
            DrawArc(center, len * 0.62f, 0, Mathf.Tau, 12, new Color(1f, 0.85f, 0.2f, (float)car.ImpactFlash * 0.75f), 2.5f, true);
        }
    }

    private void DrawCarTagsScreenSpace(F1Session session, float ppm, bool isCloseArcade, bool is2DRacingStyle)
    {
        for (int i = 0; i < session.Cars.Count; i++)
        {
            var car = session.Cars[i];
            var screen = WorldToScreen(car.Position);
            if (screen.X < -60 || screen.X > Size.X + 60 || screen.Y < -60 || screen.Y > Size.Y + 60) continue;

            float len = is2DRacingStyle
                ? Math.Max(26f, 5.4f * ppm)
                : (isCloseArcade ? Math.Max(46f, 5.4f * ppm) : Math.Max(14f, 5.4f * ppm));

            // Número de piloto sobre el coche cuando es grande
            if (len >= 28f)
            {
                string num = car.Number.ToString();
                DrawString(_font, screen + new GodotVec2(-12f, 4f), num, HorizontalAlignment.Center, 24f, 10, new Color(0, 0, 0, 0.72f));
                DrawString(_font, screen + new GodotVec2(-13f, 3f), num, HorizontalAlignment.Center, 24f, 10, Colors.White);
            }

            var tagColor = car.HasFastestLap
                ? _palette.PurpleFastest
                : (car.IsPlayer ? _palette.Warning : (car.IsPlayer2 ? new Color("#FB923C") : _palette.TextPrimary));
            string label = car.IsPlayer && session.Local2PEnabled
                ? $"P1 {car.Code}"
                : (car.IsPlayer2 ? $"P2 {car.Code}" : $"{car.Code}");
            DrawString(_font, screen + new GodotVec2(-24, -Math.Max(16f, len * 0.62f)), label,
                HorizontalAlignment.Center, 48f, isCloseArcade ? 12 : 10, tagColor);
        }
    }

    // =========================================================================
    // UTILIDADES Y OVERLAYS
    // =========================================================================
    private void DrawTrap(float x0L, float y0, float x0R, float x1L, float y1, float x1R, Color color)
    {
        SafeDrawColoredPolygon(new[]
        {
            new GodotVec2(x0L, y0),
            new GodotVec2(x0R, y0),
            new GodotVec2(x1R, y1 + 0.6f),
            new GodotVec2(x1L, y1 + 0.6f)
        }, color);
    }

    private void SafeDrawColoredPolygon(GodotVec2[] pts, Color color)
    {
        if (pts == null || pts.Length < 3) return;
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;
        double area2 = 0.0;
        for (int i = 0; i < pts.Length; i++)
        {
            var p = pts[i];
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) return;
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.Y > maxY) maxY = p.Y;
            var q = pts[(i + 1) % pts.Length];
            area2 += (double)p.X * q.Y - (double)q.X * p.Y;
        }
        if ((maxX - minX) <= 1e-3f || (maxY - minY) <= 1e-3f) return;
        if (Math.Abs(area2) * 0.5 <= 1e-3) return;
        DrawColoredPolygon(pts, color);
    }

    private void SafeDrawPolyline(GodotVec2[] pts, Color color, float width, bool antialiased)
    {
        if (pts == null || pts.Length < 2) return;
        if (!float.IsFinite(width) || width <= 0.05f) return;
        var clean = new List<GodotVec2>(pts.Length);
        const float minDistSq = 0.01f * 0.01f;
        for (int i = 0; i < pts.Length; i++)
        {
            var p = pts[i];
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y)) return;
            if (clean.Count == 0 || clean[clean.Count - 1].DistanceSquaredTo(p) >= minDistSq)
            {
                clean.Add(p);
            }
        }
        if (clean.Count < 2) return;
        DrawPolyline(clean.ToArray(), color, width, antialiased);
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
        string remSuffix = "";
        if (_session != null && _session.Neutralization != RaceNeutralization.None && _session.NeutralizationRemainingSec > 0.0)
        {
            remSuffix = $" · {_session.NeutralizationRemainingSec:0.0}s";
        }
        (string text, Color bg, Color fg) = flag switch
        {
            RaceFlag.Yellow => ("BANDERA AMARILLA", new Color("#FACC15"), new Color("#111827")),
            RaceFlag.Vsc => ($"VSC · 0.72×{remSuffix}", new Color("#FACC15"), new Color("#111827")),
            RaceFlag.SafetyCar => ($"SAFETY CAR · 0.60×{remSuffix}", new Color("#FACC15"), new Color("#111827")),
            RaceFlag.Blue => ("BANDERA AZUL", new Color("#2563EB"), Colors.White),
            RaceFlag.Checkered => ("BANDERA A CUADROS", Colors.White, new Color("#111827")),
            _ => ("VERDE", _palette.DrsGreen, new Color("#111827"))
        };

        float badgeW = flag is RaceFlag.SafetyCar or RaceFlag.Vsc ? 248f : 210f;
        var rect = new Rect2(16f, 16f, badgeW, 30f);
        DrawRect(rect, bg, true);
        DrawRect(rect, new Color("#111827"), false, 1.8f);
        DrawString(_font, rect.Position + new GodotVec2(12, 20), text, HorizontalAlignment.Left, -1, 13, fg);
    }

    private void DrawUr2DHud(F1Session session)
    {
        var car = _focusedCar ?? session.PlayerCar;
        Color bg = new(_palette.Surface.R, _palette.Surface.G, _palette.Surface.B, _palette.Id == F1PaletteId.HighContrast ? 0.94f : 0.84f);

        // Panel superior izquierdo: Posición, Vuelta, Tiempos y Sectores con colores
        float topY = session.Flag != RaceFlag.Green ? 52f : 12f;
        var posBox = new Rect2(12f, topY, 214f, 84f);
        DrawRect(posBox, bg, true);
        DrawRect(posBox, _palette.Border, false, 1.8f);

        DrawString(_font, posBox.Position + new GodotVec2(10f, 24f), $"P{car.PositionOrder}", HorizontalAlignment.Left, -1, 24, _palette.Warning);
        DrawString(_font, posBox.Position + new GodotVec2(56f, 22f), $"/{session.Cars.Count}  ·  V{car.Lap}/{session.TotalLaps}", HorizontalAlignment.Left, -1, 14, _palette.TextPrimary);
        DrawString(_font, posBox.Position + new GodotVec2(10f, 43f), $"Act: {F1Session.FormatLapTime(car.CurrentLapTime)}", HorizontalAlignment.Left, -1, 12, _palette.TextPrimary);
        DrawString(_font, posBox.Position + new GodotVec2(10f, 59f), $"Mej: {F1Session.FormatLapTime(car.BestLapTime)}", HorizontalAlignment.Left, -1, 12,
            car.HasFastestLap ? _palette.PurpleFastest : _palette.SecondaryAccent);

        // Sectores S1 / S2 / S3 con colores (púrpura = récord sesión, verde = válido, gris = pendiente)
        for (int s = 0; s < 3; s++)
        {
            double st = car.LastSectorTimes[s];
            double best = session.BestSectorTimes[s];
            Color sc = _palette.TextMuted;
            if (st > 0.0)
            {
                sc = (best > 0.0 && st <= best + 0.005) ? _palette.PurpleFastest : _palette.DrsGreen;
            }
            else if (car.Sector == s + 1)
            {
                sc = _palette.Warning;
            }
            float sx = posBox.Position.X + 10f + s * 66f;
            float sy = posBox.Position.Y + 64f;
            DrawRect(new Rect2(sx, sy, 60f, 15f), new Color(sc.R, sc.G, sc.B, 0.24f), true);
            DrawRect(new Rect2(sx, sy, 60f, 15f), sc, false, 1.0f);
            string sText = st > 0.0 ? $"S{s + 1} {st:0.0}" : $"S{s + 1} --";
            DrawString(_font, new GodotVec2(sx + 4f, sy + 12f), sText, HorizontalAlignment.Left, -1, 10, sc);
        }

        // Píldora de límites de pista (TL x/3 / +5s) y estado Ghost
        float pillY = posBox.End.Y + 6f;
        var tlText = car.TimePenaltySeconds > 0.0
            ? $"TL {car.TrackLimitWarnings}/3 · +{car.TimePenaltySeconds:0}s"
            : $"TL {car.TrackLimitWarnings}/3";
        Color tlCol = car.TimePenaltySeconds > 0.0
            ? _palette.Critical
            : (car.TrackLimitWarnings >= 2 ? _palette.Warning : _palette.TextMuted);
        var tlRect = new Rect2(12f, pillY, 128f, 22f);
        DrawRect(tlRect, bg, true);
        DrawRect(tlRect, tlCol, false, 1.4f);
        DrawString(_font, tlRect.Position + new GodotVec2(8f, 15f), $"! {tlText}", HorizontalAlignment.Left, -1, 11, tlCol);

        var ghostRect = new Rect2(146f, pillY, 80f, 22f);
        bool hasGhost = session.BestLapGhost.Count > 1 || session.BestGhostLap.Count > 1;
        Color ghostCol = !GhostEnabled ? _palette.TextMuted : (hasGhost ? _palette.SecondaryAccent : _palette.TextMuted);
        DrawRect(ghostRect, bg, true);
        DrawRect(ghostRect, ghostCol, false, 1.2f);
        DrawString(_font, ghostRect.Position + new GodotVec2(6f, 15f), GhostEnabled ? "GHOST ON" : "GHOST OFF", HorizontalAlignment.Left, -1, 10, ghostCol);

        // Panel inferior izquierdo: Velocímetro, marcha, barras de neumático y daño
        var spdBox = new Rect2(12f, Size.Y - 102f, 214f, 90f);
        DrawRect(spdBox, bg, true);
        DrawRect(spdBox, _palette.Border, false, 1.8f);

        DrawString(_font, spdBox.Position + new GodotVec2(10f, 28f), $"{car.SpeedKmh:000}", HorizontalAlignment.Left, -1, 26, _palette.TextPrimary);
        DrawString(_font, spdBox.Position + new GodotVec2(66f, 26f), "km/h", HorizontalAlignment.Left, -1, 11, _palette.TextMuted);

        var gearRect = new Rect2(spdBox.End.X - 48f, spdBox.Position.Y + 8f, 38f, 30f);
        DrawRect(gearRect, _palette.PrimaryAccent.Darkened(0.45f), true);
        DrawRect(gearRect, _palette.PrimaryAccent, false, 1.5f);
        DrawString(_font, gearRect.Position + new GodotVec2(0f, 21f), $"M{car.Gear}", HorizontalAlignment.Center, gearRect.Size.X, 16, Colors.White);

        // Mini barra de RPM
        float rpmFrac = Mathf.Clamp((float)((car.Rpm - 4000.0) / 8500.0), 0f, 1f);
        var rpmBg = new Rect2(spdBox.Position.X + 10f, spdBox.Position.Y + 37f, 194f, 6f);
        DrawRect(rpmBg, new Color("#1F2937"), true);
        DrawRect(new Rect2(rpmBg.Position, new GodotVec2(rpmBg.Size.X * rpmFrac, rpmBg.Size.Y)),
            rpmFrac > 0.85f ? _palette.Critical : (rpmFrac > 0.6f ? _palette.Warning : _palette.DrsGreen), true);

        // Barra de vida de neumático
        float tireLife = Mathf.Clamp((float)(1.0 - car.TireWear), 0f, 1f);
        Color tireBarCol = tireLife > 0.55f ? _palette.DrsGreen : (tireLife > 0.28f ? _palette.Warning : _palette.Critical);
        DrawString(_font, spdBox.Position + new GodotVec2(10f, 56f), $"NEUM [{TireCatalog.Get(car.Compound).Code}] {tireLife * 100:0}%", HorizontalAlignment.Left, -1, 10, _palette.TextPrimary);
        DrawRect(new Rect2(spdBox.Position.X + 102f, spdBox.Position.Y + 48f, 102f, 8f), new Color("#1F2937"), true);
        DrawRect(new Rect2(spdBox.Position.X + 102f, spdBox.Position.Y + 48f, 102f * tireLife, 8f), tireBarCol, true);

        // Barra de integridad (alerón / chasis)
        float integrity = Mathf.Clamp((float)Math.Min(car.FrontWingHealth, 1.0 - Math.Clamp(car.BodyDamage, 0.0, 1.0)), 0f, 1f);
        Color dmgCol = integrity > 0.82f ? _palette.DrsGreen : (integrity > 0.50f ? _palette.Warning : _palette.Critical);
        DrawString(_font, spdBox.Position + new GodotVec2(10f, 70f), $"DAÑO {(1.0 - integrity) * 100:0}%", HorizontalAlignment.Left, -1, 10, _palette.TextPrimary);
        DrawRect(new Rect2(spdBox.Position.X + 102f, spdBox.Position.Y + 62f, 102f, 8f), new Color("#1F2937"), true);
        DrawRect(new Rect2(spdBox.Position.X + 102f, spdBox.Position.Y + 62f, 102f * integrity, 8f), dmgCol, true);

        string orientHint = RotateWithCar ? "O: Rotar · V: Vista · R: Pista" : "O: Norte · V: Vista · R: Pista";
        DrawString(_font, spdBox.Position + new GodotVec2(10f, 85f), orientHint, HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
    }

    private void DrawOffTrackWarning(F1Session session)
    {
        var player = session.PlayerCar;
        if (player.InPitLane) return;
        if (!SurfaceModel.IsOffTrack(player.Surface)) return;
        string msg = player.Recovering
            ? "RECUPERANDO AL ASFALTO..."
            : $"FUERA DE PISTA ({(player.Surface == SurfaceType.Gravel ? "GRAVA" : "CÉSPED")}) · R: REINCORPORAR";
        float bw = Math.Min(Size.X - 40f, 460f);
        float y = session.LightsOut ? 56f : 100f;
        var rect = new Rect2((Size.X - bw) * 0.5f, y, bw, 30f);
        DrawRect(rect, new Color("#7F1D1D", 0.90f), true);
        DrawRect(rect, _palette.Warning, false, 2.0f);
        DrawString(_font, rect.Position + new GodotVec2(0f, 20f), msg, HorizontalAlignment.Center, bw, 13, Colors.White);
    }

    private void DrawRaceBanner()
    {
        float alpha = Math.Clamp(_raceBannerTimer / 0.8f, 0.0f, 1.0f);
        float bw = Math.Min(Size.X - 40f, 520f);
        float y = _session != null && !_session.LightsOut ? 136f : 12f;
        var rect = new Rect2((Size.X - bw) * 0.5f, y, bw, 28f);
        DrawRect(rect, new Color(0.04f, 0.06f, 0.10f, 0.86f * alpha), true);
        DrawRect(rect, new Color(_raceBannerColor.R, _raceBannerColor.G, _raceBannerColor.B, alpha), false, 1.6f);
        DrawString(_font, rect.Position + new GodotVec2(8f, 19f), _raceBannerText,
            HorizontalAlignment.Center, bw - 16f, 11, new Color(1, 1, 1, alpha));
    }

    private void DrawMinimap(F1Session session)
    {
        float mapW = Math.Clamp(Size.X * 0.22f, 156f, 236f);
        float mapH = Math.Clamp(Size.Y * 0.24f, 114f, 168f);
        var rect = new Rect2(Size.X - mapW - 12f, Size.Y - mapH - 12f, mapW, mapH);

        DrawRect(rect, _palette.MinimapBg, true);
        DrawRect(rect, _palette.Border, false, 1.8f);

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
        SafeDrawPolyline(pts, _palette.Id == F1PaletteId.HighContrast ? Colors.White : _palette.TextMuted, 3.0f, true);

        // Marca de línea de meta en minimapa
        var sf = session.Spline.SampleAt(0.0);
        var sfPos = ToMap(sf.Position);
        var sfNorm = new GodotVec2((float)sf.Normal.X, (float)sf.Normal.Y) * 5.0f;
        DrawLine(sfPos - sfNorm, sfPos + sfNorm, Colors.White, 2.2f, true);

        for (int i = 0; i < session.Cars.Count; i++)
        {
            var c = session.Cars[i];
            if (c.IsPlayer) continue;
            var p = ToMap(c.Position);
            DrawCircle(p, c.IsPlayer2 ? 4.4f : 3.0f, c.IsPlayer2 ? new Color("#FB923C") : GameTheme.ParseHex(c.PrimaryHex, _palette.PrimaryAccent));
        }

        // Jugador encima con anillo visible
        var pp = ToMap(session.PlayerCar.Position);
        DrawCircle(pp, 5.2f, _palette.Warning);
        DrawArc(pp, 7.0f, 0, Mathf.Tau, 12, _palette.SecondaryAccent, 1.6f, true);
    }
}
