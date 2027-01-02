using System;
using System.Collections.Generic;
using System.Linq;

namespace FlightSim.Simulation;

public sealed class FlightSession
{
    public const double FixedDt = 1.0 / 60.0;
    public const int MaxReplaySamples = 120;
    public const double ReplaySampleIntervalSec = 0.1;
    public const double IfrWaypointAdvanceNm = 1.2;

    public FlightLaunchConfig Config { get; }
    public AircraftSpec Spec { get; }
    public RegionDef Region { get; }
    public WeatherKind Weather { get; set; }
    public TimeOfDay Time { get; set; }
    public LessonDef? ActiveLesson { get; }
    public ChallengeDef? ActiveChallenge { get; }

    public Vec3 Position { get; internal set; }
    public Vec3 Velocity { get; internal set; }
    public AttitudeFrame Attitude { get; internal set; }
    public double PitchRateRad { get; internal set; }
    public double RollRateRad { get; internal set; }
    public double YawRateRad { get; internal set; }

    public double Throttle { get; set; }
    public double EngineRpm { get; private set; }
    public bool AfterburnerActive { get; private set; }
    public bool EngineFailed { get; set; }
    public double ElevatorTrim { get; set; } // [-0.35, +0.35]
    public int FlapIndex { get; private set; }
    public double FlapFraction => Spec.FlapDetents > 0 ? (double)FlapIndex / Spec.FlapDetents : 0.0;
    public bool GearDown { get; private set; } = true;
    public double GearPosition { get; private set; } = 1.0; // 0 up, 1 down
    public bool SpoilersDeployed { get; private set; }
    public bool ReverseThrustActive { get; private set; }
    public bool BrakesActive { get; private set; }

    public bool OnGround { get; private set; }
    public double GroundElevationM { get; private set; }
    public double AglMeters => Math.Max(0.0, Position.Y - Spec.WheelHeightM - GroundElevationM);
    public double AglFeet => AglMeters * FlightUnits.MetersToFeet;
    public double AltitudeFeet => Position.Y * FlightUnits.MetersToFeet;
    public double AirspeedMs { get; private set; }
    public double AirspeedKt => AirspeedMs * FlightUnits.MsToKnots;
    public double GroundSpeedKt => Math.Sqrt(Velocity.X * Velocity.X + Velocity.Z * Velocity.Z) * FlightUnits.MsToKnots;
    public double VerticalSpeedFpm => Velocity.Y * FlightUnits.MsToFpm;
    public double AoaDeg { get; private set; }
    public double SideslipDeg { get; private set; }
    public double GLoad { get; private set; } = 1.0;
    public double Mach { get; private set; }
    public bool IsStalling { get; private set; }
    public bool IsOverspeed { get; private set; }
    public bool GpwsPullUp { get; private set; }
    public bool GpwsGearWarn { get; private set; }
    public string ActiveGpwsCallout { get; private set; } = "";
    public bool Crashed { get; private set; }
    public string CrashReason { get; private set; } = "";
    public double ElapsedTimeSec { get; private set; }

    public Vec3 WindVectorMs { get; private set; }
    public double WindSpeedKt { get; set; }
    public double WindFromDeg { get; set; }
    public double TurbulenceIntensity { get; set; }

    public AutopilotState Autopilot { get; } = new();
    public NavState Nav { get; } = new();
    public AtcState Atc { get; } = new();
    public List<WaypointDef> FlightPlan { get; } = new();
    public int CurrentWaypointIndex { get; private set; }
    public List<NavWaypoint> FlightPlanWaypoints { get; } = new();
    public int ActiveWaypointIndex { get; private set; }
    public List<AiTrafficAircraft> AmbientTraffic { get; } = new();
    private readonly ReplaySample[] _replayRing = new ReplaySample[MaxReplaySamples];
    private int _replayWriteIndex;
    private int _replayCount;
    private double _replaySampleAccum;
    private double _replayPlayAccum;
    public bool IsReplaying { get; private set; }
    public int ReplaySampleCount => _replayCount;
    public int ReplayIndex { get; private set; }
    public IReadOnlyList<ReplaySample> ReplaySamples => GetReplaySamplesOrdered();
    public ReplaySample? CurrentReplaySample =>
        _replayCount == 0 ? null : GetReplaySampleAt(Math.Clamp(ReplayIndex, 0, _replayCount - 1));
    public List<TacticalTarget> TacticalTargets { get; } = new();
    public int TargetsIntercepted => TacticalTargets.Count(t => t.Intercepted);
    public bool IsTacticalMission => ActiveChallenge?.IsTactical == true;

    public bool ObjectiveComplete { get; private set; }
    public string ObjectiveStatus { get; private set; } = "";
    public LandingGrade? LastLanding { get; private set; }

    public readonly Queue<FlightEvent> PendingEvents = new();
    private readonly List<FlightEvent> _eventLog = new();
    public IReadOnlyList<FlightEvent> EventLog => _eventLog;

    private readonly Random _rng;
    private readonly bool _failEngineAfterTakeoff;
    private bool _engineFailTriggered;
    private bool _hasBeenAirborne;
    private int _lastCalloutBucket = 9999;
    private double _gpwsCooldown;
    private double _apAltIntegral;
    private AirportDef _activeAirport;
    private int _activeAirportIndex;
    private double _lastPitchCmd;
    private double _lastRollCmd;
    private double _lastYawCmd;
    private bool _isTurnHeadingReached;

    public AirportDef ActiveAirport => _activeAirport;

    public FlightSession(FlightLaunchConfig config)
    {
        Config = config;
        Spec = AircraftCatalog.Get(config.Aircraft);
        Region = RegionCatalog.Get(config.RegionId);
        Weather = config.Weather;
        Time = config.Time;
        _rng = new Random(config.Seed);

        if (config.Mode == FlightMode.FlightSchool && config.CurriculumIndex >= 0 && config.CurriculumIndex < FlightCurriculum.Lessons.Count)
        {
            ActiveLesson = FlightCurriculum.Lessons[config.CurriculumIndex];
        }
        else if (config.Mode == FlightMode.Challenge && config.CurriculumIndex >= 0 && config.CurriculumIndex < FlightCurriculum.Challenges.Count)
        {
            ActiveChallenge = FlightCurriculum.Challenges[config.CurriculumIndex];
            _failEngineAfterTakeoff = ActiveChallenge.FailEngineAfterTakeoff;
        }

        _activeAirportIndex = 0;
        _activeAirport = Region.Airports[0];

        ConfigureWeatherWind();
        if (ActiveChallenge != null)
        {
            WindSpeedKt = ActiveChallenge.WindSpeedKt;
            WindFromDeg = ActiveChallenge.WindFromDeg;
        }

        BuildFlightPlan();
        SpawnInitialAircraft();
        SpawnAmbientTraffic();
        RecordReplaySample();
        UpdateWindVector(0.0);
        UpdateNavigation();
        UpdateAtc(forceAnnounce: true);
        UpdateObjectiveText();
    }

    private void ConfigureWeatherWind()
    {
        WindFromDeg = (_activeAirport.Runway.HeadingDeg + 78.0) % 360.0;
        switch (Weather)
        {
            case WeatherKind.Despejado:
                WindSpeedKt = Region.DefaultCrosswindKt;
                TurbulenceIntensity = 0.05;
                break;
            case WeatherKind.Nublado:
                WindSpeedKt = Region.DefaultCrosswindKt + 6.0;
                TurbulenceIntensity = 0.28;
                break;
            case WeatherKind.NieblaILS:
                WindSpeedKt = Region.DefaultCrosswindKt + 4.0;
                TurbulenceIntensity = 0.14;
                break;
            case WeatherKind.Tormenta:
                WindSpeedKt = Region.DefaultCrosswindKt + 16.0;
                TurbulenceIntensity = 0.85;
                break;
        }
    }

    private void BuildFlightPlan()
    {
        FlightPlan.Clear();
        FlightPlanWaypoints.Clear();
        if (Region.Airports.Count > 1)
        {
            for (int i = 1; i < Region.Airports.Count; i++)
            {
                var ap = Region.Airports[i];
                FlightPlan.Add(new WaypointDef(
                    ap.Icao,
                    ap.Runway.Center,
                    i == Region.Airports.Count - 1 ? 1200.0 : 950.0,
                    ap.ElevationM + 350.0));
            }

            // Populate multi-waypoint IFR route across all 3 airports + intermediate fixes
            for (int i = 0; i < Region.Airports.Count; i++)
            {
                var ap = Region.Airports[i];
                FlightPlanWaypoints.Add(new NavWaypoint(
                    ap.Icao,
                    ap.Runway.Center,
                    ap.ElevationM + 320.0,
                    IsAirport: true));

                if (i < Region.Airports.Count - 1)
                {
                    var next = Region.Airports[i + 1];
                    var mid = (ap.Runway.Center + next.Runway.Center) * 0.5;
                    var fixAlt = Math.Max(ap.ElevationM, next.ElevationM) + 520.0;
                    string fixName = i == 0 ? "CORAL-W" : "ESMRD-N";
                    FlightPlanWaypoints.Add(new NavWaypoint(
                        fixName,
                        new Vec3(mid.X, fixAlt, mid.Z),
                        fixAlt,
                        IsAirport: false));
                }
            }

            // Route destination is the last airport in the archipelago
            _activeAirportIndex = Region.Airports.Count - 1;
            _activeAirport = Region.Airports[_activeAirportIndex];
        }
        else if (ActiveLesson?.Id == "lesson_pattern")
        {
            var rwy = _activeAirport.Runway;
            var wpPos = rwy.ThresholdStart - rwy.Forward * 1800.0 + new Vec3(0, 160.0, 0);
            FlightPlan.Add(new WaypointDef("FINAL-36", wpPos, 850.0, rwy.ElevationM + 160.0));
            FlightPlanWaypoints.Add(new NavWaypoint("FINAL-36", wpPos, rwy.ElevationM + 160.0, IsAirport: false));
        }
        else
        {
            var rwy = _activeAirport.Runway;
            FlightPlan.Add(new WaypointDef(
                _activeAirport.Icao,
                rwy.ThresholdStart,
                1000.0,
                rwy.ElevationM));
            FlightPlanWaypoints.Add(new NavWaypoint(_activeAirport.Icao, rwy.ThresholdStart, rwy.ElevationM, IsAirport: true));
        }
        CurrentWaypointIndex = 0;
        ActiveWaypointIndex = 0;
    }

    private void SpawnAmbientTraffic()
    {
        AmbientTraffic.Clear();
        var center = Region.Airports[0].Runway.Center;
        double baseElev = Region.Airports[0].ElevationM;
        var specs = new[]
        {
            ("TRF-101", 2100.0, 1300.0, 520.0, 0.2, 62.0, 0.0),
            ("TRF-204", 2900.0, 1850.0, 860.0, 2.3, 74.0, 0.65),
            ("TRF-309", 3600.0, 2300.0, 1200.0, 4.4, 86.0, -0.5)
        };
        for (int i = 0; i < specs.Length; i++)
        {
            var (callsign, maj, min, altAgl, ang, spd, orient) = specs[i];
            var aircraft = new AiTrafficAircraft
            {
                Id = i + 1,
                Callsign = callsign,
                Center = new Vec3(center.X, baseElev + altAgl, center.Z),
                SemiMajorM = maj,
                SemiMinorM = min,
                AltitudeM = baseElev + altAgl,
                OrbitAngleRad = ang,
                SpeedMs = spd,
                OrientationRad = orient
            };
            UpdateTrafficAircraftPosition(aircraft, 0.0);
            AmbientTraffic.Add(aircraft);
        }
    }

    private void UpdateAmbientTraffic(double dt)
    {
        for (int i = 0; i < AmbientTraffic.Count; i++)
        {
            UpdateTrafficAircraftPosition(AmbientTraffic[i], dt);
        }
    }

    private static void UpdateTrafficAircraftPosition(AiTrafficAircraft t, double dt)
    {
        double avgRadius = (t.SemiMajorM + t.SemiMinorM) * 0.5;
        double angularVel = t.SpeedMs / Math.Max(400.0, avgRadius);
        double prevX = t.Position.X;
        double prevZ = t.Position.Z;

        t.OrbitAngleRad += angularVel * dt;
        double lx = Math.Cos(t.OrbitAngleRad) * t.SemiMajorM;
        double lz = Math.Sin(t.OrbitAngleRad) * t.SemiMinorM;
        double cosO = Math.Cos(t.OrientationRad);
        double sinO = Math.Sin(t.OrientationRad);
        double wx = t.Center.X + (lx * cosO - lz * sinO);
        double wz = t.Center.Z + (lx * sinO + lz * cosO);

        double dx = dt > 0.0 ? wx - prevX : (-Math.Sin(t.OrbitAngleRad) * t.SemiMajorM * cosO - Math.Cos(t.OrbitAngleRad) * t.SemiMinorM * sinO);
        double dz = dt > 0.0 ? wz - prevZ : (-Math.Sin(t.OrbitAngleRad) * t.SemiMajorM * sinO + Math.Cos(t.OrbitAngleRad) * t.SemiMinorM * cosO);

        t.Position = new Vec3(wx, t.AltitudeM, wz);
        if (dx * dx + dz * dz > 1e-6)
        {
            t.HeadingDeg = FlightUnits.NormalizeHeading(Math.Atan2(dx, -dz) * FlightUnits.RadToDeg);
        }
    }

    public bool ToggleReplay()
    {
        if (!IsReplaying)
        {
            if (_replayCount == 0) return false;
            IsReplaying = true;
            ReplayIndex = 0;
            _replayPlayAccum = 0.0;
        }
        else
        {
            IsReplaying = false;
        }
        return IsReplaying;
    }

    public void StopReplay() => IsReplaying = false;

    public void ScrubReplay(int index)
    {
        if (_replayCount == 0) return;
        ReplayIndex = Math.Clamp(index, 0, _replayCount - 1);
    }

    public void AdvanceReplay(double dt)
    {
        if (!IsReplaying || _replayCount <= 1 || dt <= 0.0) return;
        _replayPlayAccum += dt;
        while (_replayPlayAccum >= ReplaySampleIntervalSec)
        {
            _replayPlayAccum -= ReplaySampleIntervalSec;
            ReplayIndex = (ReplayIndex + 1) % _replayCount;
        }
    }

    public void RecordReplaySample()
    {
        var sample = new ReplaySample(
            ElapsedTimeSec,
            Position,
            Attitude.PitchDeg,
            Attitude.RollDeg,
            Attitude.HeadingDeg,
            GearDown);
        _replayRing[_replayWriteIndex] = sample;
        _replayWriteIndex = (_replayWriteIndex + 1) % MaxReplaySamples;
        if (_replayCount < MaxReplaySamples) _replayCount++;
    }

    private ReplaySample GetReplaySampleAt(int orderedIndex)
    {
        int start = _replayCount < MaxReplaySamples ? 0 : _replayWriteIndex;
        int ringIdx = (start + orderedIndex) % MaxReplaySamples;
        return _replayRing[ringIdx];
    }

    private List<ReplaySample> GetReplaySamplesOrdered()
    {
        var list = new List<ReplaySample>(_replayCount);
        for (int i = 0; i < _replayCount; i++)
        {
            list.Add(GetReplaySampleAt(i));
        }
        return list;
    }

    private void SpawnInitialAircraft()
    {
        var spawnAirport = Region.Airports[0];
        var rwy = spawnAirport.Runway;

        bool startAirborne = ActiveLesson?.StartAirborne
            ?? ActiveChallenge?.StartAirborne
            ?? false;

        if (startAirborne)
        {
            double altM = ActiveLesson?.StartAltM ?? ActiveChallenge?.StartAltM ?? 280.0;
            double speedKt = ActiveLesson?.StartSpeedKt ?? ActiveChallenge?.StartSpeedKt ?? Spec.ApproachSpeedKt;
            double offsetBack = ActiveLesson?.StartOffsetBackM ?? ActiveChallenge?.StartOffsetBackM ?? 3200.0;

            var startPos = rwy.TouchdownZone - rwy.Forward * offsetBack + new Vec3(0, altM, 0);
            Position = startPos;
            Attitude = AttitudeFrame.FromEuler(rwy.HeadingDeg, 0.0, 0.0);
            double speedMs = speedKt * FlightUnits.KnotsToMs;
            Velocity = Attitude.Forward * speedMs;
            OnGround = false;
            _hasBeenAirborne = true;
            Throttle = IsTacticalMission ? 0.80 : 0.45;
            EngineRpm = Throttle;
            GearDown = !IsTacticalMission && offsetBack < 5500.0;
            GearPosition = GearDown ? 1.0 : 0.0;
            FlapIndex = IsTacticalMission ? 0 : Math.Min(1, Spec.FlapDetents);
            Autopilot.TargetHeadingDeg = rwy.HeadingDeg;
            Autopilot.TargetAltitudeFt = Position.Y * FlightUnits.MetersToFeet;
            Autopilot.TargetSpeedKt = speedKt;

            if (ActiveLesson?.Id == "lesson_glide")
            {
                EngineFailed = true;
                Throttle = 0.0;
                EngineRpm = 0.0;
                EmitEvent(FlightEventKind.Warning, "EMERGENCIA: Motor detenido. Mantén planeo ~72 kt hacia la pista.");
            }
        }
        else
        {
            // Parked on runway threshold ready for takeoff
            var startPos = rwy.ThresholdStart + rwy.Forward * 85.0 + new Vec3(0, Spec.WheelHeightM, 0);
            Position = startPos;
            Attitude = AttitudeFrame.FromEuler(rwy.HeadingDeg, 0.0, 0.0);
            Velocity = Vec3.Zero;
            OnGround = true;
            Throttle = 0.0;
            EngineRpm = 0.12;
            GearDown = true;
            GearPosition = 1.0;
            FlapIndex = Math.Min(1, Spec.FlapDetents);
            Autopilot.TargetHeadingDeg = rwy.HeadingDeg;
            Autopilot.TargetAltitudeFt = (rwy.ElevationM + 600.0) * FlightUnits.MetersToFeet;
            Autopilot.TargetSpeedKt = Spec.CruiseSpeedKt;
        }

        GroundElevationM = RegionCatalog.SampleTerrainHeight(Region, Position.X, Position.Z);
        AirspeedMs = Velocity.Length;

        if (IsTacticalMission)
        {
            SpawnTacticalTargets();
        }
    }

    private void SpawnTacticalTargets()
    {
        TacticalTargets.Clear();
        var rwy = _activeAirport.Runway;
        var baseElev = rwy.ElevationM;
        var specs = new[]
        {
            ("BLANCO-1", new Vec3(-1200.0, baseElev + 740.0, -3400.0), 115.0, 145.0),
            ("BLANCO-2", new Vec3(2100.0, baseElev + 980.0, -2600.0), 210.0, 165.0),
            ("BLANCO-3", new Vec3(-200.0, baseElev + 1180.0, -5200.0), 70.0, 155.0)
        };
        for (int i = 0; i < specs.Length; i++)
        {
            var (callsign, pos, hdg, spdKt) = specs[i];
            var vel = Vec3.HeadingForward(hdg) * (spdKt * FlightUnits.KnotsToMs);
            TacticalTargets.Add(new TacticalTarget
            {
                Id = i + 1,
                Callsign = callsign,
                Position = pos,
                Velocity = vel,
                HeadingDeg = hdg,
                AltitudeM = pos.Y
            });
        }
        Atc.Phase = FlightPhase.TacticalPatrol;
        EmitEvent(FlightEventKind.Atc, "CONTROL TÁCTICO: 3 drones detectados en radar aire-aire. Intercepta con ESPACIO.");
    }

    public void EmitEvent(FlightEventKind kind, string message)
    {
        var ev = new FlightEvent(kind, message, ElapsedTimeSec);
        PendingEvents.Enqueue(ev);
        _eventLog.Add(ev);
        if (_eventLog.Count > 40) _eventLog.RemoveAt(0);
    }

    public void CycleFlaps()
    {
        if (Spec.FlapDetents <= 0) return;
        FlapIndex = (FlapIndex + 1) % (Spec.FlapDetents + 1);
        EmitEvent(FlightEventKind.FlapsToggle, $"Flaps: {FlapIndex}/{Spec.FlapDetents}");
    }

    public void SetFlaps(int detent)
    {
        FlapIndex = Math.Clamp(detent, 0, Spec.FlapDetents);
    }

    public void ToggleGear()
    {
        if (!Spec.HasRetractableGear)
        {
            EmitEvent(FlightEventKind.Info, "Esta aeronave tiene tren fijo.");
            return;
        }
        if (OnGround && GearDown)
        {
            EmitEvent(FlightEventKind.Warning, "No se puede retraer el tren en tierra.");
            return;
        }
        GearDown = !GearDown;
        EmitEvent(FlightEventKind.GearToggle, GearDown ? "Tren de aterrizaje ABAJO." : "Tren de aterrizaje ARRIBA.");
    }

    public void ToggleSpoilersOrReverse()
    {
        if (OnGround && Spec.HasReverseThrust)
        {
            ReverseThrustActive = !ReverseThrustActive;
            EmitEvent(FlightEventKind.Info, ReverseThrustActive ? "REVERSA ACTIVADA." : "Reversa desactivada.");
            return;
        }
        if (Spec.HasSpoilers)
        {
            SpoilersDeployed = !SpoilersDeployed;
            EmitEvent(FlightEventKind.Info, SpoilersDeployed ? "Spoilers desplegados." : "Spoilers retraídos.");
        }
    }

    public void ToggleBrakes()
    {
        BrakesActive = !BrakesActive;
    }

    public void ToggleAutopilot()
    {
        Autopilot.Enabled = !Autopilot.Enabled;
        if (Autopilot.Enabled)
        {
            if (!Autopilot.HeadingHold && !Autopilot.AltHold && !Autopilot.ApproachIls)
            {
                Autopilot.HeadingHold = true;
                Autopilot.AltHold = true;
                Autopilot.TargetHeadingDeg = Attitude.HeadingDeg;
                Autopilot.TargetAltitudeFt = AltitudeFeet;
                Autopilot.TargetSpeedKt = Math.Max(Spec.ApproachSpeedKt + 10.0, AirspeedKt);
            }
            EmitEvent(FlightEventKind.Info, "Piloto automático (AP) CONECTADO.");
        }
        else
        {
            EmitEvent(FlightEventKind.Info, "Piloto automático (AP) DESCONECTADO.");
        }
    }

    public void ToggleHeadingHold()
    {
        Autopilot.HeadingHold = !Autopilot.HeadingHold;
        if (Autopilot.HeadingHold)
        {
            Autopilot.ApproachIls = false;
            Autopilot.TargetHeadingDeg = Attitude.HeadingDeg;
            Autopilot.Enabled = true;
        }
    }

    public void ToggleAltHold()
    {
        Autopilot.AltHold = !Autopilot.AltHold;
        if (Autopilot.AltHold)
        {
            Autopilot.ApproachIls = false;
            Autopilot.TargetAltitudeFt = AltitudeFeet;
            Autopilot.Enabled = true;
        }
    }

    public void ToggleAutoThrottle()
    {
        Autopilot.AutoThrottle = !Autopilot.AutoThrottle;
        if (Autopilot.AutoThrottle)
        {
            Autopilot.TargetSpeedKt = Math.Max(Spec.ApproachSpeedKt, AirspeedKt);
        }
    }

    public void ToggleApproachIls()
    {
        Autopilot.ApproachIls = !Autopilot.ApproachIls;
        if (Autopilot.ApproachIls)
        {
            Autopilot.Enabled = true;
            Autopilot.HeadingHold = false;
            Autopilot.AltHold = false;
            Autopilot.AutoThrottle = true;
            Autopilot.TargetSpeedKt = Spec.ApproachSpeedKt + 4.0;
            EmitEvent(FlightEventKind.Info, $"APP ILS armado: {Nav.ActiveAirportIcao} RWY {Nav.ActiveRunwayId}");
        }
    }

    public void CycleActiveAirport()
    {
        if (Region.Airports.Count <= 1) return;
        _activeAirportIndex = (_activeAirportIndex + 1) % Region.Airports.Count;
        _activeAirport = Region.Airports[_activeAirportIndex];
        UpdateNavigation();
        EmitEvent(FlightEventKind.Atc, $"Destino seleccionado: {_activeAirport.Icao} — {_activeAirport.Name}");
    }

    public bool TryInterceptTarget()
    {
        if (!IsTacticalMission) return false;
        TacticalTarget? best = null;
        double bestRange = double.MaxValue;
        foreach (var t in TacticalTargets)
        {
            if (t.Intercepted) continue;
            if (t.InLockCone && t.RangeNm < bestRange)
            {
                best = t;
                bestRange = t.RangeNm;
            }
        }
        if (best == null)
        {
            EmitEvent(FlightEventKind.Info, "Sin blanco bloqueado en cono frontal (< 1.8 nm, ±22°).");
            return false;
        }

        best.Intercepted = true;
        EmitEvent(FlightEventKind.TargetIntercepted, $"¡INTERCEPTADO {best.Callsign}! ({TargetsIntercepted}/{TacticalTargets.Count})");
        if (TargetsIntercepted >= TacticalTargets.Count)
        {
            ObjectiveComplete = true;
            ObjectiveStatus = "Misión táctica completada: 3/3 blancos interceptados.";
            EmitEvent(FlightEventKind.Victory, ObjectiveStatus);
        }
        return true;
    }

    public void Step(double dt, ControlInput input)
    {
        if (IsReplaying)
        {
            AdvanceReplay(dt);
            return;
        }
        if (Crashed) return;
        double h = Math.Clamp(dt, 0.0, 0.05);
        if (h <= 0.0) return;

        ElapsedTimeSec += h;
        _gpwsCooldown = Math.Max(0.0, _gpwsCooldown - h);

        // Animate gear transit
        double targetGear = GearDown ? 1.0 : 0.0;
        if (Math.Abs(GearPosition - targetGear) > 1e-4)
        {
            double stepGear = h * 0.45;
            GearPosition = targetGear > GearPosition
                ? Math.Min(1.0, GearPosition + stepGear)
                : Math.Max(0.0, GearPosition - stepGear);
        }

        // Throttle & trim
        if (input.SetThrottle.HasValue)
        {
            Throttle = Math.Clamp(input.SetThrottle.Value, 0.0, 1.0);
        }
        else if (Math.Abs(input.ThrottleDelta) > 1e-6)
        {
            Throttle = Math.Clamp(Throttle + input.ThrottleDelta * h, 0.0, 1.0);
        }
        ElevatorTrim = Math.Clamp(ElevatorTrim + input.TrimDelta * h * 0.25, -0.35, 0.35);
        BrakesActive = input.Brakes || (BrakesActive && OnGround && AirspeedKt < 2.0);

        UpdateWindVector(ElapsedTimeSec);

        // Engine failure challenge trigger
        if (_failEngineAfterTakeoff && !_engineFailTriggered && AglFeet > 350.0)
        {
            _engineFailTriggered = true;
            EngineFailed = true;
            Throttle = 0.0;
            EmitEvent(FlightEventKind.Warning, "MAYDAY: ¡Fallo de motor tras despegue! Planea hacia la pista.");
        }

        // Control commands (manual or autopilot)
        double pitchCmd = Math.Clamp(input.Pitch, -1.0, 1.0);
        double rollCmd = Math.Clamp(input.Roll, -1.0, 1.0);
        double yawCmd = Math.Clamp(input.Yaw, -1.0, 1.0);

        if (Autopilot.Enabled && !OnGround)
        {
            if (Math.Abs(pitchCmd) > 0.45 || Math.Abs(rollCmd) > 0.45)
            {
                // Pilot override disconnects AP gently
                Autopilot.Enabled = false;
                EmitEvent(FlightEventKind.Info, "AP desconectado por mando manual.");
            }
            else
            {
                ComputeAutopilotCommands(h, out pitchCmd, out rollCmd, out yawCmd);
            }
        }
        else if (Autopilot.AutoThrottle && !OnGround && !EngineFailed)
        {
            RunAutoThrottle(h);
        }

        // Auto-throttle while AP is engaged
        if (Autopilot.Enabled && Autopilot.AutoThrottle && !EngineFailed)
        {
            RunAutoThrottle(h);
        }

        _lastPitchCmd = pitchCmd;
        _lastRollCmd = rollCmd;
        _lastYawCmd = yawCmd;

        // Engine spool
        double targetRpm = EngineFailed ? 0.0 : (0.10 + Throttle * 0.90);
        EngineRpm += (targetRpm - EngineRpm) * Math.Min(1.0, h * 2.2);
        AfterburnerActive = Spec.HasAfterburner && !EngineFailed && Throttle >= 0.92 && !ReverseThrustActive;

        // Relative wind & atmosphere
        double rho = FlightUnits.AirDensity(Position.Y);
        Vec3 vAir = Velocity - WindVectorMs;
        double speedSq = vAir.LengthSquared;
        double speed = Math.Sqrt(speedSq);
        AirspeedMs = speed;
        double q = 0.5 * rho * speedSq;
        double soundSpeed = Math.Max(295.0, 340.3 - 0.004 * Position.Y);
        Mach = speed / soundSpeed;

        // Airflow in body axes
        double u = Vec3.Dot(vAir, Attitude.Forward);
        double v = Vec3.Dot(vAir, Attitude.Right);
        double w = Vec3.Dot(vAir, Attitude.Up);
        double alphaRad = speed > 2.5 ? Math.Atan2(-w, Math.Max(1.0, Math.Abs(u))) : 0.0;
        double betaRad = speed > 2.5 ? Math.Atan2(v, Math.Max(1.0, Math.Abs(u))) : 0.0;
        AoaDeg = alphaRad * FlightUnits.RadToDeg;
        SideslipDeg = betaRad * FlightUnits.RadToDeg;

        // Lift & Drag curves with real stall behavior
        double flapFrac = FlapFraction;
        double stallRad = (Spec.StallAoaDeg + flapFrac * 1.5) * FlightUnits.DegToRad;
        double clMax = Spec.ClMaxClean + Spec.ClFlapBonus * flapFrac;

        double cl;
        bool stallingNow = false;
        if (Math.Abs(alphaRad) <= stallRad)
        {
            cl = Spec.Cl0 + Spec.ClAlphaPerRad * alphaRad + 0.36 * flapFrac;
            cl = Math.Clamp(cl, -clMax * 0.72, clMax);
        }
        else
        {
            stallingNow = !OnGround && speed > 10.0 && alphaRad > stallRad;
            double sign = Math.Sign(alphaRad);
            double excess = Math.Abs(alphaRad) - stallRad;
            double drop = Math.Exp(-excess * 3.8);
            double postStall = 0.62 * Math.Sin(2.0 * Math.Abs(alphaRad));
            cl = sign * (clMax * 0.45 * drop + postStall * (1.0 - 0.45 * drop));
        }

        // Low-speed stall warning near critical AoA or below stall speed
        double effectiveStallKt = Spec.StallSpeedKt * (1.0 - 0.14 * flapFrac);
        IsStalling = !OnGround && AglFeet > 25.0 && (stallingNow || (AirspeedKt < effectiveStallKt * 0.96 && AoaDeg > Spec.StallAoaDeg * 0.65));

        double cdInduced = (cl * cl) / (Math.PI * Spec.AspectRatio * Spec.OswaldE);
        double cd = Spec.Cd0
            + cdInduced
            + Spec.CdFlap * flapFrac
            + Spec.CdGear * GearPosition
            + (SpoilersDeployed ? Spec.CdSpoiler : 0.0);

        // Aerodynamic force vectors relative to relative wind
        Vec3 dragDir = speed > 0.5 ? -(vAir / speed) : Vec3.Zero;
        Vec3 windRight = speed > 0.5 ? Attitude.Right : Vec3.UnitX;
        Vec3 liftDir = speed > 0.5 ? Vec3.Cross(windRight, vAir).Normalized() : Attitude.Up;
        if (Vec3.Dot(liftDir, Attitude.Up) < 0.0 && Math.Abs(alphaRad) < Math.PI * 0.45)
        {
            liftDir = -liftDir;
        }

        double liftN = q * Spec.WingAreaM2 * cl;
        double dragN = q * Spec.WingAreaM2 * cd;
        double sideForceN = -q * Spec.WingAreaM2 * 0.42 * betaRad;

        Vec3 aeroForce = liftDir * liftN + dragDir * dragN + Attitude.Right * sideForceN;

        // Thrust scaled by altitude density
        double densityRatio = Math.Clamp(rho / FlightUnits.SeaLevelDensity, 0.22, 1.0);
        double thrustFactor = Math.Pow(densityRatio, 0.65);
        double thrustN = 0.0;
        if (!EngineFailed)
        {
            double spoolThrust = Spec.MaxThrustN * Math.Max(0.0, (EngineRpm - 0.08) / 0.92) * thrustFactor;
            if (AfterburnerActive) spoolThrust *= Spec.AfterburnerMultiplier;
            if (ReverseThrustActive && OnGround && Spec.HasReverseThrust)
            {
                thrustN = -Spec.MaxThrustN * 0.45 * Math.Max(0.35, Throttle) * thrustFactor;
            }
            else
            {
                thrustN = spoolThrust;
            }
        }

        Vec3 totalForce = aeroForce + Attitude.Forward * thrustN + new Vec3(0, -Spec.MassKg * FlightUnits.Gravity, 0);

        // Mild weather turbulence perturbation in flight
        if (!OnGround && TurbulenceIntensity > 0.01)
        {
            double turb = TurbulenceIntensity * 1.9;
            double jx = Math.Sin(ElapsedTimeSec * 3.7 + Position.Z * 0.01) * turb;
            double jy = Math.Cos(ElapsedTimeSec * 5.3 + Position.X * 0.01) * turb * 1.3;
            totalForce += new Vec3(jx, jy, jx * 0.6) * Spec.MassKg;
        }

        Vec3 accel = totalForce / Spec.MassKg;
        GLoad = Math.Clamp((Vec3.Dot(aeroForce / Spec.MassKg, Attitude.Up)) / FlightUnits.Gravity, -4.0, Spec.MaxG + 1.5);

        // Rotational dynamics (control authority scales with dynamic pressure)
        double airAuthority = Math.Clamp(speed / Math.Max(18.0, Spec.StallSpeedKt * FlightUnits.KnotsToMs * 0.72), 0.12, 1.35);
        double trimPitch = ElevatorTrim * 0.45;
        double stallNoseDrop = IsStalling ? -0.42 : 0.0;
        double targetPitchRate = (pitchCmd + trimPitch + stallNoseDrop) * Spec.MaxPitchRateDeg * FlightUnits.DegToRad * airAuthority;
        double targetRollRate = (rollCmd + (IsStalling ? Math.Sin(ElapsedTimeSec * 4.0) * 0.16 : 0.0)) * Spec.MaxRollRateDeg * FlightUnits.DegToRad * airAuthority;
        double targetYawRate = (yawCmd + Math.Sin(Attitude.RollDeg * FlightUnits.DegToRad) * (OnGround ? 0.0 : 0.28)) * Spec.MaxYawRateDeg * FlightUnits.DegToRad * airAuthority;

        // Ground steering & rotation restraint
        if (OnGround)
        {
            double noseSteer = Math.Clamp(speed / 12.0, 0.0, 1.0) * (1.0 - Math.Clamp(speed / 70.0, 0.0, 0.65));
            targetYawRate = (yawCmd + rollCmd * 0.65) * 0.62 * noseSteer;
            targetRollRate = -Attitude.RollDeg * FlightUnits.DegToRad * 4.5;
            if (speed < Spec.StallSpeedKt * FlightUnits.KnotsToMs * 0.68 && pitchCmd > 0.0)
            {
                targetPitchRate *= 0.25;
            }
        }

        PitchRateRad += (targetPitchRate - PitchRateRad) * Math.Min(1.0, h * Spec.PitchDamping);
        RollRateRad += (targetRollRate - RollRateRad) * Math.Min(1.0, h * Spec.RollDamping);
        YawRateRad += (targetYawRate - YawRateRad) * Math.Min(1.0, h * Spec.YawDamping);

        Attitude = Attitude.ApplyLocalRates(PitchRateRad, RollRateRad, YawRateRad, h);

        // Integrate velocity & position
        Velocity += accel * h;

        // Soft max speed drag wall near Vne*1.12
        double maxMs = Spec.VneKt * 1.12 * FlightUnits.KnotsToMs;
        if (Velocity.Length > maxMs)
        {
            Velocity = Velocity.Normalized() * maxMs;
        }

        // Ground contact, rolling friction, brakes, touchdown & grading
        GroundElevationM = RegionCatalog.SampleTerrainHeight(Region, Position.X, Position.Z);
        double minY = GroundElevationM + Spec.WheelHeightM;

        if (OnGround)
        {
            // Keep level on ground unless rotating with enough lift
            double verticalAccel = accel.Y;
            bool liftoff = verticalAccel > 0.25 && Attitude.PitchDeg > 2.8 && speed > Spec.StallSpeedKt * FlightUnits.KnotsToMs * 0.85;
            if (liftoff)
            {
                OnGround = false;
                _hasBeenAirborne = true;
                Position = new Vec3(Position.X, Math.Max(minY + 0.25, Position.Y), Position.Z);
                Velocity = new Vec3(Velocity.X, Math.Max(1.8, Velocity.Y), Velocity.Z);
                EmitEvent(FlightEventKind.Info, "En el aire — ascenso positivo.");
            }
            else
            {
                // Allow gentle pitch up for takeoff rotation (tailstrike clamp prevents ground stall)
                if (Attitude.PitchDeg < -2.0) Attitude = AttitudeFrame.FromEuler(Attitude.HeadingDeg, 0.0, 0.0);
                if (Attitude.PitchDeg > 12.0) Attitude = AttitudeFrame.FromEuler(Attitude.HeadingDeg, 12.0, 0.0);

                // Project velocity onto horizontal ground heading so rotating the nose doesn't bleed speed via cos(pitch)
                var groundDir = new Vec3(Attitude.Forward.X, 0.0, Attitude.Forward.Z).Normalized();
                double fwdSpeed = Vec3.Dot(Velocity, groundDir);
                double rollFriction = 0.22;
                double brakeDecel = BrakesActive ? Spec.BrakeDecelMs2 : 0.0;
                double totalDecel = (rollFriction + brakeDecel) * h;

                if (fwdSpeed > 0.0)
                {
                    fwdSpeed = Math.Max(0.0, fwdSpeed - totalDecel);
                }
                else if (fwdSpeed < 0.0)
                {
                    fwdSpeed = Math.Min(0.0, fwdSpeed + totalDecel);
                }

                Velocity = groundDir * fwdSpeed;
                Position += Velocity * h;
                GroundElevationM = RegionCatalog.SampleTerrainHeight(Region, Position.X, Position.Z);
                Position = new Vec3(Position.X, GroundElevationM + Spec.WheelHeightM, Position.Z);
            }
        }
        else
        {
            Position += Velocity * h;
            GroundElevationM = RegionCatalog.SampleTerrainHeight(Region, Position.X, Position.Z);
            minY = GroundElevationM + Spec.WheelHeightM;

            if (Position.Y <= minY)
            {
                HandleTouchdown(minY);
            }
        }

        // Keep within large 16x16 km world boundaries smoothly
        double bound = RegionCatalog.HalfWorldSizeM - 150.0;
        if (Math.Abs(Position.X) > bound || Math.Abs(Position.Z) > bound)
        {
            Position = new Vec3(
                Math.Clamp(Position.X, -bound, bound),
                Position.Y,
                Math.Clamp(Position.Z, -bound, bound));
        }

        // Update tactical drone targets
        if (IsTacticalMission)
        {
            UpdateTacticalTargets(h);
        }

        // Update ambient AI traffic
        UpdateAmbientTraffic(h);

        // Overspeed, GPWS, Navigation, ATC, Objectives
        IsOverspeed = !OnGround && AirspeedKt > Spec.VneKt;
        UpdateGpws();
        UpdateNavigation();
        UpdateAtc(forceAnnounce: false);
        UpdateObjectives();

        // Circular replay buffer (~10 Hz -> 120 samples = 12 seconds)
        _replaySampleAccum += h;
        while (_replaySampleAccum >= ReplaySampleIntervalSec)
        {
            _replaySampleAccum -= ReplaySampleIntervalSec;
            RecordReplaySample();
        }
    }

    private void UpdateWindVector(double t)
    {
        double gust = TurbulenceIntensity * Math.Sin(t * 1.45) * 4.5;
        double spdMs = Math.Max(0.0, (WindSpeedKt + gust) * FlightUnits.KnotsToMs);
        // Wind blows FROM WindFromDeg -> opposite direction
        double toDeg = FlightUnits.NormalizeHeading(WindFromDeg + 180.0);
        WindVectorMs = Vec3.HeadingForward(toDeg) * spdMs;
    }

    private void RunAutoThrottle(double dt)
    {
        double targetKt = Autopilot.TargetSpeedKt;
        double err = targetKt - AirspeedKt;
        Throttle = Math.Clamp(Throttle + err * 0.045 * dt * 2.5, 0.0, 1.0);
    }

    private void ComputeAutopilotCommands(double dt, out double pitchCmd, out double rollCmd, out double yawCmd)
    {
        yawCmd = 0.0;
        double targetHdg = Autopilot.TargetHeadingDeg;
        double targetAltFt = Autopilot.TargetAltitudeFt;
        double targetVsFpm = Autopilot.TargetVsFpm;

        if (Autopilot.ApproachIls && Nav.LocalizerValid)
        {
            var rwy = _activeAirport.Runway;
            // Intercept localizer with proportional angle up to 28°
            double intercept = Math.Clamp(Nav.LocalizerDots * 14.0, -28.0, 28.0);
            targetHdg = FlightUnits.NormalizeHeading(rwy.HeadingDeg + intercept);
            Autopilot.TargetHeadingDeg = targetHdg;

            if (Nav.GlideslopeValid)
            {
                // Follow 3° glideslope cleanly
                double gsSpeedMs = Math.Max(30.0, AirspeedMs);
                double nominalVsFpm = -gsSpeedMs * Math.Sin(3.0 * FlightUnits.DegToRad) * FlightUnits.MsToFpm;
                targetVsFpm = Math.Clamp(nominalVsFpm - Nav.GlideslopeDots * 260.0, -1400.0, 400.0);
                targetAltFt = AltitudeFeet + targetVsFpm * 0.05;
            }
            Autopilot.TargetSpeedKt = Spec.ApproachSpeedKt + 4.0;
            if (AglFeet < 40.0)
            {
                // Auto-flare
                targetVsFpm = -150.0;
            }
        }
        else if (Autopilot.AltHold)
        {
            double altErr = targetAltFt - AltitudeFeet;
            _apAltIntegral = Math.Clamp(_apAltIntegral + altErr * dt, -300.0, 300.0);
            targetVsFpm = Math.Clamp(altErr * 5.2 + _apAltIntegral * 0.24, -2400.0, 2600.0);
        }

        // Heading -> desired bank angle (max 25°) -> roll command
        double hdgErr = FlightUnits.WrapAngle180(targetHdg - Attitude.HeadingDeg);
        double desiredBankDeg = (Autopilot.HeadingHold || Autopilot.ApproachIls)
            ? Math.Clamp(hdgErr * 1.4, -25.0, 25.0)
            : 0.0;
        double bankErr = desiredBankDeg - Attitude.RollDeg;
        rollCmd = Math.Clamp(bankErr * 0.08, -0.85, 0.85);

        // Target VS -> desired pitch angle -> pitch command
        double vsErr = targetVsFpm - VerticalSpeedFpm;
        double desiredPitchDeg = Math.Clamp(Attitude.PitchDeg + vsErr * 0.014, -12.0, 14.0);
        double pitchErr = desiredPitchDeg - Attitude.PitchDeg;
        pitchCmd = Math.Clamp(pitchErr * 0.24, -0.85, 0.85);
    }

    private void HandleTouchdown(double minY)
    {
        double fpm = Math.Abs(Velocity.Y * FlightUnits.MsToFpm);
        double rollAbs = Math.Abs(Attitude.RollDeg);
        Position = new Vec3(Position.X, minY, Position.Z);
        Velocity = new Vec3(Velocity.X, 0.0, Velocity.Z);
        OnGround = true;

        if (!_hasBeenAirborne && fpm < 150.0)
        {
            return;
        }

        // Evaluate nearest airport runway
        var ap = FindNearestAirport();
        var rwy = ap.Runway;
        Vec3 rel = Position - rwy.Center;
        double along = Vec3.Dot(rel, rwy.Forward);
        double cross = Vec3.Dot(rel, rwy.Right);
        bool onRunway = Math.Abs(along) <= rwy.LengthM * 0.54 && Math.Abs(cross) <= rwy.WidthM * 0.65;
        double tdzDist = Vec3.Dot(Position - rwy.TouchdownZone, rwy.Forward);

        if (!GearDown && Spec.HasRetractableGear)
        {
            TriggerCrash("Aterrizaje sin tren de aterrizaje.");
            return;
        }
        if (rollAbs > 24.0)
        {
            TriggerCrash($"Impacto con alabeo excesivo ({rollAbs:0}°).");
            return;
        }
        if (fpm > Spec.MaxLandingFpm)
        {
            TriggerCrash($"Impacto fuerte ({fpm:0} fpm > máx {Spec.MaxLandingFpm:0} fpm).");
            return;
        }

        // Compute grade S/A/B/C/D
        double penalty = 0.0;
        penalty += Math.Max(0.0, (fpm - 140.0) * 0.12);
        penalty += Math.Abs(cross) * 1.4;
        penalty += Math.Max(0.0, Math.Abs(tdzDist) - 180.0) * 0.05;
        if (!onRunway) penalty += 45.0;

        string grade;
        string label;
        if (penalty < 15.0 && onRunway) { grade = "S"; label = "Aterrizaje de mantequilla"; }
        else if (penalty < 32.0 && onRunway) { grade = "A"; label = "Excelente"; }
        else if (penalty < 55.0 && onRunway) { grade = "B"; label = "Bueno"; }
        else if (penalty < 82.0) { grade = "C"; label = "Aceptable"; }
        else { grade = "D"; label = onRunway ? "Aterrizaje brusco" : "Fuera de pista"; }

        int score = (int)Math.Clamp(Math.Round(1000.0 - penalty * 8.5), 150, 1000);
        LastLanding = new LandingGrade(grade, label, fpm, Math.Abs(cross), tdzDist, rollAbs, ap.Icao, rwy.Id, onRunway, score);
        Atc.Phase = FlightPhase.Landed;
        Autopilot.Enabled = false;
        EmitEvent(FlightEventKind.Touchdown, $"Toma en {ap.Icao} RWY {rwy.Id}: {fpm:0} fpm · Eje {Math.Abs(cross):0.0} m · Grado {grade}");

        // Check school/challenge landing completion
        if (ActiveLesson != null && ActiveLesson.Id is "lesson_papi_landing" or "lesson_ils_fog" or "lesson_glide")
        {
            if (onRunway)
            {
                ObjectiveComplete = true;
                ObjectiveStatus = $"Lección completada — Grado {grade} ({fpm:0} fpm).";
                EmitEvent(FlightEventKind.Victory, ObjectiveStatus);
            }
        }
        else if (ActiveChallenge != null && !ActiveChallenge.IsTactical)
        {
            bool targetAirportOk = ActiveChallenge.Id != "ch_archipelago_route" || ap.Icao == _activeAirport.Icao;
            if (onRunway && targetAirportOk)
            {
                ObjectiveComplete = true;
                ObjectiveStatus = $"Desafío superado en {ap.Icao} — Grado {grade}!";
                EmitEvent(FlightEventKind.Victory, ObjectiveStatus);
            }
        }
    }

    private void TriggerCrash(string reason)
    {
        Crashed = true;
        CrashReason = reason;
        Atc.Phase = FlightPhase.Crashed;
        Autopilot.Enabled = false;
        Velocity = Vec3.Zero;
        EmitEvent(FlightEventKind.Crash, $"ACCIDENTE: {reason}");
    }

    private void UpdateTacticalTargets(double dt)
    {
        var rwy = _activeAirport.Runway;
        foreach (var t in TacticalTargets)
        {
            if (t.Intercepted) continue;

            // Gentle orbit around the desert range so targets stay inside the 16 km arena
            double rx = t.Position.X - rwy.CenterX;
            double rz = t.Position.Z - (rwy.CenterZ - 3200.0);
            double dist = Math.Sqrt(rx * rx + rz * rz);
            if (dist > 4200.0)
            {
                double backHdg = Math.Atan2(-rx, rz) * FlightUnits.RadToDeg;
                double diff = FlightUnits.WrapAngle180(backHdg - t.HeadingDeg);
                t.HeadingDeg = FlightUnits.NormalizeHeading(t.HeadingDeg + Math.Sign(diff) * Math.Min(Math.Abs(diff), 18.0 * dt));
            }
            else
            {
                t.HeadingDeg = FlightUnits.NormalizeHeading(t.HeadingDeg + 6.0 * dt);
            }

            double spd = t.Velocity.Length;
            t.Velocity = Vec3.HeadingForward(t.HeadingDeg) * spd;
            t.Position += t.Velocity * dt;
            t.AltitudeM = t.Position.Y;

            // Relative radar data
            Vec3 delta = t.Position - Position;
            double rangeM = delta.Length;
            t.RangeNm = rangeM * FlightUnits.MetersToNm;
            t.BearingDeg = FlightUnits.NormalizeHeading(Math.Atan2(delta.X, -delta.Z) * FlightUnits.RadToDeg);
            t.RelativeBearingDeg = FlightUnits.WrapAngle180(t.BearingDeg - Attitude.HeadingDeg);
            Vec3 dir = rangeM > 1.0 ? delta / rangeM : Attitude.Forward;
            t.ClosureKt = -Vec3.Dot(t.Velocity - Velocity, dir) * FlightUnits.MsToKnots;

            double forwardCos = Vec3.Dot(dir, Attitude.Forward);
            bool inCone = t.RangeNm <= 2.2 && forwardCos >= Math.Cos(24.0 * FlightUnits.DegToRad);
            if (inCone && !t.InLockCone)
            {
                EmitEvent(FlightEventKind.TargetLocked, $"LOCK radar: {t.Callsign} ({t.RangeNm:0.0} nm)");
            }
            t.InLockCone = inCone;
        }
    }

    private void UpdateGpws()
    {
        ActiveGpwsCallout = "";
        GpwsPullUp = false;
        GpwsGearWarn = false;

        if (OnGround)
        {
            _lastCalloutBucket = 9999;
            return;
        }

        // Altitude callouts on descent
        if (VerticalSpeedFpm < -120.0 && AglFeet <= 520.0)
        {
            int[] thresholds = { 500, 100, 50, 30, 10 };
            foreach (int th in thresholds)
            {
                if (AglFeet <= th + 8 && _lastCalloutBucket > th)
                {
                    _lastCalloutBucket = th;
                    ActiveGpwsCallout = $"{th}";
                    EmitEvent(FlightEventKind.Gpws, $"GPWS: {th}");
                    break;
                }
            }
        }

        if (AglFeet < 320.0 && VerticalSpeedFpm < -1450.0)
        {
            GpwsPullUp = true;
            ActiveGpwsCallout = "PULL UP";
            if (_gpwsCooldown <= 0.0)
            {
                _gpwsCooldown = 2.0;
                EmitEvent(FlightEventKind.Gpws, "GPWS: ¡PULL UP!");
            }
        }
        else if (Spec.HasRetractableGear && !GearDown && AglFeet < 480.0 && VerticalSpeedFpm < -200.0 && AirspeedKt < Spec.ApproachSpeedKt * 1.45)
        {
            GpwsGearWarn = true;
            ActiveGpwsCallout = "TOO LOW - GEAR";
            if (_gpwsCooldown <= 0.0)
            {
                _gpwsCooldown = 3.0;
                EmitEvent(FlightEventKind.Gpws, "GPWS: ¡TOO LOW - GEAR!");
            }
        }
        else if (IsStalling)
        {
            ActiveGpwsCallout = "STALL";
        }
        else if (IsOverspeed)
        {
            ActiveGpwsCallout = "OVERSPEED";
        }
    }

    public void UpdateNavigation()
    {
        var rwy = _activeAirport.Runway;
        Nav.ActiveAirportIcao = _activeAirport.Icao;
        Nav.ActiveRunwayId = rwy.Id;
        Nav.IlsActive = rwy.HasIls;

        Vec3 toTdz = Position - rwy.TouchdownZone;
        double alongFromTdz = -Vec3.Dot(toTdz, rwy.Forward); // positive when approaching from threshold side
        double crossFromCenter = Vec3.Dot(toTdz, rwy.Right);
        double horizDistM = Vec3.HorizontalDistance(Position, rwy.TouchdownZone);

        Nav.DmeNm = horizDistM * FlightUnits.MetersToNm;
        Nav.BearingToRunwayDeg = FlightUnits.NormalizeHeading(
            Math.Atan2(rwy.TouchdownZone.X - Position.X, -(rwy.TouchdownZone.Z - Position.Z)) * FlightUnits.RadToDeg);
        Nav.VorRadialDeg = FlightUnits.NormalizeHeading(Nav.BearingToRunwayDeg + 180.0);
        Nav.CrossTrackErrorM = crossFromCenter;

        // Real PAPI math (2.5° / 2.833° / 3.167° / 3.5°)
        double safeDist = Math.Max(40.0, Math.Abs(alongFromTdz));
        double glideAngleDeg = Math.Atan2(Position.Y - rwy.ElevationM, safeDist) * FlightUnits.RadToDeg;
        Nav.GlideAngleDeg = glideAngleDeg;
        Nav.PapiWhiteCount = ComputePapiWhiteLights(glideAngleDeg);

        // ILS Localizer (±2.5° full scale = ±2.5 dots)
        double locAngleDeg = Math.Atan2(crossFromCenter, safeDist) * FlightUnits.RadToDeg;
        // Positive dots = runway is to the RIGHT (fly right)
        Nav.LocalizerDots = Math.Clamp(-locAngleDeg / 1.0, -2.5, 2.5);
        Nav.LocalizerValid = rwy.HasIls && horizDistM < 14000.0 && alongFromTdz > -800.0;

        // ILS Glideslope (3.0° nominal, ±0.7° full scale = ±2.5 dots)
        double gsErrDeg = glideAngleDeg - 3.0;
        // Negative dots = too high (fly down), positive dots = too low (fly up)
        Nav.GlideslopeDots = Math.Clamp(-gsErrDeg / 0.28, -2.5, 2.5);
        Nav.GlideslopeValid = rwy.HasIls && horizDistM < 12000.0 && alongFromTdz > 80.0 && Math.Abs(crossFromCenter) < 1600.0;

        // Active waypoint in flight plan
        if (CurrentWaypointIndex < FlightPlan.Count)
        {
            var wp = FlightPlan[CurrentWaypointIndex];
            Nav.ActiveWaypointName = wp.Name;
            Nav.WaypointDistNm = Vec3.HorizontalDistance(Position, wp.Position) * FlightUnits.MetersToNm;
            Nav.WaypointBearingDeg = FlightUnits.NormalizeHeading(
                Math.Atan2(wp.Position.X - Position.X, -(wp.Position.Z - Position.Z)) * FlightUnits.RadToDeg);

            if (Vec3.HorizontalDistance(Position, wp.Position) <= wp.CaptureRadiusM && CurrentWaypointIndex < FlightPlan.Count - 1)
            {
                CurrentWaypointIndex++;
                var nextWp = FlightPlan[CurrentWaypointIndex];
                EmitEvent(FlightEventKind.Atc, $"ATC: Punto {wp.Name} cruzado. Continúe directo a {nextWp.Name}.");
            }
        }

        // Multi-waypoint IFR flight plan auto-advance (within 1.2 nm)
        if (FlightPlanWaypoints.Count > 0 && ActiveWaypointIndex < FlightPlanWaypoints.Count)
        {
            var ifrWp = FlightPlanWaypoints[ActiveWaypointIndex];
            double distNm = Vec3.HorizontalDistance(Position, ifrWp.Position) * FlightUnits.MetersToNm;
            if (distNm <= IfrWaypointAdvanceNm && ActiveWaypointIndex < FlightPlanWaypoints.Count - 1)
            {
                ActiveWaypointIndex++;
                var nextIfr = FlightPlanWaypoints[ActiveWaypointIndex];
                EmitEvent(FlightEventKind.Atc, $"IFR: Fix {ifrWp.Name} superado. Directo a {nextIfr.Name}.");
                ifrWp = nextIfr;
                distNm = Vec3.HorizontalDistance(Position, ifrWp.Position) * FlightUnits.MetersToNm;
            }
            if (FlightPlanWaypoints.Count > 1)
            {
                Nav.ActiveWaypointName = ifrWp.Name;
                Nav.WaypointDistNm = distNm;
                Nav.WaypointBearingDeg = FlightUnits.NormalizeHeading(
                    Math.Atan2(ifrWp.Position.X - Position.X, -(ifrWp.Position.Z - Position.Z)) * FlightUnits.RadToDeg);
            }
        }
    }

    public static int ComputePapiWhiteLights(double glideAngleDeg)
    {
        if (glideAngleDeg < 2.5) return 0;
        if (glideAngleDeg < 2.8333) return 1;
        if (glideAngleDeg <= 3.1667) return 2;
        if (glideAngleDeg <= 3.5) return 3;
        return 4;
    }

    private void UpdateAtc(bool forceAnnounce)
    {
        if (Crashed || IsTacticalMission) return;
        FlightPhase next = Atc.Phase;

        if (OnGround && AirspeedKt < 15.0 && !_hasBeenAirborne)
            next = FlightPhase.Preflight;
        else if (OnGround && AirspeedKt >= 15.0 && !_hasBeenAirborne)
            next = FlightPhase.Takeoff;
        else if (!OnGround && VerticalSpeedFpm > 250.0 && AglFeet < 1800.0)
            next = FlightPhase.Climb;
        else if (!OnGround && Nav.DmeNm < 2.2 && AglFeet < 900.0 && Math.Abs(Nav.LocalizerDots) < 1.8)
            next = FlightPhase.Final;
        else if (!OnGround && Nav.DmeNm < 5.5 && AglFeet < 2200.0)
            next = FlightPhase.Approach;
        else if (!OnGround)
            next = FlightPhase.Cruise;

        if (!forceAnnounce && next == Atc.Phase) return;
        Atc.Phase = next;
        Atc.MessageSequence++;

        var rwy = _activeAirport.Runway;
        Atc.LastMessage = next switch
        {
            FlightPhase.Preflight => $"{_activeAirport.Icao} Torre: Autorizado pista {rwy.Id}, viento {WindFromDeg:000}°/{WindSpeedKt:0} kt.",
            FlightPhase.Takeoff => $"{_activeAirport.Icao} Torre: Autorizado a despegue pista {rwy.Id}.",
            FlightPhase.Climb => $"{_activeAirport.Icao} Salida: Ascenso positivo confirmado, rumbo de pista.",
            FlightPhase.Cruise => $"Control: Contacto radar. Diríjase a {_activeAirport.Icao} (DME {Nav.DmeNm:0.1} nm).",
            FlightPhase.Approach => $"{_activeAirport.Icao} Aproximación: Vector ILS {rwy.IlsFreq} pista {rwy.Id}.",
            FlightPhase.Final => $"{_activeAirport.Icao} Torre: Autorizado a aterrizar pista {rwy.Id}.",
            FlightPhase.Landed => $"{_activeAirport.Icao} Tierra: Bienvenido. Mantenga eje y reduzca velocidad.",
            _ => Atc.LastMessage
        };

        if (!string.IsNullOrEmpty(Atc.LastMessage))
        {
            EmitEvent(FlightEventKind.Atc, Atc.LastMessage);
        }
    }

    private void UpdateObjectives()
    {
        if (ObjectiveComplete || ActiveLesson == null) return;

        switch (ActiveLesson.Id)
        {
            case "lesson_takeoff":
                if (!OnGround && Throttle > 0.70 && AglFeet >= 800.0)
                {
                    ObjectiveComplete = true;
                    ObjectiveStatus = "¡Lección 1 completada! Despegue y ascenso limpio.";
                    EmitEvent(FlightEventKind.Victory, ObjectiveStatus);
                }
                break;

            case "lesson_turns":
            {
                double hdgDiff = Math.Abs(FlightUnits.WrapAngle180(Attitude.HeadingDeg - 90.0));
                if (hdgDiff <= 18.0 && AglFeet >= 1200.0 && AglFeet <= 2600.0)
                {
                    _isTurnHeadingReached = true;
                }
                if (_isTurnHeadingReached)
                {
                    ObjectiveComplete = true;
                    ObjectiveStatus = "¡Lección 2 completada! Viraje coordinado a rumbo 090°.";
                    EmitEvent(FlightEventKind.Victory, ObjectiveStatus);
                }
                break;
            }

            case "lesson_pattern":
                if (FlightPlan.Count > 0 && Vec3.HorizontalDistance(Position, FlightPlan[0].Position) <= FlightPlan[0].CaptureRadiusM)
                {
                    ObjectiveComplete = true;
                    ObjectiveStatus = "¡Lección 3 completada! Punto de aproximación final alcanzado.";
                    EmitEvent(FlightEventKind.Victory, ObjectiveStatus);
                }
                break;
        }
    }

    private void UpdateObjectiveText()
    {
        if (ActiveLesson != null)
        {
            ObjectiveStatus = ActiveLesson.ObjectiveHint;
        }
        else if (ActiveChallenge != null)
        {
            ObjectiveStatus = ActiveChallenge.ObjectiveHint;
        }
        else
        {
            ObjectiveStatus = $"Vuelo libre — {Region.Name} ({_activeAirport.Icao})";
        }
    }

    private AirportDef FindNearestAirport()
    {
        AirportDef best = _activeAirport;
        double bestDist = double.MaxValue;
        foreach (var ap in Region.Airports)
        {
            double d = Vec3.HorizontalDistance(Position, ap.Runway.Center);
            if (d < bestDist)
            {
                bestDist = d;
                best = ap;
            }
        }
        return best;
    }

    public double LastPitchCmd => _lastPitchCmd;
    public double LastRollCmd => _lastRollCmd;
    public double LastYawCmd => _lastYawCmd;
}
