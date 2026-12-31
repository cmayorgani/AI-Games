namespace CarrierOps.Simulation;

public sealed class CarrierSession
{
    public const double FixedDt = 0.2;
    public const double MinSafeWodKnots = 22.0;

    private readonly Random _rng;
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
        int seed = 1986)
    {
        _rng = new Random(seed);
        _mission = mission;
        _mode = mission?.Mode ?? mode;
        _carrierSpec = CarrierCatalog.GetCarrier(mission?.DefaultCarrier ?? carrierId);
        _caseMode = mission?.CaseMode ?? CaseProcedure.CaseI;
        _ambientWindDeg = mission?.AmbientWindDeg ?? 15.0;
        _ambientWindKnots = mission?.AmbientWindKnots ?? 16.0;
        _seaPitchAmpDeg = mission?.SeaPitchAmplitudeDeg ?? 1.2;
        _deckFireActive = mission?.SpawnFireEvent ?? false;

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

    public int AwacsBonusRangeNm => _aircraft.Any(a => a.Role == AircraftRole.Awacs && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack) ? 75 : 0;

    public void SetPaused(bool paused) => _paused = paused;
    public void SetTimeScale(double scale) => _timeScale = Math.Clamp(scale, 1.0, 8.0);
    public void SetTargetHeading(double deg) => _targetShipHeadingDeg = Vec2.NormalizeDeg(deg);
    public void SetTargetSpeed(double kt) => _targetShipSpeedKnots = Math.Clamp(kt, 0.0, _carrierSpec.MaxSpeedKnots);

    public void TurnIntoWind()
    {
        _targetShipHeadingDeg = Vec2.NormalizeDeg(_ambientWindDeg);
        _targetShipSpeedKnots = Math.Min(_carrierSpec.MaxSpeedKnots, Math.Max(22.0, 30.0 - _ambientWindKnots));
        AddLog($"Timón a proa al viento: rumbo {_targetShipHeadingDeg:000}°, velocidad {_targetShipSpeedKnots:0} kt.");
    }

    public CarrierCommandResult MoveHangarToDeck(int? aircraftId = null)
    {
        int idx = aircraftId.HasValue
            ? _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status == AircraftStatus.Hangar)
            : _aircraft.FindIndex(a => a.Status == AircraftStatus.Hangar);
        if (idx < 0) return new CarrierCommandResult(false, "No hay aeronave disponible en hangar.");

        var ac = _aircraft[idx];
        _aircraft[idx] = ac with { Status = AircraftStatus.DeckParked, FuelMinutes = CarrierCatalog.GetAircraftType(ac.Role).FuelMinutesMax };
        string msg = $"{ac.Callsign} subido a cubierta listo y repostado.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult StageOnCatapult(int? aircraftId = null, int? catNumber = null)
    {
        int idx = aircraftId.HasValue
            ? _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status == AircraftStatus.DeckParked)
            : _aircraft.FindIndex(a => a.Status == AircraftStatus.DeckParked);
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
        _launchesCompleted++;
        EmitAudio(CarrierAudioEvent.CatapultLaunch);
        string msg = $"¡LAUNCH CAT {cIdx + 1}! {ac.Callsign} en el aire.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult ClearToLand(int? aircraftId = null)
    {
        int idx = aircraftId.HasValue
            ? _aircraft.FindIndex(a => a.Id == aircraftId.Value && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel)
            : _aircraft.FindIndex(a => a.Status is AircraftStatus.BingoFuel or AircraftStatus.MarshalStack or AircraftStatus.Airborne);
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
            GlideslopeError = (_rng.NextDouble() - 0.5) * 0.45,
            LineupError = (_rng.NextDouble() - 0.5) * 0.35
        };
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

        var ac = _aircraft[bingoIdx];
        double maxFuel = CarrierCatalog.GetAircraftType(ac.Role).FuelMinutesMax;
        _aircraft[bingoIdx] = ac with { FuelMinutes = maxFuel, Status = ac.Status == AircraftStatus.BingoFuel ? AircraftStatus.MarshalStack : ac.Status };
        string msg = $"MQ-25 reabasteció a {ac.Callsign} al 100%.";
        AddLog(msg);
        return new CarrierCommandResult(true, msg);
    }

    public CarrierCommandResult FirePointDefense()
    {
        if (_samCooldownSec > 0.0) return new CarrierCommandResult(false, $"Defensa SAM/CIWS recargando ({_samCooldownSec:0}s).");
        var threat = _threats.Where(t => t.Alive).OrderBy(t => t.PositionNm.Length).FirstOrDefault();
        if (threat == null) return new CarrierCommandResult(false, "Sin amenazas activas en el CIC.");

        _samCooldownSec = 8.0;
        EmitAudio(CarrierAudioEvent.SamLaunch);
        int ti = _threats.FindIndex(t => t.Id == threat.Id);
        if (ti >= 0)
        {
            _threats[ti] = threat with { Alive = false };
            _threatsDestroyed++;
            EmitAudio(CarrierAudioEvent.ThreatDestroyed);
            string msg = $"¡IMPACTO SAM/CIWS! Amenaza {threat.Designator} destruida.";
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
                _aircraft[i] = t <= 0 ? ac with { Status = AircraftStatus.DeckParked, DeckTimerSec = 0.0 } : ac with { DeckTimerSec = t };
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
                    AddLog($"¡MAYDAY! {ac.Callsign} se quedó sin combustible.");
                    continue;
                }
                double nextBrg = Vec2.NormalizeDeg(ac.BearingDeg + (dt * 4.0));
                _aircraft[i] = ac with { FuelMinutes = fuel, Status = status, BearingDeg = nextBrg };
            }
            else if (ac.Status == AircraftStatus.FinalApproach)
            {
                double dist = ac.DistanceNm - (dt * 0.22);
                double alt = Math.Max(0.0, (dist / 2.4) * 680.0);
                double gsErr = ac.GlideslopeError + (Math.Sin(_elapsedSeconds * 2.0 + ac.Id) * 0.05 * dt) - (_deckPitchDeg * 0.01 * dt);
                double luErr = ac.LineupError + (CrosswindKnots * 0.008 * dt);

                if (dist <= 0.0)
                {
                    ResolveTouchdown(i, ac, gsErr, luErr);
                }
                else
                {
                    _lastLsoCall = Math.Abs(gsErr) > 0.35
                        ? (gsErr > 0 ? $"{ac.Callsign}: ALTO — reduce." : $"{ac.Callsign}: ¡POWER! Bajo.")
                        : $"{ac.Callsign}: OK en senda ({dist:0.2} MN)";
                    _aircraft[i] = ac with { DistanceNm = dist, AltitudeFeet = alt, GlideslopeError = Math.Clamp(gsErr, -1.0, 1.0), LineupError = Math.Clamp(luErr, -1.0, 1.0) };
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
            _lastLsoCall = $"{ac.Callsign}: WAVE OFF — cubierta bloqueada.";
            EmitAudio(CarrierAudioEvent.WaveOffAlert);
            AddLog(_lastLsoCall);
            return;
        }

        double absGs = Math.Abs(gsErr);
        double absLu = Math.Abs(luErr);
        bool badWod = WindOverDeckKnots < 18.0 || Math.Abs(CrosswindKnots) > 15.0;

        if (absGs > 0.65 || absLu > 0.65 || badWod)
        {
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
            : LsoGrade.NoGrade;

        if (grade == LsoGrade.Ok3Wire) _perfect3Wires++;
        _recoveriesCompleted++;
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
            FuelMinutes = CarrierCatalog.GetAircraftType(ac.Role).FuelMinutesMax
        };
    }

    private void UpdateThreats(double dt)
    {
        if (_mission != null && _mission.RequiredThreatKills > 0)
        {
            _threatSpawnTimer -= dt;
            if (_threatSpawnTimer <= 0.0 && _threats.Count(t => t.Alive) < 2)
            {
                _threatSpawnTimer = 38.0;
                double brg = _rng.Next(360);
                var pos = Vec2.FromHeadingDeg(brg) * 65.0;
                _threats.Add(new ThreatContact(_nextId++, $"T-{_nextId}", "Misil / Caza Hostil", pos, Vec2.NormalizeDeg(brg + 180.0), 420.0, true));
                EmitAudio(CarrierAudioEvent.CombatAlert);
                AddLog($"¡ALERTA CIC! Contacto hostil a {pos.Length:0} MN marcación {brg:000}°.");
            }
        }

        for (int i = 0; i < _threats.Count; i++)
        {
            var t = _threats[i];
            if (!t.Alive) continue;
            Vec2 next = t.PositionNm + (Vec2.FromHeadingDeg(t.HeadingDeg) * ((t.SpeedKnots / 3600.0) * dt));
            _threats[i] = t with { PositionNm = next };
            if (next.Length <= 2.5)
            {
                _threats[i] = t with { Alive = false };
                _deckFireActive = true;
                EmitAudio(CarrierAudioEvent.DeckFireAlarm);
                AddLog($"¡Impacto enemigo en perímetro ({t.Designator})! Incendio en cubierta.");
            }
        }
    }

    private void CheckOutcome()
    {
        if (_mission == null) return;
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
        if (launchOk && recOk && killsOk && fireOk)
        {
            _outcome = CarrierOutcome.Victoria;
            _endReason = $"Operación completada: {_mission.Title}";
            EmitAudio(CarrierAudioEvent.MissionWon);
        }
    }

    private void SeedAirWing()
    {
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 11", AircraftRole.FighterCap, AircraftStatus.DeckParked, null, 28, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 12", AircraftRole.FighterCap, AircraftStatus.Hangar, null, 28, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "GHOST 21", AircraftRole.StealthStrike, AircraftStatus.Hangar, null, 32, 0, 0, 0, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "HAWK 01", AircraftRole.Awacs, AircraftStatus.Airborne, null, 35, 18, 45, 22000, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "SHELL 05", AircraftRole.Tanker, AircraftStatus.Airborne, null, 48, 12, 190, 14000, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 14", AircraftRole.FighterCap, AircraftStatus.MarshalStack, null, 11.5, 4.5, 180, 2200, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "VIPER 15", AircraftRole.FighterCap, AircraftStatus.MarshalStack, null, 9.2, 5.2, 210, 3200, 0, 0, 0, null, null));
        _aircraft.Add(new CarrierAircraft(_nextId++, "HELIX 4", AircraftRole.AswHelo, AircraftStatus.Hangar, null, 38, 0, 0, 0, 0, 0, 0, null, null));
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
            _log.ToArray(), audioCopy, _lastLsoCall, BuildObjectiveStatus());
    }

    public CarrierSummary GetSummary()
    {
        int score = (_launchesCompleted * 150) + (_recoveriesCompleted * 300) + (_perfect3Wires * 250) + (_threatsDestroyed * 400) - (_boltersCount * 100) - (_aircraftLost * 500);
        return new CarrierSummary(
            _outcome, _outcome == CarrierOutcome.Victoria ? "OPERACIÓN COMPLETADA" : "MISIÓN FALLIDA",
            string.IsNullOrEmpty(_endReason) ? BuildObjectiveStatus() : _endReason,
            _carrierSpec.Name, _elapsedSeconds, _launchesCompleted, _recoveriesCompleted,
            _perfect3Wires, _boltersCount, _threatsDestroyed, _aircraftLost, Math.Max(0, score));
    }

    private string BuildObjectiveStatus() =>
        _mission == null
            ? $"Libre · Lanz:{_launchesCompleted} Recup:{_recoveriesCompleted} 3-Wire:{_perfect3Wires}"
            : $"L:{_launchesCompleted}/{_mission.RequiredLaunches} R:{_recoveriesCompleted}/{_mission.RequiredRecoveries} A:{_threatsDestroyed}/{_mission.RequiredThreatKills}";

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
