using System;
using System.Collections.Generic;
using Godot;
using RailDispatch.Simulation;

namespace RailDispatch.GodotUi;

/// <summary>
/// Generates and caches a crisp procedural topographic terrain ImageTexture per (networkId, paletteId).
/// Renders elevation contour rings, shaded mountain ridges, rivers with shorelines & shimmer,
/// subtle city footprints, and forest speckles — switching to a clean minimal grid in High Contrast.
/// </summary>
public sealed class RailVisuals
{
    private const int TexW = 1024;
    private const int TexH = 576;

    private readonly Dictionary<string, ImageTexture> _cache = new();

    public ImageTexture GetTerrainTexture(NetworkDefinition network, GamePalette palette)
    {
        string key = $"{network.Id}:{palette.Id}";
        if (_cache.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var tex = BuildTerrainTexture(network, palette);
        _cache[key] = tex;
        return tex;
    }

    private static ImageTexture BuildTerrainTexture(NetworkDefinition net, GamePalette p)
    {
        var img = Image.CreateEmpty(TexW, TexH, false, Image.Format.Rgba8);
        double sx = TexW / net.WorldWidth;
        double sy = TexH / net.WorldHeight;

        var terrain = net.Terrain;
        int seedHash = net.Id.GetHashCode(StringComparison.Ordinal);
        bool hc = p.IsHighContrast;

        for (int py = 0; py < TexH; py++)
        {
            double wy = (py + 0.5) / sy;
            for (int px = 0; px < TexW; px++)
            {
                double wx = (px + 0.5) / sx;

                // Subtle deterministic elevation wave for cartographic contour bands
                double elev = 0.0;
                if (!hc)
                {
                    elev = 0.18 * Math.Sin(wx * 0.0046 + seedHash * 0.0001) * Math.Cos(wy * 0.0052)
                         + 0.12 * Math.Sin((wx + wy) * 0.0034 + 1.2)
                         + 0.07 * Math.Cos((wx - wy * 1.3) * 0.0071);
                }

                // Add mountain ridge elevation fields
                double ridgeMax = 0.0;
                foreach (var r in terrain.Ridges)
                {
                    double dx = wx - r.Center.X;
                    double dy = wy - r.Center.Y;
                    double ca = Math.Cos(-r.AngleRad);
                    double sa = Math.Sin(-r.AngleRad);
                    double lx = (dx * ca - dy * sa) / Math.Max(10.0, r.RadiusX);
                    double ly = (dx * sa + dy * ca) / Math.Max(10.0, r.RadiusY);
                    double d2 = lx * lx + ly * ly;
                    if (d2 < 1.35)
                    {
                        double h = Math.Max(0.0, 1.0 - d2 / 1.35) * r.Elevation;
                        if (h > ridgeMax) ridgeMax = h;
                    }
                }

                elev += ridgeMax * 1.15;

                Color c = p.TerrainBase;
                if (hc)
                {
                    // Clean high-contrast grid & crisp ridge silhouettes
                    if (px % 64 == 0 || py % 64 == 0)
                    {
                        c = p.TerrainBase.Lerp(p.GridLine, 0.25f);
                    }
                    if (ridgeMax > 0.20)
                    {
                        c = p.RidgeRock;
                        if (ridgeMax > 0.62) c = p.RidgeSnow.Darkened(0.35f);
                    }
                    else if (ridgeMax > 0.13)
                    {
                        c = p.RidgeSnow;
                    }
                }
                else
                {
                    // Topographic contour shading
                    if (elev > 0.12 && elev <= 0.28) c = p.TerrainBase.Lerp(p.TerrainContour, 0.65f);
                    else if (elev > 0.28 && elev <= 0.44) c = p.TerrainContour;
                    else if (elev > 0.44) c = p.TerrainHigh;

                    // Crisp subtle contour lines
                    double band = Math.Abs((elev * 7.0) - Math.Round(elev * 7.0));
                    if (band < 0.045 && elev > 0.06)
                    {
                        c = c.Darkened(0.09f);
                    }

                    // Mountain ridge rocky shading with directional sun highlight (NW -> SE)
                    if (ridgeMax > 0.16)
                    {
                        double tRock = Math.Clamp((ridgeMax - 0.16) / 0.55, 0.0, 1.0);
                        c = c.Lerp(p.RidgeRock, (float)(tRock * 0.85));
                        if (ridgeMax > 0.58)
                        {
                            double tSnow = Math.Clamp((ridgeMax - 0.58) / 0.35, 0.0, 1.0);
                            c = c.Lerp(p.RidgeSnow, (float)(tSnow * 0.65));
                        }
                    }

                    // City footprints around stations (subtle street blocks)
                    foreach (var city in terrain.Cities)
                    {
                        double d = Math.Sqrt((wx - city.Center.X) * (wx - city.Center.X) + (wy - city.Center.Y) * (wy - city.Center.Y));
                        if (d < city.Radius)
                        {
                            double fade = 1.0 - (d / city.Radius);
                            int gx = ((int)wx) % 14;
                            int gy = ((int)wy) % 14;
                            bool isBlock = gx >= 2 && gx <= 11 && gy >= 2 && gy <= 11;
                            if (isBlock && fade > 0.15)
                            {
                                c = c.Lerp(p.CityBlock, (float)(fade * 0.48));
                            }
                            else
                            {
                                c = c.Lerp(p.TerrainContour, (float)(fade * 0.25));
                            }
                        }
                    }

                    // Forest speckle hint
                    foreach (var forest in terrain.Forests)
                    {
                        double d = Math.Sqrt((wx - forest.Center.X) * (wx - forest.Center.X) + (wy - forest.Center.Y) * (wy - forest.Center.Y));
                        if (d < forest.Radius)
                        {
                            int h = Hash2D(px / 3, py / 3, forest.Seed);
                            double prob = (1.0 - d / forest.Radius) * 0.45;
                            if ((h & 255) / 255.0 < prob)
                            {
                                c = c.Lerp(p.ForestDot, 0.52f);
                            }
                        }
                    }

                    // Subtle dispatch grid
                    if (px % 64 == 0 || py % 64 == 0)
                    {
                        c = c.Lerp(p.GridLine, p.GridLine.A);
                    }
                }

                // Rivers (drawn cleanly on top of terrain)
                double minRiverRatio = 10.0;
                foreach (var river in terrain.Rivers)
                {
                    double d = DistanceToPolyline(wx, wy, river.Points);
                    double ratio = d / Math.Max(8.0, river.Width * 0.5);
                    if (ratio < minRiverRatio) minRiverRatio = ratio;
                }

                if (minRiverRatio < 1.28)
                {
                    if (hc)
                    {
                        if (minRiverRatio < 0.92) c = p.RiverDeep;
                        else if (minRiverRatio < 1.08) c = p.RiverEdge;
                    }
                    else
                    {
                        if (minRiverRatio < 0.72)
                        {
                            c = p.RiverDeep;
                            // Subtle specular water ripple lines
                            double ripple = Math.Sin(wy * 0.22 + wx * 0.08);
                            if (ripple > 0.88 && ((px + py) % 7 == 0))
                            {
                                c = c.Lerp(p.RiverHighlight, 0.40f);
                            }
                        }
                        else if (minRiverRatio < 1.0)
                        {
                            c = p.RiverDeep.Lerp(p.RiverEdge, (float)((minRiverRatio - 0.72) / 0.28));
                        }
                        else
                        {
                            double shoreT = 1.0 - (minRiverRatio - 1.0) / 0.28;
                            c = c.Lerp(p.RiverEdge.Lightened(0.20f), (float)(shoreT * 0.35));
                        }
                    }
                }

                img.SetPixel(px, py, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static double DistanceToPolyline(double x, double y, List<Vec2> pts)
    {
        if (pts.Count == 0) return 9999.0;
        if (pts.Count == 1)
        {
            double dx = x - pts[0].X;
            double dy = y - pts[0].Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        double best = double.MaxValue;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            double ax = pts[i].X, ay = pts[i].Y;
            double bx = pts[i + 1].X, by = pts[i + 1].Y;
            double abx = bx - ax, aby = by - ay;
            double len2 = abx * abx + aby * aby;
            double t = len2 > 1e-6 ? Math.Clamp(((x - ax) * abx + (y - ay) * aby) / len2, 0.0, 1.0) : 0.0;
            double cx = ax + abx * t;
            double cy = ay + aby * t;
            double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            if (d < best) best = d;
        }
        return best;
    }

    private static int Hash2D(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            return h ^ (h >> 16);
        }
    }
}
