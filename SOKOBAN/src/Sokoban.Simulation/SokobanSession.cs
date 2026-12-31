using System.Text;

namespace Sokoban.Simulation;

public sealed class SokobanSession
{
    private readonly IReadOnlyList<LevelDefinition> _levels;
    private readonly Stack<MoveSnapshot> _undoStack = new();
    private readonly Stack<MoveSnapshot> _redoStack = new();
    private readonly Dictionary<string, LevelProgress> _progress = new(StringComparer.Ordinal);
    private readonly StringBuilder _moveHistory = new();
    private HashSet<GridPos> _staticDeadlocks = new();
    private LevelDefinition? _customLevel;

    public IReadOnlyList<LevelDefinition> Levels => _levels;
    public int CurrentLevelIndex { get; private set; }
    public bool IsCustomLevel => _customLevel != null;
    public LevelDefinition CurrentLevel => _customLevel ?? _levels[CurrentLevelIndex];
    public SokobanBoard Board { get; private set; } = null!;
    public IReadOnlySet<GridPos> StaticDeadlockSquares => _staticDeadlocks;
    public IReadOnlyList<DeadlockInfo> ActiveDeadlocks { get; private set; } = Array.Empty<DeadlockInfo>();
    public int Moves { get; private set; }
    public int Pushes { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public bool IsSolved => Board.IsSolved;
    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public string MoveHistory => _moveHistory.ToString();
    public string LastSolutionMoves { get; private set; } = "";
    public LevelSummary? LastSummary { get; private set; }

    public SokobanSession(IReadOnlyList<LevelDefinition>? levels = null, IDictionary<string, LevelProgress>? initialProgress = null)
    {
        _levels = levels ?? LevelCatalog.All;
        if (_levels.Count == 0)
        {
            throw new ArgumentException("Level catalog cannot be empty.", nameof(levels));
        }

        if (initialProgress != null)
        {
            foreach (var kvp in initialProgress)
            {
                _progress[kvp.Key] = kvp.Value;
            }
        }

        LoadLevel(0);
    }

    public IReadOnlyDictionary<string, LevelProgress> GetAllProgress() => _progress;

    public LevelProgress GetProgress(string levelId) =>
        _progress.TryGetValue(levelId, out var p) ? p : new LevelProgress(false, 0, 0, 0);

    public int TotalStarsEarned()
    {
        int total = 0;
        foreach (var level in _levels)
        {
            total += GetProgress(level.Id).BestStars;
        }
        return total;
    }

    public void LoadLevel(int index)
    {
        if (index < 0 || index >= _levels.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        _customLevel = null;
        CurrentLevelIndex = index;
        Board = SokobanBoard.Parse(CurrentLevel.AsciiLines);
        _staticDeadlocks = DeadlockAnalyzer.ComputeStaticDeadlockSquares(Board);
        _undoStack.Clear();
        _redoStack.Clear();
        _moveHistory.Clear();
        Moves = 0;
        Pushes = 0;
        ElapsedSeconds = 0;
        LastSolutionMoves = "";
        LastSummary = null;
        ActiveDeadlocks = DeadlockAnalyzer.AnalyzeBoard(Board, _staticDeadlocks);
    }

    public void LoadCustomLevel(LevelDefinition customLevel)
    {
        ArgumentNullException.ThrowIfNull(customLevel);
        _customLevel = customLevel;
        Board = SokobanBoard.Parse(customLevel.AsciiLines);
        _staticDeadlocks = DeadlockAnalyzer.ComputeStaticDeadlockSquares(Board);
        _undoStack.Clear();
        _redoStack.Clear();
        _moveHistory.Clear();
        Moves = 0;
        Pushes = 0;
        ElapsedSeconds = 0;
        LastSolutionMoves = "";
        LastSummary = null;
        ActiveDeadlocks = DeadlockAnalyzer.AnalyzeBoard(Board, _staticDeadlocks);
    }

    public void UpdateClock(double deltaSeconds)
    {
        if (!IsSolved && deltaSeconds > 0)
        {
            ElapsedSeconds += deltaSeconds;
        }
    }

    public MoveOutcome TryMove(Direction direction)
    {
        if (IsSolved)
        {
            return new MoveOutcome(false, false, true, true, direction, null, null, Array.Empty<DeadlockInfo>());
        }

        var next = Board.Player.Move(direction);
        if (!Board.IsWalkableBase(next))
        {
            Board.Facing = direction;
            return new MoveOutcome(false, false, true, false, direction, null, null, Array.Empty<DeadlockInfo>());
        }

        var prevDeadlockSet = new HashSet<GridPos>(ActiveDeadlocks.Select(d => d.Box));
        bool pushed = false;
        GridPos? pushedFrom = null;
        GridPos? pushedTo = null;

        if (Board.HasBox(next))
        {
            var behind = next.Move(direction);
            if (!Board.IsWalkableBase(behind) || Board.HasBox(behind))
            {
                Board.Facing = direction;
                return new MoveOutcome(false, false, true, false, direction, null, null, Array.Empty<DeadlockInfo>());
            }

            _undoStack.Push(CaptureSnapshot());
            _redoStack.Clear();

            Board.MoveBox(next, behind);
            pushed = true;
            pushedFrom = next;
            pushedTo = behind;
            Pushes++;
        }
        else
        {
            _undoStack.Push(CaptureSnapshot());
            _redoStack.Clear();
        }

        Board.Player = next;
        Board.Facing = direction;
        Moves++;
        _moveHistory.Append(direction.ToCode());

        ActiveDeadlocks = DeadlockAnalyzer.AnalyzeBoard(Board, _staticDeadlocks);
        var newDeadlocks = ActiveDeadlocks.Where(d => !prevDeadlockSet.Contains(d.Box)).ToList();

        bool solved = Board.IsSolved;
        if (solved)
        {
            LastSummary = RecordVictory();
        }

        return new MoveOutcome(true, pushed, false, solved, direction, pushedFrom, pushedTo, newDeadlocks);
    }

    public bool TryUndo()
    {
        if (_undoStack.Count == 0)
        {
            return false;
        }

        _redoStack.Push(CaptureSnapshot());
        RestoreSnapshot(_undoStack.Pop());
        LastSummary = null;
        return true;
    }

    public bool TryRedo()
    {
        if (_redoStack.Count == 0)
        {
            return false;
        }

        _undoStack.Push(CaptureSnapshot());
        RestoreSnapshot(_redoStack.Pop());
        if (Board.IsSolved)
        {
            LastSummary = RecordVictory();
        }
        return true;
    }

    public void RestartLevel()
    {
        if (Moves == 0 && Pushes == 0 && _undoStack.Count == 0)
        {
            return;
        }

        _undoStack.Push(CaptureSnapshot(wasRestartMarker: true));
        _redoStack.Clear();
        Board = SokobanBoard.Parse(CurrentLevel.AsciiLines);
        Moves = 0;
        Pushes = 0;
        ElapsedSeconds = 0;
        _moveHistory.Clear();
        LastSummary = null;
        ActiveDeadlocks = DeadlockAnalyzer.AnalyzeBoard(Board, _staticDeadlocks);
    }

    public int UndoToLastSafeState()
    {
        int stepsUndone = 0;
        while (ActiveDeadlocks.Count > 0 && TryUndo())
        {
            stepsUndone++;
        }
        return stepsUndone;
    }

    public IReadOnlyList<Direction>? ComputeClickAction(GridPos clickedCell)
    {
        if (IsSolved || clickedCell == Board.Player)
        {
            return null;
        }

        if (Board.HasBox(clickedCell))
        {
            // Click on adjacent box attempts to push it away from the player.
            foreach (var dir in DirectionExtensions.All)
            {
                if (Board.Player.Move(dir) == clickedCell)
                {
                    var behind = clickedCell.Move(dir);
                    if (Board.IsWalkableBase(behind) && !Board.HasBox(behind))
                    {
                        return new[] { dir };
                    }
                    return null;
                }
            }
            return null;
        }

        return Pathfinder.FindPlayerPath(Board, clickedCell);
    }

    public Direction? GetNextHintDirection()
    {
        if (IsSolved || ActiveDeadlocks.Count > 0)
        {
            return null;
        }

        string sol = CurrentLevel.VerifiedSolution.ToUpperInvariant();
        string cur = _moveHistory.ToString();
        if (sol.StartsWith(cur, StringComparison.Ordinal) && cur.Length < sol.Length)
        {
            return DirectionExtensions.TryParseCode(sol[cur.Length], out var dir) ? dir : null;
        }

        return null;
    }

    public bool IsOnVerifiedSolutionPath()
    {
        string sol = CurrentLevel.VerifiedSolution.ToUpperInvariant();
        return sol.StartsWith(_moveHistory.ToString(), StringComparison.Ordinal);
    }

    public bool ReplaySolution(string moves)
    {
        foreach (char c in moves)
        {
            if (char.IsWhiteSpace(c))
            {
                continue;
            }
            if (!DirectionExtensions.TryParseCode(c, out var dir))
            {
                return false;
            }
            var outcome = TryMove(dir);
            if (!outcome.Moved)
            {
                return false;
            }
        }
        return IsSolved;
    }

    public int ComputeStars(int moves, int pushes) => ComputeStarsFor(CurrentLevel, moves, pushes);

    public static int ComputeStarsFor(LevelDefinition level, int moves, int pushes)
    {
        if (pushes <= level.ParPushes)
        {
            return 3;
        }
        if (moves <= level.ParMoves)
        {
            return 2;
        }
        return 1;
    }

    private LevelSummary RecordVictory()
    {
        LastSolutionMoves = _moveHistory.ToString().ToLowerInvariant();
        int stars = ComputeStars(Moves, Pushes);
        bool isNewRecord = false;

        if (!IsCustomLevel)
        {
            var prev = GetProgress(CurrentLevel.Id);
            isNewRecord = !prev.Completed ||
                          stars > prev.BestStars ||
                          (stars == prev.BestStars && Pushes < prev.BestPushes) ||
                          (stars == prev.BestStars && Pushes == prev.BestPushes && Moves < prev.BestMoves);

            if (isNewRecord)
            {
                _progress[CurrentLevel.Id] = new LevelProgress(
                    Completed: true,
                    BestMoves: prev.Completed ? Math.Min(prev.BestMoves, Moves) : Moves,
                    BestPushes: prev.Completed ? Math.Min(prev.BestPushes, Pushes) : Pushes,
                    BestStars: Math.Max(prev.BestStars, stars));
            }
        }

        return new LevelSummary(
            LevelNumber: CurrentLevel.Number,
            LevelId: CurrentLevel.Id,
            LevelName: CurrentLevel.Name,
            Moves: Moves,
            Pushes: Pushes,
            ParMoves: CurrentLevel.ParMoves,
            ParPushes: CurrentLevel.ParPushes,
            ElapsedSeconds: ElapsedSeconds,
            Stars: stars,
            IsNewRecord: isNewRecord);
    }

    private MoveSnapshot CaptureSnapshot(bool wasRestartMarker = false) =>
        new(
            Player: Board.Player,
            Facing: Board.Facing,
            Boxes: Board.SnapshotBoxes(),
            Moves: Moves,
            Pushes: Pushes,
            MoveHistory: _moveHistory.ToString(),
            WasRestartMarker: wasRestartMarker);

    private void RestoreSnapshot(MoveSnapshot snapshot)
    {
        Board.Player = snapshot.Player;
        Board.Facing = snapshot.Facing;
        Board.RestoreBoxes(snapshot.Boxes);
        Moves = snapshot.Moves;
        Pushes = snapshot.Pushes;
        _moveHistory.Clear();
        _moveHistory.Append(snapshot.MoveHistory);
        ActiveDeadlocks = DeadlockAnalyzer.AnalyzeBoard(Board, _staticDeadlocks);
    }
}
