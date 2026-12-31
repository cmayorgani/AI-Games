namespace Centipede.Simulation;

/// <summary>
/// Simulación pura y determinista de Centipede — Jardín Táctico (grilla 28×30).
/// Sin dependencias de Godot.
/// </summary>
public sealed class CentipedeSession
{
    public const int GridWidth = 28;
    public const int GridHeight = 30;
    public const int PlayerZoneRows = 6;
    public const int PlayerMinY = GridHeight - PlayerZoneRows; // 24
    public const int PlayerMaxY = GridHeight - 1;              // 29
    public const int InitialLives = 3;
    public const int ExtraLifeInterval = 10_000;
    public const int FleaMushroomThreshold = 5;
    public const int ScorpionMinY = 4;
    public const int ScorpionMaxY = 18;
    public const int MaxRapidProjectiles = 3;

    public const int MushroomDestroyPoints = 1;
    public const int MushroomRegenPoints = 5;
    public const int BodySegmentPoints = 10;
    public const int HeadSegmentPoints = 100;
    public const int FleaPoints = 200;
    public const int SpiderFarPoints = 300;
    public const int SpiderMediumPoints = 600;
    public const int SpiderClosePoints = 900;
    public const int ScorpionPoints = 1000;

    private readonly Random _rng;
    private readonly Dictionary<GridPos, MushroomState> _mushrooms = new();
    private readonly List<CentipedeSegment> _segments = new();
    private readonly List<Projectile> _projectiles = new();
    private readonly List<FloatingScore> _floatingScores = new();
    private readonly List<GameEventKind> _pendingEvents = new();

    private int _nextSegmentId = 1;
    private int _nextChainId = 1;
    private int _nextProjectileId = 1;
    private int _nextExtraLifeScore = ExtraLifeInterval;
    private int _initialHighScore;
    private int _moveInputX;
    private int _moveInputY;
    private float? _mouseTargetX;
    private float? _mouseTargetY;
    private bool _fireHeld;

    private double _playerMoveAccum;
    private double _fireCooldown;
    private double _centipedeAccum;
    private double _spiderAccum;
    private double _fleaAccum;
    private double _scorpionAccum;
    private double _spiderSpawnTimer;
    private double _scorpionSpawnTimer;
    private double _fleaSpawnTimer;
    private double _invulnerabilityTimer;

    public int Seed { get; }
    public FireMode FireMode { get; private set; }
    public bool MouseControlEnabled { get; private set; }
    public bool Paused { get; private set; }
    public bool IsFinished { get; private set; }
    public string EndReason { get; private set; } = string.Empty;

    public int PlayerX { get; private set; } = GridWidth / 2;
    public int PlayerY { get; private set; } = GridHeight - 2;
    public GridPos PlayerPosition => new(PlayerX, PlayerY);
    public bool IsInvulnerable => _invulnerabilityTimer > 0.0;
    public double InvulnerabilityRemaining => Math.Max(0.0, _invulnerabilityTimer);

    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public int Lives { get; private set; } = InitialLives;
    public int Wave { get; private set; } = 1;
    public double ElapsedSeconds { get; private set; }

    public int SegmentsDestroyed { get; private set; }
    public int HeadsDestroyed { get; private set; }
    public int MushroomsDestroyed { get; private set; }
    public int MushroomsRegenerated { get; private set; }
    public int SpidersDestroyed { get; private set; }
    public int FleasDestroyed { get; private set; }
    public int ScorpionsDestroyed { get; private set; }
    public int ExtraLivesEarned { get; private set; }

    public IReadOnlyDictionary<GridPos, MushroomState> Mushrooms => _mushrooms;
    public IReadOnlyList<CentipedeSegment> Segments => _segments;
    public IReadOnlyList<Projectile> Projectiles => _projectiles;
    public IReadOnlyList<FloatingScore> FloatingScores => _floatingScores;
    public SpiderState? Spider { get; private set; }
    public FleaState? Flea { get; private set; }
    public ScorpionState? Scorpion { get; private set; }

    /// <summary>Intervalo en segundos entre pasos del ciempiés según la oleada actual.</summary>
    public double CentipedeStepInterval => Math.Max(0.055, 0.145 - (Wave - 1) * 0.011);
    public double SpiderStepInterval => Math.Max(0.09, 0.155 - (Wave - 1) * 0.006);
    public double FleaBaseStepInterval => Math.Max(0.055, 0.095 - (Wave - 1) * 0.004);
    public double ScorpionStepInterval => Math.Max(0.075, 0.125 - (Wave - 1) * 0.005);

    public int BottomZoneMushroomCount
    {
        get
        {
            int count = 0;
            foreach (var m in _mushrooms.Values)
            {
                if (m.Y >= PlayerMinY)
                {
                    count++;
                }
            }
            return count;
        }
    }

    public int MaxActiveProjectiles => FireMode == FireMode.ClasicoArcade ? 1 : MaxRapidProjectiles;

    public CentipedeSession(
        int seed = 2026,
        FireMode fireMode = FireMode.ClasicoArcade,
        int initialHighScore = 0,
        bool populateInitialField = true,
        bool mouseControlEnabled = false)
    {
        Seed = seed;
        _rng = new Random(seed);
        FireMode = fireMode;
        MouseControlEnabled = mouseControlEnabled;
        _initialHighScore = Math.Max(0, initialHighScore);
        HighScore = _initialHighScore;

        ResetSpawnTimers();

        if (populateInitialField)
        {
            GenerateInitialMushrooms();
            SpawnWaveCentipede(Wave);
        }
    }

    public void SetFireMode(FireMode mode) => FireMode = mode;

    public void SetMouseControl(bool enabled)
    {
        MouseControlEnabled = enabled;
        if (!enabled)
        {
            _mouseTargetX = null;
            _mouseTargetY = null;
        }
    }

    public void SetPaused(bool paused) => Paused = paused;

    public void SetMoveInput(int dx, int dy)
    {
        _moveInputX = Math.Clamp(dx, -1, 1);
        _moveInputY = Math.Clamp(dy, -1, 1);
    }

    public void SetMouseTarget(float? gridX, float? gridY)
    {
        if (!gridX.HasValue || !gridY.HasValue)
        {
            _mouseTargetX = null;
            _mouseTargetY = null;
            return;
        }

        _mouseTargetX = Math.Clamp(gridX.Value, 0f, GridWidth - 1f);
        _mouseTargetY = Math.Clamp(gridY.Value, PlayerMinY, PlayerMaxY);
    }

    public void SetFireHeld(bool held) => _fireHeld = held;

    public IReadOnlyList<GameEventKind> ConsumeEvents()
    {
        if (_pendingEvents.Count == 0)
        {
            return Array.Empty<GameEventKind>();
        }
        var snapshot = _pendingEvents.ToArray();
        _pendingEvents.Clear();
        return snapshot;
    }

    /// <summary>
    /// Coloca o actualiza un hongo en la grilla (ignora coordenadas fuera de rango).
    /// </summary>
    public bool SetMushroom(int x, int y, int hp = MushroomState.MaxHp, bool isPoisoned = false)
    {
        if (!IsInsideGrid(x, y))
        {
            return false;
        }
        var pos = new GridPos(x, y);
        _mushrooms[pos] = new MushroomState(x, y, hp, isPoisoned);
        return true;
    }

    public void ClearMushrooms() => _mushrooms.Clear();

    public void ClearCentipede() => _segments.Clear();

    public void SetPlayerPosition(int x, int y)
    {
        PlayerX = Math.Clamp(x, 0, GridWidth - 1);
        PlayerY = Math.Clamp(y, PlayerMinY, PlayerMaxY);
    }

    /// <summary>
    /// Intenta mover al jugador hacia una posición objetivo (mouse/trackball), respetando la zona baja.
    /// </summary>
    public void MovePlayerToward(float targetGridX, float targetGridY)
    {
        int clampedX = Math.Clamp((int)MathF.Round(targetGridX), 0, GridWidth - 1);
        int clampedY = Math.Clamp((int)MathF.Round(targetGridY), PlayerMinY, PlayerMaxY);

        int dx = Math.Sign(clampedX - PlayerX);
        int dy = Math.Sign(clampedY - PlayerY);
        if (dx != 0 || dy != 0)
        {
            TryStepPlayer(dx, dy);
        }
    }

    /// <summary>
    /// Genera una cadena de ciempiés con el primer segmento como cabeza y el resto como cuerpo.
    /// </summary>
    public int SpawnCentipedeChain(int headX, int headY, int length, int dirX = 1, bool poisonedDive = false)
    {
        int chainId = _nextChainId++;
        int clampedDir = dirX >= 0 ? 1 : -1;
        for (int i = 0; i < Math.Max(1, length); i++)
        {
            int sx = Math.Clamp(headX - clampedDir * i, 0, GridWidth - 1);
            int sy = Math.Clamp(headY, 0, GridHeight - 1);
            var seg = new CentipedeSegment(
                id: _nextSegmentId++,
                x: sx,
                y: sy,
                dirX: clampedDir,
                isHead: i == 0,
                chainId: chainId,
                isDiving: poisonedDive,
                poisonedDive: poisonedDive);
            _segments.Add(seg);
        }
        return chainId;
    }

    public SpiderState SpawnSpider(int x, int y, int dirX = 1, int dirY = -1)
    {
        int clampedY = Math.Clamp(y, PlayerMinY, PlayerMaxY);
        Spider = new SpiderState(x, clampedY, dirX, dirY);
        _spiderAccum = 0.0;
        return Spider;
    }

    public FleaState SpawnFlea(int x, int y = 0, int hp = FleaState.MaxHp)
    {
        Flea = new FleaState(Math.Clamp(x, 0, GridWidth - 1), Math.Clamp(y, 0, PlayerMaxY), hp);
        _fleaAccum = 0.0;
        return Flea;
    }

    public ScorpionState SpawnScorpion(int y, int dirX = 1, int? startX = null)
    {
        int clampedY = Math.Clamp(y, ScorpionMinY, ScorpionMaxY);
        int d = dirX >= 0 ? 1 : -1;
        int sx = startX ?? (d > 0 ? 0 : GridWidth - 1);
        Scorpion = new ScorpionState(sx, clampedY, d);
        _scorpionAccum = 0.0;
        return Scorpion;
    }

    /// <summary>
    /// Intenta disparar un proyectil vertical desde la posición del jugador.
    /// </summary>
    public bool TryFire()
    {
        if (Paused || IsFinished)
        {
            return false;
        }
        if (_projectiles.Count >= MaxActiveProjectiles)
        {
            return false;
        }
        if (_fireCooldown > 0.0)
        {
            return false;
        }

        var proj = new Projectile(_nextProjectileId++, PlayerX, PlayerY - 0.55f);
        _projectiles.Add(proj);
        _fireCooldown = FireMode == FireMode.ClasicoArcade ? 0.06 : 0.11;
        Emit(GameEventKind.ShotFired);
        return true;
    }

    /// <summary>
    /// Calcula los puntos de la araña según la distancia al jugador: 300 (lejos), 600 (media), 900 (quemarropa).
    /// </summary>
    public static int CalculateSpiderPoints(GridPos spiderPos, GridPos playerPos)
    {
        double dx = spiderPos.X - playerPos.X;
        double dy = spiderPos.Y - playerPos.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist <= 3.0)
        {
            return SpiderClosePoints;
        }
        if (dist <= 7.0)
        {
            return SpiderMediumPoints;
        }
        return SpiderFarPoints;
    }

    /// <summary>
    /// Avanza la simulación determinista en pasos de delta segundos.
    /// </summary>
    public void Update(double delta)
    {
        if (Paused || IsFinished || delta <= 0.0)
        {
            return;
        }

        double remaining = Math.Min(delta, 0.25);
        const double maxSubStep = 1.0 / 60.0;
        while (remaining > 1e-6 && !IsFinished)
        {
            double step = Math.Min(remaining, maxSubStep);
            StepSimulation(step);
            remaining -= step;
        }
    }

    /// <summary>
    /// Avanza exactamente un tick de movimiento del ciempiés (útil para simulación y pruebas).
    /// </summary>
    public void StepCentipede()
    {
        var chainIds = new List<int>();
        foreach (var seg in _segments)
        {
            if (!chainIds.Contains(seg.ChainId))
            {
                chainIds.Add(seg.ChainId);
            }
        }

        foreach (int chainId in chainIds)
        {
            var chain = _segments.Where(s => s.ChainId == chainId).ToList();
            if (chain.Count == 0)
            {
                continue;
            }

            // Asegurar que el primer elemento sea la cabeza
            var head = chain[0];
            head.IsHead = true;

            var prevPositions = new GridPos[chain.Count];
            var prevDirs = new int[chain.Count];
            var prevVerticalDirs = new int[chain.Count];
            var prevDiving = new bool[chain.Count];
            var prevPoisonedDive = new bool[chain.Count];

            for (int i = 0; i < chain.Count; i++)
            {
                prevPositions[i] = chain[i].Position;
                prevDirs[i] = chain[i].DirX;
                prevVerticalDirs[i] = chain[i].VerticalDir;
                prevDiving[i] = chain[i].IsDiving;
                prevPoisonedDive[i] = chain[i].PoisonedDive;
            }

            MoveHead(head);

            // Cada segmento posterior sigue exactamente al segmento anterior
            for (int i = 1; i < chain.Count; i++)
            {
                var seg = chain[i];
                seg.RecordHistory(prevPositions[i]);
                seg.X = prevPositions[i - 1].X;
                seg.Y = prevPositions[i - 1].Y;
                seg.DirX = prevDirs[i - 1];
                seg.VerticalDir = prevVerticalDirs[i - 1];
                seg.IsDiving = prevDiving[i - 1];
                seg.PoisonedDive = prevPoisonedDive[i - 1];
            }
        }

        CheckPlayerHazardCollisions();
    }

    /// <summary>
    /// Avanza exactamente un tick de la Araña si está activa.
    /// </summary>
    public void StepSpider()
    {
        if (Spider == null)
        {
            return;
        }

        Spider.PreviousPosition = Spider.Position;
        Spider.StepCounter++;

        int nextX = Spider.X + Spider.DirX;
        int nextY = Spider.Y + Spider.DirY;

        if (nextY < PlayerMinY)
        {
            nextY = PlayerMinY + 1;
            Spider.DirY = 1;
        }
        else if (nextY > PlayerMaxY)
        {
            nextY = PlayerMaxY - 1;
            Spider.DirY = -1;
        }

        // Pequeña variación vertical aleatoria ocasional para emular el zigzag errático del clásico
        if (Spider.StepCounter % 4 == 0 && _rng.NextDouble() < 0.25)
        {
            Spider.DirY = -Spider.DirY;
        }

        Spider.X = nextX;
        Spider.Y = Math.Clamp(nextY, PlayerMinY, PlayerMaxY);

        if (Spider.X < 0 || Spider.X >= GridWidth)
        {
            Spider = null;
            _spiderSpawnTimer = 4.5 + _rng.NextDouble() * 4.0;
            return;
        }

        var pos = Spider.Position;
        if (_mushrooms.ContainsKey(pos) && _rng.NextDouble() < 0.65)
        {
            _mushrooms.Remove(pos);
            Spider.MushroomsEaten++;
        }

        CheckPlayerHazardCollisions();
    }

    /// <summary>
    /// Avanza exactamente un tick de la Pulga si está activa.
    /// </summary>
    public void StepFlea()
    {
        if (Flea == null)
        {
            return;
        }

        int currentY = Flea.Y;
        var currentPos = new GridPos(Flea.X, currentY);

        // Siembra hongos normales al descender (evita bloquear la última fila)
        if (currentY >= 1 && currentY < PlayerMaxY && !_mushrooms.ContainsKey(currentPos))
        {
            if (_rng.NextDouble() < 0.35)
            {
                _mushrooms[currentPos] = new MushroomState(Flea.X, currentY, MushroomState.MaxHp, false);
            }
        }

        Flea.Y += 1;
        if (Flea.Y >= GridHeight)
        {
            Flea = null;
            _fleaSpawnTimer = 2.0 + _rng.NextDouble() * 2.0;
            return;
        }

        CheckPlayerHazardCollisions();
    }

    /// <summary>
    /// Avanza exactamente un tick del Escorpión si está activo.
    /// </summary>
    public void StepScorpion()
    {
        if (Scorpion == null)
        {
            return;
        }

        PoisonMushroomAt(Scorpion.Position);
        Scorpion.X += Scorpion.DirX;

        if (Scorpion.X < 0 || Scorpion.X >= GridWidth)
        {
            Scorpion = null;
            _scorpionSpawnTimer = 10.0 + _rng.NextDouble() * 7.0;
            return;
        }

        PoisonMushroomAt(Scorpion.Position);
    }

    /// <summary>
    /// Fuerza la pérdida de una vida (o evalúa colisión real), regenerando hongos dañados por +5 pts cada uno.
    /// </summary>
    public void ApplyPlayerHit(string reason = "Sin vidas restantes")
    {
        if (IsFinished)
        {
            return;
        }

        Lives = Math.Max(0, Lives - 1);
        _projectiles.Clear();
        Spider = null;
        Flea = null;
        Scorpion = null;
        Emit(GameEventKind.LifeLost);

        // Entre vidas, todo hongo dañado o envenenado se regenera a HP 4 otorgando +5 pts cada uno
        RegenerateDamagedMushrooms();

        if (Lives <= 0)
        {
            IsFinished = true;
            EndReason = reason;
            Emit(GameEventKind.GameOver);
            return;
        }

        PlayerX = GridWidth / 2;
        PlayerY = GridHeight - 2;
        _invulnerabilityTimer = 1.6;
        ResetSpawnTimers();
        RelocateCentipedeAbovePlayerZone();
    }

    public int RegenerateDamagedMushrooms()
    {
        int repaired = 0;
        var sorted = _mushrooms.Values
            .Where(m => m.Hp < MushroomState.MaxHp || m.IsPoisoned)
            .OrderBy(m => m.Y)
            .ThenBy(m => m.X)
            .ToList();

        foreach (var m in sorted)
        {
            m.Hp = MushroomState.MaxHp;
            m.IsPoisoned = false;
            repaired++;
            MushroomsRegenerated++;
            AddScore(MushroomRegenPoints, m.X, m.Y, isSpecial: false);
            Emit(GameEventKind.MushroomRegenerated);
        }

        return repaired;
    }

    public SessionSummary GetSummary() => new(
        Seed: Seed,
        FinalScore: Score,
        HighScore: HighScore,
        IsNewHighScore: Score > _initialHighScore,
        WaveReached: Wave,
        SegmentsDestroyed: SegmentsDestroyed,
        HeadsDestroyed: HeadsDestroyed,
        MushroomsDestroyed: MushroomsDestroyed,
        MushroomsRegenerated: MushroomsRegenerated,
        SpidersDestroyed: SpidersDestroyed,
        FleasDestroyed: FleasDestroyed,
        ScorpionsDestroyed: ScorpionsDestroyed,
        ExtraLivesEarned: ExtraLivesEarned,
        ElapsedSeconds: ElapsedSeconds,
        FireMode: FireMode,
        EndReason: string.IsNullOrEmpty(EndReason) ? (IsFinished ? "Partida finalizada" : "En curso") : EndReason);

    private void StepSimulation(double dt)
    {
        ElapsedSeconds += dt;

        if (_invulnerabilityTimer > 0.0)
        {
            _invulnerabilityTimer = Math.Max(0.0, _invulnerabilityTimer - dt);
        }
        if (_fireCooldown > 0.0)
        {
            _fireCooldown = Math.Max(0.0, _fireCooldown - dt);
        }

        UpdatePlayerMovement(dt);

        if (_fireHeld)
        {
            TryFire();
        }

        UpdateProjectiles(dt);
        UpdateFloatingScores(dt);

        _centipedeAccum += dt;
        while (_centipedeAccum >= CentipedeStepInterval && !IsFinished)
        {
            _centipedeAccum -= CentipedeStepInterval;
            StepCentipede();
        }

        UpdateSpawners(dt);

        if (Spider != null)
        {
            _spiderAccum += dt;
            while (_spiderAccum >= SpiderStepInterval && Spider != null && !IsFinished)
            {
                _spiderAccum -= SpiderStepInterval;
                StepSpider();
            }
        }

        if (Flea != null)
        {
            double fleaInterval = FleaBaseStepInterval / Flea.SpeedMultiplier;
            _fleaAccum += dt;
            while (_fleaAccum >= fleaInterval && Flea != null && !IsFinished)
            {
                _fleaAccum -= fleaInterval;
                StepFlea();
            }
        }

        if (Scorpion != null)
        {
            _scorpionAccum += dt;
            while (_scorpionAccum >= ScorpionStepInterval && Scorpion != null && !IsFinished)
            {
                _scorpionAccum -= ScorpionStepInterval;
                StepScorpion();
            }
        }

        // Progresión de oleada al eliminar todos los segmentos de ciempiés
        if (_segments.Count == 0 && !IsFinished)
        {
            AdvanceWave();
        }
    }

    private void UpdatePlayerMovement(double dt)
    {
        const double stepInterval = 0.045;
        _playerMoveAccum += dt;
        if (_playerMoveAccum < stepInterval)
        {
            return;
        }
        _playerMoveAccum = 0.0;

        if (MouseControlEnabled && _mouseTargetX.HasValue && _mouseTargetY.HasValue)
        {
            MovePlayerToward(_mouseTargetX.Value, _mouseTargetY.Value);
            return;
        }

        if (_moveInputX != 0 || _moveInputY != 0)
        {
            TryStepPlayer(_moveInputX, _moveInputY);
        }
    }

    private void TryStepPlayer(int dx, int dy)
    {
        int nextX = Math.Clamp(PlayerX + dx, 0, GridWidth - 1);
        int nextY = Math.Clamp(PlayerY + dy, PlayerMinY, PlayerMaxY);

        var target = new GridPos(nextX, nextY);
        if (!_mushrooms.ContainsKey(target))
        {
            PlayerX = nextX;
            PlayerY = nextY;
            return;
        }

        // Deslizamiento lateral/vertical si solo un eje está bloqueado por un hongo
        if (dx != 0 && !_mushrooms.ContainsKey(new GridPos(nextX, PlayerY)))
        {
            PlayerX = nextX;
        }
        else if (dy != 0 && !_mushrooms.ContainsKey(new GridPos(PlayerX, nextY)))
        {
            PlayerY = nextY;
        }
    }

    private void UpdateProjectiles(double dt)
    {
        const float projectileSpeedCellsPerSec = 68.0f;

        for (int i = _projectiles.Count - 1; i >= 0; i--)
        {
            var proj = _projectiles[i];
            float oldY = proj.Y;
            float newY = oldY - projectileSpeedCellsPerSec * (float)dt;
            bool hit = false;

            int startRow = (int)MathF.Floor(oldY + 0.5f);
            int endRow = (int)MathF.Floor(newY + 0.5f);
            for (int row = startRow; row >= endRow; row--)
            {
                if (row < 0)
                {
                    hit = true;
                    break;
                }
                if (CheckProjectileHitAt(proj.X, row))
                {
                    hit = true;
                    break;
                }
            }

            if (hit || newY < -0.5f)
            {
                _projectiles.RemoveAt(i);
            }
            else
            {
                proj.Y = newY;
            }
        }
    }

    private bool CheckProjectileHitAt(int x, int y)
    {
        var pos = new GridPos(x, y);

        // 1. Escorpión (+1000)
        if (Scorpion != null && Scorpion.X == x && Scorpion.Y == y)
        {
            Scorpion = null;
            ScorpionsDestroyed++;
            _scorpionSpawnTimer = 11.0 + _rng.NextDouble() * 6.0;
            AddScore(ScorpionPoints, x, y, isSpecial: true);
            Emit(GameEventKind.ScorpionDestroyed);
            return true;
        }

        // 2. Araña (+300 / +600 / +900 por distancia al jugador)
        if (Spider != null && Spider.X == x && Spider.Y == y)
        {
            int pts = CalculateSpiderPoints(Spider.Position, PlayerPosition);
            Spider = null;
            SpidersDestroyed++;
            _spiderSpawnTimer = 4.5 + _rng.NextDouble() * 4.0;
            AddScore(pts, x, y, isSpecial: true);
            Emit(GameEventKind.SpiderHit);
            return true;
        }

        // 3. Pulga (2 HP, acelera al 1er impacto, +200 al destruir)
        if (Flea != null && Flea.X == x && Flea.Y == y)
        {
            Flea.Hp -= 1;
            if (Flea.Hp <= 0)
            {
                Flea = null;
                FleasDestroyed++;
                _fleaSpawnTimer = 3.0 + _rng.NextDouble() * 2.5;
                AddScore(FleaPoints, x, y, isSpecial: true);
                Emit(GameEventKind.FleaDestroyed);
            }
            else
            {
                Emit(GameEventKind.FleaHit);
            }
            return true;
        }

        // 4. Segmento de ciempiés (divide cadena y coloca hongo normal)
        for (int i = 0; i < _segments.Count; i++)
        {
            var seg = _segments[i];
            if (seg.X == x && seg.Y == y)
            {
                HitCentipedeSegment(i);
                return true;
            }
        }

        // 5. Hongo destructible (4 HP, +1 al destruir)
        if (_mushrooms.TryGetValue(pos, out var mushroom))
        {
            mushroom.Hp -= 1;
            if (mushroom.Hp <= 0)
            {
                _mushrooms.Remove(pos);
                MushroomsDestroyed++;
                AddScore(MushroomDestroyPoints, x, y, isSpecial: false);
                Emit(GameEventKind.MushroomDestroyed);
            }
            else
            {
                Emit(GameEventKind.MushroomHit);
            }
            return true;
        }

        return false;
    }

    private void HitCentipedeSegment(int index)
    {
        var hitSeg = _segments[index];
        int oldChainId = hitSeg.ChainId;
        int oldDirX = hitSeg.DirX;
        bool wasHead = hitSeg.IsHead;
        var hitPos = hitSeg.Position;

        // Colocar un hongo normal donde murió el segmento
        _mushrooms[hitPos] = new MushroomState(hitPos.X, hitPos.Y, MushroomState.MaxHp, false);

        if (wasHead)
        {
            HeadsDestroyed++;
            AddScore(HeadSegmentPoints, hitPos.X, hitPos.Y, isSpecial: false);
            Emit(GameEventKind.HeadDestroyed);
        }
        else
        {
            AddScore(BodySegmentPoints, hitPos.X, hitPos.Y, isSpecial: false);
            Emit(GameEventKind.SegmentHit);
        }
        SegmentsDestroyed++;

        // Localizar segmentos restantes que pertenecían a la misma cadena, detrás del impactado
        var trailing = new List<CentipedeSegment>();
        bool passedHit = false;
        for (int i = 0; i < _segments.Count; i++)
        {
            var seg = _segments[i];
            if (seg.ChainId != oldChainId)
            {
                continue;
            }
            if (ReferenceEquals(seg, hitSeg))
            {
                passedHit = true;
                continue;
            }
            if (passedHit)
            {
                trailing.Add(seg);
            }
        }

        _segments.RemoveAt(index);

        // El segmento inmediatamente posterior se convierte en una nueva Cabeza independiente
        if (trailing.Count > 0)
        {
            int newChainId = _nextChainId++;
            for (int i = 0; i < trailing.Count; i++)
            {
                var seg = trailing[i];
                seg.ChainId = newChainId;
                if (i == 0)
                {
                    seg.IsHead = true;
                    // Mantiene su dirección inicial para chocar con el hongo recién creado,
                    // bajar una fila e invertir sentido de forma auténtica sin solaparse con su cola.
                    seg.DirX = oldDirX;
                }
                else
                {
                    seg.IsHead = false;
                }
            }
        }
    }

    private void MoveHead(CentipedeSegment head)
    {
        var prev = head.Position;
        head.RecordHistory(prev);

        // Si ya está sobre un hongo envenenado, iniciar caída vertical directa
        if (!head.PoisonedDive && _mushrooms.TryGetValue(prev, out var onMush) && onMush.IsPoisoned)
        {
            head.PoisonedDive = true;
            head.IsDiving = true;
            Emit(GameEventKind.PoisonDive);
        }

        // Inmersión vertical recta por hongo envenenado hasta el fondo de la zona del jugador
        if (head.PoisonedDive)
        {
            if (head.Y < PlayerMaxY)
            {
                head.Y += 1;
                return;
            }

            // Al llegar al fondo retoma zigzag horizontal normal
            head.PoisonedDive = false;
            head.IsDiving = false;
            head.DirX = -head.DirX;
            head.VerticalDir = -1;
            return;
        }

        int nextX = head.X + head.DirX;
        bool outOfBounds = nextX < 0 || nextX >= GridWidth;
        MushroomState? blockingMushroom = null;
        if (!outOfBounds)
        {
            _mushrooms.TryGetValue(new GridPos(nextX, head.Y), out blockingMushroom);
        }

        if (blockingMushroom != null && blockingMushroom.IsPoisoned)
        {
            // Al tocar un hongo envenenado se lanza en picada vertical recta hacia el jugador
            head.PoisonedDive = true;
            head.IsDiving = true;
            Emit(GameEventKind.PoisonDive);
            if (head.Y < PlayerMaxY)
            {
                head.Y += 1;
            }
            else
            {
                head.PoisonedDive = false;
                head.IsDiving = false;
                head.DirX = -head.DirX;
            }
            return;
        }

        if (outOfBounds || blockingMushroom != null)
        {
            head.DirX = -head.DirX;
            if (head.Y < PlayerMinY)
            {
                head.VerticalDir = 1;
                head.Y = Math.Min(PlayerMaxY, head.Y + 1);
            }
            else
            {
                if (head.Y >= PlayerMaxY)
                {
                    head.VerticalDir = -1;
                }
                else if (head.Y <= PlayerMinY)
                {
                    head.VerticalDir = 1;
                }
                head.Y = Math.Clamp(head.Y + head.VerticalDir, PlayerMinY, PlayerMaxY);
            }
            head.IsDiving = false;
            return;
        }

        head.X = nextX;
    }

    private void CheckPlayerHazardCollisions()
    {
        if (IsInvulnerable || IsFinished)
        {
            return;
        }

        if (Spider != null && Spider.X == PlayerX && Spider.Y == PlayerY)
        {
            ApplyPlayerHit("Alcanzado por la araña");
            return;
        }

        if (Flea != null && Flea.X == PlayerX && Flea.Y == PlayerY)
        {
            ApplyPlayerHit("Alcanzado por la pulga");
            return;
        }

        foreach (var seg in _segments)
        {
            if (seg.X == PlayerX && seg.Y == PlayerY)
            {
                ApplyPlayerHit("Alcanzado por el ciempiés");
                return;
            }
        }
    }

    private void UpdateSpawners(double dt)
    {
        if (Spider == null)
        {
            _spiderSpawnTimer -= dt;
            if (_spiderSpawnTimer <= 0.0)
            {
                bool fromLeft = _rng.Next(2) == 0;
                int x = fromLeft ? 0 : GridWidth - 1;
                int y = _rng.Next(PlayerMinY, PlayerMaxY + 1);
                int dirX = fromLeft ? 1 : -1;
                int dirY = _rng.Next(2) == 0 ? -1 : 1;
                SpawnSpider(x, y, dirX, dirY);
                _spiderSpawnTimer = 6.0 + _rng.NextDouble() * 4.0;
            }
        }

        if (Flea == null && BottomZoneMushroomCount < FleaMushroomThreshold)
        {
            _fleaSpawnTimer -= dt;
            if (_fleaSpawnTimer <= 0.0)
            {
                SpawnFlea(_rng.Next(0, GridWidth), 0);
                _fleaSpawnTimer = 2.2 + _rng.NextDouble() * 2.0;
            }
        }

        if (Scorpion == null && Wave >= 1)
        {
            _scorpionSpawnTimer -= dt;
            if (_scorpionSpawnTimer <= 0.0)
            {
                bool fromLeft = _rng.Next(2) == 0;
                int y = _rng.Next(ScorpionMinY, ScorpionMaxY + 1);
                SpawnScorpion(y, fromLeft ? 1 : -1);
                _scorpionSpawnTimer = 11.0 + _rng.NextDouble() * 6.0;
            }
        }
    }

    private void PoisonMushroomAt(GridPos pos)
    {
        if (_mushrooms.TryGetValue(pos, out var mush) && !mush.IsPoisoned)
        {
            mush.IsPoisoned = true;
            if (Scorpion != null)
            {
                Scorpion.PoisonedCount++;
            }
        }
    }

    private void AdvanceWave()
    {
        Wave++;
        Emit(GameEventKind.WaveCleared);
        SpawnWaveCentipede(Wave);
        ResetSpawnTimers();
    }

    private void SpawnWaveCentipede(int wave)
    {
        int extraHeads = Math.Min(6, wave - 1);
        int mainLength = Math.Max(6, 12 - extraHeads);
        int startX = Math.Clamp(mainLength - 1, 0, GridWidth - 1);
        SpawnCentipedeChain(startX, 0, mainLength, dirX: 1);

        // Cabezas sueltas rápidas en oleadas superiores
        for (int i = 0; i < extraHeads; i++)
        {
            int hx = Math.Clamp(2 + ((i * 5 + wave * 3) % (GridWidth - 4)), 0, GridWidth - 1);
            int hy = i % 2;
            int dir = i % 2 == 0 ? 1 : -1;
            SpawnCentipedeChain(hx, hy, 1, dirX: dir);
        }
    }

    private void RelocateCentipedeAbovePlayerZone()
    {
        var chainGroups = _segments.GroupBy(s => s.ChainId).ToList();
        _segments.Clear();
        int row = 0;
        foreach (var group in chainGroups)
        {
            int count = group.Count();
            int startDir = row % 2 == 0 ? 1 : -1;
            int headX = startDir > 0 ? Math.Min(GridWidth - 1, Math.Max(count - 1, 4)) : Math.Max(0, Math.Min(GridWidth - count, GridWidth - 5));
            SpawnCentipedeChain(headX, row % 4, count, startDir);
            row++;
        }
    }

    private void GenerateInitialMushrooms()
    {
        _mushrooms.Clear();
        // ~38 hongos repartidos en la zona superior y unos pocos en la zona del jugador
        int attempts = 0;
        int target = 36;
        while (_mushrooms.Count < target && attempts < 500)
        {
            attempts++;
            int x = _rng.Next(1, GridWidth - 1);
            int y = _rng.Next(2, PlayerMinY);
            var pos = new GridPos(x, y);
            if (!_mushrooms.ContainsKey(pos))
            {
                _mushrooms[pos] = new MushroomState(x, y, MushroomState.MaxHp, false);
            }
        }

        // Sembrar al menos 6 hongos en la zona del jugador (evitando la columna inicial del jugador)
        int bottomAdded = 0;
        attempts = 0;
        while (bottomAdded < 6 && attempts < 120)
        {
            attempts++;
            int x = _rng.Next(1, GridWidth - 1);
            int y = _rng.Next(PlayerMinY, PlayerMaxY);
            if (x == PlayerX && y == PlayerY)
            {
                continue;
            }
            var pos = new GridPos(x, y);
            if (!_mushrooms.ContainsKey(pos))
            {
                _mushrooms[pos] = new MushroomState(x, y, MushroomState.MaxHp, false);
                bottomAdded++;
            }
        }
    }

    private void AddScore(int points, float fx, float fy, bool isSpecial)
    {
        if (points <= 0)
        {
            return;
        }
        Score += points;
        if (Score > HighScore)
        {
            HighScore = Score;
        }

        _floatingScores.Add(new FloatingScore(fx, fy, points, $"+{points}", isSpecial ? 1.15f : 0.85f, isSpecial));

        while (Score >= _nextExtraLifeScore)
        {
            Lives++;
            ExtraLivesEarned++;
            _nextExtraLifeScore += ExtraLifeInterval;
            Emit(GameEventKind.ExtraLife);
        }
    }

    private void UpdateFloatingScores(double dt)
    {
        for (int i = _floatingScores.Count - 1; i >= 0; i--)
        {
            var fs = _floatingScores[i];
            fs.RemainingSeconds -= (float)dt;
            fs.Y -= (float)dt * 1.4f;
            if (fs.RemainingSeconds <= 0f)
            {
                _floatingScores.RemoveAt(i);
            }
        }
    }

    private void ResetSpawnTimers()
    {
        _spiderSpawnTimer = 5.0 + _rng.NextDouble() * 3.0;
        _fleaSpawnTimer = 1.8;
        _scorpionSpawnTimer = 10.0 + _rng.NextDouble() * 5.0;
    }

    private void Emit(GameEventKind kind) => _pendingEvents.Add(kind);

    private static bool IsInsideGrid(int x, int y) =>
        x >= 0 && x < GridWidth && y >= 0 && y < GridHeight;
}
