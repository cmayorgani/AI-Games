using System.Security.Cryptography;

namespace RunHorse.Simulation;

/// <summary>
/// Motor puro C# de carreras hípicas:
/// - SorteoJusto: 100% equiprobable vía CSPRNG Fisher-Yates (sin favoritos ni sesgo de carril).
/// - GrandPrixTactico: resistencia, estilos de ritmo, rebufo (drafting), agotamiento (bonk) y sprint interactivo.
/// </summary>
public sealed class RunHorseSession
{
    public const int MinLanes = 4;
    public const int MaxLanes = 8;
    public const int MinPlayers = 1;
    public const int MaxPlayers = 6;
    public const double SprintDurationSeconds = 7.5;
    public const double SprintSpeedBoost = 1.24;
    public const double SprintStaminaDrainPerSecond = 4.2;
    public const double SprintCooldownSeconds = 4.0;
    public const double SprintMinStamina = 8.0;
    public const double BonkSpeedMultiplier = 0.72;
    public const double DraftingStaminaFactor = 0.62;
    public const double DraftingMinGapMeters = 0.8;
    public const double DraftingMaxGapMeters = 20.0;

    public static readonly int[] CupPointsTable = { 10, 6, 4, 2, 1 };

    private readonly Func<int, int> _randomBelow;
    private readonly List<RunnerState> _runners = new();
    private readonly List<FinishResult> _lastResults = new();
    private readonly List<PhotoFinishFrame> _photoFinishFrames = new();
    private readonly List<CommentaryEntry> _commentary = new();
    private readonly Dictionary<string, StandingsAccumulator> _horseStandings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StandingsAccumulator> _playerStandings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _customHorseNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<LocalPlayerEntry> _players = new();
    private readonly List<string> _activeHorseIds = new();

    private double _elapsedSeconds;
    private double _nextSnapshotSeconds;
    private bool _openingAnnounced;
    private bool _midRaceAnnounced;
    private bool _finalStretchAnnounced;
    private string? _lastLeaderId;
    private double _leadChangeCooldown;
    private int _fairMarginMsBase;
    private double _fairNominalSeconds;

    public RaceMode Mode { get; private set; }
    public TournamentFormat Format { get; private set; }
    public TrackConfig Track { get; private set; }
    public RacePhase Phase { get; private set; } = RacePhase.Setup;
    public int LaneCount { get; private set; }
    public int CurrentRaceNumber { get; private set; }
    public int TotalRacesInFormat => (int)Format;
    public bool IsCupComplete => Phase == RacePhase.Finished && CurrentRaceNumber >= TotalRacesInFormat;
    public bool IsRunning => Phase is RacePhase.Opening or RacePhase.MidRace or RacePhase.FinalStretch;
    public string? SelectedHorseId { get; private set; }
    public double VisualTimeScale { get; private set; } = 6.5;

    public double ElapsedSeconds => _elapsedSeconds;
    public long ElapsedRaceTimeMs => (long)Math.Round(_elapsedSeconds * 1000.0);
    public IReadOnlyList<RunnerState> Runners => _runners;
    public IReadOnlyList<FinishResult> LastRaceResults => _lastResults;
    public IReadOnlyList<PhotoFinishFrame> PhotoFinishFrames => _photoFinishFrames;
    public IReadOnlyList<CommentaryEntry> CommentaryLog => _commentary;
    public IReadOnlyList<LocalPlayerEntry> Players => _players;
    public string ModeLabel => Mode == RaceMode.SorteoJusto ? "Sorteo Justo (CSPRNG)" : "Grand Prix Táctico";

    public RunHorseSession(Func<int, int>? randomBelow = null)
    {
        _randomBelow = randomBelow ?? (maxExclusive => RandomNumberGenerator.GetInt32(0, maxExclusive));
        Mode = RaceMode.SorteoJusto;
        Format = TournamentFormat.SingleRace;
        Track = TrackConfig.Default;
        LaneCount = 6;
    }

    /// <summary>
    /// Mezcla Fisher-Yates usando CSPRNG (RandomNumberGenerator.GetInt32) por defecto.
    /// Preserva exactamente el conjunto único de elementos.
    /// </summary>
    public static List<T> ShuffleCsprng<T>(IReadOnlyList<T> items, Func<int, int>? randomBelow = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        var rng = randomBelow ?? (maxExclusive => RandomNumberGenerator.GetInt32(0, maxExclusive));
        var copy = new List<T>(items);

        for (int i = copy.Count - 1; i > 0; i--)
        {
            int j = rng(i + 1);
            if (j < 0 || j > i)
            {
                throw new ArgumentOutOfRangeException(nameof(randomBelow), "El generador aleatorio devolvió un índice inválido.");
            }

            (copy[i], copy[j]) = (copy[j], copy[i]);
        }

        return copy;
    }

    public static int PointsForRank(int rank)
    {
        if (rank <= 0 || rank > CupPointsTable.Length)
        {
            return 0;
        }

        return CupPointsTable[rank - 1];
    }

    public void ConfigureTournament(
        RaceMode mode,
        TournamentFormat format,
        TrackConfig track,
        int laneCount,
        IReadOnlyList<string>? horseIds = null,
        IReadOnlyList<LocalPlayerEntry>? players = null,
        IReadOnlyDictionary<string, string>? customHorseNames = null,
        string? selectedHorseId = null)
    {
        if (laneCount < MinLanes || laneCount > MaxLanes)
        {
            throw new ArgumentOutOfRangeException(nameof(laneCount), $"Los carriles deben estar entre {MinLanes} y {MaxLanes}.");
        }

        ArgumentNullException.ThrowIfNull(track);

        Mode = mode;
        Format = format;
        Track = track;
        LaneCount = laneCount;
        CurrentRaceNumber = 0;
        _horseStandings.Clear();
        _playerStandings.Clear();
        _customHorseNames.Clear();
        _players.Clear();
        _activeHorseIds.Clear();
        _runners.Clear();
        _lastResults.Clear();
        _photoFinishFrames.Clear();
        _commentary.Clear();

        if (customHorseNames != null)
        {
            foreach (var kv in customHorseNames)
            {
                if (!string.IsNullOrWhiteSpace(kv.Value))
                {
                    _customHorseNames[kv.Key] = kv.Value.Trim();
                }
            }
        }

        if (players != null && players.Count > 0)
        {
            if (players.Count < MinPlayers || players.Count > MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(players), $"El modo local admite entre {MinPlayers} y {MaxPlayers} jugadores.");
            }

            foreach (var p in players)
            {
                string cleanName = string.IsNullOrWhiteSpace(p.Name) ? $"Jugador {_players.Count + 1}" : p.Name.Trim();
                var horse = HorseCatalog.GetById(p.HorseId);
                _players.Add(new LocalPlayerEntry(cleanName, horse.Id, p.Pace));
                _playerStandings[cleanName] = new StandingsAccumulator(
                    Key: $"player:{cleanName}",
                    Label: cleanName,
                    HorseId: horse.Id,
                    ColorHex: horse.ColorHex,
                    IsPlayer: true);
            }
        }

        // Construir la lista única de caballos participantes respetando carriles y jugadores
        var selectedIds = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (horseIds != null)
        {
            foreach (var id in horseIds)
            {
                var profile = HorseCatalog.GetById(id);
                if (seen.Add(profile.Id) && selectedIds.Count < laneCount)
                {
                    selectedIds.Add(profile.Id);
                }
            }
        }

        foreach (var player in _players)
        {
            if (seen.Add(player.HorseId) && selectedIds.Count < laneCount)
            {
                selectedIds.Add(player.HorseId);
            }
        }

        foreach (var profile in HorseCatalog.All)
        {
            if (selectedIds.Count >= laneCount)
            {
                break;
            }

            if (seen.Add(profile.Id))
            {
                selectedIds.Add(profile.Id);
            }
        }

        _activeHorseIds.AddRange(selectedIds);

        foreach (var id in _activeHorseIds)
        {
            var profile = HorseCatalog.GetById(id);
            string displayName = HorseCatalog.ResolveDisplayName(id, _customHorseNames);
            _horseStandings[id] = new StandingsAccumulator(
                Key: $"horse:{id}",
                Label: displayName,
                HorseId: id,
                ColorHex: profile.ColorHex,
                IsPlayer: false);
        }

        if (!string.IsNullOrWhiteSpace(selectedHorseId) && seen.Contains(selectedHorseId))
        {
            SelectedHorseId = HorseCatalog.GetById(selectedHorseId).Id;
        }
        else if (_players.Count > 0)
        {
            SelectedHorseId = _players[0].HorseId;
        }
        else
        {
            SelectedHorseId = _activeHorseIds[0];
        }

        // Ajustar velocidad visual según distancia para mantener carreras ágiles y emocionantes
        VisualTimeScale = track.Distance switch
        {
            RaceDistance.Sprint1000 => 6.2,
            RaceDistance.Mile1600 => 7.0,
            RaceDistance.Classic2400 => 7.8,
            _ => 6.5
        };

        Phase = RacePhase.Setup;
    }

    public void SelectHorse(string horseId)
    {
        var profile = HorseCatalog.GetById(horseId);
        SelectedHorseId = profile.Id;
        foreach (var runner in _runners)
        {
            runner.IsPlayerSelected = string.Equals(runner.Profile.Id, profile.Id, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetHorsePace(string horseId, PaceStyle pace)
    {
        var runner = _runners.FirstOrDefault(r => string.Equals(r.Profile.Id, horseId, StringComparison.OrdinalIgnoreCase));
        if (runner != null)
        {
            runner.Pace = pace;
        }
    }

    public void SetTrackCondition(TrackCondition condition)
    {
        Track = Track with { Condition = condition };
    }

    public void StartNextRace()
    {
        if (_activeHorseIds.Count == 0)
        {
            ConfigureTournament(Mode, Format, Track, LaneCount);
        }

        if (CurrentRaceNumber >= TotalRacesInFormat && Phase == RacePhase.Finished)
        {
            CurrentRaceNumber = 0;
            foreach (var acc in _horseStandings.Values)
            {
                acc.Reset();
            }
            foreach (var acc in _playerStandings.Values)
            {
                acc.Reset();
            }
        }

        CurrentRaceNumber++;
        _elapsedSeconds = 0.0;
        _nextSnapshotSeconds = 0.0;
        _openingAnnounced = false;
        _midRaceAnnounced = false;
        _finalStretchAnnounced = false;
        _lastLeaderId = null;
        _leadChangeCooldown = 0.0;

        _runners.Clear();
        _lastResults.Clear();
        _photoFinishFrames.Clear();
        _commentary.Clear();

        // Carriles siempre mezclados con Fisher-Yates CSPRNG
        var laneOrder = ShuffleCsprng(_activeHorseIds, _randomBelow);
        // Orden objetivo para Sorteo Justo: permutación CSPRNG 100% equiprobable
        var fairOrder = ShuffleCsprng(laneOrder, _randomBelow);
        var fairRankById = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < fairOrder.Count; i++)
        {
            fairRankById[fairOrder[i]] = i + 1;
        }

        _fairNominalSeconds = Track.NominalDurationSeconds;
        _fairMarginMsBase = 90 + _randomBelow(140);

        var playerByHorse = _players
            .GroupBy(p => p.HorseId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        for (int lane = 0; lane < laneOrder.Count; lane++)
        {
            var profile = HorseCatalog.GetById(laneOrder[lane]);
            string displayName = HorseCatalog.ResolveDisplayName(profile.Id, _customHorseNames);
            playerByHorse.TryGetValue(profile.Id, out var owner);

            int targetRank = fairRankById[profile.Id];
            double spreadFactor = (targetRank - 1) * 0.0085;
            double waveA = (_randomBelow(628) / 100.0);
            double waveB = (_randomBelow(628) / 100.0);
            double waveAmp = 0.032 + (_randomBelow(36) / 1000.0);
            double tacticalApt = 0.965 + (_randomBelow(71) / 1000.0);

            _runners.Add(new RunnerState
            {
                Profile = profile,
                DisplayName = displayName,
                Lane = lane,
                Pace = owner?.Pace ?? profile.DefaultPace,
                IsPlayerSelected = string.Equals(profile.Id, SelectedHorseId, StringComparison.OrdinalIgnoreCase),
                PlayerOwnerName = owner?.Name,
                DistanceMeters = 0.0,
                Progress = 0.0,
                CurrentSpeedMps = 0.0,
                Stamina = 100.0,
                MaxStamina = 100.0,
                Rank = lane + 1,
                FairTargetRank = targetRank,
                FairBaseMultiplier = 1.0 / (1.0 + spreadFactor),
                WavePhaseA = waveA,
                WavePhaseB = waveB,
                WaveAmplitude = waveAmp,
                TacticalAptitude = tacticalApt
            });
        }

        Phase = RacePhase.Opening;
        EmitCommentary("LARGADA", $"¡Se abren las compuertas! Carrera {CurrentRaceNumber}/{TotalRacesInFormat} en {Track.DisplaySummary}.");
        _openingAnnounced = true;
        RecordPhotoFinishSnapshot();
    }

    /// <summary>
    /// Realiza un sorteo instantáneo 100% equiprobable usando CSPRNG Fisher-Yates.
    /// Útil para verificar equidad estadística sin avanzar animaciones cuadro a cuadro.
    /// </summary>
    public IReadOnlyList<string> DrawFairOrderCsprng()
    {
        if (_activeHorseIds.Count == 0)
        {
            ConfigureTournament(RaceMode.SorteoJusto, Format, Track, LaneCount);
        }

        return ShuffleCsprng(_activeHorseIds, _randomBelow);
    }

    /// <summary>
    /// Activa el sprint interactivo en Grand Prix Táctico para el caballo seleccionado (o el indicado).
    /// </summary>
    public bool TriggerSprint(string? horseId = null)
    {
        if (Mode != RaceMode.GrandPrixTactico || !IsRunning)
        {
            return false;
        }

        string? targetId = string.IsNullOrWhiteSpace(horseId) ? SelectedHorseId : horseId;
        var runner = _runners.FirstOrDefault(r =>
            targetId != null
                ? string.Equals(r.Profile.Id, targetId, StringComparison.OrdinalIgnoreCase)
                : r.IsPlayerSelected);

        if (runner == null || runner.Finished || runner.IsBonked || runner.IsSprinting)
        {
            return false;
        }

        if (runner.SprintCooldownSeconds > 0 || runner.Stamina < SprintMinStamina)
        {
            return false;
        }

        runner.IsSprinting = true;
        runner.SprintTimeRemaining = SprintDurationSeconds;
        runner.SprintCooldownSeconds = SprintCooldownSeconds;
        EmitCommentary("SPRINT", $"¡{runner.DisplayName} pide rienda y lanza su sprint!");
        return true;
    }

    /// <summary>
    /// Avanza la simulación usando tiempo real del bucle gráfico multiplicado por VisualTimeScale.
    /// </summary>
    public void StepRealTime(double realDeltaSeconds)
    {
        if (realDeltaSeconds <= 0 || !double.IsFinite(realDeltaSeconds))
        {
            return;
        }

        double virtualDt = realDeltaSeconds * VisualTimeScale;
        const double maxSubStep = 0.25;
        while (virtualDt > 0.0001 && IsRunning)
        {
            double step = Math.Min(virtualDt, maxSubStep);
            Step(step);
            virtualDt -= step;
        }
    }

    /// <summary>
    /// Avanza la simulación un paso de tiempo virtual (en segundos de carrera).
    /// </summary>
    public void Step(double dtSeconds)
    {
        if (!IsRunning || dtSeconds <= 0 || !double.IsFinite(dtSeconds))
        {
            return;
        }

        _elapsedSeconds += dtSeconds;
        _leadChangeCooldown = Math.Max(0.0, _leadChangeCooldown - dtSeconds);

        if (Mode == RaceMode.SorteoJusto)
        {
            StepSorteoJusto(dtSeconds);
        }
        else
        {
            StepGrandPrixTactico(dtSeconds);
        }

        UpdateLiveRankingsAndGaps();
        UpdatePhaseAndCommentary();

        if (_elapsedSeconds >= _nextSnapshotSeconds || _runners.All(r => r.Finished))
        {
            RecordPhotoFinishSnapshot();
            double maxProgress = _runners.Count == 0 ? 0.0 : _runners.Max(r => r.Progress);
            _nextSnapshotSeconds = _elapsedSeconds + (maxProgress >= 0.80 ? 0.35 : 2.2);
        }

        if (_runners.Count > 0 && _runners.All(r => r.Finished))
        {
            FinalizeRace();
        }
    }

    public SessionSummary BuildSummary()
    {
        var standings = GetStandings();
        string champion = standings.Count > 0 ? standings[0].Label : "---";
        return new SessionSummary(
            Mode: Mode,
            Format: Format,
            RaceNumber: CurrentRaceNumber,
            TotalRaces: TotalRacesInFormat,
            Track: Track,
            LastRaceResults: _lastResults.ToList(),
            Standings: standings,
            ChampionLabel: champion,
            IsCupComplete: IsCupComplete);
    }

    public IReadOnlyList<StandingsRow> GetStandings()
    {
        var source = _players.Count > 0 ? _playerStandings.Values : _horseStandings.Values;
        return source
            .OrderByDescending(a => a.Points)
            .ThenByDescending(a => a.Wins)
            .ThenByDescending(a => a.Podiums)
            .ThenBy(a => a.Label, StringComparer.OrdinalIgnoreCase)
            .Select(a => a.ToRow())
            .ToList();
    }

    public IReadOnlyList<StandingsRow> GetHorseStandings()
    {
        return _horseStandings.Values
            .OrderByDescending(a => a.Points)
            .ThenByDescending(a => a.Wins)
            .ThenByDescending(a => a.Podiums)
            .ThenBy(a => a.Label, StringComparer.OrdinalIgnoreCase)
            .Select(a => a.ToRow())
            .ToList();
    }

    public RunnerState? GetSelectedRunner() =>
        _runners.FirstOrDefault(r => string.Equals(r.Profile.Id, SelectedHorseId, StringComparison.OrdinalIgnoreCase));

    private void StepSorteoJusto(double dtSeconds)
    {
        double dist = Track.DistanceMeters;
        double baseSpeed = Track.EffectiveBaseSpeedMps;
        double normTime = Math.Clamp(_elapsedSeconds / Math.Max(1.0, _fairNominalSeconds), 0.0, 2.0);

        foreach (var r in _runners)
        {
            if (r.Finished)
            {
                r.CurrentSpeedMps = Math.Max(0.0, r.CurrentSpeedMps - dtSeconds * 4.0);
                continue;
            }

            // En SorteoJusto: oscilaciones orgánicas de ritmo en apertura/mitad,
            // luego convergencia suave hacia el orden CSPRNG justo en recta final.
            double wave = Math.Sin(normTime * Math.PI * 2.4 + r.WavePhaseA) * r.WaveAmplitude
                        + Math.Sin(normTime * Math.PI * 4.1 + r.WavePhaseB) * (r.WaveAmplitude * 0.45);
            double waveBlend = Math.Clamp(1.0 - Math.Max(0.0, normTime - 0.55) / 0.35, 0.12, 1.0);
            double desiredProgress = ComputeFairTargetProgress(normTime, r);
            double error = desiredProgress - r.Progress;

            double speedMult = Math.Clamp(1.0 + wave * waveBlend + error * 4.2, 0.80, 1.24);
            double speed = baseSpeed * speedMult;

            // Tensión estética de energía en SorteoJusto (solo visual, no afecta el sorteo)
            r.Stamina = Math.Clamp(100.0 - r.Progress * 62.0, 28.0, 100.0);
            r.CurrentSpeedMps = speed;
            double nextDist = r.DistanceMeters + speed * dtSeconds;
            r.StridePhase += speed * dtSeconds * 0.55;

            if (nextDist >= dist)
            {
                double remaining = Math.Max(0.0, dist - r.DistanceMeters);
                double frac = speed > 0.001 ? Math.Clamp(remaining / (speed * dtSeconds), 0.0, 1.0) : 1.0;
                double rawFinishSec = (_elapsedSeconds - dtSeconds) + dtSeconds * frac;
                r.DistanceMeters = dist;
                r.Progress = 1.0;
                r.Finished = true;
                r.FinishTimeMs = Math.Max(1000L, (long)Math.Round(rawFinishSec * 1000.0));
            }
            else
            {
                r.DistanceMeters = nextDist;
                r.Progress = Math.Clamp(nextDist / dist, 0.0, 1.0);
            }
        }
    }

    private double ComputeFairTargetProgress(double normTime, RunnerState r)
    {
        double targetTimeSeconds = _fairNominalSeconds + ((r.FairTargetRank - 1) * _fairMarginMsBase) / 1000.0;
        double linear = (_elapsedSeconds) / Math.Max(1.0, targetTimeSeconds);

        // Leve compresión en los primeros 60% para mantener pelotón apretado con cambios de líder
        double packFactor = Math.Sin(Math.Clamp(normTime, 0.0, 1.0) * Math.PI);
        double lateSeparate = Math.Clamp((normTime - 0.65) / 0.35, 0.0, 1.0);
        double offset = (r.FairTargetRank - 1) * 0.0045 * (1.0 - lateSeparate);
        return Math.Clamp(linear + packFactor * 0.012 * (r.FairTargetRank % 2 == 0 ? 1.0 : -0.6) + offset, 0.0, 1.04);
    }

    private void StepGrandPrixTactico(double dtSeconds)
    {
        double dist = Track.DistanceMeters;
        double baseSpeed = Track.EffectiveBaseSpeedMps;
        double drainEnv = Track.StaminaDrainMultiplier * Track.DistanceStaminaFactor;

        // Orden y fotografía de distancias previas al paso para que el rebufo no dependa del orden de carril
        var sorted = _runners
            .Select(r => (Runner: r, Distance: r.DistanceMeters))
            .OrderByDescending(x => x.Distance)
            .ToList();

        foreach (var r in _runners)
        {
            if (r.Finished)
            {
                r.IsSprinting = false;
                r.IsDrafting = false;
                r.CurrentSpeedMps = Math.Max(0.0, r.CurrentSpeedMps - dtSeconds * 4.0);
                continue;
            }

            if (r.SprintCooldownSeconds > 0)
            {
                r.SprintCooldownSeconds = Math.Max(0.0, r.SprintCooldownSeconds - dtSeconds);
            }

            // Evaluar rebufo detrás de otro caballo en el pelotón (usando distancias del inicio del paso)
            bool drafting = false;
            int idx = sorted.FindIndex(x => ReferenceEquals(x.Runner, r));
            if (idx > 0)
            {
                double gap = sorted[idx - 1].Distance - sorted[idx].Distance;
                if (gap >= DraftingMinGapMeters && gap <= DraftingMaxGapMeters)
                {
                    drafting = true;
                }
            }
            r.IsDrafting = drafting;

            // Curva de ritmo y consumo según estilo de carrera
            var (paceSpeedMult, paceDrainRate) = GetPaceModifiers(r.Pace, r.Progress);

            double speedMult = paceSpeedMult * r.TacticalAptitude;
            double drainRate = paceDrainRate * drainEnv;

            if (drafting)
            {
                drainRate *= DraftingStaminaFactor;
                speedMult *= 1.015;
            }

            // Sprint interactivo
            if (r.IsSprinting)
            {
                r.SprintTimeRemaining -= dtSeconds;
                speedMult *= SprintSpeedBoost;
                drainRate += SprintStaminaDrainPerSecond;

                if (r.SprintTimeRemaining <= 0)
                {
                    r.IsSprinting = false;
                    r.SprintTimeRemaining = 0;
                }
            }

            // IA moderada para rivales en recta final si les queda buena energía
            if (!r.IsPlayerSelected &&
                !r.IsSprinting &&
                !r.IsBonked &&
                r.SprintCooldownSeconds <= 0 &&
                r.Progress >= 0.78 &&
                r.Stamina >= 28.0 &&
                r.Pace == PaceStyle.Remate)
            {
                r.IsSprinting = true;
                r.SprintTimeRemaining = 4.5;
                r.SprintCooldownSeconds = 8.0;
                if (!r.SurgeAnnounced)
                {
                    r.SurgeAnnounced = true;
                    EmitCommentary("REMATE", $"¡{r.DisplayName} ataca en la recta final!");
                }
            }

            // Consumo de resistencia
            r.Stamina = Math.Max(0.0, r.Stamina - drainRate * dtSeconds);

            // Agotamiento (bonk) cuando resistencia llega a 0
            if (r.Stamina <= 0.001)
            {
                r.Stamina = 0.0;
                r.IsBonked = true;
                r.IsSprinting = false;
                r.SprintTimeRemaining = 0.0;
                if (!r.BonkAnnounced)
                {
                    r.BonkAnnounced = true;
                    EmitCommentary("FATIGA", $"¡{r.DisplayName} se queda sin resistencia y pierde el paso!");
                }
            }

            if (r.IsBonked)
            {
                speedMult *= BonkSpeedMultiplier;
            }

            speedMult *= Track.ConditionVarianceMultiplier(r.Lane, r.Progress);

            double speed = Math.Clamp(baseSpeed * speedMult, baseSpeed * 0.58, baseSpeed * 1.38);
            r.CurrentSpeedMps = speed;
            double nextDist = r.DistanceMeters + speed * dtSeconds;
            r.StridePhase += speed * dtSeconds * 0.55;

            if (nextDist >= dist)
            {
                double remaining = Math.Max(0.0, dist - r.DistanceMeters);
                double frac = speed > 0.001 ? Math.Clamp(remaining / (speed * dtSeconds), 0.0, 1.0) : 1.0;
                double rawFinishSec = (_elapsedSeconds - dtSeconds) + dtSeconds * frac;
                r.DistanceMeters = dist;
                r.Progress = 1.0;
                r.Finished = true;
                r.IsSprinting = false;
                r.IsDrafting = false;
                r.FinishTimeMs = Math.Max(1000L, (long)Math.Round(rawFinishSec * 1000.0));
            }
            else
            {
                r.DistanceMeters = nextDist;
                r.Progress = Math.Clamp(nextDist / dist, 0.0, 1.0);
            }
        }
    }

    public static (double SpeedMultiplier, double StaminaDrainPerSecond) GetPaceModifiers(PaceStyle pace, double progress)
    {
        double p = Math.Clamp(progress, 0.0, 1.0);
        return pace switch
        {
            PaceStyle.Punta => p < 0.45
                ? (1.06, 2.25)
                : p < 0.75
                    ? (1.00, 1.75)
                    : (0.95, 1.45),
            PaceStyle.Acecho => p < 0.40
                ? (0.99, 1.45)
                : p < 0.75
                    ? (1.01, 1.50)
                    : (1.03, 1.65),
            PaceStyle.Remate => p < 0.50
                ? (0.94, 1.05)
                : p < 0.72
                    ? (1.00, 1.40)
                    : (1.09, 2.05),
            _ => (1.00, 1.50)
        };
    }

    private void UpdateLiveRankingsAndGaps()
    {
        var ordered = _runners
            .OrderByDescending(r => r.Finished ? 1 : 0)
            .ThenBy(r => r.Finished ? r.FinishTimeMs : long.MaxValue)
            .ThenByDescending(r => r.DistanceMeters)
            .ThenBy(r => r.Lane)
            .ToList();

        if (ordered.Count == 0)
        {
            return;
        }

        var leader = ordered[0];
        for (int i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            r.Rank = i + 1;

            if (r.Finished && leader.Finished)
            {
                double gapSec = Math.Max(0.0, (r.FinishTimeMs - leader.FinishTimeMs) / 1000.0);
                double approxMeters = gapSec * Track.EffectiveBaseSpeedMps;
                r.BodiesBehindLeader = approxMeters / TrackConfig.HorseLengthMeters;
            }
            else
            {
                double gapMeters = Math.Max(0.0, leader.DistanceMeters - r.DistanceMeters);
                r.BodiesBehindLeader = gapMeters / TrackConfig.HorseLengthMeters;
            }
        }

        if (_lastLeaderId != null &&
            !string.Equals(_lastLeaderId, leader.Profile.Id, StringComparison.OrdinalIgnoreCase) &&
            _leadChangeCooldown <= 0 &&
            leader.Progress > 0.12 &&
            !leader.Finished)
        {
            _lastLeaderId = leader.Profile.Id;
            _leadChangeCooldown = 6.0;
            EmitCommentary("PUNTA", $"¡Cambio de líder! Ahora comanda {leader.DisplayName} (Carril {leader.LaneNumber}).");
        }
        else if (_lastLeaderId == null)
        {
            _lastLeaderId = leader.Profile.Id;
        }
    }

    private void UpdatePhaseAndCommentary()
    {
        if (_runners.Count == 0)
        {
            return;
        }

        double maxProgress = _runners.Max(r => r.Progress);
        if (maxProgress >= 0.72)
        {
            Phase = RacePhase.FinalStretch;
            if (!_finalStretchAnnounced)
            {
                _finalStretchAnnounced = true;
                var leader = _runners.OrderBy(r => r.Rank).First();
                EmitCommentary("RECTA FINAL", $"¡Entran a la recta final! {leader.DisplayName} intenta sostener la punta.");
            }
        }
        else if (maxProgress >= 0.32)
        {
            Phase = RacePhase.MidRace;
            if (!_midRaceAnnounced)
            {
                _midRaceAnnounced = true;
                var leader = _runners.OrderBy(r => r.Rank).First();
                EmitCommentary("MITAD", $"¡Mitad de recorrido! Ritmo parejo con {leader.DisplayName} al frente.");
            }
        }
        else
        {
            Phase = RacePhase.Opening;
            if (!_openingAnnounced)
            {
                _openingAnnounced = true;
                EmitCommentary("LARGADA", "¡Partida limpia desde el arrancadero!");
            }
        }
    }

    private void FinalizeRace()
    {
        Phase = RacePhase.Finished;

        var ordered = _runners
            .OrderBy(r => r.FinishTimeMs)
            .ThenBy(r => Mode == RaceMode.SorteoJusto ? r.FairTargetRank : r.Lane)
            .ToList();

        // Garantizar tiempos de llegada estrictamente crecientes en SorteoJusto para evitar empates artificiales
        for (int i = 1; i < ordered.Count; i++)
        {
            if (ordered[i].FinishTimeMs <= ordered[i - 1].FinishTimeMs)
            {
                ordered[i].FinishTimeMs = ordered[i - 1].FinishTimeMs + 15;
            }
        }

        long winnerTimeMs = ordered[0].FinishTimeMs;
        _lastResults.Clear();

        for (int i = 0; i < ordered.Count; i++)
        {
            var r = ordered[i];
            int rank = i + 1;
            r.Rank = rank;
            long gapMs = Math.Max(0L, r.FinishTimeMs - winnerTimeMs);
            double bodies = (gapMs / 1000.0 * Track.EffectiveBaseSpeedMps) / TrackConfig.HorseLengthMeters;
            r.BodiesBehindLeader = bodies;

            _lastResults.Add(new FinishResult(
                Rank: rank,
                HorseId: r.Profile.Id,
                DisplayName: r.DisplayName,
                ColorHex: r.Profile.ColorHex,
                Pattern: r.Profile.Pattern,
                Lane: r.Lane,
                FinishTimeMs: r.FinishTimeMs,
                GapMs: gapMs,
                BodiesBehind: bodies));

            int pts = PointsForRank(rank);
            if (_horseStandings.TryGetValue(r.Profile.Id, out var hAcc))
            {
                hAcc.AddResult(rank, pts);
            }

            foreach (var p in _players.Where(pl => string.Equals(pl.HorseId, r.Profile.Id, StringComparison.OrdinalIgnoreCase)))
            {
                if (_playerStandings.TryGetValue(p.Name, out var pAcc))
                {
                    pAcc.AddResult(rank, pts);
                }
            }
        }

        var winner = _lastResults[0];
        EmitCommentary(
            "META",
            $"¡Foto-Finish! Victoria de {winner.DisplayName} (Carril {winner.Lane + 1}) en {winner.FinishTimeMs / 1000.0:0.00} s.");
    }

    private void RecordPhotoFinishSnapshot()
    {
        var snapshots = _runners
            .OrderBy(r => r.Lane)
            .Select(r => new PhotoFinishRunnerSnapshot(
                HorseId: r.Profile.Id,
                Lane: r.Lane,
                Progress: r.Progress,
                CurrentSpeedMps: r.CurrentSpeedMps,
                Stamina: r.Stamina,
                IsSprinting: r.IsSprinting,
                IsBonked: r.IsBonked,
                IsDrafting: r.IsDrafting,
                Rank: r.Rank))
            .ToList();

        _photoFinishFrames.Add(new PhotoFinishFrame(ElapsedRaceTimeMs, snapshots));
    }

    private void EmitCommentary(string phaseTag, string text)
    {
        _commentary.Add(new CommentaryEntry(ElapsedRaceTimeMs, phaseTag, text));
        if (_commentary.Count > 60)
        {
            _commentary.RemoveAt(0);
        }
    }

    private sealed class StandingsAccumulator
    {
        public string Key { get; }
        public string Label { get; }
        public string HorseId { get; }
        public string ColorHex { get; }
        public bool IsPlayer { get; }
        public int Points { get; private set; }
        public int Wins { get; private set; }
        public int Podiums { get; private set; }
        public int Races { get; private set; }

        public StandingsAccumulator(string Key, string Label, string HorseId, string ColorHex, bool IsPlayer)
        {
            this.Key = Key;
            this.Label = Label;
            this.HorseId = HorseId;
            this.ColorHex = ColorHex;
            this.IsPlayer = IsPlayer;
        }

        public void AddResult(int rank, int points)
        {
            Races++;
            Points += points;
            if (rank == 1) Wins++;
            if (rank <= 3) Podiums++;
        }

        public void Reset()
        {
            Points = 0;
            Wins = 0;
            Podiums = 0;
            Races = 0;
        }

        public StandingsRow ToRow() => new(Key, Label, HorseId, ColorHex, IsPlayer, Points, Wins, Podiums, Races);
    }
}
