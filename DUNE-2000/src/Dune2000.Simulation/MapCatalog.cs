using System;
using System.Collections.Generic;
using System.Linq;

namespace Dune2000.Simulation;

public static class MapCatalog
{
    public static readonly IReadOnlyList<MapDef> Maps = new List<MapDef>
    {
        new("arrakeen_basin", "Cuenca de Arrakeen", "Simetría diagonal con dos mesetas principales y un gran campo de especia central.", 84, 64, 2001, 10, 50, 70, 10, 2, 0),
        new("twin_dunes", "Dunas Gemelas", "Dos cordilleras de dunas dividen el valle este-oeste con vetas al norte y al sur.", 88, 66, 2042, 10, 31, 74, 31, 3, 1),
        new("sietch_tabr", "Meseta de Sietch Tabr", "Pasos estrechos de acantilado ideales para fortificar con torretas y emboscadas.", 90, 68, 2077, 11, 53, 75, 11, 2, 2),
        new("emperor_crater", "Cráter del Emperador", "Gran anillo rocoso con especia riquísima en el núcleo vigilado por Shai-Hulud.", 96, 72, 2099, 11, 57, 81, 11, 3, 3),
        new("shield_wall", "Muralla del Escudo", "Imponente barrera de acantilados al norte con múltiples corredores hacia el centro.", 100, 74, 2113, 12, 58, 84, 12, 3, 4),
        new("carthag_flats", "Llanuras de Carthag", "Arena abierta ideal para guerras acorazadas veloces; cuidado con los gusanos.", 80, 60, 2131, 9, 46, 67, 10, 3, 5),
        new("erg_canyon", "Cañón del Erg", "Tres cañones paralelos con mesetas secundarias de expansión en los flancos.", 92, 68, 2153, 10, 53, 78, 11, 2, 6),
        new("harg_pass", "Paso de Harg", "Dos únicos pasos fortificables separan los valles de especia occidental y oriental.", 86, 64, 2179, 10, 30, 72, 30, 2, 7),
        new("red_chasm", "Abismo Rojo", "Profunda fisura diagonal de acantilados con un tesoro de especia roja en el cruce.", 94, 70, 2203, 11, 55, 79, 11, 3, 0),
        new("southern_sinks", "Fosas del Sur", "Cuencas escalonadas al sur con reservas masivas y poca cobertura rocosa.", 82, 62, 2221, 9, 12, 69, 47, 2, 1),
        new("polar_sink", "Depresión Polar", "Enorme caldera norte-sur con cuatro islas de expansión y alta actividad sísmica.", 104, 76, 2251, 12, 60, 88, 12, 4, 3),
        new("observatory_mesa", "Mesa del Observatorio", "Isla rocosa central elevada que domina el control visual y las rutas de cosecha.", 88, 66, 2273, 10, 51, 74, 11, 2, 4),
        new("bight_of_the_cliff", "Ensenada del Acantilado", "Arco de farallones que encierra una bahía repleta de especia brillante.", 92, 70, 2297, 11, 55, 77, 11, 3, 2),
        new("plastic_basin", "Cuenca Plástica", "Mesetas de roca simétricas perfectas para expansiones rápidas y combate parejo.", 80, 60, 2311, 9, 46, 67, 10, 2, 6),
        new("worm_crossings", "Cruce de Shai-Hulud", "Mar inmenso de dunas abiertas donde los gusanos patrullan el corredor de especia.", 98, 72, 2339, 11, 34, 83, 34, 4, 5),
        new("minor_erg", "Erg Menor", "Calzadas rocosas entrelazadas entre dunas traicioneras y afloramientos de especia.", 84, 62, 2371, 10, 48, 70, 10, 2, 7),
        new("false_wall_west", "Falsa Muralla Oeste", "Frente fortificado al oeste con accesos flanqueables por el desierto oriental.", 96, 70, 2399, 11, 55, 81, 11, 3, 4),
        new("sietch_jacurutu", "Ruinas de Jacurutu", "Anillo de antiguas mesetas olvidadas rodeando depósitos legendarios de melange.", 90, 66, 2417, 10, 51, 76, 11, 3, 3),
        new("coriolis_ridge", "Cresta de Coriolis", "Dos largos corredores azotados por tormentas entre cadenas montañosas paralelas.", 102, 74, 2441, 12, 35, 86, 35, 3, 6),
        new("imperial_basin", "Gran Cuenca Imperial", "Campo de batalla definitivo 104×76 con seis mesetas de expansión y gran reserva central.", 104, 76, 2477, 12, 60, 88, 12, 4, 0)
    };

    public static readonly IReadOnlyDictionary<string, MapDef> MapsById =
        Maps.ToDictionary(m => m.Id);

    public static TileCell[,] GenerateMap(MapDef def, out List<SimVec2> wormPatrolPoints, out List<SimVec2> bloomPoints)
    {
        var rng = new Random(def.Seed);
        var tiles = new TileCell[def.Width, def.Height];
        wormPatrolPoints = new List<SimVec2>();
        bloomPoints = new List<SimVec2>();

        double waveFreqX = 0.16 + ((def.Seed % 7) * 0.015);
        double waveFreqY = 0.18 + ((def.Seed % 5) * 0.018);

        for (int y = 0; y < def.Height; y++)
        {
            for (int x = 0; x < def.Width; x++)
            {
                double wave = Math.Sin((x * waveFreqX) + (def.Seed * 0.11)) * Math.Cos((y * waveFreqY) - (def.Seed * 0.07));
                double detail = (rng.NextDouble() * 0.36) - 0.18;
                tiles[x, y] = new TileCell
                {
                    Terrain = (wave + detail) > 0.36 ? TerrainType.Dunes : TerrainType.Sand,
                    Variation = rng.NextDouble()
                };
            }
        }

        int cx = def.Width / 2;
        int cy = def.Height / 2;
        int qx = def.Width / 4;
        int qy = def.Height / 4;

        switch (def.LayoutStyle)
        {
            case 0: // Diagonal basin & central massive spice field
                PaintRockIsland(tiles, def, cx - 10, qy, 7, 5);
                PaintRockIsland(tiles, def, cx + 10, def.Height - qy, 7, 5);
                PaintRockIsland(tiles, def, cx + 12, qy + 6, 5, 4);
                PaintRockIsland(tiles, def, cx - 12, def.Height - qy - 6, 5, 4);
                PaintCliffLine(tiles, def, qx + 2, cy - 4, cx - 8, cy - 11);
                PaintCliffLine(tiles, def, def.Width - qx - 2, cy + 4, cx + 8, cy + 11);
                PaintSpicePatch(tiles, def, cx, cy, 8.2, true, rng);
                PaintSpicePatch(tiles, def, qx, qy + 4, 5.2, false, rng);
                PaintSpicePatch(tiles, def, def.Width - qx, def.Height - qy - 4, 5.2, false, rng);
                PaintSpicePatch(tiles, def, cx - 16, cy + 10, 4.6, true, rng);
                PaintSpicePatch(tiles, def, cx + 16, cy - 10, 4.6, true, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx, cy), new SimVec2(qx + 6, qy + 8),
                    new SimVec2(def.Width - qx - 6, def.Height - qy - 8),
                    new SimVec2(cx + 8, cy + 14), new SimVec2(cx - 8, cy - 14)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx, cy), new SimVec2(cx - 14, cy + 12), new SimVec2(cx + 14, cy - 12), new SimVec2(qx + 5, qy + 4) });
                break;

            case 1: // East-West twin dune ridges
                for (int y = 8; y < def.Height - 8; y++)
                {
                    if (Math.Abs(y - cy) <= 5) continue;
                    SetTerrainSafe(tiles, def, cx - 5, y, TerrainType.Dunes);
                    SetTerrainSafe(tiles, def, cx - 4, y, TerrainType.Dunes);
                    SetTerrainSafe(tiles, def, cx + 4, y, TerrainType.Dunes);
                    SetTerrainSafe(tiles, def, cx + 5, y, TerrainType.Dunes);
                }
                PaintCliffLine(tiles, def, cx - 1, 10, cx + 1, cy - 8);
                PaintCliffLine(tiles, def, cx - 1, cy + 8, cx + 1, def.Height - 10);
                PaintRockIsland(tiles, def, qx + 4, qy, 6, 4);
                PaintRockIsland(tiles, def, def.Width - qx - 4, def.Height - qy, 6, 4);
                PaintRockIsland(tiles, def, qx + 4, def.Height - qy, 5, 4);
                PaintRockIsland(tiles, def, def.Width - qx - 4, qy, 5, 4);
                PaintSpicePatch(tiles, def, cx, 10, 7.0, true, rng);
                PaintSpicePatch(tiles, def, cx, def.Height - 10, 7.0, true, rng);
                PaintSpicePatch(tiles, def, qx + 6, cy - 11, 4.8, false, rng);
                PaintSpicePatch(tiles, def, def.Width - qx - 6, cy + 11, 4.8, false, rng);
                PaintSpicePatch(tiles, def, cx, cy, 4.5, true, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx, 11), new SimVec2(cx, cy), new SimVec2(cx, def.Height - 11),
                    new SimVec2(qx + 10, cy), new SimVec2(def.Width - qx - 10, cy)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx, 10), new SimVec2(cx, def.Height - 10), new SimVec2(cx - 12, cy), new SimVec2(cx + 12, cy) });
                break;

            case 2: // Cliff chokepoints / crescent mesas
                PaintRockIsland(tiles, def, cx, cy, 7, 5);
                PaintRockIsland(tiles, def, qx + 3, qy + 2, 6, 4);
                PaintRockIsland(tiles, def, def.Width - qx - 3, def.Height - qy - 2, 6, 4);
                PaintCliffLine(tiles, def, qx + 4, 10, qx + 4, cy + 4);
                PaintCliffLine(tiles, def, qx + 4, cy + 4, cx - 10, cy + 4);
                PaintCliffLine(tiles, def, def.Width - qx - 4, def.Height - 10, def.Width - qx - 4, cy - 4);
                PaintCliffLine(tiles, def, def.Width - qx - 4, cy - 4, cx + 10, cy - 4);
                PaintSpicePatch(tiles, def, cx - 12, qy + 2, 6.8, true, rng);
                PaintSpicePatch(tiles, def, cx + 12, def.Height - qy - 2, 6.8, true, rng);
                PaintSpicePatch(tiles, def, cx, def.Height - 11, 5.5, false, rng);
                PaintSpicePatch(tiles, def, cx, 11, 5.5, false, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx - 11, qy + 4), new SimVec2(cx + 11, def.Height - qy - 4),
                    new SimVec2(cx - 8, def.Height - 11), new SimVec2(cx + 8, 11)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx - 12, qy + 2), new SimVec2(cx + 12, def.Height - qy - 2), new SimVec2(cx, 12) });
                break;

            case 3: // Volcanic crater ring
                double craterR = Math.Min(def.Width, def.Height) * 0.28;
                for (int y = 0; y < def.Height; y++)
                {
                    for (int x = 0; x < def.Width; x++)
                    {
                        double dx = (x - cx) * 0.88;
                        double dy = y - cy;
                        double d = Math.Sqrt((dx * dx) + (dy * dy));
                        if (d >= craterR - 1.2 && d <= craterR + 1.2)
                        {
                            if (Math.Abs(x - cx) <= 4 || Math.Abs(y - cy) <= 4)
                                tiles[x, y].Terrain = TerrainType.Dunes;
                            else
                                tiles[x, y].Terrain = TerrainType.Cliff;
                        }
                        else if (d > craterR + 1.2 && d <= craterR + 3.4 && rng.NextDouble() > 0.42)
                        {
                            tiles[x, y].Terrain = TerrainType.Rock;
                        }
                    }
                }
                PaintRockIsland(tiles, def, qx - 1, qy + 3, 6, 4);
                PaintRockIsland(tiles, def, def.Width - qx + 1, def.Height - qy - 3, 6, 4);
                PaintSpicePatch(tiles, def, cx, cy, craterR * 0.56, true, rng);
                PaintSpicePatch(tiles, def, qx + 4, cy + 4, 4.8, false, rng);
                PaintSpicePatch(tiles, def, def.Width - qx - 4, cy - 4, 4.8, false, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx, cy), new SimVec2(cx - 7, cy + 5),
                    new SimVec2(cx + 7, cy - 5), new SimVec2(cx + 6, cy + 7)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx, cy), new SimVec2(cx - 8, cy - 6), new SimVec2(cx + 8, cy + 6) });
                break;

            case 4: // Shield Wall / fortified north-west barrier & central mesa
                PaintCliffLine(tiles, def, 14, qy + 2, def.Width - 18, qy + 2);
                for (int k = 0; k < 4; k++)
                {
                    int gapX = 20 + (k * ((def.Width - 40) / 3));
                    ClearCorridor(tiles, def, gapX, qy + 2, 4, 5);
                }
                PaintRockIsland(tiles, def, cx, cy + 2, 8, 5);
                PaintRockIsland(tiles, def, qx + 2, def.Height - qy + 1, 6, 4);
                PaintRockIsland(tiles, def, def.Width - qx - 2, qy - 5, 6, 4);
                PaintSpicePatch(tiles, def, cx - 14, cy + 4, 6.4, true, rng);
                PaintSpicePatch(tiles, def, cx + 14, cy - 2, 6.4, true, rng);
                PaintSpicePatch(tiles, def, cx, def.Height - 10, 6.0, false, rng);
                PaintSpicePatch(tiles, def, cx, 8, 5.2, false, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx - 14, cy + 5), new SimVec2(cx + 14, cy + 8),
                    new SimVec2(cx, def.Height - 12), new SimVec2(qx + 8, cy + 10)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx - 14, cy + 4), new SimVec2(cx + 14, cy - 2), new SimVec2(cx, def.Height - 11) });
                break;

            case 5: // Open dune sea — huge armored battles & active sandworms
                PaintRockIsland(tiles, def, cx, cy, 5, 4);
                PaintRockIsland(tiles, def, qx + 2, qy, 5, 4);
                PaintRockIsland(tiles, def, def.Width - qx - 2, def.Height - qy, 5, 4);
                PaintRockIsland(tiles, def, qx + 2, def.Height - qy, 5, 4);
                PaintRockIsland(tiles, def, def.Width - qx - 2, qy, 5, 4);
                PaintSpicePatch(tiles, def, cx, cy - 10, 7.2, true, rng);
                PaintSpicePatch(tiles, def, cx, cy + 10, 7.2, true, rng);
                PaintSpicePatch(tiles, def, cx - 16, cy, 6.2, true, rng);
                PaintSpicePatch(tiles, def, cx + 16, cy, 6.2, true, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx - 15, cy), new SimVec2(cx, cy - 12),
                    new SimVec2(cx + 15, cy), new SimVec2(cx, cy + 12)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx, cy - 10), new SimVec2(cx, cy + 10), new SimVec2(cx - 16, cy), new SimVec2(cx + 16, cy) });
                break;

            case 6: // Parallel canyons
                int lane1 = cy - 12;
                int lane2 = cy + 12;
                PaintCliffLine(tiles, def, 18, lane1, def.Width - 18, lane1);
                PaintCliffLine(tiles, def, 18, lane2, def.Width - 18, lane2);
                ClearCorridor(tiles, def, cx, lane1, 5, 4);
                ClearCorridor(tiles, def, cx, lane2, 5, 4);
                ClearCorridor(tiles, def, qx + 6, lane1, 4, 4);
                ClearCorridor(tiles, def, def.Width - qx - 6, lane2, 4, 4);
                PaintRockIsland(tiles, def, cx - 12, cy, 6, 4);
                PaintRockIsland(tiles, def, cx + 12, cy, 6, 4);
                PaintSpicePatch(tiles, def, cx, cy, 7.5, true, rng);
                PaintSpicePatch(tiles, def, cx, 7, 5.5, false, rng);
                PaintSpicePatch(tiles, def, cx, def.Height - 7, 5.5, false, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx, cy), new SimVec2(cx - 16, 7),
                    new SimVec2(cx + 16, def.Height - 7), new SimVec2(cx, cy + 6)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx, cy), new SimVec2(cx, 7), new SimVec2(cx, def.Height - 7) });
                break;

            default: // Twin narrow passes / braided rock causeways
                PaintCliffLine(tiles, def, cx - 2, 3, cx - 2, def.Height - 4);
                PaintCliffLine(tiles, def, cx + 2, 3, cx + 2, def.Height - 4);
                ClearCorridor(tiles, def, cx, qy, 6, 5);
                ClearCorridor(tiles, def, cx, cy, 6, 5);
                ClearCorridor(tiles, def, cx, def.Height - qy, 6, 5);
                PaintRockIsland(tiles, def, qx + 3, cy, 6, 5);
                PaintRockIsland(tiles, def, def.Width - qx - 3, cy, 6, 5);
                PaintSpicePatch(tiles, def, cx - 12, qy, 6.2, true, rng);
                PaintSpicePatch(tiles, def, cx + 12, def.Height - qy, 6.2, true, rng);
                PaintSpicePatch(tiles, def, cx - 12, def.Height - qy, 5.2, false, rng);
                PaintSpicePatch(tiles, def, cx + 12, qy, 5.2, false, rng);
                wormPatrolPoints.AddRange(new[]
                {
                    new SimVec2(cx - 12, qy + 3), new SimVec2(cx + 12, def.Height - qy - 3),
                    new SimVec2(cx - 12, def.Height - qy), new SimVec2(cx + 12, qy)
                });
                bloomPoints.AddRange(new[] { new SimVec2(cx - 12, qy), new SimVec2(cx + 12, def.Height - qy), new SimVec2(cx, cy) });
                break;
        }

        // Guarantee large, clean rock plateaus for both bases + expansion room
        PaintRockPlateau(tiles, def, def.PlayerSpawnX + 2, def.PlayerSpawnY + 2, 9, 7);
        PaintRockPlateau(tiles, def, def.EnemySpawnX - 1, def.EnemySpawnY + 2, 9, 7);

        // Guarantee nearby reachable spice fields for player & enemy
        int pSpiceX = Math.Clamp(def.PlayerSpawnX + (def.PlayerSpawnX < cx ? 12 : -12), 6, def.Width - 7);
        int pSpiceY = Math.Clamp(def.PlayerSpawnY + (def.PlayerSpawnY > cy ? -6 : 6), 6, def.Height - 7);
        int eSpiceX = Math.Clamp(def.EnemySpawnX + (def.EnemySpawnX < cx ? 12 : -12), 6, def.Width - 7);
        int eSpiceY = Math.Clamp(def.EnemySpawnY + (def.EnemySpawnY > cy ? -6 : 6), 6, def.Height - 7);
        PaintSpicePatch(tiles, def, pSpiceX, pSpiceY, 4.4, true, rng);
        PaintSpicePatch(tiles, def, eSpiceX, eSpiceY, 4.4, true, rng);

        // Extra secondary spice pockets for macro play on large maps
        for (int i = 0; i < 4; i++)
        {
            int sx = rng.Next(10, def.Width - 10);
            int sy = rng.Next(10, def.Height - 10);
            if (Math.Abs(sx - def.PlayerSpawnX) < 10 && Math.Abs(sy - def.PlayerSpawnY) < 10) continue;
            if (Math.Abs(sx - def.EnemySpawnX) < 10 && Math.Abs(sy - def.EnemySpawnY) < 10) continue;
            PaintSpicePatch(tiles, def, sx, sy, 3.6 + (rng.NextDouble() * 1.4), i % 2 == 0, rng);
        }

        return tiles;
    }

    private static void ClearCorridor(TileCell[,] tiles, MapDef def, int centerX, int centerY, int rx, int ry)
    {
        for (int y = centerY - ry; y <= centerY + ry; y++)
        {
            for (int x = centerX - rx; x <= centerX + rx; x++)
            {
                if (x < 0 || y < 0 || x >= def.Width || y >= def.Height) continue;
                if (tiles[x, y].Terrain == TerrainType.Cliff)
                {
                    tiles[x, y].Terrain = TerrainType.Dunes;
                }
            }
        }
    }

    private static void PaintRockPlateau(TileCell[,] tiles, MapDef def, int centerX, int centerY, int rx, int ry)
    {
        for (int y = centerY - ry; y <= centerY + ry; y++)
        {
            for (int x = centerX - rx; x <= centerX + rx; x++)
            {
                if (x < 0 || y < 0 || x >= def.Width || y >= def.Height) continue;
                double nx = (x - centerX) / (double)(rx + 0.35);
                double ny = (y - centerY) / (double)(ry + 0.35);
                if ((nx * nx) + (ny * ny) <= 1.05)
                {
                    tiles[x, y].Terrain = TerrainType.Rock;
                    tiles[x, y].SpiceAmount = 0;
                }
            }
        }
    }

    private static void PaintRockIsland(TileCell[,] tiles, MapDef def, int centerX, int centerY, int rx, int ry) =>
        PaintRockPlateau(tiles, def, centerX, centerY, rx, ry);

    private static void PaintCliffLine(TileCell[,] tiles, MapDef def, int x0, int y0, int x1, int y1)
    {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        if (steps == 0)
        {
            SetTerrainSafe(tiles, def, x0, y0, TerrainType.Cliff);
            return;
        }

        for (int i = 0; i <= steps; i++)
        {
            double t = i / (double)steps;
            int x = (int)Math.Round(x0 + ((x1 - x0) * t));
            int y = (int)Math.Round(y0 + ((y1 - y0) * t));
            SetTerrainSafe(tiles, def, x, y, TerrainType.Cliff);
            SetTerrainSafe(tiles, def, x, Math.Clamp(y + 1, 0, def.Height - 1), TerrainType.Cliff);
        }
    }

    private static void PaintSpicePatch(TileCell[,] tiles, MapDef def, int centerX, int centerY, double radius, bool richCore, Random rng)
    {
        int r = (int)Math.Ceiling(radius + 1);
        for (int y = centerY - r; y <= centerY + r; y++)
        {
            for (int x = centerX - r; x <= centerX + r; x++)
            {
                if (x < 0 || y < 0 || x >= def.Width || y >= def.Height) continue;
                var cell = tiles[x, y];
                if (cell.Terrain is TerrainType.Rock or TerrainType.Cliff or TerrainType.Concrete) continue;
                double dist = Math.Sqrt(((x - centerX) * (x - centerX)) + ((y - centerY) * (y - centerY)));
                double jitter = (rng.NextDouble() * 0.9) - 0.3;
                if (dist + jitter <= radius)
                {
                    if (richCore && dist <= radius * 0.52)
                    {
                        cell.Terrain = TerrainType.SpiceRich;
                        cell.SpiceAmount = 260;
                    }
                    else
                    {
                        cell.Terrain = TerrainType.SpiceLight;
                        cell.SpiceAmount = Math.Max(cell.SpiceAmount, 140);
                    }
                }
            }
        }
    }

    private static void SetTerrainSafe(TileCell[,] tiles, MapDef def, int x, int y, TerrainType terrain)
    {
        if (x < 0 || y < 0 || x >= def.Width || y >= def.Height) return;
        tiles[x, y].Terrain = terrain;
        tiles[x, y].SpiceAmount = 0;
    }
}
