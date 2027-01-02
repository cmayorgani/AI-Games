namespace Atc.Simulation;

public enum SessionMode
{
    Tutorial,
    Oleadas,
    Infinito
}

public enum TrafficFlowMode
{
    Both,
    ArrivalsOnly,
    DeparturesOnly
}

public enum TrafficPeriod
{
    Valle,
    Normal,
    Pico
}

public sealed record ArrivalSequenceEntry(
    string Callsign,
    string RunwayId,
    double DistanceNm,
    double EtaSeconds,
    double SpacingSeconds,
    bool IsHolding);

public sealed record ReplayFlightPose(
    string Callsign,
    Vector2 PositionNm,
    double HeadingDeg,
    double AltitudeFeet,
    FlightRole Role,
    bool InEmergency);

public sealed record ReplayFrame(
    double TimeSeconds,
    double SweepAngleDeg,
    IReadOnlyList<ReplayFlightPose> Flights);

public sealed record SessionSummary(
    string AirportIcao,
    SessionMode Mode,
    int Seed,
    double ElapsedSeconds,
    int Score,
    int LandingsCompleted,
    int DeparturesCompleted,
    int GoArounds,
    int CriticalIncidents,
    int ZoneViolations,
    bool EndedByFailure,
    string EndReason,
    IReadOnlyList<string> KeyEvents,
    int ReadbacksCorrected = 0,
    int SafetyScore = 100,
    int EfficiencyScore = 100,
    string Grade = "A");

public sealed class AtcSession
{
    public const double FixedStepSeconds = 0.1;
    public const double MaxRealDeltaSeconds = 0.25;

    private readonly Random _rng;
    private readonly List<Flight> _flights = new();
    private readonly List<WeatherCell> _weatherCells = new();
    private readonly List<string> _keyEvents = new();
    private readonly Dictionary<string, double> _runwayBusyUntil = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (double UntilSeconds, WakeCategory LeaderWake, string LeaderCallsign)> _runwayWakeUntil = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _pendingReadbackErrors = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ReplayFrame> _replayFrames = new(64);
    private readonly Dictionary<string, double> _activeConflictCooldown = new();
    private readonly Dictionary<string, double> _zoneViolationCooldown = new();
    private readonly ConflictPredictor _predictor = new();
    private readonly List<string> _unlockedArrivalRunways = new();
    private readonly List<string> _unlockedDepartureRunways = new();

    private double _accumulator;
    private double _nextSpawnAtSeconds;
    private double _nextIncidentAtSeconds;
    private int _callsignCounter = 100;
    private double _alertRefreshTimer;
    private double _replayRecordTimer;
    private bool _windShiftTriggered;
    private int _lastWindShiftWave;
    private double _lastAnnouncedWindHeadingDeg;
    private double _windDriftTimer;
    private double _windNoticeTimer;

    private static readonly string[] Airlines = { "AUR", "NVA", "SKY", "IBE", "AMX", "AVA", "DAL", "UAL", "VLG", "CPA" };

    public AtcSession(
        AirportDefinition airport,
        SessionMode mode = SessionMode.Oleadas,
        int seed = 2026,
        TrafficFlowMode flowMode = TrafficFlowMode.Both)
    {
        Airport = airport;
        Projection = airport.CreateProjection();
        Mode = mode;
        FlowMode = flowMode;
        Seed = seed;
        _rng = new Random(seed);
        CurrentWind = airport.DefaultWind;
        _lastAnnouncedWindHeadingDeg = CurrentWind.DirectionDeg;
        ActiveConfigurationIndex = 0;
        Radio = new RadioChannel();
        MaxCriticalViolations = mode == SessionMode.Tutorial ? 10 : Math.Max(3, 6 - airport.Difficulty / 2);

        UnlockRunwaysForWave(announce: false);
        SeedInitialTraffic();
        ScheduleNextSpawn();
        _nextIncidentAtSeconds = mode == SessionMode.Tutorial ? 9999 : Math.Max(35, 90 - airport.Difficulty * 10);
        RefreshAlerts();
    }

    public AirportDefinition Airport { get; }
    public GeoProjection Projection { get; }
    public SessionMode Mode { get; }
    public TrafficFlowMode FlowMode { get; private set; }
    public int Seed { get; }
    public int Wave { get; private set; } = 1;
    public int EffectiveDifficulty => Airport.Difficulty + Wave - 1;
    public string DifficultyLabel => Airport.Difficulty switch
    {
        1 => "Fácil",
        2 => "Media",
        3 => "Alta",
        4 => "Difícil",
        >= 5 => "Experto",
        _ => "Fácil"
    };
    public int ActiveConfigurationIndex { get; private set; }
    public RunwayConfiguration ActiveConfiguration => Airport.Configurations[ActiveConfigurationIndex];
    public IReadOnlyList<string> UnlockedArrivalRunways => _unlockedArrivalRunways;
    public IReadOnlyList<string> UnlockedDepartureRunways => _unlockedDepartureRunways;
    public WindCondition CurrentWind { get; private set; }
    public string? WindShiftNotice { get; private set; }
    public TrafficPeriod CurrentTrafficPeriod => GetTrafficPeriod(ElapsedSeconds);
    public double TrafficSpawnMultiplier => GetSpawnMultiplier(CurrentTrafficPeriod);
    public double ElapsedSeconds { get; private set; }
    public bool Paused { get; private set; }
    public double TimeScale { get; private set; } = 1.0;
    public int Score { get; private set; }
    public int LandingsCompleted { get; private set; }
    public int DeparturesCompleted { get; private set; }
    public int GoArounds { get; private set; }
    public int CriticalIncidents { get; private set; }
    public int ZoneViolations { get; private set; }
    public int ReadbacksCorrected { get; private set; }
    public int PendingReadbackErrorsCount => _pendingReadbackErrors.Count;
    public IReadOnlyList<ReplayFrame> ReplayFrames => _replayFrames;
    public int MaxCriticalViolations { get; }
    public bool IsFinished { get; private set; }
    public string EndReason { get; private set; } = "";
    public double RadarSweepAngleDegrees { get; private set; }
    public double RadarSweepPeriodSeconds { get; set; } = 4.5;

    public IReadOnlyList<Flight> Flights => _flights;
    public IReadOnlyList<WeatherCell> WeatherCells => _weatherCells;
    public RadioChannel Radio { get; }
    public IReadOnlyList<Conflict> ActiveConflicts { get; private set; } = Array.Empty<Conflict>();
    public IReadOnlyList<MsawAlert> ActiveMsawAlerts { get; private set; } = Array.Empty<MsawAlert>();
    public IReadOnlyList<ExclusionAlert> ActiveExclusionAlerts { get; private set; } = Array.Empty<ExclusionAlert>();
    public IReadOnlyList<string> KeyEvents => _keyEvents;

    public event Action? StateChanged;

    public void SetPaused(bool paused)
    {
        Paused = paused;
        StateChanged?.Invoke();
    }

    public void SetTimeScale(double scale)
    {
        if (scale is >= 0.25 and <= 8.0)
        {
            TimeScale = scale;
            StateChanged?.Invoke();
        }
    }

    public void SetFlowMode(TrafficFlowMode mode)
    {
        if (FlowMode == mode)
        {
            return;
        }

        FlowMode = mode;
        string label = mode switch
        {
            TrafficFlowMode.ArrivalsOnly => "Solo Entrantes",
            TrafficFlowMode.DeparturesOnly => "Solo Salientes",
            _ => "Entrantes y Salientes"
        };
        string note = $"Flujo de tráfico ajustado a: {label}.";
        LogEvent(note);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao, note);
        UnlockRunwaysForWave(announce: true);
        if (mode == TrafficFlowMode.DeparturesOnly && !_flights.Any(f => f.IsActive && f.Role == FlightRole.Departure))
        {
            SpawnDepartureReady();
        }
        else if (mode == TrafficFlowMode.ArrivalsOnly && !_flights.Any(f => f.IsActive && f.Role == FlightRole.Arrival))
        {
            SpawnScheduledArrival();
        }
        StateChanged?.Invoke();
    }

    public bool IsRunwayUnlockedForArrival(string runwayId) =>
        _unlockedArrivalRunways.Contains(runwayId, StringComparer.OrdinalIgnoreCase);

    public bool IsRunwayUnlockedForDeparture(string runwayId) =>
        _unlockedDepartureRunways.Contains(runwayId, StringComparer.OrdinalIgnoreCase);

    public void SwitchRunwayConfiguration(int index)
    {
        if (index >= 0 && index < Airport.Configurations.Count && index != ActiveConfigurationIndex)
        {
            ActiveConfigurationIndex = index;
            UnlockRunwaysForWave(announce: false);
            string note = $"Cambio a {ActiveConfiguration.Name} (ARR: {string.Join("/", _unlockedArrivalRunways)} · DEP: {string.Join("/", _unlockedDepartureRunways)})";
            LogEvent(note);
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao, note, isPriority: true);
            StateChanged?.Invoke();
        }
    }

    public bool IsRunwayOccupied(string runwayId) =>
        _runwayBusyUntil.TryGetValue(runwayId, out double busyUntil) && ElapsedSeconds < busyUntil;

    public double GetRunwayWakeRemainingSeconds(string runwayId)
    {
        if (_runwayWakeUntil.TryGetValue(runwayId, out var entry) && entry.UntilSeconds > ElapsedSeconds)
        {
            return entry.UntilSeconds - ElapsedSeconds;
        }
        return 0.0;
    }

    public (WakeCategory Wake, string Callsign)? GetRunwayWakeLeader(string runwayId)
    {
        if (_runwayWakeUntil.TryGetValue(runwayId, out var entry) && entry.UntilSeconds > ElapsedSeconds)
        {
            return (entry.LeaderWake, entry.LeaderCallsign);
        }
        return null;
    }

    public void RegisterRunwayWake(string runwayId, Flight leader)
    {
        double duration = leader.Performance.WakeCategory switch
        {
            WakeCategory.Super => 120.0,
            WakeCategory.Heavy => 90.0,
            _ => 0.0
        };
        if (duration > 0.0)
        {
            _runwayWakeUntil[runwayId] = (ElapsedSeconds + duration, leader.Performance.WakeCategory, leader.Callsign);
        }
    }

    public double GetTailwindKnots(string runwayId)
    {
        var rwy = Airport.FindRunway(runwayId);
        if (rwy == null)
        {
            return 0.0;
        }
        // Viento de cola positivo cuando viene de atrás del rumbo de pista
        double angleDiffRad = (CurrentWind.DirectionDeg - rwy.HeadingMag) * Math.PI / 180.0;
        return -Math.Cos(angleDiffRad) * CurrentWind.SpeedKnots;
    }

    public bool HasActiveTailwindAdvisory =>
        _unlockedArrivalRunways.Any(rwy => GetTailwindKnots(rwy) > 8.0);

    public bool HasPendingReadbackError(Flight flight) =>
        _pendingReadbackErrors.Contains(flight.Callsign);

    public bool AcknowledgeContact(Flight flight)
    {
        if (!flight.IsActive || !flight.NeedsContact)
        {
            return false;
        }

        flight.NeedsContact = false;
        Score += 50;
        string msg = $"Contacto radar confirmado para {flight.Callsign} (+50 pts).";
        LogEvent(msg);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Atc, flight.Callsign, "Contacto radar, identifique y prosiga según autorización.");
        Radio.Enqueue(ElapsedSeconds, RadioSpeaker.Pilot, flight.Callsign, "Contacto radar copiado.", durationSeconds: 1.0);
        StateChanged?.Invoke();
        return true;
    }

    public bool PerformHandoff(Flight flight)
    {
        bool ready = flight.IsActive
            && flight.Role == FlightRole.Departure
            && (flight.NeedsHandoff || flight.AltitudeFeet > 16000.0 || flight.Position.Length >= 18.0);
        if (!ready)
        {
            return false;
        }

        flight.NeedsHandoff = false;
        flight.HandoffCompleted = true;
        DeparturesCompleted++;
        Score += 100;
        flight.SetOutsideSector();
        string msg = $"Traspaso de sector (HO) completado para {flight.Callsign} (+100 pts).";
        LogEvent(msg);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Atc, flight.Callsign, "Contacte con Centro de Control, buen día.");
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Pilot, flight.Callsign, "Cambiando a Centro, gracias y buen día.");
        StateChanged?.Invoke();
        return true;
    }

    public IReadOnlyList<string> GetIlsWeatherAdvisories()
    {
        var advisories = new List<string>();
        if (_weatherCells.Count == 0 || _unlockedArrivalRunways.Count == 0)
        {
            return advisories;
        }

        foreach (var rwyId in _unlockedArrivalRunways)
        {
            var rwy = Airport.FindRunway(rwyId);
            if (rwy == null)
            {
                continue;
            }

            Vector2 thresholdNm = Projection.ToLocalNm(rwy.ThresholdCoordinate);
            double trueFinal = Vector2.NormalizeDegrees(rwy.HeadingMag + Projection.MagneticVariation);
            Vector2 reciprocalUnit = Vector2.FromHeading(Vector2.NormalizeDegrees(trueFinal + 180.0));
            Vector2 start = thresholdNm;
            Vector2 end = thresholdNm + reciprocalUnit * 10.0;
            Vector2 seg = end - start;
            double segLenSq = Math.Max(1e-9, Vector2.Dot(seg, seg));

            foreach (var cell in _weatherCells)
            {
                if (cell.TopAltitudeFeet < rwy.TdzeFeet)
                {
                    continue;
                }

                double t = Math.Clamp(Vector2.Dot(cell.CenterNm - start, seg) / segLenSq, 0.0, 1.0);
                Vector2 closest = start + seg * t;
                if (cell.CenterNm.DistanceTo(closest) <= cell.RadiusNm)
                {
                    advisories.Add($"[WX {cell.Intensity.ToString().ToUpperInvariant()}] Senda ILS RWY {rwy.Id} ({cell.Id})");
                }
            }
        }

        return advisories;
    }

    public void AddWeatherCellForTest(WeatherCell cell)
    {
        _weatherCells.Add(cell);
        StateChanged?.Invoke();
    }

    public bool CorrectReadback(Flight flight)
    {
        if (!_pendingReadbackErrors.Remove(flight.Callsign))
        {
            return false;
        }

        ReadbacksCorrected++;
        Score += 75;
        string msg = $"Corrección confirmada para {flight.Callsign}: colación rectificada (+75 pts).";
        LogEvent(msg);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Atc, flight.Callsign, "Negativo, verifique instrucción anterior.");
        Radio.Enqueue(ElapsedSeconds, RadioSpeaker.Pilot, flight.Callsign, "Corregido, copiado y ejecutando.", durationSeconds: 1.2);
        StateChanged?.Invoke();
        return true;
    }

    public IReadOnlyList<ArrivalSequenceEntry> GetArrivalSequence()
    {
        var activeArrivals = _flights
            .Where(f => f.IsActive && f.Role == FlightRole.Arrival)
            .Select(f =>
            {
                string rwyId = f.AssignedRunwayId
                    ?? (_unlockedArrivalRunways.Count > 0 ? _unlockedArrivalRunways[0] : ActiveConfiguration.Arrivals[0]);
                var rwy = Airport.FindRunway(rwyId);
                var thr = rwy != null ? Projection.ToLocalNm(rwy.ThresholdCoordinate) : Vector2.Zero;
                double distNm = f.Position.DistanceTo(thr);
                double spdKnots = Math.Max(120.0, f.SpeedKnots);
                double etaSec = (distNm / spdKnots) * 3600.0;
                bool isHolding = f.State == FlightState.EnEspera;
                return (f.Callsign, rwyId, distNm, etaSec, isHolding);
            })
            .OrderBy(e => e.etaSec)
            .ToArray();

        var result = new List<ArrivalSequenceEntry>(activeArrivals.Length);
        for (int i = 0; i < activeArrivals.Length; i++)
        {
            var cur = activeArrivals[i];
            double spacingSec = i == 0 ? 0.0 : Math.Max(0.0, cur.etaSec - activeArrivals[i - 1].etaSec);
            result.Add(new ArrivalSequenceEntry(cur.Callsign, cur.rwyId, cur.distNm, cur.etaSec, spacingSec, cur.isHolding));
        }
        return result;
    }

    public ReplayFrame? GetReplayFrameAtOffset(double secondsBack)
    {
        if (_replayFrames.Count == 0)
        {
            return null;
        }
        double targetTime = ElapsedSeconds - Math.Clamp(secondsBack, 0.0, 60.0);
        ReplayFrame best = _replayFrames[0];
        double bestDiff = Math.Abs(best.TimeSeconds - targetTime);
        for (int i = 1; i < _replayFrames.Count; i++)
        {
            double diff = Math.Abs(_replayFrames[i].TimeSeconds - targetTime);
            if (diff < bestDiff)
            {
                best = _replayFrames[i];
                bestDiff = diff;
            }
        }
        return best;
    }

    public void SetWindForTest(WindCondition wind)
    {
        CurrentWind = wind;
        _lastAnnouncedWindHeadingDeg = wind.DirectionDeg;
        StateChanged?.Invoke();
    }

    public static TrafficPeriod GetTrafficPeriod(double elapsedSeconds)
    {
        double phase = ((elapsedSeconds % 180.0) + 180.0) % 180.0;
        if (phase < 60.0)
        {
            return TrafficPeriod.Normal;
        }
        if (phase < 120.0)
        {
            return TrafficPeriod.Pico;
        }
        return TrafficPeriod.Valle;
    }

    public static double GetSpawnMultiplier(TrafficPeriod period) => period switch
    {
        TrafficPeriod.Valle => 1.35,
        TrafficPeriod.Pico => 0.72,
        _ => 1.0
    };

    public string GetPreferredRunwayHint()
    {
        if (Airport.Runways.Count == 0)
        {
            return "---";
        }

        RunwayDefinition best = Airport.Runways[0];
        double bestHeadwind = double.NegativeInfinity;
        foreach (var rwy in Airport.Runways)
        {
            double angleDiffRad = (CurrentWind.DirectionDeg - rwy.HeadingMag) * Math.PI / 180.0;
            double headwind = Math.Cos(angleDiffRad) * Math.Max(1.0, CurrentWind.SpeedKnots);
            if (headwind > bestHeadwind)
            {
                bestHeadwind = headwind;
                best = rwy;
            }
        }
        return $"RWY {best.Id} ({best.HeadingMag:000}°)";
    }

    public void ShiftWind(double deltaHeadingDeg, double newSpeedKnots)
    {
        double newHeading = Vector2.NormalizeDegrees(CurrentWind.DirectionDeg + deltaHeadingDeg);
        double clampedSpeed = Math.Clamp(newSpeedKnots, 0.0, 60.0);
        CurrentWind = new WindCondition(newHeading, clampedSpeed);

        double shiftFromAnnounced = Math.Abs(Vector2.ShortestAngleDelta(_lastAnnouncedWindHeadingDeg, newHeading));
        if (shiftFromAnnounced >= 35.0)
        {
            _lastAnnouncedWindHeadingDeg = newHeading;
            string hint = GetPreferredRunwayHint();
            string notice = $"CAMBIO DE VIENTO {newHeading:000}/{clampedSpeed:0}kt (Δ{shiftFromAnnounced:0}°) · Pista recomendada: {hint}";
            WindShiftNotice = notice;
            _windNoticeTimer = 20.0;
            LogEvent(notice);
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "MET", notice, isPriority: true);
        }

        StateChanged?.Invoke();
    }

    public static int CalculateLandingScore(Flight flight) =>
        flight.EmergencyKind != EmergencyKind.None ? 600 : flight.InEmergency ? 450 : 250;

    public bool DeclareMayday(Flight flight, EmergencyKind kind)
    {
        if (!flight.IsActive || kind == EmergencyKind.None || flight.State == FlightState.EnTierraListo)
        {
            return false;
        }

        string label = kind switch
        {
            EmergencyKind.EngineFailure => "Falla de motor",
            EmergencyKind.LowFuel => "Combustible crítico",
            EmergencyKind.Medical => "Emergencia médica",
            _ => "Emergencia"
        };
        flight.DeclareMayday(kind, $"MAYDAY — {label}");
        string msg = $"MAYDAY MAYDAY {flight.Callsign} ({label}) — Prioridad inmediata a pista.";
        LogEvent(msg);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Pilot, flight.Callsign, msg, isPriority: true);
        StateChanged?.Invoke();
        return true;
    }

    public CommandResult IssueCommand(Flight flight, FlightCommand command)
    {
        if (command is ClearApproachCommand appCmd && !IsRunwayUnlockedForArrival(appCmd.RunwayId))
        {
            var denied = new CommandResult(false, $"Pista {appCmd.RunwayId} aún cerrada para aterrizajes (se apertura al subir la dificultad).");
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Atc, flight.Callsign, denied.Message, isPriority: true);
            StateChanged?.Invoke();
            return denied;
        }

        if (command is TakeoffCommand depCmd && !IsRunwayUnlockedForDeparture(depCmd.RunwayId))
        {
            var denied = new CommandResult(false, $"Pista {depCmd.RunwayId} aún cerrada para despegues (se apertura al subir la dificultad).");
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Atc, flight.Callsign, denied.Message, isPriority: true);
            StateChanged?.Invoke();
            return denied;
        }

        if (command is TakeoffCommand wakeCheckCmd)
        {
            double wakeRem = GetRunwayWakeRemainingSeconds(wakeCheckCmd.RunwayId);
            var wakeLeader = GetRunwayWakeLeader(wakeCheckCmd.RunwayId);
            if (wakeRem > 0.0 && wakeLeader.HasValue && flight.Performance.WakeCategory < wakeLeader.Value.Wake)
            {
                string wakeWarn = $"PRECAUCIÓN ESTELA TURBULENTA RWY {wakeCheckCmd.RunwayId}: {wakeLeader.Value.Wake} ({wakeLeader.Value.Callsign}) · {wakeRem:0}s restantes.";
                Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "RECAT", wakeWarn, isPriority: true);
                LogEvent(wakeWarn);
            }
        }

        var result = flight.TrySetCommand(command);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Atc, flight.Callsign, result.Message, isPriority: !result.Accepted);
        if (result.Accepted)
        {
            if (command is TakeoffCommand okDep)
            {
                RegisterRunwayWake(okDep.RunwayId, flight);
            }

            // Simular error ocasional de readback según dificultad del aeropuerto y oleada
            double misreadChance = Math.Clamp(0.02 + Airport.Difficulty * 0.015, 0.03, 0.11);
            bool readbackError = Mode != SessionMode.Tutorial
                && Wave >= 2
                && command is AltitudeCommand or HeadingCommand
                && _rng.NextDouble() < misreadChance;

            string reply = readbackError
                ? BuildMisreadReply(command)
                : $"Copiado, {result.Message}";

            Radio.Enqueue(ElapsedSeconds, RadioSpeaker.Pilot, flight.Callsign, reply,
                durationSeconds: 1.8, isReadbackError: readbackError, isPriority: readbackError);

            if (readbackError)
            {
                _pendingReadbackErrors.Add(flight.Callsign);
                LogEvent($"Posible error de colación en {flight.Callsign}: verifique {command.GetType().Name}.");
            }
        }

        StateChanged?.Invoke();
        return result;
    }

    public TextCommandExecutionResult ExecuteTextCommand(string rawInput, Flight? selectedFlight)
    {
        var parsed = AtcCommandParser.Parse(rawInput, this, selectedFlight);
        if (!parsed.Success)
        {
            return new TextCommandExecutionResult(false, parsed.TargetFlight, parsed.Message);
        }

        if (parsed.SwitchConfigIndex is int cfgIdx)
        {
            SwitchRunwayConfiguration(cfgIdx);
            return new TextCommandExecutionResult(true, null, $"Configuración activa: {ActiveConfiguration.Name}");
        }

        var target = parsed.TargetFlight!;
        bool allAccepted = true;
        var results = new List<string>();

        if (parsed.CorrectReadback)
        {
            bool corrected = CorrectReadback(target);
            if (corrected)
            {
                results.Add("Colación corregida (+75 pts)");
            }
            else
            {
                allAccepted = false;
                results.Add($"Sin error de colación pendiente en {target.Callsign}");
            }
        }

        if (parsed.AcknowledgeContact)
        {
            if (AcknowledgeContact(target))
            {
                results.Add("Contacto confirmado (+50 pts)");
            }
            else
            {
                allAccepted = false;
                results.Add($"{target.Callsign} no requiere contacto inicial pendiente");
            }
        }

        if (parsed.PerformHandoff)
        {
            if (PerformHandoff(target))
            {
                results.Add("Traspaso de sector completado (+100 pts)");
            }
            else
            {
                allAccepted = false;
                results.Add($"{target.Callsign} no está listo para traspaso (salidas > FL160 o ≥ 18 NM)");
            }
        }

        foreach (var cmd in parsed.Commands)
        {
            var res = IssueCommand(target, cmd);
            if (!res.Accepted)
            {
                allAccepted = false;
            }
            results.Add(res.Message);
        }

        string msg = results.Count > 0
            ? $"{target.Callsign}: {string.Join(" · ", results)}"
            : parsed.Message;
        return new TextCommandExecutionResult(allAccepted, target, msg);
    }

    public void Update(double realSeconds)
    {
        if (Paused || IsFinished || realSeconds <= 0)
        {
            return;
        }

        double clamped = Math.Min(realSeconds, MaxRealDeltaSeconds);
        _accumulator += clamped * TimeScale;
        bool stepped = false;

        while (_accumulator >= FixedStepSeconds)
        {
            Step(FixedStepSeconds);
            _accumulator -= FixedStepSeconds;
            stepped = true;
            if (IsFinished)
            {
                break;
            }
        }

        if (stepped)
        {
            StateChanged?.Invoke();
        }
    }

    public void Step(double dt)
    {
        if (IsFinished)
        {
            return;
        }

        double prevSweep = RadarSweepAngleDegrees;
        RadarSweepAngleDegrees = Vector2.NormalizeDegrees(RadarSweepAngleDegrees + 360.0 / RadarSweepPeriodSeconds * dt);

        foreach (var cell in _weatherCells)
        {
            cell.Advance(dt);
        }

        foreach (var flight in _flights)
        {
            if (!flight.IsActive)
            {
                continue;
            }

            // Iluminar eco primario cuando el haz cruza la marcación del avión
            double bearingFromCenter = flight.Position.ToHeadingDegrees();
            if (DidSweepCross(prevSweep, RadarSweepAngleDegrees, bearingFromCenter))
            {
                flight.SweepFlash = 1.0;
            }

            flight.Advance(dt, Airport, Projection, CurrentWind, ElapsedSeconds);

            // Verificar aterrizaje / Go-Around
            CheckArrivalOutcome(flight);

            // Verificar traspaso de sector (HO) y salida del sector
            if (flight.IsActive && flight.Role == FlightRole.Departure && flight.State != FlightState.EnTierraListo)
            {
                if (!flight.NeedsHandoff && !flight.HandoffCompleted
                    && (flight.AltitudeFeet > 16000.0 || flight.Position.Length >= 18.0))
                {
                    flight.NeedsHandoff = true;
                    string hoNote = $"{flight.Callsign} listo para traspaso de sector (HO).";
                    LogEvent(hoNote);
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "CTR", hoNote);
                }
            }

            if (flight.IsActive && flight.Role is FlightRole.Departure or FlightRole.VfrTraffic or FlightRole.MilitaryTransit)
            {
                if (flight.Position.Length > Airport.RadarRangeNm + 4.0)
                {
                    if (flight.Role == FlightRole.Departure)
                    {
                        DeparturesCompleted++;
                        Score += 150;
                        LogEvent($"Salida completada: {flight.Callsign}");
                    }
                    flight.SetOutsideSector();
                }
            }
        }

        ElapsedSeconds += dt;
        Radio.Update(ElapsedSeconds);

        // Deriva suave periódica de viento en sesiones largas
        if (_windNoticeTimer > 0)
        {
            _windNoticeTimer = Math.Max(0, _windNoticeTimer - dt);
            if (_windNoticeTimer <= 0)
            {
                WindShiftNotice = null;
            }
        }
        _windDriftTimer += dt;
        if (Mode != SessionMode.Tutorial && _windDriftTimer >= 90.0)
        {
            _windDriftTimer = 0.0;
            double deltaHdg = (_rng.NextDouble() * 24.0) - 10.0;
            double nextSpd = Math.Clamp(CurrentWind.SpeedKnots + (_rng.NextDouble() * 4.0 - 2.0), 4.0, 28.0);
            ShiftWind(deltaHdg, nextSpd);
        }

        // Generación de tráfico y eventos
        if (ElapsedSeconds >= _nextSpawnAtSeconds)
        {
            SpawnScheduledFlight();
            ScheduleNextSpawn();
        }

        if (ElapsedSeconds >= _nextIncidentAtSeconds)
        {
            TriggerNextIncident();
            _nextIncidentAtSeconds = ElapsedSeconds + _rng.Next(65, 115);
        }

        // Progresión de oleadas y apertura progresiva de pistas
        int completed = LandingsCompleted + DeparturesCompleted;
        int newWave = 1 + completed / 3;
        if (newWave > Wave)
        {
            Wave = newWave;
            LogEvent($"Oleada {Wave} iniciada (Dificultad efectiva {EffectiveDifficulty}).");
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao,
                $"Oleada {Wave}: incremento de densidad de tráfico.");
            UnlockRunwaysForWave(announce: true);
            if ((!_windShiftTriggered && Wave >= 4 || (Mode == SessionMode.Infinito && Wave >= 4 && Wave - _lastWindShiftWave >= 3))
                && Airport.Configurations.Count > 1)
            {
                _windShiftTriggered = true;
                _lastWindShiftWave = Wave;
                int nextIdx = (ActiveConfigurationIndex + 1) % Airport.Configurations.Count;
                double targetWindHdg = Airport.Configurations[nextIdx].PreferredWindHeadingMag;
                double deltaToNext = Vector2.ShortestAngleDelta(CurrentWind.DirectionDeg, targetWindHdg);
                ShiftWind(deltaToNext, 14);
                string msg = $"Sugerencia operativa: considere cambiar a {Airport.Configurations[nextIdx].Name} ({GetPreferredRunwayHint()}).";
                LogEvent(msg);
                Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao, msg, isPriority: true);
            }
        }

        // Búfer circular de Replay táctico (1 frame por segundo, últimos 60 s)
        _replayRecordTimer += dt;
        if (_replayRecordTimer >= 1.0)
        {
            _replayRecordTimer -= 1.0;
            RecordReplayFrame();
        }

        // Refrescar alertas de seguridad periódicamente (cada 0.5 s sim)
        _alertRefreshTimer += dt;
        if (_alertRefreshTimer >= 0.5)
        {
            _alertRefreshTimer = 0;
            RefreshAlerts();
        }

        // Limpiar vuelos completados muy antiguos si excede capacidad
        if (_flights.Count > 28)
        {
            _flights.RemoveAll(f => !f.IsActive && _flights.Count > 22);
        }

        if (Mode == SessionMode.Oleadas && completed >= 15)
        {
            IsFinished = true;
            EndReason = "Escenario completado con éxito.";
            LogEvent(EndReason);
        }
        else if (CriticalIncidents + ZoneViolations >= MaxCriticalViolations)
        {
            IsFinished = true;
            EndReason = $"Límite de infracciones críticas alcanzado ({MaxCriticalViolations}).";
            LogEvent(EndReason);
        }
    }

    public SessionSummary GetSummary()
    {
        int safetyScore = Math.Clamp(100 - CriticalIncidents * 20 - ZoneViolations * 15 - GoArounds * 5, 0, 100);
        int ops = LandingsCompleted + DeparturesCompleted;
        int efficiencyScore = Math.Clamp(60 + ops * 4 + ReadbacksCorrected * 5 - GoArounds * 6, 0, 100);
        double avg = safetyScore * 0.65 + efficiencyScore * 0.35;
        string grade = avg >= 92 ? "S" : avg >= 82 ? "A" : avg >= 70 ? "B" : avg >= 55 ? "C" : "D";

        return new SessionSummary(
            Airport.Icao,
            Mode,
            Seed,
            ElapsedSeconds,
            Score,
            LandingsCompleted,
            DeparturesCompleted,
            GoArounds,
            CriticalIncidents,
            ZoneViolations,
            CriticalIncidents + ZoneViolations >= MaxCriticalViolations,
            EndReason,
            _keyEvents.TakeLast(12).ToArray(),
            ReadbacksCorrected,
            safetyScore,
            efficiencyScore,
            grade);
    }

    public void RecordReplayFrame()
    {
        var poses = _flights
            .Where(f => f.IsActive)
            .Select(f => new ReplayFlightPose(f.Callsign, f.Position, f.HeadingDegrees, f.AltitudeFeet, f.Role, f.InEmergency))
            .ToArray();
        _replayFrames.Add(new ReplayFrame(ElapsedSeconds, RadarSweepAngleDegrees, poses));
        if (_replayFrames.Count > 60)
        {
            _replayFrames.RemoveAt(0);
        }
    }

    public void SeedReadbackErrorForTest(Flight flight) => _pendingReadbackErrors.Add(flight.Callsign);

    private void RefreshAlerts()
    {
        ActiveConflicts = _predictor.Predict(_flights, Airport, Projection, CurrentWind);
        ActiveMsawAlerts = _predictor.EvaluateMsaw(_flights, Airport, Projection);
        ActiveExclusionAlerts = _predictor.EvaluateExclusionZones(_flights, Airport, Projection);

        foreach (var conflict in ActiveConflicts)
        {
            if (conflict.Severity == ConflictSeverity.Critico && conflict.TimeToClosestSeconds <= 10.0)
            {
                string key = string.CompareOrdinal(conflict.First.Callsign, conflict.Second.Callsign) < 0
                    ? $"{conflict.First.Callsign}|{conflict.Second.Callsign}"
                    : $"{conflict.Second.Callsign}|{conflict.First.Callsign}";
                if (!_activeConflictCooldown.TryGetValue(key, out double nextAllowed) || ElapsedSeconds >= nextAllowed)
                {
                    _activeConflictCooldown[key] = ElapsedSeconds + 35.0;
                    CriticalIncidents++;
                    Score = Math.Max(0, Score - 200);
                    string msg = $"Infracción crítica {conflict.First.Callsign} ↔ {conflict.Second.Callsign} ({conflict.Reason})";
                    LogEvent(msg);
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "CA", msg, isPriority: true);
                }
            }
        }

        foreach (var zoneAlert in ActiveExclusionAlerts)
        {
            if (zoneAlert.Severity == ConflictSeverity.Critico)
            {
                string key = $"{zoneAlert.Flight.Callsign}|{zoneAlert.Zone.Id}";
                if (!_zoneViolationCooldown.TryGetValue(key, out double nextAllowed) || ElapsedSeconds >= nextAllowed)
                {
                    _zoneViolationCooldown[key] = ElapsedSeconds + 40.0;
                    ZoneViolations++;
                    Score = Math.Max(0, Score - 180);
                    string msg = $"Violación de zona {zoneAlert.Zone.Id} por {zoneAlert.Flight.Callsign}";
                    LogEvent(msg);
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "EXCL", msg, isPriority: true);
                }
            }
        }
    }

    private void CheckArrivalOutcome(Flight flight)
    {
        if (flight.ArmedApproach == null)
        {
            return;
        }

        var app = flight.ArmedApproach;
        double dist = flight.Position.DistanceTo(app.ThresholdNm);
        if (dist > 0.65)
        {
            return;
        }

        bool stabilized = flight.State == FlightState.EnAproximacion
            && flight.AltitudeFeet <= app.TdzeFeet + 750
            && flight.SpeedKnots <= 195
            && !IsRunwayOccupied(app.RunwayId)
            && !_weatherCells.Any(w => w.Intensity == WeatherIntensity.Severa && w.Contains(app.ThresholdNm, app.TdzeFeet + 400));

        if (stabilized)
        {
            flight.MarkLanded();
            _runwayBusyUntil[app.RunwayId] = ElapsedSeconds + (flight.InEmergency ? 75.0 : 30.0);
            RegisterRunwayWake(app.RunwayId, flight);
            LandingsCompleted++;
            int bonus = CalculateLandingScore(flight);
            Score += bonus;
            string extra = flight.EmergencyKind != EmergencyKind.None ? " [BONUS MAYDAY]" : "";
            string msg = $"Aterrizaje completado {flight.Callsign} RWY {app.RunwayId} (+{bonus}){extra}.";
            LogEvent(msg);
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao, msg, isPriority: flight.InEmergency);
        }
        else
        {
            var rwy = Airport.FindRunway(app.RunwayId);
            double missedHdg = rwy?.Ils?.MissedHeadingMag ?? app.FinalHeadingMag;
            double missedAlt = rwy?.Ils?.MissedAltitudeFeet ?? (Airport.ElevationFeet + 4000);
            string reason = IsRunwayOccupied(app.RunwayId) ? "pista ocupada" : "aproximación no estabilizada";
            flight.TriggerGoAround(missedHdg, missedAlt, reason);
            GoArounds++;
            Score = Math.Max(0, Score - 75);
            string msg = $"{flight.Callsign} frustrada RWY {app.RunwayId}: {reason}.";
            LogEvent(msg);
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Pilot, flight.Callsign, msg, isPriority: true);
        }
    }

    private void UnlockRunwaysForWave(bool announce)
    {
        var cfg = ActiveConfiguration;
        var prevArr = new HashSet<string>(_unlockedArrivalRunways, StringComparer.OrdinalIgnoreCase);
        var prevDep = new HashSet<string>(_unlockedDepartureRunways, StringComparer.OrdinalIgnoreCase);

        _unlockedArrivalRunways.Clear();
        _unlockedDepartureRunways.Clear();

        // Siempre inicia con 1 pista para aterrizar y 1 pista para despegar
        int arrLimit = Wave >= 3 ? cfg.Arrivals.Count : Wave >= 2 ? Math.Min(2, cfg.Arrivals.Count) : Math.Min(1, cfg.Arrivals.Count);
        int depLimit = Wave >= 3 ? cfg.Departures.Count
            : (Wave >= 2 && FlowMode == TrafficFlowMode.DeparturesOnly) ? Math.Min(2, cfg.Departures.Count)
            : Math.Min(1, cfg.Departures.Count);

        for (int i = 0; i < arrLimit; i++)
        {
            _unlockedArrivalRunways.Add(cfg.Arrivals[i]);
        }

        for (int i = 0; i < depLimit; i++)
        {
            _unlockedDepartureRunways.Add(cfg.Departures[i]);
        }

        if (!announce)
        {
            return;
        }

        foreach (var rwy in _unlockedArrivalRunways.Where(r => !prevArr.Contains(r)))
        {
            string msg = $"Pista {rwy} aperturada para aterrizajes.";
            LogEvent(msg);
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao, msg, isPriority: true);
        }

        foreach (var rwy in _unlockedDepartureRunways.Where(r => !prevDep.Contains(r)))
        {
            string msg = $"Pista {rwy} aperturada para despegues.";
            LogEvent(msg);
            Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, Airport.Icao, msg, isPriority: true);
        }
    }

    private void SeedInitialTraffic()
    {
        if (FlowMode is TrafficFlowMode.Both or TrafficFlowMode.ArrivalsOnly)
        {
            var arrRunways = _unlockedArrivalRunways.Count > 0 ? _unlockedArrivalRunways : ActiveConfiguration.Arrivals;
            int initialArrivals = Mode == SessionMode.Tutorial ? 2 : Math.Min(Airport.Stars.Count, 2 + (Airport.Difficulty >= 3 ? 1 : 0));
            for (int i = 0; i < initialArrivals && i < Airport.Stars.Count; i++)
            {
                SpawnArrival(Airport.Stars[i % Airport.Stars.Count], arrRunways[i % arrRunways.Count], Airport.ElevationFeet + 4000 + i * 2000);
            }
        }

        if (FlowMode == TrafficFlowMode.DeparturesOnly)
        {
            int initialDepartures = Mode == SessionMode.Tutorial ? 2 : 3;
            for (int i = 0; i < initialDepartures; i++)
            {
                SpawnDepartureReady();
            }
        }
        else if (FlowMode == TrafficFlowMode.Both && Mode != SessionMode.Tutorial && _unlockedDepartureRunways.Count > 0)
        {
            SpawnDepartureReady();
        }

        Radio.AddImmediate(0, RadioSpeaker.System, Airport.Icao,
            $"Consola PPI activa · {Airport.Name} ({Airport.Icao}) · Dificultad {DifficultyLabel} · ARR: {string.Join("/", _unlockedArrivalRunways)} · DEP: {string.Join("/", _unlockedDepartureRunways)}");
    }

    private void SpawnScheduledFlight()
    {
        int activeCount = _flights.Count(f => f.IsActive);
        int maxActive = Mode == SessionMode.Tutorial
            ? 3
            : Math.Min(16, 4 + Airport.Difficulty + Wave);
        if (activeCount >= maxActive)
        {
            return;
        }

        if (FlowMode == TrafficFlowMode.DeparturesOnly)
        {
            SpawnDepartureReady();
            return;
        }

        if (FlowMode == TrafficFlowMode.ArrivalsOnly)
        {
            SpawnScheduledArrival();
            return;
        }

        if (Mode != SessionMode.Tutorial && _rng.NextDouble() < 0.35)
        {
            SpawnDepartureReady();
            return;
        }

        SpawnScheduledArrival();
    }

    private void SpawnScheduledArrival()
    {
        var stars = Airport.Stars;
        var star = stars[_rng.Next(stars.Count)];
        var arrPool = _unlockedArrivalRunways.Count > 0 ? _unlockedArrivalRunways : ActiveConfiguration.Arrivals;
        var rwyId = arrPool[_rng.Next(arrPool.Count)];
        double alt = Airport.ElevationFeet + _rng.Next(4, 8) * 1000;
        SpawnArrival(star, rwyId, alt);
    }

    private void SpawnArrival(ProcedureDefinition star, string runwayId, double altitudeFeet)
    {
        var firstFixLeg = star.Legs.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l.FixId));
        var fix = Airport.FindFix(firstFixLeg?.FixId);
        var pos = fix != null
            ? Projection.ToLocalNm(fix.Coordinate)
            : Vector2.FromHeading(_rng.Next(0, 360), Airport.RadarRangeNm * 0.72);

        var category = _rng.NextDouble() switch
        {
            < 0.15 => WakeCategory.Light,
            < 0.72 => WakeCategory.Medium,
            < 0.92 => WakeCategory.Heavy,
            _ => WakeCategory.Super
        };
        var perf = AircraftPerformanceProfile.PickModel(category, _rng);
        double speed = Math.Clamp(230 + _rng.Next(-20, 25), perf.MinCleanSpeedKnots + 15, Math.Min(perf.MaxSpeedKnots, 260));
        double hdg = Projection.BearingMagnetic(pos, Vector2.Zero);

        string callsign = NextCallsign();
        string squawk = NextDiscreteSquawk();
        var flight = new Flight(
            callsign,
            pos,
            hdg,
            Math.Clamp(altitudeFeet, Airport.ElevationFeet + 3500, Math.Min(perf.MaxCeilingFeet, 22000)),
            speed,
            FlightState.EnRutaProcedimiento,
            perf,
            new TransponderState(squawk),
            FlightRole.Arrival,
            fuelMinutes: _rng.Next(28, 52),
            assignedRunwayId: runwayId,
            assignedProcedureId: star.Id);

        flight.AssignProcedure(star, Airport, Projection, startImmediately: true);
        flight.NeedsContact = true;
        _flights.Add(flight);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Pilot, callsign,
            $"Entrando vía {star.Id}, FL{flight.AltitudeFeet / 100:000}, {category.ToString().ToUpperInvariant()}, squawk {squawk}.");
    }

    private void SpawnDepartureReady()
    {
        var depPool = _unlockedDepartureRunways.Count > 0 ? _unlockedDepartureRunways : ActiveConfiguration.Departures;
        string rwyId = depPool[_rng.Next(depPool.Count)];
        var rwy = Airport.FindRunway(rwyId);
        var pos = rwy != null ? Projection.ToLocalNm(rwy.ThresholdCoordinate) : Vector2.Zero;
        double hdg = rwy?.HeadingMag ?? 90;
        var perf = AircraftPerformanceProfile.PickModel(_rng.NextDouble() < 0.7 ? WakeCategory.Medium : WakeCategory.Heavy, _rng);
        string callsign = NextCallsign();
        string squawk = NextDiscreteSquawk();
        var sid = Airport.Sids.Count > 0 ? Airport.Sids[_rng.Next(Airport.Sids.Count)] : null;

        var flight = new Flight(
            callsign,
            pos,
            hdg,
            rwy?.TdzeFeet ?? Airport.ElevationFeet,
            0,
            FlightState.EnTierraListo,
            perf,
            new TransponderState(squawk),
            FlightRole.Departure,
            assignedRunwayId: rwyId,
            assignedProcedureId: sid?.Id);
        _flights.Add(flight);
        Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.Pilot, callsign,
            $"Listo en cabecera RWY {rwyId} para salida {sid?.Id ?? "VECTORES"}.");
    }

    private void TriggerNextIncident()
    {
        int roll = _rng.Next(0, 7);
        var candidates = _flights.Where(f => f.IsActive && f.State != FlightState.EnTierraListo && f.Role is FlightRole.Arrival or FlightRole.Departure && f.Transponder.Kind == SquawkKind.Standard).ToArray();

        switch (roll)
        {
            case 0 when candidates.Length > 0:
                {
                    var target = candidates[_rng.Next(candidates.Length)];
                    var kinds = new[] { EmergencyKind.EngineFailure, EmergencyKind.LowFuel, EmergencyKind.Medical };
                    var kind = kinds[_rng.Next(kinds.Length)];
                    DeclareMayday(target, kind);
                    break;
                }
            case 1 when candidates.Length > 0:
                {
                    var target = candidates[_rng.Next(candidates.Length)];
                    target.TriggerEmergency("7600", "NORDO — Pérdida de radio");
                    LogEvent($"NORDO 7600: {target.Callsign} (autónomo AVEF)");
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "SSR",
                        $"ALERTA 7600 en {target.Callsign}: pérdida de comunicaciones. Despeje su ruta.", isPriority: true);
                    break;
                }
            case 2 when candidates.Length > 0:
                {
                    var target = candidates[_rng.Next(candidates.Length)];
                    target.TriggerEmergency("7500", "ALERTA SILENCIOSA 7500");
                    LogEvent($"HIJK 7500: {target.Callsign} (aislar corredor)");
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "IFF",
                        $"ALERTA SILENCIOSA 7500 en {target.Callsign}: aísle el espacio aéreo.", isPriority: true);
                    break;
                }
            case 3: // Tráfico VFR 1200 / 7000
                {
                    string code = Airport.Country == "España" ? "7000" : "1200";
                    double startAngle = _rng.Next(0, 360);
                    var pos = Vector2.FromHeading(startAngle, Airport.RadarRangeNm * 0.68);
                    var vfr = new Flight($"VFR{_rng.Next(10, 99)}", pos, Vector2.NormalizeDegrees(startAngle + 150),
                        Airport.ElevationFeet + 3500, 120, FlightState.EnSeguimiento,
                        AircraftPerformanceProfile.Light, new TransponderState(code), FlightRole.VfrTraffic);
                    _flights.Add(vfr);
                    LogEvent($"Tráfico VFR {code}: {vfr.Callsign}");
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "SSR", $"Nuevo contacto VFR {code} ({vfr.Callsign}).");
                    break;
                }
            case 4: // Eco militar 7777 o UAS 7400
                {
                    bool isMil = _rng.NextDouble() < 0.5;
                    double angle = _rng.Next(0, 360);
                    var pos = Vector2.FromHeading(angle, Airport.RadarRangeNm * 0.72);
                    var special = new Flight(
                        isMil ? $"VPR{_rng.Next(1, 9)}" : $"UAS{_rng.Next(10, 99)}",
                        pos,
                        Vector2.NormalizeDegrees(angle + 175),
                        isMil ? Airport.ElevationFeet + 11000 : Airport.ElevationFeet + 1200,
                        isMil ? 340 : 55,
                        FlightState.EnSeguimiento,
                        isMil ? AircraftPerformanceProfile.Military : AircraftPerformanceProfile.Uas,
                        new TransponderState(isMil ? "7777" : "7400"),
                        isMil ? FlightRole.MilitaryTransit : FlightRole.UasIntruder);
                    _flights.Add(special);
                    LogEvent(isMil ? $"Interceptación militar 7777: {special.Callsign}" : $"UAS perdido 7400: {special.Callsign}");
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "IFF",
                        isMil ? $"TRÁNSITO MILITAR 7777: {special.Callsign}." : $"DRON SIN ENLACE 7400: {special.Callsign}.", isPriority: true);
                    break;
                }
            case 5: // Eco primario solo PSR (sin transpondedor)
                {
                    double angle = _rng.Next(0, 360);
                    var pos = Vector2.FromHeading(angle, Airport.RadarRangeNm * 0.6);
                    var psr = new Flight($"UNK{_rng.Next(10, 99)}", pos, Vector2.NormalizeDegrees(angle + 165),
                        Airport.ElevationFeet + 5000, 180, FlightState.EnSeguimiento,
                        AircraftPerformanceProfile.Light, new TransponderState(psrOnly: true), FlightRole.UnknownPsr);
                    _flights.Add(psr);
                    LogEvent($"Eco primario sin transpondedor: {psr.Callsign}");
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "PSR",
                        "Contacto primario no cooperativo sin Modo C. Vigile barrido.", isPriority: true);
                    break;
                }
            case 6 when _weatherCells.Count < 2: // Célula de tormenta
                {
                    double angle = _rng.Next(0, 360);
                    var center = Vector2.FromHeading(angle, Airport.RadarRangeNm * 0.45);
                    var drift = Vector2.FromHeading(Vector2.NormalizeDegrees(CurrentWind.DirectionDeg + 180), 0.008);
                    _weatherCells.Add(new WeatherCell($"WX{_weatherCells.Count + 1}", center, 4.5, WeatherIntensity.Severa, drift));
                    LogEvent("Célula convectiva severa detectada en barrido.");
                    Radio.AddImmediate(ElapsedSeconds, RadioSpeaker.System, "WX",
                        "Célula meteorológica severa detectada en radar primario.", isPriority: true);
                    break;
                }
        }
    }

    private void ScheduleNextSpawn()
    {
        double baseInterval = Mode == SessionMode.Tutorial
            ? 45.0
            : Math.Max(14.0, 44.0 - Airport.Difficulty * 3.5 - Wave * 2.0);
        _nextSpawnAtSeconds = ElapsedSeconds + baseInterval * TrafficSpawnMultiplier;
    }

    private string NextCallsign()
    {
        string airline = Airlines[_rng.Next(Airlines.Length)];
        _callsignCounter += _rng.Next(1, 5);
        return $"{airline}{_callsignCounter}";
    }

    private string NextDiscreteSquawk()
    {
        string code;
        do
        {
            code = $"{_rng.Next(1, 6)}{_rng.Next(0, 8)}{_rng.Next(0, 8)}{_rng.Next(0, 8)}";
        }
        while (code is "1200" or "2000" or "7000" or "7400" or "7500" or "7600" or "7700" or "7777");
        return code;
    }

    private static string BuildMisreadReply(FlightCommand command) => command switch
    {
        HeadingCommand h => $"¿Rumbo {Vector2.NormalizeDegrees(h.HeadingDegrees + 10):000}°?",
        AltitudeCommand a => $"¿Altitud {Math.Max(1000, a.AltitudeFeet - 1000):0} ft?",
        _ => "Recibido (verificar)."
    };

    private static bool DidSweepCross(double prev, double next, double target)
    {
        if (prev <= next)
        {
            return target >= prev && target <= next;
        }
        return target >= prev || target <= next;
    }

    private void LogEvent(string text)
    {
        int mins = (int)(ElapsedSeconds / 60.0);
        int secs = (int)(ElapsedSeconds % 60.0);
        _keyEvents.Add($"{mins:00}:{secs:00} — {text}");
    }
}
