namespace CarrierOps.Simulation;

public sealed class CarrierSession
{
    public const double FixedDt = 0.2;
    public const double MinSafeWodKnots = 22.0;

    private readonly Random _rng;
    private readonly Random _emRng;
    private Difficulty _difficulty;
    private WeatherState _weather;
    private double _clockHours;
    private readonly List<FlightCycle> _schedule = new();
    private readonly List<LsoLogEntry> _lsoLog = new();
    private int _shipHits;
    private int _subKills;
    private int _refuels;
    private int _strikeLaunches;
    private int _sarSorties;
    private int _onTimeOps;
    private double _speedFactor = 1.0;
    private double _aswCooldownSec;
    private double _deckRollDeg;
    private int _lastLaunchCatapult;
    private double _lastLaunchAgeSec = 999.0;
    private int _lastWireCaught;
    private double _lastWireAgeSec = 999.0;
    private double _hullIntegrityPercent = 100.0;
    private int? _interceptAircraftId;
    private int? _interceptThreatId;
    private readonly List<ActiveProjectile> _projectiles = new();
    private readonly CarrierClassSpec _carrierSpec;
    private readonly MissionSpec? _mission;
    private readonly CarrierGameMode _mode;
    private CaseProcedure _caseMode;

    private readonly List<CatapultState> _catapults = new();
    private readonly List<CarrierAircraft> _aircraft = new();
    private readonly List<ThreatContact> _threats = new();
    private readonly List<string> _log = new();
    private readonly List<CarrierAudioEvent> _audioEvents = new();

    private int _nextId = 1;
    private double _elapsedSeconds;
    private double _accumulator;
    private double _timeScale = 1.0;
    private bool _paused;
    private CarrierOutcome _outcome = CarrierOutcome.EnCurso;
    private string _endReason = "";

    private double _shipHeadingDeg = 0.0;
    private double _targetShipHeadingDeg = 0.0;
    private double _shipSpeedKnots = 18.0;
    private double _targetShipSpeedKnots = 18.0;
    private double _ambientWindDeg = 0.0;
    private double _ambientWindKnots = 16.0;
    private double _seaPitchAmpDeg = 1.2;
    private double _deckPitchDeg;
    private bool _deckFireActive;
    private double _samCooldownSec;
    private double _threatSpawnTimer = 32.0;
    private string _lastLsoCall = "LISTOS EN PRI-FLY";

    private int _launchesCompleted;
    private int _recoveriesCompleted;
    private int _perfect3Wires;
    private int _boltersCount;
    private int _waveOffsCount;
    private int _threatsDestroyed;
    private int _aircraftLost;

    public CarrierSession(
        CarrierClassId carrierId = CarrierClassId.NimitzCvn68,
        CarrierGameMode mode = CarrierGameMode.Sandbox,
        MissionSpec? mission = null,
        int seed = 1986,
        Difficulty difficulty = Difficulty.Aviador)
    {
        _rng = new Random(seed);
        _emRng = new Random(seed ^ 0x5EED);
        _difficulty = difficulty;
        _mission = mission;
        _mode = mission?.Mode ?? mode;
        _carrierSpec = CarrierCatalog.GetCarrier(mission?.DefaultCarrier ?? carrierId);
        _caseMode = mission?.CaseMode ?? CaseProcedure.CaseI;
        _ambientWindDeg = mission?.AmbientWindDeg ?? 15.0;
        _ambientWindKnots = mission?.AmbientWindKnots ?? 16.0;
        _seaPitchAmpDeg = mission?.SeaPitchAmplitudeDeg ?? 1.2;
        _deckFireActive = mission?.SpawnFireEvent ?? false;
        _clockHours = mission?.StartHour ?? 8.0;
        _weather = new WeatherState(mission?.VisibilityNm ?? 10.0, mission?.CeilingFeet ?? 5000.0,
            Math.Clamp((int)Math.Round(_seaPitchAmpDeg / 0.55), 0, 9), IsNightHour(_clockHours));
        BuildSchedule();

        for (int i = 1; i <= _carrierSpec.CatapultCount; i++)
        {
            _catapults.Add(new CatapultState(i, true, 0.0, null));
        }

        SeedAirWing();
        AddLog($"{_carrierSpec.Name} en operaciones ({_caseMode}). Viento: {_ambientWindDeg:000}°/{_ambientWindKnots:0} kt.");
        if (_deckFireActive)
        {
            EmitAudio(CarrierAudioEvent.DeckFireAlarm);
            AddLog("¡ALERTA DE FUEGO EN CUBIERTA! Envía BOMBEROS.");
        }
    }

    public Difficulty Difficulty => _difficulty;
    public WeatherState Weather => _weather;
    public double ClockHours => _clockHours;
    public IReadOnlyList<FlightCycle> Schedule => _schedule;
    public IReadOnlyList<LsoLogEntry> LsoLog => _lsoLog;
    public int ShipHits => _shipHits;
    public int SubsDestroyed => _subKills;
    public int Refuels => _refuels;
    public int StrikeLaunches => _strikeLaunches;
    public int SarSorties => _sarSorties;
    public int OnTimeOps => _onTimeOps;
    public double HullIntegrityPercent => _hullIntegrityPercent;
    public int LastWireCaught => _lastWireCaught;
    public double LastWireAgeSec => _lastWireAgeSec;
    public IReadOnlyList<ActiveProjectile> ActiveProjectiles => _projectiles;

    public static bool IsNightHour(double h) { double x = h % 24.0; return x < 6.0 || x >= 19.0; }

    private static int CaseRank(CaseProcedure c) => c switch { CaseProcedure.CaseI => 1, CaseProcedure.CaseII => 2, _ => 3 };

    public CaseProcedure RequiredCase =>
        _weather.Night || _weather.VisibilityNm < 3.0 || _weather.CeilingFeet < 1000.0 ? CaseProcedure.CaseIII
        : _weather.VisibilityNm < 5.0 || _weather.CeilingFeet < 3000.0 ? CaseProcedure.CaseII
        : CaseProcedure.CaseI;

    public bool CaseMismatch => CaseRank(_caseMode) < CaseRank(RequiredCase);

    public double LsoAverage => _lsoLog.Count == 0 ? 0.0 : _lsoLog.Average(e => LsoScore(e.Grade));

    public static double LsoScore(LsoGrade g) => g switch
    {
        LsoGrade.Ok3Wire => 5.0, LsoGrade.Ok => 4.0, LsoGrade.Fair => 3.0, LsoGrade.Bolter => 2.5,
        LsoGrade.NoGrade => 2.0, LsoGrade.WaveOff => 2.0, LsoGrade.Cut => 1.0, _ => 0.0
    };

    private double DifficultyNoise => _difficulty switch { Difficulty.Cadete => 0.6, Difficulty.Almirante => 1.5, _ => 1.0 };
    private double ThreatInterval => _difficulty switch { Difficulty.Cadete => 55.0, Difficulty.Almirante => 24.0, _ => 38.0 };
    private double ThreatSpeedMult => _difficulty switch { Difficulty.Cadete => 0.8, Difficulty.Almirante => 1.25, _ => 1.0 };
    private double EmergencyChance => _difficulty switch { Difficulty.Cadete => 0.0, Difficulty.Almirante => 0.22, _ => 0.08 };

    private void BuildSchedule()
    {
        _schedule.Clear();
        for (int i = 0; i < 24; i++)
            _schedule.Add(new FlightCycle(i, i % 2 == 0 ? CycleType.Launch : CycleType.Recovery, i, i + 0.75, i + 0.1));
    }

    public FlightCycle? CurrentCycle
    {
        get
        {
            double h = _clockHours % 24.0;
            return _schedule.FirstOrDefault(c => h >= c.StartHour && h < c.EndHour);
        }
    }

    public FlightCycle? NextCycle
    {
        get
        {
            double h = _clockHours % 24.0;
            return _schedule.FirstOrDefault(c => c.StartHour > h) ?? _schedule.FirstOrDefault();
        }
    }

    public void SetDifficulty(Difficulty d) => _difficulty = d;
    public void SetClockHours(double h) { _clockHours = ((h % 24.0) + 24.0) % 24.0; _weather = _weather with { Night = IsNightHour(_clockHours) }; }

    public void SetWeather(double visibilityNm, double ceilingFeet, int seaState)
    {
        int ss = Math.Clamp(seaState, 0, 9);
        _weather = _weather with { VisibilityNm = Math.Clamp(visibilityNm, 0.25, 20.0), CeilingFeet = Math.Clamp(ceilingFeet, 100.0, 20000.0), SeaState = ss };
        _seaPitchAmpDeg = Math.Max(0.2, ss * 0.55);
        AddLog($"Clima: vis {_weather.VisibilityNm:0.#} MN, techo {_weather.CeilingFeet:0} ft, mar {ss}. Procedimiento requerido: {RequiredCase}.");
    }

    public CarrierCommandResult SetCase(CaseProcedure c)
    {
        _caseMode = c;
        string msg = CaseMismatch ? $"{c} activo, pero el clima exige {RequiredCase}: aproximaciones más difíciles." : $"Procedimiento {c} activo.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult DeclareEmergency(int aircraftId, EmergencyKind kind)
    {
        int i = _aircraft.FindIndex(a => a.Id == aircraftId);
        if (i < 0 || kind == EmergencyKind.None) return new CarrierCommandResult(false, "Aeronave o emergencia inválida.");
        var ac = _aircraft[i];
        if (ac.Status is AircraftStatus.Hangar or AircraftStatus.Lost) return new CarrierCommandResult(false, "La aeronave no está en vuelo.");
        double fuel = ac.FuelMinutes;
        if (kind == EmergencyKind.LowFuel) fuel = Math.Min(fuel, CarrierCatalog.GetAircraftType(ac.Role).BingoFuelMinutes + 0.5);
        _aircraft[i] = ac with { Emergency = kind, EmergencyTimerSec = kind == EmergencyKind.EngineFire ? 150.0 : 0.0, FuelMinutes = fuel };
        string msg = $"¡MAYDAY! {ac.Callsign}: {EmergencyText(kind)}. Prioridad de aterrizaje.";
        AddLog(msg);
        EmitAudio(CarrierAudioEvent.CombatAlert);
        return new CarrierCommandResult(true, msg);
    }

    public static string EmergencyText(EmergencyKind k) => k switch
    {
        EmergencyKind.HydraulicFailure => "falla hidráulica",
        EmergencyKind.EngineFire => "fuego de motor (150 s)",
        EmergencyKind.LowFuel => "combustible crítico",
        EmergencyKind.Damaged => "aeronave dañada",
        _ => "normal"
    };

    public static string StatusLabelEs(AircraftStatus status, EmergencyKind emergency = EmergencyKind.None)
    {
        if (emergency != EmergencyKind.None && status != AircraftStatus.Lost) return "Emergencia";
        return status switch
        {
            AircraftStatus.Hangar => "En Hangar",
            AircraftStatus.DeckParked => "En Cubierta",
            AircraftStatus.OnCatapult => "En Catapulta",
            AircraftStatus.Launching => "Lanzando",
            AircraftStatus.Airborne => "En Vuelo",
            AircraftStatus.MarshalStack => "En Vuelo",
            AircraftStatus.FinalApproach => "Aproximación",
            AircraftStatus.ArrestedRollout => "En Cubierta",
            AircraftStatus.BingoFuel => "BINGO",
            AircraftStatus.Lost => "Perdida",
            _ => status.ToString()
        };
    }

    public NextActionRecommendation GetRecommendedAction()
    {
        if (_deckFireActive)
            return new NextActionRecommendation("CRITICA", "BOMBEROS", "Extinguir incendio en cubierta",
                "La cubierta está bloqueada por fuego. Envía al equipo de bomberos ahora.", "FlightDeck", "BOMBEROS");

        var finalAc = _aircraft.FirstOrDefault(a => a.Status == AircraftStatus.FinalApproach);
        if (finalAc != null && RecoveryDeckBlocked)
            return new NextActionRecommendation("CRITICA", "WAVEOFF", $"Wave-Off inmediato a {finalAc.Callsign}",
                "Cubierta ocupada o bloqueada durante la aproximación final.", "LsoBall", "WAVEOFF");

        var airThreat = _threats.Where(t => t.Alive && t.Kind != "Submarino").OrderBy(t => t.PositionNm.Length).FirstOrDefault();
        if (airThreat != null)
        {
            string urg = airThreat.PositionNm.Length < 30.0 ? "CRITICA" : "ALTA";
            string detail = _samCooldownSec <= 0.0
                ? $"{airThreat.Kind} {airThreat.Designator} a {airThreat.PositionNm.Length:0} MN. Activa SAM/CIWS."
                : $"{airThreat.Kind} a {airThreat.PositionNm.Length:0} MN (SAM recargando {_samCooldownSec:0}s).";
            return new NextActionRecommendation(urg, "DEFENSA", "Activar defensa SAM/CIWS", detail, "CicBattleGroup", _samCooldownSec <= 0.0 ? "DEFENSA" : "");
        }

        var subThreat = _threats.Where(t => t.Alive && t.Kind == "Submarino").OrderBy(t => t.PositionNm.Length).FirstOrDefault();
        if (subThreat != null)
        {
            bool hasAswAir = _aircraft.Any(a => a.Role == AircraftRole.AswHelo && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack);
            if (hasAswAir)
            {
                return new NextActionRecommendation(subThreat.PositionNm.Length < 12.0 ? "CRITICA" : "ALTA", "ASW",
                    "Neutralizar submarino (ASW)", $"{subThreat.Designator} a {subThreat.PositionNm.Length:0} MN. Lanza torpedo MK-54.", "CicBattleGroup", _aswCooldownSec <= 0.0 ? "ASW" : "");
            }
            var helo = _aircraft.FirstOrDefault(a => a.Role == AircraftRole.AswHelo && a.Status != AircraftStatus.Lost);
            if (helo != null)
            {
                if (helo.Status == AircraftStatus.Hangar)
                    return new NextActionRecommendation("ALTA", "SUBIR", $"Subir {helo.Callsign} (ASW)", "Necesitas el helicóptero MH-60R en vuelo para atacar al submarino.", "FlightDeck", $"SUBIR {helo.Id}");
                if (helo.Status == AircraftStatus.DeckParked)
                    return new NextActionRecommendation("ALTA", "CAT", $"Posicionar {helo.Callsign} (ASW)", "Coloca el MH-60R en posición de salida.", "FlightDeck", $"CAT {helo.Id}");
                if (helo.Status == AircraftStatus.OnCatapult)
                    return WindOverDeckKnots < MinSafeWodKnots
                        ? new NextActionRecommendation("ALTA", "ALVIENTO", "Alinear proa al viento (WOD)", $"WOD actual {WindOverDeckKnots:0} kt (< {MinSafeWodKnots:0} kt). Requerido para lanzar.", "FlightDeck", "ALVIENTO")
                        : new NextActionRecommendation("ALTA", "LANZAR", $"Lanzar {helo.Callsign} (ASW)", "Despliega el helicóptero contra el contacto submarino.", "FlightDeck", "LANZAR");
            }
        }

        var emergencyAc = _aircraft.FirstOrDefault(a => a.Emergency != EmergencyKind.None && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel);
        if (emergencyAc != null && finalAc == null)
        {
            return new NextActionRecommendation("CRITICA", "RECUPERAR", $"Recuperar {emergencyAc.Callsign} (Emergencia)",
                $"Prioridad máxima: {EmergencyText(emergencyAc.Emergency)}.", "LsoBall", $"RECUPERAR {emergencyAc.Id}");
        }

        var bingoAc = _aircraft.FirstOrDefault(a => a.Status == AircraftStatus.BingoFuel && a.Role != AircraftRole.Tanker);
        if (bingoAc != null)
        {
            bool hasTanker = _aircraft.Any(a => a.Role == AircraftRole.Tanker && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack);
            if (hasTanker)
                return new NextActionRecommendation("ALTA", "CISTERNA", $"Enviar cisterna MQ-25 a {bingoAc.Callsign}",
                    $"{bingoAc.Callsign} está en combustible BINGO ({bingoAc.FuelMinutes:0.0} min).", "CatccRadar", "CISTERNA");
            if (finalAc == null)
                return new NextActionRecommendation("ALTA", "RECUPERAR", $"Recuperar {bingoAc.Callsign} (BINGO)",
                    "Sin cisterna en vuelo. Autoriza aterrizaje prioritario.", "LsoBall", $"RECUPERAR {bingoAc.Id}");
        }

        if (finalAc != null)
        {
            bool unsafeSlope = finalAc.GlideslopeError < -0.50 || Math.Abs(finalAc.GlideslopeError) > 0.65 || Math.Abs(finalAc.LineupError) > 0.65;
            if (unsafeSlope)
                return new NextActionRecommendation("ALTA", "WAVEOFF", $"Vigilar / Wave-Off a {finalAc.Callsign}",
                    "Senda o alineación fuera de tolerancia en La Bola.", "LsoBall", "WAVEOFF");
            return new NextActionRecommendation("MEDIA", "LSO", $"Supervisar final de {finalAc.Callsign}",
                $"En aproximación ({finalAc.DistanceNm:0.2} MN). Abre vista LSO La Bola.", "LsoBall", "");
        }

        if (CaseMismatch)
        {
            string reqCode = RequiredCase == CaseProcedure.CaseIII ? "III" : RequiredCase == CaseProcedure.CaseII ? "II" : "I";
            return new NextActionRecommendation("ALTA", "CASO", $"Cambiar procedimiento a {RequiredCase}",
                $"El clima/hora actual exige {RequiredCase} en lugar de {_caseMode}.", "CatccRadar", $"CASO {reqCode}");
        }

        var onCat = _aircraft.FirstOrDefault(a => a.Status == AircraftStatus.OnCatapult);
        if (onCat != null)
        {
            if (WindOverDeckKnots < MinSafeWodKnots)
                return new NextActionRecommendation("ALTA", "ALVIENTO", "Alinear viento sobre cubierta (WOD)",
                    $"WOD {WindOverDeckKnots:0} kt insuficiente (< {MinSafeWodKnots:0} kt) para lanzar {onCat.Callsign}.", "FlightDeck", "ALVIENTO");
            return new NextActionRecommendation("MEDIA", "LANZAR", $"Lanzar {onCat.Callsign} en CAT {onCat.CatapultNumber}",
                $"Viento OK (WOD {WindOverDeckKnots:0} kt). Listo para catapultar.", "FlightDeck", $"LANZAR {onCat.CatapultNumber}");
        }

        if (_mission != null && _refuels < _mission.RequiredRefuels)
        {
            return new NextActionRecommendation("MEDIA", "CISTERNA", "Reabastecer aeronave con MQ-25",
                $"Objetivo de campaña: {_refuels}/{_mission.RequiredRefuels} reabastecimientos.", "CatccRadar", "CISTERNA");
        }

        bool needLaunch = _mission == null || _launchesCompleted < _mission.RequiredLaunches || _strikeLaunches < _mission.RequiredStrikeLaunches;
        if (needLaunch)
        {
            var parked = _aircraft.FirstOrDefault(a => a.Status == AircraftStatus.DeckParked);
            if (parked != null && _catapults.Any(c => c.Available && !c.LoadedAircraftId.HasValue))
                return new NextActionRecommendation("MEDIA", "CAT", $"Posicionar {parked.Callsign} en catapulta",
                    "Siguiente paso del ciclo de lanzamiento.", "FlightDeck", $"CAT {parked.Id}");

            var inHangar = _aircraft.FirstOrDefault(a => a.Status == AircraftStatus.Hangar);
            if (inHangar != null)
                return new NextActionRecommendation("MEDIA", "SUBIR", $"Subir {inHangar.Callsign} a cubierta",
                    "Prepara la siguiente salida desde el hangar.", "FlightDeck", $"SUBIR {inHangar.Id}");
        }

        bool needRec = _mission == null || _recoveriesCompleted < _mission.RequiredRecoveries || _sarSorties < _mission.RequiredSarSorties;
        if (needRec)
        {
            var candidate = _aircraft.FirstOrDefault(a => a.Status is AircraftStatus.MarshalStack or AircraftStatus.Airborne && a.Role != AircraftRole.Awacs && a.Role != AircraftRole.Tanker)
                            ?? _aircraft.FirstOrDefault(a => a.Status is AircraftStatus.MarshalStack or AircraftStatus.Airborne);
            if (candidate != null)
                return new NextActionRecommendation("MEDIA", "RECUPERAR", $"Autorizar aterrizaje a {candidate.Callsign}",
                    "Siguiente paso del ciclo de recuperación. Revisa vista LSO.", "LsoBall", $"RECUPERAR {candidate.Id}");
        }

        if (WindOverDeckKnots < MinSafeWodKnots)
            return new NextActionRecommendation("NORMAL", "ALVIENTO", "Alinear proa al viento (WOD)",
                $"WOD actual {WindOverDeckKnots:0} kt. Recomendado ≥ {MinSafeWodKnots:0} kt.", "FlightDeck", "ALVIENTO");

        return new NextActionRecommendation("NORMAL", "ESTADO", "Operaciones normales",
            "Supervisa radar CATCC, LSO y cronograma de vuelo.", "CatccRadar", "");
    }

    public CarrierCommandResult NeutralizeSubmarine()
    {
        if (_aswCooldownSec > 0.0) return new CarrierCommandResult(false, $"Helicóptero ASW reposicionando ({_aswCooldownSec:0}s).");
        if (!_aircraft.Any(a => a.Role == AircraftRole.AswHelo && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack))
            return new CarrierCommandResult(false, "Necesitas un helicóptero MH-60R en vuelo (lánzalo primero).");
        var sub = _threats.Where(t => t.Alive && t.Kind == "Submarino").OrderBy(t => t.PositionNm.Length).FirstOrDefault();
        if (sub == null) return new CarrierCommandResult(false, "Sin contactos submarinos.");
        int ti = _threats.FindIndex(t => t.Id == sub.Id);
        _threats[ti] = sub with { Alive = false };
        _threatsDestroyed++; _subKills++;
        _aswCooldownSec = 15.0;
        EmitAudio(CarrierAudioEvent.ThreatDestroyed);
        string msg = $"¡Torpedo MK-54 impacta! Submarino {sub.Designator} neutralizado.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    private void AddLso(CarrierAircraft ac, LsoGrade g, int? wire, double gs, double lu) =>
        _lsoLog.Add(new LsoLogEntry(ac.Callsign, g, wire, gs, lu, _elapsedSeconds));

    public CarrierClassSpec CarrierSpec => _carrierSpec;
    public MissionSpec? Mission => _mission;
    public CarrierOutcome Outcome => _outcome;
    public CaseProcedure CaseMode => _caseMode;
    public double ShipHeadingDeg => _shipHeadingDeg;
    public double TargetShipHeadingDeg => _targetShipHeadingDeg;
    public double ShipSpeedKnots => _shipSpeedKnots;
    public double TargetShipSpeedKnots => _targetShipSpeedKnots;
    public double AmbientWindDeg => _ambientWindDeg;
    public double AmbientWindKnots => _ambientWindKnots;
    public bool DeckFireActive => _deckFireActive;
    public int LaunchesCompleted => _launchesCompleted;
    public int RecoveriesCompleted => _recoveriesCompleted;
    public int Perfect3Wires => _perfect3Wires;
    public int BoltersCount => _boltersCount;
    public int WaveOffsCount => _waveOffsCount;
    public int ThreatsDestroyed => _threatsDestroyed;
    public IReadOnlyList<CatapultState> Catapults => _catapults;
    public IReadOnlyList<CarrierAircraft> Aircraft => _aircraft;
    public IReadOnlyList<ThreatContact> Threats => _threats;

    public double WindOverDeckKnots
    {
        get
        {
            double relRad = (_ambientWindDeg - _shipHeadingDeg) * (Math.PI / 180.0);
            return (Math.Cos(relRad) * _ambientWindKnots) + _shipSpeedKnots;
        }
    }

    public double CrosswindKnots
    {
        get
        {
            double relRad = (_ambientWindDeg - _shipHeadingDeg) * (Math.PI / 180.0);
            return Math.Sin(relRad) * _ambientWindKnots;
        }
    }

    public bool RecoveryDeckBlocked => _deckFireActive || _aircraft.Any(a => a.Status == AircraftStatus.ArrestedRollout);

    public double TimeScale => _timeScale;
    public bool Paused => _paused;
    public bool JammingActive => _aircraft.Any(a => a.Role == AircraftRole.ElectronicWarfare && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack);
    public int AwacsBonusRangeNm =>
        (_aircraft.Any(a => a.Role == AircraftRole.Awacs && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack) ? 75 : 0) +
        (_aircraft.Any(a => a.Loadout == SortieLoadout.Recon && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack) ? 15 : 0);

    public static string LoadoutLabelEs(SortieLoadout l) => l switch
    {
        SortieLoadout.Cap => "CAP",
        SortieLoadout.Strike => "Ataque",
        SortieLoadout.Recon => "Recon",
        _ => "CAP"
    };

    public static string LoadoutShortTag(SortieLoadout l) => l switch
    {
        SortieLoadout.Cap => "CAP",
        SortieLoadout.Strike => "ATQ",
        SortieLoadout.Recon => "RCN",
        _ => "CAP"
    };

    public CarrierCommandResult SetAircraftLoadout(int aircraftId, SortieLoadout loadout)
    {
        int idx = _aircraft.FindIndex(a => a.Id == aircraftId && a.Status != AircraftStatus.Lost);
        if (idx < 0) return new CarrierCommandResult(false, "Aeronave no encontrada.");
        var ac = _aircraft[idx];
        _aircraft[idx] = ac with { Loadout = loadout };
        string msg = $"{ac.Callsign}: configuración de salida ajustada a {LoadoutLabelEs(loadout)}.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult IssueLsoCall(LsoCallKind call)
    {
        int idx = _aircraft.FindIndex(a => a.Status == AircraftStatus.FinalApproach);
        if (idx < 0) return new CarrierCommandResult(false, "Sin aeronave en aproximación final.");
        var ac = _aircraft[idx];
        double diffMult = _difficulty switch { Difficulty.Cadete => 1.25, Difficulty.Almirante => 0.70, _ => 1.0 };
        double emMult = ac.Emergency switch { EmergencyKind.HydraulicFailure => 0.55, EmergencyKind.Damaged => 0.65, _ => 1.0 };
        double mag = 0.28 * diffMult * emMult;

        double nextPitch = ac.LsoPitchCorrection;
        double nextLineup = ac.LsoLineupCorrection;
        string callText;
        switch (call)
        {
            case LsoCallKind.Power:
                nextPitch = Math.Clamp(nextPitch + mag, -0.85, 0.85);
                callText = "¡POWER! Sube potencia.";
                break;
            case LsoCallKind.Easy:
                nextPitch = Math.Clamp(nextPitch - mag, -0.85, 0.85);
                callText = "EASY — Reduce potencia.";
                break;
            case LsoCallKind.ComeLeft:
                nextLineup = Math.Clamp(nextLineup - mag, -0.85, 0.85);
                callText = "COME LEFT — A babor.";
                break;
            case LsoCallKind.ComeRight:
                nextLineup = Math.Clamp(nextLineup + mag, -0.85, 0.85);
                callText = "COME RIGHT — A estribor.";
                break;
            default:
                return new CarrierCommandResult(false, "Llamada LSO inválida.");
        }

        _aircraft[idx] = ac with
        {
            LsoPitchCorrection = nextPitch,
            LsoLineupCorrection = nextLineup,
            LsoCallActiveSec = 2.0
        };
        _lastLsoCall = $"{ac.Callsign}: {callText}";
        AddLog(_lastLsoCall);
        EmitAudio(CarrierAudioEvent.LsoCall);
        return new CarrierCommandResult(true, _lastLsoCall);
    }

    public CarrierCommandResult DispatchCapIntercept(int? aircraftId = null)
    {
        var threat = _threats.Where(t => t.Alive && t.Kind != "Submarino").OrderBy(t => t.PositionNm.Length).FirstOrDefault();
        if (threat == null) return new CarrierCommandResult(false, "Sin amenazas aéreas para interceptar.");

        int idx = -1;
        if (aircraftId.HasValue)
        {
            idx = _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel);
            if (idx < 0) return new CarrierCommandResult(false, "La aeronave seleccionada no está en vuelo para interceptar.");
        }
        else
        {
            // Prefer fighters with CAP loadout, then any fighter/strike airborne
            idx = _aircraft.FindIndex(a => a.Loadout == SortieLoadout.Cap && IsInterceptCapable(a.Role) && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel);
            if (idx < 0)
                idx = _aircraft.FindIndex(a => IsInterceptCapable(a.Role) && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel);
            if (idx < 0)
                idx = _aircraft.FindIndex(a => a.Loadout == SortieLoadout.Cap && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel);
        }
        if (idx < 0) return new CarrierCommandResult(false, "No hay caza en vuelo disponible para interceptar.");

        var ac = _aircraft[idx];
        _interceptAircraftId = ac.Id;
        _interceptThreatId = threat.Id;
        EmitAudio(CarrierAudioEvent.CapDispatch);

        Vec2 fighterPos = Vec2.FromHeadingDeg(ac.BearingDeg) * Math.Max(ac.DistanceNm, 0.0);
        if (fighterPos.DistanceTo(threat.PositionNm) <= 10.0)
        {
            ResolveCapKill(ac, fighterPos, threat);
            return new CarrierCommandResult(true, $"¡INTERCEPCIÓN AAM! {ac.Callsign} derribó {threat.Designator}.");
        }

        string msg = $"CAP {ac.Callsign} vectorizado a interceptar {threat.Designator} ({threat.PositionNm.Length:0} MN).";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    private static bool IsInterceptCapable(AircraftRole role) => role is
        AircraftRole.FighterCap or AircraftRole.FighterTwin or AircraftRole.NavalMultirole or
        AircraftRole.StobarFighter or AircraftRole.StobarLight or AircraftRole.StealthStrike or AircraftRole.StovlStrike;

    private void ResolveCapKill(CarrierAircraft ac, Vec2 fighterPos, ThreatContact threat)
    {
        int ti = _threats.FindIndex(t => t.Id == threat.Id);
        if (ti >= 0 && _threats[ti].Alive)
        {
            _threats[ti] = threat with { Alive = false };
            _threatsDestroyed++;
            _projectiles.Add(new ActiveProjectile(_nextId++, "AAM", fighterPos, fighterPos, threat.PositionNm, threat.Id, 0.0, 1.4, true));
            EmitAudio(CarrierAudioEvent.ThreatDestroyed);
            AddLog($"¡INTERCEPCIÓN AAM! {ac.Callsign} derribó {threat.Designator}.");
        }
        if (_interceptThreatId == threat.Id)
        {
            _interceptAircraftId = null;
            _interceptThreatId = null;
        }
    }

    public void SetPaused(bool paused) => _paused = paused;
    public void SetTimeScale(double scale) => _timeScale = Math.Clamp(scale, 1.0, 8.0);
    public void SetTargetHeading(double deg) => _targetShipHeadingDeg = Vec2.NormalizeDeg(deg);
    public void SetTargetSpeed(double kt) => _targetShipSpeedKnots = Math.Clamp(kt, 0.0, _carrierSpec.MaxSpeedKnots * _speedFactor);

    public void TurnIntoWind()
    {
        _targetShipHeadingDeg = Vec2.NormalizeDeg(_ambientWindDeg);
        _targetShipSpeedKnots = Math.Min(_carrierSpec.MaxSpeedKnots * _speedFactor, Math.Max(22.0, 30.0 - _ambientWindKnots));
        AddLog($"Timón a proa al viento: rumbo {_targetShipHeadingDeg:000}°, velocidad {_targetShipSpeedKnots:0} kt.");
    }

    public CarrierCommandResult MoveHangarToDeck(int? aircraftId = null)
    {
        int idx = aircraftId.HasValue
            ? _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status == AircraftStatus.Hangar)
            : _aircraft.FindIndex(a => a.Status == AircraftStatus.Hangar);
        if (idx < 0) return new CarrierCommandResult(false, "No hay aeronave disponible en hangar.");

        var ac = _aircraft[idx];
        _aircraft[idx] = ac with { Status = AircraftStatus.DeckParked, TurnaroundSec = 0.0, FuelMinutes = CarrierCatalog.GetAircraftType(ac.Role).FuelMinutesMax };
        string msg = $"{ac.Callsign} subido a cubierta listo y repostado.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult StageOnCatapult(int? aircraftId = null, int? catNumber = null)
    {
        int idx;
        if (aircraftId.HasValue)
        {
            idx = _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status == AircraftStatus.DeckParked);
            if (idx >= 0 && _aircraft[idx].TurnaroundSec > 0.0)
                return new CarrierCommandResult(false, $"{_aircraft[idx].Callsign} en servicio/rearme ({_aircraft[idx].TurnaroundSec:0}s).");
        }
        else
        {
            idx = _aircraft.FindIndex(a => a.Status == AircraftStatus.DeckParked && a.TurnaroundSec <= 0.0);
            if (idx < 0)
            {
                var servicing = _aircraft.FirstOrDefault(a => a.Status == AircraftStatus.DeckParked && a.TurnaroundSec > 0.0);
                if (servicing != null)
                    return new CarrierCommandResult(false, $"{servicing.Callsign} en servicio/rearme ({servicing.TurnaroundSec:0}s).");
            }
        }
        if (idx < 0) return new CarrierCommandResult(false, "No hay aeronave estacionada en cubierta.");

        int cIdx = catNumber.HasValue
            ? catNumber.Value - 1
            : _catapults.FindIndex(c => c.Available && !c.LoadedAircraftId.HasValue);
        if (cIdx < 0 || cIdx >= _catapults.Count) return new CarrierCommandResult(false, "No hay catapulta disponible.");
        if (!_catapults[cIdx].Available || _catapults[cIdx].LoadedAircraftId.HasValue)
            return new CarrierCommandResult(false, $"Catapulta {cIdx + 1} ocupada o recargando.");

        var ac = _aircraft[idx];
        _aircraft[idx] = ac with { Status = AircraftStatus.OnCatapult, CatapultNumber = cIdx + 1 };
        _catapults[cIdx] = _catapults[cIdx] with { LoadedAircraftId = ac.Id };
        string msg = $"{ac.Callsign} posicionado en CAT {cIdx + 1}.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult LaunchCatapult(int? catNumber = null)
    {
        if (_deckFireActive)
            return new CarrierCommandResult(false, "Cubierta cerrada por incendio. Usa BOMBEROS.");

        int cIdx = catNumber.HasValue
            ? catNumber.Value - 1
            : _catapults.FindIndex(c => c.LoadedAircraftId.HasValue);
        if (cIdx < 0 || cIdx >= _catapults.Count || !_catapults[cIdx].LoadedAircraftId.HasValue)
            return new CarrierCommandResult(false, "Ninguna aeronave cargada en catapulta.");

        if (WindOverDeckKnots < MinSafeWodKnots)
            return new CarrierCommandResult(false, $"WOD insuficiente ({WindOverDeckKnots:0} kt < {MinSafeWodKnots:0} kt). Usa ALVIENTO.");

        int aid = _catapults[cIdx].LoadedAircraftId!.Value;
        int aIdx = _aircraft.FindIndex(a => a.Id == aid);
        if (aIdx < 0) return new CarrierCommandResult(false, "Aeronave inválida.");

        var ac = _aircraft[aIdx];
        _aircraft[aIdx] = ac with
        {
            Status = AircraftStatus.Airborne,
            CatapultNumber = null,
            DistanceNm = 1.5,
            BearingDeg = _shipHeadingDeg,
            AltitudeFeet = 1500.0,
            DeckTimerSec = 0.0
        };
        _catapults[cIdx] = new CatapultState(cIdx + 1, false, _carrierSpec.CatapultReloadSeconds, null);
        _lastLaunchCatapult = cIdx + 1;
        _lastLaunchAgeSec = 0.0;
        _launchesCompleted++;
        if (ac.Role == CarrierCatalog.StrikeRoleFor(_carrierSpec.Id) || ac.Loadout == SortieLoadout.Strike) _strikeLaunches++;
        if (CurrentCycle?.Type == CycleType.Launch) _onTimeOps++;
        if (EmergencyChance > 0.0 && ac.Role != AircraftRole.Tanker && _emRng.NextDouble() < EmergencyChance)
        {
            var kinds = new[] { EmergencyKind.HydraulicFailure, EmergencyKind.EngineFire, EmergencyKind.LowFuel, EmergencyKind.Damaged };
            DeclareEmergency(ac.Id, kinds[_emRng.Next(kinds.Length)]);
        }
        EmitAudio(CarrierAudioEvent.CatapultLaunch);
        string sysTag = _carrierSpec.System switch
        {
            LaunchSystem.EmalsCatobar => $"EMALS {cIdx + 1}",
            LaunchSystem.SkiJumpStovl or LaunchSystem.SkiJumpStobar => $"SKI-JUMP {cIdx + 1}",
            _ => $"CAT {cIdx + 1}"
        };
        string msg = $"¡LAUNCH {sysTag}! {ac.Callsign} en el aire.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult ClearToLand(int? aircraftId = null)
    {
        int idx = aircraftId.HasValue
            ? _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel)
            : _aircraft.FindIndex(a => a.Emergency != EmergencyKind.None && a.Status is AircraftStatus.BingoFuel or AircraftStatus.MarshalStack or AircraftStatus.Airborne);
        if (idx < 0 && !aircraftId.HasValue)
            idx = _aircraft.FindIndex(a => a.Status is AircraftStatus.BingoFuel or AircraftStatus.MarshalStack or AircraftStatus.Airborne);
        if (idx < 0) return new CarrierCommandResult(false, "No hay aeronaves en vuelo para recuperar.");

        if (_aircraft.Any(a => a.Status == AircraftStatus.FinalApproach))
            return new CarrierCommandResult(false, "Ya hay una aeronave en aproximación final.");

        var ac = _aircraft[idx];
        _aircraft[idx] = ac with
        {
            Status = AircraftStatus.FinalApproach,
            DistanceNm = 2.4,
            BearingDeg = Vec2.NormalizeDeg(_shipHeadingDeg + 172.0),
            AltitudeFeet = 680.0,
            GlideslopeError = (_rng.NextDouble() - 0.5) * 0.45 * DifficultyNoise,
            LineupError = (_rng.NextDouble() - 0.5) * 0.35 * DifficultyNoise
        };
        if (CaseMismatch) AddLog($"AVISO: el clima exige {RequiredCase} y operas {_caseMode}.");
        _lastLsoCall = $"{ac.Callsign}, BALL! Final 2.4 MN.";
        AddLog($"{ac.Callsign} autorizado a aproximación final ({_caseMode}).");
        return new CarrierCommandResult(true, $"{ac.Callsign} en final.");
    }

    public CarrierCommandResult WaveOffFinal()
    {
        int idx = _aircraft.FindIndex(a => a.Status == AircraftStatus.FinalApproach);
        if (idx < 0) return new CarrierCommandResult(false, "Sin aeronave en aproximación final.");
        var ac = _aircraft[idx];
        _aircraft[idx] = ac with { Status = AircraftStatus.MarshalStack, DistanceNm = 4.0, AltitudeFeet = 2200.0, LastGrade = LsoGrade.WaveOff };
        _waveOffsCount++;
        AddLso(ac, LsoGrade.WaveOff, null, ac.GlideslopeError, ac.LineupError);
        _lastLsoCall = $"{ac.Callsign}, WAVE OFF! WAVE OFF!";
        EmitAudio(CarrierAudioEvent.WaveOffAlert);
        AddLog(_lastLsoCall);
        return new CarrierCommandResult(true, _lastLsoCall);
    }

    public CarrierCommandResult RefuelBingoWithTanker()
    {
        bool hasTanker = _aircraft.Any(a => a.Role == AircraftRole.Tanker && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack);
        int bingoIdx = _aircraft.FindIndex(a => a.Status is AircraftStatus.BingoFuel or AircraftStatus.Airborne or AircraftStatus.MarshalStack);
        if (!hasTanker) return new CarrierCommandResult(false, "Lanza primero un cisterna MQ-25.");
        if (bingoIdx < 0) return new CarrierCommandResult(false, "No hay aeronave que requiera combustible.");

        int preferred = _aircraft.FindIndex(a => a.Role != AircraftRole.Tanker && a.Status == AircraftStatus.BingoFuel);
        if (preferred < 0) preferred = _aircraft.FindIndex(a => a.Role != AircraftRole.Tanker && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack);
        if (preferred >= 0) bingoIdx = preferred;
        var ac = _aircraft[bingoIdx];
        _refuels++;
        double maxFuel = CarrierCatalog.GetAircraftType(ac.Role).FuelMinutesMax;
        _aircraft[bingoIdx] = ac with { FuelMinutes = maxFuel, Emergency = ac.Emergency == EmergencyKind.LowFuel ? EmergencyKind.None : ac.Emergency, Status = ac.Status == AircraftStatus.BingoFuel ? AircraftStatus.MarshalStack : ac.Status };
        string msg = $"MQ-25 reabasteció a {ac.Callsign} al 100%.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult FirePointDefense()
    {
        if (_samCooldownSec > 0.0) return new CarrierCommandResult(false, $"Defensa SAM/CIWS recargando ({_samCooldownSec:0}s).");
        var threat = _threats.Where(t => t.Alive && t.Kind != "Submarino").OrderBy(t => t.PositionNm.Length).FirstOrDefault();
        if (threat == null) return new CarrierCommandResult(false, _threats.Any(t => t.Alive) ? "Solo hay contactos submarinos: usa ASW." : "Sin amenazas activas en el CIC.");

        _samCooldownSec = JammingActive ? 5.0 : 8.0;
        EmitAudio(CarrierAudioEvent.SamLaunch);
        int ti = _threats.FindIndex(t => t.Id == threat.Id);
        if (ti >= 0)
        {
            string projKind = threat.PositionNm.Length <= 18.0 ? "CIWS" : "SAM";
            _projectiles.Add(new ActiveProjectile(_nextId++, projKind, Vec2.Zero, Vec2.Zero, threat.PositionNm, threat.Id, 0.0, 1.8, true));
            _threats[ti] = threat with { Alive = false };
            _threatsDestroyed++;
            if (_interceptThreatId == threat.Id)
            {
                _interceptAircraftId = null;
                _interceptThreatId = null;
            }
            EmitAudio(CarrierAudioEvent.ThreatDestroyed);
            string msg = $"¡IMPACTO {projKind}! Amenaza {threat.Designator} destruida.";
            AddLog(msg);
            return new CarrierCommandResult(true, msg);
        }
        return new CarrierCommandResult(false, "Objetivo perdido.");
    }

    public CarrierCommandResult ExtinguishDeckFire()
    {
        if (!_deckFireActive) return new CarrierCommandResult(false, "No hay fuego activo en cubierta.");
        _deckFireActive = false;
        string msg = "Equipo de bomberos extinguió el incendio. Cubierta operativa.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult ExecuteTextCommand(string raw, int? selectedId = null)
    {
        var r = CarrierCommandParser.Execute(raw, this, selectedId);
        EmitAudio(r.Accepted ? CarrierAudioEvent.CommandOk : CarrierAudioEvent.CommandErr);
        return r;
    }

    public void Update(double realSeconds)
    {
        if (_paused || _outcome != CarrierOutcome.EnCurso || realSeconds <= 0.0) return;
        _accumulator += Math.Min(realSeconds, 0.25) * _timeScale;
        int guard = 0;
        while (_accumulator >= FixedDt && guard++ < 40)
        {
            _accumulator -= FixedDt;
            StepFixed(FixedDt);
            if (_outcome != CarrierOutcome.EnCurso) break;
        }
    }

    public void StepFixed(double dt)
    {
        if (_outcome != CarrierOutcome.EnCurso || dt <= 0.0) return;
        _elapsedSeconds += dt;
        _deckPitchDeg = Math.Sin(_elapsedSeconds * 1.1) * _seaPitchAmpDeg;
        _deckRollDeg = Math.Sin((_elapsedSeconds * 0.8) + 1.0) * _seaPitchAmpDeg * 1.6;
        _clockHours = (_clockHours + (dt / 300.0)) % 24.0;
        if (IsNightHour(_clockHours) != _weather.Night) _weather = _weather with { Night = !_weather.Night };
        _aswCooldownSec = Math.Max(0.0, _aswCooldownSec - dt);
        _lastLaunchAgeSec = Math.Min(999.0, _lastLaunchAgeSec + dt);
        _lastWireAgeSec = Math.Min(999.0, _lastWireAgeSec + dt);

        // Avanzar proyectiles visuales (SAM / CIWS / AAM)
        for (int i = _projectiles.Count - 1; i >= 0; i--)
        {
            var pr = _projectiles[i];
            double age = pr.AgeSec + dt;
            double frac = pr.DurationSec > 0.0 ? Math.Clamp(age / pr.DurationSec, 0.0, 1.0) : 1.0;
            Vec2 pos = pr.StartNm + ((pr.TargetNm - pr.StartNm) * frac);
            if (age >= pr.DurationSec + 0.65)
            {
                _projectiles.RemoveAt(i);
            }
            else
            {
                _projectiles[i] = pr with { AgeSec = age, PosNm = pos, Alive = age < pr.DurationSec };
            }
        }

        // Giro y velocidad del portaaviones
        double hdgDelta = Vec2.AngleDeltaDeg(_shipHeadingDeg, _targetShipHeadingDeg);
        double maxTurn = 3.2 * dt;
        _shipHeadingDeg = Math.Abs(hdgDelta) <= maxTurn ? _targetShipHeadingDeg : Vec2.NormalizeDeg(_shipHeadingDeg + Math.Sign(hdgDelta) * maxTurn);
        double spdDelta = _targetShipSpeedKnots - _shipSpeedKnots;
        _shipSpeedKnots = Math.Abs(spdDelta) <= 1.2 * dt ? _targetShipSpeedKnots : _shipSpeedKnots + Math.Sign(spdDelta) * 1.2 * dt;

        // Recarga catapultas y SAM
        for (int i = 0; i < _catapults.Count; i++)
        {
            var c = _catapults[i];
            if (!c.Available)
            {
                double rem = c.ReloadRemainingSec - dt;
                _catapults[i] = rem <= 0.0 ? c with { Available = true, ReloadRemainingSec = 0.0 } : c with { ReloadRemainingSec = rem };
            }
        }
        _samCooldownSec = Math.Max(0.0, _samCooldownSec - dt);

        UpdateAircraft(dt);
        UpdateThreats(dt);
        CheckOutcome();
    }

    private void UpdateAircraft(double dt)
    {
        for (int i = 0; i < _aircraft.Count; i++)
        {
            var ac = _aircraft[i];
            var spec = CarrierCatalog.GetAircraftType(ac.Role);
            if (ac.Status == AircraftStatus.ArrestedRollout)
            {
                double t = ac.DeckTimerSec - dt;
                _aircraft[i] = t <= 0
                    ? ac with { Status = AircraftStatus.DeckParked, DeckTimerSec = 0.0, TurnaroundSec = 12.0 }
                    : ac with { DeckTimerSec = t };
                continue;
            }

            if (ac.Status == AircraftStatus.DeckParked && ac.TurnaroundSec > 0.0)
            {
                _aircraft[i] = ac with { TurnaroundSec = Math.Max(0.0, ac.TurnaroundSec - dt) };
                continue;
            }

            if (ac.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel)
            {
                double fuel = Math.Max(0.0, ac.FuelMinutes - (dt / 60.0));
                var status = fuel <= spec.BingoFuelMinutes ? AircraftStatus.BingoFuel : ac.Status;
                if (fuel <= 0.0)
                {
                    _aircraft[i] = ac with { Status = AircraftStatus.Lost, FuelMinutes = 0.0 };
                    _aircraftLost++;
                    if (_interceptAircraftId == ac.Id) { _interceptAircraftId = null; _interceptThreatId = null; }
                    AddLog($"¡MAYDAY! {ac.Callsign} se quedó sin combustible.");
                    continue;
                }
                double nextBrg = Vec2.NormalizeDeg(ac.BearingDeg + (dt * 4.0));
                double nextDist = ac.DistanceNm;
                double emT = ac.EmergencyTimerSec;
                if (ac.Emergency == EmergencyKind.EngineFire)
                {
                    emT -= dt;
                    if (emT <= 0.0)
                    {
                        _aircraft[i] = ac with { Status = AircraftStatus.Lost, EmergencyTimerSec = 0.0 };
                        _aircraftLost++;
                        if (_interceptAircraftId == ac.Id) { _interceptAircraftId = null; _interceptThreatId = null; }
                        AddLog($"¡{ac.Callsign} se perdió por fuego de motor! Eyección.");
                        continue;
                    }
                }

                // Vector de intercepción CAP si esta aeronave fue asignada
                if (_interceptAircraftId == ac.Id && _interceptThreatId.HasValue)
                {
                    var threat = _threats.FirstOrDefault(t => t.Id == _interceptThreatId.Value && t.Alive);
                    if (threat == null)
                    {
                        _interceptAircraftId = null;
                        _interceptThreatId = null;
                    }
                    else
                    {
                        Vec2 fighterPos = Vec2.FromHeadingDeg(ac.BearingDeg) * Math.Max(ac.DistanceNm, 0.0);
                        Vec2 toThreat = threat.PositionNm - fighterPos;
                        double distToThreat = toThreat.Length;
                        double speedMult = ac.Loadout == SortieLoadout.Cap ? 2.0 : 1.0;
                        double stepNm = (Math.Max(spec.CruiseSpeedKnots, 520.0) * speedMult / 3600.0) * dt;
                        if (distToThreat <= 10.0 || distToThreat - stepNm <= 10.0)
                        {
                            Vec2 closePos = distToThreat <= 10.0 ? fighterPos : fighterPos + (toThreat * (stepNm / distToThreat));
                            nextDist = closePos.Length;
                            nextBrg = Vec2.NormalizeDeg(Math.Atan2(closePos.X, -closePos.Y) * (180.0 / Math.PI));
                            _aircraft[i] = ac with { FuelMinutes = fuel, Status = status, BearingDeg = nextBrg, DistanceNm = nextDist, EmergencyTimerSec = emT };
                            ResolveCapKill(_aircraft[i], closePos, threat);
                            continue;
                        }
                        Vec2 moved = fighterPos + (toThreat * (stepNm / distToThreat));
                        nextDist = moved.Length;
                        nextBrg = Vec2.NormalizeDeg(Math.Atan2(moved.X, -moved.Y) * (180.0 / Math.PI));
                    }
                }

                _aircraft[i] = ac with { FuelMinutes = fuel, Status = status, BearingDeg = nextBrg, DistanceNm = nextDist, EmergencyTimerSec = emT };
            }
            else if (ac.Status == AircraftStatus.FinalApproach)
            {
                double dist = ac.DistanceNm - (dt * 0.22);
                double alt = Math.Max(0.0, (dist / 2.4) * 680.0);
                double f = DifficultyNoise * (CaseMismatch ? 1.6 : 1.0) * (_weather.Night ? 1.2 : 1.0) * (_weather.VisibilityNm < 2.0 ? 1.3 : 1.0)
                    * (ac.Emergency == EmergencyKind.HydraulicFailure ? 1.6 : ac.Emergency == EmergencyKind.Damaged ? 1.3 : 1.0);
                double blend = Math.Min(1.0, dt * 1.15);
                double dGs = ac.LsoPitchCorrection * blend;
                double dLu = ac.LsoLineupCorrection * blend;
                double nextPitch = ac.LsoPitchCorrection - dGs;
                double nextLineup = ac.LsoLineupCorrection - dLu;
                if (Math.Abs(nextPitch) < 0.002) nextPitch = 0.0;
                if (Math.Abs(nextLineup) < 0.002) nextLineup = 0.0;
                double nextCallSec = Math.Max(0.0, ac.LsoCallActiveSec - dt);

                double gsErr = ac.GlideslopeError + dGs + (Math.Sin(_elapsedSeconds * 2.0 + ac.Id) * 0.05 * dt * f) - (_deckPitchDeg * 0.01 * dt * f);
                double luErr = ac.LineupError + dLu + (CrosswindKnots * 0.008 * dt * f) + (_deckRollDeg * 0.007 * dt * f);

                if (dist <= 0.0)
                {
                    ResolveTouchdown(i, ac, gsErr, luErr);
                }
                else
                {
                    if (nextCallSec <= 0.0)
                    {
                        _lastLsoCall = Math.Abs(gsErr) > 0.35
                            ? (gsErr > 0 ? $"{ac.Callsign}: ALTO — reduce." : $"{ac.Callsign}: ¡POWER! Bajo.")
                            : $"{ac.Callsign}: OK en senda ({dist:0.2} MN)";
                    }
                    _aircraft[i] = ac with
                    {
                        DistanceNm = dist,
                        AltitudeFeet = alt,
                        GlideslopeError = Math.Clamp(gsErr, -1.0, 1.0),
                        LineupError = Math.Clamp(luErr, -1.0, 1.0),
                        LsoPitchCorrection = nextPitch,
                        LsoLineupCorrection = nextLineup,
                        LsoCallActiveSec = nextCallSec
                    };
                }
            }
        }
    }

    private void ResolveTouchdown(int idx, CarrierAircraft ac, double gsErr, double luErr)
    {
        if (RecoveryDeckBlocked)
        {
            _aircraft[idx] = ac with { Status = AircraftStatus.MarshalStack, DistanceNm = 4.0, AltitudeFeet = 2000.0, LastGrade = LsoGrade.WaveOff };
            _waveOffsCount++;
            AddLso(ac, LsoGrade.WaveOff, null, gsErr, luErr);
            _lastLsoCall = $"{ac.Callsign}: WAVE OFF — cubierta bloqueada.";
            EmitAudio(CarrierAudioEvent.WaveOffAlert);
            AddLog(_lastLsoCall);
            return;
        }

        double absGs = Math.Abs(gsErr);
        double absLu = Math.Abs(luErr);
        bool badWod = WindOverDeckKnots < 18.0 || Math.Abs(CrosswindKnots) > 15.0;

        if (gsErr < -0.65)
        {
            _aircraft[idx] = ac with { Status = AircraftStatus.Lost, LastGrade = LsoGrade.RampStrike, Emergency = EmergencyKind.None };
            _aircraftLost++;
            _deckFireActive = true;
            AddLso(ac, LsoGrade.RampStrike, null, gsErr, luErr);
            _lastLsoCall = $"{ac.Callsign}: ¡RAMP STRIKE! Impacto en la popa.";
            EmitAudio(CarrierAudioEvent.DeckFireAlarm);
            AddLog(_lastLsoCall);
            return;
        }

        if (absGs > 0.65 || absLu > 0.65 || badWod)
        {
            AddLso(ac, LsoGrade.Bolter, null, gsErr, luErr);
            _aircraft[idx] = ac with { Status = AircraftStatus.MarshalStack, DistanceNm = 3.6, AltitudeFeet = 1600.0, LastGrade = LsoGrade.Bolter };
            _boltersCount++;
            _lastLsoCall = $"{ac.Callsign}: ¡BOLTER! Motor al aire.";
            EmitAudio(CarrierAudioEvent.BolterAlert);
            AddLog(_lastLsoCall);
            return;
        }

        int wire = gsErr < -0.22 ? 1 : gsErr < 0.08 ? 2 : gsErr < 0.28 ? 3 : 4;
        if (wire > _carrierSpec.ArrestorWireCount) wire = _carrierSpec.ArrestorWireCount;

        LsoGrade grade = wire == 3 && absLu < 0.25 ? LsoGrade.Ok3Wire
            : absGs < 0.30 ? LsoGrade.Ok
            : absGs < 0.45 ? LsoGrade.Fair
            : absGs < 0.55 ? LsoGrade.NoGrade
            : LsoGrade.Cut;
        AddLso(ac, grade, wire, gsErr, luErr);
        if (CurrentCycle?.Type == CycleType.Recovery) _onTimeOps++;
        if (ac.Role is AircraftRole.AswHelo or AircraftRole.UtilityHelo) _sarSorties++;

        if (grade == LsoGrade.Ok3Wire) _perfect3Wires++;
        _recoveriesCompleted++;
        _lastWireCaught = wire;
        _lastWireAgeSec = 0.0;
        EmitAudio(CarrierAudioEvent.ArrestorTrap);
        _lastLsoCall = $"{ac.Callsign}: {(grade == LsoGrade.Ok3Wire ? "OK 3-WIRE!" : $"{grade} · Cable #{wire}")}";
        AddLog(_lastLsoCall);
        _aircraft[idx] = ac with
        {
            Status = AircraftStatus.ArrestedRollout,
            DeckTimerSec = 5.0,
            DistanceNm = 0.0,
            AltitudeFeet = 0.0,
            LastGrade = grade,
            CaughtWire = wire,
            LsoPitchCorrection = 0.0,
            LsoLineupCorrection = 0.0,
            LsoCallActiveSec = 0.0,
            Emergency = EmergencyKind.None,
            EmergencyTimerSec = 0.0,
            FuelMinutes = CarrierCatalog.GetAircraftType(ac.Role).FuelMinutesMax
        };
    }

    private void UpdateThreats(double dt)
    {
        if (_mission != null && (_mission.RequiredThreatKills > 0 || _mission.RequiredSubKills > 0))
        {
            _threatSpawnTimer -= dt;
            if (_threatSpawnTimer <= 0.0 && _threats.Count(t => t.Alive) < 2)
            {
                _threatSpawnTimer = ThreatInterval * (JammingActive ? 1.35 : 1.0);
                double brg = _rng.Next(360);
                double roll = _emRng.NextDouble();
                bool sub = _mission.RequiredSubKills > 0 ? roll < 0.5 : false;
                bool missile = !sub && roll < (_mission.Kind == MissionKind.AntiSurface ? 0.85 : 0.5);
                string kind = sub ? "Submarino" : missile ? "Misil antibuque" : "Caza hostil";
                double range = sub ? 24.0 : 65.0;
                double speed = (sub ? 18.0 : missile ? 620.0 : 450.0) * ThreatSpeedMult;
                var pos = Vec2.FromHeadingDeg(brg) * range;
                int id = _nextId++;
                _threats.Add(new ThreatContact(id, $"T-{id}", kind, pos, Vec2.NormalizeDeg(brg + 180.0), speed, true));
                EmitAudio(CarrierAudioEvent.CombatAlert);
                AddLog($"¡ALERTA CIC! {kind} a {pos.Length:0} MN marcación {brg:000}°.");
            }
        }

        for (int i = 0; i < _threats.Count; i++)
        {
            var t = _threats[i];
            if (!t.Alive) continue;
            Vec2 next = t.PositionNm + (Vec2.FromHeadingDeg(t.HeadingDeg) * ((t.SpeedKnots / 3600.0) * dt));
            _threats[i] = t with { PositionNm = next };
            bool isSub = t.Kind == "Submarino";
            if (next.Length <= (isSub ? 3.5 : 2.5))
            {
                _threats[i] = t with { Alive = false };
                _shipHits++;
                _hullIntegrityPercent = Math.Max(0.0, _hullIntegrityPercent - 25.0);
                if (_interceptThreatId == t.Id)
                {
                    _interceptAircraftId = null;
                    _interceptThreatId = null;
                }
                int dmgCat = _catapults.FindIndex(c => c.Available);
                if (dmgCat < 0 && _catapults.Count > 0) dmgCat = 0;
                if (dmgCat >= 0)
                {
                    var dc = _catapults[dmgCat];
                    _catapults[dmgCat] = dc with { Available = false, ReloadRemainingSec = Math.Max(dc.ReloadRemainingSec, 25.0) };
                    AddLog($"¡Catapulta C{dc.Number} inoperativa por daño ({_catapults[dmgCat].ReloadRemainingSec:0}s)!");
                }
                if (isSub)
                {
                    _speedFactor = Math.Max(0.5, _speedFactor - 0.15);
                    _targetShipSpeedKnots = Math.Min(_targetShipSpeedKnots, _carrierSpec.MaxSpeedKnots * _speedFactor);
                    EmitAudio(CarrierAudioEvent.CombatAlert);
                    AddLog($"¡Torpedo impacta el casco ({t.Designator})! Casco {_hullIntegrityPercent:0}% · Vel máx {(_carrierSpec.MaxSpeedKnots * _speedFactor):0} kt.");
                }
                else
                {
                    _deckFireActive = true;
                    EmitAudio(CarrierAudioEvent.DeckFireAlarm);
                    AddLog($"¡Impacto enemigo en perímetro ({t.Designator})! Casco {_hullIntegrityPercent:0}% · Incendio en cubierta.");
                }
            }
        }
    }

    private void CheckOutcome()
    {
        if (_mission == null) return;
        if (_shipHits >= 3)
        {
            _outcome = CarrierOutcome.Derrota;
            _endReason = "El portaaviones sufrió 3 impactos: abandono del buque.";
            EmitAudio(CarrierAudioEvent.MissionLost);
            return;
        }
        if (_aircraftLost >= 3)
        {
            _outcome = CarrierOutcome.Derrota;
            _endReason = "Pérdidas aéreas excesivas (3 aeronaves perdidas).";
            EmitAudio(CarrierAudioEvent.MissionLost);
            return;
        }
        if (_mission.TimeLimitSeconds > 0 && _elapsedSeconds >= _mission.TimeLimitSeconds)
        {
            _outcome = CarrierOutcome.Derrota;
            _endReason = "Tiempo límite de la operación agotado.";
            EmitAudio(CarrierAudioEvent.MissionLost);
            return;
        }

        bool launchOk = _launchesCompleted >= _mission.RequiredLaunches;
        bool recOk = _recoveriesCompleted >= _mission.RequiredRecoveries;
        bool killsOk = _threatsDestroyed >= _mission.RequiredThreatKills;
        bool fireOk = !_deckFireActive;
        bool extraOk = _refuels >= _mission.RequiredRefuels && _strikeLaunches >= _mission.RequiredStrikeLaunches
            && _subKills >= _mission.RequiredSubKills && _sarSorties >= _mission.RequiredSarSorties;
        if (launchOk && recOk && killsOk && fireOk && extraOk)
        {
            _outcome = CarrierOutcome.Victoria;
            _endReason = $"Operación completada: {_mission.Title}";
            EmitAudio(CarrierAudioEvent.MissionWon);
        }
    }

    private void SeedAirWing()
    {
        var fighter = CarrierCatalog.FighterRoleFor(_carrierSpec.Id);
        var strike = CarrierCatalog.StrikeRoleFor(_carrierSpec.Id);
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 11", fighter, AircraftStatus.DeckParked, null, 28, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 12", fighter, AircraftStatus.Hangar, null, 28, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "GHOST 21", strike, AircraftStatus.Hangar, null, 32, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "HAWK 01", AircraftRole.Awacs, AircraftStatus.Airborne, null, 35, 18, 45, 22000, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "SHELL 05", AircraftRole.Tanker, AircraftStatus.Airborne, null, 48, 12, 190, 14000, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 14", fighter, AircraftStatus.MarshalStack, null, 11.5, 4.5, 180, 2200, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 15", fighter, AircraftStatus.MarshalStack, null, 9.2, 5.2, 210, 3200, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "HELIX 4", AircraftRole.AswHelo, AircraftStatus.Hangar, null, 38, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "GHOST 22", strike, AircraftStatus.Hangar, null, 32, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "RESCUE 8", AircraftRole.UtilityHelo, AircraftStatus.Hangar, null, 40, 0, 0, 0, 0, 0, 0, null, null));

        if (_carrierSpec.Id is CarrierClassId.NimitzCvn68 or CarrierClassId.FordCvn78)
        {
            _aircraft.Add(new CarrierAircraft(_nextId++, "BANSHEE 31", AircraftRole.FighterTwin, AircraftStatus.Hangar, null, 29, 0, 0, 0, 0, 0, 0, null, null));
            _aircraft.Add(new CarrierAircraft(_nextId++, "JAMMER 6", AircraftRole.ElectronicWarfare, AircraftStatus.Hangar, null, 30, 0, 0, 0, 0, 0, 0, null, null));
            _aircraft.Add(new CarrierAircraft(_nextId++, "GREYHOUND 7", AircraftRole.CargoCod, AircraftStatus.Hangar, null, 240, 0, 0, 0, 0, 0, 0, null, null));
            if (_carrierSpec.Id == CarrierClassId.FordCvn78)
                _aircraft.Add(new CarrierAircraft(_nextId++, "GHOST 23", strike, AircraftStatus.Hangar, null, 32, 0, 0, 0, 0, 0, 0, null, null));
        }
        else if (_carrierSpec.Id == CarrierClassId.CharlesDeGaulleR91)
        {
            _aircraft.Add(new CarrierAircraft(_nextId++, "GREYHOUND 7", AircraftRole.CargoCod, AircraftStatus.Hangar, null, 240, 0, 0, 0, 0, 0, 0, null, null));
        }
        else if (_carrierSpec.Id == CarrierClassId.LiaoningCv16)
        {
            _aircraft.Add(new CarrierAircraft(_nextId++, "FULCRUM 31", AircraftRole.StobarLight, AircraftStatus.Hangar, null, 25, 0, 0, 0, 0, 0, 0, null, null));
        }
    }

    public string FormatClock(double? hours = null)
    {
        double h = ((hours ?? _clockHours) % 24.0 + 24.0) % 24.0;
        int hh = (int)Math.Floor(h);
        int mm = (int)Math.Floor((h - hh) * 60.0);
        return $"{hh:00}:{mm:00}";
    }

    public string GetScheduleSummary()
    {
        var cur = CurrentCycle;
        var next = NextCycle;
        string curTxt = cur == null ? "Descanso / transición" : $"#{cur.Index + 1} {(cur.Type == CycleType.Launch ? "LANZAMIENTO" : "RECUPERACIÓN")} ({FormatClock(cur.StartHour)}-{FormatClock(cur.EndHour)}, Charlie {FormatClock(cur.CharlieHour)})";
        string nextTxt = next == null ? "-" : $"{(next.Type == CycleType.Launch ? "LANZAMIENTO" : "RECUPERACIÓN")} a las {FormatClock(next.StartHour)}";
        return $"Hora {FormatClock()} · Actual: {curTxt} · Siguiente: {nextTxt}";
    }

    public string GetLsoSummary()
    {
        if (_lsoLog.Count == 0) return "LSO: sin aterrizajes registrados todavía.";
        string recent = string.Join(", ", _lsoLog.TakeLast(5).Select(e => $"{e.Callsign}:{e.Grade}{(e.Wire.HasValue ? $"#{e.Wire}" : "")}"));
        return $"LSO prom {LsoAverage:0.00}/5.0 ({_lsoLog.Count} pases) · Últimos: {recent}";
    }

    public CarrierSnapshot GetSnapshot()
    {
        var audioCopy = _audioEvents.ToArray();
        _audioEvents.Clear();
        return new CarrierSnapshot(
            _mode, _outcome, _carrierSpec, _mission, _caseMode, _elapsedSeconds, _timeScale, _paused,
            _shipHeadingDeg, _targetShipHeadingDeg, _shipSpeedKnots, _targetShipSpeedKnots,
            _ambientWindDeg, _ambientWindKnots, WindOverDeckKnots, CrosswindKnots,
            _deckPitchDeg, _deckFireActive, RecoveryDeckBlocked, _samCooldownSec <= 0.0, _samCooldownSec,
            AwacsBonusRangeNm, _launchesCompleted, _recoveriesCompleted, _perfect3Wires,
            _boltersCount, _waveOffsCount, _threatsDestroyed,
            _catapults.ToArray(), _aircraft.ToArray(), _threats.ToArray(),
            _log.ToArray(), audioCopy, _lastLsoCall, BuildObjectiveStatus(),
            new CarrierExtras(_difficulty, _weather, _clockHours, RequiredCase, CurrentCycle, NextCycle, _deckRollDeg, _shipHits, _subKills, _refuels, _onTimeOps, LsoAverage, _lsoLog.ToArray(),
                _lastLaunchCatapult, _lastLaunchAgeSec, JammingActive, _strikeLaunches, _sarSorties, _aswCooldownSec, _schedule.ToArray(), GetRecommendedAction(),
                _lastWireCaught, _lastWireAgeSec, _projectiles.ToArray(), _hullIntegrityPercent, _interceptAircraftId, _interceptThreatId));
    }

    public CarrierSummary GetSummary()
    {
        int score = (_launchesCompleted * 150) + (_recoveriesCompleted * 300) + (_perfect3Wires * 250) + (_threatsDestroyed * 400) - (_boltersCount * 100) - (_aircraftLost * 500) + (_onTimeOps * 50) - (_shipHits * 300);
        return new CarrierSummary(
            _outcome, _outcome == CarrierOutcome.Victoria ? "OPERACIÓN COMPLETADA" : "MISIÓN FALLIDA",
            string.IsNullOrEmpty(_endReason) ? BuildObjectiveStatus() : _endReason,
            _carrierSpec.Name, _elapsedSeconds, _launchesCompleted, _recoveriesCompleted,
            _perfect3Wires, _boltersCount, _threatsDestroyed, _aircraftLost, Math.Max(0, score), LsoAverage);
    }

    private string BuildObjectiveStatus() =>
        _mission == null
            ? $"Libre · Lanz:{_launchesCompleted} Recup:{_recoveriesCompleted} 3-Wire:{_perfect3Wires}"
            : $"L:{_launchesCompleted}/{_mission.RequiredLaunches} R:{_recoveriesCompleted}/{_mission.RequiredRecoveries} A:{_threatsDestroyed}/{_mission.RequiredThreatKills}"
              + (_mission.RequiredRefuels > 0 ? $" Rep:{_refuels}/{_mission.RequiredRefuels}" : "")
              + (_mission.RequiredStrikeLaunches > 0 ? $" Atq:{_strikeLaunches}/{_mission.RequiredStrikeLaunches}" : "")
              + (_mission.RequiredSubKills > 0 ? $" Sub:{_subKills}/{_mission.RequiredSubKills}" : "")
              + (_mission.RequiredSarSorties > 0 ? $" SAR:{_sarSorties}/{_mission.RequiredSarSorties}" : "");

    private void AddLog(string msg)
    {
        _log.Add($"[{(int)_elapsedSeconds / 60:00}:{(int)_elapsedSeconds % 60:00}] {msg}");
        if (_log.Count > 50) _log.RemoveAt(0);
    }

    private void EmitAudio(CarrierAudioEvent evt) => _audioEvents.Add(evt);

    // Helpers internos para pruebas unitarias
    internal void DebugSetShipHeadingAndSpeed(double hdg, double spd)
    {
        _shipHeadingDeg = _targetShipHeadingDeg = Vec2.NormalizeDeg(hdg);
        _shipSpeedKnots = _targetShipSpeedKnots = spd;
    }
    internal void DebugAddThreat(ThreatContact t) => _threats.Add(t);
    internal void DebugSetDeckFire(bool active) => _deckFireActive = active;
    internal void DebugForceFinalApproach(int aircraftId, double gsErr, double luErr)
    {
        int idx = _aircraft.FindIndex(a => a.Id == aircraftId);
        if (idx >= 0) _aircraft[idx] = _aircraft[idx] with { Status = AircraftStatus.FinalApproach, DistanceNm = 0.05, GlideslopeError = gsErr, LineupError = luErr };
    }
}
