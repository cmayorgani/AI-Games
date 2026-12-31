namespace Sokoban.Simulation;

/// <summary>
/// Detects static (reverse-pull BFS) and dynamic (freeze) Sokoban deadlocks.
/// </summary>
public static class DeadlockAnalyzer
{
    public static HashSet<GridPos> ComputeStaticDeadlockSquares(SokobanBoard board)
    {
        // Reverse-pull BFS starting from all goals (ignoring boxes).
        // A box at pos B could have been pushed to pos C from B if player could stand at B.Move(oppDir).
        var reachable = new HashSet<GridPos>();
        var queue = new Queue<GridPos>();

        foreach (var goal in board.Goals)
        {
            if (board.IsWalkableBase(goal) && reachable.Add(goal))
            {
                queue.Enqueue(goal);
            }
        }

        while (queue.Count > 0)
        {
            var boxNow = queue.Dequeue();
            foreach (var pullDir in DirectionExtensions.All)
            {
                // Reverse of pushing in direction opposite to pullDir:
                // box was at prevBox, player stood at prevPlayer = prevBox.Move(pullDir)
                var prevBox = boxNow.Move(pullDir);
                var prevPlayer = prevBox.Move(pullDir);
                if (board.IsWalkableBase(prevBox) &&
                    board.IsWalkableBase(prevPlayer) &&
                    reachable.Add(prevBox))
                {
                    queue.Enqueue(prevBox);
                }
            }
        }

        var deadlocks = new HashSet<GridPos>();
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var pos = new GridPos(x, y);
                if (board.IsWalkableBase(pos) && !reachable.Contains(pos))
                {
                    deadlocks.Add(pos);
                }
            }
        }

        return deadlocks;
    }

    public static IReadOnlyList<DeadlockInfo> AnalyzeBoard(
        SokobanBoard board,
        IReadOnlySet<GridPos> staticDeadlocks)
    {
        var result = new List<DeadlockInfo>();
        var reported = new HashSet<GridPos>();

        // 1. Static corner / wall-line deadlocks (box outside goal on unreachable square)
        foreach (var box in board.Boxes)
        {
            if (!board.IsGoal(box) && staticDeadlocks.Contains(box))
            {
                reported.Add(box);
                result.Add(new DeadlockInfo(
                    box,
                    DeadlockKind.StaticCornerOrWall,
                    "Caja bloqueada en esquina o pared sin meta"));
            }
        }

        // 2. Dynamic freeze deadlocks (box stuck both horizontally and vertically against walls/frozen boxes)
        foreach (var box in board.Boxes)
        {
            if (board.IsGoal(box) || reported.Contains(box))
            {
                continue;
            }

            if (IsFrozen(board, box, new HashSet<GridPos>()))
            {
                reported.Add(box);
                result.Add(new DeadlockInfo(
                    box,
                    DeadlockKind.DynamicFreeze,
                    "Bloqueo mutuo de cajas contra muros"));
            }
        }

        result.Sort(static (a, b) => a.Box.Y != b.Box.Y ? a.Box.Y.CompareTo(b.Box.Y) : a.Box.X.CompareTo(b.Box.X));
        return result;
    }

    private static bool IsFrozen(SokobanBoard board, GridPos box, HashSet<GridPos> visiting)
    {
        if (!visiting.Add(box))
        {
            // Mutual recursion between adjacent boxes means neither can break free along that axis.
            return true;
        }

        bool horizontalBlocked = IsAxisBlocked(board, box, Direction.Left, Direction.Right, visiting);
        bool verticalBlocked = IsAxisBlocked(board, box, Direction.Up, Direction.Down, visiting);
        visiting.Remove(box);
        return horizontalBlocked && verticalBlocked;
    }

    private static bool IsAxisBlocked(
        SokobanBoard board,
        GridPos box,
        Direction negDir,
        Direction posDir,
        HashSet<GridPos> visiting)
    {
        var neg = box.Move(negDir);
        var pos = box.Move(posDir);

        // Walls on either side immediately freeze movement along this axis.
        if (board.IsWall(neg) || board.IsWall(pos))
        {
            return true;
        }

        // Adjacent box on either side freezes this axis if that adjacent box is itself frozen.
        if (board.HasBox(neg) && IsFrozen(board, neg, visiting))
        {
            return true;
        }
        if (board.HasBox(pos) && IsFrozen(board, pos, visiting))
        {
            return true;
        }

        return false;
    }
}
