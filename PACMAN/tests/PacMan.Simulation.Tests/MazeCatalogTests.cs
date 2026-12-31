namespace PacMan.Simulation.Tests;

public class MazeCatalogTests
{
    public static IEnumerable<object[]> AllMazes =>
        MazeCatalog.All.Select(m => new object[] { m.Id });

    [Fact]
    public void CatalogContainsFourDistinctMazes()
    {
        Assert.Equal(4, MazeCatalog.All.Count);
        var ids = MazeCatalog.All.Select(m => m.Id).Distinct().ToList();
        Assert.Equal(4, ids.Count);
        Assert.Contains("classic", ids);
        Assert.Contains("double-tunnel", ids);
        Assert.Contains("central-vault", ids);
        Assert.Contains("neon-stadium", ids);
    }

    [Theory]
    [MemberData(nameof(AllMazes))]
    public void MazeHasExactArcadeDimensionsAndRequiredFeatures(string mazeId)
    {
        var maze = MazeCatalog.GetById(mazeId);
        Assert.Equal(28, maze.Width);
        Assert.Equal(31, maze.Height);
        Assert.Equal(4, maze.TotalEnergizers);
        Assert.True(maze.TotalDots >= 100, $"Maze '{mazeId}' has too few dots: {maze.TotalDots}");
        Assert.NotEmpty(maze.TunnelRows);

        foreach (int row in maze.TunnelRows)
        {
            Assert.True(maze.IsTunnelRowOpenAtEdge(row),
                $"Maze '{mazeId}' tunnel row {row} must be open at col 0 and col 27.");
        }

        Assert.Equal(TileKind.GhostDoor, maze.GetTile(maze.GhostDoorTile));
        Assert.True(maze.IsWalkableForPlayer(maze.PacManSpawn.Col, maze.PacManSpawn.Row));
        Assert.True(maze.IsWalkableForPlayer(maze.BonusFruitSpawn.Col, maze.BonusFruitSpawn.Row));
        Assert.True(maze.IsWalkableForGhost(maze.BlinkySpawn.Col, maze.BlinkySpawn.Row, GhostMode.Scatter));
        Assert.Equal(TileKind.GhostHouse, maze.GetTile(maze.PinkySpawn));
        Assert.Equal(TileKind.GhostHouse, maze.GetTile(maze.InkySpawn));
        Assert.Equal(TileKind.GhostHouse, maze.GetTile(maze.ClydeSpawn));
    }

    [Theory]
    [MemberData(nameof(AllMazes))]
    public void AllDotsEnergizersAndSpawnsAreReachableFromPacManSpawn(string mazeId)
    {
        var maze = MazeCatalog.GetById(mazeId);
        var visited = new HashSet<GridPos>();
        var queue = new Queue<GridPos>();

        queue.Enqueue(maze.PacManSpawn);
        visited.Add(maze.PacManSpawn);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var dir in DirectionExtensions.TieBreakOrder)
            {
                var (dc, dr) = dir.Delta();
                int nextCol = cur.Col + dc;
                int nextRow = cur.Row + dr;
                if (!maze.IsWalkableForPlayer(nextCol, nextRow))
                {
                    continue;
                }

                var next = new GridPos(maze.WrapCol(nextCol), nextRow);
                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        var unreachable = new List<string>();
        for (int r = 0; r < maze.Height; r++)
        {
            for (int c = 0; c < maze.Width; c++)
            {
                var tile = maze.Tiles[c, r];
                if (tile is TileKind.Dot or TileKind.Energizer)
                {
                    if (!visited.Contains(new GridPos(c, r)))
                    {
                        unreachable.Add($"({c},{r})={tile}");
                    }
                }
            }
        }

        Assert.True(unreachable.Count == 0,
            $"Maze '{mazeId}' has unreachable pellets: {string.Join(", ", unreachable)}");
        Assert.Contains(maze.BonusFruitSpawn, visited);
        Assert.Contains(maze.BlinkySpawn, visited);
    }

    [Theory]
    [MemberData(nameof(AllMazes))]
    public void GhostsInsideHouseCanReachExit(string mazeId)
    {
        var maze = MazeCatalog.GetById(mazeId);
        var visited = new HashSet<GridPos>();
        var queue = new Queue<GridPos>();

        queue.Enqueue(maze.PinkySpawn);
        visited.Add(maze.PinkySpawn);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            foreach (var dir in DirectionExtensions.TieBreakOrder)
            {
                var (dc, dr) = dir.Delta();
                int nextCol = cur.Col + dc;
                int nextRow = cur.Row + dr;
                if (!maze.IsWalkableForGhost(nextCol, nextRow, GhostMode.ExitingHouse))
                {
                    continue;
                }

                var next = new GridPos(maze.WrapCol(nextCol), nextRow);
                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        Assert.Contains(maze.GhostDoorTile, visited);
        Assert.Contains(maze.GhostHouseExitTile, visited);
    }
}
