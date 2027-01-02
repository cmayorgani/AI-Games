using System;
using System.Collections.Generic;
using Godot;
using Paratrooper.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Paratrooper.GodotUi;

public sealed class CloudLayerItem
{
    public float X { get; set; }
    public float Y { get; init; }
    public float Scale { get; init; }
    public float Speed { get; init; }
    public float Alpha { get; init; }
}

/// <summary>
/// Generador y caché de texturas procedurales (ImageTexture) y geometría parallax
/// para el cielo, cordillera lejana, silueta de base/ciudad, nubes y búnker de hormigón.
/// </summary>
public sealed class SkyVisuals
{
    private readonly Dictionary<(ParatrooperPaletteId PaletteId, SkyCycle Sky), ImageTexture> _skyTextures = new();
    private readonly Dictionary<ParatrooperPaletteId, ImageTexture> _groundTextures = new();
    private ImageTexture? _glowTexture;

    public IReadOnlyList<GodotVec2> MountainRidge { get; }
    public IReadOnlyList<Rect2> SkylineBlocks { get; }
    public IReadOnlyList<GodotVec2> AntennaPositions { get; }
    public IReadOnlyList<GodotVec2> Windows { get; }
    public IReadOnlyList<GodotVec2> Stars { get; }
    public List<CloudLayerItem> Clouds { get; }

    public SkyVisuals()
    {
        var rng = new Random(1982);
        double w = ParatrooperSession.ArenaWidth;
        double groundY = ParatrooperSession.GroundY;

        // Deterministic twinkling stars
        var stars = new List<GodotVec2>(56);
        for (int i = 0; i < 56; i++)
        {
            stars.Add(new GodotVec2(
                (float)(rng.NextDouble() * w),
                (float)(rng.NextDouble() * (groundY - 95.0))));
        }
        Stars = stars;

        // Distant mountain ridge polyline (closed later to groundY)
        var ridge = new List<GodotVec2>();
        const int ridgeSteps = 32;
        for (int i = 0; i <= ridgeSteps; i++)
        {
            float t = i / (float)ridgeSteps;
            float x = t * (float)w;
            float h =
                46f
                + MathF.Sin(t * MathF.PI * 3.1f + 0.4f) * 28f
                + MathF.Sin(t * MathF.PI * 7.4f + 1.2f) * 14f
                + MathF.Cos(t * MathF.PI * 13.0f) * 7f;
            // Lower slightly near center behind turret for clean target contrast
            float centerDip = MathF.Exp(-MathF.Pow((t - 0.5f) / 0.22f, 2f)) * 18f;
            float y = (float)groundY - MathF.Max(22f, h - centerDip);
            ridge.Add(new GodotVec2(x, y));
        }
        MountainRidge = ridge;

        // Midground distant base / city skyline silhouettes
        var blocks = new List<Rect2>();
        var antennas = new List<GodotVec2>();
        var windows = new List<GodotVec2>();

        float cursor = -8f;
        while (cursor < w + 8f)
        {
            float bw = 22f + (float)rng.NextDouble() * 34f;
            // Keep lower silhouette around the center arcade fire zone
            float norm = (cursor + bw * 0.5f) / (float)w;
            float centerFactor = 0.55f + 0.45f * MathF.Abs(norm - 0.5f) * 2f;
            float bh = (18f + (float)rng.NextDouble() * 44f) * centerFactor;
            float by = (float)groundY - bh;

            blocks.Add(new Rect2(cursor, by, bw - 2f, bh + 4f));

            if (rng.NextDouble() > 0.72 && bw > 26f)
            {
                antennas.Add(new GodotVec2(cursor + bw * 0.5f, by - 12f - (float)rng.NextDouble() * 14f));
            }

            // Tiny lit windows for Dusk / Night depth
            int cols = Math.Max(1, (int)((bw - 8f) / 7f));
            int rows = Math.Max(1, (int)((bh - 8f) / 9f));
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (rng.NextDouble() > 0.62)
                    {
                        windows.Add(new GodotVec2(cursor + 4f + c * 7f, by + 5f + r * 9f));
                    }
                }
            }

            cursor += bw + (float)rng.NextDouble() * 14f;
        }
        SkylineBlocks = blocks;
        AntennaPositions = antennas;
        Windows = windows;

        // Gently drifting clouds
        Clouds = new List<CloudLayerItem>
        {
            new() { X = 110f, Y = 118f, Scale = 1.05f, Speed = 9.5f, Alpha = 0.14f },
            new() { X = 390f, Y = 86f, Scale = 0.85f, Speed = 6.8f, Alpha = 0.11f },
            new() { X = 670f, Y = 152f, Scale = 1.25f, Speed = 11.2f, Alpha = 0.13f },
            new() { X = 860f, Y = 104f, Scale = 0.92f, Speed = 7.6f, Alpha = 0.10f },
            new() { X = 230f, Y = 225f, Scale = 0.72f, Speed = 5.4f, Alpha = 0.08f }
        };
    }

    public ImageTexture GetGlowTexture()
    {
        if (_glowTexture != null) return _glowTexture;

        const int size = 96;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                if (dist >= 1f)
                {
                    img.SetPixel(x, y, new Color(1f, 1f, 1f, 0f));
                    continue;
                }

                float falloff = 1f - dist;
                float alpha = falloff * falloff * (0.35f + 0.65f * falloff);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        _glowTexture = ImageTexture.CreateFromImage(img);
        return _glowTexture;
    }

    public ImageTexture GetSkyTexture(ParatrooperPalette palette, SkyCycle sky)
    {
        var key = (palette.Id, sky);
        if (_skyTextures.TryGetValue(key, out var cached))
            return cached;

        const int tw = 240;
        const int th = 150;
        var img = Image.CreateEmpty(tw, th, false, Image.Format.Rgba8);
        (Color top, Color bottom) = palette.GetSkyColors(sky);

        bool hc = palette.Id == ParatrooperPaletteId.AltoContraste;
        bool radar = palette.Id == ParatrooperPaletteId.RadarNocturnoP31;

        for (int y = 0; y < th; y++)
        {
            float v = y / (float)(th - 1);
            // Smooth atmospheric curve (slightly brighter near horizon)
            float curve = MathF.Pow(v, 1.18f);
            Color rowCol = top.Lerp(bottom, curve);

            // Subtle phosphor scanline modulation in Radar P31 theme
            if (radar && (y % 2 == 0))
            {
                rowCol = rowCol.Darkened(0.08f);
            }

            // Atmospheric horizon haze band
            if (!hc)
            {
                float horizonGlow = MathF.Exp(-MathF.Pow((v - 0.86f) / 0.14f, 2f));
                Color hazeTint = sky switch
                {
                    SkyCycle.Atardecer => palette.AccentAlt.Lerp(palette.FlakColor, 0.45f),
                    SkyCycle.NocheRadar => palette.Accent.Darkened(0.45f),
                    _ => palette.Accent.Lerp(palette.Text, 0.35f)
                };
                rowCol = rowCol.Lerp(hazeTint, horizonGlow * (sky == SkyCycle.Atardecer ? 0.22f : 0.11f));
            }

            for (int x = 0; x < tw; x++)
            {
                float u = x / (float)(tw - 1);
                Color px = rowCol;

                if (!hc)
                {
                    // Gentle horizontal atmospheric vignette
                    float side = MathF.Abs(u - 0.5f) * 2f;
                    px = px.Darkened(side * side * 0.14f);

                    // Subtle deterministic ordered dither to avoid 8-bit banding
                    float dither = (Hash2D(x, y) - 0.5f) * 0.012f;
                    px = new Color(
                        Mathf.Clamp(px.R + dither, 0f, 1f),
                        Mathf.Clamp(px.G + dither, 0f, 1f),
                        Mathf.Clamp(px.B + dither, 0f, 1f),
                        1f);
                }

                img.SetPixel(x, y, px);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _skyTextures[key] = tex;
        return tex;
    }

    public ImageTexture GetGroundTexture(ParatrooperPalette palette)
    {
        if (_groundTextures.TryGetValue(palette.Id, out var cached))
            return cached;

        const int tw = 240;
        const int th = 32;
        var img = Image.CreateEmpty(tw, th, false, Image.Format.Rgba8);
        bool hc = palette.Id == ParatrooperPaletteId.AltoContraste;

        for (int y = 0; y < th; y++)
        {
            float v = y / (float)(th - 1);
            Color baseCol = palette.Ground.Darkened(v * (hc ? 0.1f : 0.42f));

            // Top concrete slab rim strip
            if (y <= 2 && !hc)
                baseCol = baseCol.Lerp(palette.GroundLine, 0.25f);

            for (int x = 0; x < tw; x++)
            {
                Color px = baseCol;
                if (!hc)
                {
                    // Concrete bunker grit micro-noise
                    float grit = (Hash2D(x * 3, y * 5) - 0.5f) * 0.075f;
                    px = px.Lightened(grit);

                    // Vertical expansion joints every 30px
                    if (x % 30 == 0)
                        px = px.Darkened(0.22f);
                    else if (x % 30 == 1)
                        px = px.Lightened(0.08f);

                    // Horizontal armored trench seam
                    if (y == 11)
                        px = px.Darkened(0.26f);
                    else if (y == 12)
                        px = px.Lightened(0.07f);
                }
                px.A = 1f;
                img.SetPixel(x, y, px);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _groundTextures[palette.Id] = tex;
        return tex;
    }

    private static float Hash2D(int x, int y)
    {
        uint h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / (float)0x01000000u;
    }
}
