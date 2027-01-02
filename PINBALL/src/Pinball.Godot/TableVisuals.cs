using System;
using System.Collections.Generic;
using Godot;

namespace Pinball.GodotUi;

/// <summary>
/// Generador y caché de texturas procedurales (ImageTexture) para la mesa de Pinball:
/// playfields lacados por temática, halos LED radiales y esfera cromada.
/// Totalmente determinista y respetuoso con Alto Contraste.
/// </summary>
public sealed class TableVisuals
{
    private const int PlayTexW = 300;
    private const int PlayTexH = 480;

    private readonly Dictionary<(string TableId, PinballPaletteId PaletteId), ImageTexture> _playfields = new();
    private readonly Dictionary<PinballPaletteId, ImageTexture> _ballTextures = new();
    private ImageTexture? _glowTexture;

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
                float alpha = falloff * falloff * (0.45f + 0.55f * falloff);
                img.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        _glowTexture = ImageTexture.CreateFromImage(img);
        return _glowTexture;
    }

    public ImageTexture GetBallTexture(PinballPalette palette)
    {
        if (_ballTextures.TryGetValue(palette.Id, out var cached))
            return cached;

        const int size = 64;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float half = (size - 1) * 0.5f;
        bool hc = palette.Id == PinballPaletteId.HighContrast;

        Color rimDark = hc ? new Color(0.25f, 0.25f, 0.25f, 1f) : palette.Background.Lerp(palette.BallBase, 0.28f);
        Color midSteel = palette.BallBase;
        Color zenith = palette.BallHighlight;
        Color bounce = hc ? palette.BallHighlight : palette.BallBase.Lerp(palette.PrimaryAccent, 0.22f);

        for (int y = 0; y < size; y++)
        {
            float ny = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float r2 = nx * nx + ny * ny;
                if (r2 > 1f)
                {
                    img.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                float r = MathF.Sqrt(r2);
                float nz = MathF.Sqrt(MathF.Max(0f, 1f - r2));

                // Anti-aliased edge
                float edgeAlpha = Mathf.Clamp((1f - r) * half * 0.9f, 0f, 1f);

                // Key light from top-left
                float lx = -0.45f, ly = -0.52f, lz = 0.72f;
                float ndl = MathF.Max(0f, nx * lx + ny * ly + nz * lz);

                // Metallic horizon reflection band (upper bright, mid subtle dip, lower bounce)
                float reflBand = 0.5f + 0.5f * MathF.Sin((ny * 2.1f) + nx * 0.35f);
                Color col = rimDark.Lerp(midSteel, Mathf.Clamp(0.22f + ndl * 0.65f, 0f, 1f));
                col = col.Lerp(bounce, MathF.Max(0f, ny - 0.15f) * 0.42f * (1f - r * 0.35f));

                if (!hc)
                {
                    col = col.Lerp(midSteel.Lightened(0.2f), reflBand * 0.18f * nz);
                }

                // Primary sharp specular highlight (top-left)
                float hx = nx - (-0.36f);
                float hy = ny - (-0.38f);
                float spec1 = MathF.Exp(-(hx * hx + hy * hy) * 14f);

                // Secondary subtle specular reflection (lower-right rim)
                float hx2 = nx - 0.40f;
                float hy2 = ny - 0.36f;
                float spec2 = MathF.Exp(-(hx2 * hx2 + hy2 * hy2) * 22f) * 0.48f;

                col = col.Lerp(zenith, Mathf.Clamp(spec1 + spec2, 0f, 1f));

                // Dark Fresnel edge grounding for crisp chrome contrast
                float fresnel = MathF.Pow(r, 3.2f);
                col = col.Lerp(rimDark, fresnel * (hc ? 0.35f : 0.68f));
                col.A = edgeAlpha;

                img.SetPixel(x, y, col);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _ballTextures[palette.Id] = tex;
        return tex;
    }

    public ImageTexture GetPlayfieldTexture(string tableId, PinballPalette palette)
    {
        var key = (tableId, palette.Id);
        if (_playfields.TryGetValue(key, out var cached))
            return cached;

        var img = Image.CreateEmpty(PlayTexW, PlayTexH, false, Image.Format.Rgba8);
        bool hc = palette.Id == PinballPaletteId.HighContrast;

        for (int y = 0; y < PlayTexH; y++)
        {
            float v = y / (float)(PlayTexH - 1); // 0 top .. 1 bottom
            float wy = 16f + v * 928f;

            for (int x = 0; x < PlayTexW; x++)
            {
                float u = x / (float)(PlayTexW - 1); // 0 left .. 1 right
                float wx = 16f + u * 568f;

                Color c = hc
                    ? SampleHighContrast(wx, wy, u, v, palette)
                    : tableId switch
                    {
                        "space-p31" => SampleSpaceStation(wx, wy, u, v, palette),
                        "faro-retro" => SampleFaroRetro(wx, wy, u, v, palette),
                        _ => SampleNeonArcade(wx, wy, u, v, palette)
                    };

                // Darken shooter lane channel slightly for clear separation
                if (wx > 533f)
                {
                    float laneDist = MathF.Abs(wx - 554f) / 22f;
                    float channelShade = hc ? 0.0f : (0.18f + 0.14f * laneDist * laneDist);
                    c = c.Darkened(channelShade);
                }

                // Subtle recessed edge vignette along playfield walls
                float edgeX = MathF.Min(u, 1f - u);
                float edgeY = MathF.Min(v, 1f - v);
                float edge = MathF.Min(edgeX * 5.2f, edgeY * 6.0f);
                if (edge < 1f && !hc)
                {
                    float shade = (1f - edge) * (1f - edge) * 0.34f;
                    c = c.Darkened(shade);
                }

                c.A = 1f;
                img.SetPixel(x, y, c);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _playfields[key] = tex;
        return tex;
    }

    private static Color SampleHighContrast(float wx, float wy, float u, float v, PinballPalette palette)
    {
        Color baseCol = palette.PlayfieldBg;
        // Minimal crisp lane tint around center medallion for spatial orientation
        float d = Dist(wx, wy, 276f, 540f);
        if (d < 120f)
        {
            float t = 1f - d / 120f;
            baseCol = baseCol.Lerp(palette.SurfaceElevated, t * 0.25f);
        }
        return baseCol;
    }

    private static Color SampleNeonArcade(float wx, float wy, float u, float v, PinballPalette palette)
    {
        // Lacquered dark indigo base with rich vertical clearcoat falloff
        Color topGlow = palette.PlayfieldBg.Lerp(palette.SecondaryAccent, 0.14f);
        Color mid = palette.PlayfieldBg.Lerp(palette.PrimaryAccent, 0.05f);
        Color deep = palette.PlayfieldBg.Darkened(0.28f);

        Color c = v < 0.45f
            ? topGlow.Lerp(mid, v / 0.45f)
            : mid.Lerp(deep, (v - 0.45f) / 0.55f);

        // Subtle lacquered vertical wood/brushed clearcoat sheen under the dark tint
        float grain = MathF.Sin(wx * 0.18f + MathF.Sin(wy * 0.015f) * 1.4f) * 0.5f + 0.5f;
        float fineGrain = MathF.Sin(wx * 0.72f + wy * 0.008f) * 0.5f + 0.5f;
        c = c.Lightened((grain * 0.045f + fineGrain * 0.02f) * (0.4f + 0.6f * (1f - v)));

        // Radial playfield lighting around center medallion (276, 540)
        float dCenter = Dist(wx, wy, 276f, 540f);
        if (dCenter < 220f)
        {
            float glow = MathF.Pow(1f - dCenter / 220f, 1.85f);
            c = c.Lerp(palette.PrimaryAccent, glow * 0.18f);
        }

        // Warm upper bumper triangle ambient pool (276, 340)
        float dBumpers = Dist(wx, wy, 276f, 340f);
        if (dBumpers < 210f)
        {
            float glow = MathF.Pow(1f - dBumpers / 210f, 2.0f);
            c = c.Lerp(palette.SecondaryAccent, glow * 0.22f);
        }

        // Synthwave perspective diagonal floor sheen in lower playfield
        if (wy > 540f && wx < 530f)
        {
            float diag = MathF.Abs((wx - 276f) / MathF.Max(60f, wy - 440f));
            float laneGlow = MathF.Exp(-diag * diag * 1.6f) * Mathf.Clamp((wy - 540f) / 360f, 0f, 1f);
            c = c.Lerp(palette.PrimaryAccent, laneGlow * 0.07f);
        }

        // Subtle horizontal circuit inlay shimmer bands
        float band = MathF.Abs(MathF.Sin((wy - 120f) * 0.032f));
        if (band > 0.992f && wx < 530f)
        {
            c = c.Lerp(palette.SecondaryAccent, 0.12f);
        }

        // Crisp subtle synthwave lacquer reflection diagonal streak across glass
        float glassStreak = (u * 0.85f + v * 0.35f);
        float glint = MathF.Exp(-MathF.Pow((glassStreak - 0.52f) / 0.14f, 2f));
        c = c.Lightened(glint * 0.06f);

        return c;
    }

    private static Color SampleSpaceStation(float wx, float wy, float u, float v, PinballPalette palette)
    {
        // Deep orbital deck plating base
        Color c = palette.PlayfieldBg.Lerp(palette.SurfaceElevated, 0.35f * (1f - v));

        // Beveled deck panel seams (orthogonal industrial plate grid)
        int cellX = (int)MathF.Floor(wx / 68f);
        int cellY = (int)MathF.Floor(wy / 68f);
        float lx = (wx % 68f) / 68f;
        float ly = (wy % 68f) / 68f;

        float panelHash = Hash2D(cellX, cellY);
        c = c.Lightened((panelHash - 0.5f) * 0.08f);

        // Panel bevel seams
        if (lx < 0.035f || ly < 0.035f)
            c = c.Lightened(0.08f);
        else if (lx > 0.965f || ly > 0.965f)
            c = c.Darkened(0.18f);

        // Tiny panel corner rivets
        float dxCorner = MathF.Min(lx, 1f - lx);
        float dyCorner = MathF.Min(ly, 1f - ly);
        if (dxCorner > 0.07f && dxCorner < 0.11f && dyCorner > 0.07f && dyCorner < 0.11f)
            c = c.Lightened(0.12f);

        // Nebula/reactor glow around orbital medallion (276, 540)
        float dCenter = Dist(wx, wy, 276f, 540f);
        if (dCenter < 235f)
        {
            float t = MathF.Pow(1f - dCenter / 235f, 1.75f);
            float swirl = MathF.Sin(MathF.Atan2(wy - 540f, wx - 276f) * 3f + dCenter * 0.032f) * 0.5f + 0.5f;
            Color neb = palette.PrimaryAccent.Lerp(palette.SecondaryAccent, swirl);
            c = c.Lerp(neb, t * 0.24f);
        }

        // Upper diamond bumper deck halo (276, 355)
        float dUpper = Dist(wx, wy, 276f, 355f);
        if (dUpper < 195f)
        {
            float t = MathF.Pow(1f - dUpper / 195f, 1.9f);
            c = c.Lerp(palette.PrimaryAccent, t * 0.20f);
        }

        // Subtle deterministic background starfield inside orbital dome area
        if (dCenter < 185f || dUpper < 170f || wy < 200f)
        {
            float sh = Hash2D((int)(wx * 0.5f), (int)(wy * 0.5f));
            if (sh > 0.9965f)
                c = c.Lerp(palette.BallHighlight, 0.55f);
            else if (sh > 0.993f)
                c = c.Lerp(palette.PrimaryAccent, 0.35f);
        }

        return c;
    }

    private static Color SampleFaroRetro(float wx, float wy, float u, float v, PinballPalette palette)
    {
        // Deep maritime wood/navy lacquer planks
        Color topNavy = palette.PlayfieldBg.Lerp(palette.SecondaryAccent, 0.14f);
        Color deepNavy = palette.PlayfieldBg.Darkened(0.22f);
        Color c = topNavy.Lerp(deepNavy, v);

        // Vertical timber deck planking with subtle warm mahogany/amber grain
        float plank = wx / 46f;
        int plankIdx = (int)MathF.Floor(plank);
        float px = plank - plankIdx;
        float plankVar = (Hash2D(plankIdx, 7) - 0.5f) * 0.07f;
        float grain = MathF.Sin(wx * 0.24f + MathF.Sin(wy * 0.021f + plankIdx) * 1.9f) * 0.5f + 0.5f;
        c = c.Lightened(plankVar + grain * 0.045f);

        // Faint deck caulking line between planks
        if (px < 0.035f && wx < 530f)
            c = c.Darkened(0.22f);

        // Warm amber lighthouse beam glow radiating from center compass medallion (276, 540)
        float dx = wx - 276f;
        float dy = wy - 540f;
        float dCenter = MathF.Sqrt(dx * dx + dy * dy);
        if (dCenter < 250f)
        {
            float g = MathF.Pow(1f - dCenter / 250f, 1.8f);
            c = c.Lerp(palette.PrimaryAccent, g * 0.22f);
        }

        // Dual warm upper lighthouse fan wash
        if (wy < 540f && wx < 530f)
        {
            float ang = MathF.Atan2(dy, dx); // upward is -PI/2
            float leftFan = MathF.Exp(-MathF.Pow((ang + 2.02f) / 0.28f, 2f));
            float rightFan = MathF.Exp(-MathF.Pow((ang + 1.12f) / 0.28f, 2f));
            float fanFade = Mathf.Clamp(1f - dCenter / 460f, 0f, 1f);
            c = c.Lerp(palette.PrimaryAccent, (leftFan + rightFan) * fanFade * 0.14f);
        }

        // Sea-blue rim glow near upper bumper arc
        float dB = Dist(wx, wy, 290f, 320f);
        if (dB < 185f)
        {
            float g = MathF.Pow(1f - dB / 185f, 2.0f);
            c = c.Lerp(palette.SecondaryAccent, g * 0.14f);
        }

        // Subtle varnished glass reflection sheen
        float sheen = MathF.Exp(-MathF.Pow((u * 0.9f - v * 0.25f - 0.35f) / 0.18f, 2f));
        c = c.Lightened(sheen * 0.055f);

        return c;
    }

    private static float Dist(float x0, float y0, float x1, float y1)
    {
        float dx = x0 - x1;
        float dy = y0 - y1;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static float Hash2D(int x, int y)
    {
        uint h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / (float)0x01000000u;
    }
}
