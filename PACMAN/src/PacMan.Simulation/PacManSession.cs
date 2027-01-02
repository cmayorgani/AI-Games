namespace PacMan.Simulation;

/// <summary>
/// Sesión pura y determinista de Pac-Man — Laberinto Arcade v1.0.0.
/// Sin dependencias de Godot para pruebas unitarias ultrarrápidas.
/// </summary>
public sealed class PacManSession
{
    public const int DotPoints = 10;
    public const int EnergizerPoints = 50;
    public const int ExtraLifeScoreThreshold = 10_000;
    public const int StartingLives = 3;
    public const double TunnelGhostSpeedMultiplier = 0.50;
    public const double FrightenedGhostSpeedMultiplier = 0.55;
    public const double EatenGhostSpeedMultiplier = 1.85;
    public const double TurboSpeedMultiplier = 1.25;
    public const double FrightenedFlashThresholdSeconds = 2.0;
    public const double ReadyDelaySeconds = 2.2;
    public const double DeathDelaySeconds = 1.3;
    public const double LevelClearDelaySeconds = 1.6;
    public const double BonusFruitDurationSeconds = 9.5;
    public const int FirstFruitDotThreshold = 70;
    public const int SecondFruitDotThreshold = 170;

    private static readonly (double Duration, GlobalGhostMode Mode)[] WaveSchedule =
    [
        (7.0, GlobalGhostMode.Scatter),
        (20.0, GlobalGhostMode.Chase),
        (7.0, GlobalGhostMode.Scatter),
        (20.0, GlobalGhostMode.Chase),
        (5.0, GlobalGhostMode.Scatter),
        (20.0, GlobalGhostMode.Chase),
        (5.0, GlobalGhostMode.Scatter),
        (double.PositiveInfinity, GlobalGhostMode.Chase)
    ];

    private static readonly (string Name, string Symbol, int Points)[] FruitTable =
    [
        ("Cereza", "C", 100),
        ("Fresa", "F", 300),
        ("Naranja", "N", 500),
        ("Manzana", "M", 700),
        ("Melón", "W", 1000),
        ("Galaxian", "G", 2000),
        ("Campana", "B", 3000),
        ("Llave", "K", 5000)
    ];

    private Random _rng;
    private readonly List<AudioEventKind> _audioQueue = [];
    private readonly List<ScorePopup> _popups = [];
    private bool _wakaToggle;
    private bool _extraLifeAwarded;
    private bool _firstFruitSpawned;
    private bool _secondFruitSpawned;
    private double _phaseTimer;
    private double _waveTimer;
    private int _waveIndex;
    private double _frightenedTimer;
    private int _initialHighScore;

    public int Seed { get; private set; }
    public MazeInstance Maze { get; private set; }
    public PacManState Player { get; } = new();
    public List<GhostState> Ghosts { get; } = [];
    public SessionPhase Phase { get; private set; } = SessionPhase.Ready;
    public GlobalGhostMode GlobalMode { get; private set; } = GlobalGhostMode.Scatter;
    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public int Level { get; private set; } = 1;
    public int Lives { get; private set; } = StartingLives;
    public int TotalDotsEaten { get; private set; }
    public int GhostsEatenTotal { get; private set; }
    public int FruitsEatenTotal { get; private set; }
    public int FrightenedComboCount { get; private set; }
    public double FrightenedTimeRemaining => Math.Max(0.0, _frightenedTimer);
    public bool IsFrightenedActive => _frightenedTimer > 0.0;
    public bool TurboMode { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public BonusFruit? ActiveFruit { get; private set; }
    public IReadOnlyList<ScorePopup> Popups => _popups;
    public SessionSummary? LastSummary { get; private set; }

    public int CruiseElroyStage1Threshold => Math.Max(16, Maze.Definition.TotalDots / 10);
    public int CruiseElroyStage2Threshold => Math.Max(8, Maze.Definition.TotalDots / 20);

    public PacManSession(MazeDefinition? maze = null, int seed = 1980, int initialHighScore = 0)
    {
        Seed = seed;
        _rng = new Random(seed);
        _initialHighScore = Math.Max(0, initialHighScore);
        HighScore = _initialHighScore;
        Maze = new MazeInstance(maze ?? MazeCatalog.Classic);
        InitializeLevel(resetScoreAndLives: true);
    }

    public GhostState GetGhost(GhostId id) => Ghosts[(int)id];

    public GridPos GetGhostTargetTile(GhostId id)
    {
        var ghost = GetGhost(id);
        var blinky = GetGhost(GhostId.Blinky);
        return GhostAi.ComputeTargetTile(ghost, Player.Pos, Player.Dir, blinky.Pos, GlobalMode, Maze.Definition);
    }

    public IReadOnlyList<AudioEventKind> DrainAudioEvents()
    {
        if (_audioQueue.Count == 0)
        {
            return Array.Empty<AudioEventKind>();
        }

        var copy = _audioQueue.ToArray();
        _audioQueue.Clear();
        return copy;
    }

    public void SetTurboMode(bool enabled)
    {
        TurboMode = enabled;
    }

    public (string Label, double RemainingSeconds) GetGhostPhaseInfo()
    {
        if (IsFrightenedActive)
        {
            return ("FRIGHTENED", FrightenedTimeRemaining);
        }

        string label = GlobalMode == GlobalGhostMode.Chase ? "CHASE" : "SCATTER";
        if (_waveIndex >= WaveSchedule.Length - 1)
        {
            return (label, double.PositiveInfinity);
        }

        double waveDuration = WaveSchedule[_waveIndex].Duration;
        if (Level >= 2 && WaveSchedule[_waveIndex].Mode == GlobalGhostMode.Scatter)
        {
            waveDuration = Math.Max(3.0, waveDuration - (Level - 1) * 0.7);
        }

        double remaining = Math.Max(0.0, waveDuration - _waveTimer);
        return (label, remaining);
    }

    public void SetHighScore(int highScore)
    {
        HighScore = Math.Max(HighScore, highScore);
        _initialHighScore = Math.Max(_initialHighScore, highScore);
    }

    public void SelectMaze(string mazeId, int? seed = null)
    {
        var def = MazeCatalog.GetById(mazeId);
        Maze = new MazeInstance(def);
        if (seed.HasValue)
        {
            Seed = seed.Value;
        }
        _rng = new Random(Seed);
        InitializeLevel(resetScoreAndLives: true);
    }

    public void Restart(string? mazeId = null, int? seed = null)
    {
        if (!string.IsNullOrWhiteSpace(mazeId))
        {
            Maze = new MazeInstance(MazeCatalog.GetById(mazeId));
        }

        if (seed.HasValue)
        {
            Seed = seed.Value;
        }

        _rng = new Random(Seed);
        InitializeLevel(resetScoreAndLives: true);
    }

    public void StartPlaying()
    {
        if (Phase == SessionPhase.Ready)
        {
            Phase = SessionPhase.Playing;
            _phaseTimer = 0.0;
        }
    }

    public void SetDesiredDirection(Direction dir)
    {
        // Permitir iniciar la partida desde Ready con cualquier dirección.
        if (Phase == SessionPhase.Ready)
        {
            Phase = SessionPhase.Playing;
            _phaseTimer = 0.0;
        }

        // Reversión instantánea de 180° en medio del pasillo para control ágil.
        if (dir == Player.Dir.Opposite() && Phase == SessionPhase.Playing)
        {
            Player.Dir = dir;
            Player.BufferedDir = null;
        }
        else if (dir == Player.Dir)
        {
            Player.BufferedDir = null;
        }
        else
        {
            Player.BufferedDir = dir;
        }
    }

    public void AdvanceToNextLevel()
    {
        Level++;
        InitializeLevel(resetScoreAndLives: false);
    }

    public SessionSummary GetSummary() => new(
        Score: Score,
        HighScore: HighScore,
        Level: Level,
        DotsEaten: TotalDotsEaten,
        GhostsEaten: GhostsEatenTotal,
        FruitsEaten: FruitsEatenTotal,
        LivesRemaining: Lives,
        MazeId: Maze.Definition.Id,
        MazeName: Maze.Definition.Name,
        Seed: Seed,
        ElapsedSeconds: ElapsedSeconds,
        IsNewHighScore: Score > _initialHighScore && Score > 0);

    public void Step(double dt)
    {
        if (dt <= 0.0)
        {
            return;
        }

        double clampedDt = Math.Min(dt, 0.05);
        UpdatePopups(clampedDt);

        if (Phase == SessionPhase.GameOver)
        {
            return;
        }

        if (Phase == SessionPhase.Ready)
        {
            _phaseTimer -= clampedDt;
            if (_phaseTimer <= 0.0)
            {
                Phase = SessionPhase.Playing;
            }
            return;
        }

        if (Phase == SessionPhase.Dying)
        {
            _phaseTimer -= clampedDt;
            if (_phaseTimer <= 0.0)
            {
                Lives--;
                if (Lives <= 0)
                {
                    Lives = 0;
                    Phase = SessionPhase.GameOver;
                    LastSummary = GetSummary();
                }
                else
                {
                    ResetEntitiesToSpawn();
                    Phase = SessionPhase.Ready;
                    _phaseTimer = ReadyDelaySeconds;
                }
            }
            return;
        }

        if (Phase == SessionPhase.LevelCleared)
        {
            _phaseTimer -= clampedDt;
            if (_phaseTimer <= 0.0)
            {
                AdvanceToNextLevel();
            }
            return;
        }

        // Phase == Playing
        double playDt = TurboMode ? clampedDt * TurboSpeedMultiplier : clampedDt;
        ElapsedSeconds += playDt;
        UpdateWaveSchedule(playDt);
        UpdateFrightenedTimer(playDt);
        UpdateBonusFruit(playDt);
        UpdateCruiseElroy();

        MovePlayer(playDt);
        CheckPelletConsumption();
        CheckFruitConsumption();
        MoveGhosts(playDt);
        UpdateGhostTargets();
        CheckGhostCollisions();

        if (Maze.RemainingPellets == 0 && Phase == SessionPhase.Playing)
        {
            Phase = SessionPhase.LevelCleared;
            _phaseTimer = LevelClearDelaySeconds;
            _audioQueue.Add(AudioEventKind.LevelClear);
        }
    }

    /// <summary>
    /// Permite a pruebas unitarias forzar el consumo de una bola o energizer en la casilla actual.
    /// </summary>
    public TileKind ForceConsumeAt(GridPos pos)
    {
        var kind = Maze.ConsumePellet(pos);
        ApplyPelletEffect(kind, pos);
        return kind;
    }

    /// <summary>
    /// Permite a pruebas unitarias disparar la transición global Scatter ↔ Chase inmediatamente.
    /// </summary>
    public void ForceGlobalModeSwitch(GlobalGhostMode nextMode)
    {
        if (GlobalMode == nextMode)
        {
            return;
        }

        GlobalMode = nextMode;
        ApplyGlobalModeSwitchToGhosts(nextMode);
    }

    private void InitializeLevel(bool resetScoreAndLives)
    {
        if (resetScoreAndLives)
        {
            Score = 0;
            Level = 1;
            Lives = StartingLives;
            TotalDotsEaten = 0;
            GhostsEatenTotal = 0;
            FruitsEatenTotal = 0;
            ElapsedSeconds = 0.0;
            _extraLifeAwarded = false;
            LastSummary = null;
        }

        Maze.Reset();
        _firstFruitSpawned = false;
        _secondFruitSpawned = false;
        ActiveFruit = null;
        _popups.Clear();
        _waveIndex = 0;
        _waveTimer = 0.0;
        GlobalMode = WaveSchedule[0].Mode;
        _frightenedTimer = 0.0;
        FrightenedComboCount = 0;

        ResetEntitiesToSpawn();
        Phase = SessionPhase.Ready;
        _phaseTimer = ReadyDelaySeconds;
    }

    private void ResetEntitiesToSpawn()
    {
        double playerSpeed = Math.Min(7.2, 5.4 + (Level - 1) * 0.2);
        double ghostSpeed = Math.Min(6.8, 5.0 + (Level - 1) * 0.2);

        Player.Pos = Maze.Definition.PacManSpawn;
        Player.PrevPos = Player.Pos;
        Player.VisualX = Player.Pos.Col;
        Player.VisualY = Player.Pos.Row;
        Player.Dir = Direction.Left;
        Player.BufferedDir = null;
        Player.MouthPhase = 0.0;
        Player.SpeedTilesPerSec = playerSpeed;
        Player.IsMoving = false;

        Ghosts.Clear();
        Ghosts.Add(CreateGhost(GhostId.Blinky, "Blinky", "B", Maze.Definition.BlinkySpawn, GhostMode.Scatter, 0.0, 0, ghostSpeed));
        Ghosts.Add(CreateGhost(GhostId.Pinky, "Pinky", "P", Maze.Definition.PinkySpawn, GhostMode.InHouse, 1.2, 0, ghostSpeed));
        Ghosts.Add(CreateGhost(GhostId.Inky, "Inky", "I", Maze.Definition.InkySpawn, GhostMode.InHouse, 4.0, 30, ghostSpeed));
        Ghosts.Add(CreateGhost(GhostId.Clyde, "Clyde", "C", Maze.Definition.ClydeSpawn, GhostMode.InHouse, 7.5, 60, ghostSpeed));

        _frightenedTimer = 0.0;
        FrightenedComboCount = 0;
        UpdateCruiseElroy();
        UpdateGhostTargets();
    }

    private GhostState CreateGhost(
        GhostId id,
        string name,
        string initial,
        GridPos spawn,
        GhostMode mode,
        double releaseTimer,
        int dotThreshold,
        double baseSpeed)
    {
        return new GhostState
        {
            Id = id,
            Name = name,
            Initial = initial,
            Pos = spawn,
            PrevPos = spawn,
            VisualX = spawn.Col,
            VisualY = spawn.Row,
            Dir = id == GhostId.Blinky ? Direction.Left : Direction.Up,
            Mode = mode,
            HomeCorner = GhostAi.GetScatterCorner(id, Maze.Definition),
            HouseSpawnPos = spawn,
            ReleaseTimer = releaseTimer,
            DotReleaseThreshold = dotThreshold,
            SpeedTilesPerSec = baseSpeed,
            LastDecisionTile = new GridPos(-1, -1)
        };
    }

    private void UpdateWaveSchedule(double dt)
    {
        // El reloj de oleadas se pausa durante el modo Frightened (regla clásica).
        if (_frightenedTimer > 0.0 || _waveIndex >= WaveSchedule.Length - 1)
        {
            return;
        }

        _waveTimer += dt;
        double waveDuration = WaveSchedule[_waveIndex].Duration;
        if (Level >= 2 && WaveSchedule[_waveIndex].Mode == GlobalGhostMode.Scatter)
        {
            waveDuration = Math.Max(3.0, waveDuration - (Level - 1) * 0.7);
        }

        if (_waveTimer >= waveDuration)
        {
            _waveTimer = 0.0;
            _waveIndex++;
            var nextMode = WaveSchedule[_waveIndex].Mode;
            if (nextMode != GlobalMode)
            {
                GlobalMode = nextMode;
                ApplyGlobalModeSwitchToGhosts(nextMode);
            }
        }
    }

    private void ApplyGlobalModeSwitchToGhosts(GlobalGhostMode nextMode)
    {
        _audioQueue.Add(AudioEventKind.ModeSwitch);
        foreach (var ghost in Ghosts)
        {
            if (ghost.Mode is GhostMode.Scatter or GhostMode.Chase)
            {
                ghost.Mode = nextMode == GlobalGhostMode.Chase ? GhostMode.Chase : GhostMode.Scatter;
                ghost.Dir = ghost.Dir.Opposite();
                ghost.ReversePending = false;
                ghost.LastDecisionTile = new GridPos(-1, -1);
            }
        }
    }

    private void UpdateFrightenedTimer(double dt)
    {
        if (_frightenedTimer <= 0.0)
        {
            return;
        }

        _frightenedTimer -= dt;
        bool flash = _frightenedTimer <= FrightenedFlashThresholdSeconds;

        foreach (var ghost in Ghosts)
        {
            if (ghost.Mode == GhostMode.Frightened)
            {
                ghost.FrightenedFlash = flash;
            }
        }

        if (_frightenedTimer <= 0.0)
        {
            _frightenedTimer = 0.0;
            FrightenedComboCount = 0;
            foreach (var ghost in Ghosts)
            {
                if (ghost.Mode == GhostMode.Frightened)
                {
                    ghost.Mode = GlobalMode == GlobalGhostMode.Chase ? GhostMode.Chase : GhostMode.Scatter;
                    ghost.FrightenedFlash = false;
                    ghost.LastDecisionTile = new GridPos(-1, -1);
                }
            }
        }
    }

    private void UpdateCruiseElroy()
    {
        int remaining = Maze.RemainingPellets;
        var blinky = GetGhost(GhostId.Blinky);
        if (remaining <= CruiseElroyStage2Threshold)
        {
            blinky.IsCruiseElroy = true;
            blinky.CruiseElroyStage = 2;
        }
        else if (remaining <= CruiseElroyStage1Threshold)
        {
            blinky.IsCruiseElroy = true;
            blinky.CruiseElroyStage = 1;
        }
        else
        {
            blinky.IsCruiseElroy = false;
            blinky.CruiseElroyStage = 0;
        }
    }

    private void UpdateBonusFruit(double dt)
    {
        if (ActiveFruit == null)
        {
            return;
        }

        double rem = ActiveFruit.TimeRemaining - dt;
        ActiveFruit = rem <= 0.0 ? null : ActiveFruit with { TimeRemaining = rem };
    }

    private void SpawnBonusFruit()
    {
        int idx = Math.Clamp(Level - 1, 0, FruitTable.Length - 1);
        var (name, symbol, points) = FruitTable[idx];
        ActiveFruit = new BonusFruit(
            Name: name,
            Symbol: symbol,
            Points: points,
            Position: Maze.Definition.BonusFruitSpawn,
            TimeRemaining: BonusFruitDurationSeconds,
            MaxDuration: BonusFruitDurationSeconds);
    }

    private void AddScore(int points, double? popupX = null, double? popupY = null, string? label = null)
    {
        Score += points;
        if (Score > HighScore)
        {
            HighScore = Score;
        }

        if (!_extraLifeAwarded && Score >= ExtraLifeScoreThreshold)
        {
            _extraLifeAwarded = true;
            Lives++;
            _audioQueue.Add(AudioEventKind.ExtraLife);
            _popups.Add(new ScorePopup(0, Player.VisualX, Player.VisualY - 0.6, 1.4, 1.4, "+1 VIDA"));
        }

        if (popupX.HasValue && popupY.HasValue)
        {
            _popups.Add(new ScorePopup(points, popupX.Value, popupY.Value, 1.0, 1.0, label ?? points.ToString()));
        }
    }

    private void UpdatePopups(double dt)
    {
        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            var p = _popups[i];
            double rem = p.TimeRemaining - dt;
            if (rem <= 0.0)
            {
                _popups.RemoveAt(i);
            }
            else
            {
                _popups[i] = p with { TimeRemaining = rem, Y = p.Y - dt * 0.55 };
            }
        }
    }

    private void MovePlayer(double dt)
    {
        double remainingDist = Player.SpeedTilesPerSec * dt;
        bool movedAny = false;

        int safety = 0;
        while (remainingDist > 1e-6 && safety++ < 8)
        {
            // Intentar girar si estamos cerca del centro de una casilla.
            double dxCenter = Player.Pos.Col - Player.VisualX;
            double dyCenter = Player.Pos.Row - Player.VisualY;
            double distToCenter = Math.Abs(dxCenter) + Math.Abs(dyCenter);

            if (Player.BufferedDir.HasValue && (distToCenter < 0.06 ||
                (distToCenter < 0.34 && Player.BufferedDir.Value.IsPerpendicular(Player.Dir))))
            {
                var desired = Player.BufferedDir.Value;
                var (bdc, bdr) = desired.Delta();
                if (Maze.Definition.IsWalkableForPlayer(Player.Pos.Col + bdc, Player.Pos.Row + bdr))
                {
                    Player.VisualX = Player.Pos.Col;
                    Player.VisualY = Player.Pos.Row;
                    Player.Dir = desired;
                    Player.BufferedDir = null;
                }
            }

            var (dc, dr) = Player.Dir.Delta();
            bool canMoveForward = Maze.Definition.IsWalkableForPlayer(Player.Pos.Col + dc, Player.Pos.Row + dr);

            if (!canMoveForward)
            {
                // Avanzar hasta el centro de la casilla actual y detenerse en el muro.
                if (distToCenter > 1e-4)
                {
                    double step = Math.Min(remainingDist, distToCenter);
                    if (Math.Abs(dxCenter) > 0)
                    {
                        Player.VisualX += Math.Sign(dxCenter) * step;
                    }
                    else
                    {
                        Player.VisualY += Math.Sign(dyCenter) * step;
                    }

                    if (Math.Abs(Player.Pos.Col - Player.VisualX) + Math.Abs(Player.Pos.Row - Player.VisualY) <= 0.01)
                    {
                        Player.VisualX = Player.Pos.Col;
                        Player.VisualY = Player.Pos.Row;
                    }
                    movedAny = true;
                }
                break;
            }

            // Si hay un cruce por el centro y hay giro buffered, detenerse justo en el centro para evaluar el giro.
            double targetX = Player.Pos.Col + dc;
            double targetY = Player.Pos.Row + dr;

            bool movingAwayFromCenter =
                (dc != 0 && Math.Sign(Player.VisualX - Player.Pos.Col) == dc) ||
                (dr != 0 && Math.Sign(Player.VisualY - Player.Pos.Row) == dr);

            if (!movingAwayFromCenter && distToCenter > 1e-4 && Player.BufferedDir.HasValue && Player.BufferedDir.Value != Player.Dir)
            {
                double stepToCenter = Math.Min(remainingDist, distToCenter);
                if (Math.Abs(dxCenter) > 0)
                {
                    Player.VisualX += Math.Sign(dxCenter) * stepToCenter;
                }
                else
                {
                    Player.VisualY += Math.Sign(dyCenter) * stepToCenter;
                }

                remainingDist -= stepToCenter;
                movedAny = true;
                continue;
            }

            double distToNext = Math.Abs(targetX - Player.VisualX) + Math.Abs(targetY - Player.VisualY);
            double advance = Math.Min(remainingDist, distToNext);

            Player.VisualX += dc * advance;
            Player.VisualY += dr * advance;
            remainingDist -= advance;
            movedAny = true;

            if (advance >= distToNext - 1e-6)
            {
                Player.PrevPos = Player.Pos;
                int wrappedCol = Maze.Definition.WrapCol(Player.Pos.Col + dc);
                int nextRow = Player.Pos.Row + dr;
                Player.Pos = new GridPos(wrappedCol, nextRow);
                Player.VisualX = Player.Pos.Col;
                Player.VisualY = Player.Pos.Row;

                // Ejecutar inmediatamente giro en búfer al llegar al centro de la nueva casilla.
                if (Player.BufferedDir.HasValue)
                {
                    var desired = Player.BufferedDir.Value;
                    var (bdc, bdr) = desired.Delta();
                    if (Maze.Definition.IsWalkableForPlayer(Player.Pos.Col + bdc, Player.Pos.Row + bdr))
                    {
                        Player.Dir = desired;
                        Player.BufferedDir = null;
                    }
                }
            }
            else if (Math.Abs(Player.VisualX - Player.Pos.Col) > 0.5 || Math.Abs(Player.VisualY - Player.Pos.Row) > 0.5)
            {
                // Mantener Pos alineado solo cuando cruza al siguiente tile para colisiones suaves.
            }
        }

        Player.IsMoving = movedAny;
        if (movedAny)
        {
            Player.MouthPhase = (Player.MouthPhase + dt * 11.5) % (Math.PI * 2.0);
        }
    }

    private void CheckPelletConsumption()
    {
        var eaten = Maze.ConsumePellet(Player.Pos);
        if (eaten != TileKind.Floor)
        {
            ApplyPelletEffect(eaten, Player.Pos);
        }
    }

    private void ApplyPelletEffect(TileKind kind, GridPos pos)
    {
        if (kind == TileKind.Dot)
        {
            TotalDotsEaten++;
            AddScore(DotPoints);
            _audioQueue.Add(_wakaToggle ? AudioEventKind.WakaA : AudioEventKind.WakaB);
            _wakaToggle = !_wakaToggle;
            CheckFruitSpawnThresholds();
        }
        else if (kind == TileKind.Energizer)
        {
            TotalDotsEaten++;
            AddScore(EnergizerPoints, pos.Col, pos.Row, "50");
            _audioQueue.Add(AudioEventKind.Energizer);
            ActivateFrightenedMode();
            CheckFruitSpawnThresholds();
        }
    }

    private void CheckFruitSpawnThresholds()
    {
        if (!_firstFruitSpawned && Maze.DotsEaten >= FirstFruitDotThreshold)
        {
            _firstFruitSpawned = true;
            SpawnBonusFruit();
        }
        else if (!_secondFruitSpawned && Maze.DotsEaten >= SecondFruitDotThreshold)
        {
            _secondFruitSpawned = true;
            SpawnBonusFruit();
        }
    }

    private void CheckFruitConsumption()
    {
        if (ActiveFruit == null)
        {
            return;
        }

        double dx = Player.VisualX - ActiveFruit.Position.Col;
        double dy = Player.VisualY - ActiveFruit.Position.Row;
        if (dx * dx + dy * dy <= 0.45 * 0.45)
        {
            int pts = ActiveFruit.Points;
            string name = ActiveFruit.Name;
            FruitsEatenTotal++;
            AddScore(pts, ActiveFruit.Position.Col, ActiveFruit.Position.Row, $"{pts}");
            _audioQueue.Add(AudioEventKind.EatFruit);
            _ = name;
            ActiveFruit = null;
        }
    }

    private void ActivateFrightenedMode()
    {
        double duration = Math.Max(1.5, 6.5 - (Level - 1) * 0.65);
        _frightenedTimer = duration;
        FrightenedComboCount = 0;

        foreach (var ghost in Ghosts)
        {
            if (ghost.Mode is GhostMode.Scatter or GhostMode.Chase or GhostMode.Frightened)
            {
                if (ghost.Mode != GhostMode.Frightened)
                {
                    ghost.Dir = ghost.Dir.Opposite();
                }
                ghost.Mode = GhostMode.Frightened;
                ghost.FrightenedFlash = duration <= FrightenedFlashThresholdSeconds;
                ghost.LastDecisionTile = new GridPos(-1, -1);
            }
        }
    }

    private double ComputeEffectiveGhostSpeed(GhostState ghost)
    {
        double baseSpeed = ghost.SpeedTilesPerSec;
        if (ghost.Id == GhostId.Blinky && ghost.Mode is GhostMode.Scatter or GhostMode.Chase)
        {
            if (ghost.CruiseElroyStage == 2)
            {
                baseSpeed *= 1.12;
            }
            else if (ghost.CruiseElroyStage == 1)
            {
                baseSpeed *= 1.06;
            }
        }

        if (ghost.Mode == GhostMode.Eaten)
        {
            return baseSpeed * EatenGhostSpeedMultiplier;
        }

        if (ghost.Mode == GhostMode.Frightened)
        {
            return baseSpeed * FrightenedGhostSpeedMultiplier;
        }

        if (ghost.Mode is GhostMode.InHouse or GhostMode.ExitingHouse)
        {
            return baseSpeed * 0.55;
        }

        if (ghost.InTunnel)
        {
            return baseSpeed * TunnelGhostSpeedMultiplier;
        }

        return baseSpeed;
    }

    private void MoveGhosts(double dt)
    {
        var blinky = GetGhost(GhostId.Blinky);

        foreach (var ghost in Ghosts)
        {
            if (ghost.Mode == GhostMode.InHouse)
            {
                ghost.ReleaseTimer -= dt;
                if (ghost.ReleaseTimer <= 0.0 || Maze.DotsEaten >= ghost.DotReleaseThreshold && ghost.Id != GhostId.Pinky && ghost.ReleaseTimer <= 1.2)
                {
                    // Pinky sale rápido; Inky/Clyde por temporizador o umbral de puntos.
                    ghost.Mode = GhostMode.ExitingHouse;
                    ghost.LastDecisionTile = new GridPos(-1, -1);
                }
                else
                {
                    // Pequeño vaivén vertical visual dentro de la casa.
                    ghost.VisualY = ghost.HouseSpawnPos.Row + Math.Sin(ElapsedSeconds * 5.0 + (int)ghost.Id) * 0.14;
                    continue;
                }
            }

            ghost.InTunnel = Maze.Definition.IsTunnel(ghost.Pos.Col, ghost.Pos.Row);
            double speed = ComputeEffectiveGhostSpeed(ghost);
            double remainingDist = speed * dt;

            int safety = 0;
            while (remainingDist > 1e-6 && safety++ < 8)
            {
                double dxCenter = ghost.Pos.Col - ghost.VisualX;
                double dyCenter = ghost.Pos.Row - ghost.VisualY;
                double distToCenter = Math.Abs(dxCenter) + Math.Abs(dyCenter);

                if (distToCenter < 0.04 && ghost.LastDecisionTile != ghost.Pos)
                {
                    ghost.VisualX = ghost.Pos.Col;
                    ghost.VisualY = ghost.Pos.Row;

                    if (ghost.Mode == GhostMode.ExitingHouse && ghost.Pos == Maze.Definition.GhostHouseExitTile)
                    {
                        ghost.Mode = GlobalMode == GlobalGhostMode.Chase ? GhostMode.Chase : GhostMode.Scatter;
                    }
                    else if (ghost.Mode == GhostMode.Eaten && ghost.Pos == Maze.Definition.GhostDoorTile)
                    {
                        ghost.Mode = GhostMode.ExitingHouse;
                        ghost.Dir = Direction.Up;
                        ghost.LastDecisionTile = ghost.Pos;
                    }

                    var target = GhostAi.ComputeTargetTile(ghost, Player.Pos, Player.Dir, blinky.Pos, GlobalMode, Maze.Definition);
                    ghost.TargetTile = target;
                    ghost.Dir = GhostAi.ChooseDirection(ghost, target, Maze.Definition, _rng, allowReverse: ghost.ReversePending);
                    ghost.ReversePending = false;
                    ghost.LastDecisionTile = ghost.Pos;
                }

                var (dc, dr) = ghost.Dir.Delta();
                if (!Maze.Definition.IsWalkableForGhost(ghost.Pos.Col + dc, ghost.Pos.Row + dr, ghost.Mode))
                {
                    var target = GhostAi.ComputeTargetTile(ghost, Player.Pos, Player.Dir, blinky.Pos, GlobalMode, Maze.Definition);
                    ghost.TargetTile = target;
                    ghost.Dir = GhostAi.ChooseDirection(ghost, target, Maze.Definition, _rng, allowReverse: true);
                    (dc, dr) = ghost.Dir.Delta();
                    if (!Maze.Definition.IsWalkableForGhost(ghost.Pos.Col + dc, ghost.Pos.Row + dr, ghost.Mode))
                    {
                        break;
                    }
                }

                double targetX = ghost.Pos.Col + dc;
                double targetY = ghost.Pos.Row + dr;
                double distToNext = Math.Abs(targetX - ghost.VisualX) + Math.Abs(targetY - ghost.VisualY);
                double advance = Math.Min(remainingDist, distToNext);

                ghost.VisualX += dc * advance;
                ghost.VisualY += dr * advance;
                remainingDist -= advance;

                if (advance >= distToNext - 1e-6)
                {
                    ghost.PrevPos = ghost.Pos;
                    int wrappedCol = Maze.Definition.WrapCol(ghost.Pos.Col + dc);
                    int nextRow = ghost.Pos.Row + dr;
                    ghost.Pos = new GridPos(wrappedCol, nextRow);
                    ghost.VisualX = ghost.Pos.Col;
                    ghost.VisualY = ghost.Pos.Row;
                    ghost.InTunnel = Maze.Definition.IsTunnel(ghost.Pos.Col, ghost.Pos.Row);
                    ghost.LastDecisionTile = new GridPos(-1, -1);

                    // Comprobar llegada a salida o regreso a la casa.
                    if (ghost.Mode == GhostMode.ExitingHouse && ghost.Pos == Maze.Definition.GhostHouseExitTile)
                    {
                        ghost.Mode = GlobalMode == GlobalGhostMode.Chase ? GhostMode.Chase : GhostMode.Scatter;
                    }
                    else if (ghost.Mode == GhostMode.Eaten && ghost.Pos == Maze.Definition.GhostDoorTile)
                    {
                        ghost.Mode = GhostMode.ExitingHouse;
                    }
                }
            }
        }
    }

    private void UpdateGhostTargets()
    {
        var blinky = GetGhost(GhostId.Blinky);
        foreach (var ghost in Ghosts)
        {
            ghost.TargetTile = GhostAi.ComputeTargetTile(
                ghost, Player.Pos, Player.Dir, blinky.Pos, GlobalMode, Maze.Definition);
        }
    }

    private void CheckGhostCollisions()
    {
        foreach (var ghost in Ghosts)
        {
            if (ghost.Mode is GhostMode.Eaten or GhostMode.InHouse or GhostMode.ExitingHouse)
            {
                continue;
            }

            double dx = Math.Abs(Player.VisualX - ghost.VisualX);
            if (dx > Maze.Definition.Width * 0.5)
            {
                dx = Maze.Definition.Width - dx;
            }
            double dy = Math.Abs(Player.VisualY - ghost.VisualY);
            double distSq = dx * dx + dy * dy;

            if (distSq <= 0.55 * 0.55)
            {
                if (ghost.Mode == GhostMode.Frightened)
                {
                    int comboPoints = EatGhost(ghost);
                    _ = comboPoints;
                }
                else
                {
                    TriggerPlayerDeath();
                    return;
                }
            }
        }
    }

    public int EatGhost(GhostState ghost)
    {
        int shift = Math.Min(FrightenedComboCount, 3);
        int points = 200 << shift; // 200 -> 400 -> 800 -> 1600
        FrightenedComboCount++;
        GhostsEatenTotal++;

        ghost.Mode = GhostMode.Eaten;
        ghost.FrightenedFlash = false;
        ghost.LastDecisionTile = new GridPos(-1, -1);
        ghost.TargetTile = Maze.Definition.GhostDoorTile;

        AddScore(points, ghost.VisualX, ghost.VisualY, points.ToString());
        _audioQueue.Add(AudioEventKind.EatGhost);
        return points;
    }

    private void TriggerPlayerDeath()
    {
        Phase = SessionPhase.Dying;
        _phaseTimer = DeathDelaySeconds;
        _audioQueue.Add(AudioEventKind.Death);
    }
}
