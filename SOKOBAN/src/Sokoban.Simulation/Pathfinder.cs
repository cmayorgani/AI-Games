namespace Sokoban.Simulation;

public static class Pathfinder
{
    public static IReadOnlyList<Direction>? FindPlayerPath(SokobanBoard board, GridPos target)
    {
        if (board.Player == target)
        {
            return Array.Empty<Direction>();
        }

        if (!board.IsWalkableBase(target) || board.HasBox(target))
        {
            return null;
        }

        var queue = new Queue<GridPos>();
        var cameFrom = new Dictionary<GridPos, (GridPos Prev, Direction Dir)>();
        var visited = new HashSet<GridPos> { board.Player };
        queue.Enqueue(board.Player);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var dir in DirectionExtensions.All)
            {
                var next = cur.Move(dir);
                if (!board.IsWalkableBase(next) || board.HasBox(next) || !visited.Add(next))
                {
                    continue;
                }

                cameFrom[next] = (cur, dir);
                if (next == target)
                {
                    return ReconstructPath(cameFrom, board.Player, target);
                }

                queue.Enqueue(next);
            }
        }

        return null;
    }

    private static IReadOnlyList<Direction> ReconstructPath(
        Dictionary<GridPos, (GridPos Prev, Direction Dir)> cameFrom,
        GridPos start,
        GridPos target)
    {
        var path = new List<Direction>();
        var cur = target;
        while (cur != start)
        {
            var (prev, dir) = cameFrom[cur];
            path.Add(dir);
            cur = prev;
        }
        path.Reverse();
        return path;
    }
}
