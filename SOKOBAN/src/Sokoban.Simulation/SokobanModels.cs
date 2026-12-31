namespace Sokoban.Simulation;

public enum TileKind
{
    Void,
    Wall,
    Floor,
    Goal
}

public enum ChapterId
{
    AlmacenBasico = 0,
    PasillosEsquinas = 1,
    LogisticaAvanzada = 2,
    MaestroAlmacen = 3
}

public enum DeadlockKind
{
    None,
    StaticCornerOrWall,
    DynamicFreeze
}

public sealed record LevelDefinition(
    int Number,
    string Id,
    string Name,
    ChapterId Chapter,
    int Difficulty,
    IReadOnlyList<string> AsciiLines,
    int ParMoves,
    int ParPushes,
    string VerifiedSolution)
{
    public string ChapterLabel => Chapter switch
    {
        ChapterId.AlmacenBasico => "Cap. 1 · Almacén Básico",
        ChapterId.PasillosEsquinas => "Cap. 2 · Pasillos y Esquinas",
        ChapterId.LogisticaAvanzada => "Cap. 3 · Logística Avanzada",
        ChapterId.MaestroAlmacen => "Cap. 4 · Maestro del Almacén",
        _ => "Almacén"
    };
}

public sealed record DeadlockInfo(GridPos Box, DeadlockKind Kind, string Reason);

public sealed record MoveOutcome(
    bool Moved,
    bool Pushed,
    bool Blocked,
    bool Solved,
    Direction Direction,
    GridPos? PushedBoxFrom,
    GridPos? PushedBoxTo,
    IReadOnlyList<DeadlockInfo> NewDeadlocks);

public sealed record LevelProgress(
    bool Completed,
    int BestMoves,
    int BestPushes,
    int BestStars);

public sealed record MoveSnapshot(
    GridPos Player,
    Direction Facing,
    GridPos[] Boxes,
    int Moves,
    int Pushes,
    string MoveHistory,
    bool WasRestartMarker = false);

public sealed record LevelSummary(
    int LevelNumber,
    string LevelId,
    string LevelName,
    int Moves,
    int Pushes,
    int ParMoves,
    int ParPushes,
    double ElapsedSeconds,
    int Stars,
    bool IsNewRecord);
