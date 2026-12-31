namespace PacMan.Simulation;

/// <summary>
/// Inteligencia artificial clásica de fantasmas de Pac-Man 1980.
/// Fuente única de verdad compartida entre simulación, pruebas y overlay visual.
/// </summary>
public static class GhostAi
{
    public const double ClydeRetreatDistance = 8.0;

    /// <summary>
    /// Esquina de dispersión (Scatter) para cada fantasma.
    /// </summary>
    public static GridPos GetScatterCorner(GhostId ghostId, MazeDefinition maze) => ghostId switch
    {
        GhostId.Blinky => new GridPos(maze.Width - 3, 0),
        GhostId.Pinky => new GridPos(2, 0),
        GhostId.Inky => new GridPos(maze.Width - 1, maze.Height - 1),
        GhostId.Clyde => new GridPos(0, maze.Height - 1),
        _ => new GridPos(0, 0)
    };

    /// <summary>
    /// Calcula la casilla objetivo actual de un fantasma según su personalidad y modo.
    /// </summary>
    public static GridPos ComputeTargetTile(
        GhostState ghost,
        GridPos playerPos,
        Direction playerDir,
        GridPos blinkyPos,
        GlobalGhostMode globalMode,
        MazeDefinition maze) =>
        ComputeTargetTile(
            ghost.Id,
            ghost.Pos,
            ghost.Mode,
            playerPos,
            playerDir,
            blinkyPos,
            globalMode,
            maze,
            ghost.IsCruiseElroy);

    /// <summary>
    /// Sobrecarga pura para pruebas unitarias y cálculo directo de objetivos.
    /// </summary>
    public static GridPos ComputeTargetTile(
        GhostId ghostId,
        GridPos ghostPos,
        GhostMode ghostMode,
        GridPos playerPos,
        Direction playerDir,
        GridPos blinkyPos,
        GlobalGhostMode globalMode,
        MazeDefinition maze,
        bool isCruiseElroy = false)
    {
        switch (ghostMode)
        {
            case GhostMode.Eaten:
                return maze.GhostDoorTile;
            case GhostMode.ExitingHouse:
                return maze.GhostHouseExitTile;
            case GhostMode.InHouse:
                return maze.GhostHouseCenter;
            case GhostMode.Frightened:
                return ghostPos;
        }

        // Cruise Elroy fuerza a Blinky a seguir persiguiendo incluso durante Scatter global.
        bool effectiveChase = ghostMode == GhostMode.Chase ||
                              (ghostId == GhostId.Blinky && isCruiseElroy) ||
                              (ghostMode != GhostMode.Scatter && globalMode == GlobalGhostMode.Chase);

        if (globalMode == GlobalGhostMode.Scatter && !(ghostId == GhostId.Blinky && isCruiseElroy))
        {
            if (ghostMode == GhostMode.Scatter)
            {
                return GetScatterCorner(ghostId, maze);
            }
        }

        if (!effectiveChase)
        {
            return GetScatterCorner(ghostId, maze);
        }

        return ghostId switch
        {
            // Blinky (Rojo): apunta directamente a la casilla de Pac-Man.
            GhostId.Blinky => playerPos,

            // Pinky (Rosa): embosca 4 casillas delante de la dirección de Pac-Man.
            GhostId.Pinky => playerPos.Offset(playerDir, 4),

            // Inky (Cian): pivote 2 casillas delante de Pac-Man; duplica el vector desde Blinky.
            GhostId.Inky => ComputeInkyTarget(playerPos, playerDir, blinkyPos),

            // Clyde (Naranja): persigue si está a > 8 casillas; huye a la esquina inferior izquierda si <= 8.
            GhostId.Clyde => ghostPos.EuclideanDistanceTo(playerPos) > ClydeRetreatDistance
                ? playerPos
                : GetScatterCorner(GhostId.Clyde, maze),

            _ => playerPos
        };
    }

    public static GridPos ComputeInkyTarget(GridPos playerPos, Direction playerDir, GridPos blinkyPos)
    {
        GridPos pivot = playerPos.Offset(playerDir, 2);
        int targetCol = 2 * pivot.Col - blinkyPos.Col;
        int targetRow = 2 * pivot.Row - blinkyPos.Row;
        return new GridPos(targetCol, targetRow);
    }

    /// <summary>
    /// Elige la siguiente dirección legal con look-ahead de 1 casilla,
    /// regla anti-reversión y desempate clásico Up → Left → Down → Right.
    /// </summary>
    public static Direction ChooseDirection(
        GhostState ghost,
        GridPos targetTile,
        MazeDefinition maze,
        Random rng,
        bool allowReverse = false)
    {
        var reverseDir = ghost.Dir.Opposite();
        var candidates = new List<(Direction Dir, GridPos NextPos)>(4);

        foreach (var dir in DirectionExtensions.TieBreakOrder)
        {
            if (!allowReverse && dir == reverseDir)
            {
                continue;
            }

            var (dc, dr) = dir.Delta();
            int nextCol = ghost.Pos.Col + dc;
            int nextRow = ghost.Pos.Row + dr;

            if (!maze.IsWalkableForGhost(nextCol, nextRow, ghost.Mode))
            {
                continue;
            }

            int wrappedCol = maze.WrapCol(nextCol);
            candidates.Add((dir, new GridPos(wrappedCol, nextRow)));
        }

        // Seguridad en callejones sin salida: permitir reversa si no hay otra salida.
        if (candidates.Count == 0)
        {
            var (dc, dr) = reverseDir.Delta();
            int nextCol = ghost.Pos.Col + dc;
            int nextRow = ghost.Pos.Row + dr;
            if (maze.IsWalkableForGhost(nextCol, nextRow, ghost.Mode))
            {
                return reverseDir;
            }

            return ghost.Dir;
        }

        if (ghost.Mode == GhostMode.Frightened)
        {
            return candidates[rng.Next(candidates.Count)].Dir;
        }

        Direction bestDir = candidates[0].Dir;
        double bestDistSq = candidates[0].NextPos.SquaredDistanceTo(targetTile);

        for (int i = 1; i < candidates.Count; i++)
        {
            double distSq = candidates[i].NextPos.SquaredDistanceTo(targetTile);
            // Estricto '<' conserva el orden de desempate Up → Left → Down → Right.
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestDir = candidates[i].Dir;
            }
        }

        return bestDir;
    }

    public static string GetGhostDescriptionSpanish(GhostId id) => id switch
    {
        GhostId.Blinky => "Blinky (Rojo): perseguidor implacable; apunta directo a Pac-Man y activa Cruise Elroy con pocas bolas.",
        GhostId.Pinky => "Pinky (Rosa): emboscador; apunta 4 casillas delante de la dirección de Pac-Man.",
        GhostId.Inky => "Inky (Cian): táctico impredecible; usa un pivote 2 casillas delante y duplica el vector desde Blinky.",
        GhostId.Clyde => "Clyde (Naranja): tímido; persigue si está a > 8 casillas y huye a la esquina inferior izquierda si <= 8.",
        _ => ""
    };
}
