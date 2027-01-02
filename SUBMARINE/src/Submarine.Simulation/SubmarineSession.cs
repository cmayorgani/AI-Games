namespace Submarine.Simulation;

public sealed class SubmarineSession
{
    public const double FixedDt = 0.1;
    public const double KnotsToMps = 0.514444;
    public const double PeriscopeMaxDepthMeters = 18.0;
    public const double ActivePingCooldownSeconds = 12.0;
    public const double TubeReloadSeconds = 18.0;
    public const double TorpedoHitRadiusMeters = 85.0;
    public const double MineHitRadiusMeters = 95.0;
    public const double IcebergHitRadiusMeters = 130.0;
    public const double WaypointRadiusMeters = 420.0;

    private readonly Random _rng;
    private readonly SubGameMode _mode;
    private readonly RealismLevel _realism;
    private readonly SubmarineClassSpec _subSpec;
    private readonly TheaterSpec _theater;
    private readonly MissionSpec? _mission;

    private readonly List<ContactState> _contacts = new();
    private readonly List<TorpedoEntity> _torpedoes = new();
    private readonly List<DecoyEntity> _decoys = new();
    private readonly List<DepthChargeEntity> _depthCharges = new();
    private readonly List<WaterfallTrace> _waterfall = new();
    private readonly List<LogEntry> _log = new();
    private readonly List<SubAudioEvent> _audioEvents = new();
    private readonly List<TorpedoTubeState> _tubes = new();

    private int _nextId = 1;
    private double _elapsedSeconds;
    private double _accumulator;
    private double _timeScale = 1.0;
    private bool _paused;
    private SessionOutcome _outcome = SessionOutcome.EnCurso;
    private string _endReason = "";
    private bool _crashDiving;

    private PlayerSubState _player;
    private double _waterfallSampleTimer;
    private double _hullCreakTimer;
    private int _damageHitCount;

    private int _enemyKills;
    private int _neutralsSunk;
    private int _torpedoesFired;
    private int _torpedoesHit;
    private int _decoysDeployed;
    private int _pingsEmitted;

    public SubmarineSession(
        SubClassId classId = SubClassId.TypeViiC,
        TheaterId theaterId = TheaterId.GiukGap,
        SubGameMode mode = SubGameMode.PatrullaLibre,
        RealismLevel realism = RealismLevel.SimulacionRealista,
        MissionSpec? mission = null,
        int seed = 1943)
    {
        _rng = new Random(seed);
        _mission = mission;
        _mode = mission?.Mode ?? mode;
        _realism = realism;
        _subSpec = SubCatalog.GetClass(mission?.DefaultClass ?? classId);
        _theater = SubCatalog.GetTheater(mission?.Theater ?? theaterId);

        for (int i = 1; i <= _subSpec.TubeCount; i++)
        {
            _tubes.Add(new TorpedoTubeState(i, Loaded: true, ReloadRemainingSeconds: 0.0, ActiveWireTorpedoId: null));
        }

        _player = new PlayerSubState(
            Position: Vec2.Zero,
            HeadingDeg: 0.0,
            TargetHeadingDeg: 0.0,
            DepthMeters: 32.0,
            TargetDepthMeters: 32.0,
            SpeedKnots: 6.0,
            Telegraph: TelegraphSpeed.UnTercio,
            SilentRunning: false,
            SnorkelUp: false,
            PeriscopeUp: false,
            IsCavitating: false,
            HullIntegrity: 100.0,
            FloodingPercent: 0.0,
            BilgePumpsActive: false,
            BatteryPercent: 100.0,
            OxygenPercent: 100.0,
            OwnNoiseDb: _subSpec.BaseNoiseDb,
            TorpedoesInReserve: _subSpec.TorpedoReserve,
            DecoysRemaining: _subSpec.DecoyReserve,
            Tubes: _tubes,
            ActivePingCooldown: 0.0,
            PeriscopeBearingDeg: 0.0);

        PopulateScenario();
        AddLog("PUENTE", $"{_subSpec.Name} en {_theater.Name}. Profundidad fondo: {_theater.SeabedDepthMeters:0} m. Termoclina: {_theater.ThermoclineTopMeters:0}–{_theater.ThermoclineBottomMeters:0} m.", false);
        if (_mission != null)
        {
            AddLog("ORDEN", _mission.PrimaryObjectiveText, false);
        }
    }

    public SubGameMode Mode => _mode;
    public RealismLevel Realism => _realism;
    public SubmarineClassSpec SubSpec => _subSpec;
    public TheaterSpec Theater => _theater;
    public MissionSpec? Mission => _mission;
    public PlayerSubState Player => _player;
    public SessionOutcome Outcome => _outcome;
    public double TimeScale => _timeScale;
    public bool Paused => _paused;
    public double ElapsedSeconds => _elapsedSeconds;
    public IReadOnlyList<ContactState> Contacts => _contacts;
    public IReadOnlyList<TorpedoEntity> Torpedoes => _torpedoes;
    public IReadOnlyList<DecoyEntity> Decoys => _decoys;

    public void SetPaused(bool paused) => _paused = paused;
    public void SetTimeScale(double scale) => _timeScale = Math.Clamp(scale, 1.0, 8.0);

    public void SetTargetHeading(double headingDeg)
    {
        _player = _player with { TargetHeadingDeg = Vec2.NormalizeDegrees(headingDeg) };
    }

    public void SetTargetDepth(double depthMeters)
    {
        double clamped = Math.Clamp(depthMeters, 0.0, _theater.SeabedDepthMeters + 25.0);
        _crashDiving = false;
        bool keepPeri = _player.PeriscopeUp && clamped <= PeriscopeMaxDepthMeters;
        bool keepSnorkel = _player.SnorkelUp && clamped <= PeriscopeMaxDepthMeters;
        _player = _player with { TargetDepthMeters = clamped, PeriscopeUp = keepPeri, SnorkelUp = keepSnorkel };
    }

    public void CrashDive()
    {
        double safe = Math.Min(_theater.SeabedDepthMeters - 20.0, _subSpec.TestDepthMeters * 0.75);
        _crashDiving = true;
        _player = _player with { TargetDepthMeters = Math.Max(30.0, safe), PeriscopeUp = false, SnorkelUp = false };
        EmitAudio(SubAudioEvent.DiveKlaxon);
        AddLog("PUENTE", $"¡ALARMA DE INMERSIÓN! Bajando rápido a {safe:0} m.", true);
    }

    public void SetTelegraph(TelegraphSpeed telegraph)
    {
        _player = _player with { Telegraph = telegraph };
    }

    public void ToggleSilentRunning()
    {
        bool next = !_player.SilentRunning;
        _player = _player with { SilentRunning = next };
        AddLog("PUENTE", next ? "Navegación silenciosa activada." : "Navegación silenciosa desactivada.", false);
    }

    public void SetPeriscope(bool up)
    {
        if (up && _player.DepthMeters > PeriscopeMaxDepthMeters + 2.0)
        {
            _player = _player with { TargetDepthMeters = 15.0, PeriscopeUp = true };
            AddLog("PERISCOPIO", "Subiendo a cota periscópica (15 m) para observación.", false);
            return;
        }
        _player = _player with { PeriscopeUp = up };
        AddLog("PERISCOPIO", up ? "Periscopio izado." : "Periscopio arriado.", false);
    }

    public void SetPeriscopeBearing(double deg)
    {
        _player = _player with { PeriscopeBearingDeg = Vec2.NormalizeDegrees(deg) };
    }

    public static AcousticSignature GetAcousticSignature(ContactState contact) => contact.Kind switch
    {
        ContactKind.Mercante => new AcousticSignature(4, Math.Clamp(60.0 + contact.SpeedKnots * 6.5, 55.0, 145.0), "Mercante"),
        ContactKind.Petrolero => new AcousticSignature(4, Math.Clamp(50.0 + contact.SpeedKnots * 5.8, 45.0, 130.0), "Petrolero"),
        ContactKind.Neutral => new AcousticSignature(4, Math.Clamp(55.0 + contact.SpeedKnots * 6.2, 50.0, 140.0), "Civil/Neutral"),
        ContactKind.FragataAsw => new AcousticSignature(5, Math.Clamp(150.0 + contact.SpeedKnots * 10.5, 140.0, 320.0), "Fragata ASW"),
        ContactKind.DestructorAsw => new AcousticSignature(5, Math.Clamp(170.0 + contact.SpeedKnots * 11.5, 160.0, 360.0), "Destructor ASW"),
        ContactKind.SubmarinoEnemigo => new AcousticSignature(7, Math.Clamp(45.0 + contact.SpeedKnots * 5.5, 40.0, 120.0), "Submarino"),
        ContactKind.HelicopterAsw => new AcousticSignature(4, 280.0, "Helicóptero ASW"),
        ContactKind.Mina => new AcousticSignature(0, 0.0, "Mina"),
        ContactKind.Tempano => new AcousticSignature(0, 0.0, "Témpano"),
        _ => new AcousticSignature(4, Math.Max(40.0, contact.SpeedKnots * 8.0), "Desconocido")
    };

    public SubCommandResult ToggleSnorkel()
    {
        if (_subSpec.IsNuclear)
        {
            return new SubCommandResult(false, "Los submarinos nucleares no requieren snorkel.");
        }
        if (!_player.SnorkelUp && _player.TargetDepthMeters > PeriscopeMaxDepthMeters)
        {
            return new SubCommandResult(false, "Sube a ≤ 18 m (cota periscópica) para izar el snorkel.");
        }
        bool next = !_player.SnorkelUp;
        _player = _player with { SnorkelUp = next };
        AddLog("INGENIERÍA", next ? "Snorkel izado: recargando batería y O₂ (+12 dB ruido)." : "Snorkel arriado.", false);
        return new SubCommandResult(true, next ? "Snorkel izado." : "Snorkel arriado.");
    }

    public void ToggleBilgePumps()
    {
        bool next = !_player.BilgePumpsActive;
        _player = _player with { BilgePumpsActive = next };
        AddLog("DAÑOS", next ? "Bombas de achique en marcha (+10 dB ruido)." : "Bombas de achique detenidas.", false);
    }

    public SubCommandResult StartDamageControl()
    {
        bool needsRepair = _player.BowIntegrity < 100.0
            || _player.ControlIntegrity < 100.0
            || _player.EngineIntegrity < 100.0
            || _player.FloodingPercent > 0.0;
        if (!needsRepair)
        {
            return new SubCommandResult(true, "Todos los compartimentos están al 100%.");
        }
        _player = _player with { DamageControlActive = true };
        AddLog("DAÑOS", "Equipo de control de daños desplegado: reparando compartimentos (+6 dB ruido).", false);
        return new SubCommandResult(true, "Control de daños activo (REPARAR).");
    }

    public SubCommandResult EmitActivePing()
    {
        if (_player.ActivePingCooldown > 0.0)
        {
            return new SubCommandResult(false, $"Sonar activo recargando ({_player.ActivePingCooldown:0.0}s).");
        }

        _pingsEmitted++;
        _player = _player with { ActivePingCooldown = ActivePingCooldownSeconds };
        EmitAudio(SubAudioEvent.SonarPing);
        AddLog("SONAR", "Pulso activo emitido (PING). Posición revelada temporalmente.", true);

        int detected = 0;
        for (int i = 0; i < _contacts.Count; i++)
        {
            var c = _contacts[i];
            if (!c.Alive) continue;
            double dist = _player.Position.DistanceTo(c.Position);
            if (dist <= 11000.0)
            {
                double bearing = _player.Position.BearingDegreesTo(c.Position);
                _contacts[i] = c with
                {
                    DetectedPassive = true,
                    LastBearingDeg = bearing,
                    TmaSolutionQuality = 1.0,
                    EstimatedPosition = c.Position,
                    EstimatedRangeMeters = dist,
                    EstimatedHeadingDeg = c.HeadingDeg,
                    EstimatedSpeedKnots = c.SpeedKnots,
                    IsAlerted = c.Allegiance == ContactAllegiance.Enemigo && dist <= 9000.0
                };
                _waterfall.Add(new WaterfallTrace(_elapsedSeconds, bearing, 1.0, c.Designator, IsTorpedoOrPing: true));
                detected++;
            }
        }

        if (detected > 0)
        {
            EmitAudio(SubAudioEvent.PingEcho);
            AddLog("SONAR", $"Eco confirmado: {detected} contacto(s) con solución TMA 100%.", false);
        }

        return new SubCommandResult(true, $"PING emitido ({detected} eco/s).");
    }

    public SubCommandResult FireTorpedo(int? tubeNumber = null, string? targetDesignator = null, double? manualBearingDeg = null)
    {
        int tubeIdx = -1;
        if (tubeNumber.HasValue)
        {
            int idx = tubeNumber.Value - 1;
            if (idx < 0 || idx >= _tubes.Count)
            {
                return new SubCommandResult(false, $"Tubo {tubeNumber.Value} inválido (1..{_tubes.Count}).");
            }
            if (!_tubes[idx].Loaded)
            {
                return new SubCommandResult(false, $"Tubo {tubeNumber.Value} recargando ({_tubes[idx].ReloadRemainingSeconds:0}s).");
            }
            tubeIdx = idx;
        }
        else
        {
            for (int i = 0; i < _tubes.Count; i++)
            {
                if (_tubes[i].Loaded)
                {
                    tubeIdx = i;
                    break;
                }
            }
        }

        if (tubeIdx < 0)
        {
            return new SubCommandResult(false, "Ningún tubo lanzatorpedos cargado.");
        }

        ContactState? target = null;
        if (!string.IsNullOrWhiteSpace(targetDesignator))
        {
            target = _contacts.FirstOrDefault(c => c.Alive && string.Equals(c.Designator, targetDesignator, StringComparison.OrdinalIgnoreCase));
        }

        double launchHeading = _player.HeadingDeg;
        double targetDepth = 8.0;
        if (manualBearingDeg.HasValue)
        {
            launchHeading = Vec2.NormalizeDegrees(manualBearingDeg.Value);
        }
        else if (target != null)
        {
            targetDepth = target.DepthMeters;
            if (target.TmaSolutionQuality >= 0.50)
            {
                // Cálculo de intercepción con ángulo de desvío
                double dist = _player.Position.DistanceTo(target.EstimatedPosition);
                double flightSec = dist / (_subSpec.TorpedoSpeedKnots * KnotsToMps);
                Vec2 predicted = target.EstimatedPosition + (Vec2.FromBearingDegrees(target.EstimatedHeadingDeg) * (target.EstimatedSpeedKnots * KnotsToMps * flightSec * 0.85));
                launchHeading = _player.Position.BearingDegreesTo(predicted);
            }
            else
            {
                launchHeading = target.LastBearingDeg;
            }
        }

        int torpId = _nextId++;
        bool isWire = _subSpec.TorpedoGuidance == TorpedoGuidance.FiloguiadoModerno;
        var torp = new TorpedoEntity(
            Id: torpId,
            FromPlayer: true,
            Guidance: _subSpec.TorpedoGuidance,
            Position: _player.Position + (Vec2.FromBearingDegrees(launchHeading) * 45.0),
            HeadingDeg: launchHeading,
            TargetHeadingDeg: launchHeading,
            DepthMeters: Math.Max(4.0, _player.DepthMeters),
            TargetDepthMeters: Math.Max(4.0, targetDepth),
            SpeedKnots: _subSpec.TorpedoSpeedKnots,
            DistanceTraveledMeters: 0.0,
            MaxRangeMeters: _subSpec.TorpedoRangeMeters,
            WireConnected: isWire,
            HomingActive: isWire,
            LockedContactId: target?.Id,
            LockedDecoyId: null,
            Alive: true);

        _torpedoes.Add(torp);
        _torpedoesFired++;

        bool hasReserve = _player.TorpedoesInReserve > 0;
        _tubes[tubeIdx] = new TorpedoTubeState(
            TubeIndex: tubeIdx + 1,
            Loaded: false,
            ReloadRemainingSeconds: hasReserve ? TubeReloadSeconds : 0.0,
            ActiveWireTorpedoId: isWire ? torpId : null);
        _player = _player with
        {
            TorpedoesInReserve = Math.Max(0, _player.TorpedoesInReserve - (hasReserve ? 1 : 0)),
            Tubes = _tubes.ToArray()
        };

        EmitAudio(SubAudioEvent.TorpedoLaunch);
        string wireNote = isWire ? " (filoguiado)" : " (tiro recto)";
        string msg = $"¡Tubo {tubeIdx + 1} fuego! T#{torpId} rumbo {launchHeading:000}°{wireNote}.";
        AddLog("ARMAS", msg, false);
        return new SubCommandResult(true, msg);
    }

    public SubCommandResult SteerWireTorpedo(int torpedoId, double newHeadingDeg, double? newDepthMeters = null)
    {
        int idx = _torpedoes.FindIndex(t => t.Id == torpedoId && t.Alive && t.FromPlayer);
        if (idx < 0)
        {
            return new SubCommandResult(false, $"Torpedo #{torpedoId} no activo.");
        }
        var t = _torpedoes[idx];
        if (!t.WireConnected)
        {
            return new SubCommandResult(false, $"Torpedo #{torpedoId} no tiene cable conectado.");
        }
        double h = Vec2.NormalizeDegrees(newHeadingDeg);
        double d = Math.Clamp(newDepthMeters ?? t.TargetDepthMeters, 4.0, _theater.SeabedDepthMeters);
        _torpedoes[idx] = t with { TargetHeadingDeg = h, TargetDepthMeters = d, LockedContactId = null };
        string msg = $"T#{torpedoId} corregido: rumbo {h:000}° prof {d:0}m.";
        AddLog("ARMAS", msg, false);
        return new SubCommandResult(true, msg);
    }

    public SubCommandResult DeployDecoy()
    {
        if (_player.DecoysRemaining <= 0)
        {
            return new SubCommandResult(false, "Sin señuelos acústicos disponibles.");
        }
        var decoy = new DecoyEntity(
            Id: _nextId++,
            Position: _player.Position,
            DepthMeters: Math.Max(15.0, _player.DepthMeters),
            NoiseDb: 138.0,
            LifeRemainingSeconds: 45.0);
        _decoys.Add(decoy);
        _decoysDeployed++;
        _player = _player with { DecoysRemaining = _player.DecoysRemaining - 1 };
        EmitAudio(SubAudioEvent.DecoyLaunch);
        AddLog("CONTRAMEDIDAS", "Señuelo acústico desplegado. ¡Cambia de rumbo!", false);
        return new SubCommandResult(true, "Señuelo lanzado.");
    }

    public SubCommandResult ExecuteTextCommand(string rawInput, string? selectedContactDesignator = null)
    {
        var res = SubCommandParser.Execute(rawInput, this, selectedContactDesignator);
        EmitAudio(res.Accepted ? SubAudioEvent.CommandOk : SubAudioEvent.CommandErr);
        return res;
    }

    public double GetCavitationThresholdKnots(double depthMeters) =>
        Math.Min(_subSpec.MaxSpeedKnots + 4.0, 8.5 + (depthMeters * 0.085));

    public double ComputePassiveSignalDb(
        Vec2 listenerPos, double listenerDepth,
        Vec2 sourcePos, double sourceDepth,
        double sourceNoiseDb)
    {
        double dist = Math.Max(50.0, listenerPos.DistanceTo(sourcePos));
        double pathLoss = 18.0 * Math.Log10(dist);
        bool crossesLayer =
            (listenerDepth < _theater.ThermoclineTopMeters && sourceDepth > _theater.ThermoclineBottomMeters) ||
            (sourceDepth < _theater.ThermoclineTopMeters && listenerDepth > _theater.ThermoclineBottomMeters);
        double thermoPenalty = crossesLayer ? _theater.ThermoclineAttenuationDb : 0.0;
        double sonarPenalty = 0.0;
        if (listenerPos.Equals(_player.Position))
        {
            double avgIntegrity = (_player.BowIntegrity + _player.ControlIntegrity) * 0.5;
            sonarPenalty = (100.0 - avgIntegrity) * 0.14;
        }
        return sourceNoiseDb - pathLoss - thermoPenalty - sonarPenalty - (_theater.AmbientNoiseDb * 0.35);
    }

    public void Update(double realSeconds)
    {
        if (_paused || _outcome != SessionOutcome.EnCurso || realSeconds <= 0.0)
        {
            return;
        }
        double clamped = Math.Min(realSeconds, 0.25);
        _accumulator += clamped * _timeScale;
        int guard = 0;
        while (_accumulator >= FixedDt && guard++ < 80)
        {
            _accumulator -= FixedDt;
            StepFixed(FixedDt);
            if (_outcome != SessionOutcome.EnCurso)
            {
                break;
            }
        }
    }

    public void StepFixed(double dt)
    {
        if (_outcome != SessionOutcome.EnCurso || dt <= 0.0)
        {
            return;
        }

        _elapsedSeconds += dt;
        UpdatePlayer(dt);
        UpdateTubes(dt);
        UpdateContactsAndSensors(dt);
        UpdateDecoys(dt);
        UpdateTorpedoes(dt);
        UpdateDepthCharges(dt);
        CheckMissionOutcome();
    }

    public SubmarineSnapshot GetSnapshot()
    {
        var audioCopy = _audioEvents.ToArray();
        _audioEvents.Clear();

        return new SubmarineSnapshot(
            Mode: _mode,
            Realism: _realism,
            Outcome: _outcome,
            SubSpec: _subSpec,
            Theater: _theater,
            Mission: _mission,
            ElapsedSeconds: _elapsedSeconds,
            TimeScale: _timeScale,
            Paused: _paused,
            Player: _player with { Tubes = _tubes.ToArray() },
            Contacts: _contacts.ToArray(),
            Torpedoes: _torpedoes.ToArray(),
            Decoys: _decoys.ToArray(),
            DepthCharges: _depthCharges.ToArray(),
            WaterfallTraces: _waterfall.ToArray(),
            Log: _log.ToArray(),
            AudioEvents: audioCopy,
            EnemyKills: _enemyKills,
            RequiredKills: _mission?.RequiredEnemyKills ?? 0,
            NeutralsSunk: _neutralsSunk,
            TorpedoesFired: _torpedoesFired,
            ObjectiveStatus: BuildObjectiveStatus());
    }

    public SubmarineSummary GetSummary()
    {
        int score = (_enemyKills * 500) + (_torpedoesHit * 200) - (_neutralsSunk * 1000) - (_pingsEmitted * 25);
        if (_outcome == SessionOutcome.Victoria)
        {
            score += 1000;
        }
        return new SubmarineSummary(
            Outcome: _outcome,
            Title: _outcome == SessionOutcome.Victoria ? "MISIÓN CUMPLIDA" : "SUBMARINO PERDIDO / FALLO",
            Reason: string.IsNullOrEmpty(_endReason) ? BuildObjectiveStatus() : _endReason,
            SubClassName: _subSpec.Name,
            TheaterName: _theater.Name,
            ElapsedSeconds: _elapsedSeconds,
            EnemyKills: _enemyKills,
            NeutralsSunk: _neutralsSunk,
            TorpedoesFired: _torpedoesFired,
            TorpedoesHit: _torpedoesHit,
            DecoysDeployed: _decoysDeployed,
            PingsEmitted: _pingsEmitted,
            FinalHullIntegrity: _player.HullIntegrity,
            Score: Math.Max(0, score));
    }

    private void UpdatePlayer(double dt)
    {
        double engineFactor = 0.55 + (0.45 * (_player.EngineIntegrity / 100.0));
        double controlFactor = 0.65 + (0.35 * (_player.ControlIntegrity / 100.0));
        double targetSpeed = _player.Telegraph switch
        {
            TelegraphSpeed.Alto => 0.0,
            TelegraphSpeed.UnTercio => _subSpec.MaxSpeedKnots * 0.28,
            TelegraphSpeed.DosTercios => _subSpec.MaxSpeedKnots * 0.55,
            TelegraphSpeed.Estandar => _subSpec.MaxSpeedKnots * 0.78,
            TelegraphSpeed.Flanco => _subSpec.MaxSpeedKnots,
            _ => 0.0
        } * engineFactor;
        if (_player.SilentRunning)
        {
            targetSpeed = Math.Min(targetSpeed, _subSpec.SilentMaxKnots);
        }

        double speedDiff = targetSpeed - _player.SpeedKnots;
        double maxAccel = 1.8 * dt;
        double speed = Math.Abs(speedDiff) <= maxAccel ? targetSpeed : _player.SpeedKnots + (Math.Sign(speedDiff) * maxAccel);

        // Giro rumbo
        double hdgDelta = Vec2.AngleDeltaDegrees(_player.HeadingDeg, _player.TargetHeadingDeg);
        double maxTurn = _subSpec.TurnRateDegPerSec * controlFactor * dt * (0.4 + Math.Min(0.8, speed / 8.0));
        double heading = Math.Abs(hdgDelta) <= maxTurn
            ? _player.TargetHeadingDeg
            : Vec2.NormalizeDegrees(_player.HeadingDeg + (Math.Sign(hdgDelta) * maxTurn));

        // Profundidad
        double depthDiff = _player.TargetDepthMeters - _player.DepthMeters;
        double diveRate = _subSpec.DiveRateMetersPerSec * controlFactor * (_crashDiving ? 1.85 : 1.0);
        double maxDive = diveRate * dt;
        double depth = Math.Abs(depthDiff) <= maxDive
            ? _player.TargetDepthMeters
            : _player.DepthMeters + (Math.Sign(depthDiff) * maxDive);
        if (Math.Abs(depth - _player.TargetDepthMeters) < 0.5)
        {
            _crashDiving = false;
        }

        // Posición
        Vec2 pos = _player.Position + (Vec2.FromBearingDegrees(heading) * (speed * KnotsToMps * dt));

        // Cavitación y ruido propio
        bool cavitating = speed > GetCavitationThresholdKnots(depth);
        double noise = _subSpec.BaseNoiseDb + (speed * 2.1);
        if (_player.SilentRunning) noise -= 12.0;
        if (cavitating) noise += 18.0;
        if (_player.SnorkelUp) noise += 12.0;
        if (_player.BilgePumpsActive) noise += 10.0;
        if (_player.DamageControlActive) noise += 6.0;
        noise = Math.Max(70.0, noise);

        // Gestión de batería y O2
        double battery = _player.BatteryPercent;
        double oxygen = _player.OxygenPercent;
        if (!_subSpec.IsNuclear)
        {
            double realismFactor = _realism == RealismLevel.SimulacionRealista ? 1.0 : 0.25;
            bool recharging = depth <= 2.5 || (_player.SnorkelUp && depth <= PeriscopeMaxDepthMeters + 2.0);
            if (recharging)
            {
                battery = Math.Min(100.0, battery + (dt * 1.4));
                oxygen = Math.Min(100.0, oxygen + (dt * 2.2));
            }
            else
            {
                double batDrain = (100.0 / (_subSpec.BatteryCapacityMinutes * 60.0)) * (0.4 + speed * 0.22) * realismFactor;
                double o2Drain = (100.0 / (_subSpec.OxygenCapacityMinutes * 60.0)) * realismFactor;
                battery = Math.Max(0.0, battery - (batDrain * dt));
                oxygen = Math.Max(0.0, oxygen - (o2Drain * dt));
                if (battery <= 0.1)
                {
                    speed = Math.Min(speed, 2.0);
                }
            }
        }

        // Presión hidrostática, encallamiento e inundación
        double hull = _player.HullIntegrity;
        double flooding = _player.FloodingPercent;
        if (depth >= _theater.SeabedDepthMeters)
        {
            depth = _theater.SeabedDepthMeters;
            if (speed > 2.5)
            {
                hull -= dt * 3.5;
                AddLog("DAÑOS", "¡Encallamiento en el fondo marino! Reduce velocidad y sube.", true);
            }
        }

        if (depth > _subSpec.TestDepthMeters)
        {
            _hullCreakTimer -= dt;
            if (_hullCreakTimer <= 0.0)
            {
                _hullCreakTimer = 4.5;
                EmitAudio(SubAudioEvent.HullCreak);
                AddLog("CASCO", $"Crujidos del casco por presión ({depth:0} m > cota prueba {_subSpec.TestDepthMeters:0} m).", true);
            }
        }

        if (depth > _subSpec.CrushDepthMeters)
        {
            double excess = depth - _subSpec.CrushDepthMeters;
            hull -= dt * (4.0 + excess * 0.25);
            flooding += dt * 3.5;
        }

        if (_player.BilgePumpsActive && flooding > 0.0)
        {
            flooding = Math.Max(0.0, flooding - (dt * 2.8));
        }

        double bow = _player.BowIntegrity;
        double ctrl = _player.ControlIntegrity;
        double eng = _player.EngineIntegrity;
        bool repairing = _player.DamageControlActive;
        if (repairing)
        {
            bow = Math.Min(100.0, bow + (dt * 4.5));
            ctrl = Math.Min(100.0, ctrl + (dt * 4.5));
            eng = Math.Min(100.0, eng + (dt * 4.5));
            if (flooding > 0.0)
            {
                flooding = Math.Max(0.0, flooding - (dt * 1.2));
            }
            if (bow >= 100.0 && ctrl >= 100.0 && eng >= 100.0 && flooding <= 0.0)
            {
                repairing = false;
                AddLog("DAÑOS", "Reparaciones completadas: todos los compartimentos operativos al 100%.", false);
            }
        }

        double pingCd = Math.Max(0.0, _player.ActivePingCooldown - dt);
        bool periUp = _player.PeriscopeUp && depth <= PeriscopeMaxDepthMeters + 2.0;
        bool snorkelUp = _player.SnorkelUp && depth <= PeriscopeMaxDepthMeters + 2.0;

        _player = _player with
        {
            Position = pos,
            HeadingDeg = heading,
            DepthMeters = depth,
            SpeedKnots = speed,
            IsCavitating = cavitating,
            HullIntegrity = Math.Clamp(hull, 0.0, 100.0),
            FloodingPercent = Math.Clamp(flooding, 0.0, 100.0),
            BowIntegrity = bow,
            ControlIntegrity = ctrl,
            EngineIntegrity = eng,
            DamageControlActive = repairing,
            BatteryPercent = battery,
            OxygenPercent = oxygen,
            OwnNoiseDb = noise,
            PeriscopeUp = periUp,
            SnorkelUp = snorkelUp,
            ActivePingCooldown = pingCd
        };

        if (_player.HullIntegrity <= 0.0)
        {
            FailMission("El casco colapsó por daños o presión extrema.");
        }
        else if (_player.FloodingPercent >= 100.0)
        {
            FailMission("Inundación total del submarino.");
        }
        else if (_player.OxygenPercent <= 0.0)
        {
            FailMission("Reservas de oxígeno agotadas.");
        }
    }

    private void UpdateTubes(double dt)
    {
        bool changed = false;
        for (int i = 0; i < _tubes.Count; i++)
        {
            var tube = _tubes[i];
            if (!tube.Loaded && tube.ReloadRemainingSeconds > 0.0)
            {
                double rem = tube.ReloadRemainingSeconds - dt;
                if (rem <= 0.0)
                {
                    _tubes[i] = tube with { Loaded = true, ReloadRemainingSeconds = 0.0 };
                    AddLog("ARMAS", $"Tubo {tube.TubeIndex} cargado y listo.", false);
                }
                else
                {
                    _tubes[i] = tube with { ReloadRemainingSeconds = rem };
                }
                changed = true;
            }
        }
        if (changed)
        {
            _player = _player with { Tubes = _tubes.ToArray() };
        }
    }

    private void UpdateContactsAndSensors(double dt)
    {
        _waterfallSampleTimer += dt;
        bool sampleWaterfall = _waterfallSampleTimer >= 1.0;
        if (sampleWaterfall)
        {
            _waterfallSampleTimer = 0.0;
            _waterfall.RemoveAll(w => _elapsedSeconds - w.TimeSeconds > 120.0);
        }

        for (int i = 0; i < _contacts.Count; i++)
        {
            var c = _contacts[i];
            if (!c.Alive) continue;

            // Movimiento e IA
            double heading = c.HeadingDeg;
            double speed = c.SpeedKnots;
            double depth = c.DepthMeters;
            double wCd = Math.Max(0.0, c.WeaponCooldown - dt);
            double pingTimer = c.ActiveSonarPingTimer;

            bool isEnemy = c.Allegiance == ContactAllegiance.Enemigo;
            bool isEscort = c.Kind is ContactKind.FragataAsw or ContactKind.DestructorAsw;
            bool isEnemySub = c.Kind == ContactKind.SubmarinoEnemigo;
            bool isHeli = c.Kind == ContactKind.HelicopterAsw;

            double distToPlayer = c.Position.DistanceTo(_player.Position);

            // Detección enemiga de nuestro submarino
            if (isEnemy && isHeli)
            {
                // Helicóptero ASW orbita a media distancia y sumerge sonar periódico (LOFAR ping transient)
                double bearingFromPlayer = _player.Position.BearingDegreesTo(c.Position);
                double desiredOrbitRange = 1900.0;
                double tangentHdg = Vec2.NormalizeDegrees(bearingFromPlayer + 90.0);
                if (distToPlayer > desiredOrbitRange + 400.0)
                {
                    tangentHdg = c.Position.BearingDegreesTo(_player.Position);
                }
                else if (distToPlayer < desiredOrbitRange - 450.0)
                {
                    tangentHdg = bearingFromPlayer;
                }
                double turnDelta = Vec2.AngleDeltaDegrees(heading, tangentHdg);
                double maxTurn = 18.0 * dt;
                heading = Math.Abs(turnDelta) <= maxTurn ? tangentHdg : Vec2.NormalizeDegrees(heading + Math.Sign(turnDelta) * maxTurn);
                speed = 24.0;

                pingTimer += dt;
                bool deepAndQuiet = _player.DepthMeters >= _theater.ThermoclineBottomMeters && !_player.IsCavitating && _player.OwnNoiseDb <= 108.0;
                bool shallowAndNoisy = _player.DepthMeters < _theater.ThermoclineBottomMeters
                    && (_player.OwnNoiseDb > 108.0 || _player.IsCavitating || _player.SnorkelUp || _player.PeriscopeUp);

                if (pingTimer >= 14.0 && distToPlayer < 8000.0)
                {
                    pingTimer = 0.0;
                    _waterfall.Add(new WaterfallTrace(_elapsedSeconds, _player.Position.BearingDegreesTo(c.Position), 1.0, c.Designator, IsTorpedoOrPing: true));
                    AddLog("SONAR", $"Pulso dipping sonar detectado desde helicóptero ASW {c.Designator}.", true);

                    if (shallowAndNoisy && !deepAndQuiet && distToPlayer < 3500.0)
                    {
                        c = c with { IsAlerted = true };
                        if (wCd <= 0.0)
                        {
                            double bearingToPlayer = c.Position.BearingDegreesTo(_player.Position);
                            _torpedoes.Add(new TorpedoEntity(
                                _nextId++, FromPlayer: false, Guidance: TorpedoGuidance.FiloguiadoModerno,
                                Position: c.Position, HeadingDeg: bearingToPlayer, TargetHeadingDeg: bearingToPlayer,
                                DepthMeters: 12.0, TargetDepthMeters: _player.DepthMeters,
                                SpeedKnots: 42.0, DistanceTraveledMeters: 0.0, MaxRangeMeters: 5200.0,
                                WireConnected: false, HomingActive: true, LockedContactId: null, LockedDecoyId: null, Alive: true));
                            wCd = 32.0;
                            EmitAudio(SubAudioEvent.AlertAsw);
                            AddLog("SONAR", $"¡TORPEDO AEROTRANSPORTADO LANZADO por {c.Designator}!", true);
                        }
                    }
                    else if (deepAndQuiet)
                    {
                        c = c with { IsAlerted = false };
                    }
                }

                c = c with { WeaponCooldown = wCd, ActiveSonarPingTimer = pingTimer };
            }
            else if (isEnemy && (isEscort || isEnemySub))
            {
                double enemyRx = ComputePassiveSignalDb(c.Position, depth, _player.Position, _player.DepthMeters, _player.OwnNoiseDb);
                bool heardPlayer = enemyRx > 32.0;
                bool spottedPeriscope = isEscort && _player.PeriscopeUp && distToPlayer < 3500.0;
                bool alerted = c.IsAlerted || heardPlayer || spottedPeriscope;

                if (alerted)
                {
                    if (!c.IsAlerted)
                    {
                        EmitAudio(SubAudioEvent.AlertAsw);
                        AddLog("SONAR", $"¡ALERTA! {c.Designator} ({c.Name}) ha detectado actividad y maniobra hacia nosotros.", true);
                    }
                    double bearingToPlayer = c.Position.BearingDegreesTo(_player.Position);
                    double turnDelta = Vec2.AngleDeltaDegrees(heading, bearingToPlayer);
                    double maxTurn = 4.2 * dt;
                    heading = Math.Abs(turnDelta) <= maxTurn ? bearingToPlayer : Vec2.NormalizeDegrees(heading + Math.Sign(turnDelta) * maxTurn);
                    speed = isEscort ? 16.0 : 10.0;

                    if (isEscort && distToPlayer < 260.0 && wCd <= 0.0)
                    {
                        // Cargas de profundidad
                        _depthCharges.Add(new DepthChargeEntity(_nextId++, c.Position, 5.0, Math.Clamp(_player.DepthMeters, 25.0, _theater.SeabedDepthMeters - 10.0), 8.5, Alive: true));
                        wCd = 16.0;
                        AddLog("SONAR", $"¡{c.Designator} lanza cargas de profundidad!", true);
                    }
                    else if ((isEnemySub || isEscort) && distToPlayer < 3800.0 && wCd <= 0.0 && heardPlayer)
                    {
                        // Torpedo enemigo
                        int tid = _nextId++;
                        _torpedoes.Add(new TorpedoEntity(
                            tid, FromPlayer: false, Guidance: TorpedoGuidance.FiloguiadoModerno,
                            Position: c.Position, HeadingDeg: bearingToPlayer, TargetHeadingDeg: bearingToPlayer,
                            DepthMeters: Math.Max(8.0, depth), TargetDepthMeters: _player.DepthMeters,
                            SpeedKnots: 38.0, DistanceTraveledMeters: 0.0, MaxRangeMeters: 6000.0,
                            WireConnected: false, HomingActive: true, LockedContactId: null, LockedDecoyId: null, Alive: true));
                        wCd = 28.0;
                        EmitAudio(SubAudioEvent.AlertAsw);
                        AddLog("SONAR", $"¡TORPEDO ENEMIGO EN EL AGUA desde {c.Designator}!", true);
                    }
                }

                pingTimer += dt;
                if (isEscort && pingTimer >= 18.0 && distToPlayer < 7000.0)
                {
                    pingTimer = 0.0;
                    _waterfall.Add(new WaterfallTrace(_elapsedSeconds, _player.Position.BearingDegreesTo(c.Position), 0.95, c.Designator, IsTorpedoOrPing: true));
                }

                c = c with { IsAlerted = alerted, WeaponCooldown = wCd, ActiveSonarPingTimer = pingTimer };
            }
            else if (c.Kind is ContactKind.Mercante or ContactKind.Petrolero && c.IsAlerted)
            {
                // Zig-zag defensivo suave
                heading = Vec2.NormalizeDegrees(heading + Math.Sin(_elapsedSeconds * 0.15 + c.Id) * 1.4 * dt);
            }

            Vec2 nextPos = c.Position + (Vec2.FromBearingDegrees(heading) * (speed * KnotsToMps * dt));

            // Peligros de colisión (mina / témpano)
            if (c.Kind == ContactKind.Mina && nextPos.DistanceTo(_player.Position) <= MineHitRadiusMeters && Math.Abs(_player.DepthMeters - depth) < 40.0)
            {
                ApplyPlayerDamage(38.0, 26.0, "¡Impacto con mina marina!");
                c = c with { Alive = false, HullIntegrity = 0.0 };
                _contacts[i] = c;
                continue;
            }
            if (c.Kind == ContactKind.Tempano && nextPos.DistanceTo(_player.Position) <= IcebergHitRadiusMeters && _player.DepthMeters < 26.0)
            {
                ApplyPlayerDamage(24.0, 14.0, "¡Colisión contra témpano en superficie!");
                c = c with { Alive = true };
            }

            // Detección pasiva y visual por parte del jugador
            double sigDb = c.Allegiance == ContactAllegiance.Peligro
                ? (c.Kind == ContactKind.Mina ? 12.0 : 18.0)
                : ComputePassiveSignalDb(_player.Position, _player.DepthMeters, nextPos, depth, c.RadiatedNoiseDb);
            bool detectedPassive = c.DetectedPassive || sigDb > 22.0 || (c.Allegiance == ContactAllegiance.Peligro && distToPlayer < 1600.0);
            bool detectedVisual = _player.PeriscopeUp && _player.DepthMeters <= PeriscopeMaxDepthMeters + 2.0 && distToPlayer <= 7500.0 && depth < 15.0;

            double trueBearing = _player.Position.BearingDegreesTo(nextPos);
            double bearingChange = Math.Abs(Vec2.AngleDeltaDegrees(c.LastBearingDeg, trueBearing));
            double tma = c.TmaSolutionQuality;
            double timeDet = c.TimeSinceDetected;

            if (detectedPassive || detectedVisual)
            {
                timeDet += dt;
                double gain = detectedVisual ? 0.25 : 0.015 + (bearingChange * 0.08) + (distToPlayer < 2200.0 ? 0.025 : 0.0);
                tma = Math.Clamp(tma + (gain * dt), 0.0, 1.0);

                if (sampleWaterfall && c.Allegiance != ContactAllegiance.Peligro)
                {
                    double strength = Math.Clamp((sigDb - 15.0) / 60.0, 0.2, 1.0);
                    _waterfall.Add(new WaterfallTrace(_elapsedSeconds, trueBearing, strength, c.Designator, IsTorpedoOrPing: false));
                }
            }

            // Estimación con error inverso a TMA
            double rangeErr = (1.0 - tma) * 1800.0 * Math.Sin(c.Id * 3.1 + 0.5);
            double estRange = Math.Max(150.0, distToPlayer + rangeErr);
            Vec2 estPos = tma >= 0.99
                ? nextPos
                : _player.Position + (Vec2.FromBearingDegrees(trueBearing) * estRange);

            _contacts[i] = c with
            {
                Position = nextPos,
                HeadingDeg = heading,
                SpeedKnots = speed,
                DetectedPassive = detectedPassive,
                DetectedVisual = detectedVisual,
                LastBearingDeg = trueBearing,
                TmaSolutionQuality = tma,
                EstimatedPosition = estPos,
                EstimatedRangeMeters = estRange,
                EstimatedHeadingDeg = c.HeadingDeg,
                EstimatedSpeedKnots = c.SpeedKnots,
                TimeSinceDetected = timeDet
            };
        }
    }

    private void UpdateDecoys(double dt)
    {
        for (int i = _decoys.Count - 1; i >= 0; i--)
        {
            var d = _decoys[i];
            double life = d.LifeRemainingSeconds - dt;
            if (life <= 0.0)
            {
                _decoys.RemoveAt(i);
            }
            else
            {
                _decoys[i] = d with { LifeRemainingSeconds = life };
            }
        }
    }

    private void UpdateTorpedoes(double dt)
    {
        for (int i = _torpedoes.Count - 1; i >= 0; i--)
        {
            var t = _torpedoes[i];
            if (!t.Alive)
            {
                _torpedoes.RemoveAt(i);
                continue;
            }

            double targetHdg = t.TargetHeadingDeg;
            double targetDepth = t.TargetDepthMeters;

            if (t.HomingActive)
            {
                if (!t.FromPlayer)
                {
                    // Torpedo enemigo: priorizar señuelos cercanos si están activos
                    var decoy = _decoys.OrderBy(d => d.Position.DistanceTo(t.Position)).FirstOrDefault(d => d.Position.DistanceTo(t.Position) < 1600.0);
                    if (decoy != null)
                    {
                        targetHdg = t.Position.BearingDegreesTo(decoy.Position);
                        targetDepth = decoy.DepthMeters;
                        t = t with { LockedDecoyId = decoy.Id };
                    }
                    else if (t.Position.DistanceTo(_player.Position) < 1800.0)
                    {
                        targetHdg = t.Position.BearingDegreesTo(_player.Position);
                        targetDepth = _player.DepthMeters;
                    }
                }
                else if (t.LockedContactId.HasValue)
                {
                    var locked = _contacts.FirstOrDefault(c => c.Id == t.LockedContactId.Value && c.Alive);
                    if (locked != null && locked.Position.DistanceTo(t.Position) < 1500.0)
                    {
                        targetHdg = t.Position.BearingDegreesTo(locked.Position);
                        targetDepth = locked.DepthMeters;
                    }
                }
            }

            double turnDelta = Vec2.AngleDeltaDegrees(t.HeadingDeg, targetHdg);
            double maxTurn = 26.0 * dt;
            double nextHdg = Math.Abs(turnDelta) <= maxTurn ? targetHdg : Vec2.NormalizeDegrees(t.HeadingDeg + Math.Sign(turnDelta) * maxTurn);
            double depthDelta = targetDepth - t.DepthMeters;
            double nextDepth = Math.Abs(depthDelta) <= 8.0 * dt ? targetDepth : t.DepthMeters + Math.Sign(depthDelta) * 8.0 * dt;

            double stepDist = t.SpeedKnots * KnotsToMps * dt;
            Vec2 nextPos = t.Position + (Vec2.FromBearingDegrees(nextHdg) * stepDist);
            double traveled = t.DistanceTraveledMeters + stepDist;

            if (traveled >= t.MaxRangeMeters)
            {
                _torpedoes[i] = t with { Alive = false };
                continue;
            }

            // Impacto
            bool impacted = false;
            if (t.FromPlayer)
            {
                for (int ci = 0; ci < _contacts.Count; ci++)
                {
                    var c = _contacts[ci];
                    if (!c.Alive || c.Allegiance == ContactAllegiance.Peligro) continue;
                    if (nextPos.DistanceTo(c.Position) <= TorpedoHitRadiusMeters && Math.Abs(nextDepth - c.DepthMeters) <= 55.0)
                    {
                        impacted = true;
                        _torpedoesHit++;
                        EmitAudio(SubAudioEvent.Explosion);
                        double newHull = c.HullIntegrity - 100.0;
                        bool sunk = newHull <= 0.0;
                        _contacts[ci] = c with { HullIntegrity = Math.Max(0.0, newHull), Alive = !sunk };
                        if (sunk)
                        {
                            if (c.Allegiance == ContactAllegiance.Neutral)
                            {
                                _neutralsSunk++;
                                AddLog("CRÍTICO", $"¡HUNDIDO BUQUE NEUTRAL {c.Designator} ({c.Name})!", true);
                            }
                            else
                            {
                                _enemyKills++;
                                AddLog("ARMAS", $"¡IMPACTO DIRECTO! {c.Designator} ({c.Name}) hundido.", false);
                            }
                        }
                        break;
                    }
                }
            }
            else
            {
                // Contra señuelo o jugador
                if (_decoys.Any(d => d.Position.DistanceTo(nextPos) <= 95.0))
                {
                    impacted = true;
                    EmitAudio(SubAudioEvent.Explosion);
                    AddLog("CONTRAMEDIDAS", "¡Torpedo enemigo detonado en el señuelo!", false);
                }
                else if (nextPos.DistanceTo(_player.Position) <= TorpedoHitRadiusMeters && Math.Abs(nextDepth - _player.DepthMeters) <= 45.0)
                {
                    impacted = true;
                    ApplyPlayerDamage(48.0, 32.0, "¡IMPACTO DE TORPEDO ENEMIGO!");
                }
            }

            _torpedoes[i] = t with
            {
                Position = nextPos,
                HeadingDeg = nextHdg,
                TargetHeadingDeg = targetHdg,
                DepthMeters = nextDepth,
                TargetDepthMeters = targetDepth,
                DistanceTraveledMeters = traveled,
                Alive = !impacted
            };
        }
    }

    private void UpdateDepthCharges(double dt)
    {
        for (int i = _depthCharges.Count - 1; i >= 0; i--)
        {
            var dc = _depthCharges[i];
            double nextDepth = dc.DepthMeters + (dc.SinkSpeedMps * dt);
            if (nextDepth >= dc.DetonationDepthMeters)
            {
                EmitAudio(SubAudioEvent.Explosion);
                double dist = dc.Position.DistanceTo(_player.Position);
                double depthDiff = Math.Abs(nextDepth - _player.DepthMeters);
                if (dist < 190.0 && depthDiff < 55.0)
                {
                    double dmg = Math.Max(10.0, 34.0 * (1.0 - (dist / 220.0)));
                    ApplyPlayerDamage(dmg, dmg * 0.6, "¡Explosión de carga de profundidad cercana!");
                }
                _depthCharges.RemoveAt(i);
            }
            else
            {
                _depthCharges[i] = dc with { DepthMeters = nextDepth };
            }
        }
    }

    private void ApplyPlayerDamage(double hullDmg, double floodAdd, string message)
    {
        double hull = Math.Max(0.0, _player.HullIntegrity - hullDmg);
        double flood = Math.Min(100.0, _player.FloodingPercent + floodAdd);
        int primary = _damageHitCount++ % 3;
        double bowDmg = primary == 0 ? hullDmg * 0.85 : hullDmg * 0.35;
        double ctrlDmg = primary == 1 ? hullDmg * 0.85 : hullDmg * 0.35;
        double engDmg = primary == 2 ? hullDmg * 0.85 : hullDmg * 0.35;
        double bow = Math.Max(0.0, _player.BowIntegrity - bowDmg);
        double ctrl = Math.Max(0.0, _player.ControlIntegrity - ctrlDmg);
        double eng = Math.Max(0.0, _player.EngineIntegrity - engDmg);
        _player = _player with
        {
            HullIntegrity = hull,
            FloodingPercent = flood,
            BowIntegrity = bow,
            ControlIntegrity = ctrl,
            EngineIntegrity = eng
        };
        EmitAudio(SubAudioEvent.DamageHit);
        AddLog("DAÑOS", $"{message} Casco: {hull:0}% · Proa:{bow:0}% Ctrl:{ctrl:0}% Máq:{eng:0}% · Inund: {flood:0}%.", true);
    }

    private void CheckMissionOutcome()
    {
        if (_mission == null)
        {
            if (_contacts.Count(c => c.Allegiance == ContactAllegiance.Enemigo && c.Alive) == 0 && _contacts.Any(c => c.Allegiance == ContactAllegiance.Enemigo))
            {
                _outcome = SessionOutcome.Victoria;
                _endReason = "Todos los contactos hostiles eliminados en patrulla libre.";
                EmitAudio(SubAudioEvent.MissionVictory);
            }
            return;
        }

        if (_mission.ProtectNeutrals && _neutralsSunk > 0)
        {
            FailMission("Se hundió un buque neutral protegido.");
            return;
        }

        if (_mission.TimeLimitSeconds > 0.0 && _elapsedSeconds >= _mission.TimeLimitSeconds)
        {
            FailMission("Tiempo límite de la misión agotado.");
            return;
        }

        bool killsOk = _mission.RequiredEnemyKills <= 0 || _enemyKills >= _mission.RequiredEnemyKills;
        bool wpOk = !_mission.ReachWaypointMeters.HasValue || _player.Position.DistanceTo(_mission.ReachWaypointMeters.Value) <= WaypointRadiusMeters;
        if (_mission.Id == "acad-1")
        {
            wpOk = wpOk && _player.DepthMeters >= 115.0;
        }

        if (killsOk && wpOk)
        {
            _outcome = SessionOutcome.Victoria;
            _endReason = $"Objetivo cumplido: {_mission.PrimaryObjectiveText}";
            EmitAudio(SubAudioEvent.MissionVictory);
            AddLog("MANDO", "¡MISIÓN CUMPLIDA! Excelente trabajo, comandante.", false);
        }
    }

    private void FailMission(string reason)
    {
        _outcome = SessionOutcome.Derrota;
        _endReason = reason;
        EmitAudio(SubAudioEvent.MissionFailure);
        AddLog("MANDO", $"FIN DE MISIÓN: {reason}", true);
    }

    private string BuildObjectiveStatus()
    {
        if (_mission == null)
        {
            int left = _contacts.Count(c => c.Allegiance == ContactAllegiance.Enemigo && c.Alive);
            return $"Patrulla libre · Hostiles restantes: {left}";
        }
        if (_mission.ReachWaypointMeters.HasValue)
        {
            double dist = _player.Position.DistanceTo(_mission.ReachWaypointMeters.Value);
            return $"{_mission.PrimaryObjectiveText} (dist: {dist / 1000.0:0.0} km)";
        }
        return $"{_mission.PrimaryObjectiveText} ({_enemyKills}/{_mission.RequiredEnemyKills})";
    }

    private void PopulateScenario()
    {
        string mid = _mission?.Id ?? "free";
        switch (mid)
        {
            case "acad-1":
                AddContact("M-01", ContactKind.Mercante, ContactAllegiance.Neutral, "Mercante Escolar", new Vec2(1600, -1400), 90, 8, 5, 134);
                break;
            case "acad-2":
                AddContact("M-01", ContactKind.Mercante, ContactAllegiance.Enemigo, "Mercante Blanco", new Vec2(200, -2400), 85, 7, 6, 138);
                break;
            case "acad-3":
                AddContact("E-01", ContactKind.FragataAsw, ContactAllegiance.Enemigo, "Fragata ASW", new Vec2(1100, -1500), 220, 12, 5, 140);
                break;
            case "mis-2":
            case "mis-8":
                AddContact("N-01", ContactKind.Neutral, ContactAllegiance.Neutral, "Carguero Civil", new Vec2(1800, -200), 270, 10, 5, 135);
                AddContact("E-01", ContactKind.FragataAsw, ContactAllegiance.Enemigo, "Fragata Alfa", new Vec2(2200, -1400), 180, 13, 5, 140);
                AddContact("E-02", ContactKind.DestructorAsw, ContactAllegiance.Enemigo, "Destructor Bravo", new Vec2(-2100, -1000), 90, 15, 5, 144);
                break;
            case "mis-4":
                AddContact("S-01", ContactKind.SubmarinoEnemigo, ContactAllegiance.Enemigo, "Submarino K-11", new Vec2(-1400, -2800), 130, 8, 125, 120);
                AddContact("H-01", ContactKind.Tempano, ContactAllegiance.Peligro, "Témpano Alfa", new Vec2(900, -1200), 0, 0, 10, 40);
                AddContact("H-02", ContactKind.Tempano, ContactAllegiance.Peligro, "Témpano Bravo", new Vec2(-950, -1800), 0, 0, 10, 40);
                break;
            case "mis-5":
                AddContact("N-01", ContactKind.Neutral, ContactAllegiance.Neutral, "Portacontenedores Civil", new Vec2(-600, -1900), 90, 11, 6, 136);
                AddContact("M-01", ContactKind.Mercante, ContactAllegiance.Enemigo, "Transporte Hostil 1", new Vec2(1200, -2600), 270, 10, 6, 138);
                AddContact("M-02", ContactKind.Petrolero, ContactAllegiance.Enemigo, "Petrolero Hostil 2", new Vec2(-1400, -3100), 80, 9, 8, 140);
                break;
            case "mis-7":
                AddContact("S-01", ContactKind.SubmarinoEnemigo, ContactAllegiance.Enemigo, "Submarino Borey", new Vec2(-1600, -2700), 120, 7, 130, 118);
                AddContact("S-02", ContactKind.SubmarinoEnemigo, ContactAllegiance.Enemigo, "Submarino Akula", new Vec2(1800, -3100), 240, 8, 140, 120);
                AddContact("E-01", ContactKind.FragataAsw, ContactAllegiance.Enemigo, "Fragata Escolta", new Vec2(200, -3400), 180, 12, 5, 141);
                AddContact("HA-1", ContactKind.HelicopterAsw, ContactAllegiance.Enemigo, "Helo ASW SH-60", new Vec2(1700, -1400), 90, 24, 0, 136);
                break;
            default:
                AddContact("M-01", ContactKind.Mercante, ContactAllegiance.Enemigo, "Mercante Atlas", new Vec2(-1200, -2600), 85, 9, 6, 138);
                AddContact("M-02", ContactKind.Petrolero, ContactAllegiance.Enemigo, "Petrolero Boreal", new Vec2(1300, -2900), 260, 8, 8, 140);
                AddContact("E-01", ContactKind.FragataAsw, ContactAllegiance.Enemigo, "Fragata Escolta", new Vec2(400, -3400), 190, 12, 5, 142);
                AddContact("HA-1", ContactKind.HelicopterAsw, ContactAllegiance.Enemigo, "Helo ASW Seahawk", new Vec2(1900, -1200), 180, 24, 0, 136);
                if (_theater.HasMines)
                {
                    AddContact("MN-1", ContactKind.Mina, ContactAllegiance.Peligro, "Mina Fondeada", new Vec2(-400, -1400), 0, 0, 35, 30);
                    AddContact("MN-2", ContactKind.Mina, ContactAllegiance.Peligro, "Mina Fondeada", new Vec2(650, -1700), 0, 0, 38, 30);
                }
                if (_theater.HasIcebergs)
                {
                    AddContact("H-01", ContactKind.Tempano, ContactAllegiance.Peligro, "Témpano", new Vec2(800, -1400), 0, 0, 10, 40);
                }
                if (_theater.HasNeutrals)
                {
                    AddContact("N-01", ContactKind.Neutral, ContactAllegiance.Neutral, "Buque Civil", new Vec2(-2100, -1500), 90, 10, 5, 134);
                }
                break;
        }
    }

    private void AddContact(string designator, ContactKind kind, ContactAllegiance allegiance, string name, Vec2 pos, double hdg, double spd, double depth, double noiseDb)
    {
        _contacts.Add(new ContactState(
            Id: _nextId++,
            Designator: designator,
            Kind: kind,
            Allegiance: allegiance,
            Name: name,
            Position: pos,
            HeadingDeg: hdg,
            SpeedKnots: spd,
            DepthMeters: depth,
            Alive: true,
            HullIntegrity: 100.0,
            RadiatedNoiseDb: noiseDb,
            IsAlerted: false,
            ActiveSonarPingTimer: _rng.NextDouble() * 10.0,
            WeaponCooldown: 4.0,
            DetectedPassive: false,
            DetectedVisual: false,
            LastBearingDeg: _player.Position.BearingDegreesTo(pos),
            TmaSolutionQuality: 0.0,
            EstimatedPosition: pos,
            EstimatedRangeMeters: _player.Position.DistanceTo(pos),
            EstimatedHeadingDeg: hdg,
            EstimatedSpeedKnots: spd,
            TimeSinceDetected: 0.0));
    }

    private void AddLog(string speaker, string text, bool isAlert)
    {
        _log.Add(new LogEntry(_elapsedSeconds, speaker, text, isAlert));
        if (_log.Count > 60)
        {
            _log.RemoveAt(0);
        }
    }

    private void EmitAudio(SubAudioEvent evt) => _audioEvents.Add(evt);

    // Helpers deterministas para pruebas unitarias
    internal void DebugClearContacts() => _contacts.Clear();
    internal void DebugAddContact(ContactState contact) => _contacts.Add(contact);
    internal void DebugSetPlayer(PlayerSubState player) => _player = player;
    internal void DebugAddEnemyTorpedo(TorpedoEntity torpedo) => _torpedoes.Add(torpedo);
}
