using System;
using System.Collections.Generic;
using Godot;
using MiniMetro.Simulation;
using SimGeometry2D = MiniMetro.Simulation.Geometry2D;

namespace MiniMetro.GodotUi;

public static class MetroVisuals
{
    private const int TexWidth = 1280;
    private const int TexHeight = 720;
    private static readonly Dictionary<string, ImageTexture> Cache = new();

    private static readonly (float Ox, float Oy)[] SubSamples =
    {
        (0.25f, 0.25f),
        (0.75f, 0.25f),
        (0.25f, 0.75f),
        (0.75f, 0.75f)
    };

    public static ImageTexture GetBackdropTexture(CityMapDef city, GamePalette palette)
    {
        string key = $"{city.Id}|{palette.Id}";
        if (Cache.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var img = Image.CreateEmpty(TexWidth, TexHeight, false, Image.Format.Rgba8);
        float scaleX = CityCatalog.WorldWidth / TexWidth;
        float scaleY = CityCatalog.WorldHeight / TexHeight;

        var mapBg = palette.MapBg;
        var waterFill = palette.WaterFill;
        var waterDeep = palette.WaterDeep;
        var waterShore = palette.WaterShore;
        var grid = palette.GridLine;
        var waters = city.WaterRivers;

        // Pre-pass: coarse mask for fast anti-aliasing only on shoreline transitions
        for (int py = 0; py < TexHeight; py++)
        {
            float baseWy = py * scaleY;
            float ny = ((float)py / TexHeight) - 0.5f;
            for (int px = 0; px < TexWidth; px++)
            {
                float baseWx = px * scaleX;
                float wx = baseWx + (0.5f * scaleX);
                float wy = baseWy + (0.5f * scaleY);
                var wp = new Vec2f(wx, wy);

                Color c = mapBg;

                // Subtle radial vignette for polished cartographic depth
                float nx = ((float)px / TexWidth) - 0.5f;
                float vig = Math.Clamp((nx * nx + ny * ny) * 0.28f, 0f, 0.09f);
                c = palette.IsDark ? c.Lightened(vig * 0.45f) : c.Darkened(vig * 0.55f);

                // Subtle cartographic grid (every 80 world units)
                float gx = wx % 80f;
                float gy = wy % 80f;
                if (gx < 1.2f || gy < 1.2f)
                {
                    c = c.Lerp(grid, grid.A);
                }

                bool inWaterCenter = IsInAnyWater(wp, waters, 0f);
                bool nearEdge = IsInAnyWater(wp, waters, 9.0f) && !IsInAnyWater(wp, waters, -9.0f);

                if (nearEdge)
                {
                    // 4× supersampled anti-aliasing along shorelines, rivers and islands
                    int waterHits = 0;
                    int shoreHits = 0;
                    for (int s = 0; s < SubSamples.Length; s++)
                    {
                        var sp = new Vec2f(baseWx + (SubSamples[s].Ox * scaleX), baseWy + (SubSamples[s].Oy * scaleY));
                        if (IsInAnyWater(sp, waters, 0f))
                        {
                            waterHits++;
                        }
                        else if (IsInAnyWater(sp, waters, 4.5f))
                        {
                            shoreHits++;
                        }
                    }

                    Color finalWater = c;
                    if (shoreHits > 0)
                    {
                        finalWater = finalWater.Lerp(waterShore, (float)shoreHits / SubSamples.Length * 0.85f);
                    }
                    if (waterHits > 0)
                    {
                        finalWater = finalWater.Lerp(waterFill, (float)waterHits / SubSamples.Length);
                    }
                    c = finalWater;
                }
                else if (inWaterCenter)
                {
                    // Soft depth gradient in wide bays / rivers
                    bool isDeep = IsInAnyWater(wp, waters, -16f);
                    c = isDeep ? waterFill.Lerp(waterDeep, 0.55f) : waterFill;
                }

                img.SetPixel(px, py, c);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        Cache[key] = tex;
        return tex;
    }

    private static bool IsInAnyWater(Vec2f p, IReadOnlyList<WaterBody> waters, float expand)
    {
        for (int w = 0; w < waters.Count; w++)
        {
            if (SimGeometry2D.IsPointInWater(p, waters[w], expand))
            {
                return true;
            }
        }
        return false;
    }

    public static void ClearCache()
    {
        Cache.Clear();
    }
}
