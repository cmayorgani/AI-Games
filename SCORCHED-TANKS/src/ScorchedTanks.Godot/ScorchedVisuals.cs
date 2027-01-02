using System;
using Godot;
using ScorchedTanks.Simulation;

namespace ScorchedTanks.GodotUi;

public sealed class ScorchedVisuals
{
    private Image? _terrainImage;
    private ImageTexture? _terrainTexture;
    private byte[]? _rgbaBuffer;
    private int _lastTerrainVersion = -1;
    private string _lastBiomeId = "";
    private bool _lastHighContrast;

    private ImageTexture? _skyTexture;
    private string _lastSkyKey = "";

    public ImageTexture GetOrUpdateTerrainTexture(ScorchedSession session, GamePalette palette)
    {
        int w = session.Width;
        int h = session.Height;
        bool needFullRebuild =
            _terrainImage == null ||
            _terrainTexture == null ||
            _rgbaBuffer == null ||
            _lastBiomeId != session.Biome.Id ||
            _lastHighContrast != palette.HighContrastMode;

        if (needFullRebuild)
        {
            _rgbaBuffer = new byte[w * h * 4];
            RebuildRegion(session, palette, 0, 0, w - 1, h - 1);
            _terrainImage = Image.CreateFromData(w, h, false, Image.Format.Rgba8, _rgbaBuffer);
            _terrainTexture = ImageTexture.CreateFromImage(_terrainImage);
            _lastBiomeId = session.Biome.Id;
            _lastHighContrast = palette.HighContrastMode;
            _lastTerrainVersion = session.TerrainVersion;
            session.ClearDirtyRect();
            return _terrainTexture;
        }

        if (_lastTerrainVersion != session.TerrainVersion)
        {
            var dirty = session.PendingDirtyRect;
            if (!dirty.IsEmpty)
            {
                RebuildRegion(session, palette, dirty.MinX, dirty.MinY, dirty.MaxX, dirty.MaxY);
                _terrainImage!.SetData(w, h, false, Image.Format.Rgba8, _rgbaBuffer!);
                _terrainTexture!.Update(_terrainImage);
            }
            _lastTerrainVersion = session.TerrainVersion;
            session.ClearDirtyRect();
        }

        return _terrainTexture!;
    }

    private void RebuildRegion(ScorchedSession session, GamePalette palette, int minX, int minY, int maxX, int maxY)
    {
        var biome = session.Biome;
        int w = session.Width;
        int h = session.Height;
        byte[] terrain = session.Terrain;
        byte[] rgba = _rgbaBuffer!;

        Color topsoil = palette.HighContrastMode ? new Color("#E5E5E5") : new Color(biome.TopsoilHex);
        Color earthL = palette.HighContrastMode ? new Color("#666666") : new Color(biome.EarthLightHex);
        Color earthD = palette.HighContrastMode ? new Color("#3B3B3B") : new Color(biome.EarthDarkHex);
        Color bedrock = palette.HighContrastMode ? new Color("#1F1F1F") : new Color(biome.BedrockHex);
        Color scorched = palette.HighContrastMode ? new Color("#050505") : new Color(biome.ScorchedHex);

        int x0 = Math.Clamp(minX, 0, w - 1);
        int x1 = Math.Clamp(maxX, 0, w - 1);
        int y0 = Math.Clamp(minY, 0, h - 1);
        int y1 = Math.Clamp(maxY, 0, h - 1);

        for (int y = y0; y <= y1; y++)
        {
            int rowIdx = y * w;
            for (int x = x0; x <= x1; x++)
            {
                int idx = rowIdx + x;
                int pIdx = idx * 4;
                TerrainMaterial mat = (TerrainMaterial)terrain[idx];

                if (mat == TerrainMaterial.Empty)
                {
                    rgba[pIdx] = 0;
                    rgba[pIdx + 1] = 0;
                    rgba[pIdx + 2] = 0;
                    rgba[pIdx + 3] = 0;
                    continue;
                }

                // Deterministic subtle grain & strata waves
                int hash = (x * 73856093 ^ y * 19349663) & 255;
                float grain = palette.HighContrastMode ? 0f : ((hash / 255f) - 0.5f) * 0.08f;

                Color c = mat switch
                {
                    TerrainMaterial.Topsoil => ComputeTopsoilColor(topsoil, terrain, x, y, w, grain, palette.HighContrastMode),
                    TerrainMaterial.Earth => ComputeEarthStrataColor(earthL, earthD, x, y, grain, palette.HighContrastMode),
                    TerrainMaterial.Bedrock => AdjustBrightness(bedrock, grain * 0.7f - ((y > h - 8) ? 0.06f : 0f)),
                    TerrainMaterial.Scorched => ComputeScorchedColor(scorched, hash, palette.HighContrastMode),
                    _ => earthL
                };

                rgba[pIdx] = (byte)Math.Clamp((int)(c.R * 255f), 0, 255);
                rgba[pIdx + 1] = (byte)Math.Clamp((int)(c.G * 255f), 0, 255);
                rgba[pIdx + 2] = (byte)Math.Clamp((int)(c.B * 255f), 0, 255);
                rgba[pIdx + 3] = 255;
            }
        }
    }

    private static Color ComputeTopsoilColor(Color baseCol, byte[] terrain, int x, int y, int w, float grain, bool hc)
    {
        if (hc) return baseCol;
        bool isSurfaceEdge = y > 0 && terrain[(y - 1) * w + x] == (byte)TerrainMaterial.Empty;
        float boost = isSurfaceEdge ? 0.14f : grain;
        return AdjustBrightness(baseCol, boost);
    }

    private static Color ComputeEarthStrataColor(Color light, Color dark, int x, int y, float grain, bool hc)
    {
        if (hc)
        {
            return (y / 22) % 2 == 0 ? light : dark;
        }
        float wave = MathF.Sin(x * 0.018f) * 6f + MathF.Cos(x * 0.047f) * 2.5f;
        float band = 0.5f + 0.5f * MathF.Sin((y + wave) * 0.19f);
        Color mixed = dark.Lerp(light, band);
        // Subtle depth darkening
        float depthShade = (y / 540f) * -0.16f;
        return AdjustBrightness(mixed, grain + depthShade);
    }

    private static Color ComputeScorchedColor(Color baseCol, int hash, bool hc)
    {
        if (hc) return baseCol;
        // Occasional warm ember fleck on freshly charred crater rims
        if (hash > 246) return new Color("#9A3412");
        if (hash > 236) return new Color("#451A03");
        return AdjustBrightness(baseCol, ((hash / 255f) - 0.5f) * 0.05f);
    }

    private static Color AdjustBrightness(Color c, float delta) => new(
        Math.Clamp(c.R + delta, 0f, 1f),
        Math.Clamp(c.G + delta, 0f, 1f),
        Math.Clamp(c.B + delta, 0f, 1f),
        1f);

    public ImageTexture GetOrCreateSkyTexture(BiomeDef biome, GamePalette palette)
    {
        string key = $"{biome.Id}:{palette.HighContrastMode}";
        if (_skyTexture != null && _lastSkyKey == key) return _skyTexture;

        const int sw = 4;
        const int sh = 180;
        byte[] data = new byte[sw * sh * 4];

        Color top = palette.HighContrastMode ? new Color("#000000") : new Color(biome.SkyTopHex);
        Color mid = palette.HighContrastMode ? new Color("#050505") : new Color(biome.SkyMidHex);
        Color bot = palette.HighContrastMode ? new Color("#111111") : new Color(biome.SkyBottomHex);

        for (int y = 0; y < sh; y++)
        {
            float t = y / (float)(sh - 1);
            Color row = t < 0.52f ? top.Lerp(mid, t / 0.52f) : mid.Lerp(bot, (t - 0.52f) / 0.48f);
            byte r = (byte)Math.Clamp((int)(row.R * 255f), 0, 255);
            byte g = (byte)Math.Clamp((int)(row.G * 255f), 0, 255);
            byte b = (byte)Math.Clamp((int)(row.B * 255f), 0, 255);
            for (int x = 0; x < sw; x++)
            {
                int i = (y * sw + x) * 4;
                data[i] = r;
                data[i + 1] = g;
                data[i + 2] = b;
                data[i + 3] = 255;
            }
        }

        var img = Image.CreateFromData(sw, sh, false, Image.Format.Rgba8, data);
        _skyTexture = ImageTexture.CreateFromImage(img);
        _lastSkyKey = key;
        return _skyTexture;
    }
}
