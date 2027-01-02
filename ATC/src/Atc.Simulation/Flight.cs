namespace Atc.Simulation;

public sealed record ActiveApproach(
    string RunwayId,
    Vector2 ThresholdNm,
    double FinalHeadingMag,
    double TdzeFeet,
    double GlideslopeDeg = 3.0);

public sealed record HoldingPattern(
    string FixId,
    Vector2 FixPositionNm,
    double InboundHeadingMag,
    bool RightTurns = true,
    double LegMinutes = 1.0);

public sealed record HistoryDot(Vector2 PositionNm, double TimeSeconds);

public sealed class Flight
{
    private readonly List<HistoryDot> _historyTrail = new();
    private readonly List<HistoryDot> _pathHistory = new();
    private double _historySampleTimer;
    private double _pathSampleTimer;
    private double _holdLegTimer;
    private int _holdPhase; // 0: inbound to fix, 1: turn outbound, 2: outbound leg, 3: turn inbound

    public Flight(
        string callsign,
        Vector2 position,
        double headingDegrees,
        double altitudeFeet,
        double speedKnots,
        FlightState state = FlightState.EnSeguimiento,
        AircraftPerformanceProfile? performance = null,
        TransponderState? transponder = null,
        FlightRole role = FlightRole.Arrival,
        double fuelMinutes = 45.0,
        double reactionDelaySeconds = 1.4,
        string? assignedRunwayId = null,
        string? assignedProcedureId = null,
        EmergencyKind emergencyKind = EmergencyKind.None,
        double emergencyTimerSec = 0.0)
    {
        Callsign = callsign;
        Position = position;
        HeadingDegrees = Vector2.NormalizeDegrees(headingDegrees);
        TargetHeadingDegrees = HeadingDegrees;
        AltitudeFeet = altitudeFeet;
        TargetAltitudeFeet = altitudeFeet;
        SpeedKnots = speedKnots;
        TargetSpeedKnots = speedKnots;
        State = state;
        Performance = performance ?? AircraftPerformanceProfile.Medium;
        Transponder = transponder ?? new TransponderState("2000");
        Role = role;
        FuelMinutesRemaining = fuelMinutes;
        ReactionDelaySeconds = reactionDelaySeconds;
        AssignedRunwayId = assignedRunwayId;
        AssignedProcedureId = assignedProcedureId;
        EmergencyKind = emergencyKind;
        EmergencyTimerSec = emergencyTimerSec;
        NavMode = state == FlightState.EnTierraListo ? NavigationMode.GroundHold : NavigationMode.Vectors;
        _pathHistory.Add(new HistoryDot(position, 0));
    }

    public string Callsign { get; }
    public AircraftPerformanceProfile Performance { get; }
    public TransponderState Transponder { get; }
    public FlightRole Role { get; set; }
    public Vector2 Position { get; private set; }
    public double HeadingDegrees { get; private set; }
    public double TargetHeadingDegrees { get; private set; }
    public double AltitudeFeet { get; private set; }
    public double TargetAltitudeFeet { get; private set; }
    public double SpeedKnots { get; private set; }
    public double TargetSpeedKnots { get; private set; }
    public double VerticalSpeedFpm { get; private set; }
    public FlightState State { get; private set; }
    public NavigationMode NavMode { get; private set; }
    public FlightCommand? PendingCommand { get; private set; }
    public double PendingCommandDelayRemaining { get; private set; }
    public double ReactionDelaySeconds { get; }
    public string? AssignedRunwayId { get; set; }
    public string? AssignedProcedureId { get; set; }
    public string? DirectFixId { get; private set; }
    public Vector2? DirectFixPositionNm { get; private set; }
    public ProcedureDefinition? ActiveProcedure { get; private set; }
    public int ActiveLegIndex { get; private set; }
    public ActiveApproach? ArmedApproach { get; private set; }
    public HoldingPattern? ActiveHold { get; private set; }
    public double FuelMinutesRemaining { get; private set; }
    public bool MinimumFuelDeclared { get; private set; }
    public bool HighSpeedAuthorized { get; set; }
    public bool NeedsContact { get; set; }
    public bool NeedsHandoff { get; set; }
    public bool HandoffCompleted { get; set; }
    public EmergencyKind EmergencyKind { get; private set; }
    public double EmergencyTimerSec { get; private set; }
    public bool IsMayday => EmergencyKind != EmergencyKind.None || Transponder.Kind == SquawkKind.Emergency7700;
    public bool InEmergency => EmergencyKind != EmergencyKind.None || Transponder.Kind is SquawkKind.Emergency7700 or SquawkKind.Hijack7500 || State == FlightState.Emergencia;
    public bool IsActive => State is not (FlightState.Aterrizado or FlightState.FueraDelSector);
    public IReadOnlyList<HistoryDot> HistoryTrail => _historyTrail;
    public IReadOnlyList<HistoryDot> PathHistory => _pathHistory;
    public string? LastRadioNote { get; private set; }
    public double CurrentTrueAirspeedKnots => AircraftPerformanceProfile.IndicatedToTrueAirspeed(SpeedKnots, AltitudeFeet);
    public double SweepFlash { get; set; }

    /// <summary>
    /// Clona únicamente el estado cinemático para predicción de conflictos sin mutar la simulación.
    /// </summary>
    public Flight CreatePredictionSnapshot()
    {
        var copy = new Flight(
            Callsign,
            Position,
            HeadingDegrees,
            AltitudeFeet,
            SpeedKnots,
            State,
            Performance,
            new TransponderState(Transponder.PsrOnly ? "2000" : Transponder.Code, Transponder.ModeCEnabled, Transponder.PsrOnly),
            Role,
            FuelMinutesRemaining,
            ReactionDelaySeconds,
            AssignedRunwayId,
            AssignedProcedureId,
            EmergencyKind,
            EmergencyTimerSec)
        {
            TargetHeadingDegrees = TargetHeadingDegrees,
            TargetAltitudeFeet = TargetAltitudeFeet,
            TargetSpeedKnots = TargetSpeedKnots,
            NavMode = NavMode,
            DirectFixId = DirectFixId,
            DirectFixPositionNm = DirectFixPositionNm,
            ArmedApproach = ArmedApproach,
            ActiveHold = ActiveHold,
            ActiveProcedure = ActiveProcedure,
            ActiveLegIndex = ActiveLegIndex,
            HighSpeedAuthorized = HighSpeedAuthorized,
            NeedsContact = NeedsContact,
            NeedsHandoff = NeedsHandoff,
            HandoffCompleted = HandoffCompleted,
            PendingCommand = PendingCommand,
            PendingCommandDelayRemaining = PendingCommandDelayRemaining
        };
        return copy;
    }

    public void AssignProcedure(ProcedureDefinition procedure, AirportDefinition airport, GeoProjection projection, bool startImmediately = true)
    {
        ActiveProcedure = procedure;
        AssignedProcedureId = procedure.Id;
        ActiveLegIndex = 0;
        if (startImmediately)
        {
            NavMode = NavigationMode.LnavProcedure;
            if (State is FlightState.Entrante or FlightState.EnSeguimiento or FlightState.Vectorizado)
            {
                State = FlightState.EnRutaProcedimiento;
            }
            UpdateTargetsFromCurrentLeg(airport, projection);
        }
    }

    public CommandResult TrySetCommand(FlightCommand command)
    {
        if (State is FlightState.Aterrizado or FlightState.FueraDelSector)
        {
            return new CommandResult(false, "La aeronave ya no admite instrucciones.");
        }

        if (command is CancelPendingCommand)
        {
            PendingCommand = null;
            PendingCommandDelayRemaining = 0;
            return new CommandResult(true, "Instrucción pendiente cancelada.", command);
        }

        if (Transponder.PsrOnly || Role == FlightRole.UnknownPsr)
        {
            return new CommandResult(false, "Eco primario sin transpondedor ni contacto radio.");
        }

        if (Transponder.Kind == SquawkKind.Nordo7600 && command is not IdentCommand)
        {
            return new CommandResult(false, "NORDO 7600: sin respuesta de radio (sigue ruta AVEF).");
        }

        if (Role == FlightRole.VfrTraffic && command is ClearApproachCommand or HoldAtFixCommand)
        {
            return new CommandResult(false, "Tráfico VFR: solo admite avisos y vectores de separación.");
        }

        if (Role == FlightRole.UasIntruder && command is not IdentCommand)
        {
            return new CommandResult(false, "UAS 7400: enlace perdido, no responde instrucciones.");
        }

        return command switch
        {
            HeadingCommand heading when double.IsFinite(heading.HeadingDegrees) =>
                Accept(new HeadingCommand(Vector2.NormalizeDegrees(heading.HeadingDegrees)),
                    $"Vire rumbo {Vector2.NormalizeDegrees(heading.HeadingDegrees):000}°."),
            HeadingCommand =>
                new CommandResult(false, "El rumbo debe ser un número válido (0–359°)."),

            AltitudeCommand altitude when altitude.AltitudeFeet < 1000 =>
                new CommandResult(false, "La altitud mínima asignable es 1,000 ft."),
            AltitudeCommand altitude when altitude.AltitudeFeet > Performance.MaxCeilingFeet =>
                new CommandResult(false, $"Negativo: techo operativo de {Performance.TypeCode} es {Performance.MaxCeilingFeet:0} ft."),
            AltitudeCommand altitude =>
                Accept(altitude, $"{(altitude.AltitudeFeet > AltitudeFeet ? "Ascienda" : "Descienda")} a {altitude.AltitudeFeet:0} ft."),

            SpeedCommand speed when speed.SpeedKnots < Performance.MinCleanSpeedKnots =>
                new CommandResult(false, $"Negativo: velocidad mínima limpia de {Performance.TypeCode} es {Performance.MinCleanSpeedKnots:0} kt."),
            SpeedCommand speed when speed.SpeedKnots > Performance.MaxSpeedKnots =>
                new CommandResult(false, $"Negativo: velocidad máxima de {Performance.TypeCode} es {Performance.MaxSpeedKnots:0} kt."),
            SpeedCommand speed when !HighSpeedAuthorized && Role != FlightRole.MilitaryTransit && AltitudeFeet <= 10000 && speed.SpeedKnots > 250 =>
                new CommandResult(false, "Restricción 250 KIAS bajo 10,000 ft MSL."),
            SpeedCommand speed =>
                Accept(speed, $"Ajuste velocidad a {speed.SpeedKnots:0} kt."),

            DirectToFixCommand direct =>
                Accept(direct, $"Proceda directo a {direct.FixId}."),

            ClearApproachCommand app =>
                Accept(app, $"Autorizado aproximación ILS/LOC RWY {app.RunwayId}."),

            HoldAtFixCommand hold =>
                Accept(hold, $"Mantenga espera sobre {hold.FixId} ({(hold.RightTurns ? "DER" : "IZQ")})."),

            GoAroundCommand ga =>
                Accept(ga, $"Motor y al aire, rumbo {ga.MissedHeadingMag:000}° a {ga.MissedAltitudeFeet:0} ft."),

            TakeoffCommand takeoff when State != FlightState.EnTierraListo =>
                new CommandResult(false, "La aeronave no está lista para despegue en pista."),
            TakeoffCommand takeoff =>
                Accept(takeoff, $"Autorizado despegar RWY {takeoff.RunwayId}, ascenso {takeoff.InitialAltitudeFeet:0} ft."),

            SquawkCommand squawk when !TransponderState.IsValidOctalCode(squawk.Code) =>
                new CommandResult(false, "Código squawk inválido (4 dígitos octales 0–7)."),
            SquawkCommand squawk =>
                Accept(squawk, $"Responda código {squawk.Code}."),

            IdentCommand =>
                Accept(command, "Active IDENT."),

            _ => new CommandResult(false, "Tipo de instrucción no reconocido.")
        };
    }

    public void ApplyPendingCommand()
    {
        if (PendingCommand == null)
        {
            return;
        }

        switch (PendingCommand)
        {
            case HeadingCommand heading:
                TargetHeadingDegrees = Vector2.NormalizeDegrees(heading.HeadingDegrees);
                NavMode = NavigationMode.Vectors;
                DirectFixId = null;
                DirectFixPositionNm = null;
                ActiveHold = null;
                if (State is not FlightState.Emergencia)
                {
                    State = FlightState.Vectorizado;
                }
                LastRadioNote = $"Rumbo {TargetHeadingDegrees:000}°";
                break;

            case AltitudeCommand altitude:
                TargetAltitudeFeet = altitude.AltitudeFeet;
                LastRadioNote = $"Altitud {TargetAltitudeFeet:0} ft";
                break;

            case SpeedCommand speed:
                TargetSpeedKnots = speed.SpeedKnots;
                LastRadioNote = $"Velocidad {TargetSpeedKnots:0} kt";
                break;

            case DirectToFixCommand direct:
                DirectFixId = direct.FixId;
                DirectFixPositionNm = direct.FixPositionNm;
                ActiveHold = null;
                NavMode = NavigationMode.DirectToFix;
                if (State is not FlightState.Emergencia)
                {
                    State = FlightState.EnRutaProcedimiento;
                }
                LastRadioNote = $"Directo {direct.FixId}";
                break;

            case ClearApproachCommand app:
                ArmedApproach = new ActiveApproach(app.RunwayId, app.ThresholdNm, app.FinalHeadingMag, app.TdzeFeet);
                AssignedRunwayId = app.RunwayId;
                ActiveHold = null;
                LastRadioNote = $"Armado APP RWY {app.RunwayId}";
                break;

            case HoldAtFixCommand hold:
                ActiveHold = new HoldingPattern(hold.FixId, hold.FixPositionNm, hold.InboundHeadingMag, hold.RightTurns);
                _holdPhase = 0;
                _holdLegTimer = 0;
                NavMode = NavigationMode.Holding;
                if (State is not FlightState.Emergencia)
                {
                    State = FlightState.EnEspera;
                }
                LastRadioNote = $"Espera en {hold.FixId}";
                break;

            case GoAroundCommand ga:
                TriggerGoAround(ga.MissedHeadingMag, ga.MissedAltitudeFeet, "Orden de motor y al aire");
                break;

            case TakeoffCommand takeoff:
                HeadingDegrees = Vector2.NormalizeDegrees(takeoff.RunwayHeadingMag);
                TargetHeadingDegrees = HeadingDegrees;
                TargetAltitudeFeet = takeoff.InitialAltitudeFeet;
                TargetSpeedKnots = Math.Min(250, Performance.MaxSpeedKnots);
                SpeedKnots = Math.Max(Performance.MinCleanSpeedKnots, 145);
                AssignedRunwayId = takeoff.RunwayId;
                State = FlightState.Saliente;
                if (takeoff.Sid != null)
                {
                    ActiveProcedure = takeoff.Sid;
                    AssignedProcedureId = takeoff.Sid.Id;
                    ActiveLegIndex = 0;
                    NavMode = NavigationMode.LnavProcedure;
                }
                else
                {
                    NavMode = NavigationMode.Vectors;
                }
                LastRadioNote = $"En ascenso RWY {takeoff.RunwayId}";
                break;

            case SquawkCommand squawk:
                Transponder.TrySetCode(squawk.Code);
                if (Transponder.Kind == SquawkKind.Emergency7700)
                {
                    State = FlightState.Emergencia;
                }
                else if (Transponder.Kind == SquawkKind.Nordo7600)
                {
                    NavMode = NavigationMode.NordoAvef;
                }
                LastRadioNote = $"Squawk {squawk.Code}";
                break;

            case IdentCommand:
                Transponder.TriggerIdent();
                LastRadioNote = "IDENT activado";
                break;
        }

        PendingCommand = null;
        PendingCommandDelayRemaining = 0;
    }

    public void TriggerEmergency(string squawkCode, string note)
    {
        Transponder.TrySetCode(squawkCode);
        if (squawkCode == "7700" || squawkCode == "7500")
        {
            State = FlightState.Emergencia;
        }
        else if (squawkCode == "7600")
        {
            NavMode = NavigationMode.NordoAvef;
            PendingCommand = null;
            PendingCommandDelayRemaining = 0;
        }

        LastRadioNote = note;
    }

    public void DeclareMayday(EmergencyKind kind, string? note = null)
    {
        if (kind == EmergencyKind.None)
        {
            return;
        }

        EmergencyKind = kind;
        EmergencyTimerSec = 0.0;
        Transponder.TrySetCode("7700");
        State = FlightState.Emergencia;
        LastRadioNote = note ?? kind switch
        {
            EmergencyKind.EngineFailure => "MAYDAY — Falla de motor",
            EmergencyKind.LowFuel => "MAYDAY — Combustible crítico",
            EmergencyKind.Medical => "MAYDAY — Emergencia médica",
            _ => "MAYDAY"
        };
    }

    public void TriggerGoAround(double missedHeadingMag, double missedAltitudeFeet, string reason)
    {
        ArmedApproach = null;
        ActiveHold = null;
        NavMode = NavigationMode.MissedApproach;
        TargetHeadingDegrees = Vector2.NormalizeDegrees(missedHeadingMag);
        TargetAltitudeFeet = Math.Max(AltitudeFeet + 1500, missedAltitudeFeet);
        TargetSpeedKnots = Math.Min(210, Math.Max(Performance.ApproachSpeedKnots + 30, Performance.MinCleanSpeedKnots));
        State = FlightState.AproximacionFrustrada;
        LastRadioNote = $"Go-Around: {reason}";
    }

    public void MarkLanded()
    {
        State = FlightState.Aterrizado;
        VerticalSpeedFpm = 0;
        PendingCommand = null;
        PendingCommandDelayRemaining = 0;
    }

    public void SetOutsideSector()
    {
        State = FlightState.FueraDelSector;
        PendingCommand = null;
        PendingCommandDelayRemaining = 0;
    }

    public void Advance(double stepSeconds)
    {
        Advance(stepSeconds, null, null, null, 0, true);
    }

    public void Advance(
        double stepSeconds,
        AirportDefinition? airport,
        GeoProjection? projection,
        WindCondition? wind,
        double currentSimTimeSeconds,
        bool recordHistory = true)
    {
        if (State is FlightState.Aterrizado or FlightState.FueraDelSector or FlightState.EnTierraListo)
        {
            return;
        }

        Transponder.Tick(stepSeconds);
        SweepFlash = Math.Max(0, SweepFlash - stepSeconds * 0.45);
        if (EmergencyKind != EmergencyKind.None)
        {
            EmergencyTimerSec += stepSeconds;
        }

        // Procesar latencia realista de piloto / readback
        if (PendingCommand != null)
        {
            PendingCommandDelayRemaining -= stepSeconds;
            if (PendingCommandDelayRemaining <= 0)
            {
                ApplyPendingCommand();
            }
        }

        // Consumo de combustible para llegadas
        if (Role == FlightRole.Arrival)
        {
            FuelMinutesRemaining = Math.Max(0, FuelMinutesRemaining - stepSeconds * Performance.FuelBurnMinutesPerSecond);
            if (!MinimumFuelDeclared && FuelMinutesRemaining <= 12.0 && FuelMinutesRemaining > 4.0)
            {
                MinimumFuelDeclared = true;
                LastRadioNote = "COMBUSTIBLE MÍNIMO";
            }
            else if (FuelMinutesRemaining <= 4.0 && Transponder.Kind != SquawkKind.Emergency7700)
            {
                DeclareMayday(EmergencyKind.LowFuel, "MAYDAY FUEL");
            }
        }

        // Actualizar navegación activa (LNAV / DCT / HOLD / ILS / NORDO)
        double magVar = projection?.MagneticVariation ?? 0.0;
        UpdateNavigation(stepSeconds, airport, projection);

        // Evaluar captura automática ILS/LOC si está armada
        if (ArmedApproach != null && NavMode != NavigationMode.ApproachIls && CanCaptureApproach(ArmedApproach, magVar))
        {
            NavMode = NavigationMode.ApproachIls;
            State = FlightState.EnAproximacion;
            TargetSpeedKnots = Math.Min(TargetSpeedKnots, Performance.ApproachSpeedKnots + 20);
            LastRadioNote = $"Capturado ILS RWY {ArmedApproach.RunwayId}";
            AdvanceApproachIls(ArmedApproach, magVar);
        }

        // Cinemática de rumbo con tasa de viraje real
        double headingDelta = Vector2.ShortestAngleDelta(HeadingDegrees, TargetHeadingDegrees);
        double maxTurn = Performance.TurnRateDegPerSec * stepSeconds;
        if (Math.Abs(headingDelta) <= maxTurn)
        {
            HeadingDegrees = TargetHeadingDegrees;
        }
        else
        {
            HeadingDegrees = Vector2.NormalizeDegrees(HeadingDegrees + Math.Sign(headingDelta) * maxTurn);
        }

        // Cinemática vertical (con degradación en altitud hot & high)
        double altDelta = TargetAltitudeFeet - AltitudeFeet;
        double effectiveClimbFpm = Performance.EffectiveClimbRateFpm(AltitudeFeet);
        double maxAltStep = (altDelta >= 0 ? effectiveClimbFpm : Performance.DescentRateFpm) / 60.0 * stepSeconds;
        if (Math.Abs(altDelta) <= maxAltStep)
        {
            VerticalSpeedFpm = stepSeconds > 0 ? altDelta / stepSeconds * 60.0 : 0;
            AltitudeFeet = TargetAltitudeFeet;
        }
        else
        {
            double signedStep = Math.Sign(altDelta) * maxAltStep;
            AltitudeFeet += signedStep;
            VerticalSpeedFpm = stepSeconds > 0 ? signedStep / stepSeconds * 60.0 : 0;
        }

        // Regla automática 250 KIAS bajo 10,000 ft MSL
        double effectiveTargetSpeed = TargetSpeedKnots;
        if (!HighSpeedAuthorized && Role != FlightRole.MilitaryTransit && AltitudeFeet < 10000)
        {
            effectiveTargetSpeed = Math.Min(effectiveTargetSpeed, 250.0);
        }

        // Acoplamiento energía: descender rápido dificulta frenar a la vez
        double accelRate = Performance.AccelerationKtPerSec;
        if (VerticalSpeedFpm < -1200 && effectiveTargetSpeed < SpeedKnots)
        {
            accelRate *= 0.45;
        }

        double speedDelta = effectiveTargetSpeed - SpeedKnots;
        double maxSpeedStep = accelRate * stepSeconds;
        if (Math.Abs(speedDelta) <= maxSpeedStep)
        {
            SpeedKnots = effectiveTargetSpeed;
        }
        else
        {
            SpeedKnots += Math.Sign(speedDelta) * maxSpeedStep;
        }

        // Desplazamiento REAL en NM/s (bug histórico 0.5399568 eliminado)
        double tasKnots = AircraftPerformanceProfile.IndicatedToTrueAirspeed(SpeedKnots, AltitudeFeet);
        double trueHeading = Vector2.NormalizeDegrees(HeadingDegrees + magVar);
        Vector2 airVelocity = Vector2.FromHeading(trueHeading, tasKnots / 3600.0);

        // Deriva de viento completa en Vectors/Holding/Missed/NORDO; compensada en LNAV/DCT/ILS
        Vector2 windVelocity = wind?.VelocityNmPerSecond() ?? Vector2.Zero;
        double windFactor = NavMode is NavigationMode.LnavProcedure or NavigationMode.DirectToFix or NavigationMode.ApproachIls
            ? 0.0
            : 1.0;
        Position += (airVelocity + windVelocity * windFactor) * stepSeconds;

        // Guardar estela breve (history dots) y traza completa recorrida (PathHistory)
        if (recordHistory)
        {
            _historySampleTimer += stepSeconds;
            if (_historySampleTimer >= 4.0)
            {
                _historySampleTimer = 0;
                _historyTrail.Add(new HistoryDot(Position, currentSimTimeSeconds));
                if (_historyTrail.Count > 6)
                {
                    _historyTrail.RemoveAt(0);
                }
            }

            _pathSampleTimer += stepSeconds;
            if (_pathSampleTimer >= 2.0)
            {
                _pathSampleTimer = 0;
                if (_pathHistory.Count == 0 || _pathHistory[^1].PositionNm.DistanceTo(Position) >= 0.08)
                {
                    _pathHistory.Add(new HistoryDot(Position, currentSimTimeSeconds));
                    if (_pathHistory.Count > 600)
                    {
                        _pathHistory.RemoveAt(0);
                    }
                }
            }
        }
    }

    public bool CanCaptureApproach(ActiveApproach approach, double magneticVariation = 0.0)
    {
        double distNm = Position.DistanceTo(approach.ThresholdNm);
        if (distNm is < 1.0 or > 18.0)
        {
            return false;
        }

        // Verificar alineación con el eje del localizador (cross-track)
        double trueFinal = Vector2.NormalizeDegrees(approach.FinalHeadingMag + magneticVariation);
        Vector2 fromThreshold = Position - approach.ThresholdNm;
        Vector2 inboundUnit = Vector2.FromHeading(trueFinal);
        double along = -Vector2.Dot(fromThreshold, inboundUnit); // positivo si está antes del umbral
        if (along < 0.8 || along > 16.5)
        {
            return false;
        }

        Vector2 rightUnit = new(-inboundUnit.Y, inboundUnit.X);
        double crossTrack = Math.Abs(Vector2.Dot(fromThreshold, rightUnit));
        double angleDelta = Math.Abs(Vector2.ShortestAngleDelta(HeadingDegrees, approach.FinalHeadingMag));

        double maxAlt = approach.TdzeFeet + Math.Max(3200, along * 380 + 1400);
        return crossTrack <= 2.4
            && angleDelta <= 38.0
            && AltitudeFeet <= maxAlt
            && AltitudeFeet >= approach.TdzeFeet + 150
            && SpeedKnots <= 230;
    }

    private void UpdateNavigation(double stepSeconds, AirportDefinition? airport, GeoProjection? projection)
    {
        double magVar = projection?.MagneticVariation ?? 0.0;

        switch (NavMode)
        {
            case NavigationMode.DirectToFix when DirectFixPositionNm.HasValue:
                {
                    var fixPos = DirectFixPositionNm.Value;
                    double dist = Position.DistanceTo(fixPos);
                    if (dist <= 0.8)
                    {
                        NavMode = NavigationMode.Vectors;
                        DirectFixId = null;
                        DirectFixPositionNm = null;
                    }
                    else
                    {
                        double trueBearing = (fixPos - Position).ToHeadingDegrees();
                        TargetHeadingDegrees = Vector2.NormalizeDegrees(trueBearing - magVar);
                    }
                    break;
                }

            case NavigationMode.LnavProcedure when ActiveProcedure != null && airport != null && projection != null:
                AdvanceProcedureLeg(airport, projection);
                break;

            case NavigationMode.Holding when ActiveHold != null:
                AdvanceHoldingPattern(stepSeconds, magVar);
                break;

            case NavigationMode.ApproachIls when ArmedApproach != null:
                AdvanceApproachIls(ArmedApproach, magVar);
                break;

            case NavigationMode.NordoAvef when ActiveProcedure != null && airport != null && projection != null:
                AdvanceProcedureLeg(airport, projection);
                break;
        }
    }

    private void AdvanceProcedureLeg(AirportDefinition airport, GeoProjection projection)
    {
        if (ActiveProcedure == null || ActiveLegIndex >= ActiveProcedure.Legs.Count)
        {
            NavMode = NavigationMode.Vectors;
            return;
        }

        var leg = ActiveProcedure.Legs[ActiveLegIndex];
        UpdateTargetsFromCurrentLeg(airport, projection);

        switch (leg.LegType.ToUpperInvariant())
        {
            case "IF":
                ActiveLegIndex++;
                UpdateTargetsFromCurrentLeg(airport, projection);
                break;

            case "TF":
            case "CF":
                {
                    var fix = airport.FindFix(leg.FixId);
                    if (fix == null)
                    {
                        ActiveLegIndex++;
                        break;
                    }

                    var fixNm = projection.ToLocalNm(fix.Coordinate);
                    if (Position.DistanceTo(fixNm) <= 1.1)
                    {
                        ActiveLegIndex++;
                        UpdateTargetsFromCurrentLeg(airport, projection);
                    }
                    break;
                }

            case "VA":
                if (leg.AltitudeFeet.HasValue && AltitudeFeet >= leg.AltitudeFeet.Value - 100)
                {
                    ActiveLegIndex++;
                    UpdateTargetsFromCurrentLeg(airport, projection);
                }
                break;

            case "VM":
                // Espera vectores del controlador; mantiene rumbo asignado del tramo
                break;

            case "HM":
                if (!string.IsNullOrWhiteSpace(leg.FixId))
                {
                    var fix = airport.FindFix(leg.FixId);
                    if (fix != null)
                    {
                        ActiveHold = new HoldingPattern(
                            leg.FixId,
                            projection.ToLocalNm(fix.Coordinate),
                            leg.HeadingMag ?? HeadingDegrees,
                            !string.Equals(leg.TurnDirection, "L", StringComparison.OrdinalIgnoreCase),
                            leg.LegMinutes ?? 1.0);
                        NavMode = NavigationMode.Holding;
                    }
                }
                break;
        }
    }

    private void UpdateTargetsFromCurrentLeg(AirportDefinition airport, GeoProjection projection)
    {
        if (ActiveProcedure == null || ActiveLegIndex >= ActiveProcedure.Legs.Count)
        {
            return;
        }

        var leg = ActiveProcedure.Legs[ActiveLegIndex];
        switch (leg.LegType.ToUpperInvariant())
        {
            case "TF":
            case "CF":
                {
                    var fix = airport.FindFix(leg.FixId);
                    if (fix != null)
                    {
                        var fixNm = projection.ToLocalNm(fix.Coordinate);
                        TargetHeadingDegrees = projection.BearingMagnetic(Position, fixNm);
                    }
                    break;
                }

            case "VA":
            case "VM":
                if (leg.HeadingMag.HasValue)
                {
                    TargetHeadingDegrees = Vector2.NormalizeDegrees(leg.HeadingMag.Value);
                }
                break;
        }

        if (leg.AltitudeFeet.HasValue)
        {
            double targetAlt = leg.AltitudeFeet.Value;
            if (string.Equals(leg.AltitudeConstraint, "Between", StringComparison.OrdinalIgnoreCase) && leg.AltitudeMaxFeet.HasValue)
            {
                targetAlt = (leg.AltitudeFeet.Value + leg.AltitudeMaxFeet.Value) * 0.5;
            }
            if (Role == FlightRole.Arrival && targetAlt < AltitudeFeet)
            {
                TargetAltitudeFeet = targetAlt;
            }
            else if (Role == FlightRole.Departure && targetAlt > AltitudeFeet)
            {
                TargetAltitudeFeet = targetAlt;
            }
        }

        if (leg.MaxSpeedKnots.HasValue)
        {
            double clamped = Math.Clamp(leg.MaxSpeedKnots.Value, Performance.MinCleanSpeedKnots, Performance.MaxSpeedKnots);
            TargetSpeedKnots = Math.Min(TargetSpeedKnots, clamped);
        }
    }

    private void AdvanceHoldingPattern(double stepSeconds, double magVar)
    {
        if (ActiveHold == null)
        {
            return;
        }

        double outboundHeading = Vector2.NormalizeDegrees(ActiveHold.InboundHeadingMag + 180.0);
        switch (_holdPhase)
        {
            case 0: // volar hacia el fix
                {
                    double dist = Position.DistanceTo(ActiveHold.FixPositionNm);
                    if (dist <= 0.7)
                    {
                        _holdPhase = 1;
                        _holdLegTimer = 0;
                        TargetHeadingDegrees = outboundHeading;
                    }
                    else
                    {
                        double trueBearing = (ActiveHold.FixPositionNm - Position).ToHeadingDegrees();
                        TargetHeadingDegrees = Vector2.NormalizeDegrees(trueBearing - magVar);
                    }
                    break;
                }
            case 1: // virar al tramo de alejamiento
                TargetHeadingDegrees = outboundHeading;
                if (Math.Abs(Vector2.ShortestAngleDelta(HeadingDegrees, outboundHeading)) < 5.0)
                {
                    _holdPhase = 2;
                    _holdLegTimer = 0;
                }
                break;
            case 2: // tramo de alejamiento (1 min)
                _holdLegTimer += stepSeconds;
                if (_holdLegTimer >= ActiveHold.LegMinutes * 60.0)
                {
                    _holdPhase = 3;
                    TargetHeadingDegrees = ActiveHold.InboundHeadingMag;
                }
                break;
            case 3: // virar de regreso hacia el fix
                TargetHeadingDegrees = ActiveHold.InboundHeadingMag;
                if (Math.Abs(Vector2.ShortestAngleDelta(HeadingDegrees, ActiveHold.InboundHeadingMag)) < 5.0)
                {
                    _holdPhase = 0;
                }
                break;
        }
    }

    private void AdvanceApproachIls(ActiveApproach approach, double magVar)
    {
        double trueFinal = Vector2.NormalizeDegrees(approach.FinalHeadingMag + magVar);
        Vector2 inboundUnit = Vector2.FromHeading(trueFinal);
        Vector2 fromThreshold = Position - approach.ThresholdNm;
        double along = Math.Max(0, -Vector2.Dot(fromThreshold, inboundUnit));

        // Punto objetivo sobre el eje del localizador ligeramente delante del avión
        double aimDistance = Math.Max(0, along - 2.0);
        Vector2 aimPoint = approach.ThresholdNm - inboundUnit * aimDistance;
        double trueBearing = (aimPoint - Position).ToHeadingDegrees();
        TargetHeadingDegrees = along > 1.2
            ? Vector2.NormalizeDegrees(trueBearing - magVar)
            : approach.FinalHeadingMag;

        // Senda de planeo (3.0° ≈ 318.4 ft/NM)
        double feetPerNm = Math.Tan(approach.GlideslopeDeg * Math.PI / 180.0) * 6076.1154855643;
        TargetAltitudeFeet = Math.Max(approach.TdzeFeet, approach.TdzeFeet + along * feetPerNm);
        TargetSpeedKnots = along < 5.0
            ? Performance.ApproachSpeedKnots
            : Math.Min(TargetSpeedKnots, Math.Max(Performance.ApproachSpeedKnots, 175));
    }

    private CommandResult Accept(FlightCommand command, string message)
    {
        PendingCommand = command;
        PendingCommandDelayRemaining = ReactionDelaySeconds;
        return new CommandResult(true, message, command);
    }
}
