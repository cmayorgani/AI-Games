using System;
using System.Collections.Generic;
using Godot;
using MiniMetro.Simulation;
using SimGeometry2D = MiniMetro.Simulation.Geometry2D;

namespace MiniMetro.GodotUi;

public static class MetroVisuals
{
    private const int TexWidth = 800;
    private const int TexHeight = 450;
    private static readonly Dictionary<string, ImageTexture> Cache = new();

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
        var waterShore = palette.WaterShore;
        var grid = palette.GridLine;
        bool hiContrast = palette.IsHighContrast;

        for (int py = 0; py < TexHeight; py++)
        {
            float wy = (py + 0.5f) * scaleY;
            for (int px = 0; px < TexWidth; px++)
            {
                float wx = (px + 0.5f) * scaleX;
                var wp = new Vec2f(wx, wy);

                Color c = mapBg;

                // Subtle paper vignette / cartographic border tint
                if (!hiContrast)
                {
                    float nx = ((float)px / TexWidth) - 0.5f;
                    float ny = ((float)py / TexHeight) - 0.5f;
                    float vig = Math.Clamp((nx * nx + ny * ny) * 0.24f, 0f, 0.08f);
                    c = palette.IsDark ? c.Lightened(vig * 0.6f) : c.Darkened(vig * 0.6f);
                }

                // Water body check with soft shoreline band
                bool inWater = false;
                bool onShore = false;
                var waters = city.WaterRivers;
                for (int w = 0; w < waters.Count; w++)
                {
                    if (SimGeometry2D.IsPointInWater(wp, waters[w], 0f))
                    {
                        inWater = true;
                        break;
                    }
                    if (SimGeometry2D.IsPointInWater(wp, waters[w], 5.5f))
                    {
                        onShore = true;
                    }
                }

                if (inWater)
                {
                    c = waterFill;
                }
                else if (onShore)
                {
                    c = waterShore;
                }

                // Crisp subtle cartographic grid (every 80 world units)
                int gx = ((int)wx) % 80;
                int gy = ((int)wy) % 80;
                if (gx <= 1 || gy <= 1)
                {
                    c = c.Lerp(grid, grid.A);
                }

                img.SetPixel(px, py, c);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        Cache[key] = tex;
        return tex;
    }

    public static void ClearCache()
    {
        Cache.Clear();
    }
}
