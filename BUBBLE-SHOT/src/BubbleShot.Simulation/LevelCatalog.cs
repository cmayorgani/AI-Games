using System;
using System.Collections.Generic;

namespace BubbleShot.Simulation;

public sealed record BubbleLevelDefinition(
    int Number,
    string Name,
    string Chapter,
    int CeilingDropShots,
    IReadOnlyList<string> Rows);

public static class LevelCatalog
{
    public static int TotalLevels => Levels.Count;

    private static readonly IReadOnlyList<BubbleLevelDefinition> Levels = new List<BubbleLevelDefinition>
    {
        // Capítulo 1: Academia del Cañón (1-5) — 3 a 4 colores
        new(1, "Primer Destello", "Academia del Cañón", 8, new[]
        {
            "RRSSRRSS",
            "RRSSERR",
            "..EEEE..",
            "...AA.."
        }),
        new(2, "Arco Gemelo", "Academia del Cañón", 8, new[]
        {
            "RRAASSAA",
            "R.A.E.R",
            "EE..AAEE",
            "E...A.E"
        }),
        new(3, "Péndulo Real", "Academia del Cañón", 8, new[]
        {
            "SSEEAAEE",
            "SS.E.AA",
            "..RRRR..",
            "...RR.."
        }),
        new(4, "Escaleras de Luz", "Academia del Cañón", 8, new[]
        {
            "RRSSAAEE",
            "RRSSAAE",
            "SSAAEE..",
            "SSAAE.."
        }),
        new(5, "Pirámide Inicial", "Academia del Cañón", 8, new[]
        {
            "AARRRRSS",
            "AARRSS.",
            ".EEEEAA.",
            "..EEAA.",
            "...RR..."
        }),

        // Capítulo 2: Maestría de Rebotes (6-10) — 4 a 5 colores, huecos y primeros muros
        new(6, "Corredor de Rebote", "Maestría de Rebotes", 7, new[]
        {
            "MMRRSSMM",
            "M.RRSS.",
            ".AAEEAA.",
            ".AE..EA",
            "..SSSS.."
        }),
        new(7, "Puente de Cristal", "Maestría de Rebotes", 7, new[]
        {
            "XXRRSSXX",
            "RRAAEE.",
            "RRAASSAA",
            "..MMMM.",
            "...EE..."
        }),
        new(8, "Llave Lateral", "Maestría de Rebotes", 7, new[]
        {
            "SSAAMMAA",
            "SS.MM.E",
            ".RREERR.",
            "..XXAA."
        }),
        new(9, "Bóveda Colgante", "Maestría de Rebotes", 7, new[]
        {
            "EERRAAEE",
            "E.RRAA.",
            "MM.XX.MM",
            "MM.SS.M",
            "..AAAA.."
        }),
        new(10, "Bastión de Piedra", "Maestría de Rebotes", 7, new[]
        {
            "RRXXXXRR",
            "RRSAAER",
            "MMSSEEMM",
            "MM.XX.M",
            "..AARR..",
            "...SS.."
        }),

        // Capítulo 3: Fortaleza de Piedra (11-15) — 5 a 6 colores
        new(11, "Columnas Gemelas", "Fortaleza de Piedra", 7, new[]
        {
            "CCRRAASS",
            "CXRRAAX",
            "MMEEMMAA",
            ".X.SS.X",
            "..CCRR.."
        }),
        new(12, "Reloj de Arena", "Fortaleza de Piedra", 7, new[]
        {
            "RRSSMMCC",
            "AASSMM.",
            "..XXEE..",
            "..CCRR.",
            ".SSAAMM."
        }),
        new(13, "Muralla Escalonada", "Fortaleza de Piedra", 6, new[]
        {
            "CCXXEEAA",
            "MM.RR.S",
            "SSCCMMRR",
            ".AAXXE.",
            "..SSSS.."
        }),
        new(14, "Camino del Eco", "Fortaleza de Piedra", 6, new[]
        {
            "EECCMMAA",
            "E.RR.S.",
            "XXSSCCXX",
            "AA.EE.M",
            ".MMRRAA."
        }),
        new(15, "Ciudadela Hex", "Fortaleza de Piedra", 6, new[]
        {
            "RRAASSCC",
            "X.MM.EX",
            "CCSSMMAA",
            ".RREEC.",
            "..XXMM..",
            "...SS.."
        }),

        // Capítulo 4: Gran Maestro (16-20) — 6 colores y fortalezas complejas
        new(16, "Catedral Prismática", "Gran Maestro", 6, new[]
        {
            "RRSSAAMM",
            "CCEE.RR",
            "XXAASSXX",
            "MMCC.EE",
            ".RRMMSS.",
            "..AAEE."
        }),
        new(17, "Cerradura Imperial", "Gran Maestro", 6, new[]
        {
            "CCMMSSRR",
            "XXAAEXX",
            "EE.RR.CC",
            "MM.SS.A",
            ".RRCCMM.",
            "..AAXX."
        }),
        new(18, "Tormenta de Avalanchas", "Gran Maestro", 6, new[]
        {
            "SSAACCEE",
            "MM.RR.M",
            "RRXEE.SS",
            "AA.MM.C",
            ".EECCRR.",
            "..AASS."
        }),
        new(19, "Laberinto del Fénix", "Gran Maestro", 6, new[]
        {
            "XXMMRRXX",
            "CSSAAEC",
            "AARREEMM",
            "X.CC.SX",
            ".MMSSRR.",
            "..EECA."
        }),
        new(20, "La Corona Final", "Gran Maestro", 6, new[]
        {
            "RRCCSSMM",
            "AXEEMXA",
            "MMRRCCSS",
            "XXAAAAX",
            ".EECCMM.",
            "..RRSS.",
            "...EE..."
        })
    };

    public static BubbleLevelDefinition GetLevel(int levelNumber)
    {
        int clamped = Math.Clamp(levelNumber, 1, Levels.Count);
        return Levels[clamped - 1];
    }

    public static IReadOnlyList<BubbleLevelDefinition> GetAll() => Levels;

    public static BubbleCell? ParseSymbol(char symbol) => symbol switch
    {
        'R' => new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal),
        'S' => new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal),
        'E' => new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal),
        'A' => new BubbleCell(BubbleColor.Amber, BubbleKind.Normal),
        'M' => new BubbleCell(BubbleColor.Amethyst, BubbleKind.Normal),
        'C' => new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal),
        'X' => new BubbleCell(BubbleColor.Amber, BubbleKind.Stone),
        '.' or ' ' => null,
        _ => throw new FormatException($"Símbolo desconocido en LevelCatalog: '{symbol}'")
    };

    public static void PopulateGrid(HexGrid grid, BubbleLevelDefinition level)
    {
        grid.Clear(topRowParity: 0);
        for (int row = 0; row < level.Rows.Count; row++)
        {
            string line = level.Rows[row];
            int maxCols = grid.MaxColumns(row);
            for (int col = 0; col < Math.Min(line.Length, maxCols); col++)
            {
                BubbleCell? cell = ParseSymbol(line[col]);
                if (cell.HasValue)
                {
                    grid.SetCell(new GridCoord(row, col), cell.Value);
                }
            }
        }
    }
}
