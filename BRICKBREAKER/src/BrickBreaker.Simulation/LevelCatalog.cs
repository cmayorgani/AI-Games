namespace BrickBreaker.Simulation;

/// <summary>
/// Catálogo de 20 niveles arcade únicos sobre grilla de 14×10.
/// Los niveles 10 y 20 son fortalezas blindadas destacadas.
///
/// Leyenda de patrones ASCII:
///   '.' = vacío
///   '#' = Standard (1 HP)
///   '2' = Armored (2 HP)
///   '3' = Armored (3 HP)
///   'X' = Indestructible (acero con remaches)
///   'E' = Explosive (reacción en cadena 3×3)
///   'P' = PowerBrick (suelta cápsula garantizada)
/// </summary>
public static class LevelCatalog
{
    public const int GridCols = 14;
    public const int GridRows = 10;
    public const int TotalLevels = 20;

    private static readonly IReadOnlyList<LevelDef> _levels = BuildAllLevels();

    public static IReadOnlyList<LevelDef> All => _levels;

    public static LevelDef GetLevel(int number)
    {
        int clamped = Math.Clamp(number, 1, TotalLevels);
        return _levels[clamped - 1];
    }

    private static IReadOnlyList<LevelDef> BuildAllLevels()
    {
        return new List<LevelDef>(TotalLevels)
        {
            Parse(1, "Muro Clásico", "Bandas arcade para dominar el rebote por zonas y los combos.",
                "..............",
                ".############.",
                ".############.",
                ".##P######P##.",
                ".############.",
                ".#####EE#####.",
                ".############.",
                "..............",
                "..............",
                ".............."),

            Parse(2, "Pirámide del Alba", "Pirámide escalonada con núcleo explosivo y flancos de cápsula.",
                "..............",
                "......PP......",
                ".....####.....",
                "....##EE##....",
                "...###22###...",
                "..####22####..",
                ".#####P######.",
                "###........###",
                "..............",
                ".............."),

            Parse(3, "Doble Torreta", "Dos torres simétricas custodiando un corredor de energía.",
                "..............",
                ".####....####.",
                ".#22#....#22#.",
                ".#PP#.##.#PP#.",
                ".#22#.EE.#22#.",
                ".####.##.####.",
                "..##..22..##..",
                "..##......##..",
                "..............",
                ".............."),

            Parse(4, "Diamante de Neón", "Rombo blindado que oculta una cámara de detonación.",
                "..............",
                "......22......",
                ".....2##2.....",
                "....2#EE#2....",
                "...2#P##P#2...",
                "....2#EE#2....",
                ".....2##2.....",
                "......22......",
                "..............",
                ".............."),

            Parse(5, "Pasillos Blindados", "Portales de acero protegen cámaras de ladrillos reforzados.",
                "..............",
                "XX..222222..XX",
                "...#P####P#...",
                "..##2#EE#2##..",
                "..X##2222##X..",
                "..##P####P##..",
                "...########...",
                "..XX..##..XX..",
                "..............",
                ".............."),

            Parse(6, "Cadena Volcánica", "Diagonales explosivas para detonaciones masivas en cadena.",
                "..............",
                ".E###....###E.",
                "..E###P.###E..",
                "...E##22##E...",
                "....E#22#E....",
                "...#E####E#...",
                "..##PE##EP##..",
                ".####.##.####.",
                "..............",
                ".............."),

            Parse(7, "Ajedrez Arcade", "Tablero alternado de ladrillos estándar y blindados.",
                "..............",
                ".2#2#2#2#2#2#.",
                ".#2#2#P2#2#2#.",
                ".2#2#2#2#2#2#.",
                ".#2#E#2#2#E#2.",
                ".2#2#P#2#P#2#.",
                ".#2#2#2#2#2#2.",
                "..............",
                "..............",
                ".............."),

            Parse(8, "Corazón de Cristal", "Silueta clásica con corazón explosivo y cápsulas gemelas.",
                "..............",
                "..###....###..",
                ".#222#..#222#.",
                ".#2P2####2P2#.",
                ".#222#EE#222#.",
                "..#22####22#..",
                "...#22##22#...",
                "....#2##2#....",
                ".....#PP#.....",
                ".............."),

            Parse(9, "Búnkeres Gemelos", "Dos refugios con muros de acero y acceso lateral.",
                "..............",
                ".XXXXXXXXXXXX.",
                ".X22P#..#P22X.",
                ".X2E2#..#2E2X.",
                ".X####..####X.",
                "..X..####..X..",
                "...###PP###...",
                "..22######22..",
                "..............",
                ".............."),

            Parse(10, "Fortaleza de Hierro", "FORTALEZA DESTACADA: muralla de acero, ciudadela 3 HP y depósitos explosivos.",
                "X..X.XXXX.X..X",
                "X333X3PP3X333X",
                "X3E32333323E3X",
                "X33332EE23333X",
                ".X3223333223X.",
                "..X2P2332P2X..",
                "..2222##2222..",
                "...X..22..X...",
                "..............",
                ".............."),

            Parse(11, "Laberinto de Cristal", "Corredores estrechos con deflectores de titanio.",
                "..............",
                ".222222222222.",
                ".2..XX..XX..2.",
                ".2.P##EE##P.2.",
                ".2.X.####.X.2.",
                ".2.##P##P##.2.",
                ".2..22..22..2.",
                ".X..######..X.",
                "..............",
                ".............."),

            Parse(12, "Oleada Sinusoidal", "Curvas fluidas que premian los ángulos de 65 grados.",
                "..............",
                "###........###",
                "22###P..P###22",
                ".22##E22E##22.",
                "..222####222..",
                "...##P22P##...",
                "####..EE..####",
                "22..######..22",
                "..............",
                ".............."),

            Parse(13, "Cruz del Reactor", "Una cruz explosiva encapsulada en blindaje triple.",
                "..............",
                ".....2EE2.....",
                ".....2332.....",
                ".22223PP32222.",
                ".E3333EE3333E.",
                ".22223PP32222.",
                ".....2332.....",
                ".....2EE2.....",
                "..............",
                ".............."),

            Parse(14, "Espiral Cósmica", "Capas concéntricas que envuelven un núcleo de poder.",
                "..............",
                ".333333333333.",
                ".3..........3.",
                ".3.22222222.3.",
                ".3.2..PE..2.3.",
                ".3.2..EP..2.3.",
                ".3.2222P222.3.",
                ".3...####...3.",
                ".###.2222.###.",
                ".............."),

            Parse(15, "Columnas de Titanio", "Pilares verticales coronados por acero e infiltrados por pólvora.",
                "..............",
                ".X.3.X.3.X.3..",
                ".2.E.2.P.2.E..",
                ".2.3.2.3.2.3..",
                ".P.2.E.2.E.2..",
                ".3.2.3.2.3.2..",
                ".2.P.2.3.2.P..",
                ".#.#.#.#.#.#..",
                "..............",
                ".............."),

            Parse(16, "Puente Colgante", "Arcos suspendidos sobre pilares indestructibles.",
                "..............",
                "222222PP222222",
                "2E##223322##E2",
                ".X..2####2..X.",
                ".X.P.2EE2.P.X.",
                ".X...####...X.",
                "..###2222###..",
                "..............",
                "..............",
                ".............."),

            Parse(17, "Colmena Explosiva", "Celdas blindadas alrededor de cinco focos explosivos.",
                "..............",
                "..22..22..22..",
                ".2E2.2E2.2E2..",
                "..22..22..22..",
                "....2P22P2....",
                "...23E22E32...",
                "..22..22..22..",
                ".33##P##P##33.",
                "..............",
                ".............."),

            Parse(18, "Cañón de Asalto", "Embudos blindados que lanzan la bola al corazón del muro.",
                "..............",
                "X33333PP33333X",
                ".X2222EE2222X.",
                "..X23333332X..",
                "...X2PEEP2X...",
                "....#2332#....",
                "...##2##2##...",
                "..22#P##P#22..",
                "..............",
                ".............."),

            Parse(19, "Escudo Solar", "Anillos de armadura rodeando un reactor incandescente.",
                "..............",
                "....333333....",
                "..3322PP2233..",
                ".3222E33E2223.",
                ".32P3EEEE3P23.",
                ".3222E33E2223.",
                "..3322PP2233..",
                "....333333....",
                "..............",
                ".............."),

            Parse(20, "Ciudadela Suprema", "FORTALEZA FINAL: bastiones de acero, triple blindaje y cámaras explosivas.",
                "XX.33.XX.33.XX",
                "X33P33XX33P33X",
                "X3E33333333E3X",
                "X3332E33E2333X",
                ".X3223PP3223X.",
                ".X3E323323E3X.",
                "..X233##332X..",
                "..332P##P233..",
                "...X.3333.X...",
                "..............")
        };
    }

    private static LevelDef Parse(int number, string name, string description, params string[] rows)
    {
        if (rows.Length != GridRows)
        {
            throw new InvalidOperationException($"Nivel {number} debe tener exactamente {GridRows} filas.");
        }

        var bricks = new List<BrickDef>();
        for (int r = 0; r < GridRows; r++)
        {
            string line = rows[r];
            if (line.Length != GridCols)
            {
                throw new InvalidOperationException($"Nivel {number}, fila {r} debe tener {GridCols} columnas.");
            }

            for (int c = 0; c < GridCols; c++)
            {
                char ch = line[c];
                switch (ch)
                {
                    case '.':
                        break;
                    case '#':
                        bricks.Add(new BrickDef(c, r, BrickKind.Standard, 1));
                        break;
                    case '2':
                        bricks.Add(new BrickDef(c, r, BrickKind.Armored, 2));
                        break;
                    case '3':
                        bricks.Add(new BrickDef(c, r, BrickKind.Armored, 3));
                        break;
                    case 'X':
                        bricks.Add(new BrickDef(c, r, BrickKind.Indestructible, int.MaxValue));
                        break;
                    case 'E':
                        bricks.Add(new BrickDef(c, r, BrickKind.Explosive, 1));
                        break;
                    case 'P':
                        bricks.Add(new BrickDef(c, r, BrickKind.PowerBrick, 1));
                        break;
                    default:
                        throw new InvalidOperationException($"Símbolo desconocido '{ch}' en nivel {number} ({c},{r}).");
                }
            }
        }

        if (number % 5 == 0)
        {
            int bossHp = number switch
            {
                5 => 8,
                10 => 10,
                15 => 11,
                _ => 12
            };
            (int prefCol, int prefRow) = number switch
            {
                5 => (6, 4),
                10 => (6, 4),
                15 => (7, 3),
                _ => (6, 5)
            };

            int bossIdx = bricks.FindIndex(b => b.Col == prefCol && b.Row == prefRow && b.Kind == BrickKind.Armored);
            if (bossIdx < 0)
            {
                bossIdx = bricks
                    .Select((b, idx) => (b, idx))
                    .Where(x => x.b.Kind == BrickKind.Armored)
                    .OrderBy(x => Math.Abs(x.b.Col - prefCol) + Math.Abs(x.b.Row - prefRow))
                    .Select(x => x.idx)
                    .DefaultIfEmpty(-1)
                    .First();
            }

            if (bossIdx >= 0)
            {
                bricks[bossIdx] = bricks[bossIdx] with { MaxHp = bossHp, IsBoss = true };
            }
        }

        return new LevelDef(number, name, description, GridCols, GridRows, bricks);
    }
}
