namespace PacMan.Simulation;

/// <summary>
/// Coordenada discreta en la cuadrícula del laberinto (columna X, fila Y).
/// </summary>
public readonly record struct GridPos(int Col, int Row)
{
    public GridPos Offset(Direction dir, int steps = 1)
    {
        var (dc, dr) = dir.Delta();
        return new GridPos(Col + dc * steps, Row + dr * steps);
    }

    public double EuclideanDistanceTo(GridPos other)
    {
        double dx = Col - other.Col;
        double dy = Row - other.Row;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    public double SquaredDistanceTo(GridPos other)
    {
        double dx = Col - other.Col;
        double dy = Row - other.Row;
        return dx * dx + dy * dy;
    }

    public int ManhattanDistanceTo(GridPos other) =>
        Math.Abs(Col - other.Col) + Math.Abs(Row - other.Row);

    public override string ToString() => $"({Col}, {Row})";
}

/// <summary>
/// Orden clásico de desempate de Pac-Man 1980: Up → Left → Down → Right.
/// </summary>
public enum Direction
{
    Up = 0,
    Left = 1,
    Down = 2,
    Right = 3
}

public static class DirectionExtensions
{
    public static readonly Direction[] TieBreakOrder =
    [
        Direction.Up,
        Direction.Left,
        Direction.Down,
        Direction.Right
    ];

    public static (int Dc, int Dr) Delta(this Direction dir) => dir switch
    {
        Direction.Up => (0, -1),
        Direction.Left => (-1, 0),
        Direction.Down => (0, 1),
        Direction.Right => (1, 0),
        _ => (0, 0)
    };

    public static Direction Opposite(this Direction dir) => dir switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => Direction.Left
    };

    public static bool IsPerpendicular(this Direction a, Direction b) =>
        a != b && a != b.Opposite();

    public static string ToSpanishLabel(this Direction dir) => dir switch
    {
        Direction.Up => "Arriba",
        Direction.Left => "Izquierda",
        Direction.Down => "Abajo",
        Direction.Right => "Derecha",
        _ => "—"
    };
}

public enum TileKind
{
    Wall,
    Floor,
    Dot,
    Energizer,
    GhostHouse,
    GhostDoor,
    Tunnel
}

public enum GhostId
{
    Blinky = 0,
    Pinky = 1,
    Inky = 2,
    Clyde = 3
}

public enum GhostMode
{
    Scatter,
    Chase,
    Frightened,
    Eaten,
    InHouse,
    ExitingHouse
}

public enum GlobalGhostMode
{
    Scatter,
    Chase
}

public enum SessionPhase
{
    Ready,
    Playing,
    Dying,
    LevelCleared,
    GameOver
}

public enum AudioEventKind
{
    WakaA,
    WakaB,
    Energizer,
    EatGhost,
    EatFruit,
    Death,
    LevelClear,
    ExtraLife,
    ModeSwitch
}

public sealed record BonusFruit(
    string Name,
    string Symbol,
    int Points,
    GridPos Position,
    double TimeRemaining,
    double MaxDuration);

public sealed record ScorePopup(
    int Points,
    double X,
    double Y,
    double TimeRemaining,
    double MaxDuration,
    string Label);

public sealed record SessionSummary(
    int Score,
    int HighScore,
    int Level,
    int DotsEaten,
    int GhostsEaten,
    int FruitsEaten,
    int LivesRemaining,
    string MazeId,
    string MazeName,
    int Seed,
    double ElapsedSeconds,
    bool IsNewHighScore);

public sealed class PacManState
{
    public GridPos Pos { get; set; }
    public GridPos PrevPos { get; set; }
    public double VisualX { get; set; }
    public double VisualY { get; set; }
    public Direction Dir { get; set; } = Direction.Left;
    public Direction? BufferedDir { get; set; }
    public double MouthPhase { get; set; }
    public double SpeedTilesPerSec { get; set; } = 7.4;
    public bool IsMoving { get; set; }
}

public sealed class GhostState
{
    public GhostId Id { get; init; }
    public string Name { get; init; } = "";
    public string Initial { get; init; } = "";
    public GridPos Pos { get; set; }
    public GridPos PrevPos { get; set; }
    public double VisualX { get; set; }
    public double VisualY { get; set; }
    public Direction Dir { get; set; } = Direction.Left;
    public GhostMode Mode { get; set; } = GhostMode.InHouse;
    public GridPos HomeCorner { get; init; }
    public GridPos HouseSpawnPos { get; init; }
    public double ReleaseTimer { get; set; }
    public int DotReleaseThreshold { get; init; }
    public bool FrightenedFlash { get; set; }
    public bool InTunnel { get; set; }
    public bool IsCruiseElroy { get; set; }
    public int CruiseElroyStage { get; set; }
    public bool ReversePending { get; set; }
    public GridPos TargetTile { get; set; }
    public GridPos LastDecisionTile { get; set; } = new(-1, -1);
    public double SpeedTilesPerSec { get; set; } = 6.9;
}

public sealed class MazeDefinition
{
    public const int StandardWidth = 28;
    public const int StandardHeight = 31;

    public string Id { get; }
    public string Name { get; }
    public string Subtitle { get; }
    public int Width { get; }
    public int Height { get; }
    public TileKind[,] Tiles { get; }
    public GridPos PacManSpawn { get; }
    public GridPos GhostDoorTile { get; }
    public GridPos GhostHouseExitTile { get; }
    public GridPos GhostHouseCenter { get; }
    public GridPos BlinkySpawn { get; }
    public GridPos PinkySpawn { get; }
    public GridPos InkySpawn { get; }
    public GridPos ClydeSpawn { get; }
    public GridPos BonusFruitSpawn { get; }
    public IReadOnlyList<int> TunnelRows { get; }
    public int TotalDots { get; }
    public int TotalEnergizers { get; }
    public int TotalPellets => TotalDots + TotalEnergizers;

    public MazeDefinition(
        string id,
        string name,
        string subtitle,
        TileKind[,] tiles,
        GridPos pacManSpawn,
        GridPos ghostDoorTile,
        GridPos ghostHouseExitTile,
        GridPos ghostHouseCenter,
        GridPos blinkySpawn,
        GridPos pinkySpawn,
        GridPos inkySpawn,
        GridPos clydeSpawn,
        GridPos bonusFruitSpawn,
        IReadOnlyList<int> tunnelRows)
    {
        Id = id;
        Name = name;
        Subtitle = subtitle;
        Tiles = tiles;
        Width = tiles.GetLength(0);
        Height = tiles.GetLength(1);
        PacManSpawn = pacManSpawn;
        GhostDoorTile = ghostDoorTile;
        GhostHouseExitTile = ghostHouseExitTile;
        GhostHouseCenter = ghostHouseCenter;
        BlinkySpawn = blinkySpawn;
        PinkySpawn = pinkySpawn;
        InkySpawn = inkySpawn;
        ClydeSpawn = clydeSpawn;
        BonusFruitSpawn = bonusFruitSpawn;
        TunnelRows = tunnelRows;

        int dots = 0;
        int energizers = 0;
        for (int r = 0; r < Height; r++)
        {
            for (int c = 0; c < Width; c++)
            {
                if (tiles[c, r] == TileKind.Dot)
                {
                    dots++;
                }
                else if (tiles[c, r] == TileKind.Energizer)
                {
                    energizers++;
                }
            }
        }

        TotalDots = dots;
        TotalEnergizers = energizers;
    }

    public int WrapCol(int col)
    {
        int wrapped = col % Width;
        return wrapped < 0 ? wrapped + Width : wrapped;
    }

    public bool IsInBoundsRow(int row) => row >= 0 && row < Height;

    public TileKind GetTile(int col, int row)
    {
        if (!IsInBoundsRow(row))
        {
            return TileKind.Wall;
        }

        if (col < 0 || col >= Width)
        {
            // Solo se permite salir horizontalmente en filas de túnel abiertas.
            int wrapped = WrapCol(col);
            return Tiles[wrapped, row] == TileKind.Tunnel ? TileKind.Tunnel : TileKind.Wall;
        }

        return Tiles[col, row];
    }

    public TileKind GetTile(GridPos pos) => GetTile(pos.Col, pos.Row);

    public bool IsTunnel(int col, int row) => GetTile(col, row) == TileKind.Tunnel;

    public bool IsWalkableForPlayer(int col, int row)
    {
        if (!IsInBoundsRow(row))
        {
            return false;
        }

        if (col < 0 || col >= Width)
        {
            return IsTunnelRowOpenAtEdge(row);
        }

        TileKind kind = Tiles[col, row];
        return kind is not (TileKind.Wall or TileKind.GhostDoor or TileKind.GhostHouse);
    }

    public bool IsWalkableForGhost(int col, int row, GhostMode mode)
    {
        if (!IsInBoundsRow(row))
        {
            return false;
        }

        if (col < 0 || col >= Width)
        {
            return IsTunnelRowOpenAtEdge(row);
        }

        TileKind kind = Tiles[col, row];
        if (kind == TileKind.Wall)
        {
            return false;
        }

        if (kind == TileKind.GhostDoor)
        {
            return mode is GhostMode.Eaten or GhostMode.ExitingHouse;
        }

        if (kind == TileKind.GhostHouse)
        {
            return mode is GhostMode.InHouse or GhostMode.ExitingHouse or GhostMode.Eaten;
        }

        return true;
    }

    public bool IsTunnelRowOpenAtEdge(int row) =>
        IsInBoundsRow(row) &&
        Tiles[0, row] == TileKind.Tunnel &&
        Tiles[Width - 1, row] == TileKind.Tunnel;
}

public sealed class MazeInstance
{
    public MazeDefinition Definition { get; }
    private readonly TileKind[,] _dynamicTiles;

    public int RemainingDots { get; private set; }
    public int RemainingEnergizers { get; private set; }
    public int RemainingPellets => RemainingDots + RemainingEnergizers;
    public int DotsEaten { get; private set; }

    public MazeInstance(MazeDefinition definition)
    {
        Definition = definition;
        _dynamicTiles = new TileKind[definition.Width, definition.Height];
        Reset();
    }

    public void Reset()
    {
        RemainingDots = 0;
        RemainingEnergizers = 0;
        DotsEaten = 0;

        for (int r = 0; r < Definition.Height; r++)
        {
            for (int c = 0; c < Definition.Width; c++)
            {
                var tile = Definition.Tiles[c, r];
                _dynamicTiles[c, r] = tile;
                if (tile == TileKind.Dot)
                {
                    RemainingDots++;
                }
                else if (tile == TileKind.Energizer)
                {
                    RemainingEnergizers++;
                }
            }
        }
    }

    public TileKind GetTile(int col, int row)
    {
        if (!Definition.IsInBoundsRow(row))
        {
            return TileKind.Wall;
        }

        if (col < 0 || col >= Definition.Width)
        {
            return Definition.IsTunnelRowOpenAtEdge(row) ? TileKind.Tunnel : TileKind.Wall;
        }

        return _dynamicTiles[col, row];
    }

    public TileKind ConsumePellet(GridPos pos)
    {
        if (!Definition.IsInBoundsRow(pos.Row))
        {
            return TileKind.Floor;
        }

        int col = Definition.WrapCol(pos.Col);
        var tile = _dynamicTiles[col, pos.Row];
        if (tile == TileKind.Dot)
        {
            _dynamicTiles[col, pos.Row] = TileKind.Floor;
            RemainingDots--;
            DotsEaten++;
            return TileKind.Dot;
        }

        if (tile == TileKind.Energizer)
        {
            _dynamicTiles[col, pos.Row] = TileKind.Floor;
            RemainingEnergizers--;
            DotsEaten++;
            return TileKind.Energizer;
        }

        return TileKind.Floor;
    }
}
