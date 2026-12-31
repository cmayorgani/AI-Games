namespace F1.Simulation;

public sealed class F1Session
{
    private readonly Random _rng;
    private readonly List<RadioMessage> _radioLog = new();
    private readonly double[] _bestSectorTimes = new double[3];
    private double _weatherTimer;
    private double _flagTimer;
    private bool _finishedEmitted;
    private int _lastLightsCount = -1;

    public CircuitDefinition Circuit { get; }
    public TrackSpline Spline { get; }
    public RaceMode Mode { get; }
    public RaceLengthPreset LengthPreset { get; }
    public int TotalLaps { get; }
    public int Seed { get; }

    public IReadOnlyList<CarState> Cars { get; }
    public CarState PlayerCar { get; }
    public IReadOnlyList<RadioMessage> RadioLog => _radioLog;

    public WeatherState Weather { get; private set; }
    public double Wetness { get; private set; }
    public RaceFlag Flag { get; private set; } = RaceFlag.Green;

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
        int seed = 2026)
    {
        Circuit = circuit;
        Spline = new TrackSpline(circuit.ControlPoints, 360, circuit.LengthM);
        Mode = mode;
        LengthPreset = lengthPreset;
        TotalLaps = mode == RaceMode.Clasificacion ? 3 : circuit.ResolveLapCount(lengthPreset);
        Seed = seed;
        _rng = new Random(seed);

        Weather = initialWeather;
        Wetness = WeatherToTargetWetness(initialWeather);

        var cars = new List<CarState>(20);
        var drivers = TeamCatalog.Drivers;

        // Colocar al jugador en P10 (o P1 en Clasificación) para acción inmediata de adelantamientos
        var ordered = drivers.ToList();
        int playerIdx = ordered.FindIndex(d => string.Equals(d.Code, playerDriverCode, StringComparison.OrdinalIgnoreCase));
        if (playerIdx < 0) playerIdx = 3;
        var playerProfile = ordered[playerIdx];
        ordered.RemoveAt(playerIdx);
        int targetGridSlot = mode == RaceMode.Clasificacion ? 0 : Math.Min(9, ordered.Count);
        ordered.Insert(targetGridSlot, playerProfile);

        for (int i = 0; i < ordered.Count; i++)
        {
            var profile = ordered[i];
            var team = TeamCatalog.GetTeam(profile.TeamId);
            bool isPlayer = i == targetGridSlot;
            TireCompound startTire = isPlayer
                ? playerStartCompound
                : ChooseStartingTire(initialWeather, i);

            double startTemp = TireCatalog.Get(startTire).OptimalTempMinC - 4.0;
            // Parrilla escalonada detrás de la línea de meta
            double slotDistM = 14.0 + i * 9.5;
            double startT = TrackSpline.WrapT(1.0 - slotDistM / Spline.TotalLengthM);
            double lateral = (i % 2 == 0 ? -1.0 : 1.0) * Math.Min(3.4, circuit.TrackWidthM * 0.24);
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
                Profile = profile,
                Team = team,
                Position = sample.Position + sample.Normal * lateral,
                HeadingRad = sample.Tangent.AngleRad,
                Compound = startTire,
                PitCompound = startTire,
                FuelKg = mode == RaceMode.Clasificacion ? 12.0 : Math.Clamp(TotalLaps * 1.45, 16.0, 108.0),
                ErsCharge = 85.0,
                Lap = 1,
                NormalizedT = startT,
                PrevNormalizedT = startT,
                TotalProgress = startT - 1.0, // Negativo antes de cruzar la línea por primera vez
                StartingPosition = i + 1,
                PositionOrder = i + 1,
                AiPreferredOffsetM = lateral * 0.55,
                AiLaunchDelay = isPlayer ? 0.0 : 0.22 + _rng.NextDouble() * 0.56
            };
            car.ResetWheels(startTemp);
            cars.Add(car);
        }

        Cars = cars;
        PlayerCar = cars.First(c => c.IsPlayer);

        if (mode == RaceMode.Clasificacion)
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
            AddRadio("INGENIERO", $"Parrilla lista en {circuit.Name} ({TotalLaps} v.). Preparando secuencia de 5 luces rojas.", "INFO");
        }

        UpdateStandings();
    }

    public void SetPaused(bool paused) => Paused = paused;

    public void TogglePlayerPitRequest()
    {
        PlayerCar.PitRequested = !PlayerCar.PitRequested;
        var spec = TireCatalog.Get(PlayerCar.PitCompound);
        AddRadio(
            "INGENIERO",
            PlayerCar.PitRequested
                ? $"BOX, BOX esta vuelta. Preparando compuesto {spec.DisplayName}."
                : "Entendido, cancelamos parada en boxes. Mantén el ritmo.",
            PlayerCar.PitRequested ? "WARN" : "INFO");
    }

    public void SetPlayerPitCompound(TireCompound compound)
    {
        PlayerCar.PitCompound = compound;
        var spec = TireCatalog.Get(compound);
        AddRadio("INGENIERO", $"Siguiente parada fijada en {spec.DisplayName}.", "INFO");
    }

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

    public void Step(double dt, DriverInput playerInput)
    {
        if (Paused || dt <= 0.0)
        {
            return;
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
                ? playerInput
                : ComputeAiInput(car, dt);

            CarPhysics.Step(car, input, Circuit, Spline, Wetness, Flag, LightsOut && !car.Finished, dt);
            UpdateCarProgressAndSectors(car, dt);
            CheckPitLane(car);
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
            return;
        }

        if (_flagTimer > 0.0)
        {
            _flagTimer -= dt;
            if (_flagTimer <= 0.0 && Flag is RaceFlag.Yellow or RaceFlag.Vsc or RaceFlag.SafetyCar or RaceFlag.Blue)
            {
                Flag = RaceFlag.Green;
                AddRadio("DIRECCIÓN", "Pista despejada. Bandera verde.", "INFO");
            }
        }
    }

    private void UpdateSlipstreamAndDrs()
    {
        // Ordenar por progreso total
        var ordered = Cars.OrderByDescending(c => c.TotalProgress).ToArray();
        for (int i = 0; i < ordered.Length; i++)
        {
            var car = ordered[i];
            bool inDrsZone = IsInsideAnyDrsZone(car.NormalizedT);
            bool hasGapUnderOneSec = Mode == RaceMode.Clasificacion;
            bool inSlipstream = false;

            if (i > 0 && !car.InPitLane)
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
                        }
                        if (distM < 42.0)
                        {
                            var lateralDelta = (ahead.Position - car.Position).Dot(Vec2.FromAngle(car.HeadingRad).PerpRight);
                            if (Math.Abs(lateralDelta) < 5.5)
                            {
                                inSlipstream = true;
                            }
                        }
                    }
                }
            }

            car.InSlipstream = inSlipstream;
            car.DrsAvailable = inDrsZone && hasGapUnderOneSec && !car.InPitLane && Wetness < 0.25 && Flag is RaceFlag.Green or RaceFlag.Blue;
            if (!car.DrsAvailable)
            {
                car.DrsActive = false;
            }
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
            }
            else
            {
                // Completar sector 3 y vuelta
                double s3 = car.TotalRaceTime - car.CurrentSectorStartTime;
                car.LastSectorTimes[2] = s3;
                RecordSectorTime(2, s3);

                double lapTime = car.CurrentLapTime;
                if (lapTime > 12.0 && (car.BestLapTime <= 0.0 || lapTime < car.BestLapTime))
                {
                    car.BestLapTime = lapTime;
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
        if (!car.InPitLane && car.PitRequested && car.NormalizedT >= Circuit.PitEntryT && car.PrevNormalizedT < Circuit.PitEntryT)
        {
            car.InPitLane = true;
            car.PitTargetDuration = 2.1 + _rng.NextDouble() * 1.3;
            car.PitTimer = car.PitTargetDuration;
            car.SpeedKmh = Math.Min(car.SpeedKmh, CarPhysics.PitSpeedLimitKmh);
            if (car.IsPlayer)
            {
                AddRadio("INGENIERO", $"Limitador activo (80 km/h). Parada estimada {car.PitTargetDuration:0.0} s.", "INFO");
            }
        }
        else if (car.InPitLane && car.PitTimer <= 0.0 && car.NormalizedT >= Circuit.PitExitT && car.PrevNormalizedT < Circuit.PitExitT)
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
        car.PitTimer = 0.0;
        car.PitRequested = false;
        car.Compound = car.PitCompound;
        double freshTemp = TireCatalog.Get(car.Compound).OptimalTempMinC - 2.0;
        car.ResetWheels(freshTemp);
        car.PitStops++;
        car.LastPitLap = car.Lap;
        if (car.IsPlayer)
        {
            var spec = TireCatalog.Get(car.Compound);
            AddRadio("INGENIERO", $"¡Cambio listo ({car.PitTargetDuration:0.0} s)! Sales con {spec.DisplayName}.", "INFO");
        }
    }

    private void UpdateStandings()
    {
        var ordered = Cars
            .OrderByDescending(c => c.Finished ? 1 : 0)
            .ThenByDescending(c => c.Finished ? -c.TotalRaceTime : c.TotalProgress)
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
                c.GapToLeaderSec = Math.Max(0.0, c.TotalRaceTime - leader.TotalRaceTime);
                c.IntervalSec = Math.Max(0.0, c.TotalRaceTime - ordered[i - 1].TotalRaceTime);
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
