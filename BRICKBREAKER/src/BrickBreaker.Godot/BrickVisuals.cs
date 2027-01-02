using System;
using Godot;

namespace BrickBreaker.GodotUi;

/// <summary>
/// Generador y caché de texturas procedurales 2.5D para BrickBreaker (cero assets externos).
/// Libera explícitamente cada Image e ImageTexture para cumplir con Godot 4.5 .NET.
/// </summary>
public sealed class BrickVisuals : IDisposable
{
    private ArenaPaletteId? _cachedPaletteId;

    public ImageTexture? BackdropTexture { get; private set; }
    public ImageTexture? ArenaBackdropTexture { get; private set; }
    public ImageTexture? GlowTexture { get; private set; }

    public void EnsureForPalette(ArenaPalette palette)
    {
        if (GlowTexture == null)
        {
            GlowTexture = BuildGlowTexture(64);
        }

        if (_cachedPaletteId == palette.Id && BackdropTexture != null && ArenaBackdropTexture != null)
        {
            return;
        }

        DisposePaletteTextures();
        _cachedPaletteId = palette.Id;
        BackdropTexture = BuildBackdropTexture(palette, 320, 180);
        ArenaBackdropTexture = BuildArenaBackdropTexture(palette, 280, 212);
    }

    private void DisposePaletteTextures()
    {
        BackdropTexture?.Dispose();
        BackdropTexture = null;
        ArenaBackdropTexture?.Dispose();
        ArenaBackdropTexture = null;
    }

    public void Dispose()
    {
        DisposePaletteTextures();
        GlowTexture?.Dispose();
        GlowTexture = null;
        _cachedPaletteId = null;
    }

    private static ImageTexture BuildBackdropTexture(ArenaPalette palette, int w, int h)
    {
        using var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        if (palette.Id == ArenaPaletteId.HighContrast)
        {
            img.Fill(palette.Background);
            return ImageTexture.CreateFromImage(img);
        }

        for (int y = 0; y < h; y++)
        {
            float fy = (float)y / Math.Max(1, h - 1);
            // Subtle brushed horizontal industrial micro-grain
            float brush = ((y % 3 == 0) ? 0.025f : 0f) + (MathF.Sin(fy * 42f) * 0.012f);
            for (int x = 0; x < w; x++)
            {
                float fx = (float)x / Math.Max(1, w - 1);

                float dx = (fx - 0.5f) * 1.45f;
                float dy = (fy - 0.42f) * 1.25f;
                float radial = Math.Clamp(1f - MathF.Sqrt((dx * dx) + (dy * dy)), 0f, 1f);
                radial *= radial;

                float vx = (fx - 0.5f) * 2f;
                float vy = (fy - 0.5f) * 2f;
                float vignette = 1f - Math.Clamp(((vx * vx) + (vy * vy)) * 0.30f, 0f, 0.52f);

                Color c = palette.Background * vignette;
                c = c.Lerp(palette.Surface.Lightened(0.06f), (radial * 0.52f) + Math.Max(0f, brush));
                c = c.Lerp(palette.Accent, radial * 0.09f);
                c.A = 1f;
                img.SetPixel(x, y, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildArenaBackdropTexture(ArenaPalette palette, int w, int h)
    {
        using var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        if (palette.Id == ArenaPaletteId.HighContrast)
        {
            img.Fill(palette.ArenaBackground);
            return ImageTexture.CreateFromImage(img);
        }

        for (int y = 0; y < h; y++)
        {
            float fy = (float)y / Math.Max(1, h - 1);
            float scanline = (y % 4 == 0) ? 0.03f : 0f;
            for (int x = 0; x < w; x++)
            {
                float fx = (float)x / Math.Max(1, w - 1);

                // Recessed industrial bezel shadow along side walls and ceiling
                float edgeX = Math.Min(fx, 1f - fx);
                float wallAo = 0.65f + (0.35f * Math.Clamp(edgeX / 0.12f, 0f, 1f));
                float topAo = 0.72f + (0.28f * Math.Clamp(fy / 0.10f, 0f, 1f));

                // Central playfield glow behind the brick fortress
                float dx = (fx - 0.5f) * 1.3f;
                float dy = (fy - 0.34f) * 1.3f;
                float centerGlow = Math.Clamp(1f - MathF.Sqrt((dx * dx) + (dy * dy)), 0f, 1f);
                centerGlow *= centerGlow;

                // Subtle paddle bay bounce glow near the bottom rail
                float pdx = (fx - 0.5f) * 1.4f;
                float pdy = (fy - 0.94f) * 2.5f;
                float paddleGlow = Math.Clamp(1f - MathF.Sqrt((pdx * pdx) + (pdy * pdy)), 0f, 1f);
                paddleGlow *= paddleGlow;

                // Faint industrial panel seams
                float seam = (Math.Abs(fx - 0.25f) < 0.004f || Math.Abs(fx - 0.75f) < 0.004f) ? 0.06f : 0f;

                Color c = palette.ArenaBackground * (wallAo * topAo);
                c = c.Lerp(palette.SurfaceElevated, (centerGlow * 0.34f) + scanline + seam);
                c = c.Lerp(palette.Accent, (centerGlow * 0.08f) + (paddleGlow * 0.16f));
                c.A = 1f;
                img.SetPixel(x, y, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildGlowTexture(int size)
    {
        using var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float dist = MathF.Sqrt((nx * nx) + (ny * ny));
                float t = Math.Clamp(1f - dist, 0f, 1f);
                float a = t * t * (0.45f + (0.55f * t));
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }
}
