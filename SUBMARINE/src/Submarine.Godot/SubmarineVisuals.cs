using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Submarine.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Submarine.GodotUi;

/// <summary>
/// Generadores procedurales cacheados para las tres estaciones visuales de SUBMARINE:
/// batimetría del mapa CIC, espectrograma continuo de fósforo LOFAR/DEMON y
/// siluetas detalladas de periscopio con escorzo por ángulo de proa (AOB).
/// </summary>
public sealed class SubmarineVisuals
{
    private const int WaterfallWidth = 360;
    private const int WaterfallHeight = 160;
    private const double WaterfallWindowSeconds = 120.0;

    // Cache de textura de batimetría CIC
    private ImageTexture? _bathyTexture;
    private SubPaletteId _bathyPaletteId;
    private TheaterId _bathyTheaterId;
    private int _bathyWidth;
    private int _bathyHeight;

    // Cache de buffer continuo LOFAR/DEMON
    private Image? _waterfallImage;
    private ImageTexture? _waterfallTexture;
    private SubPaletteId _waterfallPaletteId;
    private TheaterId _waterfallTheaterId;
    private double _lastWaterfallElapsed = -1.0;
    private int _lastTraceCount = -1;
    private bool _lastWaterfallReduced;
    private readonly byte[] _waterfallRgba = new byte[WaterfallWidth * WaterfallHeight * 4];

    // Cache de vignette / gradiente de periscopio (opcional, rápido por CanvasItem)
    private ImageTexture? _skyOceanTexture;
    private SubPaletteId _skyPaletteId;
    private int _skyWidth;
    private int _skyHeight;

    public void ResetCaches()
    {
        _lastWaterfallElapsed = -1.0;
        _lastTraceCount = -1;
    }

    /// <summary>
    /// Devuelve la textura de batimetría del mapa CIC; solo se reconstruye si cambia
    /// la paleta, el teatro o el tamaño.
    /// </summary>
    public ImageTexture GetBathymetryTexture(SubPalette palette, TheaterId theaterId, int targetWidth, int targetHeight)
    {
        int w = Math.Clamp(targetWidth, 256, 512);
        int h = Math.Clamp(targetHeight, 256, 512);

        if (_bathyTexture != null &&
            _bathyPaletteId == palette.Id &&
            _bathyTheaterId == theaterId &&
            _bathyWidth == w &&
            _bathyHeight == h)
        {
            return _bathyTexture;
        }

        _bathyPaletteId = palette.Id;
        _bathyTheaterId = theaterId;
        _bathyWidth = w;
        _bathyHeight = h;

        byte[] data = new byte[w * h * 4];
        bool highContrast = palette.Id == SubPaletteId.AltoContraste;
        bool amber = palette.Id == SubPaletteId.CicAmbar;

        float seed = theaterId switch
        {
            TheaterId.GiukGap => 1.37f,
            TheaterId.Gibraltar => 2.91f,
            TheaterId.NorthSea => 4.23f,
            TheaterId.NorwegianArctic => 6.08f,
            TheaterId.MalaccaStrait => 7.73f,
            _ => 1.0f
        };

        // Colores base según paleta
        Color deepCol = highContrast
            ? new Color(0.01f, 0.01f, 0.01f)
            : amber
                ? new Color(0.045f, 0.024f, 0.008f)
                : new Color(0.010f, 0.035f, 0.032f);

        Color shallowCol = highContrast
            ? new Color(0.07f, 0.07f, 0.07f)
            : amber
                ? new Color(0.145f, 0.088f, 0.025f)
                : new Color(0.028f, 0.118f, 0.086f);

        Color contourCol = highContrast
            ? new Color(0.42f, 0.42f, 0.42f)
            : amber
                ? new Color(0.76f, 0.47f, 0.12f)
                : new Color(0.13f, 0.62f, 0.45f);

        Color gridCol = highContrast
            ? new Color(0.28f, 0.28f, 0.28f)
            : new Color(palette.Border.R, palette.Border.G, palette.Border.B);

        float cx = w * 0.5f;
        float cy = h * 0.5f;
        float invMaxR = 1.0f / MathF.Max(1f, MathF.Min(cx, cy));

        for (int y = 0; y < h; y++)
        {
            float ny = (y - cy) * invMaxR;
            for (int x = 0; x < w; x++)
            {
                float nx = (x - cx) * invMaxR;
                float r = MathF.Sqrt((nx * nx) + (ny * ny));

                // Campo batimétrico determinista con fosa central / dorsal / monte submarino
                float elev = SampleBathymetry(nx, ny, seed, theaterId);
                float elevDx = SampleBathymetry(nx + 0.015f, ny, seed, theaterId) - elev;
                float elevDy = SampleBathymetry(nx, ny + 0.015f, seed, theaterId) - elev;
                float shade = Math.Clamp((elevDx * -6.5f) + (elevDy * -5.0f), -0.18f, 0.22f);

                // Gradiente oceánico profundo hacia el borde exterior
                float radialDepth = Math.Clamp(1.0f - (r * 0.55f), 0.15f, 1.0f);
                float t = Math.Clamp((elev * 0.85f) + (radialDepth * 0.18f) + shade * 0.4f, 0.0f, 1.0f);

                float cr = Mathf.Lerp(deepCol.R, shallowCol.R, t);
                float cg = Mathf.Lerp(deepCol.G, shallowCol.G, t);
                float cb = Mathf.Lerp(deepCol.B, shallowCol.B, t);

                // Curvas de nivel concéntricas de batimetría
                float levels = 8.0f;
                float contourPhase = elev * levels;
                float frac = contourPhase - MathF.Floor(contourPhase);
                float distToLine = MathF.Min(frac, 1.0f - frac);
                float lineWidth = highContrast ? 0.042f : 0.036f;
                if (distToLine < lineWidth)
                {
                    float lineAlpha = (1.0f - (distToLine / lineWidth)) * (highContrast ? 0.55f : 0.28f);
                    // Resaltar línea índice cada 2 cotas
                    int band = (int)MathF.Floor(contourPhase);
                    if (Math.Abs(band) % 2 == 0)
                    {
                        lineAlpha *= 1.45f;
                    }
                    lineAlpha = Math.Clamp(lineAlpha, 0f, 0.8f);
                    cr = Mathf.Lerp(cr, contourCol.R, lineAlpha);
                    cg = Mathf.Lerp(cg, contourCol.G, lineAlpha);
                    cb = Mathf.Lerp(cb, contourCol.B, lineAlpha);
                }

                // Rejilla táctica sutil en el fondo
                bool majorGrid = (x % 64 == 0) || (y % 64 == 0);
                bool minorGrid = (x % 32 == 0) || (y % 32 == 0);
                if (majorGrid || minorGrid)
                {
                    float ga = majorGrid ? (highContrast ? 0.18f : 0.11f) : (highContrast ? 0.08f : 0.045f);
                    cr = Mathf.Lerp(cr, gridCol.R, ga);
                    cg = Mathf.Lerp(cg, gridCol.G, ga);
                    cb = Mathf.Lerp(cb, gridCol.B, ga);
                }

                // Viñeta suave exterior del alcance
                float edgeFade = Math.Clamp(1.0f - MathF.Max(0f, r - 0.88f) * 2.2f, 0.35f, 1.0f);
                cr *= edgeFade;
                cg *= edgeFade;
                cb *= edgeFade;

                int idx = ((y * w) + x) * 4;
                data[idx + 0] = (byte)Math.Clamp((int)(cr * 255f), 0, 255);
                data[idx + 1] = (byte)Math.Clamp((int)(cg * 255f), 0, 255);
                data[idx + 2] = (byte)Math.Clamp((int)(cb * 255f), 0, 255);
                data[idx + 3] = 255;
            }
        }

        var img = Image.CreateFromData(w, h, useMipmaps: false, Image.Format.Rgba8, data);
        if (_bathyTexture == null)
        {
            _bathyTexture = ImageTexture.CreateFromImage(img);
        }
        else
        {
            _bathyTexture.SetImage(img);
        }
        return _bathyTexture;
    }

    private static float SampleBathymetry(float x, float y, float seed, TheaterId theater)
    {
        float v = 0.0f;
        // Grandes estructuras oceánicas (dorsal / fosa)
        float n1 = MathF.Sin((x * 2.1f) + seed) * MathF.Cos((y * 1.9f) - (seed * 0.7f));
        float n2 = MathF.Sin(((x + y) * 3.4f) + (seed * 1.3f)) * 0.45f;
        float n3 = MathF.Cos(((x * 1.4f - y * 2.7f) * 2.8f) - seed) * 0.25f;
        float n4 = MathF.Sin((x * 8.2f) + (y * 6.5f) + seed) * 0.08f;

        // Monte submarino / fosa específica del teatro
        float ridge = 0f;
        if (theater == TheaterId.Gibraltar || theater == TheaterId.MalaccaStrait)
        {
            // Canal estrecho: taludes más someros arriba y abajo
            ridge = Math.Clamp(MathF.Abs(y) * 0.75f - 0.15f, 0f, 0.55f);
        }
        else if (theater == TheaterId.GiukGap)
        {
            // Dorsal submarina diagonal
            float d = MathF.Abs((x * 0.7f) - (y * 0.7f) + 0.18f);
            ridge = 0.38f * MathF.Exp(-d * d * 5.2f);
        }
        else if (theater == TheaterId.NorwegianArctic)
        {
            // Dos montes polares
            float m1 = ((x - 0.35f) * (x - 0.35f)) + ((y + 0.25f) * (y + 0.25f));
            float m2 = ((x + 0.42f) * (x + 0.42f)) + ((y - 0.32f) * (y - 0.32f));
            ridge = (0.45f * MathF.Exp(-m1 * 7.5f)) + (0.35f * MathF.Exp(-m2 * 6.5f));
        }
        else
        {
            // Mar del Norte: bancos de arena suaves
            float bank = (x * x * 0.8f) + (y * y * 1.2f);
            ridge = 0.28f * MathF.Exp(-bank * 2.2f);
        }

        v = 0.44f + (n1 * 0.18f) + (n2 * 0.15f) + (n3 * 0.11f) + n4 + ridge;
        return Math.Clamp(v, 0.0f, 1.0f);
    }

    /// <summary>
    /// Devuelve la textura de cielo y horizonte atmosférico del periscopio.
    /// Solo se reconstruye si cambia paleta o tamaño.
    /// </summary>
    public ImageTexture GetPeriscopeBackdropTexture(SubPalette palette, int targetWidth, int targetHeight)
    {
        int w = Math.Clamp(targetWidth, 256, 512);
        int h = Math.Clamp(targetHeight, 256, 512);

        if (_skyOceanTexture != null &&
            _skyPaletteId == palette.Id &&
            _skyWidth == w &&
            _skyHeight == h)
        {
            return _skyOceanTexture;
        }

        _skyPaletteId = palette.Id;
        _skyWidth = w;
        _skyHeight = h;

        bool highContrast = palette.Id == SubPaletteId.AltoContraste;
        bool amber = palette.Id == SubPaletteId.CicAmbar;

        Color zenith = highContrast
            ? new Color(0.01f, 0.02f, 0.03f)
            : amber
                ? new Color(0.07f, 0.035f, 0.012f)
                : new Color(0.025f, 0.068f, 0.115f);

        Color horizon = highContrast
            ? new Color(0.14f, 0.18f, 0.22f)
            : amber
                ? new Color(0.32f, 0.18f, 0.065f)
                : new Color(0.14f, 0.29f, 0.34f);

        Color seaHorizon = highContrast
            ? new Color(0.05f, 0.08f, 0.10f)
            : amber
                ? new Color(0.12f, 0.065f, 0.022f)
                : new Color(0.045f, 0.145f, 0.175f);

        Color seaNear = highContrast
            ? new Color(0.005f, 0.01f, 0.015f)
            : amber
                ? new Color(0.025f, 0.015f, 0.006f)
                : new Color(0.012f, 0.040f, 0.060f);

        byte[] data = new byte[w * h * 4];
        int halfY = h / 2;

        for (int y = 0; y < h; y++)
        {
            float cr, cg, cb;
            if (y < halfY)
            {
                // Cielo: gradiente exponencial suave hacia la bruma del horizonte
                float t = (float)y / Math.Max(1, halfY - 1);
                float glow = MathF.Pow(t, 2.2f);
                cr = Mathf.Lerp(zenith.R, horizon.R, glow);
                cg = Mathf.Lerp(zenith.G, horizon.G, glow);
                cb = Mathf.Lerp(zenith.B, horizon.B, glow);

                // Banda sutil de nubes estratificadas bajas
                float cloud = MathF.Sin(y * 0.11f) * 0.5f + 0.5f;
                float bandMask = MathF.Exp(-MathF.Pow((t - 0.72f) * 5.2f, 2f));
                float cloudBoost = cloud * bandMask * (highContrast ? 0.04f : 0.06f);
                cr += cloudBoost;
                cg += cloudBoost * 0.95f;
                cb += cloudBoost * 0.90f;
            }
            else
            {
                // Mar: reflejo en horizonte que oscurece hacia primer plano
                float t = (float)(y - halfY) / Math.Max(1, h - halfY - 1);
                float falloff = MathF.Pow(t, 0.65f);
                cr = Mathf.Lerp(seaHorizon.R, seaNear.R, falloff);
                cg = Mathf.Lerp(seaHorizon.G, seaNear.G, falloff);
                cb = Mathf.Lerp(seaHorizon.B, seaNear.B, falloff);
            }

            // Sutil grano óptico en línea de horizonte
            if (Math.Abs(y - halfY) <= 1)
            {
                float haze = highContrast ? 0.18f : 0.12f;
                cr = Math.Clamp(cr + haze * palette.Secondary.R, 0f, 1f);
                cg = Math.Clamp(cg + haze * palette.Secondary.G, 0f, 1f);
                cb = Math.Clamp(cb + haze * palette.Secondary.B, 0f, 1f);
            }

            for (int x = 0; x < w; x++)
            {
                // Suave caída lateral atmosférica (más densa en los extremos del objetivo)
                float nx = ((float)x / w) * 2f - 1f;
                float side = 1.0f - (nx * nx * 0.18f);
                int idx = ((y * w) + x) * 4;
                data[idx + 0] = (byte)Math.Clamp((int)(cr * side * 255f), 0, 255);
                data[idx + 1] = (byte)Math.Clamp((int)(cg * side * 255f), 0, 255);
                data[idx + 2] = (byte)Math.Clamp((int)(cb * side * 255f), 0, 255);
                data[idx + 3] = 255;
            }
        }

        var img = Image.CreateFromData(w, h, useMipmaps: false, Image.Format.Rgba8, data);
        if (_skyOceanTexture == null)
        {
            _skyOceanTexture = ImageTexture.CreateFromImage(img);
        }
        else
        {
            _skyOceanTexture.SetImage(img);
        }
        return _skyOceanTexture;
    }

    /// <summary>
    /// Actualiza y devuelve el buffer continuo de fósforo LOFAR/DEMON (360° × 120 s).
    /// Se actualiza únicamente cuando cambia la paleta, teatro, trazas o transcurre ≥ 0.25 s.
    /// </summary>
    public ImageTexture GetWaterfallTexture(SubmarineSnapshot snap, SubPalette palette, bool reducedMotion)
    {
        bool paletteChanged = _waterfallPaletteId != palette.Id || _waterfallTheaterId != snap.Theater.Id;
        bool traceCountChanged = _lastTraceCount != snap.WaterfallTraces.Count;
        bool motionChanged = _lastWaterfallReduced != reducedMotion;
        bool timeAdvanced = Math.Abs(snap.ElapsedSeconds - _lastWaterfallElapsed) >= 0.25;

        if (_waterfallTexture != null && !paletteChanged && !traceCountChanged && !motionChanged && !timeAdvanced)
        {
            return _waterfallTexture;
        }

        _waterfallPaletteId = palette.Id;
        _waterfallTheaterId = snap.Theater.Id;
        _lastWaterfallElapsed = snap.ElapsedSeconds;
        _lastTraceCount = snap.WaterfallTraces.Count;
        _lastWaterfallReduced = reducedMotion;

        bool highContrast = palette.Id == SubPaletteId.AltoContraste;
        bool amber = palette.Id == SubPaletteId.CicAmbar;

        // Rampa de fósforo: fondo -> ruido ambiental -> traza media -> pico intenso
        Color bgCol = highContrast
            ? new Color(0.0f, 0.0f, 0.0f)
            : amber
                ? new Color(0.032f, 0.016f, 0.004f)
                : new Color(0.008f, 0.026f, 0.016f);

        Color midCol = highContrast
            ? palette.Primary
            : amber
                ? new Color(0.88f, 0.54f, 0.09f)
                : new Color(0.10f, 0.78f, 0.42f);

        Color hotCol = highContrast
            ? new Color(1.0f, 1.0f, 1.0f)
            : amber
                ? new Color(1.0f, 0.94f, 0.68f)
                : new Color(0.82f, 1.0f, 0.92f);

        Color pingCol = palette.Danger;
        Color ownCol = palette.Secondary;

        // Matriz de intensidad [0..1] para ruido + trazas + armónicos LOFAR
        float[,] intensity = new float[WaterfallHeight, WaterfallWidth];
        float[,] transient = new float[WaterfallHeight, WaterfallWidth];

        // Nivel de ruido ambiental oceánico realista según teatro
        float ambientBase = Math.Clamp((float)(snap.Theater.AmbientNoiseDb - 42.0) / 55.0f, 0.08f, 0.28f);
        if (highContrast) ambientBase *= 0.45f;

        uint timeSeed = reducedMotion ? 1337u : (uint)(snap.ElapsedSeconds * 4.0);

        for (int y = 0; y < WaterfallHeight; y++)
        {
            // Desplazamiento del grano con el tiempo para sensación real de cascada
            uint rowTime = (uint)(y + (reducedMotion ? 0 : (int)(snap.ElapsedSeconds * 3.0)));
            float scanline = (y % 2 == 0) ? 1.0f : 0.91f;

            for (int x = 0; x < WaterfallWidth; x++)
            {
                uint h = Hash2D((uint)x, rowTime, timeSeed ^ 0x9E3779B9u);
                float n = (h & 0xFF) / 255.0f;
                float n2 = ((h >> 8) & 0xFF) / 255.0f;
                // Ruido correlacionado suave tipo fósforo marino
                float val = ambientBase * (0.45f + (n * 0.55f) + (n2 * 0.18f)) * scanline;

                // Sutiles columnas de marcación cada 15° / 45°
                if (x % 45 == 0)
                {
                    val += highContrast ? 0.16f : 0.08f;
                }
                else if (x % 15 == 0 && (y % 4 == 0))
                {
                    val += 0.05f;
                }

                intensity[y, x] = val;
            }
        }

        // Líneas armónicas verticales continuas para contactos detectados (LOFAR/DEMON)
        foreach (var c in snap.Contacts)
        {
            if (!c.Alive || (!c.DetectedPassive && !c.DetectedVisual) || c.Allegiance == ContactAllegiance.Peligro)
            {
                continue;
            }
            var sig = SubmarineSession.GetAcousticSignature(c);
            float baseX = (float)SimVec2Mod360(c.LastBearingDeg);
            float contactBoost = c.Allegiance == ContactAllegiance.Neutral ? 0.52f : 0.72f;
            float speedFactor = (float)Math.Clamp(c.SpeedKnots / 14.0, 0.25, 1.15);

            // Bandas laterales tipo DEMON moduladas por número de palas
            int sidebandSpread = sig.BladeCount >= 7 ? 3 : sig.BladeCount >= 5 ? 5 : 4;
            for (int y = 0; y < WaterfallHeight; y++)
            {
                float ageNorm = (float)y / WaterfallHeight;
                float fade = Math.Clamp(1.0f - (ageNorm * 0.62f), 0.22f, 1.0f);
                float shimmer = reducedMotion
                    ? 1.0f
                    : 0.85f + 0.15f * MathF.Sin((float)(y * 0.35 + sig.EstimatedRpm * 0.06 + snap.ElapsedSeconds * 2.5));

                float core = contactBoost * speedFactor * fade * shimmer * 0.68f;
                AddWrappedGaussian(intensity, y, baseX, 1.9f, core);

                // Armónicos finos a izquierda/derecha (firma acústica DEMON)
                float harmonic = core * 0.38f;
                AddWrappedGaussian(intensity, y, baseX - sidebandSpread, 0.9f, harmonic);
                AddWrappedGaussian(intensity, y, baseX + sidebandSpread, 0.9f, harmonic);
            }
        }

        // Trazas históricas del snapshot (detecciones pasivas + transitorios de torpedo/PING)
        foreach (var tr in snap.WaterfallTraces)
        {
            double age = snap.ElapsedSeconds - tr.TimeSeconds;
            if (age < 0.0 || age > WaterfallWindowSeconds)
            {
                continue;
            }
            int py = Math.Clamp((int)((age / WaterfallWindowSeconds) * (WaterfallHeight - 1)), 0, WaterfallHeight - 1);
            float bx = (float)SimVec2Mod360(tr.BearingDeg);
            float ageFade = (float)Math.Clamp(1.0 - (age / (WaterfallWindowSeconds * 1.12)), 0.18, 1.0);
            float strength = (float)Math.Clamp(tr.Strength * ageFade, 0.15, 1.0);

            if (tr.IsTorpedoOrPing)
            {
                // Racha caliente vertical + destello horizontal transitorio por PING / torpedo
                for (int dy = -2; dy <= 2; dy++)
                {
                    int ry = py + dy;
                    if (ry < 0 || ry >= WaterfallHeight) continue;
                    float yFalloff = 1.0f - (Math.Abs(dy) / 3.0f);
                    AddWrappedGaussian(transient, ry, bx, 3.8f, strength * yFalloff * 1.15f);
                }
                // Salpicadura lateral sutil en la banda temporal del pulso
                AddWrappedGaussian(transient, py, bx, 18.0f, strength * 0.32f);
            }
            else
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ry = py + dy;
                    if (ry < 0 || ry >= WaterfallHeight) continue;
                    float yFalloff = dy == 0 ? 1.0f : 0.65f;
                    AddWrappedGaussian(intensity, ry, bx, 2.2f, strength * yFalloff * 0.85f);
                }
            }
        }

        // Línea sutil del rumbo propio en el buffer
        int ownX = Math.Clamp((int)SimVec2Mod360(snap.Player.HeadingDeg), 0, WaterfallWidth - 1);

        for (int y = 0; y < WaterfallHeight; y++)
        {
            for (int x = 0; x < WaterfallWidth; x++)
            {
                float v = Math.Clamp(intensity[y, x], 0f, 1f);
                float pingV = Math.Clamp(transient[y, x], 0f, 1f);

                float cr, cg, cb;
                if (v < 0.68f)
                {
                    float t = v / 0.68f;
                    cr = Mathf.Lerp(bgCol.R, midCol.R, t);
                    cg = Mathf.Lerp(bgCol.G, midCol.G, t);
                    cb = Mathf.Lerp(bgCol.B, midCol.B, t);
                }
                else
                {
                    float t = (v - 0.68f) / 0.32f;
                    cr = Mathf.Lerp(midCol.R, hotCol.R, t);
                    cg = Mathf.Lerp(midCol.G, hotCol.G, t);
                    cb = Mathf.Lerp(midCol.B, hotCol.B, t);
                }

                // Mezclar transitorios calientes (torpedos / PING)
                if (pingV > 0.02f)
                {
                    float pt = Math.Clamp(pingV, 0f, 1f);
                    cr = Mathf.Lerp(cr, pingCol.R, pt * 0.88f);
                    cg = Mathf.Lerp(cg, pingCol.G, pt * 0.88f);
                    cb = Mathf.Lerp(cb, pingCol.B, pt * 0.88f);
                    if (pingV > 0.82f)
                    {
                        float peak = (pingV - 0.82f) / 0.18f;
                        cr = Mathf.Lerp(cr, 1f, peak * 0.6f);
                        cg = Mathf.Lerp(cg, 1f, peak * 0.55f);
                        cb = Mathf.Lerp(cb, 1f, peak * 0.45f);
                    }
                }

                // Sutil marca vertical en rumbo propio (bafle de proa)
                if (x == ownX && (y % 6 < 4))
                {
                    cr = Mathf.Lerp(cr, ownCol.R, 0.36f);
                    cg = Mathf.Lerp(cg, ownCol.G, 0.36f);
                    cb = Mathf.Lerp(cb, ownCol.B, 0.36f);
                }

                int idx = ((y * WaterfallWidth) + x) * 4;
                _waterfallRgba[idx + 0] = (byte)Math.Clamp((int)(cr * 255f), 0, 255);
                _waterfallRgba[idx + 1] = (byte)Math.Clamp((int)(cg * 255f), 0, 255);
                _waterfallRgba[idx + 2] = (byte)Math.Clamp((int)(cb * 255f), 0, 255);
                _waterfallRgba[idx + 3] = 255;
            }
        }

        if (_waterfallImage == null)
        {
            _waterfallImage = Image.CreateFromData(WaterfallWidth, WaterfallHeight, useMipmaps: false, Image.Format.Rgba8, _waterfallRgba);
            _waterfallTexture = ImageTexture.CreateFromImage(_waterfallImage);
        }
        else
        {
            _waterfallImage.SetData(WaterfallWidth, WaterfallHeight, useMipmaps: false, Image.Format.Rgba8, _waterfallRgba);
            _waterfallTexture!.Update(_waterfallImage);
        }

        return _waterfallTexture;
    }

    /// <summary>
    /// Dibuja en el periscopio una silueta naval detallada por <see cref="ContactKind"/>,
    /// escalada por distancia y con escorzo/orientación según ángulo de proa (AOB).
    /// </summary>
    public static void DrawPeriscopeSilhouette(
        CanvasItem canvas,
        ContactState contact,
        GodotVec2 waterlineCenter,
        double distanceMeters,
        double aobDegrees,
        SubPalette palette,
        double animTime,
        bool reducedMotion)
    {
        // Escalado limpio por perspectiva con tamaño legible incluso a larga distancia
        float distFactor = (float)Math.Clamp(2350.0 / Math.Max(420.0, distanceMeters), 0.34, 2.25);

        // Escorzo horizontal según AOB (-180..+180). Proa/Popa se ven más estrechas; través a escala plena.
        double aobRad = Math.Abs(aobDegrees) * (Math.PI / 180.0);
        float aspectWidth = Mathf.Lerp(0.40f, 1.0f, (float)Math.Abs(Math.Sin(aobRad)));
        // Si AOB > 0 (target muestra estribor), proa apunta a la izquierda (-1); si < 0, a la derecha (+1).
        float facing = aobDegrees >= 0.0 ? -1.0f : 1.0f;

        float sx = distFactor * aspectWidth * facing;
        float sy = distFactor;
        float sAbs = distFactor;

        Color baseHull = contact.Allegiance switch
        {
            ContactAllegiance.Neutral => palette.Id == SubPaletteId.AltoContraste
                ? new Color(0.55f, 0.85f, 1.0f)
                : new Color(0.18f, 0.30f, 0.36f),
            ContactAllegiance.Peligro => palette.Warning.Darkened(0.15f),
            _ => palette.Id == SubPaletteId.AltoContraste
                ? new Color(0.88f, 0.92f, 0.95f)
                : palette.Id == SubPaletteId.CicAmbar
                    ? new Color(0.28f, 0.21f, 0.14f)
                    : new Color(0.14f, 0.24f, 0.26f)
        };

        Color rimCol = contact.Allegiance switch
        {
            ContactAllegiance.Neutral => palette.Neutral,
            ContactAllegiance.Peligro => palette.Warning,
            _ => palette.Danger
        };

        Color darkHull = baseHull.Darkened(0.42f);
        Color lightSuper = baseHull.Lightened(0.24f);
        Color foamCol = new(palette.Text.R, palette.Text.G, palette.Text.B, palette.Id == SubPaletteId.AltoContraste ? 0.88f : 0.62f);

        float bobY = reducedMotion ? 0f : (float)Math.Sin((animTime * 1.4) + (contact.Id * 1.7)) * 1.4f * Math.Min(1.2f, sAbs);
        GodotVec2 o = new(waterlineCenter.X, waterlineCenter.Y + bobY);

        GodotVec2 P(float x, float y) => new(o.X + (x * sx), o.Y - (y * sy));
        GodotVec2 PRefl(float x, float y) => new(o.X + (x * sx), o.Y + (y * sy * 0.42f));

        // Reflejo oscuro suave sobre el agua bajo la línea de flotación
        if (contact.Kind != ContactKind.Mina)
        {
            float reflHalfW = contact.Kind is ContactKind.Petrolero or ContactKind.Mercante or ContactKind.Neutral ? 44f : 36f;
            Color reflCol = new(darkHull.R, darkHull.G, darkHull.B, 0.34f);
            canvas.DrawColoredPolygon(new[]
            {
                PRefl(-reflHalfW, 0f),
                PRefl(reflHalfW, 0f),
                PRefl(reflHalfW * 0.85f, 12f),
                PRefl(-reflHalfW * 0.85f, 12f)
            }, reflCol);
        }

        switch (contact.Kind)
        {
            case ContactKind.DestructorAsw:
                DrawWarshipSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion, isDestroyer: true);
                break;

            case ContactKind.FragataAsw:
                DrawWarshipSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion, isDestroyer: false);
                break;

            case ContactKind.Mercante:
                DrawMerchantSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion, isNeutralContainer: false);
                break;

            case ContactKind.Neutral:
                DrawMerchantSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion, isNeutralContainer: true);
                break;

            case ContactKind.Petrolero:
                DrawTankerSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion);
                break;

            case ContactKind.SubmarinoEnemigo:
                DrawSurfacedSubSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion);
                break;

            case ContactKind.Mina:
                DrawMineSilhouette(canvas, o, sAbs, darkHull, palette.Warning, foamCol, animTime, reducedMotion);
                break;

            case ContactKind.Tempano:
                DrawIcebergSilhouette(canvas, P, o, sAbs, palette, foamCol);
                break;

            case ContactKind.HelicopterAsw:
                DrawHelicopterAswSilhouette(canvas, o, sAbs, baseHull, lightSuper, rimCol, animTime, reducedMotion);
                break;

            default:
                DrawMerchantSilhouette(canvas, P, o, sx, sy, sAbs, baseHull, darkHull, lightSuper, rimCol, foamCol, animTime, reducedMotion, isNeutralContainer: false);
                break;
        }
    }

    private static void DrawWarshipSilhouette(
        CanvasItem canvas,
        Func<float, float, GodotVec2> P,
        GodotVec2 o,
        float sx, float sy, float sAbs,
        Color hull, Color dark, Color light, Color rim, Color foam,
        double animTime, bool reducedMotion,
        bool isDestroyer)
    {
        float len = isDestroyer ? 46f : 38f;
        float freeboard = isDestroyer ? 9.5f : 8.5f;

        // Estela y espuma de proa
        DrawShipWakeAndSpray(canvas, P, len, sAbs, foam, animTime, reducedMotion);

        // Casco esbelto con proa lanzada y arrufo
        GodotVec2[] hullPoly =
        {
            P(-len * 0.96f, 0f),
            P(-len * 0.99f, freeboard * 0.85f),
            P(-len * 0.55f, freeboard * 0.72f),
            P(len * 0.52f, freeboard * 0.78f),
            P(len * 1.06f, freeboard * 1.18f),
            P(len * 0.94f, 0f)
        };
        canvas.DrawColoredPolygon(hullPoly, hull);
        canvas.DrawPolyline(new[] { hullPoly[1], hullPoly[2], hullPoly[3], hullPoly[4] }, rim, Math.Max(1f, 1.1f * sAbs * 0.65f));

        // Torreta de proa + cañón
        canvas.DrawColoredPolygon(new[]
        {
            P(len * 0.52f, freeboard * 0.78f),
            P(len * 0.56f, freeboard * 1.38f),
            P(len * 0.72f, freeboard * 1.38f),
            P(len * 0.75f, freeboard * 0.88f)
        }, light);
        canvas.DrawLine(P(len * 0.71f, freeboard * 1.22f), P(len * 0.90f, freeboard * 1.44f), rim, Math.Max(1f, 1.4f * sAbs * 0.7f));

        // Superestructura de puente escalonada
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.25f, freeboard * 0.74f),
            P(-len * 0.22f, freeboard * 2.15f),
            P(len * 0.14f, freeboard * 2.25f),
            P(len * 0.26f, freeboard * 2.60f),
            P(len * 0.34f, freeboard * 2.60f),
            P(len * 0.42f, freeboard * 1.55f),
            P(len * 0.45f, freeboard * 0.78f)
        }, dark);

        // Alas del puente iluminadas
        canvas.DrawColoredPolygon(new[]
        {
            P(len * 0.15f, freeboard * 2.15f),
            P(len * 0.22f, freeboard * 2.85f),
            P(len * 0.34f, freeboard * 2.85f),
            P(len * 0.38f, freeboard * 2.15f)
        }, light);

        // Chimenea(s) inclinadas (raked funnels)
        float f1x = isDestroyer ? 0.0f : -len * 0.10f;
        canvas.DrawColoredPolygon(new[]
        {
            P(f1x - 4.5f, freeboard * 1.95f),
            P(f1x - 7.0f, freeboard * 3.15f),
            P(f1x + 0.5f, freeboard * 3.15f),
            P(f1x + 2.5f, freeboard * 1.95f)
        }, hull);
        DrawSmokePlume(canvas, P(f1x - 3.2f, freeboard * 3.2f), sx, sy, sAbs, rim, animTime, reducedMotion, 1.0f);

        if (isDestroyer)
        {
            float f2x = -len * 0.32f;
            canvas.DrawColoredPolygon(new[]
            {
                P(f2x - 4.0f, freeboard * 1.55f),
                P(f2x - 6.2f, freeboard * 2.75f),
                P(f2x + 0.5f, freeboard * 2.75f),
                P(f2x + 2.2f, freeboard * 1.55f)
            }, hull);
            DrawSmokePlume(canvas, P(f2x - 2.8f, freeboard * 2.8f), sx, sy, sAbs, rim, animTime + 1.1, reducedMotion, 0.72f);

            // Torreta de popa
            canvas.DrawColoredPolygon(new[]
            {
                P(-len * 0.76f, freeboard * 0.76f),
                P(-len * 0.73f, freeboard * 1.30f),
                P(-len * 0.58f, freeboard * 1.30f),
                P(-len * 0.55f, freeboard * 0.76f)
            }, light);
            canvas.DrawLine(P(-len * 0.72f, freeboard * 1.16f), P(-len * 0.88f, freeboard * 1.32f), rim, Math.Max(1f, 1.2f * sAbs * 0.65f));
        }
        else
        {
            // Hangar / cubierta ASW de popa en fragata
            canvas.DrawColoredPolygon(new[]
            {
                P(-len * 0.60f, freeboard * 0.75f),
                P(-len * 0.58f, freeboard * 1.48f),
                P(-len * 0.25f, freeboard * 1.52f),
                P(-len * 0.22f, freeboard * 0.75f)
            }, dark);
        }

        // Mástil de celosía y cúpula de radar giratoria
        float mastX = len * 0.24f;
        canvas.DrawLine(P(mastX - 2f, freeboard * 2.80f), P(mastX - 0.5f, freeboard * 4.75f), rim, Math.Max(1f, 1.2f * sAbs * 0.7f));
        canvas.DrawLine(P(mastX + 2.5f, freeboard * 2.75f), P(mastX - 0.5f, freeboard * 4.75f), dark, Math.Max(1f, 1.0f * sAbs * 0.65f));
        // Cruceta y radar dome
        canvas.DrawLine(P(mastX - 5.5f, freeboard * 4.05f), P(mastX + 4.5f, freeboard * 4.05f), rim, 1f);
        canvas.DrawCircle(P(mastX - 0.5f, freeboard * 4.82f), Math.Max(1.6f, 2.2f * sAbs * 0.7f), rim);

        // Línea de flotación nítida
        canvas.DrawLine(P(-len * 1.02f, 0.2f), P(len * 0.98f, 0.2f), foam, Math.Max(1f, 1.2f * sAbs * 0.6f));
    }

    private static void DrawMerchantSilhouette(
        CanvasItem canvas,
        Func<float, float, GodotVec2> P,
        GodotVec2 o,
        float sx, float sy, float sAbs,
        Color hull, Color dark, Color light, Color rim, Color foam,
        double animTime, bool reducedMotion,
        bool isNeutralContainer)
    {
        float len = 44f;
        float freeboard = 9.2f;

        DrawShipWakeAndSpray(canvas, P, len, sAbs, foam, animTime, reducedMotion);

        // Casco mercante lleno
        GodotVec2[] hullPoly =
        {
            P(-len * 0.95f, 0f),
            P(-len * 0.98f, freeboard * 1.02f),
            P(len * 0.85f, freeboard * 1.05f),
            P(len * 1.02f, freeboard * 1.38f),
            P(len * 0.94f, 0f)
        };
        canvas.DrawColoredPolygon(hullPoly, hull);
        canvas.DrawPolyline(new[] { hullPoly[1], hullPoly[2], hullPoly[3] }, rim, Math.Max(1f, 1.0f * sAbs * 0.65f));

        // Superestructura de puente elevada a popa
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.80f, freeboard * 1.02f),
            P(-len * 0.78f, freeboard * 2.95f),
            P(-len * 0.50f, freeboard * 2.95f),
            P(-len * 0.46f, freeboard * 1.04f)
        }, light);
        // Alas de puente
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.74f, freeboard * 2.95f),
            P(-len * 0.71f, freeboard * 3.45f),
            P(-len * 0.52f, freeboard * 3.45f),
            P(-len * 0.48f, freeboard * 2.95f)
        }, dark);
        // Chimenea a popa
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.72f, freeboard * 2.95f),
            P(-len * 0.76f, freeboard * 3.95f),
            P(-len * 0.60f, freeboard * 3.95f),
            P(-len * 0.58f, freeboard * 2.95f)
        }, hull);
        DrawSmokePlume(canvas, P(-len * 0.68f, freeboard * 4.0f), sx, sy, sAbs, rim, animTime, reducedMotion, 0.9f);

        // Bodegas y contenedores en cubierta
        Color boxA = isNeutralContainer ? rim.Darkened(0.28f) : dark;
        Color boxB = isNeutralContainer ? light : hull.Lightened(0.14f);
        float[] bays = { -0.36f, -0.04f, 0.28f, 0.56f };
        for (int i = 0; i < bays.Length; i++)
        {
            float bx = bays[i] * len;
            float bw = len * 0.24f;
            float bh = isNeutralContainer
                ? freeboard * (i % 2 == 0 ? 1.85f : 1.55f)
                : freeboard * (i == 2 ? 1.48f : 1.32f);
            canvas.DrawColoredPolygon(new[]
            {
                P(bx, freeboard * 1.03f),
                P(bx, bh),
                P(bx + bw, bh),
                P(bx + bw, freeboard * 1.03f)
            }, i % 2 == 0 ? boxA : boxB);
        }

        // Grúas de cubierta / puntales de carga
        float[] cranes = { -0.10f, 0.24f, 0.58f };
        foreach (float cr in cranes)
        {
            float cx = cr * len;
            canvas.DrawLine(P(cx, freeboard * 1.04f), P(cx, freeboard * 2.95f), rim, Math.Max(1f, 1.0f * sAbs * 0.6f));
            canvas.DrawLine(P(cx, freeboard * 2.85f), P(cx + 9f, freeboard * 3.25f), dark, Math.Max(1f, 0.9f * sAbs * 0.55f));
        }

        // Mástil de proa
        canvas.DrawLine(P(len * 0.84f, freeboard * 1.08f), P(len * 0.82f, freeboard * 2.65f), rim, 1f);
        canvas.DrawLine(P(-len * 0.98f, 0.2f), P(len * 0.96f, 0.2f), foam, Math.Max(1f, 1.1f * sAbs * 0.6f));
    }

    private static void DrawTankerSilhouette(
        CanvasItem canvas,
        Func<float, float, GodotVec2> P,
        GodotVec2 o,
        float sx, float sy, float sAbs,
        Color hull, Color dark, Color light, Color rim, Color foam,
        double animTime, bool reducedMotion)
    {
        float len = 52f;
        float freeboard = 6.6f;

        DrawShipWakeAndSpray(canvas, P, len, sAbs, foam, animTime, reducedMotion);

        // Casco muy largo y bajo de petrolero
        GodotVec2[] hullPoly =
        {
            P(-len * 0.96f, 0f),
            P(-len * 0.98f, freeboard * 1.05f),
            P(len * 0.82f, freeboard * 1.02f),
            P(len * 1.02f, freeboard * 1.62f),
            P(len * 0.96f, 0f)
        };
        canvas.DrawColoredPolygon(hullPoly, hull);
        canvas.DrawPolyline(new[] { hullPoly[1], hullPoly[2], hullPoly[3] }, rim, Math.Max(1f, 1.0f * sAbs * 0.65f));

        // Pasarela central y tuberías/válvulas (manifold)
        canvas.DrawLine(P(-len * 0.52f, freeboard * 1.32f), P(len * 0.72f, freeboard * 1.32f), light, Math.Max(1f, 1.1f * sAbs * 0.6f));
        for (float mx = -0.25f; mx <= 0.45f; mx += 0.35f)
        {
            canvas.DrawColoredPolygon(new[]
            {
                P((mx - 0.05f) * len, freeboard * 1.02f),
                P((mx - 0.05f) * len, freeboard * 1.65f),
                P((mx + 0.05f) * len, freeboard * 1.65f),
                P((mx + 0.05f) * len, freeboard * 1.02f)
            }, dark);
        }

        // Puente y chimenea masiva a popa
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.86f, freeboard * 1.05f),
            P(-len * 0.84f, freeboard * 3.45f),
            P(-len * 0.58f, freeboard * 3.45f),
            P(-len * 0.54f, freeboard * 1.05f)
        }, light);
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.80f, freeboard * 3.45f),
            P(-len * 0.84f, freeboard * 4.55f),
            P(-len * 0.66f, freeboard * 4.55f),
            P(-len * 0.63f, freeboard * 3.45f)
        }, dark);
        DrawSmokePlume(canvas, P(-len * 0.75f, freeboard * 4.6f), sx, sy, sAbs, rim, animTime, reducedMotion, 1.15f);

        // Pequeño castillo de proa / mástil radar
        canvas.DrawLine(P(len * 0.86f, freeboard * 1.35f), P(len * 0.86f, freeboard * 2.65f), rim, 1f);
        canvas.DrawLine(P(-len * 0.99f, 0.2f), P(len * 0.99f, 0.2f), foam, Math.Max(1f, 1.2f * sAbs * 0.6f));
    }

    private static void DrawSurfacedSubSilhouette(
        CanvasItem canvas,
        Func<float, float, GodotVec2> P,
        GodotVec2 o,
        float sx, float sy, float sAbs,
        Color hull, Color dark, Color light, Color rim, Color foam,
        double animTime, bool reducedMotion)
    {
        float len = 36f;
        float freeboard = 4.2f;

        // Espuma blanca larga en la línea de flotación de un submarino en superficie
        DrawShipWakeAndSpray(canvas, P, len * 0.92f, sAbs, foam, animTime, reducedMotion);

        // Casco hidrodinámico bajo
        GodotVec2[] hullPoly =
        {
            P(-len * 0.95f, 0f),
            P(-len * 0.88f, freeboard * 0.95f),
            P(len * 0.68f, freeboard * 1.05f),
            P(len * 0.98f, freeboard * 0.65f),
            P(len * 0.95f, 0f)
        };
        canvas.DrawColoredPolygon(hullPoly, dark);
        canvas.DrawPolyline(new[] { hullPoly[1], hullPoly[2], hullPoly[3] }, rim, Math.Max(1f, 1.1f * sAbs * 0.65f));

        // Vela / torre de mando
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.14f, freeboard * 0.98f),
            P(-len * 0.10f, freeboard * 3.15f),
            P(len * 0.18f, freeboard * 3.15f),
            P(len * 0.24f, freeboard * 0.98f)
        }, hull);
        // Plano de proa en la vela
        canvas.DrawLine(P(len * 0.08f, freeboard * 2.25f), P(len * 0.34f, freeboard * 2.25f), light, Math.Max(1.2f, 1.8f * sAbs * 0.65f));
        // Mástiles de periscopio / snorkel
        canvas.DrawLine(P(len * 0.05f, freeboard * 3.15f), P(len * 0.05f, freeboard * 4.55f), rim, Math.Max(1f, 1.1f * sAbs * 0.6f));
        canvas.DrawLine(P(-len * 0.04f, freeboard * 3.15f), P(-len * 0.04f, freeboard * 3.95f), light, Math.Max(1f, 0.9f * sAbs * 0.55f));
        // Timón vertical de popa
        canvas.DrawColoredPolygon(new[]
        {
            P(-len * 0.92f, freeboard * 0.55f),
            P(-len * 0.96f, freeboard * 1.95f),
            P(-len * 0.84f, freeboard * 1.95f),
            P(-len * 0.80f, freeboard * 0.85f)
        }, hull);

        canvas.DrawLine(P(-len * 0.98f, 0.2f), P(len * 0.98f, 0.2f), foam, Math.Max(1f, 1.2f * sAbs * 0.6f));
    }

    private static void DrawMineSilhouette(
        CanvasItem canvas,
        GodotVec2 o,
        float sAbs,
        Color darkHull,
        Color warnCol,
        Color foamCol,
        double animTime,
        bool reducedMotion)
    {
        float r = Math.Max(4.5f, 7.5f * sAbs);
        GodotVec2 center = o + new GodotVec2(0f, -r * 0.55f);

        // Anillo de espuma en línea de flotación
        float ripple = reducedMotion ? 1.0f : 1.0f + 0.08f * MathF.Sin((float)animTime * 2.2f);
        canvas.DrawArc(o, r * 1.65f * ripple, 0f, Mathf.Tau, 18, new Color(foamCol.R, foamCol.G, foamCol.B, 0.55f), 1.1f);

        // Cuernos Hertz de disparo radial
        int horns = 7;
        for (int i = 0; i < horns; i++)
        {
            float ang = ((i / (float)horns) * Mathf.Tau) - (Mathf.Pi * 0.5f);
            GodotVec2 dir = new(MathF.Cos(ang), MathF.Sin(ang));
            canvas.DrawLine(center + (dir * r * 0.72f), center + (dir * r * 1.48f), warnCol, Math.Max(1.2f, 1.6f * sAbs * 0.6f));
        }

        // Esfera metálica oscura con reflejo superior
        canvas.DrawCircle(center, r, darkHull);
        canvas.DrawArc(center, r, 0f, Mathf.Tau, 20, warnCol, 1.1f);
        canvas.DrawCircle(center + new GodotVec2(-r * 0.30f, -r * 0.28f), r * 0.22f, new Color(warnCol.R, warnCol.G, warnCol.B, 0.55f));
    }

    private static void DrawIcebergSilhouette(
        CanvasItem canvas,
        Func<float, float, GodotVec2> P,
        GodotVec2 o,
        float sAbs,
        SubPalette palette,
        Color foamCol)
    {
        Color bright = palette.Id == SubPaletteId.AltoContraste
            ? new Color(0.95f, 0.98f, 1.0f)
            : palette.Id == SubPaletteId.CicAmbar
                ? new Color(0.76f, 0.64f, 0.44f)
                : new Color(0.68f, 0.88f, 0.95f);
        Color mid = bright.Darkened(0.28f);
        Color shadow = bright.Darkened(0.56f);

        // Caras facetadas de témpano polar
        canvas.DrawColoredPolygon(new[]
        {
            new GodotVec2(o.X - 28f * sAbs, o.Y),
            new GodotVec2(o.X - 18f * sAbs, o.Y - 19f * sAbs),
            new GodotVec2(o.X - 4f * sAbs, o.Y - 29f * sAbs),
            new GodotVec2(o.X + 4f * sAbs, o.Y - 14f * sAbs),
            new GodotVec2(o.X + 1f * sAbs, o.Y)
        }, shadow);

        canvas.DrawColoredPolygon(new[]
        {
            new GodotVec2(o.X - 4f * sAbs, o.Y - 29f * sAbs),
            new GodotVec2(o.X + 11f * sAbs, o.Y - 22f * sAbs),
            new GodotVec2(o.X + 26f * sAbs, o.Y - 9f * sAbs),
            new GodotVec2(o.X + 30f * sAbs, o.Y),
            new GodotVec2(o.X + 1f * sAbs, o.Y)
        }, bright);

        canvas.DrawColoredPolygon(new[]
        {
            new GodotVec2(o.X - 16f * sAbs, o.Y - 14f * sAbs),
            new GodotVec2(o.X - 4f * sAbs, o.Y - 29f * sAbs),
            new GodotVec2(o.X + 5f * sAbs, o.Y - 8f * sAbs),
            new GodotVec2(o.X - 8f * sAbs, o.Y)
        }, mid);

        // Masa sumergida translúcida bajo la línea de flotación
        canvas.DrawColoredPolygon(new[]
        {
            new GodotVec2(o.X - 30f * sAbs, o.Y),
            new GodotVec2(o.X + 32f * sAbs, o.Y),
            new GodotVec2(o.X + 22f * sAbs, o.Y + 9f * sAbs),
            new GodotVec2(o.X - 24f * sAbs, o.Y + 8f * sAbs)
        }, new Color(bright.R, bright.G, bright.B, 0.22f));

        // Espuma rompiente en base
        canvas.DrawLine(new GodotVec2(o.X - 31f * sAbs, o.Y + 0.5f), new GodotVec2(o.X + 33f * sAbs, o.Y + 0.5f), foamCol, Math.Max(1.2f, 1.8f * sAbs * 0.65f));
        _ = P;
    }

    private static void DrawShipWakeAndSpray(
        CanvasItem canvas,
        Func<float, float, GodotVec2> P,
        float len,
        float sAbs,
        Color foam,
        double animTime,
        bool reducedMotion)
    {
        float pulse = reducedMotion ? 1.0f : 0.85f + 0.15f * MathF.Sin((float)animTime * 4.2f);
        // Estela de popa
        canvas.DrawLine(P(-len * 1.00f, 0.2f), P(-len * 1.48f, -0.3f), new Color(foam.R, foam.G, foam.B, 0.38f), Math.Max(1f, 2.0f * sAbs * 0.65f));
        // Rocío / espuma en la roda (bow spray)
        GodotVec2 bow = P(len * 0.99f, 0.6f);
        canvas.DrawCircle(bow, Math.Max(1.4f, 3.0f * sAbs * pulse), new Color(foam.R, foam.G, foam.B, 0.62f));
        canvas.DrawCircle(P(len * 0.90f, 2.2f * pulse), Math.Max(1.0f, 2.1f * sAbs * pulse), new Color(foam.R, foam.G, foam.B, 0.42f));
    }

    private static void DrawSmokePlume(
        CanvasItem canvas,
        GodotVec2 funnelTop,
        float sx, float sy, float sAbs,
        Color tint,
        double animTime,
        bool reducedMotion,
        float scale)
    {
        int puffs = 5;
        for (int i = 0; i < puffs; i++)
        {
            float t = (i / (float)puffs);
            float drift = reducedMotion ? 0f : (float)((animTime * 0.45 + i * 0.2) % 1.0) * 0.18f;
            float u = t + drift;
            float px = funnelTop.X - (u * 26f * sx * scale);
            float py = funnelTop.Y - (u * 13f * sy * scale) - (MathF.Sin(u * 4.2f) * 1.5f * sAbs);
            float rad = Math.Max(1.6f, (2.4f + (u * 6.5f)) * sAbs * scale * 0.68f);
            float alpha = Math.Clamp((1.0f - u) * 0.28f, 0.03f, 0.28f);
            canvas.DrawCircle(new GodotVec2(px, py), rad, new Color(tint.R * 0.65f, tint.G * 0.65f, tint.B * 0.65f, alpha));
        }
    }

    /// <summary>
    /// Dibuja la silueta cenital esculpida del submarino propio en el mapa CIC,
    /// diferenciada por clase (<see cref="SubClassId"/>).
    /// </summary>
    public static void DrawOwnSubmarineHull(
        CanvasItem canvas,
        GodotVec2 center,
        double headingDeg,
        SubClassId subClass,
        SubPalette palette)
    {
        float hdgRad = (float)(headingDeg * (Math.PI / 180.0));
        GodotVec2 fwd = new(MathF.Sin(hdgRad), -MathF.Cos(hdgRad));
        GodotVec2 right = new(MathF.Cos(hdgRad), MathF.Sin(hdgRad));

        GodotVec2 P(float along, float across) => center + (fwd * along) + (right * across);

        float length = subClass switch
        {
            SubClassId.Virginia => 23f,
            SubClassId.LosAngeles688i => 22f,
            SubClassId.Gato => 20f,
            SubClassId.Kilo => 18.5f,
            SubClassId.TypeViiC => 18f,
            SubClassId.Type212A => 16.5f,
            _ => 18f
        };
        float beam = subClass switch
        {
            SubClassId.Virginia => 4.8f,
            SubClassId.LosAngeles688i => 4.6f,
            SubClassId.Kilo => 4.5f,
            SubClassId.Type212A => 4.2f,
            _ => 3.6f
        };

        // Casco principal (proa roma, cuerpo cilíndrico, popa afilada)
        GodotVec2[] hull =
        {
            P(length * 0.60f, 0f),
            P(length * 0.42f, beam * 0.85f),
            P(length * 0.12f, beam),
            P(-length * 0.28f, beam * 0.86f),
            P(-length * 0.56f, beam * 0.34f),
            P(-length * 0.66f, 0f),
            P(-length * 0.56f, -beam * 0.34f),
            P(-length * 0.28f, -beam * 0.86f),
            P(length * 0.12f, -beam),
            P(length * 0.42f, -beam * 0.85f)
        };
        canvas.DrawColoredPolygon(hull, palette.Bg.Lightened(0.18f));
        canvas.DrawPolyline(hull.Append(hull[0]).ToArray(), palette.Primary, 1.8f);

        // Planos de proa / vela (fairwater planes)
        float planeAlong = subClass == SubClassId.LosAngeles688i ? length * 0.16f : length * 0.32f;
        canvas.DrawLine(P(planeAlong, -beam * 1.65f), P(planeAlong, beam * 1.65f), palette.Primary, 2.0f);

        // Estabilizadores de popa / timón en X para 212A
        float sternAlong = -length * 0.46f;
        canvas.DrawLine(P(sternAlong, -beam * 1.25f), P(sternAlong, beam * 1.25f), palette.Secondary, 1.7f);

        // Vela / torre de mando esculpida
        GodotVec2[] sail =
        {
            P(length * 0.22f, 0f),
            P(length * 0.14f, beam * 0.44f),
            P(-length * 0.06f, beam * 0.44f),
            P(-length * 0.10f, 0f),
            P(-length * 0.06f, -beam * 0.44f),
            P(length * 0.14f, -beam * 0.44f)
        };
        canvas.DrawColoredPolygon(sail, palette.Primary);
        canvas.DrawCircle(P(length * 0.08f, 0f), 1.6f, palette.Bg);
    }

    private static void DrawHelicopterAswSilhouette(
        CanvasItem canvas,
        GodotVec2 o,
        float sAbs,
        Color hull, Color light, Color rim,
        double animTime, bool reducedMotion)
    {
        float yHover = -38f * sAbs + (reducedMotion ? 0f : MathF.Sin((float)animTime * 2.4f) * 3f * sAbs);
        GodotVec2 h = new(o.X, o.Y + yHover);
        // Cable dipping sonar hacia el agua
        canvas.DrawLine(h + new GodotVec2(0, 4f * sAbs), new GodotVec2(o.X, o.Y), new Color(rim.R, rim.G, rim.B, 0.55f), 1.2f);
        // Fuselaje y cola
        canvas.DrawColoredPolygon(new[]
        {
            h + new GodotVec2(-18f * sAbs, 0f),
            h + new GodotVec2(-8f * sAbs, -6f * sAbs),
            h + new GodotVec2(12f * sAbs, -5f * sAbs),
            h + new GodotVec2(24f * sAbs, -2f * sAbs),
            h + new GodotVec2(24f * sAbs, 2f * sAbs),
            h + new GodotVec2(12f * sAbs, 4f * sAbs),
            h + new GodotVec2(-10f * sAbs, 5f * sAbs)
        }, hull);
        // Cabina clara
        canvas.DrawRect(new Rect2(h + new GodotVec2(-12f * sAbs, -4f * sAbs), new GodotVec2(8f * sAbs, 4f * sAbs)), light);
        // Rotor principal giratorio
        float bladeSpan = reducedMotion ? 26f * sAbs : (14f + 14f * MathF.Abs(MathF.Cos((float)animTime * 18f))) * sAbs;
        canvas.DrawLine(h + new GodotVec2(-bladeSpan, -9f * sAbs), h + new GodotVec2(bladeSpan, -9f * sAbs), rim, 2.0f);
        canvas.DrawLine(h + new GodotVec2(0f, -9f * sAbs), h + new GodotVec2(0f, -5f * sAbs), rim, 1.5f);
    }

    private static void AddWrappedGaussian(float[,] buffer, int row, float centerX, float sigma, float peak)
    {
        int radius = (int)Math.Ceiling(sigma * 2.5f);
        int baseI = (int)Math.Round(centerX);
        float invTwoSigmaSq = 1.0f / Math.Max(0.25f, 2.0f * sigma * sigma);
        for (int dx = -radius; dx <= radius; dx++)
        {
            int ix = (baseI + dx) % WaterfallWidth;
            if (ix < 0) ix += WaterfallWidth;
            float dist = ix - centerX;
            if (dist > WaterfallWidth * 0.5f) dist -= WaterfallWidth;
            if (dist < -WaterfallWidth * 0.5f) dist += WaterfallWidth;
            float w = MathF.Exp(-(dist * dist) * invTwoSigmaSq);
            buffer[row, ix] += peak * w;
        }
    }

    private static double SimVec2Mod360(double deg)
    {
        double m = deg % 360.0;
        return m < 0.0 ? m + 360.0 : m;
    }

    private static uint Hash2D(uint x, uint y, uint seed)
    {
        uint h = seed ^ (x * 374761393u) ^ (y * 668265263u);
        h = (h ^ (h >> 13)) * 1274126177u;
        return h ^ (h >> 16);
    }
}
