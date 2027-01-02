using System;
using Godot;

namespace BubbleShot.GodotUi;

/// <summary>
/// Generador y caché de texturas procedurales 2.5D para BubbleShot (cero assets externos).
/// Libera explícitamente cada Image e ImageTexture para cumplir con las convenciones de Godot 4.5 .NET.
/// </summary>
public sealed class BubbleVisuals : IDisposable
{
    private BubblePaletteId? _cachedPaletteId;

    public ImageTexture? BackdropTexture { get; private set; }
    public ImageTexture? BoardBackdropTexture { get; private set; }
    public ImageTexture? BubbleSphereTexture { get; private set; }
    public ImageTexture? BubbleSpecTexture { get; private set; }
    public ImageTexture? GlowHaloTexture { get; private set; }

    public void EnsureForPalette(BubblePalette palette)
    {
        if (BubbleSphereTexture == null)
        {
            BubbleSphereTexture = BuildBubbleSphereTexture(96);
            BubbleSpecTexture = BuildBubbleSpecTexture(96);
            GlowHaloTexture = BuildGlowHaloTexture(64);
        }

        if (_cachedPaletteId == palette.Id && BackdropTexture != null && BoardBackdropTexture != null)
        {
            return;
        }

        DisposePaletteTextures();
        _cachedPaletteId = palette.Id;
        BackdropTexture = BuildBackdropTexture(palette, 320, 180);
        BoardBackdropTexture = BuildBoardBackdropTexture(palette, 200, 320);
    }

    private void DisposePaletteTextures()
    {
        BackdropTexture?.Dispose();
        BackdropTexture = null;
        BoardBackdropTexture?.Dispose();
        BoardBackdropTexture = null;
    }

    public void Dispose()
    {
        DisposePaletteTextures();
        BubbleSphereTexture?.Dispose();
        BubbleSphereTexture = null;
        BubbleSpecTexture?.Dispose();
        BubbleSpecTexture = null;
        GlowHaloTexture?.Dispose();
        GlowHaloTexture = null;
        _cachedPaletteId = null;
    }

    private static ImageTexture BuildBackdropTexture(BubblePalette palette, int w, int h)
    {
        using var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        bool highContrast = palette.Id == BubblePaletteId.AltoContraste;

        if (highContrast)
        {
            img.Fill(palette.Bg);
            return ImageTexture.CreateFromImage(img);
        }

        var rng = new Random(palette.Id == BubblePaletteId.ArcadeRetro ? 4102 : 2048);
        for (int y = 0; y < h; y++)
        {
            float fy = (float)y / Math.Max(1, h - 1);
            float vertShade = 0.82f + (0.28f * (1f - fy));
            for (int x = 0; x < w; x++)
            {
                float fx = (float)x / Math.Max(1, w - 1);

                // Radial arcade lacquer glow centered slightly above playfield center
                float dx = (fx - 0.44f) * 1.35f;
                float dy = (fy - 0.36f) * 1.15f;
                float dist = MathF.Sqrt((dx * dx) + (dy * dy));
                float glow = Math.Clamp(1f - (dist * 0.95f), 0f, 1f);
                glow *= glow;

                // Subtle secondary warm/cool rim nebula
                float dx2 = (fx - 0.78f) * 1.5f;
                float dy2 = (fy - 0.72f) * 1.4f;
                float glow2 = Math.Clamp(1f - MathF.Sqrt((dx2 * dx2) + (dy2 * dy2)), 0f, 1f);
                glow2 = glow2 * glow2 * 0.35f;

                // Delicate diagonal lacquer sheen
                float sheenBand = MathF.Exp(-MathF.Pow(((fx * 0.85f) + (fy * 0.55f) - 0.58f) * 5.2f, 2f)) * 0.08f;

                // Deep corner vignette
                float vx = (fx - 0.5f) * 2f;
                float vy = (fy - 0.5f) * 2f;
                float vignette = 1f - Math.Clamp(((vx * vx) + (vy * vy)) * 0.28f, 0f, 0.48f);

                Color c = palette.Bg * (vertShade * vignette);
                c = c.Lerp(palette.Surface.Lightened(0.08f), glow * 0.55f);
                c = c.Lerp(palette.Accent, (glow * 0.14f) + sheenBand);
                c = c.Lerp(palette.AccentAlt, glow2 * 0.22f);
                c.A = 1f;
                img.SetPixel(x, y, c);
            }
        }

        // Crisp subtle cosmic micro-starfield specks
        int starCount = 72;
        for (int i = 0; i < starCount; i++)
        {
            int sx = rng.Next(2, w - 2);
            int sy = rng.Next(2, h - 2);
            float alpha = 0.16f + ((float)rng.NextDouble() * 0.42f);
            Color starCol = i % 3 == 0 ? palette.AccentAlt : (i % 2 == 0 ? palette.Accent : Colors.White);
            Color existing = img.GetPixel(sx, sy);
            img.SetPixel(sx, sy, existing.Lerp(starCol, alpha));
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildBoardBackdropTexture(BubblePalette palette, int w, int h)
    {
        using var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        bool highContrast = palette.Id == BubblePaletteId.AltoContraste;

        if (highContrast)
        {
            img.Fill(palette.BoardBg);
            return ImageTexture.CreateFromImage(img);
        }

        for (int y = 0; y < h; y++)
        {
            float fy = (float)y / Math.Max(1, h - 1);
            // Subtle horizontal scan-lacquer band
            float scan = (y % 4 == 0) ? 0.025f : 0f;
            for (int x = 0; x < w; x++)
            {
                float fx = (float)x / Math.Max(1, w - 1);

                // Recessed wall shadow near left/right rails
                float edgeX = Math.Min(fx, 1f - fx);
                float wallAo = Math.Clamp(edgeX / 0.14f, 0f, 1f);
                wallAo = 0.62f + (0.38f * wallAo);

                // Playfield radial inner chamber light
                float dx = (fx - 0.5f) * 1.4f;
                float dy = (fy - 0.42f) * 1.1f;
                float radial = Math.Clamp(1f - MathF.Sqrt((dx * dx) + (dy * dy)), 0f, 1f);
                radial *= radial;

                // Subtle cannon bay glow near bottom center
                float cdx = (fx - 0.5f) * 1.9f;
                float cdy = (fy - 0.90f) * 2.4f;
                float cannonGlow = Math.Clamp(1f - MathF.Sqrt((cdx * cdx) + (cdy * cdy)), 0f, 1f);
                cannonGlow *= cannonGlow;

                Color c = palette.BoardBg * wallAo;
                c = c.Lerp(palette.Surface.Lightened(0.10f), (radial * 0.42f) + scan);
                c = c.Lerp(palette.Accent, (radial * 0.08f) + (cannonGlow * 0.16f));
                c.A = 1f;
                img.SetPixel(x, y, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildBubbleSphereTexture(int size)
    {
        using var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;
        float radius = half - 1.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / radius;
                float ny = (y - half) / radius;
                float r2 = (nx * nx) + (ny * ny);
                if (r2 > 1.0f)
                {
                    img.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                float r = MathF.Sqrt(r2);
                float nz = MathF.Sqrt(Math.Max(0f, 1f - r2));

                // Primary directional light from top-left (-0.42, -0.46, 0.78)
                float dot = Math.Clamp((nx * -0.42f) + (ny * -0.46f) + (nz * 0.78f), 0f, 1f);

                // Translucent glossy center + rich deep rim + subtle subsurface bounce bottom-right
                float edgeDark = 1f - MathF.Pow(r, 2.3f) * 0.48f;
                float bounceDot = Math.Clamp((nx * 0.55f) + (ny * 0.65f) + (nz * 0.52f), 0f, 1f);
                float bounce = MathF.Pow(bounceDot, 3.0f) * 0.22f * Math.Clamp((r - 0.25f) * 1.6f, 0f, 1f);

                float shade = Math.Clamp((0.40f + (dot * 0.62f)) * edgeDark + bounce, 0.26f, 1.08f);
                float alpha = Math.Clamp((1.0f - r) * radius * 0.9f, 0f, 1f);

                // Slight inner translucency tint around middle core
                float brightLift = MathF.Pow(dot, 3.2f) * 0.16f;
                float cr = Math.Clamp(shade + brightLift, 0f, 1f);
                float cg = Math.Clamp(shade + brightLift, 0f, 1f);
                float cb = Math.Clamp(shade + brightLift, 0f, 1f);

                img.SetPixel(x, y, new Color(cr, cg, cb, alpha));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildBubbleSpecTexture(int size)
    {
        using var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;
        float radius = half - 1.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / radius;
                float ny = (y - half) / radius;
                float r2 = (nx * nx) + (ny * ny);
                if (r2 > 0.98f)
                {
                    img.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                    continue;
                }

                // Crisp glossy top-left oval specular highlight
                float sx = (nx + 0.34f) * 1.65f;
                float sy = (ny + 0.36f) * 2.35f;
                float specMain = MathF.Exp(-((sx * sx) + (sy * sy)) * 5.2f) * 0.78f;

                // Small secondary glint bead
                float gx = (nx + 0.12f) * 3.8f;
                float gy = (ny + 0.56f) * 4.4f;
                float specSmall = MathF.Exp(-((gx * gx) + (gy * gy)) * 5.8f) * 0.48f;

                // Delicate inner bottom-right refraction crescent
                float r = MathF.Sqrt(r2);
                float cresAngle = MathF.Atan2(ny, nx);
                float angleMask = Math.Clamp(MathF.Cos(cresAngle - 0.85f), 0f, 1f);
                float ringMask = MathF.Exp(-MathF.Pow((r - 0.73f) * 8.5f, 2f));
                float crescent = ringMask * MathF.Pow(angleMask, 2.2f) * 0.42f;

                float a = Math.Clamp(specMain + specSmall + crescent, 0f, 0.92f);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildGlowHaloTexture(int size)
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
                float a = t * t * (0.4f + (0.6f * t));
                img.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }

        return ImageTexture.CreateFromImage(img);
    }
}
