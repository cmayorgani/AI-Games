using System;
using System.Collections.Generic;
using System.Linq;
using CarrierOps.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;
using SimVec2 = CarrierOps.Simulation.Vec2;

namespace CarrierOps.GodotUi;

/// <summary>
/// Procedural 2.5D naval rendering helper and ImageTexture cache for CARRIER-OPS.
/// Keyed by palette, night lighting, and sea-state so High Contrast stays crisp
/// and zero external art assets are needed.
/// </summary>
public sealed class CarrierShipRenderer : IDisposable
{
    private const int DeckTexSize = 256;
    private const int OceanTexSize = 256;

    private (CarrierPaletteId Palette, bool Night)? _deckTexKey;
    private ImageTexture? _deckTexture;

    private (CarrierPaletteId Palette, bool Night, int SeaBucket)? _oceanTexKey;
    private ImageTexture? _oceanTexture;

    public readonly record struct HullMetrics(
        GodotVec2 Center,
        float DeckW,
        float DeckH,
        bool IsStovl,
        bool IsStobar,
        bool IsFrench,
        bool IsFord,
        string HullNumber,
        GodotVec2[] DeckPoly);

    public void Dispose()
    {
        _deckTexture?.Dispose();
        _deckTexture = null;
        _deckTexKey = null;

        _oceanTexture?.Dispose();
        _oceanTexture = null;
        _oceanTexKey = null;
    }

    public static string GetHullNumber(CarrierClassId id) => id switch
    {
        CarrierClassId.NimitzCvn68 => "68",
        CarrierClassId.FordCvn78 => "78",
        CarrierClassId.QueenElizabethR08 => "R08",
        CarrierClassId.CharlesDeGaulleR91 => "R91",
        CarrierClassId.LiaoningCv16 => "16",
        _ => "CV"
    };

    public static HullMetrics ComputeHullMetrics(CarrierClassId id, LaunchSystem sys, GodotVec2 center, float deckH)
    {
        bool isStovl = sys == LaunchSystem.SkiJumpStovl;
        bool isStobar = sys == LaunchSystem.SkiJumpStobar;
        bool isFrench = id == CarrierClassId.CharlesDeGaulleR91;
        bool isFord = id == CarrierClassId.FordCvn78;
        float widthRatio = id switch
        {
            CarrierClassId.QueenElizabethR08 => 0.435f,
            CarrierClassId.FordCvn78 => 0.41f,
            CarrierClassId.CharlesDeGaulleR91 => 0.37f,
            CarrierClassId.LiaoningCv16 => 0.405f,
            _ => 0.39f
        };
        float deckW = deckH * widthRatio;
        GodotVec2[] deckPoly = BuildCarrierDeckPoly(center, deckW, deckH, id, isStovl, isStobar);
        return new HullMetrics(center, deckW, deckH, isStovl, isStobar, isFrench, isFord, GetHullNumber(id), deckPoly);
    }

    public static GodotVec2[] BuildCarrierDeckPoly(
        GodotVec2 c, float w, float h, CarrierClassId id, bool isStovl, bool isStobar)
    {
        if (isStovl)
        {
            // Queen Elizabeth (R08): broad rectangular hull with port-shifted ski-jump bow
            return new[]
            {
                c + new GodotVec2(-w * 0.25f, -h * 0.50f),
                c + new GodotVec2(w * 0.16f, -h * 0.50f),
                c + new GodotVec2(w * 0.47f, -h * 0.26f),
                c + new GodotVec2(w * 0.50f, h * 0.47f),
                c + new GodotVec2(w * 0.44f, h * 0.50f),
                c + new GodotVec2(-w * 0.44f, h * 0.50f),
                c + new GodotVec2(-w * 0.50f, h * 0.46f),
                c + new GodotVec2(-w * 0.50f, -h * 0.24f)
            };
        }
        if (isStobar)
        {
            // Liaoning (CV-16): wide swept ski-jump bow + pronounced angled waist
            return new[]
            {
                c + new GodotVec2(-w * 0.22f, -h * 0.50f),
                c + new GodotVec2(w * 0.20f, -h * 0.48f),
                c + new GodotVec2(w * 0.45f, -h * 0.22f),
                c + new GodotVec2(w * 0.50f, h * 0.04f),
                c + new GodotVec2(w * 0.48f, h * 0.47f),
                c + new GodotVec2(w * 0.42f, h * 0.50f),
                c + new GodotVec2(-w * 0.42f, h * 0.50f),
                c + new GodotVec2(-w * 0.50f, h * 0.44f),
                c + new GodotVec2(-w * 0.58f, -h * 0.07f),
                c + new GodotVec2(-w * 0.36f, -h * 0.42f)
            };
        }
        if (id == CarrierClassId.FordCvn78)
        {
            // Ford (CVN-78): wider aft deck, slightly sharper angled waist
            return new[]
            {
                c + new GodotVec2(-w * 0.06f, -h * 0.50f),
                c + new GodotVec2(w * 0.22f, -h * 0.47f),
                c + new GodotVec2(w * 0.44f, -h * 0.24f),
                c + new GodotVec2(w * 0.50f, h * 0.02f),
                c + new GodotVec2(w * 0.52f, h * 0.47f),
                c + new GodotVec2(w * 0.45f, h * 0.50f),
                c + new GodotVec2(-w * 0.45f, h * 0.50f),
                c + new GodotVec2(-w * 0.51f, h * 0.44f),
                c + new GodotVec2(-w * 0.60f, -h * 0.06f),
                c + new GodotVec2(-w * 0.34f, -h * 0.44f)
            };
        }
        // Nimitz (CVN-68) & Charles de Gaulle (R91)
        float waistFlare = id == CarrierClassId.CharlesDeGaulleR91 ? 0.55f : 0.58f;
        return new[]
        {
            c + new GodotVec2(-w * 0.03f, -h * 0.50f),
            c + new GodotVec2(w * 0.20f, -h * 0.46f),
            c + new GodotVec2(w * 0.42f, -h * 0.24f),
            c + new GodotVec2(w * 0.49f, -h * 0.02f),
            c + new GodotVec2(w * 0.50f, h * 0.47f),
            c + new GodotVec2(w * 0.43f, h * 0.50f),
            c + new GodotVec2(-w * 0.43f, h * 0.50f),
            c + new GodotVec2(-w * 0.50f, h * 0.44f),
            c + new GodotVec2(-w * waistFlare, -h * 0.08f),
            c + new GodotVec2(-w * 0.31f, -h * 0.45f)
        };
    }

    // -------------------------------------------------------------------------
    // Procedural ImageTexture Caches
    // -------------------------------------------------------------------------

    private void EnsureDeckTexture(CarrierPalette palette, bool isNight)
    {
        var key = (palette.Id, isNight);
        if (_deckTexture != null && _deckTexKey == key) return;

        _deckTexture?.Dispose();
        bool hc = palette.Id == CarrierPaletteId.AltoContraste;
        Color baseCol = hc ? palette.Deck : (isNight ? palette.Deck.Darkened(0.28f) : palette.Deck);

        var img = Image.CreateEmpty(DeckTexSize, DeckTexSize, false, Image.Format.Rgba8);
        for (int y = 0; y < DeckTexSize; y++)
        {
            bool hSeam = (y % 32) == 0;
            bool hSeamHi = (y % 32) == 1;
            float vFrac = y / (float)DeckTexSize;

            for (int x = 0; x < DeckTexSize; x++)
            {
                bool vSeam = (x % 32) == 0;
                bool vSeamHi = (x % 32) == 1;
                float uFrac = x / (float)DeckTexSize;

                float r = baseCol.R;
                float g = baseCol.G;
                float b = baseCol.B;

                if (!hc)
                {
                    // Deterministic non-skid grit & slight steel plate variation
                    int pxId = (x / 32) * 31 + (y / 32) * 17;
                    float plateBias = (HashFloat(pxId, 11) - 0.5f) * 0.045f;
                    float grit = (HashFloat(x, y) - 0.5f) * 0.075f;
                    float microWave = MathF.Sin(y * 0.45f + HashFloat(x >> 2, y >> 2) * 1.5f) * 0.012f;

                    float delta = plateBias + grit + microWave;
                    r += delta;
                    g += delta;
                    b += delta * 1.05f;

                    // Subtle diagonal wear / rubber tire-skid sheen across landing lane
                    float laneDist = MathF.Abs((uFrac - 0.44f) + (vFrac - 0.50f) * 0.32f);
                    if (laneDist < 0.20f)
                    {
                        float skidMask = (1f - laneDist / 0.20f);
                        float streak = MathF.Pow(0.5f + 0.5f * MathF.Sin((uFrac * 95f + vFrac * 30f)), 4f);
                        float tireDark = skidMask * streak * (vFrac > 0.22f && vFrac < 0.88f ? 0.085f : 0.03f);
                        r -= tireDark;
                        g -= tireDark;
                        b -= tireDark * 0.9f;
                    }

                    // Weathered oil/exhaust blotches
                    float patch = HashFloat(x / 12, y / 12);
                    if (patch > 0.82f)
                    {
                        float oil = (patch - 0.82f) * 0.22f;
                        r -= oil;
                        g -= oil;
                        b -= oil * 0.8f;
                    }

                    // Subtle beveled steel panel seams
                    if (hSeam || vSeam)
                    {
                        r -= 0.045f;
                        g -= 0.045f;
                        b -= 0.045f;
                    }
                    else if (hSeamHi || vSeamHi)
                    {
                        r += 0.025f;
                        g += 0.025f;
                        b += 0.03f;
                    }
                }
                else
                {
                    // High contrast: crisp low-noise steel grid for readability
                    float grid = ((x % 32) == 0 || (y % 32) == 0) ? 0.09f : 0f;
                    float fine = (HashFloat(x, y) - 0.5f) * 0.02f;
                    r += grid + fine;
                    g += grid + fine;
                    b += grid + fine;
                }

                img.SetPixel(x, y, new Color(
                    Math.Clamp(r, 0f, 1f),
                    Math.Clamp(g, 0f, 1f),
                    Math.Clamp(b, 0f, 1f),
                    1f));
            }
        }

        _deckTexture = ImageTexture.CreateFromImage(img);
        _deckTexKey = key;
    }

    private void EnsureOceanTexture(CarrierPalette palette, bool isNight, int seaState)
    {
        int seaBucket = seaState <= 2 ? 0 : seaState <= 4 ? 1 : 2;
        var key = (palette.Id, isNight, seaBucket);
        if (_oceanTexture != null && _oceanTexKey == key) return;

        _oceanTexture?.Dispose();
        bool hc = palette.Id == CarrierPaletteId.AltoContraste;
        Color baseSea = palette.Sea;
        if (!hc)
        {
            if (isNight) baseSea = baseSea.Darkened(0.32f);
            if (seaBucket == 2) baseSea = baseSea.Lerp(new Color("#182C3C"), 0.28f);
        }

        Color deepCol = hc ? baseSea : baseSea.Darkened(0.24f);
        Color crestCol = hc ? baseSea.Lightened(0.22f) : baseSea.Lightened(0.18f + seaBucket * 0.05f);

        var img = Image.CreateEmpty(OceanTexSize, OceanTexSize, false, Image.Format.Rgba8);
        const float tau = MathF.PI * 2f;
        for (int y = 0; y < OceanTexSize; y++)
        {
            float v = y / (float)OceanTexSize;
            for (int x = 0; x < OceanTexSize; x++)
            {
                float u = x / (float)OceanTexSize;

                // Seamless periodic wave height field (wraps cleanly at edges)
                float w1 = MathF.Sin((u * 3f + v * 2f) * tau);
                float w2 = MathF.Sin((u * 2f - v * 5f) * tau + 1.1f);
                float w3 = MathF.Sin((u * 6f + v * 7f) * tau + 2.4f);
                float w4 = MathF.Cos((u * 9f - v * 4f) * tau + 0.5f);
                float swell = (w1 * 0.40f + w2 * 0.30f + w3 * 0.20f + w4 * 0.10f);

                // Subtle derivative for pseudo-normal directional light from upper-left
                float nx = MathF.Cos((u * 3f + v * 2f) * tau) * 0.45f + MathF.Cos((u * 6f + v * 7f) * tau + 2.4f) * 0.25f;
                float shade = swell * 0.5f + nx * 0.35f;

                Color col;
                if (hc)
                {
                    float band = MathF.Abs(swell) > 0.72f ? 0.18f : 0f;
                    col = new Color(
                        Math.Clamp(baseSea.R + band * 0.55f, 0f, 1f),
                        Math.Clamp(baseSea.G + band * 0.75f, 0f, 1f),
                        Math.Clamp(baseSea.B + band, 0f, 1f),
                        1f);
                }
                else
                {
                    float t = Math.Clamp(0.5f + shade * (0.48f + seaBucket * 0.14f), 0f, 1f);
                    col = deepCol.Lerp(crestCol, t);

                    // Subtle fine seafoam micro-crests in moderate/rough states
                    float crestThreshold = seaBucket == 0 ? 0.88f : seaBucket == 1 ? 0.80f : 0.72f;
                    if (swell > crestThreshold)
                    {
                        float foamAmt = (swell - crestThreshold) / (1f - crestThreshold);
                        float speckle = 0.5f + 0.5f * HashFloat(x, y);
                        float alpha = foamAmt * speckle * (0.20f + seaBucket * 0.14f);
                        col = col.Lerp(new Color(0.84f, 0.93f, 1.0f), alpha);
                    }
                }

                img.SetPixel(x, y, col);
            }
        }

        _oceanTexture = ImageTexture.CreateFromImage(img);
        _oceanTexKey = key;
    }

    private static float HashFloat(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFu) / 65535f;
        }
    }

    // -------------------------------------------------------------------------
    // Ocean, Kelvin Bow Spray & Churning Stern Wake
    // -------------------------------------------------------------------------

    public void DrawOcean(
        CanvasItem ci,
        GodotVec2 size,
        CarrierPalette palette,
        bool isNight,
        int seaState,
        float shipSpeedKnots,
        double animTime,
        bool reducedMotion)
    {
        if (size.X <= 1f || size.Y <= 1f) return;
        EnsureOceanTexture(palette, isNight, seaState);
        bool hc = palette.Id == CarrierPaletteId.AltoContraste;

        float spdNorm = Math.Clamp(shipSpeedKnots / 30f, 0.12f, 1.25f);
        float tile = 256f;
        float scrollY = reducedMotion ? 0f : (float)((animTime * (22f + spdNorm * 72f)) % tile);
        float scrollX = reducedMotion ? 0f : (float)((animTime * 4f) % tile);

        if (_oceanTexture != null)
        {
            int cols = (int)MathF.Ceiling(size.X / tile) + 2;
            int rows = (int)MathF.Ceiling(size.Y / tile) + 2;
            for (int r = -1; r < rows; r++)
            {
                float y = r * tile + scrollY;
                for (int c = -1; c < cols; c++)
                {
                    float x = c * tile + scrollX;
                    ci.DrawTextureRect(_oceanTexture, new Rect2(x, y, tile, tile), false);
                }
            }
        }

        // Dynamic wave glints & foam whitecaps
        Color crestCol = hc
            ? new Color(0.55f, 0.72f, 0.90f, 0.25f)
            : isNight
                ? new Color(0.65f, 0.80f, 0.95f, 0.22f + seaState * 0.02f)
                : new Color(0.88f, 0.95f, 1.0f, 0.26f + seaState * 0.028f);

        float whitecapScroll = reducedMotion ? 0f : (float)(animTime * (30f + spdNorm * 82f));
        int waveRows = 14 + seaState;
        for (int r = 0; r < waveRows; r++)
        {
            float baseY = (r * (size.Y / waveRows) + whitecapScroll) % size.Y;
            for (int k = 0; k < 5; k++)
            {
                float hx = HashFloat(r * 7 + k, k * 13 + 3);
                float x = ((k * (size.X / 5f)) + hx * 110f) % (size.X + 40f) - 20f;
                float len = 16f + seaState * 3.8f + hx * 12f;
                float yOff = MathF.Sin((float)animTime * 2f + r + k) * (reducedMotion ? 0f : 1.5f);
                ci.DrawLine(
                    new GodotVec2(x, baseY + yOff),
                    new GodotVec2(x + len, baseY + yOff + (seaState >= 5 ? 3f : 0f)),
                    crestCol,
                    seaState >= 6 ? 2.1f : 1.3f);
            }
        }

        // Subtle atmospheric vignette / moonlight sheen for depth
        if (!hc)
        {
            Color edgeTint = isNight
                ? new Color(0.0f, 0.02f, 0.06f, 0.30f)
                : new Color(0.02f, 0.08f, 0.16f, 0.16f);
            ci.DrawRect(new Rect2(0, 0, size.X, 42f), edgeTint, filled: true);
            ci.DrawRect(new Rect2(0, size.Y - 38f, size.X, 38f), edgeTint, filled: true);
        }
    }

    public void DrawCarrierWake(
        CanvasItem ci,
        HullMetrics m,
        GodotVec2 viewSize,
        float shipSpeedKnots,
        double animTime,
        bool reducedMotion,
        CarrierPalette palette,
        bool isNight)
    {
        float spdNorm = Math.Clamp(shipSpeedKnots / 30f, 0.12f, 1.3f);
        float pulseT = reducedMotion ? 0f : (float)(animTime * (0.65 + spdNorm * 0.65));
        float foamAlphaBase = palette.Id == CarrierPaletteId.AltoContraste
            ? 0.65f
            : isNight ? 0.24f + spdNorm * 0.18f : 0.34f + spdNorm * 0.22f;

        GodotVec2 bow = m.IsStovl || m.IsStobar
            ? m.Center + new GodotVec2(-m.DeckW * 0.04f, -m.DeckH * 0.50f)
            : m.Center + new GodotVec2(0f, -m.DeckH * 0.50f);
        GodotVec2 stern = m.Center + new GodotVec2(0f, m.DeckH * 0.49f);

        // 1. Kelvin V-bow spray diverging cleanly past both flanks
        float vSpread = m.DeckW * (0.95f + spdNorm * 0.45f);
        float vLen = m.DeckH * 1.15f + viewSize.Y * 0.22f;
        for (int side = -1; side <= 1; side += 2)
        {
            GodotVec2 tip = bow + new GodotVec2(side * (m.DeckW * 0.18f), m.DeckH * 0.05f);
            GodotVec2 mid = bow + new GodotVec2(side * (m.DeckW * 0.58f), m.DeckH * 0.44f);
            GodotVec2 end = bow + new GodotVec2(side * (vSpread * 1.15f), vLen);

            // Outer translucent wake arm
            GodotVec2[] armPoly =
            {
                tip + new GodotVec2(side * 2f, -2f),
                mid + new GodotVec2(side * 12f, 0f),
                end + new GodotVec2(side * 34f, 0f),
                end - new GodotVec2(side * 10f, 0f),
                mid - new GodotVec2(side * 3f, 0f),
                tip - new GodotVec2(side * 2f, 0f)
            };
            ci.DrawColoredPolygon(armPoly, new Color(0.84f, 0.94f, 1.0f, foamAlphaBase * 0.42f));

            // Sharp white Kelvin crest line
            ci.DrawPolyline(new[] { tip, mid, end },
                new Color(0.95f, 0.98f, 1.0f, foamAlphaBase * 0.72f), 2.1f);

            // Animated bow curl foam puffs
            for (int p = 0; p < 7; p++)
            {
                float frac = ((p / 7f) + pulseT * 0.55f) % 1f;
                GodotVec2 pos = frac < 0.4f
                    ? tip.Lerp(mid, frac / 0.4f)
                    : mid.Lerp(end, (frac - 0.4f) / 0.6f);
                float rad = (3.5f + frac * 11f) * (0.7f + spdNorm * 0.4f);
                ci.DrawCircle(pos + new GodotVec2(side * (frac * 5f), 0f), rad,
                    new Color(0.95f, 0.98f, 1.0f, (1f - frac) * foamAlphaBase * 0.55f));
            }
        }

        // Bow cutwater mustache splash right at the stem
        float splashW = m.DeckW * (0.28f + spdNorm * 0.08f);
        ci.DrawArc(bow + new GodotVec2(0f, 6f), splashW * 0.52f, MathF.PI * 1.12f, MathF.PI * 1.88f, 14,
            new Color(0.96f, 0.99f, 1.0f, foamAlphaBase * 0.85f), 3.4f);
        ci.DrawCircle(bow + new GodotVec2(0f, 4f), 6.5f + spdNorm * 3f,
            new Color(0.96f, 0.99f, 1.0f, foamAlphaBase * 0.60f));

        // 2. Side waterline hull turbulence
        GodotVec2 portStart = m.Center + new GodotVec2(-m.DeckW * 0.52f, -m.DeckH * 0.14f);
        GodotVec2 portEnd = m.Center + new GodotVec2(-m.DeckW * 0.51f, m.DeckH * 0.49f);
        GodotVec2 stbdStart = m.Center + new GodotVec2(m.DeckW * 0.50f, -m.DeckH * 0.16f);
        GodotVec2 stbdEnd = m.Center + new GodotVec2(m.DeckW * 0.53f, m.DeckH * 0.49f);
        ci.DrawLine(portStart, portEnd, new Color(0.90f, 0.96f, 1.0f, foamAlphaBase * 0.45f), 2.4f);
        ci.DrawLine(stbdStart, stbdEnd, new Color(0.90f, 0.96f, 1.0f, foamAlphaBase * 0.48f), 2.8f);

        // 3. Churning twin-propeller stern wake
        float wakeLen = Math.Max(140f, viewSize.Y * 0.34f);
        float sternHalfW = m.DeckW * 0.42f;
        float farHalfW = m.DeckW * (0.68f + spdNorm * 0.42f);

        // Outer milky wake wash
        GodotVec2[] outerWake =
        {
            stern + new GodotVec2(-sternHalfW, -4f),
            stern + new GodotVec2(sternHalfW, -4f),
            stern + new GodotVec2(farHalfW * 1.25f, wakeLen),
            stern + new GodotVec2(-farHalfW * 1.25f, wakeLen)
        };
        ci.DrawColoredPolygon(outerWake, new Color(0.76f, 0.90f, 0.98f, foamAlphaBase * 0.46f));

        // Inner twin-propeller turbulent streams
        for (int prop = -1; prop <= 1; prop += 2)
        {
            float ox = prop * m.DeckW * 0.18f;
            float spreadX = prop * m.DeckW * (0.28f + spdNorm * 0.12f);
            GodotVec2[] propStream =
            {
                stern + new GodotVec2(ox - 10f, -2f),
                stern + new GodotVec2(ox + 10f, -2f),
                stern + new GodotVec2(spreadX + 26f, wakeLen * 0.92f),
                stern + new GodotVec2(spreadX - 26f, wakeLen * 0.92f)
            };
            ci.DrawColoredPolygon(propStream, new Color(0.94f, 0.98f, 1.0f, foamAlphaBase * 0.48f));
        }

        // Rolling transverse frothy wake bars behind transom
        for (int k = 0; k < 8; k++)
        {
            float frac = ((k / 8f) + pulseT * 0.42f) % 1f;
            float wy = stern.Y + frac * wakeLen;
            float spread = Mathf.Lerp(sternHalfW * 0.85f, farHalfW * 1.15f, frac);
            float alpha = (1f - frac) * foamAlphaBase * 0.72f;
            ci.DrawLine(new GodotVec2(stern.X - spread, wy), new GodotVec2(stern.X + spread, wy),
                new Color(0.96f, 0.99f, 1.0f, alpha), 3.0f - frac * 1.2f);
            // Bright twin boil eddies close to transom
            if (frac < 0.45f)
            {
                float r = 6f + frac * 14f;
                ci.DrawCircle(new GodotVec2(stern.X - m.DeckW * 0.19f - frac * 10f, wy), r,
                    new Color(1f, 1f, 1f, alpha * 0.55f));
                ci.DrawCircle(new GodotVec2(stern.X + m.DeckW * 0.19f + frac * 10f, wy), r,
                    new Color(1f, 1f, 1f, alpha * 0.55f));
            }
        }
    }

    // -------------------------------------------------------------------------
    // 2.5D Hull Freeboard, Waterline Flare, Sponsons & Flight Deck Surface
    // -------------------------------------------------------------------------

    public void DrawCarrierHullAndDeck(
        CanvasItem ci,
        HullMetrics m,
        CarrierClassId id,
        CarrierPalette palette,
        bool isNight,
        double animTime,
        bool reducedMotion,
        Font? font)
    {
        EnsureDeckTexture(palette, isNight);
        bool hc = palette.Id == CarrierPaletteId.AltoContraste;
        GodotVec2[] hull = m.DeckPoly;

        // 1. Multi-layer cast shadow falling south-east onto the ocean (gives 2.5D height)
        GodotVec2[] farShadow = hull.Select(p => p + new GodotVec2(14f, 18f)).ToArray();
        GodotVec2[] nearShadow = hull.Select(p => p + new GodotVec2(7f, 10f)).ToArray();
        ci.DrawColoredPolygon(farShadow, new Color(0f, 0f, 0f, hc ? 0.25f : 0.24f));
        ci.DrawColoredPolygon(nearShadow, new Color(0f, 0f, 0f, hc ? 0.45f : 0.42f));

        // 2. Lower hull steel freeboard & waterline flare skirt (visible on starboard, stern, and bow flanks)
        Color hullSteel = hc ? new Color("#404040") : (isNight ? new Color("#2E3A47") : new Color("#4C5A6B"));
        Color hullDark = hullSteel.Darkened(0.32f);
        Color bootTop = hc ? new Color("#CC2222") : new Color("#7D2A2E");

        // Waterline boot-topping strip peeking just beneath hull flare
        GodotVec2[] bootPoly = hull.Select(p =>
        {
            float dx = p.X >= m.Center.X ? 6.5f : 1.5f;
            float dy = p.Y >= m.Center.Y ? 9.5f : 2.5f;
            return p + new GodotVec2(dx, dy);
        }).ToArray();
        ci.DrawColoredPolygon(bootPoly, bootTop);

        // Sloped steel freeboard hull skirt
        GodotVec2[] freeboardPoly = hull.Select(p =>
        {
            float dx = p.X >= m.Center.X ? 4.8f : -0.8f;
            float dy = p.Y >= m.Center.Y ? 6.8f : 1.2f;
            return p + new GodotVec2(dx, dy);
        }).ToArray();
        ci.DrawColoredPolygon(freeboardPoly, hullSteel);

        // Vertical hull rib shading lines along starboard & stern overhang
        for (int i = 0; i < hull.Length; i++)
        {
            GodotVec2 a = hull[i];
            GodotVec2 b = freeboardPoly[i];
            if (b.X > a.X + 2f || b.Y > a.Y + 3f)
            {
                ci.DrawLine(a, b, hullDark, 1.4f);
            }
        }
        // Stern transom wall detail
        ci.DrawLine(
            new GodotVec2(m.Center.X - m.DeckW * 0.40f, m.Center.Y + m.DeckH * 0.50f + 3f),
            new GodotVec2(m.Center.X + m.DeckW * 0.40f, m.Center.Y + m.DeckH * 0.50f + 3f),
            hullDark, 2.2f);
        // Subtle hull seam highlight on starboard freeboard
        ci.DrawPolyline(freeboardPoly.Append(freeboardPoly[0]).ToArray(), hullSteel.Lightened(0.18f), 1.0f);

        // 3. Side sponsons, CIWS Phalanx, RAM/SAM launchers, catwalks, safety netting & life rafts
        DrawSponsonsAndDefenses(ci, m, id, palette, isNight);

        // 4. Deck-edge elevators with dark recessed hangar shafts & yellow/black hazard borders
        DrawElevators25D(ci, m, id, palette, isNight);

        // 5. Main Flight Deck polygon textured with cached non-skid steel ImageTexture
        if (_deckTexture != null)
        {
            float minX = hull.Min(p => p.X);
            float maxX = hull.Max(p => p.X);
            float minY = hull.Min(p => p.Y);
            float maxY = hull.Max(p => p.Y);
            float spanX = Math.Max(1f, maxX - minX);
            float spanY = Math.Max(1f, maxY - minY);
            var uvs = hull.Select(p => new GodotVec2(
                Math.Clamp((p.X - minX) / spanX, 0.002f, 0.998f),
                Math.Clamp((p.Y - minY) / spanY, 0.002f, 0.998f))).ToArray();
            var cols = Enumerable.Repeat(Colors.White, hull.Length).ToArray();
            ci.DrawPolygon(hull, cols, uvs, _deckTexture);
        }
        else
        {
            ci.DrawColoredPolygon(hull, palette.Deck);
        }

        // Subtle weathering tire-skid marks directly across the angled touchdown lane
        if (!m.IsStovl)
        {
            DrawTouchdownTireMarks(ci, m, hc, isNight);
        }

        // Subtle 2.5D coaming / sunlit deck-edge bevel highlight (port/bow lit, starboard/stern shaded)
        for (int i = 0; i < hull.Length; i++)
        {
            GodotVec2 a = hull[i];
            GodotVec2 b = hull[(i + 1) % hull.Length];
            GodotVec2 mid = (a + b) * 0.5f;
            bool sunlit = (mid.X - m.Center.X) < m.DeckW * 0.1f && (mid.Y - m.Center.Y) < m.DeckH * 0.1f;
            Color edgeCol = hc
                ? palette.Border
                : sunlit
                    ? palette.Border.Lightened(0.25f)
                    : palette.Border.Darkened(0.32f);
            ci.DrawLine(a, b, edgeCol, hc ? 2.8f : 2.2f);
        }

        // Inner deck-edge white safety stripe slightly inset
        Color safetyTrim = hc ? Colors.White : new Color(0.88f, 0.90f, 0.93f, 0.36f);
        GodotVec2[] innerPoly = hull.Select(p => m.Center.Lerp(p, 0.955f)).ToArray();
        ci.DrawPolyline(innerPoly.Append(innerPoly[0]).ToArray(), safetyTrim, 1.0f);

        // 6. Raised Ski-Jump ramp for STOVL (QE) / STOBAR (Liaoning)
        if (m.IsStovl || m.IsStobar)
        {
            DrawSkiJumpRamp(ci, m, palette, font, isNight);
        }
    }

    private static void DrawTouchdownTireMarks(CanvasItem ci, HullMetrics m, bool hc, bool isNight)
    {
        if (hc) return;
        GodotVec2 angleStart = m.Center + new GodotVec2(m.DeckW * 0.04f, m.DeckH * 0.44f);
        GodotVec2 angleEnd = m.Center + new GodotVec2(-m.DeckW * 0.38f, -m.DeckH * 0.34f);
        GodotVec2 dir = (angleEnd - angleStart).Normalized();
        GodotVec2 perp = new(-dir.Y, dir.X);
        float alpha = isNight ? 0.16f : 0.24f;
        Color rubber = new(0.05f, 0.06f, 0.08f, alpha);

        // Twin main-gear touchdown streaks across the arresting wire zone
        for (int s = -1; s <= 1; s += 2)
        {
            GodotVec2 p0 = angleStart + dir * (m.DeckH * 0.07f) + perp * (s * m.DeckW * 0.045f);
            GodotVec2 p1 = angleStart + dir * (m.DeckH * 0.44f) + perp * (s * m.DeckW * 0.040f);
            ci.DrawLine(p0, p1, rubber, 7f);
            ci.DrawLine(p0 + perp * (s * 3.5f), p1 + perp * (s * 3.5f), new Color(rubber.R, rubber.G, rubber.B, alpha * 0.55f), 4f);
        }
        // Subtle nose-gear rollout smear
        ci.DrawLine(
            angleStart + dir * (m.DeckH * 0.16f),
            angleEnd - dir * (m.DeckH * 0.10f),
            new Color(rubber.R, rubber.G, rubber.B, alpha * 0.42f), 3.5f);
    }

    private static void DrawSkiJumpRamp(CanvasItem ci, HullMetrics m, CarrierPalette palette, Font? font, bool isNight)
    {
        GodotVec2[] ramp = m.IsStovl
            ? new[]
            {
                m.Center + new GodotVec2(-m.DeckW * 0.25f, -m.DeckH * 0.50f),
                m.Center + new GodotVec2(m.DeckW * 0.16f, -m.DeckH * 0.50f),
                m.Center + new GodotVec2(m.DeckW * 0.18f, -m.DeckH * 0.24f),
                m.Center + new GodotVec2(-m.DeckW * 0.29f, -m.DeckH * 0.24f)
            }
            : new[]
            {
                m.Center + new GodotVec2(-m.DeckW * 0.22f, -m.DeckH * 0.50f),
                m.Center + new GodotVec2(m.DeckW * 0.18f, -m.DeckH * 0.48f),
                m.Center + new GodotVec2(m.DeckW * 0.20f, -m.DeckH * 0.24f),
                m.Center + new GodotVec2(-m.DeckW * 0.28f, -m.DeckH * 0.24f)
            };

        Color baseCol = isNight ? palette.Deck.Darkened(0.10f) : palette.Deck.Lightened(0.05f);
        Color crestCol = palette.Deck.Lightened(palette.Id == CarrierPaletteId.AltoContraste ? 0.24f : 0.28f);

        // Stepped curvature shading strips climbing up toward the bow lip
        int bands = 7;
        for (int b = 0; b < bands; b++)
        {
            float t0 = b / (float)bands;
            float t1 = (b + 1) / (float)bands;
            GodotVec2 bl = ramp[3].Lerp(ramp[0], t0);
            GodotVec2 br = ramp[2].Lerp(ramp[1], t0);
            GodotVec2 tr = ramp[2].Lerp(ramp[1], t1);
            GodotVec2 tl = ramp[3].Lerp(ramp[0], t1);
            // Ease-in curve brightness simulates upward ramp slope catching sky light
            float k = t0 * t0;
            ci.DrawColoredPolygon(new[] { bl, br, tr, tl }, baseCol.Lerp(crestCol, k));
            if (b > 0)
            {
                ci.DrawLine(bl, br, new Color(1f, 1f, 1f, 0.08f + k * 0.10f), 1.0f);
            }
        }

        // Side raised curb walls casting inward shadow
        ci.DrawLine(ramp[3], ramp[0], palette.Warn, 2.2f);
        ci.DrawLine(ramp[2], ramp[1], palette.Warn, 2.2f);
        ci.DrawLine(ramp[0], ramp[1], Colors.White, 3.0f);

        // Painted centerline runway guides on ramp
        GodotVec2 botMid = (ramp[3] + ramp[2]) * 0.5f;
        GodotVec2 topMid = (ramp[0] + ramp[1]) * 0.5f;
        ci.DrawDashedLine(botMid, topMid, palette.Warn, 2.4f, 8f);
        if (font != null)
        {
            ci.DrawString(font, botMid + new GodotVec2(-26f, -m.DeckH * 0.07f), "SKI-JUMP",
                HorizontalAlignment.Left, -1, 10, palette.Warn);
        }
    }

    private static void DrawSponsonsAndDefenses(
        CanvasItem ci, HullMetrics m, CarrierClassId id, CarrierPalette palette, bool isNight)
    {
        Color deckMetal = palette.Id == CarrierPaletteId.AltoContraste
            ? new Color("#333333")
            : isNight ? new Color("#263342") : new Color("#3F4E5F");
        Color trim = palette.Border.Darkened(0.20f);
        Color netColor = new(0.10f, 0.13f, 0.17f, 0.85f);
        Color netWire = new(0.65f, 0.72f, 0.80f, 0.36f);

        // Helper for armored sponson + net walkway
        void DrawNetCatwalk(GodotVec2 a, GodotVec2 b, float depthOut, float sideSign)
        {
            GodotVec2 off = new(sideSign * depthOut, 0f);
            GodotVec2[] q = { a, b, b + off, a + off };
            ci.DrawColoredPolygon(q, netColor);
            ci.DrawPolyline(q.Append(q[0]).ToArray(), trim, 1.0f);
            // Cross-hatch safety netting
            int ticks = Math.Max(2, (int)(a.DistanceTo(b) / 9f));
            for (int t = 1; t < ticks; t++)
            {
                float f = t / (float)ticks;
                GodotVec2 p0 = a.Lerp(b, f);
                ci.DrawLine(p0, p0 + off, netWire, 0.8f);
            }
            // Clustered white life-raft canisters along outer rack
            for (int t = 1; t < ticks; t += 3)
            {
                float f = t / (float)ticks;
                GodotVec2 rPos = a.Lerp(b, f) + off * 0.65f;
                ci.DrawRect(new Rect2(rPos - new GodotVec2(2.2f, 4.0f), new GodotVec2(4.4f, 8.0f)),
                    new Color("#E2E8F0"), filled: true);
                ci.DrawRect(new Rect2(rPos - new GodotVec2(2.2f, 4.0f), new GodotVec2(4.4f, 8.0f)),
                    new Color("#334155"), filled: false, width: 0.7f);
            }
        }

        // Port & Starboard catwalk safety netting + life rafts
        DrawNetCatwalk(
            m.Center + new GodotVec2(-m.DeckW * 0.50f, m.DeckH * 0.16f),
            m.Center + new GodotVec2(-m.DeckW * 0.49f, m.DeckH * 0.43f),
            9.5f, -1f);
        DrawNetCatwalk(
            m.Center + new GodotVec2(-m.DeckW * 0.46f, -m.DeckH * 0.25f),
            m.Center + new GodotVec2(-m.DeckW * 0.55f, -m.DeckH * 0.08f),
            8.5f, -1f);
        DrawNetCatwalk(
            m.Center + new GodotVec2(m.DeckW * 0.47f, -m.DeckH * 0.06f),
            m.Center + new GodotVec2(m.DeckW * 0.49f, m.DeckH * 0.24f),
            9.0f, 1f);

        // Weapon sponsons (4 quarters tailored by class)
        var sponsons = id == CarrierClassId.QueenElizabethR08
            ? new (GodotVec2 Pos, float Side, bool Phalanx, bool Missile)[]
            {
                (m.Center + new GodotVec2(m.DeckW * 0.47f, -m.DeckH * 0.26f), 1f, true, false),
                (m.Center + new GodotVec2(-m.DeckW * 0.50f, -m.DeckH * 0.22f), -1f, true, false),
                (m.Center + new GodotVec2(m.DeckW * 0.50f, m.DeckH * 0.40f), 1f, true, false),
                (m.Center + new GodotVec2(-m.DeckW * 0.50f, m.DeckH * 0.43f), -1f, false, true)
            }
            : new (GodotVec2 Pos, float Side, bool Phalanx, bool Missile)[]
            {
                (m.Center + new GodotVec2(m.DeckW * 0.44f, -m.DeckH * 0.26f), 1f, true, true),
                (m.Center + new GodotVec2(-m.DeckW * 0.57f, -m.DeckH * 0.03f), -1f, true, true),
                (m.Center + new GodotVec2(m.DeckW * 0.51f, m.DeckH * 0.43f), 1f, true, false),
                (m.Center + new GodotVec2(-m.DeckW * 0.50f, m.DeckH * 0.43f), -1f, false, true)
            };

        foreach (var (pos, side, hasPhalanx, hasMissile) in sponsons)
        {
            GodotVec2 sSize = new(hasPhalanx && hasMissile ? 20f : 14f, hasPhalanx && hasMissile ? 28f : 18f);
            float sx = side > 0 ? pos.X - 4f : pos.X - sSize.X + 4f;
            var r = new Rect2(sx, pos.Y - sSize.Y * 0.5f, sSize.X, sSize.Y);
            // Shadow beneath sponson
            ci.DrawRect(new Rect2(r.Position + new GodotVec2(3f, 4f), r.Size), new Color(0f, 0f, 0f, 0.35f), filled: true);
            ci.DrawRect(r, deckMetal, filled: true);
            ci.DrawRect(r, trim, filled: false, width: 1.2f);

            if (hasPhalanx)
            {
                GodotVec2 pCenter = r.GetCenter() + new GodotVec2(side * 1.5f, hasMissile ? -6f : 0f);
                // Turret base
                ci.DrawCircle(pCenter, 5.2f, new Color("#1E293B"));
                // Iconic white CIWS Phalanx dome
                ci.DrawCircle(pCenter, 3.8f, new Color("#F1F5F9"));
                ci.DrawCircle(pCenter + new GodotVec2(-0.8f, -0.8f), 1.4f, Colors.White);
                // Mini gun barrel pointing outboard
                ci.DrawLine(pCenter, pCenter + new GodotVec2(side * 6.5f, -2.5f), new Color("#334155"), 1.6f);
            }
            if (hasMissile)
            {
                GodotVec2 mPos = r.GetCenter() + new GodotVec2(side * 1.5f, hasPhalanx ? 6.5f : 0f);
                var box = new Rect2(mPos - new GodotVec2(4.2f, 3.6f), new GodotVec2(8.4f, 7.2f));
                ci.DrawRect(box, new Color("#64748B"), filled: true);
                ci.DrawRect(box, new Color("#0F172A"), filled: false, width: 1.0f);
                // Cell grid indicating RAM / Sea Sparrow launcher
                ci.DrawLine(new GodotVec2(box.Position.X, mPos.Y), new GodotVec2(box.End.X, mPos.Y), new Color("#0F172A"), 0.8f);
                ci.DrawLine(new GodotVec2(mPos.X, box.Position.Y), new GodotVec2(mPos.X, box.End.Y), new Color("#0F172A"), 0.8f);
            }
        }
    }

    private static void DrawElevators25D(
        CanvasItem ci, HullMetrics m, CarrierClassId id, CarrierPalette palette, bool isNight)
    {
        float[] stbdY = id == CarrierClassId.FordCvn78
            ? new[] { -0.20f, 0.28f }
            : id == CarrierClassId.QueenElizabethR08
                ? new[] { -0.09f, 0.25f }
                : id == CarrierClassId.CharlesDeGaulleR91
                    ? new[] { -0.04f, 0.24f }
                    : new[] { -0.21f, 0.03f, 0.29f };

        void DrawSingleElevator(Rect2 r, bool starboard)
        {
            // Hangar shaft drop shadow
            ci.DrawRect(new Rect2(r.Position + new GodotVec2(5f, 7f), r.Size), new Color(0f, 0f, 0f, 0.42f), filled: true);
            // Outer steel frame
            Color platCol = isNight ? palette.SurfaceAlt.Darkened(0.22f) : palette.Deck.Darkened(0.06f);
            ci.DrawRect(r, platCol, filled: true);

            // Recessed dark hangar bay shaft depth along the inboard edge
            float shaftW = Math.Min(9f, r.Size.X * 0.30f);
            var shaftRect = starboard
                ? new Rect2(r.Position.X, r.Position.Y + 3f, shaftW, r.Size.Y - 6f)
                : new Rect2(r.End.X - shaftW, r.Position.Y + 3f, shaftW, r.Size.Y - 6f);
            ci.DrawRect(shaftRect, new Color(0.03f, 0.05f, 0.07f, 0.90f), filled: true);
            ci.DrawRect(new Rect2(shaftRect.Position.X + 2f, shaftRect.Position.Y + 2f, Math.Max(1f, shaftRect.Size.X - 4f), shaftRect.Size.Y - 4f),
                new Color(0.0f, 0.0f, 0.0f, 0.95f), filled: true);

            // Subtle steel decking ribs
            for (int k = 1; k <= 2; k++)
            {
                float ry = r.Position.Y + r.Size.Y * (k / 3f);
                ci.DrawLine(new GodotVec2(r.Position.X + 2f, ry), new GodotVec2(r.End.X - 2f, ry),
                    new Color(1f, 1f, 1f, 0.08f), 1f);
            }

            // Yellow/black diagonal hazard stripes along the three outer edges
            ci.DrawRect(r, palette.Warn, filled: false, width: 2.0f);
            int stripes = 4;
            for (int s = 0; s < stripes; s++)
            {
                float f = (s + 0.5f) / stripes;
                float sy = r.Position.Y + r.Size.Y * f;
                float edgeX = starboard ? r.End.X - 2f : r.Position.X + 2f;
                ci.DrawLine(new GodotVec2(edgeX, sy - 3f), new GodotVec2(edgeX, sy + 2f), Colors.Black, 2.0f);
            }
            // Blue perimeter marker light on outer corner
            GodotVec2 lc = starboard ? new GodotVec2(r.End.X, r.Position.Y + r.Size.Y * 0.5f) : new GodotVec2(r.Position.X, r.Position.Y + r.Size.Y * 0.5f);
            ci.DrawCircle(lc, 2.4f, new Color("#38BDF8"));
        }

        foreach (float fy in stbdY)
        {
            var r = new Rect2(m.Center.X + m.DeckW * 0.45f, m.Center.Y + m.DeckH * fy, m.DeckW * 0.145f, m.DeckH * 0.088f);
            DrawSingleElevator(r, starboard: true);
        }

        // Port aft elevator (not on QE R08 which has starboard-only twin lifts)
        if (id != CarrierClassId.QueenElizabethR08)
        {
            var portEl = new Rect2(m.Center.X - m.DeckW * 0.59f, m.Center.Y + m.DeckH * 0.07f, m.DeckW * 0.125f, m.DeckH * 0.086f);
            DrawSingleElevator(portEl, starboard: false);
        }
    }

    // -------------------------------------------------------------------------
    // Deck Markings: Hull Number, Arresting Wires, Catapults/JBDs & Lights
    // -------------------------------------------------------------------------

    public void DrawHullNumber(CanvasItem ci, HullMetrics m, CarrierPalette palette, Font? font)
    {
        if (font == null) return;
        GodotVec2 pos = m.IsStovl || m.IsStobar
            ? m.Center + new GodotVec2(m.DeckW * 0.15f, -m.DeckH * 0.13f)
            : m.Center + new GodotVec2(-m.DeckW * 0.08f, -m.DeckH * 0.15f);
        int size = m.HullNumber.Length >= 3 ? 22 : 28;
        Color ink = palette.Id == CarrierPaletteId.AltoContraste
            ? new Color(1f, 1f, 1f, 0.94f)
            : new Color(0.95f, 0.97f, 0.99f, 0.78f);
        // Dark painted drop-outline for authentic stenciled naval look
        GodotVec2 ts = font.GetStringSize(m.HullNumber, HorizontalAlignment.Center, -1, size);
        GodotVec2 drawPos = new(pos.X - ts.X * 0.5f, pos.Y + ts.Y * 0.25f);
        ci.DrawString(font, drawPos + new GodotVec2(1.5f, 1.5f), m.HullNumber, HorizontalAlignment.Left, -1, size, new Color(0f, 0f, 0f, 0.58f));
        ci.DrawString(font, drawPos, m.HullNumber, HorizontalAlignment.Left, -1, size, ink);
    }

    public void DrawArrestingWireDetail(
        CanvasItem ci, GodotVec2 wl, GodotVec2 wr, int wireIndex, CarrierPalette palette, Font? font)
    {
        // Recessed steel anchor deck plates at both cross-deck pendant ends
        var lp = new Rect2(wl - new GodotVec2(5f, 4f), new GodotVec2(10f, 8f));
        var rp = new Rect2(wr - new GodotVec2(5f, 4f), new GodotVec2(10f, 8f));
        ci.DrawRect(lp, new Color("#1E293B"), filled: true);
        ci.DrawRect(rp, new Color("#1E293B"), filled: true);
        ci.DrawRect(lp, palette.Warn, filled: false, width: 1.0f);
        ci.DrawRect(rp, palette.Warn, filled: false, width: 1.0f);

        // Cast wire shadow onto deck
        ci.DrawLine(wl + new GodotVec2(0f, 1.8f), wr + new GodotVec2(0f, 1.8f), new Color(0f, 0f, 0f, 0.45f), 2.4f);
        // Tensioned steel wire cable
        ci.DrawLine(wl, wr, new Color("#E2E8F0"), 2.1f);
        ci.DrawLine(wl, wr, new Color(1f, 1f, 1f, 0.65f), 0.9f);

        // Tension sheaves / pulley wheels
        ci.DrawCircle(wl, 3.0f, new Color("#475569"));
        ci.DrawCircle(wl, 1.6f, palette.Warn);
        ci.DrawCircle(wr, 3.0f, new Color("#475569"));
        ci.DrawCircle(wr, 1.6f, palette.Warn);

        if (font != null)
        {
            ci.DrawString(font, wr + new GodotVec2(7f, 4f), $"C{wireIndex + 1}",
                HorizontalAlignment.Left, -1, 9, palette.TextMuted);
        }
    }

    public void DrawCatapultAndJbd(
        CanvasItem ci,
        float cx,
        float cyTop,
        float cyBot,
        bool isStovlOrStobar,
        bool hasLoadedAircraft,
        bool available,
        bool justLaunched,
        CarrierPalette palette)
    {
        Color stateCol = !available ? palette.Warn : hasLoadedAircraft ? palette.Safe : palette.Border;

        if (!isStovlOrStobar)
        {
            // Recessed flush steel track trough
            var trench = new Rect2(cx - 4.2f, cyTop, 8.4f, cyBot - cyTop);
            ci.DrawRect(trench, new Color(0.11f, 0.14f, 0.18f, 0.85f), filled: true);
            // Inner shuttle slot
            ci.DrawLine(new GodotVec2(cx, cyTop), new GodotVec2(cx, cyBot), new Color(0.02f, 0.03f, 0.05f, 0.95f), 2.4f);
            // Side guide rails
            ci.DrawLine(new GodotVec2(cx - 3.6f, cyTop), new GodotVec2(cx - 3.6f, cyBot), stateCol, 1.3f);
            ci.DrawLine(new GodotVec2(cx + 3.6f, cyTop), new GodotVec2(cx + 3.6f, cyBot), stateCol, 1.3f);
            // Subtle tie-down/fastener ticks
            float span = cyBot - cyTop;
            for (int t = 1; t < 7; t++)
            {
                float ty = cyTop + span * (t / 7f);
                ci.DrawLine(new GodotVec2(cx - 5.5f, ty), new GodotVec2(cx - 3.6f, ty), new Color(1f, 1f, 1f, 0.18f), 1.0f);
                ci.DrawLine(new GodotVec2(cx + 3.6f, ty), new GodotVec2(cx + 5.5f, ty), new Color(1f, 1f, 1f, 0.18f), 1.0f);
            }
            // Launch shuttle block
            float shuttleY = hasLoadedAircraft ? cyBot - 16f : cyBot - 8f;
            ci.DrawRect(new Rect2(cx - 3.0f, shuttleY - 3.5f, 6.0f, 7.0f), new Color("#F8FAFC"), filled: true);
        }
        else
        {
            // Ski-jump launch spot track guide
            ci.DrawDashedLine(new GodotVec2(cx, cyBot), new GodotVec2(cx, cyTop), stateCol, 2.0f, 7f);
        }

        // Recessed Jet Blast Deflector (JBD) with hazard stripes
        var jbd = new Rect2(cx - 12.5f, cyBot + 1.5f, 25f, 7.5f);
        bool raised = hasLoadedAircraft || justLaunched;
        if (raised)
        {
            ci.DrawRect(new Rect2(jbd.Position + new GodotVec2(2f, 3f), jbd.Size), new Color(0f, 0f, 0f, 0.50f), filled: true);
        }
        ci.DrawRect(jbd, raised ? new Color("#475569") : new Color("#1E293B"), filled: true);
        // Diagonal yellow/black hazard stripes
        for (int s = 0; s < 5; s++)
        {
            float sx = jbd.Position.X + 2f + s * 4.6f;
            ci.DrawLine(new GodotVec2(sx, jbd.End.Y - 1f), new GodotVec2(sx + 2.5f, jbd.Position.Y + 1f),
                palette.Warn, 1.8f);
        }
        ci.DrawRect(jbd, stateCol, filled: false, width: 1.1f);
        // Subtle exhaust scorch mark directly behind JBD
        if (!isStovlOrStobar)
        {
            ci.DrawRect(new Rect2(cx - 9f, jbd.End.Y + 1f, 18f, 10f), new Color(0f, 0f, 0f, 0.22f), filled: true);
        }
    }

    public void DrawDeckPerimeterLights(
        CanvasItem ci, HullMetrics m, bool isNight, double animTime, bool reducedMotion)
    {
        float pulse = reducedMotion ? 1f : 0.78f + 0.22f * MathF.Sin((float)animTime * 3.6f);
        float glowMul = isNight ? 1.0f : 0.52f;
        float bloomRad = isNight ? 6.8f : 3.4f;

        void Lamp(GodotVec2 pos, Color col, float phase = 0f)
        {
            float lp = reducedMotion ? 1f : 0.75f + 0.25f * MathF.Sin((float)animTime * 3.8f + phase);
            if (isNight)
            {
                ci.DrawCircle(pos, bloomRad * lp, new Color(col.R, col.G, col.B, 0.28f * glowMul));
            }
            ci.DrawCircle(pos, isNight ? 2.5f : 1.9f, new Color(col.R, col.G, col.B, 0.92f * lp));
            if (isNight) ci.DrawCircle(pos, 1.0f, Colors.White);
        }

        Color blue = new("#38BDF8");
        Color green = new("#22C55E");
        Color amber = new("#FACC15");
        Color red = new("#EF4444");

        // Bow amber/white guidance lamps
        GodotVec2[] hull = m.DeckPoly;
        for (int i = 0; i < hull.Length; i++)
        {
            GodotVec2 a = hull[i];
            GodotVec2 b = hull[(i + 1) % hull.Length];
            int count = Math.Max(1, (int)(a.DistanceTo(b) / 56f));
            for (int k = 0; k < count; k++)
            {
                GodotVec2 p = a.Lerp(b, (k + 0.5f) / count);
                GodotVec2 rel = p - m.Center;
                Color lCol = rel.Y < -m.DeckH * 0.36f ? amber
                    : rel.Y > m.DeckH * 0.43f ? red
                    : rel.X < -m.DeckW * 0.36f ? green
                    : blue;
                Lamp(p, lCol, i * 0.9f + k * 0.5f);
            }
        }

        // Extra landing centerline night lamps along angled deck
        if (!m.IsStovl && isNight)
        {
            GodotVec2 a0 = m.Center + new GodotVec2(m.DeckW * 0.04f, m.DeckH * 0.46f);
            GodotVec2 a1 = m.Center + new GodotVec2(-m.DeckW * 0.40f, -m.DeckH * 0.40f);
            for (int l = 0; l < 7; l++)
            {
                GodotVec2 lp = a0.Lerp(a1, l / 6f);
                ci.DrawCircle(lp, 5.5f * pulse, new Color(1f, 0.92f, 0.35f, 0.25f));
                ci.DrawCircle(lp, 2.2f, new Color(1f, 0.95f, 0.55f, 0.95f));
            }
        }
    }

    // -------------------------------------------------------------------------
    // Detailed Multi-Tier Island Superstructure (per class + twin islands QE)
    // -------------------------------------------------------------------------

    public void DrawIslands(
        CanvasItem ci,
        HullMetrics m,
        CarrierClassId id,
        CarrierPalette palette,
        bool isNight,
        double animTime,
        bool reducedMotion,
        float crosswindKnots)
    {
        if (id == CarrierClassId.QueenElizabethR08)
        {
            // Twin islands characteristic of Queen Elizabeth class (R08)
            var fwd = new Rect2(m.Center.X + m.DeckW * 0.28f, m.Center.Y - m.DeckH * 0.25f, m.DeckW * 0.19f, m.DeckH * 0.145f);
            var aft = new Rect2(m.Center.X + m.DeckW * 0.28f, m.Center.Y + m.DeckH * 0.06f, m.DeckW * 0.19f, m.DeckH * 0.155f);
            DrawSingleIsland25D(ci, fwd, id, isTwinForward: true, hasFunnel: true, hasSphericalRadome: false,
                hasPhasedFaces: false, palette, isNight, animTime, reducedMotion, crosswindKnots);
            DrawSingleIsland25D(ci, aft, id, isTwinForward: false, hasFunnel: true, hasSphericalRadome: false,
                hasPhasedFaces: false, palette, isNight, animTime, reducedMotion, crosswindKnots);
            return;
        }

        float iy = id switch
        {
            CarrierClassId.CharlesDeGaulleR91 => -m.DeckH * 0.23f,
            CarrierClassId.FordCvn78 => m.DeckH * 0.10f,
            CarrierClassId.LiaoningCv16 => -m.DeckH * 0.12f,
            _ => -m.DeckH * 0.07f
        };
        float ih = id switch
        {
            CarrierClassId.FordCvn78 => m.DeckH * 0.18f,
            CarrierClassId.LiaoningCv16 => m.DeckH * 0.26f,
            CarrierClassId.CharlesDeGaulleR91 => m.DeckH * 0.20f,
            _ => m.DeckH * 0.22f
        };
        float iw = id == CarrierClassId.FordCvn78 ? m.DeckW * 0.175f : m.DeckW * 0.195f;
        var islandRect = new Rect2(m.Center.X + m.DeckW * 0.285f, m.Center.Y + iy, iw, ih);

        bool hasFunnel = id == CarrierClassId.LiaoningCv16;
        bool hasSphere = id == CarrierClassId.CharlesDeGaulleR91;
        bool hasPhased = id is CarrierClassId.FordCvn78 or CarrierClassId.LiaoningCv16;

        DrawSingleIsland25D(ci, islandRect, id, isTwinForward: true, hasFunnel, hasSphere, hasPhased,
            palette, isNight, animTime, reducedMotion, crosswindKnots);
    }

    private static void DrawSingleIsland25D(
        CanvasItem ci,
        Rect2 r,
        CarrierClassId id,
        bool isTwinForward,
        bool hasFunnel,
        bool hasSphericalRadome,
        bool hasPhasedFaces,
        CarrierPalette palette,
        bool isNight,
        double animTime,
        bool reducedMotion,
        float crosswindKnots)
    {
        bool hc = palette.Id == CarrierPaletteId.AltoContraste;
        Color tier1 = hc ? new Color("#2E2E2E") : (isNight ? new Color("#334155") : new Color("#64748B"));
        Color tier2 = tier1.Lightened(hc ? 0.12f : 0.14f);
        Color tier3 = tier1.Lightened(hc ? 0.22f : 0.26f);
        Color shadowSide = tier1.Darkened(0.36f);
        Color outline = hc ? palette.Accent : palette.Border.Lightened(0.10f);

        // 1. Soft diagonal cast shadow falling onto the flight deck
        GodotVec2[] castShadow =
        {
            new(r.Position.X, r.Position.Y),
            new(r.End.X, r.Position.Y),
            new(r.End.X + 16f, r.End.Y + 14f),
            new(r.Position.X + 22f, r.End.Y + 16f),
            new(r.Position.X - 6f, r.End.Y + 12f)
        };
        ci.DrawColoredPolygon(castShadow, new Color(0f, 0f, 0f, hc ? 0.42f : 0.36f));

        // 2. Tier 1: Chamfered Armored Base Deckhouse
        float ch = 6f;
        GodotVec2[] basePoly =
        {
            new(r.Position.X + ch, r.Position.Y),
            new(r.End.X - ch, r.Position.Y),
            new(r.End.X, r.Position.Y + ch),
            new(r.End.X, r.End.Y - ch),
            new(r.End.X - ch, r.End.Y),
            new(r.Position.X + ch, r.End.Y),
            new(r.Position.X, r.End.Y - ch),
            new(r.Position.X, r.Position.Y + ch)
        };
        ci.DrawColoredPolygon(basePoly, tier1);
        ci.DrawPolyline(basePoly.Append(basePoly[0]).ToArray(), outline, 1.6f);

        // Shaded starboard & aft base wall bevels
        ci.DrawLine(new GodotVec2(r.End.X - 1f, r.Position.Y + ch), new GodotVec2(r.End.X - 1f, r.End.Y - ch), shadowSide, 3f);
        ci.DrawLine(new GodotVec2(r.Position.X + ch, r.End.Y - 1f), new GodotVec2(r.End.X - ch, r.End.Y - 1f), shadowSide, 3f);

        // Side sponsons on island flank (comms/ECM tubs)
        var sTub = new Rect2(r.Position.X - 4.5f, r.Position.Y + r.Size.Y * 0.25f, 5.5f, r.Size.Y * 0.22f);
        ci.DrawRect(sTub, shadowSide, filled: true);
        ci.DrawRect(sTub, outline, filled: false, width: 0.9f);

        // 3. Tier 2: Bridge / Flag Bridge Superstructure
        float insetX = Math.Max(4f, r.Size.X * 0.14f);
        float insetY = Math.Max(4f, r.Size.Y * 0.12f);
        var bridge = new Rect2(r.Position.X + insetX * 0.7f, r.Position.Y + insetY * 0.8f,
            r.Size.X - insetX * 1.4f, r.Size.Y * 0.44f);
        ci.DrawRect(new Rect2(bridge.Position + new GodotVec2(3f, 3f), bridge.Size), new Color(0f, 0f, 0f, 0.30f), filled: true);
        ci.DrawRect(bridge, tier2, filled: true);
        ci.DrawRect(bridge, outline.Darkened(0.15f), filled: false, width: 1.2f);

        // Forward-facing tinted bridge windows (glowing warmly at night)
        Color winCol = isNight ? new Color("#FBBF24") : new Color("#0F172A");
        var bWin = new Rect2(bridge.Position.X + 3f, bridge.Position.Y + 3f, bridge.Size.X - 6f, 4.5f);
        if (isNight)
        {
            ci.DrawRect(new Rect2(bWin.Position - new GodotVec2(2f, 2f), bWin.Size + new GodotVec2(4f, 4f)),
                new Color(1f, 0.78f, 0.25f, 0.28f), filled: true);
        }
        ci.DrawRect(bWin, winCol, filled: true);
        // Window mullions
        for (int w = 1; w <= 3; w++)
        {
            float wx = bWin.Position.X + bWin.Size.X * (w / 4f);
            ci.DrawLine(new GodotVec2(wx, bWin.Position.Y), new GodotVec2(wx, bWin.End.Y), tier2, 0.9f);
        }

        // 4. Tier 3: Cantilevered Pri-Fly / FlyCo glass control cab overlooking deck
        var priFly = new Rect2(bridge.Position.X - 3.5f, bridge.Position.Y + bridge.Size.Y * 0.48f,
            bridge.Size.X * 0.62f, Math.Max(10f, r.Size.Y * 0.14f));
        ci.DrawRect(priFly, tier3, filled: true);
        ci.DrawRect(priFly, outline, filled: false, width: 1.0f);
        // Green/amber night glow on Pri-Fly overlooking the flight deck
        Color pfWin = isNight ? new Color("#4ADE80") : new Color("#1E3A5F");
        var pfGlass = new Rect2(priFly.Position.X + 1.5f, priFly.Position.Y + 2f, 4.0f, priFly.Size.Y - 4f);
        if (isNight)
        {
            ci.DrawRect(new Rect2(pfGlass.Position - new GodotVec2(2f, 2f), pfGlass.Size + new GodotVec2(4f, 4f)),
                new Color(0.28f, 0.92f, 0.52f, 0.30f), filled: true);
        }
        ci.DrawRect(pfGlass, pfWin, filled: true);

        // Flat phased-array SPY / 3D radar faces (Ford & Liaoning)
        if (hasPhasedFaces)
        {
            Color faceCol = hc ? palette.Warn : new Color("#1E293B");
            ci.DrawLine(new GodotVec2(bridge.Position.X + 2f, bridge.Position.Y + bridge.Size.Y * 0.5f),
                new GodotVec2(bridge.Position.X + 7f, bridge.Position.Y + bridge.Size.Y * 0.5f), faceCol, 3.5f);
            ci.DrawLine(new GodotVec2(bridge.End.X - 7f, bridge.Position.Y + bridge.Size.Y * 0.5f),
                new GodotVec2(bridge.End.X - 2f, bridge.Position.Y + bridge.Size.Y * 0.5f), faceCol, 3.5f);
        }

        // 5. Smokestack / Funnel (conventional QE R08 & Liaoning CV-16)
        GodotVec2 funnelPos = new(r.GetCenter().X + r.Size.X * 0.08f, r.End.Y - r.Size.Y * 0.24f);
        if (hasFunnel)
        {
            var stack = new Rect2(funnelPos - new GodotVec2(r.Size.X * 0.24f, 10f), new GodotVec2(r.Size.X * 0.48f, 18f));
            ci.DrawRect(stack, new Color("#1E293B"), filled: true);
            ci.DrawRect(new Rect2(stack.Position + new GodotVec2(2f, 2f), stack.Size - new GodotVec2(4f, 4f)),
                new Color("#090D12"), filled: true);
            ci.DrawRect(stack, outline.Darkened(0.25f), filled: false, width: 1.0f);

            // Subtle drifting stack exhaust haze (paused if ReducedMotion)
            if (!reducedMotion && !hc)
            {
                float driftX = Math.Clamp(crosswindKnots * 0.45f, -14f, 14f);
                for (int s = 0; s < 4; s++)
                {
                    float frac = ((float)(animTime * 0.55) + s * 0.25f) % 1f;
                    GodotVec2 sp = funnelPos + new GodotVec2(driftX * frac, 4f + frac * 34f);
                    float rad = 4.5f + frac * 11f;
                    ci.DrawCircle(sp, rad, new Color(0.16f, 0.19f, 0.23f, (1f - frac) * 0.24f));
                }
            }
        }

        // 6. Tripod Mast, Rotating Radar Arrays & White Radome
        GodotVec2 mastCenter = new(r.GetCenter().X + 2f, r.Position.Y + r.Size.Y * (hasFunnel ? 0.48f : 0.60f));
        // Tripod legs
        ci.DrawLine(mastCenter, mastCenter + new GodotVec2(-7f, 8f), outline, 1.2f);
        ci.DrawLine(mastCenter, mastCenter + new GodotVec2(7f, 8f), outline, 1.2f);
        ci.DrawLine(mastCenter, mastCenter + new GodotVec2(0f, -9f), outline, 1.2f);

        // White comms / ARABEL radome sphere
        if (hasSphericalRadome)
        {
            GodotVec2 domePos = mastCenter + new GodotVec2(0f, -10f);
            ci.DrawCircle(domePos, 5.2f, new Color("#E2E8F0"));
            ci.DrawCircle(domePos + new GodotVec2(-1.4f, -1.4f), 2.0f, Colors.White);
        }
        else if (isTwinForward || id == CarrierClassId.NimitzCvn68)
        {
            // Small SATCOM radomes flanking mast
            ci.DrawCircle(mastCenter + new GodotVec2(-6f, 6f), 2.8f, new Color("#F1F5F9"));
            ci.DrawCircle(mastCenter + new GodotVec2(6f, -4f), 2.5f, new Color("#F1F5F9"));
        }

        // Rotating radar bar (SPS-48/49 / Type 997 / S1850M)
        float spinAngle = reducedMotion ? 0.55f : (float)(animTime * (isTwinForward ? 2.8 : 2.1));
        float barLen = id == CarrierClassId.FordCvn78 ? 11f : 14f;
        GodotVec2 barDir = new(MathF.Cos(spinAngle), MathF.Sin(spinAngle));
        ci.DrawLine(mastCenter - barDir * barLen, mastCenter + barDir * barLen, new Color("#F8FAFC"), 2.4f);
        ci.DrawCircle(mastCenter, 2.6f, new Color("#334155"));

        // Whip antennas radiating from corners
        ci.DrawLine(new GodotVec2(r.End.X - 2f, r.Position.Y + 4f), new GodotVec2(r.End.X + 7f, r.Position.Y - 3f),
            new Color(0.85f, 0.90f, 0.96f, 0.65f), 0.9f);
        ci.DrawLine(new GodotVec2(r.End.X - 2f, r.End.Y - 4f), new GodotVec2(r.End.X + 8f, r.End.Y + 2f),
            new Color(0.85f, 0.90f, 0.96f, 0.65f), 0.9f);

        // Pulsing red aviation masthead beacon
        float beaconPulse = reducedMotion ? 1f : 0.45f + 0.55f * (MathF.Sin((float)animTime * 5.2f) > 0f ? 1f : 0.25f);
        if (isNight || beaconPulse > 0.7f)
        {
            ci.DrawCircle(mastCenter, 5.5f * beaconPulse, new Color(1f, 0.15f, 0.15f, 0.30f));
        }
        ci.DrawCircle(mastCenter, 2.2f, new Color(1f, 0.18f, 0.18f, beaconPulse));
    }

    // -------------------------------------------------------------------------
    // Upgraded 2.5D Aircraft Renderer
    // -------------------------------------------------------------------------

    public void DrawAircraft25D(
        CanvasItem ci,
        GodotVec2 pos,
        AircraftRole role,
        float angleRad,
        float s,
        Color fill,
        bool selected,
        bool isLaunching,
        bool isNight,
        double animTime,
        bool reducedMotion,
        CarrierPalette palette)
    {
        float cos = MathF.Cos(angleRad), sin = MathF.Sin(angleRad);
        GodotVec2 T(float x, float y) => pos + new GodotVec2((x * cos - y * sin) * s, (x * sin + y * cos) * s);
        GodotVec2 shadowOff = isLaunching ? new GodotVec2(6f * s, 9f * s) : new GodotVec2(3.5f * s, 5.0f * s);
        GodotVec2 TS(float x, float y) => T(x, y) + shadowOff;

        bool hc = palette.Id == CarrierPaletteId.AltoContraste;

        if (selected)
        {
            float ringR = 19f * s + (reducedMotion ? 0f : MathF.Sin((float)animTime * 6f) * 1.2f);
            ci.DrawArc(pos, ringR, 0f, Mathf.Tau, 24, palette.Warn, 2.2f);
        }

        // Animated orange/blue afterburner plume during catapult launch
        if (isLaunching)
        {
            float flicker = reducedMotion ? 1f : 0.85f + 0.25f * MathF.Sin((float)animTime * 38f);
            float plumeLen = 19f * flicker;
            GodotVec2[] outerFlame = { T(-3.0f, 11f), T(3.0f, 11f), T(0f, 11f + plumeLen) };
            GodotVec2[] midFlame = { T(-2.1f, 11f), T(2.1f, 11f), T(0f, 11f + plumeLen * 0.72f) };
            GodotVec2[] coreFlame = { T(-1.2f, 11f), T(1.2f, 11f), T(0f, 11f + plumeLen * 0.44f) };
            ci.DrawColoredPolygon(outerFlame, new Color(1.0f, 0.45f, 0.08f, 0.88f));
            ci.DrawColoredPolygon(midFlame, new Color(1.0f, 0.82f, 0.25f, 0.94f));
            ci.DrawColoredPolygon(coreFlame, new Color(0.58f, 0.86f, 1.0f, 0.98f));
            ci.DrawCircle(T(0f, 13f), 6.5f * s * flicker, new Color(1.0f, 0.55f, 0.12f, 0.30f));
        }

        if (role is AircraftRole.AswHelo or AircraftRole.UtilityHelo)
        {
            GodotVec2[] hShadow = { TS(0, -10), TS(4, -5), TS(3, 5), TS(1, 13), TS(-1, 13), TS(-3, 5), TS(-4, -5) };
            GodotVec2[] hBody = { T(0, -10), T(4, -5), T(3, 5), T(1, 13), T(-1, 13), T(-3, 5), T(-4, -5) };
            ci.DrawColoredPolygon(hShadow, new Color(0f, 0f, 0f, 0.34f));
            ci.DrawColoredPolygon(hBody, fill);
            ci.DrawPolyline(hBody.Append(hBody[0]).ToArray(), Colors.Black, 1.2f);
            // Tinted cockpit glass
            ci.DrawColoredPolygon(new[] { T(0, -9.2f), T(2.8f, -5.2f), T(-2.8f, -5.2f) }, new Color("#0EA5E9").Darkened(0.45f));
            // Subtle rotor blur disc + spinning blades
            ci.DrawCircle(pos, 12.2f * s, new Color(0.85f, 0.90f, 0.95f, hc ? 0.12f : 0.16f));
            float rot = reducedMotion ? 0.5f : (float)(animTime * 11.0);
            for (int b = 0; b < 4; b++)
            {
                float ba = rot + b * MathF.PI * 0.5f;
                ci.DrawLine(pos, pos + new GodotVec2(MathF.Cos(ba), MathF.Sin(ba)) * 12.5f * s, palette.Text, 1.7f);
            }
            ci.DrawCircle(pos, 2.0f * s, Colors.Black);
            DrawNavLights(ci, T(-4f, -3f), T(4f, -3f), T(0f, 13f), isNight, s);
            return;
        }

        // Fixed-wing shape coordinates
        GodotVec2[] LocalPts() => role switch
        {
            AircraftRole.Awacs => new GodotVec2[]
            {
                new(0, -12), new(3, -5), new(16, -2), new(16, 3), new(3, 4),
                new(2, 11), new(7, 13), new(-7, 13), new(-2, 11), new(-3, 4),
                new(-16, 3), new(-16, -2), new(-3, -5)
            },
            AircraftRole.CargoCod => new GodotVec2[]
            {
                new(0, -13), new(4.5f, -6), new(16, -2), new(16, 3), new(4.5f, 4),
                new(4, 12), new(8, 14), new(-8, 14), new(-4, 12), new(-4.5f, 4),
                new(-16, 3), new(-16, -2), new(-4.5f, -6)
            },
            AircraftRole.Tanker => new GodotVec2[]
            {
                new(0, -10), new(5, -4), new(17, 6), new(14, 9), new(4, 5),
                new(0, 10), new(-4, 5), new(-14, 9), new(-17, 6), new(-5, -4)
            },
            AircraftRole.NavalMultirole => new GodotVec2[]
            {
                new(0, -15), new(2, -9), new(6, -6), new(2.5f, -4), new(12, 7),
                new(12, 11), new(2, 10), new(0, 13), new(-2, 10), new(-12, 11),
                new(-12, 7), new(-2.5f, -4), new(-6, -6), new(-2, -9)
            },
            AircraftRole.StobarFighter or AircraftRole.StobarLight => new GodotVec2[]
            {
                new(0, -16), new(2.5f, -9), new(6.5f, -6), new(3, -3), new(13, 6),
                new(13, 10), new(5, 8), new(6, 14), new(2, 11), new(-2, 11),
                new(-6, 14), new(-5, 8), new(-13, 10), new(-13, 6), new(-3, -3),
                new(-6.5f, -6), new(-2.5f, -9)
            },
            AircraftRole.StealthStrike or AircraftRole.StovlStrike => new GodotVec2[]
            {
                new(0, -14), new(3, -6), new(13, 2), new(11, 7), new(4, 6),
                new(6, 13), new(2, 11), new(-2, 11), new(-6, 13), new(-4, 6),
                new(-11, 7), new(-13, 2), new(-3, -6)
            },
            _ => new GodotVec2[]
            {
                new(0, -15), new(2.5f, -7), new(13, 1), new(12, 5), new(3.5f, 5),
                new(6, 12), new(2, 10), new(-2, 10), new(-6, 12), new(-3.5f, 5),
                new(-12, 5), new(-13, 1), new(-2.5f, -7)
            }
        };

        GodotVec2[] local = LocalPts();
        GodotVec2[] shadowPoly = local.Select(p => TS(p.X, p.Y)).ToArray();
        GodotVec2[] bodyPoly = local.Select(p => T(p.X, p.Y)).ToArray();

        // 1. Soft cast ground shadow
        ci.DrawColoredPolygon(shadowPoly, new Color(0f, 0f, 0f, hc ? 0.30f : 0.36f));

        // 2. Main airframe body
        ci.DrawColoredPolygon(bodyPoly, fill);

        // 3. Subtle 2.5D fuselage shading (sunlit spine + darkened starboard edge)
        if (!hc)
        {
            GodotVec2[] shadedRight = local.Where(p => p.X >= 0f).Select(p => T(p.X, p.Y)).ToArray();
            if (shadedRight.Length >= 3)
            {
                ci.DrawColoredPolygon(shadedRight, new Color(0f, 0f, 0f, 0.16f));
            }
            // Spine specular ridge
            ci.DrawLine(T(-0.6f, -11f), T(-0.6f, 8f), new Color(1f, 1f, 1f, 0.32f), 1.4f * s);
            // Subtle wing panel lines
            ci.DrawLine(T(-10f, 2f), T(-3f, 2f), new Color(0f, 0f, 0f, 0.25f), 0.9f);
            ci.DrawLine(T(3f, 2f), T(10f, 2f), new Color(0f, 0f, 0f, 0.25f), 0.9f);
        }

        // Crisp dark airframe outline
        ci.DrawPolyline(bodyPoly.Append(bodyPoly[0]).ToArray(), Colors.Black, 1.25f);

        // 4. Role-specific details (rotodome, EW wingtip pods, dark engine exhausts)
        if (role == AircraftRole.Awacs)
        {
            ci.DrawCircle(T(0, 1), 5.6f * s, palette.Bg);
            ci.DrawArc(T(0, 1), 5.6f * s, 0f, Mathf.Tau, 18, palette.Accent, 1.7f);
            float ra = reducedMotion ? 0.2f : (float)(animTime * 3.0);
            ci.DrawLine(
                T(MathF.Cos(ra) * 4.5f, 1f + MathF.Sin(ra) * 4.5f),
                T(-MathF.Cos(ra) * 4.5f, 1f - MathF.Sin(ra) * 4.5f),
                Colors.White, 1.8f);
        }
        else if (role == AircraftRole.ElectronicWarfare)
        {
            ci.DrawCircle(T(-13, 3), 2.4f * s, palette.Warn);
            ci.DrawCircle(T(13, 3), 2.4f * s, palette.Warn);
        }

        // Twin exhaust nozzles (dark metallic circles at tail)
        if (role is not AircraftRole.Tanker and not AircraftRole.Awacs and not AircraftRole.CargoCod)
        {
            ci.DrawCircle(T(-1.6f, 10.6f), 1.4f * s, new Color("#0F172A"));
            ci.DrawCircle(T(1.6f, 10.6f), 1.4f * s, new Color("#0F172A"));
        }

        // 5. Tinted cockpit canopy glass + specular glint (unmanned MQ-25 omitted)
        if (role != AircraftRole.Tanker)
        {
            float cy0 = role == AircraftRole.FighterTwin ? -9.5f : -8.5f;
            float cy1 = role == AircraftRole.FighterTwin ? -1.5f : -3.2f;
            GodotVec2[] canopy = { T(0f, cy0), T(1.8f, (cy0 + cy1) * 0.5f), T(0f, cy1), T(-1.8f, (cy0 + cy1) * 0.5f) };
            ci.DrawColoredPolygon(canopy, new Color("#0B2545"));
            ci.DrawLine(T(-0.5f, cy0 + 1.2f), T(-0.5f, cy1 - 1.4f), new Color("#7DD3FC"), 1.0f * s);
        }

        // 6. Red port / Green starboard navigation lights
        float wx = role is AircraftRole.Awacs or AircraftRole.CargoCod ? 15.8f
            : role == AircraftRole.Tanker ? 16.5f : 12.2f;
        float wy = role == AircraftRole.Tanker ? 6.5f
            : role is AircraftRole.NavalMultirole or AircraftRole.StobarFighter or AircraftRole.StobarLight ? 8.5f
            : role is AircraftRole.StealthStrike or AircraftRole.StovlStrike ? 4.5f : 2.8f;
        DrawNavLights(ci, T(-wx, wy), T(wx, wy), T(0f, 11.5f), isNight, s);
    }

    private static void DrawNavLights(CanvasItem ci, GodotVec2 portTip, GodotVec2 stbdTip, GodotVec2 tail, bool isNight, float s)
    {
        float r = Math.Max(1.3f, 1.7f * s);
        if (isNight)
        {
            ci.DrawCircle(portTip, r * 2.5f, new Color(1f, 0.15f, 0.15f, 0.30f));
            ci.DrawCircle(stbdTip, r * 2.5f, new Color(0.15f, 1f, 0.45f, 0.30f));
        }
        ci.DrawCircle(portTip, r, new Color("#EF4444"));
        ci.DrawCircle(stbdTip, r, new Color("#22C55E"));
        ci.DrawCircle(tail, r * 0.78f, new Color(1f, 1f, 1f, isNight ? 0.92f : 0.65f));
    }

    // -------------------------------------------------------------------------
    // LSO View: Rear Silhouette of Carrier Stern, Island, Transom Number & Wake
    // -------------------------------------------------------------------------

    public void DrawLsoCarrierStern(
        CanvasItem ci,
        CarrierSnapshot snap,
        GodotVec2 center,
        float horY,
        float deckW,
        float rollRad,
        CarrierPalette palette,
        bool isNight,
        double animTime,
        bool reducedMotion,
        Font? font)
    {
        bool hc = palette.Id == CarrierPaletteId.AltoContraste;
        float dSlope = MathF.Sin(rollRad) * deckW * 0.5f;
        float deckNearY = horY + 132f;
        float deckFarY = horY + 34f;

        GodotVec2 bl = new(center.X - deckW * 0.54f, deckNearY - dSlope);
        GodotVec2 br = new(center.X + deckW * 0.54f, deckNearY + dSlope);
        GodotVec2 fr = new(center.X + deckW * 0.31f, deckFarY + dSlope * 0.45f);
        GodotVec2 fl = new(center.X - deckW * 0.31f, deckFarY - dSlope * 0.45f);

        // 1. Wide churning wake spilling forward from directly under the transom
        float spdNorm = Math.Clamp((float)(snap.ShipSpeedKnots / 30.0), 0.15f, 1.25f);
        GodotVec2[] sternWake =
        {
            bl + new GodotVec2(deckW * 0.10f, 34f),
            br + new GodotVec2(-deckW * 0.10f, 34f),
            new(center.X + deckW * 0.85f, ci is Control ctl ? ctl.Size.Y : horY + 320f),
            new(center.X - deckW * 0.85f, ci is Control ctl2 ? ctl2.Size.Y : horY + 320f)
        };
        float wakeAlpha = hc ? 0.25f : (isNight ? 0.18f : 0.28f) * (0.7f + spdNorm * 0.4f);
        ci.DrawColoredPolygon(sternWake, new Color(0.84f, 0.94f, 1.0f, wakeAlpha));

        // 2. Superstructure island silhouette rising on the starboard side
        void DrawSternIslandSilhouette(float xOffsetNorm, float wNorm, float heightPx, bool hasFunnel)
        {
            GodotVec2 baseAnchor = bl.Lerp(br, 0.5f + xOffsetNorm);
            GodotVec2 midAnchor = fl.Lerp(fr, 0.5f + xOffsetNorm);
            GodotVec2 ib = midAnchor.Lerp(baseAnchor, 0.28f);
            float iw = deckW * wNorm;
            Color iCol = hc ? new Color("#3A3A3A") : (isNight ? new Color("#111926") : new Color("#334155"));
            Color iEdge = hc ? palette.Border : palette.Border.Darkened(0.25f);

            // Base block
            var baseRect = new Rect2(ib.X - iw * 0.5f, ib.Y - heightPx, iw, heightPx);
            ci.DrawRect(baseRect, iCol, filled: true);
            ci.DrawRect(baseRect, iEdge, filled: false, width: 1.4f);
            // Stepped upper bridge & Pri-Fly cab
            var cab = new Rect2(baseRect.Position.X - iw * 0.16f, baseRect.Position.Y - heightPx * 0.36f,
                iw * 0.86f, heightPx * 0.40f);
            ci.DrawRect(cab, iCol.Lightened(0.08f), filled: true);
            ci.DrawRect(cab, iEdge, filled: false, width: 1.1f);
            // Glowing Pri-Fly & bridge windows at night
            Color wCol = isNight ? new Color("#FBBF24") : new Color("#0F172A");
            ci.DrawRect(new Rect2(cab.Position.X + 4f, cab.Position.Y + 4f, cab.Size.X - 8f, 4.5f), wCol, filled: true);
            if (isNight)
            {
                ci.DrawRect(new Rect2(cab.Position.X + 2f, cab.Position.Y + 2f, cab.Size.X - 4f, 8.5f),
                    new Color(1f, 0.78f, 0.25f, 0.26f), filled: true);
            }
            // Mast & rotating radar crossbar
            GodotVec2 mastTop = new(baseRect.GetCenter().X + 2f, cab.Position.Y - 26f);
            ci.DrawLine(new GodotVec2(baseRect.GetCenter().X, cab.Position.Y), mastTop, iEdge, 1.8f);
            float radarSpan = reducedMotion ? 11f : 4f + 12f * MathF.Abs(MathF.Cos((float)animTime * 2.4f));
            ci.DrawLine(mastTop + new GodotVec2(-radarSpan, 6f), mastTop + new GodotVec2(radarSpan, 6f), Colors.White, 2.2f);
            // Pulsing red mast warning light
            float bPulse = reducedMotion ? 1f : (MathF.Sin((float)animTime * 5f) > 0f ? 1f : 0.3f);
            ci.DrawCircle(mastTop, 2.6f, new Color(1f, 0.15f, 0.15f, bPulse));
            if (hasFunnel)
            {
                var fn = new Rect2(baseRect.End.X - 8f, baseRect.Position.Y - 12f, 12f, 16f);
                ci.DrawRect(fn, new Color("#111827"), filled: true);
            }
        }

        if (snap.CarrierSpec.Id == CarrierClassId.QueenElizabethR08)
        {
            DrawSternIslandSilhouette(0.32f, 0.11f, 40f, hasFunnel: true);
            DrawSternIslandSilhouette(0.36f, 0.13f, 52f, hasFunnel: true);
        }
        else
        {
            bool hasFunnel = snap.CarrierSpec.Id == CarrierClassId.LiaoningCv16;
            DrawSternIslandSilhouette(0.35f, 0.14f, 52f, hasFunnel);
        }

        // 3. Lower steel transom stern bulkhead & red anti-fouling boot-top
        float hullDrop = 38f;
        GodotVec2 tBotL = bl + new GodotVec2(deckW * 0.12f, hullDrop);
        GodotVec2 tBotR = br + new GodotVec2(-deckW * 0.12f, hullDrop);
        Color transomCol = hc ? new Color("#262626") : (isNight ? new Color("#1E293B") : new Color("#3F4E5F"));
        ci.DrawColoredPolygon(new[] { bl, br, tBotR, tBotL }, transomCol);
        ci.DrawPolyline(new[] { bl, br, tBotR, tBotL, bl }, palette.Border.Darkened(0.25f), 1.6f);
        // Dark red waterline boot-top stripe
        ci.DrawLine(tBotL, tBotR, new Color("#8B262C"), 5.5f);
        // Dark recessed boat alcove on transom
        GodotVec2 alcoveMid = tBotL.Lerp(tBotR, 0.5f) - new GodotVec2(0f, 12f);
        ci.DrawRect(new Rect2(alcoveMid - new GodotVec2(24f, 5f), new GodotVec2(48f, 10f)), new Color(0.03f, 0.04f, 0.06f, 0.85f), filled: true);

        // Transom hull number painted cleanly in center
        string hullNum = GetHullNumber(snap.CarrierSpec.Id);
        if (font != null)
        {
            GodotVec2 ts = font.GetStringSize(hullNum, HorizontalAlignment.Center, -1, 14);
            GodotVec2 numPos = bl.Lerp(br, 0.5f) + new GodotVec2(-ts.X * 0.5f, 19f);
            ci.DrawString(font, numPos + new GodotVec2(1f, 1f), hullNum, HorizontalAlignment.Left, -1, 14, Colors.Black);
            ci.DrawString(font, numPos, hullNum, HorizontalAlignment.Left, -1, 14, new Color(0.95f, 0.97f, 1.0f, 0.88f));
        }

        // 4. Angled flight deck in perspective
        GodotVec2[] aftDeck = { bl, br, fr, fl };
        ci.DrawColoredPolygon(aftDeck, isNight ? palette.Deck.Darkened(0.24f) : palette.Deck);
        ci.DrawPolyline(aftDeck.Append(aftDeck[0]).ToArray(), palette.Border, 2.0f);

        // Side sponson silhouettes (LSO platform on port, Phalanx tub on starboard)
        GodotVec2 lsoStub = bl.Lerp(fl, 0.25f) + new GodotVec2(-18f, 0f);
        ci.DrawRect(new Rect2(lsoStub - new GodotVec2(0f, 4f), new GodotVec2(18f, 8f)), transomCol, filled: true);
        ci.DrawCircle(br.Lerp(fr, 0.30f) + new GodotVec2(10f, -4f), 4.0f, new Color("#F1F5F9"));

        // Red transom round-down lip
        ci.DrawLine(bl, br, palette.Danger, 5f);
        // Perspective landing centerline & foul lines
        GodotVec2 cNear = bl.Lerp(br, 0.5f);
        GodotVec2 cFar = fl.Lerp(fr, 0.5f);
        ci.DrawLine(cNear, cFar, Colors.White, 3.0f);
        ci.DrawLine(bl.Lerp(br, 0.14f), fl.Lerp(fr, 0.14f), palette.Warn, 1.8f);
        ci.DrawLine(bl.Lerp(br, 0.86f), fl.Lerp(fr, 0.86f), palette.Warn, 1.8f);

        // Arresting cables in perspective
        for (int w = 1; w <= snap.CarrierSpec.ArrestorWireCount; w++)
        {
            float frac = 0.20f + w * 0.14f;
            GodotVec2 wl = bl.Lerp(fl, frac);
            GodotVec2 wr = br.Lerp(fr, frac);
            ci.DrawLine(wl, wr, new Color("#E2E8F0"), 1.9f);
            ci.DrawCircle(wl, 2.2f, palette.Warn);
            ci.DrawCircle(wr, 2.2f, palette.Warn);
        }

        // Color-coded stern/deck-edge drop lights
        for (int i = 0; i <= 6; i++)
        {
            float f = i / 6f;
            GodotVec2 p = bl.Lerp(br, f);
            Color lc = i == 3 ? new Color("#22C55E") : (i == 0 || i == 6) ? new Color("#EF4444") : new Color("#FACC15");
            if (isNight) ci.DrawCircle(p, 5.5f, new Color(lc.R, lc.G, lc.B, 0.30f));
            ci.DrawCircle(p, 2.3f, lc);
        }
    }

    // -------------------------------------------------------------------------
    // CIC Tactical Naval Silhouettes (Carrier & Battle-Group Escorts)
    // -------------------------------------------------------------------------

    public void DrawCicCarrierAndEscorts(
        CanvasItem ci,
        GodotVec2 center,
        float rad,
        double shipHeadingDeg,
        CarrierClassId carrierId,
        CarrierPalette palette,
        Font? font)
    {
        float hdgRad = (float)(shipHeadingDeg * Math.PI / 180.0);
        Color accent = palette.Accent;
        Color escortCol = palette.Id == CarrierPaletteId.AltoContraste
            ? palette.Text
            : new Color(palette.Accent.R, palette.Accent.G, palette.Accent.B, 0.72f);

        // Tactical battle-group escort screen oriented around carrier heading
        var escorts = new (string Label, string Kind, float RelBrgDeg, float DistFrac)[]
        {
            ("CG-62", "Cruiser", -35f, 0.24f),
            ("DDG-84", "Destroyer", 42f, 0.22f),
            ("FFG-62", "Frigate", 125f, 0.26f),
            ("SSN-774", "Sub", -145f, 0.30f)
        };

        foreach (var (lbl, kind, relBrg, distFrac) in escorts)
        {
            double brg = shipHeadingDeg + relBrg;
            SimVec2 d = SimVec2.FromHeadingDeg(brg);
            GodotVec2 ep = center + new GodotVec2((float)d.X, (float)d.Y) * (rad * distFrac);

            if (kind == "Sub")
            {
                DrawSubmarineSilhouette(ci, ep, hdgRad, 0.85f, new Color(0.22f, 0.74f, 0.97f, 0.78f));
            }
            else
            {
                float scale = kind == "Cruiser" ? 1.0f : kind == "Destroyer" ? 0.90f : 0.78f;
                DrawWarshipSilhouette(ci, ep, hdgRad, scale, escortCol);
            }
            if (font != null)
            {
                ci.DrawString(font, ep + new GodotVec2(10f, 3f), lbl, HorizontalAlignment.Left, -1, 8,
                    kind == "Sub" ? new Color("#38BDF8") : palette.TextMuted);
            }
        }

        // Hero tactical carrier silhouette at center with heading vector
        SimVec2 hDir = SimVec2.FromHeadingDeg(shipHeadingDeg);
        ci.DrawLine(center, center + new GodotVec2((float)hDir.X, (float)hDir.Y) * 34f, accent, 2.2f);
        DrawTacticalCarrierSilhouette(ci, center, hdgRad, 1.05f, carrierId, accent, palette);
    }

    private static void DrawTacticalCarrierSilhouette(
        CanvasItem ci, GodotVec2 pos, float angleRad, float s, CarrierClassId id, Color col, CarrierPalette palette)
    {
        float cos = MathF.Cos(angleRad), sin = MathF.Sin(angleRad);
        GodotVec2 T(float x, float y) => pos + new GodotVec2((x * cos - y * sin) * s, (x * sin + y * cos) * s);
        bool stovl = id == CarrierClassId.QueenElizabethR08;
        GodotVec2[] poly = stovl
            ? new[] { T(-3.5f, -13), T(2.5f, -13), T(5.8f, -6), T(5.8f, 12), T(-5.5f, 12), T(-5.5f, -6) }
            : new[] { T(0, -14), T(4.5f, -8), T(6.2f, 2), T(5.8f, 12), T(-5.8f, 12), T(-7.2f, 0), T(-4.5f, -9) };
        ci.DrawColoredPolygon(poly, new Color(palette.Bg.R, palette.Bg.G, palette.Bg.B, 0.90f));
        ci.DrawPolyline(poly.Append(poly[0]).ToArray(), col, 2.0f);
        // Angled runway tick + island box
        if (!stovl) ci.DrawLine(T(1f, 10f), T(-4.5f, -7f), new Color(col.R, col.G, col.B, 0.70f), 1.1f);
        ci.DrawRect(new Rect2(T(3.5f, -1f) - new GodotVec2(1.5f, 3f), new GodotVec2(3f, 6f)), col, filled: true);
    }

    private static void DrawWarshipSilhouette(CanvasItem ci, GodotVec2 pos, float angleRad, float s, Color col)
    {
        float cos = MathF.Cos(angleRad), sin = MathF.Sin(angleRad);
        GodotVec2 T(float x, float y) => pos + new GodotVec2((x * cos - y * sin) * s, (x * sin + y * cos) * s);
        GodotVec2[] hull =
        {
            T(0, -11), T(2.4f, -6), T(2.8f, 5), T(2.1f, 10),
            T(-2.1f, 10), T(-2.8f, 5), T(-2.4f, -6)
        };
        ci.DrawColoredPolygon(hull, new Color(0.05f, 0.10f, 0.16f, 0.85f));
        ci.DrawPolyline(hull.Append(hull[0]).ToArray(), col, 1.5f);
        // Stepped bridge tick & forward gun turret dot
        ci.DrawLine(T(-1.8f, -2f), T(1.8f, -2f), col, 1.4f);
        ci.DrawCircle(T(0f, -6.5f), 1.2f * s, col);
        // Rear helo pad mark
        ci.DrawLine(T(-1.4f, 7f), T(1.4f, 7f), new Color(col.R, col.G, col.B, 0.65f), 1.0f);
    }

    private static void DrawSubmarineSilhouette(CanvasItem ci, GodotVec2 pos, float angleRad, float s, Color col)
    {
        float cos = MathF.Cos(angleRad), sin = MathF.Sin(angleRad);
        GodotVec2 T(float x, float y) => pos + new GodotVec2((x * cos - y * sin) * s, (x * sin + y * cos) * s);
        GodotVec2[] hull =
        {
            T(0, -10), T(2.2f, -6), T(2.0f, 7), T(0.8f, 10),
            T(-0.8f, 10), T(-2.0f, 7), T(-2.2f, -6)
        };
        ci.DrawColoredPolygon(hull, new Color(col.R, col.G, col.B, 0.28f));
        ci.DrawPolyline(hull.Append(hull[0]).ToArray(), col, 1.4f);
        // Sail/conning tower
        ci.DrawLine(T(0f, -3.5f), T(0f, 0.5f), col, 2.0f);
    }
}
