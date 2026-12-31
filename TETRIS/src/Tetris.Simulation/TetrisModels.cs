namespace Tetris.Simulation;

public enum TetrominoType
{
    I,
    O,
    T,
    S,
    Z,
    J,
    L
}

public enum TetrisMode
{
    Maraton,
    Sprint40,
    Ultra2Min,
    Versus2P
}

public enum GamePhase
{
    Playing,
    Victory,
    GameOver
}

public enum TetrisAudioEvent
{
    Move,
    Rotate,
    SoftDrop,
    HardDrop,
    Hold,
    Lock,
    LineClear,
    TetrisClear,
    TSpinClear,
    LevelUp,
    Victory,
    GameOver
}

public readonly record struct GridPos(int Col, int Row);

public sealed record ActivePiece(TetrominoType Type, int Rotation, int Col, int Row);

public sealed class TetrisConfig
{
    public TetrisMode Mode { get; init; } = TetrisMode.Maraton;
    public int StartLevel { get; init; } = 1;
    public int Seed { get; init; } = 1984;
}

public readonly record struct TetrisActionInput(
    bool MoveLeft = false,
    bool MoveRight = false,
    bool SoftDrop = false,
    bool HardDrop = false,
    bool RotateCw = false,
    bool RotateCcw = false,
    bool Rotate180 = false,
    bool Hold = false);

public sealed record TetrisSnapshot(
    TetrisMode Mode,
    GamePhase Phase,
    int Columns,
    int VisibleRows,
    TetrominoType?[] VisibleBoard,
    ActivePiece? Active,
    IReadOnlyList<GridPos> ActiveCells,
    IReadOnlyList<GridPos> GhostCells,
    TetrominoType? HoldPiece,
    bool CanHold,
    IReadOnlyList<TetrominoType> NextQueue,
    int Score,
    int HighScore,
    int Level,
    int Lines,
    int TargetLines,
    double RemainingSeconds,
    double ElapsedSeconds,
    int Combo,
    bool BackToBack,
    IReadOnlyList<int> ClearingRows,
    string CalloutText,
    double CalloutTimer,
    IReadOnlyList<TetrisAudioEvent> AudioEvents,
    int PiecesPlaced = 0,
    int AttackSent = 0,
    double PiecesPerSecond = 0.0,
    double AttackPerMinute = 0.0,
    int PendingGarbage = 0,
    bool[]? VisibleGarbage = null);

public sealed record TetrisSummary(
    TetrisMode Mode,
    bool IsVictory,
    int FinalScore,
    int LinesCleared,
    int LevelReached,
    double ElapsedSeconds,
    int Tetrises,
    int TSpins,
    int MaxCombo,
    int PerfectClears,
    string EndReason,
    int PiecesPlaced = 0,
    int AttackSent = 0,
    double PiecesPerSecond = 0.0,
    double AttackPerMinute = 0.0);
