namespace PacMan.Simulation;

/// <summary>
/// Catálogo curado de 4 laberintos arcade 28×31 verificados con BFS.
/// </summary>
public static class MazeCatalog
{
    private static readonly Lazy<IReadOnlyList<MazeDefinition>> LazyAll = new(() =>
    [
        BuildClassic(),
        BuildDoubleTunnel(),
        BuildCentralVault(),
        BuildNeonStadium()
    ]);

    public static IReadOnlyList<MazeDefinition> All => LazyAll.Value;

    public static MazeDefinition Classic => All[0];
    public static MazeDefinition DoubleTunnel => All[1];
    public static MazeDefinition CentralVault => All[2];
    public static MazeDefinition NeonStadium => All[3];

    public static MazeDefinition GetById(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (var maze in All)
            {
                if (string.Equals(maze.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return maze;
                }
            }
        }

        return Classic;
    }

    private static MazeDefinition BuildClassic() => Parse(
        id: "classic",
        name: "Clásico 1980",
        subtitle: "Simetría original con un túnel central y esquinas clásicas.",
        rows:
        [
            "############################",
            "#............##............#",
            "#.####.#####.##.#####.####.#",
            "#O####.#####.##.#####.####O#",
            "#.####.#####.##.#####.####.#",
            "#..........................#",
            "#.####.##.########.##.####.#",
            "#.####.##.########.##.####.#",
            "#......##....##....##......#",
            "######.##### ## #####.######",
            "######.##### ## #####.######",
            "######.##    B     ##.######",
            "######.## ###--### ##.######",
            "######.## #HHHHHH# ##.######",
            "TTTTTT.   #H123HH#   .TTTTTT",
            "######.## #HHHHHH# ##.######",
            "######.## ######## ##.######",
            "######.##    F     ##.######",
            "######.## ######## ##.######",
            "#............##............#",
            "#.####.#####.##.#####.####.#",
            "#.####.#####.##.#####.####.#",
            "#O..##.......P .......##..O#",
            "###.##.##.########.##.##.###",
            "###.##.##.########.##.##.###",
            "#......##....##....##......#",
            "#.##########.##.##########.#",
            "#.##########.##.##########.#",
            "#..........................#",
            "#.###.##.####..####.##.###.#",
            "############################"
        ]);

    private static MazeDefinition BuildDoubleTunnel() => Parse(
        id: "double-tunnel",
        name: "Doble Túnel",
        subtitle: "Dos pasajes de teletransporte lateral para fugas arriesgadas.",
        rows:
        [
            "############################",
            "#............##............#",
            "#.####.#####.##.#####.####.#",
            "#O#  #.#   #.##.#   #.#  #O#",
            "#.####.#####.##.#####.####.#",
            "#..........................#",
            "#.####.##.########.##.####.#",
            "TTTTTT.##....##....##.TTTTTT",
            "#......#####.##.#####......#",
            "######.##          ##.######",
            "######.## ######## ##.######",
            "######.##    B     ##.######",
            "######.## ###--### ##.######",
            "######.## #HHHHHH# ##.######",
            "TTTTTT.   #H123HH#   .TTTTTT",
            "######.## #HHHHHH# ##.######",
            "######.## ######## ##.######",
            "######.##    F     ##.######",
            "#......##.########.##......#",
            "#.####.##....##....##.####.#",
            "#.####.#####.##.#####.####.#",
            "#O..##.......P .......##..O#",
            "###.##.##.########.##.##.###",
            "#......##....##....##......#",
            "#.####.#####.##.#####.####.#",
            "#.####.##....##....##.####.#",
            "#...##.##.########.##.##...#",
            "###.##.##.########.##.##.###",
            "#..........................#",
            "#.####.#####.##.#####.####.#",
            "############################"
        ]);

    private static MazeDefinition BuildCentralVault() => Parse(
        id: "central-vault",
        name: "Bóveda Central",
        subtitle: "Pasillos concéntricos cerrados que premian anticipar emboscadas.",
        rows:
        [
            "############################",
            "#O...........##...........O#",
            "#.#####.####.##.####.#####.#",
            "#.#   #.#  #.##.#  #.#   #.#",
            "#.#####.####.##.####.#####.#",
            "#..........................#",
            "#.###.####.######.####.###.#",
            "#.###.####.######.####.###.#",
            "#.....##...##..##...##.....#",
            "#.######.#.##..##.#.######.#",
            "#........#........#........#",
            "#.###.##.    B     .##.###.#",
            "#.###.##. ###--### .##.###.#",
            "#.....##. #HHHHHH# .##.....#",
            "TTTTT.    #H123HH#    .TTTTT",
            "#.....##. #HHHHHH# .##.....#",
            "#.###.##. ######## .##.###.#",
            "#.###.##.    F     .##.###.#",
            "#........#.######.#........#",
            "#.######.#.##..##.#.######.#",
            "#.....##...##..##...##.....#",
            "#.###.####...P ...####.###.#",
            "#.###.####.######.####.###.#",
            "#..........................#",
            "#.####.##.########.##.####.#",
            "#.####.##.########.##.####.#",
            "#O.....##....##....##.....O#",
            "#.######.###.##.###.######.#",
            "#..........................#",
            "#.###.####.######.####.###.#",
            "############################"
        ]);

    private static MazeDefinition BuildNeonStadium() => Parse(
        id: "neon-stadium",
        name: "Estadio Neón",
        subtitle: "Líneas abiertas de alta velocidad con islas tácticas para cortes.",
        rows:
        [
            "############################",
            "#..........................#",
            "#.#####.####.##.####.#####.#",
            "#O#   #......##......#   #O#",
            "#.#####.####.##.####.#####.#",
            "#.......####.##.####.......#",
            "#.#####..............#####.#",
            "#.......##.######.##.......#",
            "#.####..##...##...##..####.#",
            "#......#####.##.#####......#",
            "#.####.##          ##.####.#",
            "#.####.##    B     ##.####.#",
            "#.####.## ###--### ##.####.#",
            "#......## #HHHHHH# ##......#",
            "TTTTT.    #H123HH#    .TTTTT",
            "#......## #HHHHHH# ##......#",
            "#.####.## ######## ##.####.#",
            "#......##    F     ##......#",
            "#.####.## ######## ##.####.#",
            "#......##....##....##......#",
            "#.####.#####.##.#####.####.#",
            "#..O...##....P ....##...O..#",
            "##.###.##.########.##.###.##",
            "#......##..........##......#",
            "#.####.#####.##.#####.####.#",
            "#.####.#####.##.#####.####.#",
            "#...##.......##.......##...#",
            "###.##.#####.##.#####.##.###",
            "#..........................#",
            "#.####.#####.##.#####.####.#",
            "############################"
        ]);

    private static MazeDefinition Parse(string id, string name, string subtitle, string[] rows)
    {
        if (rows.Length != MazeDefinition.StandardHeight)
        {
            throw new InvalidOperationException(
                $"El laberinto '{id}' tiene {rows.Length} filas; se esperaban {MazeDefinition.StandardHeight}.");
        }

        var tiles = new TileKind[MazeDefinition.StandardWidth, MazeDefinition.StandardHeight];
        GridPos? pacMan = null;
        GridPos? doorFirst = null;
        GridPos? blinky = null;
        GridPos? pinky = null;
        GridPos? inky = null;
        GridPos? clyde = null;
        GridPos? fruit = null;
        var tunnelRows = new HashSet<int>();

        for (int r = 0; r < MazeDefinition.StandardHeight; r++)
        {
            string line = rows[r];
            if (line.Length != MazeDefinition.StandardWidth)
            {
                throw new InvalidOperationException(
                    $"El laberinto '{id}', fila {r}, tiene longitud {line.Length}; se esperaban {MazeDefinition.StandardWidth}.");
            }

            for (int c = 0; c < MazeDefinition.StandardWidth; c++)
            {
                char ch = line[c];
                switch (ch)
                {
                    case '#':
                        tiles[c, r] = TileKind.Wall;
                        break;
                    case '.':
                        tiles[c, r] = TileKind.Dot;
                        break;
                    case 'O':
                        tiles[c, r] = TileKind.Energizer;
                        break;
                    case ' ':
                        tiles[c, r] = TileKind.Floor;
                        break;
                    case 'T':
                        tiles[c, r] = TileKind.Tunnel;
                        if (c == 0 || c == MazeDefinition.StandardWidth - 1)
                        {
                            tunnelRows.Add(r);
                        }
                        break;
                    case 'H':
                        tiles[c, r] = TileKind.GhostHouse;
                        break;
                    case '-':
                        tiles[c, r] = TileKind.GhostDoor;
                        doorFirst ??= new GridPos(c, r);
                        break;
                    case 'P':
                        tiles[c, r] = TileKind.Floor;
                        pacMan = new GridPos(c, r);
                        break;
                    case 'B':
                        tiles[c, r] = TileKind.Floor;
                        blinky = new GridPos(c, r);
                        break;
                    case '1':
                        tiles[c, r] = TileKind.GhostHouse;
                        pinky = new GridPos(c, r);
                        break;
                    case '2':
                        tiles[c, r] = TileKind.GhostHouse;
                        inky = new GridPos(c, r);
                        break;
                    case '3':
                        tiles[c, r] = TileKind.GhostHouse;
                        clyde = new GridPos(c, r);
                        break;
                    case 'F':
                        tiles[c, r] = TileKind.Floor;
                        fruit = new GridPos(c, r);
                        break;
                    default:
                        throw new InvalidOperationException(
                            $"Carácter inválido '{ch}' en laberinto '{id}' ({c},{r}).");
                }
            }
        }

        if (pacMan is null || doorFirst is null || blinky is null ||
            pinky is null || inky is null || clyde is null || fruit is null)
        {
            throw new InvalidOperationException(
                $"El laberinto '{id}' no contiene todos los marcadores requeridos (P, -, B, 1, 2, 3, F).");
        }

        var doorTile = doorFirst.Value;
        var exitTile = new GridPos(doorTile.Col, doorTile.Row - 1);
        var houseCenter = pinky.Value;

        return new MazeDefinition(
            id: id,
            name: name,
            subtitle: subtitle,
            tiles: tiles,
            pacManSpawn: pacMan.Value,
            ghostDoorTile: doorTile,
            ghostHouseExitTile: exitTile,
            ghostHouseCenter: houseCenter,
            blinkySpawn: blinky.Value,
            pinkySpawn: pinky.Value,
            inkySpawn: inky.Value,
            clydeSpawn: clyde.Value,
            bonusFruitSpawn: fruit.Value,
            tunnelRows: tunnelRows.OrderBy(x => x).ToList());
    }
}
