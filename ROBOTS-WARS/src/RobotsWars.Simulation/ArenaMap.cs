namespace RobotsWars.Simulation;

public enum CellType
{
    Floor,
    Wall,
    Barrier,
    ElectricFloor,
    Exit
}

public sealed class BarrierState
{
    public int X { get; }
    public int Y { get; }
    public int MaxHp { get; }
    public int Hp { get; private set; }
    public bool Destroyed => Hp <= 0;

    /// <summary>
    /// 0 = intacto, 1 = grietas leves, 2 = crítico, 3 = destruido.
    /// </summary>
    public int CrackLevel
    {
        get
        {
            if (Hp <= 0)
            {
                return 3;
            }
            if (Hp >= MaxHp)
            {
                return 0;
            }
            double ratio = (double)Hp / Math.Max(1, MaxHp);
            return ratio >= 0.5 ? 1 : 2;
        }
    }

    public BarrierState(int x, int y, int maxHp = 3)
    {
        X = x;
        Y = y;
        MaxHp = Math.Max(1, maxHp);
        Hp = MaxHp;
    }

    public bool ApplyDamage(int amount)
    {
        if (Destroyed || amount <= 0)
        {
            return false;
        }
        Hp = Math.Max(0, Hp - amount);
        return Destroyed;
    }
}

public sealed class ArenaMap
{
    public const int GridWidth = 25;
    public const int GridHeight = 17;
    public const int ExitWidth = 5;
    public const int HorizontalExitStart = (GridWidth - ExitWidth) / 2;   // 10..14
    public const int VerticalExitStart = (GridHeight - ExitWidth) / 2;    // 6..10

    private readonly CellType[,] _cells = new CellType[GridWidth, GridHeight];
    private readonly Dictionary<GridCoord, BarrierState> _barriers = new();
    private readonly HashSet<GridCoord> _electricTiles = new();

    public int Width => GridWidth;
    public int Height => GridHeight;
    public IReadOnlyDictionary<GridCoord, BarrierState> Barriers => _barriers;
    public IReadOnlyCollection<GridCoord> ElectricTiles => _electricTiles;

    public ArenaMap()
    {
        BuildPerimeter();
    }

    private void BuildPerimeter()
    {
        _barriers.Clear();
        _electricTiles.Clear();
        for (int x = 0; x < GridWidth; x++)
        {
            for (int y = 0; y < GridHeight; y++)
            {
                bool onBorder = x == 0 || x == GridWidth - 1 || y == 0 || y == GridHeight - 1;
                if (!onBorder)
                {
                    _cells[x, y] = CellType.Floor;
                    continue;
                }

                bool isHorizontalExit = (y == 0 || y == GridHeight - 1)
                    && x >= HorizontalExitStart && x < HorizontalExitStart + ExitWidth;
                bool isVerticalExit = (x == 0 || x == GridWidth - 1)
                    && y >= VerticalExitStart && y < VerticalExitStart + ExitWidth;

                _cells[x, y] = (isHorizontalExit || isVerticalExit) ? CellType.Exit : CellType.Wall;
            }
        }
    }

    public static ArenaMap Generate(int roomNumber, int seed, bool isBossRoom, bool includeElectricFloors = true)
    {
        var map = new ArenaMap();
        var rng = new Random(unchecked(seed * 397 ^ roomNumber * 7919));

        if (isBossRoom)
        {
            // Cuatro pilares tácticos simétricos para cobertura contra el jefe.
            PlaceBarrierCluster(map, new[] { (6, 4), (7, 4), (6, 5) }, 5);
            PlaceBarrierCluster(map, new[] { (18, 4), (17, 4), (18, 5) }, 5);
            PlaceBarrierCluster(map, new[] { (6, 12), (7, 12), (6, 11) }, 5);
            PlaceBarrierCluster(map, new[] { (18, 12), (17, 12), (18, 11) }, 5);

            if (includeElectricFloors)
            {
                map.SetElectricFloor(12, 3);
                map.SetElectricFloor(12, 13);
                map.SetElectricFloor(4, 8);
                map.SetElectricFloor(20, 8);
            }
            return map;
        }

        // 3 o 4 grupos de barreras destructibles en arena abierta (sin bloquear salidas ni centro)
        int pattern = rng.Next(4);
        switch (pattern)
        {
            case 0:
                PlaceBarrierCluster(map, new[] { (5, 4), (6, 4), (7, 4), (5, 5) }, 3);
                PlaceBarrierCluster(map, new[] { (17, 4), (18, 4), (19, 4), (19, 5) }, 3);
                PlaceBarrierCluster(map, new[] { (5, 12), (6, 12), (7, 12), (5, 11) }, 3);
                PlaceBarrierCluster(map, new[] { (17, 12), (18, 12), (19, 12), (19, 11) }, 3);
                break;
            case 1:
                PlaceBarrierCluster(map, new[] { (7, 5), (7, 6), (7, 7) }, 4);
                PlaceBarrierCluster(map, new[] { (17, 9), (17, 10), (17, 11) }, 4);
                PlaceBarrierCluster(map, new[] { (11, 5), (12, 5), (13, 5) }, 3);
                PlaceBarrierCluster(map, new[] { (11, 11), (12, 11), (13, 11) }, 3);
                break;
            case 2:
                PlaceBarrierCluster(map, new[] { (6, 6), (6, 7), (6, 8), (6, 9), (6, 10) }, 3);
                PlaceBarrierCluster(map, new[] { (18, 6), (18, 7), (18, 8), (18, 9), (18, 10) }, 3);
                PlaceBarrierCluster(map, new[] { (10, 4), (11, 4) }, 3);
                PlaceBarrierCluster(map, new[] { (13, 12), (14, 12) }, 3);
                break;
            default:
                PlaceBarrierCluster(map, new[] { (5, 5), (6, 5), (5, 6) }, 3);
                PlaceBarrierCluster(map, new[] { (19, 5), (18, 5), (19, 6) }, 3);
                PlaceBarrierCluster(map, new[] { (11, 7), (12, 7), (13, 7) }, 4);
                PlaceBarrierCluster(map, new[] { (10, 12), (11, 12), (13, 12), (14, 12) }, 3);
                break;
        }

        if (includeElectricFloors && roomNumber >= 2)
        {
            int hazardCount = Math.Min(6, 1 + roomNumber / 2);
            int attempts = 0;
            while (map._electricTiles.Count < hazardCount && attempts < 60)
            {
                attempts++;
                int x = rng.Next(3, GridWidth - 3);
                int y = rng.Next(3, GridHeight - 3);
                // Evitar centro exacto y entradas inmediatas
                if (Math.Abs(x - 12) <= 2 && Math.Abs(y - 8) <= 2)
                {
                    continue;
                }
                if (map._cells[x, y] == CellType.Floor)
                {
                    map.SetElectricFloor(x, y);
                }
            }
        }

        return map;
    }

    private static void PlaceBarrierCluster(ArenaMap map, (int x, int y)[] coords, int hp)
    {
        foreach (var (x, y) in coords)
        {
            map.SetBarrier(x, y, hp);
        }
    }

    public void SetBarrier(int x, int y, int maxHp = 3)
    {
        if (!InInterior(x, y))
        {
            return;
        }
        var coord = new GridCoord(x, y);
        _electricTiles.Remove(coord);
        _cells[x, y] = CellType.Barrier;
        _barriers[coord] = new BarrierState(x, y, maxHp);
    }

    public void SetElectricFloor(int x, int y)
    {
        if (!InInterior(x, y))
        {
            return;
        }
        var coord = new GridCoord(x, y);
        if (_cells[x, y] == CellType.Barrier)
        {
            return;
        }
        _cells[x, y] = CellType.ElectricFloor;
        _electricTiles.Add(coord);
    }

    public bool InBounds(int x, int y) => x >= 0 && x < GridWidth && y >= 0 && y < GridHeight;
    public bool InInterior(int x, int y) => x > 0 && x < GridWidth - 1 && y > 0 && y < GridHeight - 1;

    public CellType GetCell(int x, int y) => InBounds(x, y) ? _cells[x, y] : CellType.Wall;

    public BarrierState? GetBarrier(int x, int y) =>
        _barriers.TryGetValue(new GridCoord(x, y), out var state) ? state : null;

    public bool IsSolid(int x, int y)
    {
        var cell = GetCell(x, y);
        return cell == CellType.Wall || cell == CellType.Barrier;
    }

    public bool IsExitCell(int x, int y) => GetCell(x, y) == CellType.Exit;

    public bool IsElectricAt(Vec2 pos)
    {
        int gx = (int)Math.Floor(pos.X);
        int gy = (int)Math.Floor(pos.Y);
        return GetCell(gx, gy) == CellType.ElectricFloor;
    }

    /// <summary>
    /// Aplica daño a una barrera destructible en (x, y). Devuelve true si quedó destruida.
    /// </summary>
    public bool DamageBarrierAt(int x, int y, int damage)
    {
        var coord = new GridCoord(x, y);
        if (!_barriers.TryGetValue(coord, out var state) || state.Destroyed)
        {
            return false;
        }

        bool destroyedNow = state.ApplyDamage(damage);
        if (destroyedNow)
        {
            _cells[x, y] = CellType.Floor;
        }
        return destroyedNow;
    }

    public bool CanOccupy(Vec2 pos, double radius, bool exitsLocked = false)
    {
        double minX = pos.X - radius;
        double maxX = pos.X + radius;
        double minY = pos.Y - radius;
        double maxY = pos.Y + radius;

        int gx0 = (int)Math.Floor(minX);
        int gx1 = (int)Math.Floor(maxX);
        int gy0 = (int)Math.Floor(minY);
        int gy1 = (int)Math.Floor(maxY);

        for (int gx = gx0; gx <= gx1; gx++)
        {
            for (int gy = gy0; gy <= gy1; gy++)
            {
                if (!InBounds(gx, gy))
                {
                    return !exitsLocked;
                }
                var cell = _cells[gx, gy];
                if (cell == CellType.Wall || cell == CellType.Barrier)
                {
                    return false;
                }
                if (cell == CellType.Exit && exitsLocked)
                {
                    return false;
                }
            }
        }
        return true;
    }

    public Vec2 ResolveMovement(Vec2 current, Vec2 delta, double radius, bool exitsLocked)
    {
        var tryX = new Vec2(current.X + delta.X, current.Y);
        double nextX = CanOccupy(tryX, radius, exitsLocked) ? tryX.X : current.X;

        var tryY = new Vec2(nextX, current.Y + delta.Y);
        double nextY = CanOccupy(tryY, radius, exitsLocked) ? tryY.Y : current.Y;

        return new Vec2(nextX, nextY);
    }

    /// <summary>
    /// Raycast DDA en cuadrícula: devuelve false si cualquier pared o barrera intacta bloquea la línea de visión.
    /// </summary>
    public bool HasLineOfSight(Vec2 from, Vec2 to)
    {
        double dx = to.X - from.X;
        double dy = to.Y - from.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist <= 1e-6)
        {
            return true;
        }

        int x = (int)Math.Floor(from.X);
        int y = (int)Math.Floor(from.Y);
        int targetX = (int)Math.Floor(to.X);
        int targetY = (int)Math.Floor(to.Y);

        if (IsSolid(x, y) || IsSolid(targetX, targetY))
        {
            return false;
        }

        int stepX = dx > 0 ? 1 : (dx < 0 ? -1 : 0);
        int stepY = dy > 0 ? 1 : (dy < 0 ? -1 : 0);

        double invDx = stepX == 0 ? double.PositiveInfinity : Math.Abs(1.0 / dx);
        double invDy = stepY == 0 ? double.PositiveInfinity : Math.Abs(1.0 / dy);

        double tMaxX = stepX > 0
            ? ((Math.Floor(from.X) + 1.0) - from.X) * invDx
            : (stepX < 0 ? (from.X - Math.Floor(from.X)) * invDx : double.PositiveInfinity);

        double tMaxY = stepY > 0
            ? ((Math.Floor(from.Y) + 1.0) - from.Y) * invDy
            : (stepY < 0 ? (from.Y - Math.Floor(from.Y)) * invDy : double.PositiveInfinity);

        int maxSteps = GridWidth + GridHeight + 8;
        for (int i = 0; i < maxSteps; i++)
        {
            if (x == targetX && y == targetY)
            {
                return true;
            }

            if (Math.Abs(tMaxX - tMaxY) < 1e-9)
            {
                // Cruza esquina exacta: revisar celdas adyacentes para evitar disparos a través de uniones diagonales.
                if (IsSolid(x + stepX, y) || IsSolid(x, y + stepY))
                {
                    return false;
                }
                x += stepX;
                y += stepY;
                tMaxX += invDx;
                tMaxY += invDy;
            }
            else if (tMaxX < tMaxY)
            {
                x += stepX;
                tMaxX += invDx;
            }
            else
            {
                y += stepY;
                tMaxY += invDy;
            }

            if (!InBounds(x, y) || IsSolid(x, y))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    /// BFS en la arena para encontrar la dirección hacia la siguiente celda óptima.
    /// </summary>
    public Vec2 FindNextStep(Vec2 from, Vec2 to, bool avoidElectric = false)
    {
        var start = new GridCoord(
            Math.Clamp((int)Math.Floor(from.X), 1, GridWidth - 2),
            Math.Clamp((int)Math.Floor(from.Y), 1, GridHeight - 2));
        var goal = new GridCoord(
            Math.Clamp((int)Math.Floor(to.X), 1, GridWidth - 2),
            Math.Clamp((int)Math.Floor(to.Y), 1, GridHeight - 2));

        if (start == goal)
        {
            return (to - from).Normalized();
        }

        var parent = new Dictionary<GridCoord, GridCoord>();
        var queue = new Queue<GridCoord>();
        queue.Enqueue(start);
        parent[start] = start;

        ReadOnlySpan<(int dx, int dy)> dirs = stackalloc (int, int)[]
        {
            (1, 0), (-1, 0), (0, 1), (0, -1)
        };

        bool found = false;
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (cur == goal)
            {
                found = true;
                break;
            }

            foreach (var (dx, dy) in dirs)
            {
                var next = new GridCoord(cur.X + dx, cur.Y + dy);
                if (!InInterior(next.X, next.Y) || parent.ContainsKey(next))
                {
                    continue;
                }
                if (IsSolid(next.X, next.Y))
                {
                    continue;
                }
                if (avoidElectric && next != goal && _cells[next.X, next.Y] == CellType.ElectricFloor)
                {
                    continue;
                }
                parent[next] = cur;
                queue.Enqueue(next);
            }
        }

        if (!found)
        {
            return avoidElectric ? FindNextStep(from, to, avoidElectric: false) : (to - from).Normalized();
        }

        var step = goal;
        while (parent[step] != start)
        {
            step = parent[step];
        }

        var targetCenter = new Vec2(step.X + 0.5, step.Y + 0.5);
        return (targetCenter - from).Normalized();
    }

    public Vec2 SpawnPositionForEntry(ExitDirection? enteredFrom) => enteredFrom switch
    {
        ExitDirection.North => new Vec2(GridWidth / 2.0, GridHeight - 2.2),
        ExitDirection.South => new Vec2(GridWidth / 2.0, 2.2),
        ExitDirection.West => new Vec2(GridWidth - 2.2, GridHeight / 2.0),
        ExitDirection.East => new Vec2(2.2, GridHeight / 2.0),
        _ => new Vec2(GridWidth / 2.0, GridHeight / 2.0)
    };
}
