namespace Tetris.Simulation;

public sealed class TetrisSession
{
    public const int Columns = 10;
    public const int VisibleRows = 20;
    public const int HiddenRows = 4;
    public const int TotalRows = VisibleRows + HiddenRows;
    public const double LockDelaySeconds = 0.50;
    public const int MaxLockResets = 15;
    public const double LineClearAnimSeconds = 0.14;
    public const int SprintTargetLines = 40;
    public const double UltraDurationSeconds = 120.0;
    public const int PreviewCount = 5;

    private static readonly GridPos[] Kicks180 =
    {
        new(0, 0),
        new(0, -1),
        new(1, 0),
        new(-1, 0)
    };

    private readonly TetrisConfig _config;
    private readonly Random _rng;
    private readonly TetrominoType?[,] _board = new TetrominoType?[Columns, TotalRows];
    private readonly bool[,] _garbageMask = new bool[Columns, TotalRows];
    private readonly Queue<TetrominoType> _bagQueue = new();
    private readonly List<int> _clearingRows = new();
    private readonly List<TetrisAudioEvent> _audioEvents = new();

    private ActivePiece? _active;
    private TetrominoType? _holdPiece;
    private bool _canHold = true;
    private bool _lastActionWasRotation;
    private bool _backToBack;
    private int _combo = -1;
    private int _maxCombo;
    private int _score;
    private int _highScore;
    private int _startLevel;
    private int _level;
    private int _lines;
    private int _tetrises;
    private int _tSpins;
    private int _perfectClears;
    private int _piecesPlaced;
    private int _attackSent;
    private int _pendingGarbage;
    private int _outgoingAttackQueue;
    private double _elapsedSeconds;
    private double _remainingSeconds;
    private double _gravityTimer;
    private double _lockTimer;
    private int _lockResets;
    private double _lineClearTimer;
    private string _calloutText = "";
    private double _calloutTimer;
    private string _endReason = "";
    private GamePhase _phase = GamePhase.Playing;

    public TetrisSession(TetrisConfig? config = null, int highScore = 0)
    {
        _config = config ?? new TetrisConfig();
        _rng = new Random(_config.Seed);
        _highScore = Math.Max(0, highScore);
        _startLevel = Math.Clamp(_config.StartLevel, 1, 20);
        _level = _startLevel;
        _remainingSeconds = _config.Mode == TetrisMode.Ultra2Min ? UltraDurationSeconds : 0.0;

        RefillBagIfNeeded();
        SpawnNextPiece();
    }

    public TetrisMode Mode => _config.Mode;
    public GamePhase Phase => _phase;
    public ActivePiece? Active => _active;
    public TetrominoType? HoldPiece => _holdPiece;
    public bool CanHold => _canHold;
    public int Score => _score;
    public int HighScore => _highScore;
    public int Level => _level;
    public int Lines => _lines;
    public int Combo => Math.Max(0, _combo);
    public bool BackToBack => _backToBack;
    public double ElapsedSeconds => _elapsedSeconds;
    public double RemainingSeconds => _remainingSeconds;
    public int Tetrises => _tetrises;
    public int TSpins => _tSpins;
    public int PerfectClears => _perfectClears;
    public int PiecesPlaced => _piecesPlaced;
    public int AttackSent => _attackSent;
    public int PendingGarbage => _pendingGarbage;
    public double PiecesPerSecond => _piecesPlaced / Math.Max(0.5, _elapsedSeconds);
    public double AttackPerMinute => (_attackSent * 60.0) / Math.Max(1.0, _elapsedSeconds);

    public int ConsumeOutgoingAttack()
    {
        int value = _outgoingAttackQueue;
        _outgoingAttackQueue = 0;
        return value;
    }

    public void QueueGarbage(int lines)
    {
        if (lines <= 0 || _phase != GamePhase.Playing)
        {
            return;
        }
        _pendingGarbage += lines;
    }

    public void AddGarbageLines(int count)
    {
        if (count <= 0 || _phase != GamePhase.Playing)
        {
            return;
        }

        int clamped = Math.Min(count, TotalRows);
        bool overflow = false;
        for (int r = 0; r < clamped && !overflow; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                if (_board[c, r].HasValue)
                {
                    overflow = true;
                    break;
                }
            }
        }

        // Desplazar filas existentes hacia arriba
        for (int r = 0; r < TotalRows - clamped; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                _board[c, r] = _board[c, r + clamped];
                _garbageMask[c, r] = _garbageMask[c, r + clamped];
            }
        }

        // Rellenar filas inferiores de basura con un hueco aleatorio determinista por fila
        for (int r = TotalRows - clamped; r < TotalRows; r++)
        {
            int holeCol = _rng.Next(Columns);
            for (int c = 0; c < Columns; c++)
            {
                if (c == holeCol)
                {
                    _board[c, r] = null;
                    _garbageMask[c, r] = false;
                }
                else
                {
                    _board[c, r] = TetrominoType.J;
                    _garbageMask[c, r] = true;
                }
            }
        }

        if (_active != null)
        {
            while (!CanPlace(_active.Type, _active.Rotation, _active.Col, _active.Row))
            {
                _active = _active with { Row = _active.Row - 1 };
                if (_active.Row < -HiddenRows - 2)
                {
                    overflow = true;
                    break;
                }
            }
        }

        if (overflow)
        {
            TriggerGameOver("Basura alcanzó el techo");
        }
    }

    public void DeclareVersusVictory(string reason = "¡Victoria! Tu rival ha colapsado")
    {
        if (_phase == GamePhase.Playing)
        {
            CompleteVictory(reason);
        }
    }

    public static int CalculateAttack(int cleared, bool isTSpin, bool wasBackToBack, int combo)
    {
        if (cleared <= 0)
        {
            return 0;
        }

        int baseAttack = isTSpin
            ? cleared switch
            {
                1 => 2,
                2 => 4,
                3 => 6,
                _ => 0
            }
            : cleared switch
            {
                2 => 1,
                3 => 2,
                4 => 4,
                _ => 0
            };

        bool difficult = isTSpin || cleared == 4;
        int attack = baseAttack;
        if (difficult && wasBackToBack)
        {
            attack += 1;
        }

        if (combo >= 1)
        {
            attack += combo switch
            {
                1 or 2 => 1,
                3 or 4 => 2,
                _ => 3
            };
        }

        return attack;
    }

    public static double GetGravityIntervalSeconds(int level)
    {
        int clamped = Math.Clamp(level, 1, 20);
        double interval = Math.Pow(0.8 - ((clamped - 1) * 0.007), clamped - 1);
        return Math.Max(0.02, interval);
    }

    public void Step(double dt, TetrisActionInput input = default)
    {
        if (dt <= 0.0 || _phase != GamePhase.Playing)
        {
            return;
        }

        _elapsedSeconds += dt;
        if (_calloutTimer > 0.0)
        {
            _calloutTimer = Math.Max(0.0, _calloutTimer - dt);
            if (_calloutTimer <= 0.0)
            {
                _calloutText = "";
            }
        }

        if (_config.Mode == TetrisMode.Ultra2Min)
        {
            _remainingSeconds = Math.Max(0.0, _remainingSeconds - dt);
            if (_remainingSeconds <= 0.0)
            {
                CompleteVictory("Tiempo completado (Ultra 2 min)");
                return;
            }
        }

        // Animación breve de limpieza de filas antes de colapsar
        if (_lineClearTimer > 0.0)
        {
            _lineClearTimer -= dt;
            if (_lineClearTimer <= 0.0)
            {
                FinishLineClear();
            }
            return;
        }

        if (_active == null)
        {
            SpawnNextPiece();
            if (_phase != GamePhase.Playing)
            {
                return;
            }
        }

        // Procesar acciones del jugador
        if (input.Hold)
        {
            TryHold();
        }
        if (input.RotateCcw)
        {
            TryRotate(-1);
        }
        if (input.RotateCw)
        {
            TryRotate(1);
        }
        if (input.Rotate180)
        {
            TryRotate180();
        }
        if (input.MoveLeft)
        {
            TryMove(-1, 0, fromPlayer: true);
        }
        if (input.MoveRight)
        {
            TryMove(1, 0, fromPlayer: true);
        }
        if (input.HardDrop)
        {
            PerformHardDrop();
            return;
        }

        // Gravedad y Soft Drop
        double baseInterval = GetGravityIntervalSeconds(_level);
        double interval = input.SoftDrop ? Math.Min(baseInterval, Math.Max(0.025, baseInterval / 20.0)) : baseInterval;
        bool onGround = !CanPlace(_active!.Type, _active.Rotation, _active.Col, _active.Row + 1);

        if (onGround)
        {
            _lockTimer += dt;
            if (_lockTimer >= LockDelaySeconds)
            {
                LockActivePiece();
            }
            return;
        }

        _lockTimer = 0.0;
        _gravityTimer += dt;
        while (_gravityTimer >= interval && _active != null)
        {
            _gravityTimer -= interval;
            if (CanPlace(_active.Type, _active.Rotation, _active.Col, _active.Row + 1))
            {
                _active = _active with { Row = _active.Row + 1 };
                _lastActionWasRotation = false;
                if (input.SoftDrop)
                {
                    AddScore(1);
                    EmitAudio(TetrisAudioEvent.SoftDrop);
                }
            }
            else
            {
                break;
            }
        }
    }

    public bool TryMove(int dCol, int dRow, bool fromPlayer = false)
    {
        if (_active == null || _phase != GamePhase.Playing || _lineClearTimer > 0.0)
        {
            return false;
        }

        int nextCol = _active.Col + dCol;
        int nextRow = _active.Row + dRow;
        if (!CanPlace(_active.Type, _active.Rotation, nextCol, nextRow))
        {
            return false;
        }

        bool wasOnGround = !CanPlace(_active.Type, _active.Rotation, _active.Col, _active.Row + 1);
        _active = _active with { Col = nextCol, Row = nextRow };
        _lastActionWasRotation = false;

        if (wasOnGround && _lockResets < MaxLockResets)
        {
            _lockTimer = 0.0;
            _lockResets++;
        }

        if (fromPlayer && dCol != 0)
        {
            EmitAudio(TetrisAudioEvent.Move);
        }
        return true;
    }

    public bool TryRotate(int delta)
    {
        if (_active == null || _phase != GamePhase.Playing || _lineClearTimer > 0.0)
        {
            return false;
        }

        int fromRot = _active.Rotation;
        int toRot = ((fromRot + delta) % 4 + 4) % 4;
        var kicks = SrsTables.GetWallKicks(_active.Type, fromRot, toRot);

        foreach (var kick in kicks)
        {
            int nextCol = _active.Col + kick.Col;
            int nextRow = _active.Row + kick.Row;
            if (CanPlace(_active.Type, toRot, nextCol, nextRow))
            {
                bool wasOnGround = !CanPlace(_active.Type, _active.Rotation, _active.Col, _active.Row + 1);
                _active = _active with { Rotation = toRot, Col = nextCol, Row = nextRow };
                _lastActionWasRotation = true;

                if (wasOnGround && _lockResets < MaxLockResets)
                {
                    _lockTimer = 0.0;
                    _lockResets++;
                }

                EmitAudio(TetrisAudioEvent.Rotate);
                return true;
            }
        }

        return false;
    }

    public bool TryRotate180()
    {
        if (_active == null || _phase != GamePhase.Playing || _lineClearTimer > 0.0)
        {
            return false;
        }

        int toRot = (_active.Rotation + 2) % 4;
        foreach (var kick in Kicks180)
        {
            int nextCol = _active.Col + kick.Col;
            int nextRow = _active.Row + kick.Row;
            if (CanPlace(_active.Type, toRot, nextCol, nextRow))
            {
                bool wasOnGround = !CanPlace(_active.Type, _active.Rotation, _active.Col, _active.Row + 1);
                _active = _active with { Rotation = toRot, Col = nextCol, Row = nextRow };
                _lastActionWasRotation = true;

                if (wasOnGround && _lockResets < MaxLockResets)
                {
                    _lockTimer = 0.0;
                    _lockResets++;
                }

                EmitAudio(TetrisAudioEvent.Rotate);
                return true;
            }
        }

        return false;
    }

    public bool TryHold()
    {
        if (_active == null || !_canHold || _phase != GamePhase.Playing || _lineClearTimer > 0.0)
        {
            return false;
        }

        var currentType = _active.Type;
        if (_holdPiece.HasValue)
        {
            var swapType = _holdPiece.Value;
            _holdPiece = currentType;
            SpawnSpecificPiece(swapType);
        }
        else
        {
            _holdPiece = currentType;
            SpawnNextPiece();
        }

        _canHold = false;
        _lastActionWasRotation = false;
        _gravityTimer = 0.0;
        _lockTimer = 0.0;
        _lockResets = 0;
        EmitAudio(TetrisAudioEvent.Hold);
        return true;
    }

    public int PerformHardDrop()
    {
        if (_active == null || _phase != GamePhase.Playing || _lineClearTimer > 0.0)
        {
            return 0;
        }

        int ghostRow = GetGhostRow();
        int distance = Math.Max(0, ghostRow - _active.Row);
        if (distance > 0)
        {
            _active = _active with { Row = ghostRow };
            _lastActionWasRotation = false;
            AddScore(distance * 2);
        }

        EmitAudio(TetrisAudioEvent.HardDrop);
        LockActivePiece();
        return distance;
    }

    public int GetGhostRow()
    {
        if (_active == null)
        {
            return 0;
        }

        int r = _active.Row;
        while (CanPlace(_active.Type, _active.Rotation, _active.Col, r + 1))
        {
            r++;
        }
        return r;
    }

    public bool CanPlace(TetrominoType type, int rotation, int col, int row)
    {
        foreach (var cell in SrsTables.GetCells(type, rotation))
        {
            int c = col + cell.Col;
            int r = row + cell.Row;
            if (c < 0 || c >= Columns || r >= TotalRows)
            {
                return false;
            }
            if (r >= 0 && _board[c, r].HasValue)
            {
                return false;
            }
        }
        return true;
    }

    public TetrisSnapshot GetSnapshot()
    {
        var visible = new TetrominoType?[Columns * VisibleRows];
        var visibleGarbage = new bool[Columns * VisibleRows];
        for (int r = 0; r < VisibleRows; r++)
        {
            int boardRow = r + HiddenRows;
            for (int c = 0; c < Columns; c++)
            {
                int idx = (r * Columns) + c;
                visible[idx] = _board[c, boardRow];
                visibleGarbage[idx] = _garbageMask[c, boardRow];
            }
        }

        var activeCells = new List<GridPos>(4);
        var ghostCells = new List<GridPos>(4);
        if (_active != null)
        {
            int ghostRow = GetGhostRow();
            foreach (var cell in SrsTables.GetCells(_active.Type, _active.Rotation))
            {
                activeCells.Add(new GridPos(_active.Col + cell.Col, _active.Row + cell.Row - HiddenRows));
                ghostCells.Add(new GridPos(_active.Col + cell.Col, ghostRow + cell.Row - HiddenRows));
            }
        }

        var clearingVisible = _clearingRows
            .Select(r => r - HiddenRows)
            .Where(r => r >= 0 && r < VisibleRows)
            .ToArray();

        var audioCopy = _audioEvents.ToArray();
        _audioEvents.Clear();

        return new TetrisSnapshot(
            Mode: _config.Mode,
            Phase: _phase,
            Columns: Columns,
            VisibleRows: VisibleRows,
            VisibleBoard: visible,
            Active: _active,
            ActiveCells: activeCells,
            GhostCells: ghostCells,
            HoldPiece: _holdPiece,
            CanHold: _canHold,
            NextQueue: _bagQueue.Take(PreviewCount).ToArray(),
            Score: _score,
            HighScore: _highScore,
            Level: _level,
            Lines: _lines,
            TargetLines: _config.Mode == TetrisMode.Sprint40 ? SprintTargetLines : 0,
            RemainingSeconds: _remainingSeconds,
            ElapsedSeconds: _elapsedSeconds,
            Combo: Math.Max(0, _combo),
            BackToBack: _backToBack,
            ClearingRows: clearingVisible,
            CalloutText: _calloutText,
            CalloutTimer: _calloutTimer,
            AudioEvents: audioCopy,
            PiecesPlaced: _piecesPlaced,
            AttackSent: _attackSent,
            PiecesPerSecond: PiecesPerSecond,
            AttackPerMinute: AttackPerMinute,
            PendingGarbage: _pendingGarbage,
            VisibleGarbage: visibleGarbage);
    }

    public TetrisSummary GetSummary() => new(
        Mode: _config.Mode,
        IsVictory: _phase == GamePhase.Victory,
        FinalScore: _score,
        LinesCleared: _lines,
        LevelReached: _level,
        ElapsedSeconds: _elapsedSeconds,
        Tetrises: _tetrises,
        TSpins: _tSpins,
        MaxCombo: _maxCombo,
        PerfectClears: _perfectClears,
        EndReason: string.IsNullOrEmpty(_endReason) ? "Partida en curso" : _endReason,
        PiecesPlaced: _piecesPlaced,
        AttackSent: _attackSent,
        PiecesPerSecond: PiecesPerSecond,
        AttackPerMinute: AttackPerMinute);

    private void LockActivePiece()
    {
        if (_active == null)
        {
            return;
        }

        bool isTSpin = DetectTSpin(_active);
        bool anyVisibleCell = false;
        foreach (var cell in SrsTables.GetCells(_active.Type, _active.Rotation))
        {
            int c = _active.Col + cell.Col;
            int r = _active.Row + cell.Row;
            if (r >= HiddenRows)
            {
                anyVisibleCell = true;
            }
            if (c >= 0 && c < Columns && r >= 0 && r < TotalRows)
            {
                _board[c, r] = _active.Type;
                _garbageMask[c, r] = false;
            }
        }

        _piecesPlaced++;
        _active = null;
        _canHold = true;
        _lockTimer = 0.0;
        _lockResets = 0;
        _gravityTimer = 0.0;

        // Lock Out si toda la pieza quedó fuera de la zona visible
        if (!anyVisibleCell)
        {
            TriggerGameOver("Bloques alcanzaron el techo (Lock Out)");
            return;
        }

        // Detectar filas completas
        _clearingRows.Clear();
        for (int r = 0; r < TotalRows; r++)
        {
            bool full = true;
            for (int c = 0; c < Columns; c++)
            {
                if (!_board[c, r].HasValue)
                {
                    full = false;
                    break;
                }
            }
            if (full)
            {
                _clearingRows.Add(r);
            }
        }

        int cleared = _clearingRows.Count;
        if (cleared == 0)
        {
            _combo = -1;
            if (isTSpin)
            {
                _tSpins++;
                AddScore(400 * _level);
                SetCallout("T-SPIN!", 1.1);
                EmitAudio(TetrisAudioEvent.TSpinClear);
            }
            else
            {
                EmitAudio(TetrisAudioEvent.Lock);
            }

            if (_pendingGarbage > 0)
            {
                int incoming = _pendingGarbage;
                _pendingGarbage = 0;
                AddGarbageLines(incoming);
                if (_phase != GamePhase.Playing)
                {
                    return;
                }
            }

            SpawnNextPiece();
            return;
        }

        ApplyLineClearScoring(cleared, isTSpin);
        _lineClearTimer = LineClearAnimSeconds;
    }

    private void FinishLineClear()
    {
        if (_clearingRows.Count == 0)
        {
            SpawnNextPiece();
            return;
        }

        int cleared = _clearingRows.Count;
        var rowSet = _clearingRows.ToHashSet();
        int writeRow = TotalRows - 1;
        for (int readRow = TotalRows - 1; readRow >= 0; readRow--)
        {
            if (rowSet.Contains(readRow))
            {
                continue;
            }

            if (writeRow != readRow)
            {
                for (int c = 0; c < Columns; c++)
                {
                    _board[c, writeRow] = _board[c, readRow];
                    _garbageMask[c, writeRow] = _garbageMask[c, readRow];
                }
            }
            writeRow--;
        }

        for (int r = writeRow; r >= 0; r--)
        {
            for (int c = 0; c < Columns; c++)
            {
                _board[c, r] = null;
                _garbageMask[c, r] = false;
            }
        }

        _clearingRows.Clear();

        // Comprobar Perfect Clear (tablero completamente vacío)
        bool allEmpty = true;
        for (int r = 0; r < TotalRows && allEmpty; r++)
        {
            for (int c = 0; c < Columns; c++)
            {
                if (_board[c, r].HasValue)
                {
                    allEmpty = false;
                    break;
                }
            }
        }
        if (allEmpty)
        {
            _perfectClears++;
            AddScore(1800 * _level);
            SetCallout("¡PERFECT CLEAR!", 1.8);
        }

        _lines += cleared;
        if (_config.Mode == TetrisMode.Maraton)
        {
            int nextLevel = Math.Min(20, _startLevel + (_lines / 10));
            if (nextLevel > _level)
            {
                _level = nextLevel;
                EmitAudio(TetrisAudioEvent.LevelUp);
            }
        }
        else if (_config.Mode == TetrisMode.Sprint40 && _lines >= SprintTargetLines)
        {
            CompleteVictory("¡Sprint de 40 líneas completado!");
            return;
        }

        SpawnNextPiece();
    }

    private void ApplyLineClearScoring(int cleared, bool isTSpin)
    {
        bool difficult = isTSpin || cleared == 4;
        int basePoints;
        string label;

        if (isTSpin)
        {
            _tSpins++;
            (basePoints, label) = cleared switch
            {
                1 => (800, "T-SPIN SINGLE!"),
                2 => (1200, "T-SPIN DOUBLE!"),
                3 => (1600, "T-SPIN TRIPLE!"),
                _ => (400, "T-SPIN!")
            };
            EmitAudio(TetrisAudioEvent.TSpinClear);
        }
        else
        {
            (basePoints, label) = cleared switch
            {
                1 => (100, "SINGLE"),
                2 => (300, "DOUBLE"),
                3 => (500, "TRIPLE"),
                4 => (800, "TETRIS!"),
                _ => (0, "")
            };
            if (cleared == 4)
            {
                _tetrises++;
                EmitAudio(TetrisAudioEvent.TetrisClear);
            }
            else
            {
                EmitAudio(TetrisAudioEvent.LineClear);
            }
        }

        bool wasBackToBack = _backToBack;
        int points = basePoints * _level;
        if (difficult && wasBackToBack)
        {
            points = (int)Math.Round(points * 1.5);
            label = "B2B " + label;
        }
        _backToBack = difficult;

        _combo++;
        if (_combo > 0)
        {
            points += 50 * _combo * _level;
            if (_combo > _maxCombo)
            {
                _maxCombo = _combo;
            }
            label += $" · COMBO x{_combo + 1}";
        }

        int attack = CalculateAttack(cleared, isTSpin, wasBackToBack, _combo);
        if (attack > 0)
        {
            _attackSent += attack;
            int cancel = Math.Min(_pendingGarbage, attack);
            _pendingGarbage -= cancel;
            int outgoing = attack - cancel;
            if (outgoing > 0)
            {
                _outgoingAttackQueue += outgoing;
            }
        }

        AddScore(points);
        SetCallout(label, 1.35);
    }

    private bool DetectTSpin(ActivePiece piece)
    {
        if (piece.Type != TetrominoType.T || !_lastActionWasRotation)
        {
            return false;
        }

        int cx = piece.Col + 1;
        int cy = piece.Row + 1;
        (int Col, int Row)[] corners =
        {
            (cx - 1, cy - 1),
            (cx + 1, cy - 1),
            (cx - 1, cy + 1),
            (cx + 1, cy + 1)
        };

        int occupied = 0;
        foreach (var corner in corners)
        {
            if (corner.Col < 0 || corner.Col >= Columns || corner.Row >= TotalRows ||
                (corner.Row >= 0 && _board[corner.Col, corner.Row].HasValue))
            {
                occupied++;
            }
        }

        return occupied >= 3;
    }

    private void SpawnNextPiece()
    {
        RefillBagIfNeeded();
        SpawnSpecificPiece(_bagQueue.Dequeue());
        RefillBagIfNeeded();
    }

    private void SpawnSpecificPiece(TetrominoType type)
    {
        int spawnCol = 3;
        int spawnRow = type == TetrominoType.I ? HiddenRows - 2 : HiddenRows - 2;
        if (!CanPlace(type, 0, spawnCol, spawnRow))
        {
            TriggerGameOver("Sin espacio para nueva pieza (Block Out)");
            return;
        }

        _active = new ActivePiece(type, 0, spawnCol, spawnRow);
        _lastActionWasRotation = false;
        _lockTimer = 0.0;
        _lockResets = 0;
        _gravityTimer = 0.0;
    }

    private void RefillBagIfNeeded()
    {
        while (_bagQueue.Count < 14)
        {
            TetrominoType[] bag =
            {
                TetrominoType.I, TetrominoType.O, TetrominoType.T,
                TetrominoType.S, TetrominoType.Z, TetrominoType.J, TetrominoType.L
            };
            for (int i = bag.Length - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (bag[i], bag[j]) = (bag[j], bag[i]);
            }
            foreach (var t in bag)
            {
                _bagQueue.Enqueue(t);
            }
        }
    }

    private void AddScore(int delta)
    {
        if (delta <= 0)
        {
            return;
        }
        _score += delta;
        if (_score > _highScore)
        {
            _highScore = _score;
        }
    }

    private void SetCallout(string text, double duration)
    {
        _calloutText = text;
        _calloutTimer = duration;
    }

    private void CompleteVictory(string reason)
    {
        _phase = GamePhase.Victory;
        _endReason = reason;
        SetCallout("¡VICTORIA!", 2.5);
        EmitAudio(TetrisAudioEvent.Victory);
    }

    private void TriggerGameOver(string reason)
    {
        _phase = GamePhase.GameOver;
        _endReason = reason;
        SetCallout("FIN DE PARTIDA", 2.5);
        EmitAudio(TetrisAudioEvent.GameOver);
    }

    private void EmitAudio(TetrisAudioEvent evt) => _audioEvents.Add(evt);

    // Helpers internos deterministas para pruebas unitarias
    internal void DebugClearBoard()
    {
        Array.Clear(_board, 0, _board.Length);
        Array.Clear(_garbageMask, 0, _garbageMask.Length);
        _clearingRows.Clear();
        _lineClearTimer = 0.0;
        _combo = -1;
        _backToBack = false;
        _lockTimer = 0.0;
        _lockResets = 0;
        _gravityTimer = 0.0;
    }

    internal void DebugSetCell(int col, int visibleRow, TetrominoType? type)
    {
        int r = visibleRow + HiddenRows;
        if (col >= 0 && col < Columns && r >= 0 && r < TotalRows)
        {
            _board[col, r] = type;
            _garbageMask[col, r] = false;
        }
    }

    internal bool DebugIsGarbageCell(int col, int visibleRow)
    {
        int r = visibleRow + HiddenRows;
        if (col >= 0 && col < Columns && r >= 0 && r < TotalRows)
        {
            return _garbageMask[col, r];
        }
        return false;
    }

    internal void DebugSpawnPiece(TetrominoType type, int col, int visibleRow, int rotation = 0)
    {
        _active = new ActivePiece(type, ((rotation % 4) + 4) % 4, col, visibleRow + HiddenRows);
        _lastActionWasRotation = false;
        _lockTimer = 0.0;
        _lockResets = 0;
        _gravityTimer = 0.0;
    }

    internal TetrominoType? DebugGetCell(int col, int visibleRow)
    {
        int r = visibleRow + HiddenRows;
        if (col >= 0 && col < Columns && r >= 0 && r < TotalRows)
        {
            return _board[col, r];
        }
        return null;
    }

    internal void DebugSetLines(int lines) => _lines = Math.Max(0, lines);

    internal IReadOnlyList<TetrominoType> DebugDrawBagPieces(int count)
    {
        var list = new List<TetrominoType>(count);
        for (int i = 0; i < count; i++)
        {
            RefillBagIfNeeded();
            list.Add(_bagQueue.Dequeue());
        }
        return list;
    }
}
