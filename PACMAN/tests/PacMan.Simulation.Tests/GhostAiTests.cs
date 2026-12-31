namespace PacMan.Simulation.Tests;

public class GhostAiTests
{
    private static MazeDefinition Maze => MazeCatalog.Classic;

    [Fact]
    public void BlinkyTargetsPacManExactTileInChase()
    {
        var playerPos = new GridPos(10, 19);
        var target = GhostAi.ComputeTargetTile(
            GhostId.Blinky, new GridPos(14, 11), GhostMode.Chase,
            playerPos, Direction.Right, new GridPos(14, 11),
            GlobalGhostMode.Chase, Maze);

        Assert.Equal(playerPos, target);
    }

    [Fact]
    public void BlinkyCruiseElroyOverridesGlobalScatter()
    {
        var playerPos = new GridPos(12, 22);
        var normalScatterTarget = GhostAi.ComputeTargetTile(
            GhostId.Blinky, new GridPos(14, 11), GhostMode.Scatter,
            playerPos, Direction.Left, new GridPos(14, 11),
            GlobalGhostMode.Scatter, Maze, isCruiseElroy: false);

        var elroyTarget = GhostAi.ComputeTargetTile(
            GhostId.Blinky, new GridPos(14, 11), GhostMode.Scatter,
            playerPos, Direction.Left, new GridPos(14, 11),
            GlobalGhostMode.Scatter, Maze, isCruiseElroy: true);

        Assert.Equal(GhostAi.GetScatterCorner(GhostId.Blinky, Maze), normalScatterTarget);
        Assert.Equal(playerPos, elroyTarget);
    }

    [Theory]
    [InlineData(Direction.Up, 10, 11)]
    [InlineData(Direction.Down, 10, 19)]
    [InlineData(Direction.Left, 6, 15)]
    [InlineData(Direction.Right, 14, 15)]
    public void PinkyTargetsFourTilesAheadOfPacMan(Direction dir, int expectedCol, int expectedRow)
    {
        var playerPos = new GridPos(10, 15);
        var target = GhostAi.ComputeTargetTile(
            GhostId.Pinky, new GridPos(1, 1), GhostMode.Chase,
            playerPos, dir, new GridPos(14, 11),
            GlobalGhostMode.Chase, Maze);

        Assert.Equal(new GridPos(expectedCol, expectedRow), target);
    }

    [Fact]
    public void InkyComputesDoubleVectorFromBlinkyThroughTwoTilePivot()
    {
        var playerPos = new GridPos(10, 15);
        var blinkyPos = new GridPos(8, 12);
        // Pivot 2 casillas a la derecha de Pac-Man = (12, 15)
        // Vector Blinky -> Pivot = (+4, +3) => target = (16, 18)
        var target = GhostAi.ComputeTargetTile(
            GhostId.Inky, new GridPos(1, 1), GhostMode.Chase,
            playerPos, Direction.Right, blinkyPos,
            GlobalGhostMode.Chase, Maze);

        Assert.Equal(new GridPos(16, 18), target);
    }

    [Fact]
    public void ClydeChasesWhenFarAndRetreatsWhenWithinEightTiles()
    {
        var playerPos = new GridPos(10, 15);

        // Distancia = 10 > 8 -> persigue a Pac-Man
        var farTarget = GhostAi.ComputeTargetTile(
            GhostId.Clyde, new GridPos(20, 15), GhostMode.Chase,
            playerPos, Direction.Left, new GridPos(14, 11),
            GlobalGhostMode.Chase, Maze);
        Assert.Equal(playerPos, farTarget);

        // Distancia = exactamente 8 <= 8 -> huye a esquina inferior izquierda (0, 30)
        var exactTarget = GhostAi.ComputeTargetTile(
            GhostId.Clyde, new GridPos(18, 15), GhostMode.Chase,
            playerPos, Direction.Left, new GridPos(14, 11),
            GlobalGhostMode.Chase, Maze);
        Assert.Equal(new GridPos(0, 30), exactTarget);
    }

    [Fact]
    public void AntiReversalRulePreventsImmediateReverseEvenIfTargetIsBehind()
    {
        var ghost = new GhostState
        {
            Id = GhostId.Blinky,
            Pos = new GridPos(14, 5), // Pasillo horizontal en fila 5
            Dir = Direction.Right,
            Mode = GhostMode.Chase
        };

        // El objetivo está directamente detrás (izquierda), pero no se permite reversa.
        var chosen = GhostAi.ChooseDirection(ghost, new GridPos(1, 5), Maze, new Random(1), allowReverse: false);
        Assert.NotEqual(Direction.Left, chosen);
    }

    [Fact]
    public void TieBreakOrderPrefersUpOverLeftDownRight()
    {
        // En (6, 5) se puede ir Up (6,4), Left (5,5), Down (6,6), Right (7,5).
        // Con el mismo objetivo (6, 5) la distancia a los 4 vecinos es 1.0 exacta.
        // Excluyendo reversa (Left -> Right), debe elegir Up por orden clásico Up → Left → Down → Right.
        var ghost = new GhostState
        {
            Id = GhostId.Blinky,
            Pos = new GridPos(6, 5),
            Dir = Direction.Left,
            Mode = GhostMode.Chase
        };

        var chosen = GhostAi.ChooseDirection(ghost, new GridPos(6, 5), Maze, new Random(42), allowReverse: false);
        Assert.Equal(Direction.Up, chosen);
    }
}
