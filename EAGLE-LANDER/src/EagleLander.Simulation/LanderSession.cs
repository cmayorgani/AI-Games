namespace EagleLander.Simulation;

/// <summary>
/// Deterministic fixed-timestep lunar/planetary lander simulation core.
/// Pure C# with zero Godot dependencies.
/// </summary>
public sealed class LanderSession
{
    public const double FixedStep = 1.0 / 120.0;
    public const double WorldWidth = TerrainGenerator.WorldWidth;
    public const double WorldHeight = TerrainGenerator.WorldHeight;
    public const double TerrainStep = TerrainGenerator.TerrainStep;
    public const double Scale = 20.0; // logical units per meter
    public const double ViewWidth = 1000.0;
    public const double ViewHeight = 600.0;
    public const double LanderFootOffset = 22.0;

    public const double DryMassKg = 8500.0;
    public const double FuelMassCapacityKg = 6700.0;
    public const double FuelCapacityPercent = 100.0;
    public const double MaxSafeTiltDeg = 6.0;
    public const double EffectiveExhaustVelocityMps = 3050.0; // ~311 s Isp (LM descent stage)

    public const double FarZoom = 0.28;
    public const double MidZoom = 0.42;
    public const double NearZoom = 0.58;

    private const double PathSampleInterval = 0.12;
    private const double MainBurnRatePercentPerSec = 11.0;
    private const double SideBurnRatePercentPerSec = 4.2;
    private const double RcsBurnRatePercentPerSec = 2.0;
    private const double RotationRateDegPerSec = 58.0;
    private const double ThrottleSlewRatePerSec = 1.35;

    private readonly List<Vec2> _terrain;
    private readonly List<LandingPad> _pads;
    private readonly List<Vec2> _pathHistory = new();
    private readonly List<TelemetrySample> _telemetryLog = new();
    private readonly List<string> _keyEvents = new();
    private readonly Random _alarmRng;
    private double _pathSampleTimer;
    private double _telemetrySampleTimer;
    private double _autoAlarmCooldown = 8.0;
    private double _touchdownVyMps;
    private double _touchdownVxMps;
    private double _touchdownTiltDeg;
    private double _centerAccuracy;
    private int _padMultiplier = 1;
    private string _padLabel = "—";
    private int _score;
    private double _initialAltitudeUnits;
    private ControlInput _lastInput;

    public CelestialBody Body { get; }
    public FlightControlMode ControlMode { get; }
    public int Seed { get; }
    public LanderPhase Phase { get; private set; } = LanderPhase.Ready;
    public bool Paused { get; private set; }
    public bool InfiniteFuel { get; set; }

    public double X { get; private set; }
    public double Y { get; private set; }
    public double Vx { get; private set; } // logical units / s
    public double Vy { get; private set; } // logical units / s (+down)
    public double AngleDeg { get; private set; } // 0 = upright, +clockwise
    public double Throttle { get; private set; } // 0.0 .. 1.0
    public double FuelPercent { get; private set; } = FuelCapacityPercent;
    public double ElapsedSeconds { get; private set; }
    public double CurrentWindMps { get; private set; }
    public double RegolithDustIntensity { get; private set; }
    public ProgramAlarm ActiveAlarm { get; private set; } = ProgramAlarm.None;
    public string ActiveAlarmMessage { get; private set; } = string.Empty;
    public int AlarmsTriggered { get; private set; }
    public int AlarmsCleared { get; private set; }
    public string ResultMessage { get; private set; } = string.Empty;
    public int LastScore => _score;
    public bool MainEngineFiring { get; private set; }
    public bool LeftThrusterFiring { get; private set; }
    public bool RightThrusterFiring { get; private set; }

    public IReadOnlyList<Vec2> Terrain => _terrain;
    public IReadOnlyList<LandingPad> Pads => _pads;
    public IReadOnlyList<Vec2> PathHistory => _pathHistory;
    public IReadOnlyList<TelemetrySample> TelemetryLog => _telemetryLog;
    public IReadOnlyList<string> KeyEvents => _keyEvents;

    public double CurrentFuelMassKg => FuelMassCapacityKg * Math.Clamp(FuelPercent / FuelCapacityPercent, 0.0, 1.0);
    public double CurrentMassKg => DryMassKg + CurrentFuelMassKg;
    public double MassScale => (DryMassKg + FuelMassCapacityKg) / CurrentMassKg;

    /// <summary>
    /// Remaining Delta-V estimated via the Tsiolkovsky rocket equation (m/s).
    /// </summary>
    public double DeltaVRemaining => EffectiveExhaustVelocityMps * Math.Log(CurrentMassKg / DryMassKg);

    public double VxMps => Vx / Scale;
    public double VyMps => Vy / Scale;
    public double AltitudeUnits => Math.Max(0.0, GroundAt(X) - Y - LanderFootOffset);
    public double AltitudeMeters => AltitudeUnits / Scale;
    public double InitialAltitudeUnits => _initialAltitudeUnits;
    public bool IsVerticalSpeedSafe => Math.Abs(VyMps) <= Body.MaxSafeVerticalSpeedMps;
    public bool IsHorizontalSpeedSafe => Math.Abs(VxMps) <= Body.MaxSafeHorizontalSpeedMps;
    public bool IsTiltSafe => Math.Abs(AngleDeg) <= MaxSafeTiltDeg;
    public bool IsOverPad => FindPadUnder(X) != null;

    public LanderSession(
        CelestialBody body,
        FlightControlMode controlMode = FlightControlMode.ClasicoAsistido,
        int seed = 2026,
        bool infiniteFuel = false)
    {
        Body = body ?? throw new ArgumentNullException(nameof(body));
        ControlMode = controlMode;
        Seed = seed;
        InfiniteFuel = infiniteFuel;
        _alarmRng = new Random(seed ^ 0x5A17);

        var generated = TerrainGenerator.Generate(body, seed);
        _terrain = new List<Vec2>(generated.Points);
        _pads = new List<LandingPad>(generated.Pads);

        var spawnRng = new Random(seed ^ 0x110B);
        var targetPad = _pads[spawnRng.Next(_pads.Count)];
        double offsetSign = spawnRng.Next(2) == 0 ? -1.0 : 1.0;
        double offsetDist = 480.0 + spawnRng.Next(0, 260);
        X = Math.Clamp(targetPad.CenterX + offsetSign * offsetDist, 420.0, WorldWidth - 420.0);
        Y = 270.0;
        Vx = 0.0;
        Vy = 0.0;
        AngleDeg = 0.0;
        Throttle = controlMode == FlightControlMode.SimulacionApollo ? 0.0 : 0.0;
        FuelPercent = FuelCapacityPercent;
        ElapsedSeconds = 0.0;
        CurrentWindMps = body.BaseWindMps;
        _initialAltitudeUnits = Math.Max(1.0, GroundAt(X) - Y - LanderFootOffset);
        _pathHistory.Add(new Vec2(X, Y));
        _keyEvents.Add($"Inicio en {body.Name} ({body.SiteName}) · Semilla {seed}");
    }

    public void Start()
    {
        if (Phase == LanderPhase.Ready)
        {
            Phase = LanderPhase.Running;
            Paused = false;
            _telemetryLog.Clear();
            _telemetrySampleTimer = 0.0;
            _telemetryLog.Add(new TelemetrySample(ElapsedSeconds, AltitudeMeters, VyMps, FuelPercent));
            _keyEvents.Add("Descenso iniciado.");
        }
    }

    public void SetPaused(bool paused)
    {
        if (Phase == LanderPhase.Running)
        {
            Paused = paused;
        }
    }

    public void SetInfiniteFuel(bool enabled)
    {
        InfiniteFuel = enabled;
        if (enabled)
        {
            FuelPercent = FuelCapacityPercent;
        }
    }

    /// <summary>
    /// Helper intended for deterministic state placement (e.g. unit tests & scenarios).
    /// </summary>
    public void SetStateForTest(
        double x,
        double y,
        double vxMps = 0.0,
        double vyMps = 0.0,
        double angleDeg = 0.0,
        double throttle = 0.0,
        double fuelPercent = FuelCapacityPercent)
    {
        X = Math.Clamp(x, 0.0, WorldWidth);
        Y = y;
        Vx = vxMps * Scale;
        Vy = vyMps * Scale;
        AngleDeg = NormalizeAngle(angleDeg);
        Throttle = Math.Clamp(throttle, 0.0, 1.0);
        FuelPercent = Math.Clamp(fuelPercent, 0.0, FuelCapacityPercent);
    }

    public void TriggerAlarm(ProgramAlarm alarm)
    {
        if (alarm == ProgramAlarm.None)
        {
            return;
        }
        ActiveAlarm = alarm;
        ActiveAlarmMessage = alarm == ProgramAlarm.Alarm1202
            ? "1202 · EXECUTIVE OVERFLOW (NO EXEC)"
            : "1201 · EXECUTIVE OVERFLOW (NO VAC)";
        AlarmsTriggered++;
        _keyEvents.Add($"Alarma {(alarm == ProgramAlarm.Alarm1202 ? "1202" : "1201")} en T+{ElapsedSeconds:0.0}s");
    }

    public bool AcknowledgeAlarm()
    {
        if (ActiveAlarm == ProgramAlarm.None)
        {
            return false;
        }
        string code = ActiveAlarm == ProgramAlarm.Alarm1202 ? "1202" : "1201";
        ActiveAlarm = ProgramAlarm.None;
        ActiveAlarmMessage = string.Empty;
        AlarmsCleared++;
        _keyEvents.Add($"Alarma {code} reconocida (PRO) en T+{ElapsedSeconds:0.0}s");
        return true;
    }

    public void Step(double dt, ControlInput input)
    {
        if (Phase != LanderPhase.Running || Paused || dt <= 0.0)
        {
            return;
        }

        _lastInput = input;
        ElapsedSeconds += dt;

        // Actualizar barcazas oceánicas en Tierra
        for (int i = 0; i < _pads.Count; i++)
        {
            _pads[i].UpdateAtTime(ElapsedSeconds);
        }

        // Actualizar viento con ráfagas deterministas
        if (Math.Abs(Body.BaseWindMps) > 1e-6 || Body.WindGustAmplitudeMps > 1e-6)
        {
            double gust = Math.Sin(ElapsedSeconds * 0.72 + Seed * 0.13) * Body.WindGustAmplitudeMps
                        + Math.Cos(ElapsedSeconds * 1.41 - Seed * 0.29) * (Body.WindGustAmplitudeMps * 0.45);
            CurrentWindMps = Body.BaseWindMps + gust;
        }
        else
        {
            CurrentWindMps = 0.0;
        }

        double massScale = MassScale;
        double ax = 0.0;
        double ay = Body.GravityMps2 * Scale;
        bool hasFuel = InfiniteFuel || FuelPercent > 0.0;
        double burnRate = 0.0;

        MainEngineFiring = false;
        LeftThrusterFiring = false;
        RightThrusterFiring = false;

        if (ControlMode == FlightControlMode.ClasicoAsistido)
        {
            // En modo clásico asistido, la cápsula permanece vertical y usa propulsores laterales
            AngleDeg = 0.0;
            bool main = input.Main && hasFuel;
            bool left = input.Left && hasFuel;
            bool right = input.Right && hasFuel;

            Throttle = main ? 1.0 : 0.0;
            MainEngineFiring = main;
            LeftThrusterFiring = left;
            RightThrusterFiring = right;

            if (main)
            {
                ay -= Body.MainThrustMps2 * Scale * massScale;
                burnRate += MainBurnRatePercentPerSec;
            }
            if (left)
            {
                // Tecla Izquierda activa propulsor izquierdo => empuja hacia la derecha (+X)
                ax += Body.SideThrustMps2 * Scale * massScale;
                burnRate += SideBurnRatePercentPerSec;
            }
            if (right)
            {
                // Tecla Derecha activa propulsor derecho => empuja hacia la izquierda (-X)
                ax -= Body.SideThrustMps2 * Scale * massScale;
                burnRate += SideBurnRatePercentPerSec;
            }
        }
        else
        {
            // Modo Simulación Apollo: rotación RCS + control de empuje 0%-100%
            if (input.ThrottleUp)
            {
                Throttle = Math.Clamp(Throttle + ThrottleSlewRatePerSec * dt, 0.0, 1.0);
            }
            if (input.ThrottleDown)
            {
                Throttle = Math.Clamp(Throttle - ThrottleSlewRatePerSec * dt, 0.0, 1.0);
            }

            if (hasFuel)
            {
                if (input.RotateLeft)
                {
                    AngleDeg = NormalizeAngle(AngleDeg - RotationRateDegPerSec * dt);
                    RightThrusterFiring = true;
                    burnRate += RcsBurnRatePercentPerSec;
                }
                if (input.RotateRight)
                {
                    AngleDeg = NormalizeAngle(AngleDeg + RotationRateDegPerSec * dt);
                    LeftThrusterFiring = true;
                    burnRate += RcsBurnRatePercentPerSec;
                }
            }

            if (hasFuel && Throttle > 0.005)
            {
                double rad = AngleDeg * Math.PI / 180.0;
                double thrustAccel = Body.MainThrustMps2 * Scale * massScale * Throttle;
                ax += Math.Sin(rad) * thrustAccel;
                ay -= Math.Cos(rad) * thrustAccel;
                MainEngineFiring = true;
                burnRate += MainBurnRatePercentPerSec * Throttle;
            }
        }

        // Arrastre atmosférico y viento lateral (Marte, Titán, Tierra)
        if (Body.AtmosphericDragCoeff > 0.0 || Math.Abs(CurrentWindMps) > 1e-6)
        {
            double windUnitsPerSec = CurrentWindMps * Scale;
            double relVx = Vx - windUnitsPerSec;
            ax -= relVx * Body.AtmosphericDragCoeff;
            ay -= Vy * Body.AtmosphericDragCoeff;
            // Empuje directo leve del viento incluso a baja velocidad horizontal
            ax += windUnitsPerSec * Math.Max(0.08, Body.AtmosphericDragCoeff * 2.2);
        }

        // Consumo de combustible
        if (!InfiniteFuel && burnRate > 0.0)
        {
            FuelPercent = Math.Max(0.0, FuelPercent - burnRate * dt);
        }
        else if (InfiniteFuel)
        {
            FuelPercent = FuelCapacityPercent;
        }

        // Integración semi-implícita (Euler simpléctico)
        Vx += ax * dt;
        Vy += ay * dt;
        X += Vx * dt;
        Y += Vy * dt;

        // Polvo de regolito / rocío por chorro del motor bajo 30 m AGL
        double altM = AltitudeMeters;
        if (Body.HasDustPlume && MainEngineFiring && altM < 30.0)
        {
            RegolithDustIntensity = Math.Clamp((1.0 - altM / 30.0) * Math.Max(0.25, Throttle), 0.0, 1.0);
        }
        else
        {
            RegolithDustIntensity = 0.0;
        }

        // Historial de trayectoria y telemetría de descenso
        _pathSampleTimer += dt;
        if (_pathSampleTimer >= PathSampleInterval)
        {
            _pathSampleTimer = 0.0;
            _pathHistory.Add(new Vec2(X, Y));
            if (_pathHistory.Count > 600)
            {
                _pathHistory.RemoveAt(0);
            }
        }

        _telemetrySampleTimer += dt;
        if (_telemetrySampleTimer >= 0.25)
        {
            _telemetrySampleTimer = 0.0;
            _telemetryLog.Add(new TelemetrySample(ElapsedSeconds, AltitudeMeters, VyMps, FuelPercent));
            if (_telemetryLog.Count > 1200)
            {
                _telemetryLog.RemoveAt(0);
            }
        }

        // Alarmas Apollo 1201 / 1202 durante descensos exigentes
        _autoAlarmCooldown -= dt;
        if (ActiveAlarm == ProgramAlarm.None && _autoAlarmCooldown <= 0.0 && ElapsedSeconds > 3.5 && altM > 12.0 && altM < 85.0)
        {
            if (AlarmsTriggered < 2 && _alarmRng.NextDouble() < dt * 0.22)
            {
                TriggerAlarm(_alarmRng.Next(2) == 0 ? ProgramAlarm.Alarm1202 : ProgramAlarm.Alarm1201);
                _autoAlarmCooldown = 14.0;
            }
        }

        // Salida lateral del área de misión
        if (X < 14.0 || X > WorldWidth - 14.0)
        {
            FinishCrash("Deriva fuera del corredor de descenso.", null);
            return;
        }

        // Contacto con la superficie o plataforma
        double groundY = SurfaceYAt(X);
        double footY = Y + LanderFootOffset;
        if (footY >= groundY)
        {
            Y = groundY - LanderFootOffset;
            _touchdownVyMps = VyMps;
            _touchdownVxMps = VxMps;
            _touchdownTiltDeg = AngleDeg;

            var pad = FindPadUnder(X);
            if (pad == null)
            {
                FinishCrash("Impacto fuera de una zona de aterrizaje segura.", null);
                return;
            }

            if (Math.Abs(AngleDeg) > MaxSafeTiltDeg)
            {
                FinishCrash($"Inclinación excesiva al contacto ({Math.Abs(AngleDeg):0.0}° > {MaxSafeTiltDeg:0}°).", pad);
                return;
            }

            if (Math.Abs(VyMps) > Body.MaxSafeVerticalSpeedMps)
            {
                FinishCrash($"Velocidad vertical excesiva ({Math.Abs(VyMps):0.1} m/s > {Body.MaxSafeVerticalSpeedMps:0.1} m/s).", pad);
                return;
            }

            if (Math.Abs(VxMps) > Body.MaxSafeHorizontalSpeedMps)
            {
                FinishCrash($"Velocidad horizontal excesiva ({Math.Abs(VxMps):0.1} m/s > {Body.MaxSafeHorizontalSpeedMps:0.1} m/s).", pad);
                return;
            }

            FinishLanding(pad);
        }
    }

    public LandingPad? FindPadUnder(double x)
    {
        for (int i = 0; i < _pads.Count; i++)
        {
            var pad = _pads[i];
            if (x >= pad.X1 + 6.0 && x <= pad.X2 - 6.0)
            {
                return pad;
            }
        }
        return null;
    }

    public LandingPad? FindNearestPad()
    {
        if (_pads.Count == 0)
        {
            return null;
        }
        LandingPad best = _pads[0];
        double bestDist = Math.Abs(X - best.CenterX);
        for (int i = 1; i < _pads.Count; i++)
        {
            double dist = Math.Abs(X - _pads[i].CenterX);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = _pads[i];
            }
        }
        return best;
    }

    public double GroundAt(double x) => TerrainGenerator.SampleTerrain(_terrain, x);

    public double SurfaceYAt(double x)
    {
        var pad = FindPadUnder(x);
        if (pad != null && pad.IsMovingBarge)
        {
            return pad.Y;
        }
        return GroundAt(x);
    }

    /// <summary>
    /// Computes predictive free-fall ballistic arc under current velocity, gravity, drag and wind.
    /// </summary>
    public IReadOnlyList<BallisticPoint> ComputeBallisticArc(int maxSteps = 28, double stepSeconds = 0.25)
    {
        var points = new List<BallisticPoint>(maxSteps + 1);
        double px = X;
        double py = Y;
        double pvx = Vx;
        double pvy = Vy;
        double g = Body.GravityMps2 * Scale;
        double windUnitsPerSec = CurrentWindMps * Scale;
        double drag = Body.AtmosphericDragCoeff;

        points.Add(new BallisticPoint(px, py, 0.0));
        for (int i = 1; i <= maxSteps; i++)
        {
            double ax = 0.0;
            double ay = g;
            if (drag > 0.0 || Math.Abs(CurrentWindMps) > 1e-6)
            {
                double relVx = pvx - windUnitsPerSec;
                ax -= relVx * drag;
                ay -= pvy * drag;
                ax += windUnitsPerSec * Math.Max(0.08, drag * 2.2);
            }

            pvx += ax * stepSeconds;
            pvy += ay * stepSeconds;
            px += pvx * stepSeconds;
            py += pvy * stepSeconds;

            double groundY = SurfaceYAt(px) - LanderFootOffset;
            if (py >= groundY)
            {
                points.Add(new BallisticPoint(Math.Clamp(px, 0.0, WorldWidth), groundY, i * stepSeconds));
                break;
            }
            points.Add(new BallisticPoint(px, py, i * stepSeconds));
        }

        return points;
    }

    public SessionSummary BuildSummary()
    {
        return new SessionSummary(
            BodyId: Body.Id,
            BodyName: Body.Name,
            SiteName: Body.SiteName,
            ControlMode: ControlMode,
            Seed: Seed,
            Phase: Phase,
            LandedSafely: Phase == LanderPhase.Landed,
            Reason: ResultMessage,
            ElapsedSeconds: ElapsedSeconds,
            TouchdownVerticalSpeedMps: _touchdownVyMps,
            TouchdownHorizontalSpeedMps: _touchdownVxMps,
            TouchdownTiltDeg: _touchdownTiltDeg,
            FuelRemainingPercent: FuelPercent,
            DeltaVRemainingMps: DeltaVRemaining,
            PadLabel: _padLabel,
            PadMultiplier: _padMultiplier,
            CenterAccuracy: _centerAccuracy,
            Score: _score,
            AlarmsTriggered: AlarmsTriggered,
            AlarmsCleared: AlarmsCleared,
            KeyEvents: _keyEvents.ToArray(),
            TelemetryLog: _telemetryLog.ToArray());
    }

    public static double ZoomForAltitude(double altitudeUnits, double initialAltitudeUnits)
    {
        double fraction = Math.Max(0.0, altitudeUnits) / Math.Max(1.0, initialAltitudeUnits);
        if (fraction >= 0.75)
        {
            return FarZoom;
        }
        if (fraction > 0.58)
        {
            return BlendZoom(fraction, 0.75, 0.58, FarZoom, MidZoom);
        }
        if (fraction >= 0.42)
        {
            return MidZoom;
        }
        if (fraction > 0.25)
        {
            return BlendZoom(fraction, 0.42, 0.25, MidZoom, NearZoom);
        }
        return NearZoom;
    }

    public static double CameraXForView(double x, double zoom)
    {
        double halfView = ViewWidth / (2.0 * Math.Max(0.05, zoom));
        return Math.Clamp(x, halfView, WorldWidth - halfView);
    }

    private void FinishLanding(LandingPad pad)
    {
        Phase = LanderPhase.Landed;
        MainEngineFiring = false;
        LeftThrusterFiring = false;
        RightThrusterFiring = false;
        RegolithDustIntensity = 0.0;
        _padLabel = pad.Label;
        _padMultiplier = pad.Multiplier;

        double halfWidth = Math.Max(1.0, pad.Width * 0.5);
        _centerAccuracy = Math.Clamp(1.0 - Math.Abs(X - pad.CenterX) / halfWidth, 0.0, 1.0);

        double softnessV = Math.Clamp(1.0 - Math.Abs(_touchdownVyMps) / Body.MaxSafeVerticalSpeedMps, 0.0, 1.0);
        double softnessH = Math.Clamp(1.0 - Math.Abs(_touchdownVxMps) / Body.MaxSafeHorizontalSpeedMps, 0.0, 1.0);
        double fuelBonus = InfiniteFuel ? 0.0 : FuelPercent * 8.0;
        double baseScore = 400.0 + _centerAccuracy * 300.0 + softnessV * 200.0 + softnessH * 100.0 + fuelBonus + AlarmsCleared * 50.0;
        _score = (int)Math.Round(baseScore * pad.Multiplier);

        _pathHistory.Add(new Vec2(X, Y));
        _telemetryLog.Add(new TelemetrySample(ElapsedSeconds, 0.0, _touchdownVyMps, FuelPercent));
        ResultMessage = $"Aterrizaje seguro en {pad.Label}. VSPD {_touchdownVyMps:+0.0;-0.0;0.0} m/s · Precisión {_centerAccuracy * 100:0}%.";
        _keyEvents.Add($"Contacto confirmado en {pad.Label} · Puntuación: {_score}");
        _ = _lastInput;
    }

    private void FinishCrash(string reason, LandingPad? pad)
    {
        Phase = LanderPhase.Crashed;
        MainEngineFiring = false;
        LeftThrusterFiring = false;
        RightThrusterFiring = false;
        RegolithDustIntensity = 0.0;
        _padLabel = pad?.Label ?? "TERRENO";
        _padMultiplier = pad?.Multiplier ?? 1;
        _centerAccuracy = 0.0;
        _score = 0;
        _pathHistory.Add(new Vec2(X, Y));
        _telemetryLog.Add(new TelemetrySample(ElapsedSeconds, AltitudeMeters, VyMps, FuelPercent));
        ResultMessage = reason;
        _keyEvents.Add($"Siniestro en T+{ElapsedSeconds:0.0}s: {reason}");
    }

    private static double BlendZoom(double fraction, double upperThreshold, double lowerThreshold, double startZoom, double endZoom)
    {
        double progress = (upperThreshold - fraction) / (upperThreshold - lowerThreshold);
        progress = progress * progress * (3.0 - 2.0 * progress);
        return startZoom + (endZoom - startZoom) * progress;
    }

    private static double NormalizeAngle(double degrees)
    {
        double wrapped = degrees % 360.0;
        if (wrapped > 180.0)
        {
            wrapped -= 360.0;
        }
        else if (wrapped < -180.0)
        {
            wrapped += 360.0;
        }
        return wrapped;
    }
}
