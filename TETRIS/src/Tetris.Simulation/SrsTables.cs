namespace Tetris.Simulation;

/// <summary>
/// Tablas oficiales Super Rotation System (SRS) convertidas a coordenadas de grilla
/// con eje Y hacia abajo (Row aumenta hacia abajo).
/// </summary>
public static class SrsTables
{
    private static readonly GridPos[][] ShapeI =
    {
        new[] { new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1), new GridPos(3, 1) },
        new[] { new GridPos(2, 0), new GridPos(2, 1), new GridPos(2, 2), new GridPos(2, 3) },
        new[] { new GridPos(0, 2), new GridPos(1, 2), new GridPos(2, 2), new GridPos(3, 2) },
        new[] { new GridPos(1, 0), new GridPos(1, 1), new GridPos(1, 2), new GridPos(1, 3) }
    };

    private static readonly GridPos[][] ShapeO =
    {
        new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(1, 1), new GridPos(2, 1) }
    };

    private static readonly GridPos[][] ShapeT =
    {
        new[] { new GridPos(1, 0), new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(1, 0), new GridPos(1, 1), new GridPos(2, 1), new GridPos(1, 2) },
        new[] { new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1), new GridPos(1, 2) },
        new[] { new GridPos(1, 0), new GridPos(0, 1), new GridPos(1, 1), new GridPos(1, 2) }
    };

    private static readonly GridPos[][] ShapeS =
    {
        new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(0, 1), new GridPos(1, 1) },
        new[] { new GridPos(1, 0), new GridPos(1, 1), new GridPos(2, 1), new GridPos(2, 2) },
        new[] { new GridPos(1, 1), new GridPos(2, 1), new GridPos(0, 2), new GridPos(1, 2) },
        new[] { new GridPos(0, 0), new GridPos(0, 1), new GridPos(1, 1), new GridPos(1, 2) }
    };

    private static readonly GridPos[][] ShapeZ =
    {
        new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(2, 0), new GridPos(1, 1), new GridPos(2, 1), new GridPos(1, 2) },
        new[] { new GridPos(0, 1), new GridPos(1, 1), new GridPos(1, 2), new GridPos(2, 2) },
        new[] { new GridPos(1, 0), new GridPos(0, 1), new GridPos(1, 1), new GridPos(0, 2) }
    };

    private static readonly GridPos[][] ShapeJ =
    {
        new[] { new GridPos(0, 0), new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(1, 1), new GridPos(1, 2) },
        new[] { new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1), new GridPos(2, 2) },
        new[] { new GridPos(1, 0), new GridPos(1, 1), new GridPos(0, 2), new GridPos(1, 2) }
    };

    private static readonly GridPos[][] ShapeL =
    {
        new[] { new GridPos(2, 0), new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1) },
        new[] { new GridPos(1, 0), new GridPos(1, 1), new GridPos(1, 2), new GridPos(2, 2) },
        new[] { new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1), new GridPos(0, 2) },
        new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(1, 1), new GridPos(1, 2) }
    };

    private static readonly Dictionary<(int From, int To), GridPos[]> KicksJlstz = new()
    {
        [(0, 1)] = new[] { new GridPos(0, 0), new GridPos(-1, 0), new GridPos(-1, -1), new GridPos(0, 2), new GridPos(-1, 2) },
        [(1, 0)] = new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(1, 1), new GridPos(0, -2), new GridPos(1, -2) },
        [(1, 2)] = new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(1, 1), new GridPos(0, -2), new GridPos(1, -2) },
        [(2, 1)] = new[] { new GridPos(0, 0), new GridPos(-1, 0), new GridPos(-1, -1), new GridPos(0, 2), new GridPos(-1, 2) },
        [(2, 3)] = new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(1, -1), new GridPos(0, 2), new GridPos(1, 2) },
        [(3, 2)] = new[] { new GridPos(0, 0), new GridPos(-1, 0), new GridPos(-1, 1), new GridPos(0, -2), new GridPos(-1, -2) },
        [(3, 0)] = new[] { new GridPos(0, 0), new GridPos(-1, 0), new GridPos(-1, 1), new GridPos(0, -2), new GridPos(-1, -2) },
        [(0, 3)] = new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(1, -1), new GridPos(0, 2), new GridPos(1, 2) }
    };

    private static readonly Dictionary<(int From, int To), GridPos[]> KicksI = new()
    {
        [(0, 1)] = new[] { new GridPos(0, 0), new GridPos(-2, 0), new GridPos(1, 0), new GridPos(-2, 1), new GridPos(1, -2) },
        [(1, 0)] = new[] { new GridPos(0, 0), new GridPos(2, 0), new GridPos(-1, 0), new GridPos(2, -1), new GridPos(-1, 2) },
        [(1, 2)] = new[] { new GridPos(0, 0), new GridPos(-1, 0), new GridPos(2, 0), new GridPos(-1, -2), new GridPos(2, 1) },
        [(2, 1)] = new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(-2, 0), new GridPos(1, 2), new GridPos(-2, -1) },
        [(2, 3)] = new[] { new GridPos(0, 0), new GridPos(2, 0), new GridPos(-1, 0), new GridPos(2, -1), new GridPos(-1, 2) },
        [(3, 2)] = new[] { new GridPos(0, 0), new GridPos(-2, 0), new GridPos(1, 0), new GridPos(-2, 1), new GridPos(1, -2) },
        [(3, 0)] = new[] { new GridPos(0, 0), new GridPos(1, 0), new GridPos(-2, 0), new GridPos(1, 2), new GridPos(-2, -1) },
        [(0, 3)] = new[] { new GridPos(0, 0), new GridPos(-1, 0), new GridPos(2, 0), new GridPos(-1, -2), new GridPos(2, 1) }
    };

    private static readonly GridPos[] IdentityKick = { new(0, 0) };

    public static GridPos[] GetCells(TetrominoType type, int rotation)
    {
        int r = ((rotation % 4) + 4) % 4;
        return type switch
        {
            TetrominoType.I => ShapeI[r],
            TetrominoType.O => ShapeO[r],
            TetrominoType.T => ShapeT[r],
            TetrominoType.S => ShapeS[r],
            TetrominoType.Z => ShapeZ[r],
            TetrominoType.J => ShapeJ[r],
            TetrominoType.L => ShapeL[r],
            _ => ShapeT[r]
        };
    }

    public static GridPos[] GetWallKicks(TetrominoType type, int fromRotation, int toRotation)
    {
        int from = ((fromRotation % 4) + 4) % 4;
        int to = ((toRotation % 4) + 4) % 4;
        if (type == TetrominoType.O || from == to)
        {
            return IdentityKick;
        }

        var table = type == TetrominoType.I ? KicksI : KicksJlstz;
        return table.TryGetValue((from, to), out var kicks) ? kicks : IdentityKick;
    }
}
