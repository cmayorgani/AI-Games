using System;
using System.Collections.Generic;
using Godot;

namespace Centipede.GodotUi;

/// <summary>
/// Caché de texturas procedurales para el jardín orgánico y halo radial de brillo.
/// 100% procedural, sin recursos externos, con liberación limpia en Dispose().
/// </summary>
public sealed class GardenVisuals : IDisposable
{
    private const int BackdropW = 280;
    private const int BackdropH = 300;
    private const int GlowSize = 48;

    private readonly Dictionary<GardenPaletteId, ImageTexture> _backdrops = new();
    private ImageTexture? _softGlow;
    private bool _disposed;

    public ImageTexture GetBackdrop(GardenPalette palette)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_backdrops.TryGetValue(palette.Id, out var tex))
        {
            return tex;
        }

        tex = BuildBackdropTexture(palette);
        _backdrops[palette.Id] = tex;
        return tex;
    }

    public ImageTexture GetSoftGlow()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_softGlow != null)
        {
            return _softGlow;
        }

        var img = Image.CreateEmpty(GlowSize, GlowSize, false, Image.Format.Rgba8);
        float c = (GlowSize - 1) * 0.5f;
        for (int y = 0; y < GlowSize; y++)
        {
            for (int x = 0; x < GlowSize; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                float a = MathF.Max(0f, 1f - d);
                a = a * a * (1.25f - 0.25f * a);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, Math.Clamp(a, 0f, 1f)));
            }
        }
        _softGlow = ImageTexture.CreateFromImage(img);
        return _softGlow;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        foreach (var tex in _backdrops.Values)
        {
            tex.Dispose();
        }
        _backdrops.Clear();
        _softGlow?.Dispose();
        _softGlow = null;
    }

    private static ImageTexture BuildBackdropTexture(GardenPalette palette)
    {
        var img = Image.CreateEmpty(BackdropW, BackdropH, false, Image.Format.Rgba8);
        var baseBg = palette.FieldBackground;

        // Crisp pure clean background for High Contrast Low Vision accessibility
        if (palette.Id == GardenPaletteId.HighContrastLowVision)
        {
            img.Fill(baseBg);
            return ImageTexture.CreateFromImage(img);
        }

        bool isPhosphor = palette.Id == GardenPaletteId.PhosphorGardenP31;
        var mossTint = isPhosphor ? new Color("#103B20") : new Color("#181136");
        var soilWarm = isPhosphor ? new Color("#082413") : new Color("#140D28");
        var speckA = isPhosphor ? new Color("#4ADE80") : new Color("#38BDF8");
        var speckB = isPhosphor ? new Color("#BEF264") : new Color("#C084FC");

        for (int y = 0; y < BackdropH; y++)
        {
            float ny = y / (float)(BackdropH - 1);
            // Deeper soil tone towards bottom player zone
            float depthFade = ny * 0.015f;

            for (int x = 0; x < BackdropW; x++)
            {
                float nx = x / (float)(BackdropW - 1);
                float dx = (nx - 0.5f) * 2f;
                float dy = (ny - 0.5f) * 2f;
                float vignette = Math.Clamp(dx * dx * 0.42f + dy * dy * 0.36f, 0f, 1f);

                // Layered organic soil noise + mossy patches
                float patch = ValueNoise(x * 0.035f, y * 0.035f, 101);
                float strata = ValueNoise(x * 0.025f, y * 0.14f, 211);
                float micro = Hash01(x, y, 331) - 0.5f;

                var c = baseBg.Lerp(mossTint, MathF.Max(0f, patch - 0.42f) * 0.42f);
                c = c.Lerp(soilWarm, MathF.Max(0f, strata - 0.48f) * 0.35f);

                // Subtle CRT scanline whisper on phosphor garden
                if (isPhosphor && (y % 3 == 0))
                {
                    c = c.Darkened(0.08f);
                }

                // Micro organic soil grain
                float lumShift = micro * 0.026f + depthFade - vignette * 0.045f;
                c = new Color(
                    Math.Clamp(c.R + lumShift, 0f, 1f),
                    Math.Clamp(c.G + lumShift, 0f, 1f),
                    Math.Clamp(c.B + lumShift, 0f, 1f),
                    1f);

                // Sparse bioluminescent spores / mineral flecks
                float fleck = Hash01(x, y, 919);
                if (fleck > 0.9968f)
                {
                    var tint = fleck > 0.9985f ? speckB : speckA;
                    c = c.Lerp(tint, 0.38f);
                }
                else if (fleck > 0.9935f)
                {
                    c = c.Lightened(0.08f);
                }

                img.SetPixel(x, y, c);
            }
        }

        // Paint a few soft organic bioluminescent moss blooms
        int bloomCount = 14;
        for (int i = 0; i < bloomCount; i++)
        {
            int bx = 18 + (int)(Hash01(i, 1, 709) * (BackdropW - 36));
            int by = 18 + (int)(Hash01(i, 2, 709) * (BackdropH - 36));
            float br = 12f + Hash01(i, 3, 709) * 18f;
            var bCol = (i % 2 == 0) ? speckA : speckB;
            int minX = Math.Max(0, (int)(bx - br));
            int maxX = Math.Min(BackdropW - 1, (int)(bx + br));
            int minY = Math.Max(0, (int)(by - br));
            int maxY = Math.Min(BackdropH - 1, (int)(by + br));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = MathF.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by)) / br;
                    if (d < 1f)
                    {
                        float strength = (1f - d) * (1f - d) * 0.055f;
                        var prev = img.GetPixel(x, y);
                        img.SetPixel(x, y, prev.Lerp(bCol, strength));
                    }
                }
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static float Hash01(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777215f;
        }
    }

    private static float ValueNoise(float x, float y, int seed)
    {
        int xi = (int)MathF.Floor(x);
        int yi = (int)MathF.Floor(y);
        float xf = x - xi;
        float yf = y - yi;
        float u = xf * xf * (3f - 2f * xf);
        float v = yf * yf * (3f - 2f * yf);

        float a = Hash01(xi, yi, seed);
        float b = Hash01(xi + 1, yi, seed);
        float c = Hash01(xi, yi + 1, seed);
        float d = Hash01(xi + 1, yi + 1, seed);

        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }
}
