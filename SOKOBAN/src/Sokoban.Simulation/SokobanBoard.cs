namespace Sokoban.Simulation;

public sealed class SokobanBoard
{
    private readonly TileKind[,] _tiles;
    private readonly HashSet<GridPos> _goals = new();
    private readonly HashSet<GridPos> _boxes = new();

    public int Width { get; }
    public int Height { get; }
    public GridPos Player { get; set; }
    public int PlayerCount { get; private set; }
    public Direction Facing { get; set; } = Direction.Right;

    public IReadOnlyCollection<GridPos> Goals => _goals;
    public IReadOnlyCollection<GridPos> Boxes => _boxes;

    private SokobanBoard(TileKind[,] tiles, int width, int height)
    {
        _tiles = tiles;
        Width = width;
        Height = height;
    }

    public static SokobanBoard Parse(IReadOnlyList<string> lines)
    {
        if (lines == null || lines.Count == 0)
        {
            throw new ArgumentException("Level ASCII lines cannot be empty.", nameof(lines));
        }

        int height = lines.Count;
        int width = 0;
        foreach (string line in lines)
        {
            if (line.Length > width)
            {
                width = line.Length;
            }
        }

        var tiles = new TileKind[width, height];
        var board = new SokobanBoard(tiles, width, height);
        int playerCount = 0;

        for (int y = 0; y < height; y++)
        {
            string line = lines[y];
            for (int x = 0; x < width; x++)
            {
                char ch = x < line.Length ? line[x] : ' ';
                var pos = new GridPos(x, y);
                switch (ch)
                {
                    case '#':
                        tiles[x, y] = TileKind.Wall;
                        break;
                    case '.':
                        tiles[x, y] = TileKind.Goal;
                        board._goals.Add(pos);
                        break;
                    case '$':
                        tiles[x, y] = TileKind.Floor;
                        board._boxes.Add(pos);
                        break;
                    case '*':
                        tiles[x, y] = TileKind.Goal;
                        board._goals.Add(pos);
                        board._boxes.Add(pos);
                        break;
                    case '@':
                        tiles[x, y] = TileKind.Floor;
                        board.Player = pos;
                        playerCount++;
                        break;
                    case '+':
                        tiles[x, y] = TileKind.Goal;
                        board._goals.Add(pos);
                        board.Player = pos;
                        playerCount++;
                        break;
                    case ' ':
                    case '-':
                    case '_':
                        tiles[x, y] = TileKind.Floor;
                        break;
                    default:
                        throw new FormatException($"Unexpected Sokoban map character '{ch}' at ({x},{y}).");
                }
            }
        }

        if (playerCount == 0)
        {
            throw new FormatException("Sokoban level must contain a player ('@' or '+').");
        }

        board.PlayerCount = playerCount;
        MarkExteriorVoid(board);
        return board;
    }

    private static void MarkExteriorVoid(SokobanBoard board)
    {
        var visited = new bool[board.Width, board.Height];
        var queue = new Queue<GridPos>();

        void TryEnqueue(int x, int y)
        {
            if (x < 0 || y < 0 || x >= board.Width || y >= board.Height || visited[x, y])
            {
                return;
            }
            if (board._tiles[x, y] == TileKind.Floor &&
                !board._boxes.Contains(new GridPos(x, y)) &&
                board.Player != new GridPos(x, y))
            {
                visited[x, y] = true;
                queue.Enqueue(new GridPos(x, y));
            }
        }

        for (int x = 0; x < board.Width; x++)
        {
            TryEnqueue(x, 0);
            TryEnqueue(x, board.Height - 1);
        }
        for (int y = 0; y < board.Height; y++)
        {
            TryEnqueue(0, y);
            TryEnqueue(board.Width - 1, y);
        }

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            board._tiles[cur.X, cur.Y] = TileKind.Void;
            foreach (var dir in DirectionExtensions.All)
            {
                var next = cur.Move(dir);
                TryEnqueue(next.X, next.Y);
            }
        }
    }

    public bool IsInBounds(GridPos pos) => pos.X >= 0 && pos.Y >= 0 && pos.X < Width && pos.Y < Height;

    public TileKind GetTile(GridPos pos) => IsInBounds(pos) ? _tiles[pos.X, pos.Y] : TileKind.Void;

    public bool IsWall(GridPos pos) => GetTile(pos) == TileKind.Wall;

    public bool IsWalkableBase(GridPos pos)
    {
        var tile = GetTile(pos);
        return tile is TileKind.Floor or TileKind.Goal;
    }

    public bool IsGoal(GridPos pos) => _goals.Contains(pos);

    public bool HasBox(GridPos pos) => _boxes.Contains(pos);

    public bool IsBoxOnGoal(GridPos pos) => _boxes.Contains(pos) && _goals.Contains(pos);

    public int BoxesOnGoalCount()
    {
        int count = 0;
        foreach (var box in _boxes)
        {
            if (_goals.Contains(box))
            {
                count++;
            }
        }
        return count;
    }

    public bool IsSolved => _boxes.Count > 0 && _goals.Count == _boxes.Count && BoxesOnGoalCount() == _goals.Count;

    public void MoveBox(GridPos from, GridPos to)
    {
        _boxes.Remove(from);
        _boxes.Add(to);
    }

    public GridPos[] SnapshotBoxes()
    {
        var arr = new GridPos[_boxes.Count];
        _boxes.CopyTo(arr);
        Array.Sort(arr, static (a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        return arr;
    }

    public void RestoreBoxes(IEnumerable<GridPos> boxes)
    {
        _boxes.Clear();
        foreach (var box in boxes)
        {
            _boxes.Add(box);
        }
    }

    public bool IsStructurallyClosed()
    {
        // Every reachable floor/goal cell must be enclosed by walls (never touching map border).
        var visited = new HashSet<GridPos> { Player };
        var queue = new Queue<GridPos>();
        queue.Enqueue(Player);
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (cur.X == 0 || cur.Y == 0 || cur.X == Width - 1 || cur.Y == Height - 1)
            {
                return false;
            }
            foreach (var dir in DirectionExtensions.All)
            {
                var next = cur.Move(dir);
                if (!IsInBounds(next) || IsWall(next) || visited.Contains(next))
                {
                    continue;
                }
                if (GetTile(next) == TileKind.Void)
                {
                    return false;
                }
                visited.Add(next);
                queue.Enqueue(next);
            }
        }
        return true;
    }
}
