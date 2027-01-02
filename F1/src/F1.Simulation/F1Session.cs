namespace F1.Simulation;

public sealed class F1Session
{
    public const double DefaultPitStopDurationSec = 2.6;
    public const double CarCollisionRadiusM = 1.65;
    public const double SlipstreamMaxDistanceM = 35.0;
    public const double SlipstreamMaxAngleRad = 22.0 * Math.PI / 180.0;
    public const double GhostSampleIntervalSec = 0.05;
    public const double BestLapGhostIntervalSec = 0.10;
    public const double SafetyCarSpeedFactor = 0.60;
    public const double VscSpeedFactor = 0.72;
    public const double TrackLimitCooldownDurationSec = 2.0;
    public const int TrackLimitWarningsBeforePenalty = 3;
    public const double TrackLimitPenaltySec = 5.0;

    private readonly Random _rng;
    private readonly List<RadioMessage> _radioLog = new();
    private readonly double[] _bestSectorTimes = new double[3];
    private readonly List<GhostFrame> _currentGhostFrames = new();
    private List<GhostFrame> _bestGhostLap = new();
    private readonly List<GhostSample> _currentGhostSamples = new();
    private List<GhostSample> _bestLapGhost = new();
    private readonly List<QualifyingResult> _qualifyingResults = new();
    private double _ghostSampleAccum;
    private double _bestLapGhostAccum;
    private double _weatherTimer;
    private double _flagTimer;
    private double _wingRadioCooldown;
    private bool _finishedEmitted;
    private int _lastLightsCount = -1;
    private DriverInput _pendingPlayer2Input;

    public CircuitDefinition Circuit { get; }
    public TrackSpline Spline { get; }
    public RaceMode Mode { get; }
    public RaceLengthPreset LengthPreset { get; }
    public int TotalLaps { get; private set; }
    public int Seed { get; }

    public bool Local2PEnabled { get; }
    public bool IsQualifyingSession { get; private set; }
    public bool QualifyingFinished { get; private set; }

    public IReadOnlyList<CarState> Cars { get; }
    public CarState PlayerCar { get; }
    public CarState? Player2Car { get; }
    public IReadOnlyList<RadioMessage> RadioLog => _radioLog;
    public IReadOnlyList<GhostFrame> BestGhostLap => _bestGhostLap;
    public IReadOnlyList<GhostFrame> CurrentGhostRecording => _currentGhostFrames;
    public IReadOnlyList<GhostSample> BestLapGhost => _bestLapGhost;
    public IReadOnlyList<GhostSample> CurrentGhostSamples => _currentGhostSamples;
    public IReadOnlyList<QualifyingResult> QualifyingResults => _qualifyingResults;
    public QualifyingWeekendResult? LastWeekendQualifying { get; private set; }

    public WeatherState Weather { get; private set; }
    public WeatherCondition WeatherCondition => WeatherHelper.ToWeatherCondition(Weather);
    public double Wetness { get; private set; }
    public RaceFlag Flag { get; private set; } = RaceFlag.Green;
    public RaceNeutralization Neutralization { get; private set; } = RaceNeutralization.None;
    public double NeutralizationRemainingSec { get; private set; }
    public double NeutralizationSpeedFactor => Neutralization switch
    {
        RaceNeutralization.SafetyCar => SafetyCarSpeedFactor,
        RaceNeutralization.Vsc => VscSpeedFactor,
        _ => 1.0
    };

    public bool Paused { get; private set; }
    public double ElapsedRaceTime { get; private set; }
    public double StartSequenceTimer { get; private set; }
    /// <summary>Número de luces rojas encendidas (0..5). Cuando LightsOut=true están apagadas y arranca la carrera.</summary>
    public int RedLightsCount { get; private set; } = 5;
    public bool LightsOut { get; private set; }
    public bool RaceFinished { get; private set; }

    public double FastestLapTime { get; private set; }
    public string FastestLapCode { get; private set; } = "---";
    public IReadOnlyList<double> BestSectorTimes => _bestSectorTimes;

    public F1Session(
        CircuitDefinition circuit,
        RaceMode mode = RaceMode.GranPremio,
        RaceLengthPreset lengthPreset = RaceLengthPreset.Rapida5,
        WeatherState initialWeather = WeatherState.Seco,
        TireCompound playerStartCompound = TireCompound.Soft,
        string playerDriverCode = "HAM",
        int seed = 2026,
        bool local2P = false,
        string player2DriverCode = "VER")
    {
        Circuit = circuit;
        Spline = new TrackSpline(circuit.ControlPoints, 360, circuit.LengthM);
        Mode = mode;
        LengthPreset = lengthPreset;
        TotalLaps = mode switch
        {
            RaceMode.Clasificacion => 3,
            RaceMode.Contrarreloj => 99,
            _ => circuit.ResolveLapCount(lengthPreset)
        };
        Seed = seed;
        _rng = new Random(seed);
        Local2PEnabled = local2P && mode != RaceMode.Contrarreloj;

        Weather = initialWeather;
        Wetness = WeatherToTargetWetness(initialWeather);

        var cars = new List<CarState>(20);
        var drivers = TeamCatalog.Drivers;

        List<DriverProfile> ordered;
        int targetGridSlot = 0;
        int player2GridSlot = -1;

        if (mode == RaceMode.Contrarreloj)
        {
            var p = drivers.FirstOrDefault(d => string.Equals(d.Code, playerDriverCode, StringComparison.OrdinalIgnoreCase)) ?? drivers[3];
            ordered = new List<DriverProfile> { p };
            targetGridSlot = 0;
        }
        else
        {
            // Colocar al jugador en P10 (o P1 en Clasificación) para acción inmediata de adelantamientos
            ordered = drivers.ToList();
            int playerIdx = ordered.FindIndex(d => string.Equals(d.Code, playerDriverCode, StringComparison.OrdinalIgnoreCase));
            if (playerIdx < 0) playerIdx = 3;
            var playerProfile = ordered[playerIdx];
            ordered.RemoveAt(playerIdx);
            targetGridSlot = mode == RaceMode.Clasificacion ? 0 : Math.Min(9, ordered.Count);
            ordered.Insert(targetGridSlot, playerProfile);

            if (Local2PEnabled)
            {
                int p2Idx = ordered.FindIndex(d => !string.Equals(d.Code, playerProfile.Code, StringComparison.OrdinalIgnoreCase) &&
                                                   string.Equals(d.Code, player2DriverCode, StringComparison.OrdinalIgnoreCase));
                if (p2Idx < 0)
                {
                    p2Idx = ordered.FindIndex(d => !string.Equals(d.Code, playerProfile.Code, StringComparison.OrdinalIgnoreCase));
                }
                var p2Profile = ordered[p2Idx];
                ordered.RemoveAt(p2Idx);
                if (p2Idx < targetGridSlot) targetGridSlot--;
                player2GridSlot = mode == RaceMode.Clasificacion ? 1 : Math.Max(0, targetGridSlot - 1);
                ordered.Insert(player2GridSlot, p2Profile);
                if (player2GridSlot <= targetGridSlot) targetGridSlot++;
            }
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            var profile = ordered[i];
            var team = TeamCatalog.GetTeam(profile.TeamId);
            bool isPlayer = i == targetGridSlot;
            bool isPlayer2 = Local2PEnabled && i == player2GridSlot;
            TireCompound startTire = (isPlayer || isPlayer2)
                ? playerStartCompound
                : ChooseStartingTire(initialWeather, i);

            double startTemp = TireCatalog.Get(startTire).OptimalTempMinC - 4.0;
            // Parrilla escalonada detrás de la línea de meta
            double slotDistM = 14.0 + i * 9.5;
            double startT = TrackSpline.WrapT(1.0 - slotDistM / Spline.TotalLengthM);
            double lateral = mode == RaceMode.Contrarreloj
                ? 0.0
                : (i % 2 == 0 ? -1.0 : 1.0) * Math.Min(3.4, circuit.TrackWidthM * 0.24);
            var sample = Spline.SampleAt(startT);

            var car = new CarState
            {
                Code = profile.Code,
                DriverName = profile.Name,
                TeamId = team.Id,
                TeamName = team.Name,
                PrimaryHex = team.PrimaryHex,
                SecondaryHex = team.SecondaryHex,
                AccentHex = team.AccentHex,
                Number = profile.Number,
                IsPlayer = isPlayer,
                IsPlayer2 = isPlayer2,
                Profile = profile,
                Team = team,
                Position = sample.Position + sample.Normal * lateral,
                HeadingRad = sample.Tangent.AngleRad,
                Compound = startTire,
                PitCompound = startTire,
                FuelKg = mode is RaceMode.Clasificacion or RaceMode.Contrarreloj ? 12.0 : Math.Clamp(TotalLaps * 1.45, 16.0, 108.0),
                ErsCharge = 85.0,
                FrontWingHealth = 1.0,
                Lap = 1,
                NormalizedT = startT,
                PrevNormalizedT = startT,
                TotalProgress = startT - 1.0, // Negativo antes de cruzar la línea por primera vez
                StartingPosition = i + 1,
                PositionOrder = i + 1,
                AiPreferredOffsetM = lateral * 0.55,
                AiLaunchDelay = (isPlayer || isPlayer2) ? 0.0 : 0.22 + _rng.NextDouble() * 0.56
            };
            car.ResetWheels(startTemp);
            cars.Add(car);
        }

        Cars = cars;
        PlayerCar = cars.First(c => c.IsPlayer);
        Player2Car = Local2PEnabled ? cars.FirstOrDefault(c => c.IsPlayer2) : null;

        if (mode == RaceMode.Contrarreloj)
        {
            LightsOut = true;
            RedLightsCount = 0;
            AddRadio("INGENIERO", $"Contrarreloj en {circuit.City}. Tu mejor vuelta se guardará como coche fantasma.", "INFO");
        }
        else if (mode == RaceMode.Clasificacion)
        {
            LightsOut = true;
            RedLightsCount = 0;
            AddRadio("INGENIERO", $"Clasificación en {circuit.City}. DRS libre en todas las zonas. ¡A por la vuelta rápida!", "INFO");
        }
        else
        {
            LightsOut = false;
            RedLightsCount = 1;
            _lastLightsCount = 1;
            string p2Note = Local2PEnabled && Player2Car != null
                ? $" · Modo 2P Local activo: P1 {PlayerCar.Code} (WASD) vs P2 {Player2Car.Code} (Flechas)."
                : "";
            AddRadio("INGENIERO", $"Parrilla lista en {circuit.Name} ({TotalLaps} v.). Preparando secuencia de 5 luces rojas.{p2Note}", "INFO");
        }

        UpdateStandings();
    }

    public void SetPaused(bool paused) => Paused = paused;

    public void TogglePlayerPitRequest()
    {
        if (PlayerCar.PitRequested)
        {
            PlayerCar.PitRequested = false;
            AddRadio("INGENIERO", "Entendido, cancelamos parada en boxes. Mantén el ritmo.", "INFO");
        }
        else
        {
            RequestPitStop(PlayerCar.PitCompound);
        }
    }

    public void RequestPitStop(TireCompound nextCompound)
    {
        PlayerCar.PitCompound = nextCompound;
        PlayerCar.PitRequested = true;
        var spec = TireCatalog.Get(nextCompound);
        AddRadio("INGENIERO", $"BOX, BOX esta vuelta. Preparando compuesto {spec.DisplayName}.", "WARN");
    }

    public void SetPlayerPitCompound(TireCompound compound)
    {
        PlayerCar.PitCompound = compound;
        var spec = TireCatalog.Get(compound);
        AddRadio("INGENIERO", $"Siguiente parada fijada en {spec.DisplayName}.", "INFO");
    }

    public void SetWeatherCondition(WeatherCondition condition) =>
        SetWeather(WeatherHelper.ToWeatherState(condition));

    public void CyclePlayerErsMode()
    {
        PlayerCar.ErsMode = PlayerCar.ErsMode switch
        {
            ErsMode.Build => ErsMode.Balanced,
            ErsMode.Balanced => ErsMode.Overtake,
            _ => ErsMode.Build
        };
        AddRadio("INGENIERO", $"Mapa ERS cambiado a {PlayerCar.ErsMode.ToString().ToUpperInvariant()}.", "INFO");
    }

    public void SetPlayerErsMode(ErsMode mode) => PlayerCar.ErsMode = mode;

    public void TogglePlayerDrs() => PlayerCar.DrsRequested = !PlayerCar.DrsRequested;

    public void RecoverPlayerToTrack()
    {
        if (RaceFinished || PlayerCar.InPitLane)
        {
            return;
        }

        var proj = Spline.ProjectPoint(PlayerCar.Position);
        PlayerCar.Position = proj.ClosestPoint;
        PlayerCar.HeadingRad = proj.Tangent.AngleRad;
        double recoverMs = 50.0 / 3.6;
        PlayerCar.Velocity = proj.Tangent * recoverMs;
        PlayerCar.SpeedKmh = 50.0;
        PlayerCar.SlipAngleDeg = 0.0;
        AddRadio("INGENIERO", "Monoplaza reincorporado a pista. ¡Continúa!", "INFO");
    }

    public void SetWeather(WeatherState weather)
    {
        Weather = weather;
        Wetness = WeatherToTargetWetness(weather);
        AddRadio("INGENIERO", $"Meteorología actualizada: {FormatWeather(weather)}.", weather >= WeatherState.LluviaLigera ? "WARN" : "INFO");
    }

    public void SetFlag(RaceFlag flag, double durationSec = 10.0)
    {
        Flag = flag;
        _flagTimer = durationSec;
        if (flag == RaceFlag.SafetyCar)
        {
            Neutralization = RaceNeutralization.SafetyCar;
            NeutralizationRemainingSec = Math.Max(0.0, durationSec);
        }
        else if (flag == RaceFlag.Vsc)
        {
            Neutralization = RaceNeutralization.Vsc;
            NeutralizationRemainingSec = Math.Max(0.0, durationSec);
        }
        else if (flag is RaceFlag.Green or RaceFlag.Checkered)
        {
            Neutralization = RaceNeutralization.None;
            NeutralizationRemainingSec = 0.0;
        }
        string msg = flag switch
        {
            RaceFlag.Yellow => "Bandera amarilla en pista. Prohibido adelantar y reduce ritmo.",
            RaceFlag.Vsc => "Virtual Safety Car (VSC). Mantén velocidad controlada.",
            RaceFlag.SafetyCar => "Safety Car en pista. Oportunidad estratégica de BOX.",
            RaceFlag.Blue => "Bandera azul para rezagados.",
            RaceFlag.Checkered => "¡Bandera a cuadros! Gran trabajo en pista.",
            _ => "Bandera verde. ¡Carrera lanzada!"
        };
        AddRadio("DIRECCIÓN", msg, flag is RaceFlag.Yellow or RaceFlag.Vsc or RaceFlag.SafetyCar ? "WARN" : "INFO");
    }

    public void DeploySafetyCar(double seconds = 18.0)
    {
        double clamped = Math.Max(0.1, seconds);
        SetFlag(RaceFlag.SafetyCar, clamped);
    }

    public void DeployVsc(double seconds = 12.0)
    {
        double clamped = Math.Max(0.1, seconds);
        SetFlag(RaceFlag.Vsc, clamped);
    }

    public void ClearNeutralization()
    {
        Neutralization = RaceNeutralization.None;
        NeutralizationRemainingSec = 0.0;
        if (Flag is RaceFlag.SafetyCar or RaceFlag.Vsc)
        {
            _flagTimer = 0.0;
            Flag = RaceFlag.Green;
            AddRadio("DIRECCIÓN", "Pista despejada. Bandera verde.", "INFO");
        }
    }

    /// <summary>
    /// Registra una salida de límites de pista respetando enfriamiento (>= 2.0 s).
    /// 1..3 advertencias; en la 4.ª se suma +5.0 s de penalización y se incrementa PenaltiesCount.
    /// </summary>
    public bool RegisterTrackLimitViolation(CarState car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if (car.TrackLimitCooldownSec > 0.0)
        {
            return false;
        }

        car.TrackLimitCooldownSec = TrackLimitCooldownDurationSec;
        if (car.TrackLimitWarnings < TrackLimitWarningsBeforePenalty)
        {
            car.TrackLimitWarnings++;
            if (car.IsPlayer)
            {
                AddRadio("DIRECCIÓN", $"Límites de pista ({car.TrackLimitWarnings}/{TrackLimitWarningsBeforePenalty}). Cuidado en la siguiente.", "WARN");
            }
        }
        else
        {
            car.TrackLimitWarnings = 0;
            car.TimePenaltySeconds += TrackLimitPenaltySec;
            car.PenaltiesCount++;
            if (car.IsPlayer)
            {
                AddRadio("DIRECCIÓN", $"¡PENALIZACIÓN +{TrackLimitPenaltySec:0}s por límites de pista! (Total: +{car.TimePenaltySeconds:0}s)", "WARN");
            }
        }
        return true;
    }

    public void SetPlayer2Input(DriverInput input) => _pendingPlayer2Input = input;

    public void TogglePlayer2PitRequest()
    {
        if (Player2Car == null) return;
        Player2Car.PitRequested = !Player2Car.PitRequested;
        AddRadio("INGENIERO P2", Player2Car.PitRequested ? "BOX, BOX esta vuelta para P2." : "Parada cancelada para P2.", "INFO");
    }

    public void TogglePlayer2Drs()
    {
        if (Player2Car == null) return;
        Player2Car.DrsRequested = !Player2Car.DrsRequested;
    }

    public void CyclePlayer2ErsMode()
    {
        if (Player2Car == null) return;
        Player2Car.ErsMode = Player2Car.ErsMode switch
        {
            ErsMode.Build => ErsMode.Balanced,
            ErsMode.Balanced => ErsMode.Overtake,
            _ => ErsMode.Build
        };
    }

    public void RecoverPlayer2ToTrack()
    {
        if (Player2Car == null || RaceFinished || Player2Car.InPitLane) return;
        var proj = Spline.ProjectPoint(Player2Car.Position);
        Player2Car.Position = proj.ClosestPoint;
        Player2Car.HeadingRad = proj.Tangent.AngleRad;
        Player2Car.Velocity = proj.Tangent * (50.0 / 3.6);
        Player2Car.SpeedKmh = 50.0;
        Player2Car.SlipAngleDeg = 0.0;
    }

    public void LoadBestGhostLap(IReadOnlyList<GhostFrame> frames)
    {
        _bestGhostLap = frames.OrderBy(f => f.LapTimeSec).ToList();
        _bestLapGhost = _bestGhostLap
            .Select(f => new GhostSample((float)f.LapTimeSec, (float)f.Position.X, (float)f.Position.Y, (float)f.HeadingRad))
            .ToList();
    }

    public GhostSample? SampleBestLapGhost(double lapTimeSec)
    {
        if (_bestLapGhost.Count == 0)
        {
            return null;
        }
        float t = (float)lapTimeSec;
        if (t <= _bestLapGhost[0].LapTime)
        {
            return _bestLapGhost[0];
        }
        int last = _bestLapGhost.Count - 1;
        if (t >= _bestLapGhost[last].LapTime)
        {
            return _bestLapGhost[last];
        }

        int lo = 0;
        int hi = last;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (_bestLapGhost[mid].LapTime <= t) lo = mid;
            else hi = mid;
        }

        var a = _bestLapGhost[lo];
        var b = _bestLapGhost[hi];
        float span = b.LapTime - a.LapTime;
        float frac = span > 1e-6f ? Math.Clamp((t - a.LapTime) / span, 0f, 1f) : 0f;
        double dAngle = NormalizeAngle(b.Heading - a.Heading);

        return new GhostSample(
            LapTime: t,
            X: a.X + (b.X - a.X) * frac,
            Y: a.Y + (b.Y - a.Y) * frac,
            Heading: (float)(a.Heading + dAngle * frac));
    }

    public GhostFrame? SampleGhostFrame(double lapTimeSec)
    {
        if (_bestGhostLap.Count == 0)
        {
            return null;
        }
        if (lapTimeSec <= _bestGhostLap[0].LapTimeSec)
        {
            return _bestGhostLap[0];
        }
        int last = _bestGhostLap.Count - 1;
        if (lapTimeSec >= _bestGhostLap[last].LapTimeSec)
        {
            return _bestGhostLap[last];
        }

        // Búsqueda binaria sobre LapTimeSec
        int lo = 0;
        int hi = last;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (_bestGhostLap[mid].LapTimeSec <= lapTimeSec) lo = mid;
            else hi = mid;
        }

        var a = _bestGhostLap[lo];
        var b = _bestGhostLap[hi];
        double span = b.LapTimeSec - a.LapTimeSec;
        double frac = span > 1e-6 ? Math.Clamp((lapTimeSec - a.LapTimeSec) / span, 0.0, 1.0) : 0.0;
        double dAngle = NormalizeAngle(b.HeadingRad - a.HeadingRad);

        return new GhostFrame(
            LapTimeSec: lapTimeSec,
            Position: Vec2.Lerp(a.Position, b.Position, frac),
            HeadingRad: a.HeadingRad + dAngle * frac,
            SpeedKmh: a.SpeedKmh + (b.SpeedKmh - a.SpeedKmh) * frac,
            DrsActive: frac < 0.5 ? a.DrsActive : b.DrsActive);
    }

    /// <summary>
    /// Inicia una sesión de Clasificación a 1 vuelta que determinará la parrilla de salida.
    /// </summary>
    public void StartQualifying()
    {
        IsQualifyingSession = true;
        QualifyingFinished = false;
        _qualifyingResults.Clear();
        TotalLaps = 1;
        LightsOut = true;
        RedLightsCount = 0;
        RaceFinished = false;
        _finishedEmitted = false;
        ElapsedRaceTime = 0.0;
        Flag = RaceFlag.Green;

        double startT = TrackSpline.WrapT(0.96);
        var sample = Spline.SampleAt(startT);
        PlayerCar.Position = sample.Position;
        PlayerCar.HeadingRad = sample.Tangent.AngleRad;
        PlayerCar.Velocity = sample.Tangent * (120.0 / 3.6);
        PlayerCar.SpeedKmh = 120.0;
        PlayerCar.FrontWingHealth = 1.0;
        PlayerCar.FuelKg = 12.0;
        PlayerCar.ErsCharge = 100.0;
        PlayerCar.ResetWheels(TireCatalog.Get(PlayerCar.Compound).OptimalTempMinC + 5.0);
        PlayerCar.Lap = 1;
        PlayerCar.NormalizedT = startT;
        PlayerCar.PrevNormalizedT = startT;
        PlayerCar.TotalProgress = startT - 1.0;
        PlayerCar.CurrentLapTime = 0.0;
        PlayerCar.BestLapTime = 0.0;
        PlayerCar.TotalRaceTime = 0.0;
        PlayerCar.Finished = false;

        AddRadio("INGENIERO", $"CLASIFICACIÓN A 1 VUELTA en {Circuit.Name}. ¡Haz tu mejor vuelta para conseguir la POLE!", "INFO");
        UpdateStandings();
    }

    /// <summary>
    /// Calcula la parrilla inicial de 20 coches combinando la vuelta del jugador y tiempos simulados para la IA.
    /// </summary>
    public IReadOnlyList<QualifyingResult> ComputeQualifyingGrid(double? playerLapTimeOverride = null)
    {
        double baseLapSec = Math.Clamp(Circuit.LengthM / 58.0, 62.0, 125.0);
        var qRng = new Random(Seed ^ 0x51A7);
        var list = new List<QualifyingResult>(Cars.Count);

        for (int i = 0; i < Cars.Count; i++)
        {
            var car = Cars[i];
            double skillFactor = 1.0 / Math.Clamp(car.Profile.PaceSkill, 0.90, 1.06);
            double aeroFactor = 1.0 / Math.Clamp((car.Team.EngineRating + car.Team.AeroRating) * 0.5, 0.95, 1.05);
            double wetPenalty = Wetness * (0.14 - 0.06 * car.Profile.WetSkill);
            double variance = (qRng.NextDouble() - 0.5) * (1.2 - car.Profile.ConsistencySkill * 0.6);
            double simLap = baseLapSec * skillFactor * aeroFactor * (1.0 + wetPenalty) + variance;

            double finalLap = car.IsPlayer
                ? (playerLapTimeOverride ?? (car.BestLapTime > 12.0 ? car.BestLapTime : (car.CurrentLapTime > 12.0 ? car.CurrentLapTime : simLap)))
                : simLap;

            list.Add(new QualifyingResult(
                GridPosition: 0,
                Code: car.Code,
                DriverName: car.DriverName,
                TeamId: car.TeamId,
                LapTimeSec: finalLap,
                IsPlayer: car.IsPlayer));
        }

        var sorted = list
            .OrderBy(r => r.LapTimeSec)
            .Select((r, idx) => r with { GridPosition = idx + 1 })
            .ToList();

        _qualifyingResults.Clear();
        _qualifyingResults.AddRange(sorted);
        return _qualifyingResults;
    }

    /// <summary>
    /// Ejecuta el formato completo de clasificación Q1/Q2/Q3 y guarda el resultado.
    /// </summary>
    public QualifyingWeekendResult RunWeekendQualifying(int? seedOverride = null)
    {
        var drivers = Cars.Select(c => c.Profile).ToList();
        var result = QualifyingSimulator.Run(
            Circuit,
            drivers,
            Weather,
            seedOverride ?? Seed,
            playerDriverCode: PlayerCar.Code);
        LastWeekendQualifying = result;
        _qualifyingResults.Clear();
        _qualifyingResults.AddRange(result.StartingGrid);
        AddRadio("DIRECCIÓN", $"Q1/Q2/Q3 completada. Pole: {result.PoleDriverCode} ({FormatLapTime(result.PoleLapTimeSec)}). Sales P{result.StartingGrid.FirstOrDefault(r => r.IsPlayer)?.GridPosition ?? PlayerCar.StartingPosition}.", "INFO");
        return result;
    }

    /// <summary>
    /// Aplica una parrilla de salida ya calculada (por ejemplo desde QualifyingSimulator).
    /// </summary>
    public void ApplyQualifyingGrid(IReadOnlyList<QualifyingResult> grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        _qualifyingResults.Clear();
        _qualifyingResults.AddRange(grid);
        ApplyQualifyingGridAndStartRace(playerLapTimeOverride: null);
    }

    /// <summary>
    /// Aplica los resultados de Clasificación a 1 vuelta como parrilla inicial y lanza la secuencia de salida.
    /// </summary>
    public void ApplyQualifyingGridAndStartRace(double? playerLapTimeOverride = null)
    {
        var grid = _qualifyingResults.Count == Cars.Count && playerLapTimeOverride == null
            ? _qualifyingResults.ToList()
            : ComputeQualifyingGrid(playerLapTimeOverride).ToList();

        var carByCode = Cars.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        TotalLaps = Circuit.ResolveLapCount(LengthPreset);
        IsQualifyingSession = false;
        QualifyingFinished = false;
        RaceFinished = false;
        _finishedEmitted = false;
        ElapsedRaceTime = 0.0;
        StartSequenceTimer = 0.0;
        LightsOut = false;
        RedLightsCount = 1;
        _lastLightsCount = 1;
        Flag = RaceFlag.Green;

        for (int i = 0; i < grid.Count; i++)
        {
            if (!carByCode.TryGetValue(grid[i].Code, out var car)) continue;
            double slotDistM = 14.0 + i * 9.5;
            double startT = TrackSpline.WrapT(1.0 - slotDistM / Spline.TotalLengthM);
            double lateral = (i % 2 == 0 ? -1.0 : 1.0) * Math.Min(3.4, Circuit.TrackWidthM * 0.24);
            var sample = Spline.SampleAt(startT);

            car.Position = sample.Position + sample.Normal * lateral;
            car.HeadingRad = sample.Tangent.AngleRad;
            car.Velocity = Vec2.Zero;
            car.SpeedKmh = 0.0;
            car.SlipAngleDeg = 0.0;
            car.FrontWingHealth = 1.0;
            car.FuelKg = Math.Clamp(TotalLaps * 1.45, 16.0, 108.0);
            car.ErsCharge = 85.0;
            car.ResetWheels(TireCatalog.Get(car.Compound).OptimalTempMinC - 4.0);
            car.Lap = 1;
            car.NormalizedT = startT;
            car.PrevNormalizedT = startT;
            car.TotalProgress = startT - 1.0;
            car.CurrentLapTime = 0.0;
            car.TotalRaceTime = 0.0;
            car.StartingPosition = i + 1;
            car.PositionOrder = i + 1;
            car.Finished = false;
            car.InPitLane = false;
            car.PitRequested = false;
            car.PitTimer = 0.0;
            car.AiPreferredOffsetM = lateral * 0.55;
        }

        AddRadio("DIRECCIÓN", $"Parrilla aplicada según Clasificación: {PlayerCar.Code} sale P{PlayerCar.StartingPosition}. ¡Preparando 5 luces rojas!", "INFO");
        UpdateStandings();
    }

    public void Step(double dt, DriverInput playerInput) => Step(dt, playerInput, _pendingPlayer2Input);

    public void Step(double dt, DriverInput player1Input, DriverInput player2Input)
    {
        if (Paused || dt <= 0.0)
        {
            return;
        }

        if (_wingRadioCooldown > 0.0)
        {
            _wingRadioCooldown -= dt;
        }

        // Secuencia de 5 luces rojas
        if (!LightsOut)
        {
            StartSequenceTimer += dt;
            if (StartSequenceTimer < 4.0)
            {
                RedLightsCount = Math.Clamp(1 + (int)Math.Floor(StartSequenceTimer / 0.8), 1, 5);
                if (RedLightsCount != _lastLightsCount)
                {
                    _lastLightsCount = RedLightsCount;
                }
            }
            else if (StartSequenceTimer >= 4.45)
            {
                LightsOut = true;
                RedLightsCount = 0;
                AddRadio("DIRECCIÓN", "¡SE APAGAN LAS LUCES! ¡Arranca el Gran Premio!", "INFO");
            }
        }
        else if (!RaceFinished)
        {
            ElapsedRaceTime += dt;
        }

        UpdateWeather(dt);
        UpdateDynamicFlags(dt);
        UpdateSlipstreamAndDrs();

        // Actualizar todos los coches
        for (int i = 0; i < Cars.Count; i++)
        {
            var car = Cars[i];
            if (car.PitTimer > 0.0)
            {
                car.PitTimer -= dt;
                if (car.PitTimer <= 0.0)
                {
                    CompletePitStop(car);
                }
            }

            DriverInput input = car.IsPlayer
                ? player1Input
                : (car.IsPlayer2 ? player2Input : ComputeAiInput(car, dt));

            double wingBefore = car.FrontWingHealth;
            CarPhysics.Step(car, input, Circuit, Spline, Wetness, Flag, LightsOut && !car.Finished, dt);
            double wingDelta = wingBefore - car.FrontWingHealth;
            if (car.IsPlayer && wingDelta > 0.015 && _wingRadioCooldown <= 0.0)
            {
                _wingRadioCooldown = 3.5;
                AddRadio("INGENIERO", $"Daño en alerón delantero ({car.FrontWingHealth * 100:0}%). Se reparará en tu próximo BOX.", "WARN");
            }

            // Posible despliegue automático de VSC / Safety Car tras impacto fuerte contra barrera
            if (LightsOut && !RaceFinished &&
                Mode is RaceMode.GranPremio or RaceMode.Campeonato &&
                Neutralization == RaceNeutralization.None &&
                ElapsedRaceTime > 6.0 &&
                wingDelta >= 0.12 && car.ImpactFlash >= 0.99 &&
                _rng.NextDouble() < 0.35)
            {
                if (_rng.NextDouble() < 0.5)
                {
                    DeploySafetyCar(16.0);
                }
                else
                {
                    DeployVsc(11.0);
                }
            }

            // Gestión de advertencias de límites de pista (cooldown >= 2.0 s; sin penalizar bajo SC/VSC)
            if (car.TrackLimitCooldownSec > 0.0)
            {
                car.TrackLimitCooldownSec = Math.Max(0.0, car.TrackLimitCooldownSec - dt);
            }
            if (LightsOut && !car.Finished && !car.InPitLane &&
                Neutralization == RaceNeutralization.None &&
                car.SpeedKmh > 30.0 &&
                SurfaceModel.IsOffTrack(car.Surface))
            {
                RegisterTrackLimitViolation(car);
            }

            UpdateCarProgressAndSectors(car, dt);
            CheckPitLane(car);
        }

        if (LightsOut && Cars.Count > 1)
        {
            ResolveCarCollisions();
        }

        if (LightsOut && !RaceFinished && PlayerCar.TotalProgress >= 0.0)
        {
            RecordGhostSample(dt);
        }

        UpdateStandings();
        CheckRaceFinish();
    }

    public IReadOnlyList<StandingEntry> GetStandings()
    {
        var ordered = Cars.OrderBy(c => c.PositionOrder).ToArray();
        var list = new List<StandingEntry>(ordered.Length);
        for (int i = 0; i < ordered.Length; i++)
        {
            var c = ordered[i];
            list.Add(new StandingEntry(
                Position: c.PositionOrder,
                Code: c.Code,
                DriverName: c.DriverName,
                TeamName: c.TeamName,
                PrimaryHex: c.PrimaryHex,
                Compound: c.Compound,
                PitStops: c.PitStops,
                GapToLeaderSec: c.GapToLeaderSec,
                IntervalSec: c.IntervalSec,
                BestLapTime: c.BestLapTime,
                AverageWear: c.AverageWear,
                Lap: c.Lap,
                InPitLane: c.InPitLane,
                Finished: c.Finished,
                IsPlayer: c.IsPlayer,
                HasFastestLap: c.HasFastestLap));
        }
        return list;
    }

    public RaceSummary BuildSummary() => new(
        CircuitId: Circuit.Id,
        CircuitName: Circuit.Name,
        Mode: Mode,
        TotalLaps: TotalLaps,
        PlayerPosition: PlayerCar.PositionOrder,
        PlayerBestLap: PlayerCar.BestLapTime,
        PlayerTotalTime: PlayerCar.TotalRaceTime,
        PlayerPitStops: PlayerCar.PitStops,
        FastestLapCode: FastestLapCode,
        FastestLapTime: FastestLapTime,
        Classification: GetStandings());

    public static string FormatLapTime(double seconds)
    {
        if (seconds <= 0.0 || double.IsNaN(seconds))
        {
            return "--:--.---";
        }
        int mins = (int)(seconds / 60.0);
        double rem = seconds - mins * 60.0;
        return $"{mins}:{rem:00.000}";
    }

    public static string FormatWeather(WeatherState w) => w switch
    {
        WeatherState.Seco => "Seco",
        WeatherState.Nublado => "Nublado",
        WeatherState.LluviaLigera => "Lluvia ligera",
        WeatherState.LluviaIntensa => "Lluvia intensa",
        _ => "Seco"
    };

    private static double WeatherToTargetWetness(WeatherState w) => w switch
    {
        WeatherState.Seco => 0.0,
        WeatherState.Nublado => 0.04,
        WeatherState.LluviaLigera => 0.45,
        WeatherState.LluviaIntensa => 0.90,
        _ => 0.0
    };

    private static TireCompound ChooseStartingTire(WeatherState weather, int gridIndex) => weather switch
    {
        WeatherState.LluviaIntensa => TireCompound.Wet,
        WeatherState.LluviaLigera => TireCompound.Intermediate,
        _ => gridIndex % 3 == 0 ? TireCompound.Soft : (gridIndex % 3 == 1 ? TireCompound.Medium : TireCompound.Hard)
    };

    private void UpdateWeather(double dt)
    {
        double targetWet = WeatherToTargetWetness(Weather);
        Wetness += (targetWet - Wetness) * Math.Clamp(0.06 * dt, 0.0, 1.0);

        if (!LightsOut || RaceFinished || Mode == RaceMode.Clasificacion)
        {
            return;
        }

        _weatherTimer += dt;
        if (_weatherTimer >= 38.0)
        {
            _weatherTimer = 0.0;
            if (_rng.NextDouble() < Circuit.RainProbability * 0.45)
            {
                var next = Weather switch
                {
                    WeatherState.Seco => WeatherState.Nublado,
                    WeatherState.Nublado => WeatherState.LluviaLigera,
                    WeatherState.LluviaLigera => _rng.NextDouble() < 0.5 ? WeatherState.LluviaIntensa : WeatherState.Nublado,
                    _ => WeatherState.LluviaLigera
                };
                if (next != Weather)
                {
                    Weather = next;
                    AddRadio("INGENIERO", $"Cambio climático: {FormatWeather(next)}. Evalúa cambio de compuestos.", next >= WeatherState.LluviaLigera ? "WARN" : "INFO");
                }
            }
        }
    }

    private void UpdateDynamicFlags(double dt)
    {
        if (RaceFinished)
        {
            Flag = RaceFlag.Checkered;
            Neutralization = RaceNeutralization.None;
            NeutralizationRemainingSec = 0.0;
            return;
        }

        if (NeutralizationRemainingSec > 0.0)
        {
            NeutralizationRemainingSec = Math.Max(0.0, NeutralizationRemainingSec - dt);
        }

        if (_flagTimer > 0.0)
        {
            _flagTimer -= dt;
            if (_flagTimer <= 0.0 && Flag is RaceFlag.Yellow or RaceFlag.Vsc or RaceFlag.SafetyCar or RaceFlag.Blue)
            {
                Flag = RaceFlag.Green;
                Neutralization = RaceNeutralization.None;
                NeutralizationRemainingSec = 0.0;
                AddRadio("DIRECCIÓN", "Pista despejada. Bandera verde.", "INFO");
            }
        }
    }

    private void UpdateSlipstreamAndDrs()
    {
        // Rebufo aerodinámico directo: otro coche delante en < 35 m y alineado en < 22°
        double cosAngle = Math.Cos(SlipstreamMaxAngleRad);
        for (int i = 0; i < Cars.Count; i++)
        {
            var car = Cars[i];
            bool inSlipstream = false;
            if (!car.InPitLane && !car.Finished)
            {
                var fwd = Vec2.FromAngle(car.HeadingRad);
                for (int j = 0; j < Cars.Count; j++)
                {
                    if (i == j) continue;
                    var ahead = Cars[j];
                    if (ahead.InPitLane || ahead.Finished) continue;

                    var delta = ahead.Position - car.Position;
                    double dist = delta.Length;
                    if (dist <= 2.5 || dist >= SlipstreamMaxDistanceM) continue;

                    var dirToAhead = delta / dist;
                    double coneDot = fwd.Dot(dirToAhead);
                    if (coneDot < cosAngle) continue;

                    var aheadFwd = Vec2.FromAngle(ahead.HeadingRad);
                    double alignDot = fwd.Dot(aheadFwd);
                    if (alignDot >= cosAngle)
                    {
                        inSlipstream = true;
                        break;
                    }
                }
            }
            car.InSlipstream = inSlipstream;
        }

        // Ordenar por progreso total para disponibilidad de DRS (< 1.0 s)
        var ordered = Cars.OrderByDescending(c => c.TotalProgress).ToArray();
        for (int i = 0; i < ordered.Length; i++)
        {
            var car = ordered[i];
            bool inDrsZone = IsInsideAnyDrsZone(car.NormalizedT);
            bool hasGapUnderOneSec = Mode is RaceMode.Clasificacion or RaceMode.Contrarreloj || IsQualifyingSession;

            if (!hasGapUnderOneSec && i > 0 && !car.InPitLane)
            {
                for (int j = i - 1; j >= Math.Max(0, i - 3); j--)
                {
                    var ahead = ordered[j];
                    if (ahead.InPitLane) continue;
                    double distM = Spline.DistanceAlongTrackM(car.NormalizedT, ahead.NormalizedT);
                    if (distM > 5.0 && distM < 85.0)
                    {
                        double speedMs = Math.Max(22.0, car.SpeedKmh / 3.6);
                        if (distM / speedMs <= 1.0)
                        {
                            hasGapUnderOneSec = true;
                            break;
                        }
                    }
                }
            }

            car.DrsAvailable = inDrsZone && hasGapUnderOneSec && !car.InPitLane && Wetness < 0.25 && Flag is RaceFlag.Green or RaceFlag.Blue;
            if (!car.DrsAvailable)
            {
                car.DrsActive = false;
            }
        }
    }

    private void ResolveCarCollisions()
    {
        double minDist = CarCollisionRadiusM * 2.0;
        double minDistSq = minDist * minDist;
        for (int i = 0; i < Cars.Count; i++)
        {
            var a = Cars[i];
            if (a.InPitLane || a.Finished || a.PitTimer > 0.0) continue;

            for (int j = i + 1; j < Cars.Count; j++)
            {
                var b = Cars[j];
                if (b.InPitLane || b.Finished || b.PitTimer > 0.0) continue;

                var delta = b.Position - a.Position;
                double distSq = delta.LengthSquared;
                if (distSq >= minDistSq || distSq < 1e-8) continue;

                double dist = Math.Sqrt(distSq);
                var normal = delta / dist;
                double overlap = minDist - dist;

                // Separación simétrica
                a.Position -= normal * (overlap * 0.5);
                b.Position += normal * (overlap * 0.5);

                // Impulso elástico suave
                double closingSpeed = (b.Velocity - a.Velocity).Dot(normal);
                if (closingSpeed < 0.0)
                {
                    const double restitution = 0.25;
                    double jImpulse = -(1.0 + restitution) * closingSpeed * 0.5;
                    a.Velocity -= normal * jImpulse;
                    b.Velocity += normal * jImpulse;
                    a.SpeedKmh = a.Velocity.Length * 3.6;
                    b.SpeedKmh = b.Velocity.Length * 3.6;

                    double impactSpeed = -closingSpeed;
                    if (impactSpeed > 6.0)
                    {
                        double dmg = Math.Clamp((impactSpeed - 6.0) * 0.014, 0.025, 0.22);
                        a.BodyDamage = Math.Clamp(a.BodyDamage + dmg * 0.5, 0.0, 1.0);
                        b.BodyDamage = Math.Clamp(b.BodyDamage + dmg * 0.5, 0.0, 1.0);
                        a.ImpactFlash = 1.0;
                        b.ImpactFlash = 1.0;
                        bool aNoseHit = Vec2.FromAngle(a.HeadingRad).Dot(normal) > 0.2;
                        bool bNoseHit = Vec2.FromAngle(b.HeadingRad).Dot(-normal) > 0.2;

                        if (aNoseHit) a.FrontWingHealth = Math.Clamp(a.FrontWingHealth - dmg, 0.0, 1.0);
                        if (bNoseHit) b.FrontWingHealth = Math.Clamp(b.FrontWingHealth - dmg, 0.0, 1.0);
                        if (!aNoseHit && !bNoseHit)
                        {
                            a.FrontWingHealth = Math.Clamp(a.FrontWingHealth - dmg * 0.5, 0.0, 1.0);
                            b.FrontWingHealth = Math.Clamp(b.FrontWingHealth - dmg * 0.5, 0.0, 1.0);
                        }

                        if ((a.IsPlayer || b.IsPlayer) && _wingRadioCooldown <= 0.0)
                        {
                            _wingRadioCooldown = 3.5;
                            AddRadio("INGENIERO", $"¡Contacto! Integridad del alerón delantero: {PlayerCar.FrontWingHealth * 100:0}%.", "WARN");
                        }
                    }
                }
            }
        }
    }

    private void RecordGhostSample(double dt)
    {
        _ghostSampleAccum += dt;
        if (_currentGhostFrames.Count == 0 || _ghostSampleAccum >= GhostSampleIntervalSec)
        {
            _ghostSampleAccum = 0.0;
            _currentGhostFrames.Add(new GhostFrame(
                LapTimeSec: PlayerCar.CurrentLapTime,
                Position: PlayerCar.Position,
                HeadingRad: PlayerCar.HeadingRad,
                SpeedKmh: PlayerCar.SpeedKmh,
                DrsActive: PlayerCar.DrsActive));
        }

        _bestLapGhostAccum += dt;
        if (_currentGhostSamples.Count == 0 || _bestLapGhostAccum >= BestLapGhostIntervalSec)
        {
            _bestLapGhostAccum = 0.0;
            _currentGhostSamples.Add(new GhostSample(
                LapTime: (float)PlayerCar.CurrentLapTime,
                X: (float)PlayerCar.Position.X,
                Y: (float)PlayerCar.Position.Y,
                Heading: (float)PlayerCar.HeadingRad));
        }
    }

    private bool IsInsideAnyDrsZone(double normalizedT)
    {
        double t = TrackSpline.WrapT(normalizedT);
        for (int i = 0; i < Circuit.DrsRanges.Count; i++)
        {
            var z = Circuit.DrsRanges[i];
            if (z.StartT <= z.EndT)
            {
                if (t >= z.StartT && t <= z.EndT)
                {
                    return true;
                }
            }
            else
            {
                // Cruza línea de meta
                if (t >= z.StartT || t <= z.EndT)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private DriverInput ComputeAiInput(CarState car, double dt)
    {
        // Estrategia de parada en boxes IA por desgaste o lluvia
        if (!car.InPitLane && !car.PitRequested && car.Lap >= 1 && car.Lap < TotalLaps && car.Lap - car.LastPitLap >= 2)
        {
            if (Wetness >= 0.72 && car.Compound != TireCompound.Wet)
            {
                car.PitRequested = true;
                car.PitCompound = TireCompound.Wet;
            }
            else if (Wetness >= 0.30 && Wetness < 0.72 && car.Compound is not TireCompound.Intermediate and not TireCompound.Wet)
            {
                car.PitRequested = true;
                car.PitCompound = TireCompound.Intermediate;
            }
            else if (Wetness < 0.12 && TireCatalog.Get(car.Compound).IsWetCompound)
            {
                car.PitRequested = true;
                car.PitCompound = car.AverageWear < 25 ? TireCompound.Soft : TireCompound.Medium;
            }
            else if (car.AverageWear > 76.0)
            {
                car.PitRequested = true;
                car.PitCompound = car.Compound == TireCompound.Soft ? TireCompound.Medium : TireCompound.Hard;
            }
        }

        // Búsqueda de punto adelantamiento / trazada
        double lookAheadM = Math.Clamp(22.0 + car.SpeedKmh * 0.25, 22.0, 62.0);
        double targetT = TrackSpline.WrapT(car.NormalizedT + lookAheadM / Spline.TotalLengthM);

        double targetOffset = car.AiPreferredOffsetM;
        if (car.PitRequested && IsNearPitEntry(car.NormalizedT))
        {
            targetOffset = Circuit.PitLaneSide * (Circuit.TrackWidthM * 0.42);
        }
        else
        {
            car.AiOvertakeTimer -= dt;
            var aheadCar = FindClosestCarAhead(car, 28.0);
            if (aheadCar != null && car.AiOvertakeTimer <= 0.0)
            {
                double aheadLat = Spline.ProjectPoint(aheadCar.Position).LateralOffsetM;
                targetOffset = aheadLat >= 0 ? -Circuit.TrackWidthM * 0.28 : Circuit.TrackWidthM * 0.28;
                car.AiOvertakeTimer = 0.8;
            }
        }

        var targetPos = Spline.PointAtOffset(targetT, targetOffset);
        var toTarget = targetPos - car.Position;
        double desiredAngle = toTarget.AngleRad;
        double angleErr = NormalizeAngle(desiredAngle - car.HeadingRad);
        double steer = Math.Clamp(angleErr * 2.35, -1.0, 1.0);

        // Errores ocasionales de la IA (más probables con desgaste, lluvia y poca habilidad)
        bool inMistake = false;
        if (LightsOut && Mode != RaceMode.Clasificacion && !car.InPitLane && ElapsedRaceTime > 8.0)
        {
            if (car.AiMistakeTimer > 0.0)
            {
                car.AiMistakeTimer -= dt;
                inMistake = true;
                steer = Math.Clamp(steer + car.AiMistakeSteer, -1.0, 1.0);
            }
            else
            {
                double skillGap = Math.Clamp(1.08 - car.Profile.PaceSkill, 0.0, 0.3);
                double chancePerSec = 0.0016 + skillGap * 0.01 + car.AverageWear * 0.00004 + Wetness * 0.004;
                if (_rng.NextDouble() < chancePerSec * dt)
                {
                    car.AiMistakeTimer = 0.5 + _rng.NextDouble() * 0.6;
                    car.AiMistakeSteer = (_rng.NextDouble() < 0.5 ? -1.0 : 1.0) * (0.35 + _rng.NextDouble() * 0.3);
                }
            }
        }

        // Mirar curvatura por delante para calcular velocidad segura en curva
        double maxCurv = 0.0;
        for (int step = 1; step <= 4; step++)
        {
            double probeT = TrackSpline.WrapT(car.NormalizedT + (step * 26.0) / Spline.TotalLengthM);
            double c = Math.Abs(Spline.SampleAt(probeT).Curvature);
            if (c > maxCurv) maxCurv = c;
        }

        // Reacción humana escalonada en salida para los coches IA
        if (Mode != RaceMode.Clasificacion && ElapsedRaceTime < car.AiLaunchDelay)
        {
            return new DriverInput(0.0, 0.4, 0.0);
        }

        double grip = CarPhysics.ComputeTireGrip(car, Wetness);
        double skill = car.Profile.PaceSkill * (Wetness > 0.2 ? 0.90 + car.Profile.WetSkill * 0.14 : 1.0);
        double safeSpeedMs = maxCurv > 0.0012
            ? Math.Sqrt(Math.Max(1.0, grip * 13.5 / maxCurv)) * skill
            : 110.0;
        double safeSpeedKmh = Math.Clamp(safeSpeedMs * 3.6 * 0.84, 66.0, 295.0);
        if (Neutralization != RaceNeutralization.None)
        {
            safeSpeedKmh *= NeutralizationSpeedFactor;
        }

        // Regulación suave de pelotón (pack pacing) para mantener duelos visibles sin que todos desaparezcan
        if (Mode != RaceMode.Clasificacion)
        {
            double gapAheadM = (car.TotalProgress - PlayerCar.TotalProgress) * Spline.TotalLengthM;
            if (gapAheadM > 120.0)
            {
                double t = Math.Clamp((gapAheadM - 120.0) / 380.0, 0.0, 1.0);
                double packFactor = 1.0 - (0.26 * t); // mínimo 0.74
                safeSpeedKmh *= packFactor;
            }
            else if (gapAheadM < -200.0)
            {
                double t = Math.Clamp((-gapAheadM - 200.0) / 320.0, 0.0, 1.0);
                double catchFactor = 1.0 + (0.08 * t); // máximo 1.08
                safeSpeedKmh *= catchFactor;
            }
        }

        double throttle = car.SpeedKmh < safeSpeedKmh ? 1.0 : 0.35;
        if (inMistake) throttle *= 0.4;
        if (Mode != RaceMode.Clasificacion && ElapsedRaceTime < 3.5)
        {
            double ramp = 0.68 + 0.22 * Math.Clamp(ElapsedRaceTime / 3.5, 0.0, 1.0);
            throttle *= ramp;
        }
        double brake = car.SpeedKmh > safeSpeedKmh + 10.0 ? Math.Clamp((car.SpeedKmh - safeSpeedKmh) / 65.0, 0.2, 1.0) : 0.0;
        if (brake > 0.15) throttle = 0.0;

        bool ersHold = car.DrsAvailable && car.ErsCharge > 35.0 && maxCurv < 0.003;
        car.ErsMode = ersHold ? ErsMode.Overtake : (car.ErsCharge < 25.0 ? ErsMode.Build : ErsMode.Balanced);

        return new DriverInput(throttle, brake, steer, RequestDrs: car.DrsAvailable, ErsOvertakeHold: ersHold);
    }

    private CarState? FindClosestCarAhead(CarState car, double maxDistM)
    {
        CarState? best = null;
        double bestDist = maxDistM;
        for (int i = 0; i < Cars.Count; i++)
        {
            var other = Cars[i];
            if (ReferenceEquals(other, car) || other.InPitLane) continue;
            double d = Spline.DistanceAlongTrackM(car.NormalizedT, other.NormalizedT);
            if (d > 4.0 && d < bestDist)
            {
                bestDist = d;
                best = other;
            }
        }
        return best;
    }

    private void UpdateCarProgressAndSectors(CarState car, double dt)
    {
        if (!LightsOut || car.Finished)
        {
            return;
        }

        var proj = Spline.ProjectPoint(car.Position);
        double prevT = car.NormalizedT;
        double nextT = proj.NormalizedT;

        car.PrevNormalizedT = prevT;
        car.NormalizedT = nextT;
        car.CurrentLapTime += dt;
        car.TotalRaceTime += dt;

        // Comprobar cruce de línea de meta
        if (prevT > 0.85 && nextT < 0.15)
        {
            if (car.TotalProgress < 0.0)
            {
                // Primer cruce tras la salida desde parrilla
                car.TotalProgress = nextT;
                car.CurrentLapTime = 0.0;
                car.CurrentSectorStartTime = car.TotalRaceTime;
                car.Sector = 1;
                if (car.IsPlayer)
                {
                    _currentGhostFrames.Clear();
                    _currentGhostSamples.Clear();
                    _ghostSampleAccum = 0.0;
                    _bestLapGhostAccum = 0.0;
                }
            }
            else
            {
                // Completar sector 3 y vuelta
                double s3 = car.TotalRaceTime - car.CurrentSectorStartTime;
                car.LastSectorTimes[2] = s3;
                RecordSectorTime(2, s3);

                double lapTime = car.CurrentLapTime;
                bool isNewPersonalBest = lapTime > 12.0 && (car.BestLapTime <= 0.0 || lapTime < car.BestLapTime);
                if (isNewPersonalBest)
                {
                    car.BestLapTime = lapTime;
                    if (car.IsPlayer)
                    {
                        _currentGhostFrames.Add(new GhostFrame(lapTime, car.Position, car.HeadingRad, car.SpeedKmh, car.DrsActive));
                        _bestGhostLap = new List<GhostFrame>(_currentGhostFrames);
                        _currentGhostSamples.Add(new GhostSample((float)lapTime, (float)car.Position.X, (float)car.Position.Y, (float)car.HeadingRad));
                        _bestLapGhost = new List<GhostSample>(_currentGhostSamples);
                        if (Mode == RaceMode.Contrarreloj)
                        {
                            AddRadio("INGENIERO", $"¡Nuevo récord fantasma guardado! {FormatLapTime(lapTime)} ({_bestGhostLap.Count} muestras).", "INFO");
                        }
                    }
                    if (FastestLapTime <= 0.0 || lapTime < FastestLapTime)
                    {
                        FastestLapTime = lapTime;
                        FastestLapCode = car.Code;
                        foreach (var c in Cars) c.HasFastestLap = ReferenceEquals(c, car);
                        if (car.IsPlayer)
                        {
                            AddRadio("INGENIERO", $"¡VUELTA RÁPIDA (Púrpura)! {FormatLapTime(lapTime)}", "INFO");
                        }
                    }
                }

                if (car.IsPlayer)
                {
                    _currentGhostFrames.Clear();
                    _currentGhostSamples.Clear();
                    _ghostSampleAccum = 0.0;
                    _bestLapGhostAccum = 0.0;
                }

                if (car.IsPlayer && IsQualifyingSession && lapTime > 12.0)
                {
                    QualifyingFinished = true;
                    ComputeQualifyingGrid(lapTime);
                    var myRes = _qualifyingResults.FirstOrDefault(r => r.IsPlayer);
                    if (myRes != null)
                    {
                        AddRadio("INGENIERO", $"¡Vuelta Q completada! Clasificas P{myRes.GridPosition} ({FormatLapTime(lapTime)}).", "INFO");
                    }
                }

                car.Lap++;
                car.CurrentLapTime = 0.0;
                car.CurrentSectorStartTime = car.TotalRaceTime;
                car.Sector = 1;

                if (car.Lap > TotalLaps)
                {
                    car.Lap = TotalLaps;
                    car.Finished = true;
                    car.TotalProgress = TotalLaps + nextT;
                }
                else
                {
                    car.TotalProgress = (car.Lap - 1) + nextT;
                }
            }
        }
        else
        {
            if (car.TotalProgress < 0.0)
            {
                car.TotalProgress = nextT - 1.0;
            }
            else
            {
                car.TotalProgress = (car.Lap - 1) + nextT;
            }
        }

        // Actualizar sectores 1 y 2
        double split1 = Circuit.SectorSplits[0];
        double split2 = Circuit.SectorSplits[1];
        if (car.Sector == 1 && prevT < split1 && nextT >= split1 && car.TotalProgress >= 0.0)
        {
            double s1 = car.TotalRaceTime - car.CurrentSectorStartTime;
            car.LastSectorTimes[0] = s1;
            RecordSectorTime(0, s1);
            car.CurrentSectorStartTime = car.TotalRaceTime;
            car.Sector = 2;
        }
        else if (car.Sector == 2 && prevT < split2 && nextT >= split2 && car.TotalProgress >= 0.0)
        {
            double s2 = car.TotalRaceTime - car.CurrentSectorStartTime;
            car.LastSectorTimes[1] = s2;
            RecordSectorTime(1, s2);
            car.CurrentSectorStartTime = car.TotalRaceTime;
            car.Sector = 3;
        }
    }

    private void RecordSectorTime(int sectorIdx, double time)
    {
        if (time <= 2.0) return;
        if (_bestSectorTimes[sectorIdx] <= 0.0 || time < _bestSectorTimes[sectorIdx])
        {
            _bestSectorTimes[sectorIdx] = time;
        }
    }

    private bool IsNearPitEntry(double t)
    {
        double dist = TrackSpline.ForwardDeltaT(t, Circuit.PitEntryT);
        return dist < 0.08 || TrackSpline.ForwardDeltaT(Circuit.PitEntryT, t) < 0.04;
    }

    private void CheckPitLane(CarState car)
    {
        bool crossedPitEntry = car.NormalizedT >= Circuit.PitEntryT
            && car.PrevNormalizedT < Circuit.PitEntryT
            && (car.NormalizedT - car.PrevNormalizedT) < 0.5;
        bool crossedStartFinish = car.PrevNormalizedT > 0.85 && car.NormalizedT < 0.15;

        if (!car.InPitLane && !car.Finished && car.PitRequested && (crossedPitEntry || crossedStartFinish))
        {
            car.InPitLane = true;
            car.PitTargetDuration = DefaultPitStopDurationSec + (_rng.NextDouble() - 0.5) * 0.24;
            car.PitTimer = car.PitTargetDuration;
            car.SpeedKmh = Math.Min(car.SpeedKmh, CarPhysics.PitSpeedLimitKmh);
            if (car.IsPlayer)
            {
                AddRadio("INGENIERO", $"BOXES — Limitador activo (80 km/h). Parada estimada {car.PitTargetDuration:0.0} s.", "INFO");
            }
        }
        else if (car.InPitLane
            && car.PitTimer <= 0.0
            && car.NormalizedT >= Circuit.PitExitT
            && car.PrevNormalizedT < Circuit.PitExitT
            && (car.NormalizedT - car.PrevNormalizedT) < 0.5)
        {
            car.InPitLane = false;
            if (car.IsPlayer)
            {
                AddRadio("INGENIERO", "Saliendo de pit lane. ¡A fondo!", "INFO");
            }
        }
    }

    private void CompletePitStop(CarState car)
    {
        bool wingRepaired = car.FrontWingHealth < 0.99;
        car.PitTimer = 0.0;
        car.PitRequested = false;
        car.Compound = car.PitCompound;
        double freshTemp = TireCatalog.Get(car.Compound).OptimalTempMinC - 2.0;
        car.ResetWheels(freshTemp);
        car.FrontWingHealth = 1.0;
        car.BodyDamage = 0.0;
        car.PitStops++;
        car.LastPitLap = car.Lap;
        if (car.IsPlayer)
        {
            var spec = TireCatalog.Get(car.Compound);
            string repairNote = wingRepaired ? " Alerón delantero reparado al 100%." : "";
            AddRadio("INGENIERO", $"¡Cambio listo ({car.PitTargetDuration:0.0} s)! Sales con {spec.DisplayName}.{repairNote}", "INFO");
        }
    }

    private void UpdateStandings()
    {
        var ordered = Cars
            .OrderByDescending(c => c.Finished ? 1 : 0)
            .ThenByDescending(c => c.Finished ? -(c.TotalRaceTime + c.TimePenaltySeconds) : c.TotalProgress)
            .ToArray();

        var leader = ordered[0];
        double refSpeedMs = Math.Max(48.0, Spline.TotalLengthM / 88.0);

        for (int i = 0; i < ordered.Length; i++)
        {
            var c = ordered[i];
            c.PositionOrder = i + 1;
            if (i == 0)
            {
                c.GapToLeaderSec = 0.0;
                c.IntervalSec = 0.0;
            }
            else if (leader.Finished && c.Finished)
            {
                c.GapToLeaderSec = Math.Max(0.0, (c.TotalRaceTime + c.TimePenaltySeconds) - (leader.TotalRaceTime + leader.TimePenaltySeconds));
                c.IntervalSec = Math.Max(0.0, (c.TotalRaceTime + c.TimePenaltySeconds) - (ordered[i - 1].TotalRaceTime + ordered[i - 1].TimePenaltySeconds));
            }
            else
            {
                double distBehindLeader = Math.Max(0.0, (leader.TotalProgress - c.TotalProgress) * Spline.TotalLengthM);
                double distBehindPrev = Math.Max(0.0, (ordered[i - 1].TotalProgress - c.TotalProgress) * Spline.TotalLengthM);
                c.GapToLeaderSec = distBehindLeader / refSpeedMs;
                c.IntervalSec = distBehindPrev / refSpeedMs;
            }

            // Bandera azul para coches doblados por detrás
            c.UnderBlueFlag = Flag == RaceFlag.Green && (leader.TotalProgress - c.TotalProgress) > 0.92;
        }
    }

    private void CheckRaceFinish()
    {
        if (PlayerCar.Finished && !_finishedEmitted)
        {
            RaceFinished = true;
            _finishedEmitted = true;
            Flag = RaceFlag.Checkered;
            AddRadio("DIRECCIÓN", $"¡Bandera a cuadros! Finalizas P{PlayerCar.PositionOrder} en {Circuit.Name}.", "INFO");
        }
    }

    private void AddRadio(string sender, string text, string severity)
    {
        _radioLog.Add(new RadioMessage(ElapsedRaceTime, sender, text, severity));
        if (_radioLog.Count > 60)
        {
            _radioLog.RemoveAt(0);
        }
    }

    private static double NormalizeAngle(double rad)
    {
        while (rad > Math.PI) rad -= Math.PI * 2.0;
        while (rad < -Math.PI) rad += Math.PI * 2.0;
        return rad;
    }
}
