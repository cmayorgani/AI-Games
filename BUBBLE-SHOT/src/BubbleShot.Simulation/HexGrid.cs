using System;
using System.Collections.Generic;

namespace BubbleShot.Simulation;

public sealed class HexGrid
{
    public const double BubbleRadius = 24.0;
    public const double BubbleDiameter = BubbleRadius * 2.0; // 48.0
    public static readonly double RowHeight = BubbleRadius * Math.Sqrt(3.0); // ~41.5692
    public const double BoardWidth = 8.0 * BubbleDiameter; // 384.0
    public const double BoardHeight = 600.0;
    public static readonly double DangerLineY = 11.5 * RowHeight; // ~478.05
    public static readonly Vec2 CannonPosition = new(BoardWidth * 0.5, 560.0);
    public const int EvenRowColumns = 8;
    public const int OddRowColumns = 7;
    public const int MaxGridRows = 20;

    private readonly Dictionary<GridCoord, BubbleCell> _cells = new();

    public int TopRowParity { get; private set; }
    public double CeilingOffsetY { get; private set; }
    public int CeilingDropCount { get; private set; }

    public IReadOnlyDictionary<GridCoord, BubbleCell> Cells => _cells;
    public int Count => _cells.Count;

    public void Clear(int topRowParity = 0)
    {
        _cells.Clear();
        TopRowParity = topRowParity & 1;
        CeilingOffsetY = 0.0;
        CeilingDropCount = 0;
    }

    public int RowParity(int row) => (row + TopRowParity) & 1;

    public int MaxColumns(int row) => RowParity(row) == 0 ? EvenRowColumns : OddRowColumns;

    public bool IsValidCoord(GridCoord coord)
        => coord.Row >= 0 && coord.Row < MaxGridRows && coord.Col >= 0 && coord.Col < MaxColumns(coord.Row);

    public Vec2 GetCenter(GridCoord coord)
    {
        double offsetX = RowParity(coord.Row) == 0 ? BubbleRadius : BubbleDiameter;
        double x = offsetX + (coord.Col * BubbleDiameter);
        double y = CeilingOffsetY + BubbleRadius + (coord.Row * RowHeight);
        return new Vec2(x, y);
    }

    public bool TryGetCell(GridCoord coord, out BubbleCell cell) => _cells.TryGetValue(coord, out cell);

    public bool Contains(GridCoord coord) => _cells.ContainsKey(coord);

    public void SetCell(GridCoord coord, BubbleCell cell)
    {
        if (!IsValidCoord(coord))
        {
            throw new ArgumentOutOfRangeException(nameof(coord), $"Coordenada hexagonal invalida: {coord} (paridad={RowParity(coord.Row)})");
        }
        _cells[coord] = cell;
    }

    public bool RemoveCell(GridCoord coord) => _cells.Remove(coord);

    public IEnumerable<GridCoord> GetNeighbors(GridCoord coord)
    {
        int r = coord.Row;
        int c = coord.Col;
        bool isEven = RowParity(r) == 0;

        GridCoord[] candidates = isEven
            ? new[]
            {
                new GridCoord(r, c - 1),
                new GridCoord(r, c + 1),
                new GridCoord(r - 1, c - 1),
                new GridCoord(r - 1, c),
                new GridCoord(r + 1, c - 1),
                new GridCoord(r + 1, c)
            }
            : new[]
            {
                new GridCoord(r, c - 1),
                new GridCoord(r, c + 1),
                new GridCoord(r - 1, c),
                new GridCoord(r - 1, c + 1),
                new GridCoord(r + 1, c),
                new GridCoord(r + 1, c + 1)
            };

        foreach (GridCoord next in candidates)
        {
            if (IsValidCoord(next))
            {
                yield return next;
            }
        }
    }

    public void DropCeilingOneRow()
    {
        CeilingDropCount++;
        CeilingOffsetY = CeilingDropCount * RowHeight;
    }

    public void PrependRow(Func<int, BubbleCell?> generator)
    {
        TopRowParity ^= 1;
        var shifted = new Dictionary<GridCoord, BubbleCell>(_cells.Count + EvenRowColumns);
        foreach (var kv in _cells)
        {
            int newRow = kv.Key.Row + 1;
            if (newRow < MaxGridRows)
            {
                shifted[new GridCoord(newRow, kv.Key.Col)] = kv.Value;
            }
        }

        _cells.Clear();
        foreach (var kv in shifted)
        {
            _cells[kv.Key] = kv.Value;
        }

        int cols = MaxColumns(0);
        for (int col = 0; col < cols; col++)
        {
            BubbleCell? cell = generator(col);
            if (cell.HasValue)
            {
                _cells[new GridCoord(0, col)] = cell.Value;
            }
        }
    }

    public bool HasAnyBubbleCrossingDangerLine()
    {
        foreach (GridCoord coord in _cells.Keys)
        {
            if (GetCenter(coord).Y + BubbleRadius >= DangerLineY)
            {
                return true;
            }
        }
        return false;
    }

    public double GetLowestBubbleBottomY()
    {
        double lowest = CeilingOffsetY;
        foreach (GridCoord coord in _cells.Keys)
        {
            double bottom = GetCenter(coord).Y + BubbleRadius;
            if (bottom > lowest)
            {
                lowest = bottom;
            }
        }
        return lowest;
    }

    public int GetRowCountUsed()
    {
        if (_cells.Count == 0)
        {
            return 0;
        }

        int maxRow = 0;
        foreach (GridCoord coord in _cells.Keys)
        {
            if (coord.Row > maxRow)
            {
                maxRow = coord.Row;
            }
        }
        return maxRow + 1;
    }

    public HashSet<BubbleColor> GetPresentNormalColors()
    {
        var colors = new HashSet<BubbleColor>();
        foreach (BubbleCell cell in _cells.Values)
        {
            if (cell.Kind == BubbleKind.Normal)
            {
                colors.Add(cell.Color);
            }
        }
        return colors;
    }

    public int CountDestructible()
    {
        int count = 0;
        foreach (BubbleCell cell in _cells.Values)
        {
            if (cell.IsDestructible)
            {
                count++;
            }
        }
        return count;
    }

    public GridCoord? FindBestSnapCell(Vec2 impactPos, GridCoord? hitBubble)
    {
        var candidates = new List<GridCoord>();

        if (hitBubble.HasValue)
        {
            foreach (GridCoord n in GetNeighbors(hitBubble.Value))
            {
                if (!Contains(n))
                {
                    candidates.Add(n);
                }
            }
        }

        if (candidates.Count == 0)
        {
            for (int row = 0; row < MaxGridRows; row++)
            {
                int cols = MaxColumns(row);
                for (int col = 0; col < cols; col++)
                {
                    var coord = new GridCoord(row, col);
                    if (Contains(coord))
                    {
                        continue;
                    }

                    bool anchored = row == 0;
                    if (!anchored)
                    {
                        foreach (GridCoord n in GetNeighbors(coord))
                        {
                            if (Contains(n))
                            {
                                anchored = true;
                                break;
                            }
                        }
                    }

                    if (anchored)
                    {
                        candidates.Add(coord);
                    }
                }
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        GridCoord best = candidates[0];
        double bestDistSq = impactPos.DistanceSquaredTo(GetCenter(best));

        for (int i = 1; i < candidates.Count; i++)
        {
            GridCoord c = candidates[i];
            double distSq = impactPos.DistanceSquaredTo(GetCenter(c));
            if (distSq < bestDistSq - 1e-6 ||
                (Math.Abs(distSq - bestDistSq) <= 1e-6 &&
                 (c.Row < best.Row || (c.Row == best.Row && c.Col < best.Col))))
            {
                best = c;
                bestDistSq = distSq;
            }
        }

        return best;
    }

    public HashSet<GridCoord> FindAnchoredCells()
    {
        var anchored = new HashSet<GridCoord>();
        var queue = new Queue<GridCoord>();

        int cols = MaxColumns(0);
        for (int col = 0; col < cols; col++)
        {
            var top = new GridCoord(0, col);
            if (_cells.ContainsKey(top) && anchored.Add(top))
            {
                queue.Enqueue(top);
            }
        }

        while (queue.Count > 0)
        {
            GridCoord current = queue.Dequeue();
            foreach (GridCoord next in GetNeighbors(current))
            {
                if (_cells.ContainsKey(next) && anchored.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return anchored;
    }

    public List<GridCoord> FindFloatingCells()
    {
        HashSet<GridCoord> anchored = FindAnchoredCells();
        var floating = new List<GridCoord>();
        foreach (GridCoord coord in _cells.Keys)
        {
            if (!anchored.Contains(coord))
            {
                floating.Add(coord);
            }
        }
        return floating;
    }
}
