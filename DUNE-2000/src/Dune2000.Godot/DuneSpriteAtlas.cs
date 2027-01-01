using System;
using System.Collections.Generic;
using Dune2000.Simulation;
using Godot;

namespace Dune2000.GodotUi;

/// <summary>
/// Procedural 2.5D pixel-rasterized sprite and terrain atlas cached per
/// (EntityType, House, PaletteId) so all 16 buildings, 18 units, and Arrakis
/// terrain tiles render crisply with zero external assets and minimal draw calls
/// on gl_compatibility / Intel HD Graphics 4000.
/// </summary>
public sealed class DuneSpriteAtlas
{
    private readonly Dictionary<(BuildingType Type, HouseId House, string PaletteId), ImageTexture> _buildings = new();
    private readonly Dictionary<(UnitType Type, HouseId House, string PaletteId), ImageTexture> _unitIcons = new();
    private readonly Dictionary<(TerrainType Type, int Variant, int Mask, string PaletteId), ImageTexture> _tiles = new();
    private readonly Dictionary<(int Kind, string PaletteId), ImageTexture> _spiceOverlays = new();

    public ImageTexture GetTerrainTile(TerrainType terrain, int variant, int mask, GamePalette palette)
    {
        int clampedVar = terrain == TerrainType.Rock ? (variant & 1) : (variant & 3);
        int clampedMask = terrain == TerrainType.Rock ? (mask & 0xF) : 0;
        var key = (terrain, clampedVar, clampedMask, palette.Id);
        if (_tiles.TryGetValue(key, out var cached)) return cached;

        var tex = BuildTerrainTile(terrain, clampedVar, clampedMask, palette);
        _tiles[key] = tex;
        return tex;
    }

    public ImageTexture GetSpiceOverlay(bool rich, GamePalette palette)
    {
        int kind = rich ? 1 : 0;
        var key = (kind, palette.Id);
        if (_spiceOverlays.TryGetValue(key, out var cached)) return cached;

        var tex = BuildSpiceOverlay(rich, palette);
        _spiceOverlays[key] = tex;
        return tex;
    }

    public ImageTexture GetBuildingTexture(BuildingType type, HouseId house, GamePalette palette)
    {
        var key = (type, house, palette.Id);
        if (_buildings.TryGetValue(key, out var cached)) return cached;

        var tex = BuildBuildingTexture(type, house, palette);
        _buildings[key] = tex;
        return tex;
    }

    public ImageTexture GetUnitIcon(UnitType type, HouseId house, GamePalette palette)
    {
        var key = (type, house, palette.Id);
        if (_unitIcons.TryGetValue(key, out var cached)) return cached;

        var tex = BuildUnitIcon(type, house, palette);
        _unitIcons[key] = tex;
        return tex;
    }

    private static uint Hash2D(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    private static float Hash01(int x, int y, int seed) => (Hash2D(x, y, seed) & 0xFFFF) / 65535.0f;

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

        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    private static ImageTexture BuildTerrainTile(TerrainType terrain, int variant, int mask, GamePalette p)
    {
        const int sz = 64;
        var pc = new PixelCanvas(sz, sz);
        int seed = variant * 131 + (int)terrain * 977;

        switch (terrain)
        {
            case TerrainType.Sand:
            {
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float n1 = ValueNoise(x * 0.09f, y * 0.09f, seed);
                        float n2 = ValueNoise(x * 0.28f, y * 0.28f, seed + 17);
                        float grain = (Hash01(x, y, seed + 41) - 0.5f) * 0.09f;
                        float ripple = MathF.Sin((y * 0.22f) + (x * 0.06f) + (n1 * 2.4f) + variant) * 0.045f;
                        float mix = Math.Clamp(0.28f + (n1 * 0.42f) + (n2 * 0.16f) + grain + ripple, 0f, 1f);
                        var col = p.SandLight.Lerp(p.SandDark, mix);
                        if (Hash01(x, y, seed + 93) > 0.992f) col = col.Lightened(0.14f);
                        else if (Hash01(x, y, seed + 111) > 0.994f) col = col.Darkened(0.14f);
                        pc.SetPixel(x, y, col);
                    }
                }
                break;
            }
            case TerrainType.Dunes:
            {
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float n = ValueNoise(x * 0.07f, y * 0.07f, seed + 5);
                        float wave = MathF.Sin((y * 0.19f) + (x * 0.09f) + (n * 2.1f) + (variant * 1.1f));
                        float grain = (Hash01(x, y, seed + 29) - 0.5f) * 0.08f;
                        Color col;
                        if (wave > 0.05f)
                        {
                            // NW sunlit slope
                            float t = Math.Clamp((wave * 0.8f) + grain, 0f, 1f);
                            col = p.SandDark.Lerp(p.SandLight.Lightened(0.14f), t);
                        }
                        else
                        {
                            // SE shaded trough
                            float t = Math.Clamp((-wave * 0.88f) + grain, 0f, 1f);
                            col = p.SandDark.Lerp(p.DuneShade.Darkened(0.26f), t);
                        }
                        // Crisp ridge line right near crest
                        if (MathF.Abs(wave - 0.08f) < 0.12f)
                        {
                            col = col.Lightened(0.12f);
                        }
                        pc.SetPixel(x, y, col);
                    }
                }
                break;
            }
            case TerrainType.Rock:
            {
                // Exposed neighbor bits: N=1, E=2, S=4, W=8 (bit=1 means neighbor is sand/spice)
                bool expN = (mask & 1) != 0;
                bool expE = (mask & 2) != 0;
                bool expS = (mask & 4) != 0;
                bool expW = (mask & 8) != 0;

                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float n1 = ValueNoise(x * 0.12f, y * 0.12f, seed + 3);
                        float n2 = ValueNoise(x * 0.34f, y * 0.34f, seed + 71);
                        float grit = (Hash01(x, y, seed + 88) - 0.5f) * 0.11f;
                        float mix = Math.Clamp((n1 * 0.55f) + (n2 * 0.30f) + grit, 0f, 1f);
                        var col = p.RockBase.Lerp(p.RockEdge, mix * 0.72f);

                        // Subtle diagonal rock strata crack
                        float strata = MathF.Abs(MathF.Sin((x * 0.14f) + (y * 0.11f) + (n1 * 2.5f)));
                        if (strata < 0.06f && n2 > 0.45f) col = col.Darkened(0.22f);

                        // Beveled autotile edges
                        int edgeNoise = (int)((n1 - 0.5f) * 4f);
                        if (expN && y < 7 + edgeNoise)
                        {
                            col = y < 2 ? p.SandDark.Lerp(p.RockEdge, 0.4f) : col.Lightened(0.22f);
                        }
                        if (expW && x < 7 + edgeNoise)
                        {
                            col = x < 2 ? p.SandDark.Lerp(p.RockEdge, 0.4f) : col.Lightened(0.18f);
                        }
                        if (expS && y > sz - 9 + edgeNoise)
                        {
                            col = y > sz - 3 ? p.SandDark.Darkened(0.32f) : p.RockEdge.Darkened(0.34f);
                        }
                        if (expE && x > sz - 9 + edgeNoise)
                        {
                            col = x > sz - 3 ? p.SandDark.Darkened(0.28f) : p.RockEdge.Darkened(0.28f);
                        }

                        pc.SetPixel(x, y, col);
                    }
                }
                // Extra small rock pebbles / flat facets for surface interest
                for (int i = 0; i < 4; i++)
                {
                    int px = 10 + (int)(Hash01(i, variant, 501) * 44);
                    int py = 10 + (int)(Hash01(i, variant, 502) * 44);
                    int rw = 4 + (int)(Hash01(i, variant, 503) * 7);
                    int rh = 3 + (int)(Hash01(i, variant, 504) * 5);
                    pc.FillRect(px, py, rw, rh, p.RockBase.Lightened(0.11f), 0.45f);
                    pc.FillRect(px, py + rh - 1, rw, 1, p.RockEdge.Darkened(0.28f), 0.55f);
                }
                break;
            }
            case TerrainType.Concrete:
            {
                pc.FillRect(0, 0, sz, sz, p.ConcreteBase);
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float grit = (Hash01(x, y, 223) - 0.5f) * 0.08f;
                        var col = grit >= 0 ? p.ConcreteBase.Lightened(grit) : p.ConcreteBase.Darkened(-grit);
                        pc.SetPixel(x, y, col);
                    }
                }
                // Outer joint & beveled quadrants (4 slabs per tile look)
                pc.BevelRect(0, 0, sz, sz, p.ConcreteBase, 2, 0.2f);
                pc.FillRect(sz / 2 - 1, 2, 2, sz - 4, p.ConcreteBase.Darkened(0.35f));
                pc.FillRect(2, sz / 2 - 1, sz - 4, 2, p.ConcreteBase.Darkened(0.35f));
                pc.FillRect(sz / 2 + 1, 2, 1, sz - 4, p.ConcreteBase.Lightened(0.15f), 0.6f);
                pc.FillRect(2, sz / 2 + 1, sz - 4, 1, p.ConcreteBase.Lightened(0.15f), 0.6f);
                // Corner rivets
                int[] rv = { 5, sz / 2 - 5, sz / 2 + 5, sz - 6 };
                foreach (int rx in rv)
                    foreach (int ry in rv)
                        pc.FillCircle(rx, ry, 1.3f, p.ConcreteBase.Darkened(0.45f));
                break;
            }
            case TerrainType.Cliff:
            {
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float n1 = ValueNoise(x * 0.14f, y * 0.14f, seed + 13);
                        float grit = (Hash01(x, y, seed + 37) - 0.5f) * 0.09f;
                        float crestY = 22f + (ValueNoise(x * 0.11f, 1.2f, seed) * 8f);
                        Color col;
                        if (y < crestY - 2)
                        {
                            // Sunlit top mesa edge
                            col = p.CliffTop.Lerp(p.RockBase.Lightened(0.1f), Math.Clamp(n1 * 0.65f + grit, 0f, 1f));
                        }
                        else if (y < crestY + 3)
                        {
                            // Crisp rim bevel
                            col = p.CliffTop.Lightened(0.26f);
                        }
                        else
                        {
                            // Vertical dark striated cliff wall
                            float vStriation = MathF.Abs(MathF.Sin(x * 0.38f + n1 * 2.2f));
                            col = p.CliffBase.Darkened(0.25f + ((y - crestY) / sz) * 0.42f);
                            if (vStriation < 0.25f) col = col.Darkened(0.22f);
                            else if (vStriation > 0.85f) col = col.Lightened(0.12f);
                        }
                        pc.SetPixel(x, y, col);
                    }
                }
                break;
            }
            case TerrainType.SpiceLight:
            case TerrainType.SpiceRich:
            {
                // Underlying sand (crystals also drawn via overlay for dynamic SpiceAmount scaling)
                return BuildTerrainTile(TerrainType.Sand, variant, 0, p);
            }
        }

        return pc.ToTexture();
    }

    private static ImageTexture BuildSpiceOverlay(bool rich, GamePalette p)
    {
        const int sz = 64;
        var pc = new PixelCanvas(sz, sz);
        var core = rich ? p.SpiceRich : p.SpiceLight;
        var deep = core.Darkened(0.32f);
        var glint = new Color("#FDE047");

        int count = rich ? 18 : 9;
        for (int i = 0; i < count; i++)
        {
            float a = Hash01(i, rich ? 7 : 3, 901) * Mathf.Tau;
            float dist = Hash01(i, rich ? 8 : 4, 902) * (rich ? 21f : 17f);
            float cx = 32f + MathF.Cos(a) * dist;
            float cy = 32f + MathF.Sin(a) * dist;
            float r = (rich ? 6.5f : 5.2f) + Hash01(i, 1, 903) * (rich ? 5.5f : 3.5f);

            // Soft dusty spice bed
            pc.FillCircle(cx, cy, r * 1.15f, deep, rich ? 0.55f : 0.40f);
            // Faceted crystal shard
            pc.FillTriangle(
                cx - r * 0.55f, cy + r * 0.35f,
                cx + r * 0.08f, cy - r * 0.72f,
                cx + r * 0.65f, cy + r * 0.25f,
                core, rich ? 0.94f : 0.85f);
            // NW lit facet
            pc.FillTriangle(
                cx - r * 0.55f, cy + r * 0.35f,
                cx + r * 0.08f, cy - r * 0.72f,
                cx + r * 0.04f, cy + r * 0.28f,
                rich ? glint.Lerp(core, 0.45f) : core.Lightened(0.28f), rich ? 0.92f : 0.72f);
        }

        if (rich)
        {
            // Sparkling high-value melange glints
            for (int i = 0; i < 6; i++)
            {
                float gx = 16f + Hash01(i, 2, 991) * 32f;
                float gy = 16f + Hash01(i, 3, 992) * 32f;
                pc.FillCircle(gx, gy, 1.8f, glint, 0.92f);
            }
        }

        return pc.ToTexture();
    }

    private static ImageTexture BuildBuildingTexture(BuildingType type, HouseId house, GamePalette p)
    {
        var def = HouseCatalog.BuildingsByType[type];
        int w = def.Width * 64;
        int h = def.Height * 64;
        var pc = new PixelCanvas(w, h);

        var hc = GameTheme.GetHouseColor(house);
        var ha = GameTheme.GetHouseAccent(house);
        var steelDark = new Color("#2D3035");
        var steelMid = new Color("#4B5058");
        var steelLight = new Color("#7A808A");
        var concrete = p.ConcreteBase.Darkened(0.08f);
        var hazardYellow = new Color("#F59E0B");
        var hazardBlack = new Color("#1A1A1A");
        var shadow = new Color(0f, 0f, 0f, 0.42f);

        // Soft cast drop shadow (SE offset from NW sun)
        if (type != BuildingType.ConcreteSlab)
        {
            pc.FillRect(8, 10, w - 8, h - 10, shadow);
        }

        switch (type)
        {
            case BuildingType.ConcreteSlab:
            {
                pc.BevelRect(2, 2, w - 4, h - 4, p.ConcreteBase, 4, 0.22f);
                pc.FillRect(w / 2 - 2, 4, 4, h - 8, p.ConcreteBase.Darkened(0.35f));
                pc.FillRect(4, h / 2 - 2, w - 8, 4, p.ConcreteBase.Darkened(0.35f));
                pc.DrawRivets(6, 6, w - 12, h - 12, 4, 4, p.ConcreteBase.Darkened(0.45f));
                break;
            }
            case BuildingType.ConstructionYard:
            {
                // Armored base pad
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 5, 0.22f);
                pc.BevelRect(10, 10, w - 22, h - 22, concrete, 3, 0.14f);
                // Assembly bay pit (right-center)
                pc.FillRect(58, 22, 74, 72, new Color("#1B1D21"));
                pc.StrokeRect(58, 22, 74, 72, steelLight, 2);
                pc.DrawHazardStripes(58, 94, 74, 12, hazardYellow, hazardBlack, 10);
                pc.DrawHazardStripes(58, 10, 74, 12, hazardYellow, hazardBlack, 10);
                // Steel bay grid
                for (int gx = 72; gx < 126; gx += 18) pc.FillRect(gx, 24, 2, 68, steelMid);
                for (int gy = 36; gy < 92; gy += 18) pc.FillRect(60, gy, 70, 2, steelMid);
                // Left command house block
                pc.BevelRect(12, 16, 42, 88, steelMid, 4, 0.26f);
                pc.FillRect(16, 22, 34, 24, hc);
                pc.BevelRect(18, 54, 30, 38, steelDark, 2, 0.2f);
                // Window strip
                pc.FillRect(20, 28, 26, 6, ha);
                // Right crane pedestal & articulated yellow/orange crane arm
                pc.BevelRect(138, 18, 36, 84, steelMid, 3, 0.24f);
                pc.FillCircle(156, 38, 14, hc.Darkened(0.15f));
                pc.FillCircle(156, 38, 8, steelDark);
                // Crane boom reaching diagonally across assembly bay
                pc.DrawThickLine(156, 38, 88, 66, 9f, new Color(0, 0, 0, 0.35f)); // arm shadow
                pc.DrawThickLine(154, 34, 86, 60, 8f, hazardYellow);
                pc.DrawThickLine(154, 34, 86, 60, 3f, hazardBlack);
                pc.FillCircle(154, 34, 7, hazardYellow);
                pc.FillCircle(86, 60, 5.5f, new Color("#EA580C"));
                pc.DrawRivets(8, 8, w - 18, h - 18, 6, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
            case BuildingType.WindTrap:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 5, 0.24f);
                pc.BevelRect(10, 10, w - 22, h - 22, steelMid, 3, 0.18f);
                // House trim bands
                pc.FillRect(12, 12, w - 26, 10, hc);
                pc.FillRect(12, h - 26, w - 26, 10, hc);
                // Twin condensation ducts / turbine wells (animated blades overlaid in BattlefieldCanvas)
                for (int i = 0; i < 2; i++)
                {
                    float cx = i == 0 ? 38f : 86f;
                    float cy = 62f;
                    pc.FillCircle(cx, cy, 24f, steelLight.Darkened(0.15f));
                    pc.FillCircle(cx, cy, 20f, new Color("#0F172A"));
                    pc.StrokeCircle(cx, cy, 22f, new Color("#1D4ED8").Lerp(ha, 0.4f), 2.5f);
                }
                // Connecting coolant conduit
                pc.FillRect(56, 56, 14, 12, new Color("#1E40AF"));
                pc.FillRect(58, 58, 10, 4, ha);
                pc.DrawRivets(8, 8, w - 18, h - 18, 4, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 2);
                break;
            }
            case BuildingType.Refinery:
            {
                // Base slab
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 4, 0.22f);
                // Left processing hall with corrugated roof
                pc.BevelRect(10, 12, 92, 98, steelMid, 4, 0.26f);
                for (int ry = 18; ry < 104; ry += 8)
                {
                    pc.FillRect(14, ry, 84, 3, steelDark);
                    pc.FillRect(14, ry + 3, 84, 2, steelLight, 0.45f);
                }
                pc.FillRect(10, 12, 92, 12, hc);
                // Twin smokestacks on top-left (smoke animated in BattlefieldCanvas)
                pc.FillCircle(28, 34, 11, steelDark);
                pc.FillCircle(28, 34, 6.5f, new Color("#111111"));
                pc.FillCircle(28, 60, 11, steelDark);
                pc.FillCircle(28, 60, 6.5f, new Color("#111111"));
                // Spice conveyor chute
                pc.BevelRect(84, 46, 26, 28, steelDark, 2, 0.18f);
                pc.FillRect(88, 50, 18, 20, p.SpiceRich);
                // Right harvester unloading bay apron
                pc.BevelRect(108, 16, 70, 90, concrete, 3, 0.12f);
                pc.DrawHazardStripes(112, 18, 62, 10, hazardYellow, hazardBlack, 9);
                pc.DrawHazardStripes(112, 94, 62, 10, hazardYellow, hazardBlack, 9);
                // Recessed orange spice hopper basin
                pc.FillRect(118, 34, 50, 54, new Color("#3F1A04"));
                pc.FillRect(122, 38, 42, 46, p.SpiceRich);
                pc.FillTriangle(124, 80, 144, 44, 162, 80, new Color("#FDE047"), 0.48f);
                pc.StrokeRect(118, 34, 50, 54, hazardYellow, 2);
                pc.DrawRivets(8, 8, w - 18, h - 18, 6, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
            case BuildingType.SpiceSilo:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 4, 0.22f);
                pc.BevelRect(10, 10, w - 22, h - 22, concrete, 2, 0.14f);
                // Twin armored storage tanks (live fill gauges overlaid in BattlefieldCanvas)
                for (int i = 0; i < 2; i++)
                {
                    float cx = i == 0 ? 38f : 86f;
                    float cy = 62f;
                    pc.FillCircle(cx + 3, cy + 4, 24f, shadow);
                    pc.FillCircle(cx, cy, 24f, steelMid);
                    pc.StrokeCircle(cx, cy, 24f, hc, 2.5f);
                    pc.FillCircle(cx - 4, cy - 4, 18f, steelLight, 0.35f);
                    pc.FillCircle(cx, cy, 15f, new Color("#1F1209"));
                }
                // Central manifold pipe
                pc.FillRect(52, 54, 22, 16, steelLight);
                pc.FillRect(52, 58, 22, 8, p.SpiceRich.Darkened(0.2f));
                pc.DrawRivets(8, 8, w - 18, h - 18, 4, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 2);
                break;
            }
            case BuildingType.Barracks:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 4, 0.22f);
                // Vaulted/arched ribbed roof
                pc.BevelRect(10, 12, w - 22, h - 38, steelMid, 5, 0.25f);
                for (int rx = 18; rx < w - 18; rx += 12)
                {
                    pc.FillRect(rx, 14, 5, h - 42, steelLight.Darkened(0.08f));
                    pc.FillRect(rx + 5, 14, 3, h - 42, steelDark.Darkened(0.15f));
                }
                // Central sunlit crest stripe along vault
                pc.FillRect(12, 42, w - 26, 8, steelLight, 0.45f);
                // House banner emblem
                pc.FillRect(46, 18, 34, 26, hc);
                pc.FillTriangle(46, 44, 63, 54, 80, 44, hc);
                pc.FillCircle(63, 31, 7, ha);
                // Fortified blast door & sandbag apron
                pc.BevelRect(36, 86, 52, 26, new Color("#1E2024"), 2, 0.16f);
                pc.DrawHazardStripes(36, 106, 52, 6, hazardYellow, hazardBlack, 8);
                pc.FillCircle(32, 96, 4, ha);
                pc.FillCircle(92, 96, 4, ha);
                pc.DrawRivets(8, 8, w - 18, h - 18, 4, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 2);
                break;
            }
            case BuildingType.LightFactory:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 4, 0.22f);
                // Corrugated industrial roof
                pc.BevelRect(10, 10, w - 22, 68, steelMid, 4, 0.24f);
                for (int ry = 16; ry < 72; ry += 7)
                {
                    pc.FillRect(14, ry, w - 30, 3, steelDark);
                }
                // Skylight / ventilation strip
                pc.FillRect(20, 26, w - 42, 10, new Color("#0EA5E9").Lerp(hc, 0.45f));
                pc.FillRect(10, 10, w - 22, 10, hc);
                // Sliding vehicle bay gate + roll-out ramp
                pc.FillRect(22, 76, 80, 12, hazardBlack);
                pc.DrawHazardStripes(22, 76, 80, 8, hazardYellow, hazardBlack, 10);
                pc.BevelRect(24, 88, 76, 26, concrete, 2, 0.15f);
                pc.FillRect(48, 92, 6, 18, steelLight);
                pc.FillRect(70, 92, 6, 18, steelLight);
                pc.DrawRivets(8, 8, w - 18, h - 18, 4, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 2);
                break;
            }
            case BuildingType.HeavyFactory:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 5, 0.24f);
                // Massive armored hangar
                pc.BevelRect(10, 10, w - 22, 74, steelMid, 5, 0.26f);
                for (int ry = 18; ry < 76; ry += 9)
                {
                    pc.FillRect(16, ry, w - 34, 4, steelDark);
                    pc.FillRect(16, ry + 4, w - 34, 2, steelLight, 0.4f);
                }
                // Side house armor buttresses
                pc.BevelRect(10, 10, 22, 74, hc, 2, 0.22f);
                pc.BevelRect(w - 34, 10, 22, 74, hc, 2, 0.22f);
                // Overhead gantry bridge crane rail in safety yellow
                pc.FillRect(26, 40, w - 54, 12, hazardYellow);
                pc.FillRect(26, 44, w - 54, 4, hazardBlack);
                pc.BevelRect(w / 2 - 14, 34, 28, 24, steelDark, 2, 0.22f);
                // Wide sliding double blast gate & exit ramp
                pc.DrawHazardStripes(34, 82, w - 70, 10, hazardYellow, hazardBlack, 10);
                pc.BevelRect(34, 92, w - 70, 24, concrete, 2, 0.14f);
                pc.FillRect(w / 2 - 2, 92, 4, 24, steelDark);
                pc.DrawRivets(8, 8, w - 18, h - 18, 6, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
            case BuildingType.HighTechFactory:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 5, 0.24f);
                // Left sleek stepped alloy lab
                pc.BevelRect(10, 12, 66, h - 26, steelMid, 4, 0.28f);
                pc.FillRect(14, 16, 58, 14, hc);
                pc.FillRect(18, 42, 50, 24, new Color("#1E293B"));
                pc.FillRect(22, 46, 42, 6, ha);
                pc.FillRect(22, 56, 42, 6, ha.Darkened(0.25f));
                // Right wide VTOL landing pad
                pc.BevelRect(84, 14, 92, 94, new Color("#1F2937"), 3, 0.18f);
                float vcx = 130f, vcy = 61f;
                pc.StrokeCircle(vcx, vcy, 36f, hazardYellow, 3.5f);
                pc.StrokeCircle(vcx, vcy, 27f, steelLight, 1.8f);
                // Crisp 'H' VTOL marking
                pc.FillRect(117, 46, 6, 30, Colors.White, 0.9f);
                pc.FillRect(137, 46, 6, 30, Colors.White, 0.9f);
                pc.FillRect(117, 58, 26, 6, Colors.White, 0.9f);
                // Corner beacon lights
                pc.FillCircle(91, 21, 3.5f, ha);
                pc.FillCircle(169, 21, 3.5f, ha);
                pc.FillCircle(91, 101, 3.5f, ha);
                pc.FillCircle(169, 101, 3.5f, ha);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
            case BuildingType.Outpost:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 5, 0.22f);
                pc.BevelRect(12, 12, w - 26, h - 26, steelMid, 4, 0.24f);
                // Corner fortification bastions
                pc.BevelRect(10, 10, 22, 22, hc, 2, 0.2f);
                pc.BevelRect(w - 34, 10, 22, 22, hc, 2, 0.2f);
                pc.BevelRect(10, h - 34, 22, 22, hc, 2, 0.2f);
                pc.BevelRect(w - 34, h - 34, 22, 22, hc, 2, 0.2f);
                // Central radar pedestal (animated rotating dish in BattlefieldCanvas)
                pc.FillCircle(62, 62, 28f, new Color("#111827"));
                pc.StrokeCircle(62, 62, 28f, steelLight, 3f);
                pc.FillCircle(62, 62, 12f, steelMid);
                pc.DrawRivets(8, 8, w - 18, h - 18, 4, 4, steelLight);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 2);
                break;
            }
            case BuildingType.GunTurret:
            case BuildingType.RocketTurret:
            {
                // Heavy octagonal armored bunker base (rotating turret drawn dynamically in BattlefieldCanvas)
                pc.FillOctagon(32, 32, 24, steelMid);
                pc.StrokeOctagon(32, 32, 24, steelDark.Darkened(0.25f), 2.5f);
                pc.FillOctagon(32, 32, 18, steelDark);
                pc.FillCircle(32, 32, 14, type == BuildingType.RocketTurret ? hc.Darkened(0.18f) : concrete.Darkened(0.2f));
                // Bolts around octagon
                for (int i = 0; i < 8; i++)
                {
                    float a = i * (Mathf.Tau / 8f);
                    pc.FillCircle(32 + MathF.Cos(a) * 19.5f, 32 + MathF.Sin(a) * 19.5f, 2f, steelLight);
                }
                pc.StrokeCircle(32, 32, 15, hc, 2f);
                break;
            }
            case BuildingType.RepairPad:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 4, 0.2f);
                pc.BevelRect(12, 12, w - 26, h - 26, new Color("#334155"), 3, 0.16f);
                // Side ramps
                pc.DrawHazardStripes(12, 12, 18, h - 26, hazardYellow, hazardBlack, 10);
                pc.DrawHazardStripes(w - 32, 12, 18, h - 26, hazardYellow, hazardBlack, 10);
                // Service bay circle + unmistakable green repair cross
                pc.FillCircle(w * 0.5f, h * 0.5f, 40f, new Color("#1E293B"));
                pc.StrokeCircle(w * 0.5f, h * 0.5f, 40f, p.Success, 3.5f);
                pc.FillRect(w / 2 - 10, h / 2 - 28, 20, 56, p.Success);
                pc.FillRect(w / 2 - 28, h / 2 - 10, 56, 20, p.Success);
                pc.StrokeRect(w / 2 - 28, h / 2 - 10, 56, 20, Colors.White, 2);
                pc.StrokeRect(w / 2 - 10, h / 2 - 28, 20, 56, Colors.White, 2);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
            case BuildingType.Starport:
            {
                // Massive 3×3 CHOAM landing platform
                pc.BevelRect(4, 4, w - 10, h - 10, steelDark, 6, 0.22f);
                pc.BevelRect(14, 14, w - 30, h - 30, new Color("#1E242B"), 4, 0.16f);
                float cx = w * 0.5f, cy = h * 0.5f;
                // Concentric CHOAM freighter landing rings
                pc.StrokeCircle(cx, cy, 68f, hazardYellow, 5f);
                pc.StrokeCircle(cx, cy, 52f, steelLight, 2.5f);
                pc.StrokeCircle(cx, cy, 34f, hc, 3.5f);
                // Cross alignment arrows
                pc.FillRect(cx - 5, 22, 10, 26, hazardYellow);
                pc.FillRect(cx - 5, h - 48, 10, 26, hazardYellow);
                pc.FillRect(22, cy - 5, 26, 10, hazardYellow);
                pc.FillRect(w - 48, cy - 5, 26, 10, hazardYellow);
                // Central docking pad hub
                pc.FillCircle(cx, cy, 18f, steelMid);
                pc.FillCircle(cx, cy, 9f, ha);
                // Top-left control tower
                pc.BevelRect(18, 18, 34, 34, steelMid, 3, 0.25f);
                pc.FillRect(24, 24, 22, 12, ha);
                // Corner beacon mounts (blinking glow animated in BattlefieldCanvas)
                pc.FillCircle(24, h - 24, 7, steelDark);
                pc.FillCircle(w - 24, 24, 7, steelDark);
                pc.FillCircle(w - 24, h - 24, 7, steelDark);
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
            case BuildingType.IxResearchCenter:
            {
                pc.BevelRect(4, 4, w - 10, h - 10, new Color("#0F172A"), 5, 0.24f);
                pc.FillOctagon(62, 62, 48, new Color("#1E1B4B"));
                pc.StrokeOctagon(62, 62, 48, hc, 3f);
                // Futuristic energy conduit lines
                pc.DrawThickLine(16, 62, 108, 62, 5f, new Color("#38BDF8"), 0.55f);
                pc.DrawThickLine(62, 16, 62, 108, 5f, new Color("#A855F7"), 0.55f);
                pc.DrawThickLine(28, 28, 96, 96, 3.5f, new Color("#38BDF8"), 0.45f);
                pc.DrawThickLine(96, 28, 28, 96, 3.5f, new Color("#A855F7"), 0.45f);
                // Central chamber socket (pulsing dome overlaid in BattlefieldCanvas)
                pc.FillCircle(62, 62, 26f, new Color("#09090B"));
                pc.StrokeCircle(62, 62, 26f, new Color("#C084FC"), 3f);
                pc.StrokeRect(4, 4, w - 10, h - 10, new Color("#A855F7"), 2);
                break;
            }
            case BuildingType.Palace:
            {
                float cx = w * 0.5f, cy = h * 0.5f;
                if (house == HouseId.Atreides)
                {
                    // Noble Atreides domed sandstone & sapphire citadel
                    pc.BevelRect(6, 6, w - 14, h - 14, new Color("#8B7355"), 5, 0.22f);
                    pc.BevelRect(18, 18, w - 38, h - 38, concrete.Lightened(0.08f), 4, 0.18f);
                    // Four noble corner towers
                    int[] pos = { 16, w - 48 };
                    foreach (int tx in pos)
                        foreach (int ty in pos)
                        {
                            pc.FillCircle(tx + 14, ty + 14, 15, hc.Darkened(0.18f));
                            pc.FillCircle(tx + 12, ty + 12, 9, ha);
                        }
                    // Grand central dome
                    pc.FillCircle(cx + 5, cy + 6, 52, shadow);
                    pc.FillCircle(cx, cy, 50, hc);
                    pc.FillCircle(cx - 10, cy - 10, 34, ha.Lerp(Colors.White, 0.25f), 0.55f);
                    pc.StrokeCircle(cx, cy, 50, new Color("#FDE68A"), 4f);
                    pc.FillCircle(cx, cy, 18, new Color("#FDE047"));
                }
                else if (house == HouseId.Harkonnen)
                {
                    // Brutalist Harkonnen iron & crimson fortress
                    pc.BevelRect(4, 4, w - 10, h - 10, new Color("#1F1B1B"), 6, 0.28f);
                    pc.FillOctagon(cx, cy, 74, new Color("#3B1414"));
                    pc.StrokeOctagon(cx, cy, 74, hc, 4f);
                    // Heavy sloped jagged bastions
                    pc.BevelRect(10, 10, 42, 42, new Color("#2B2626"), 4, 0.3f);
                    pc.BevelRect(w - 54, 10, 42, 42, new Color("#2B2626"), 4, 0.3f);
                    pc.BevelRect(10, h - 54, 42, 42, new Color("#2B2626"), 4, 0.3f);
                    pc.BevelRect(w - 54, h - 54, 42, 42, new Color("#2B2626"), 4, 0.3f);
                    // Missile silo core
                    pc.FillCircle(cx, cy, 40, new Color("#0D0909"));
                    pc.StrokeCircle(cx, cy, 40, hazardYellow, 4f);
                    pc.FillCircle(cx, cy, 22, hc);
                    pc.FillCircle(cx, cy, 10, new Color("#FEF08A"));
                    pc.DrawHazardStripes(64, h - 22, w - 128, 12, hazardYellow, hazardBlack, 10);
                }
                else
                {
                    // Ordos geometric emerald & gunmetal tower prism
                    pc.BevelRect(8, 8, w - 18, h - 18, new Color("#111C16"), 4, 0.22f);
                    pc.FillOctagon(cx, cy, 72, new Color("#1E2E26"));
                    // Geometric triangular stepped spires
                    pc.FillTriangle(cx, 16, w - 20, h - 24, 20, h - 24, hc.Darkened(0.22f));
                    pc.FillTriangle(cx, 28, w - 38, h - 38, 38, h - 38, new Color("#0F1F17"));
                    pc.FillTriangle(cx, h - 20, 24, 34, w - 24, 34, hc, 0.55f);
                    pc.FillCircle(cx, cy, 26, ha);
                    pc.FillCircle(cx, cy, 14, new Color("#DCFCE7"));
                    pc.StrokeOctagon(cx, cy, 72, ha, 3f);
                }
                pc.StrokeRect(4, 4, w - 10, h - 10, hc, 3);
                break;
            }
        }

        return pc.ToTexture();
    }

    private static ImageTexture BuildUnitIcon(UnitType type, HouseId house, GamePalette p)
    {
        const int sz = 48;
        var pc = new PixelCanvas(sz, sz);
        var hc = GameTheme.GetHouseColor(house);
        var ha = GameTheme.GetHouseAccent(house);
        var dark = new Color("#111317");
        var metal = new Color("#64748B");
        var light = new Color("#E2E8F0");

        // Subtle high-contrast circular/rounded backdrop badge
        pc.FillCircle(24, 24, 22, new Color(p.BgWindow.R, p.BgWindow.G, p.BgWindow.B, 0.85f));
        pc.StrokeCircle(24, 24, 21.5f, hc, 2f);

        switch (type)
        {
            case UnitType.LightInfantry:
                DrawMiniSoldier(pc, 15, 29, hc, new Color("#FDE68A"), false);
                DrawMiniSoldier(pc, 33, 29, hc, new Color("#FDE68A"), false);
                DrawMiniSoldier(pc, 24, 17, hc, new Color("#FDE68A"), false);
                break;
            case UnitType.Trooper:
                DrawMiniSoldier(pc, 17, 25, hc, new Color("#FB923C"), true);
                DrawMiniSoldier(pc, 31, 25, hc, new Color("#FB923C"), true);
                break;
            case UnitType.Engineer:
                // White/yellow safety helmet + wrench badge
                pc.FillRect(18, 22, 12, 14, dark);
                pc.DrawThickLine(18, 22, 30, 34, 3f, hc);
                pc.FillCircle(24, 16, 6.5f, new Color("#FACC15"));
                pc.StrokeCircle(24, 16, 6.5f, Colors.White, 1.5f);
                pc.DrawThickLine(28, 32, 37, 22, 3.5f, light);
                pc.FillCircle(37, 22, 4, light);
                pc.FillCircle(37, 22, 1.8f, dark);
                break;
            case UnitType.Fremen:
                DrawMiniSoldier(pc, 15, 29, new Color("#9CA3AF"), new Color("#38BDF8"), false);
                DrawMiniSoldier(pc, 33, 29, new Color("#9CA3AF"), new Color("#38BDF8"), false);
                DrawMiniSoldier(pc, 24, 17, new Color("#B0A08A"), new Color("#38BDF8"), false);
                break;
            case UnitType.Saboteur:
                pc.FillCircle(24, 24, 10, new Color("#064E3B"), 0.85f);
                pc.FillTriangle(24, 10, 14, 32, 34, 32, new Color("#047857"));
                pc.FillCircle(24, 19, 4.5f, dark);
                pc.FillCircle(32, 29, 3.5f, new Color("#EF4444"));
                break;
            case UnitType.Harvester:
                pc.FillRect(9, 13, 30, 6, dark);
                pc.FillRect(9, 29, 30, 6, dark);
                pc.BevelRect(11, 16, 26, 16, new Color("#B45309"), 2, 0.25f);
                pc.FillRect(13, 19, 15, 10, p.SpiceRich);
                pc.FillRect(30, 19, 7, 10, new Color("#38BDF8"));
                break;
            case UnitType.Mcv:
                pc.FillRect(8, 12, 32, 7, dark);
                pc.FillRect(8, 29, 32, 7, dark);
                pc.BevelRect(9, 15, 30, 18, hc, 2, 0.22f);
                pc.BevelRect(12, 18, 17, 12, new Color("#F59E0B"), 2, 0.2f);
                pc.FillRect(32, 18, 5, 12, new Color("#38BDF8"));
                break;
            case UnitType.Trike:
            case UnitType.StealthRaider:
                var tc = type == UnitType.StealthRaider ? new Color("#059669") : hc;
                pc.FillCircle(14, 17, 4, dark);
                pc.FillCircle(14, 31, 4, dark);
                pc.FillCircle(34, 24, 4, dark);
                pc.FillTriangle(37, 24, 12, 15, 12, 33, tc);
                pc.DrawThickLine(22, 24, 36, 24, 2.5f, light);
                break;
            case UnitType.Quad:
                pc.FillRect(11, 12, 8, 5, dark);
                pc.FillRect(27, 12, 8, 5, dark);
                pc.FillRect(11, 31, 8, 5, dark);
                pc.FillRect(27, 31, 8, 5, dark);
                pc.BevelRect(12, 16, 24, 16, hc, 2, 0.24f);
                pc.DrawThickLine(22, 20, 36, 20, 2.5f, new Color("#FB923C"));
                pc.DrawThickLine(22, 28, 36, 28, 2.5f, new Color("#FB923C"));
                break;
            case UnitType.CombatTank:
            case UnitType.SiegeTank:
            case UnitType.MissileTank:
                pc.FillRect(9, 11, 30, 7, dark);
                pc.FillRect(9, 30, 30, 7, dark);
                pc.BevelRect(11, 16, 26, 16, hc, 2, 0.22f);
                pc.FillCircle(23, 24, 7.5f, ha.Darkened(0.2f));
                if (type == UnitType.MissileTank)
                {
                    pc.FillRect(17, 17, 12, 14, metal);
                    pc.FillCircle(30, 20, 2.5f, new Color("#EF4444"));
                    pc.FillCircle(30, 28, 2.5f, new Color("#EF4444"));
                }
                else
                {
                    float len = type == UnitType.SiegeTank ? 42 : 38;
                    pc.DrawThickLine(23, 24, len, 24, type == UnitType.SiegeTank ? 4.2f : 3.2f, light);
                }
                break;
            case UnitType.SonicTank:
                pc.FillRect(9, 11, 30, 7, dark);
                pc.FillRect(9, 30, 30, 7, dark);
                pc.BevelRect(11, 16, 26, 16, hc, 2, 0.22f);
                pc.FillCircle(22, 24, 8, new Color("#0EA5E9"));
                pc.StrokeArc(26, 24, 9, -1.0f, 1.0f, new Color("#E0F2FE"), 3f);
                break;
            case UnitType.Devastator:
                pc.FillRect(8, 9, 32, 8, dark);
                pc.FillRect(8, 31, 32, 8, dark);
                pc.BevelRect(10, 14, 28, 20, hc.Darkened(0.12f), 2, 0.24f);
                pc.FillCircle(22, 24, 8, new Color("#7F1D1D"));
                pc.DrawThickLine(22, 19, 41, 19, 3.2f, new Color("#F59E0B"));
                pc.DrawThickLine(22, 29, 41, 29, 3.2f, new Color("#F59E0B"));
                break;
            case UnitType.Deviator:
                pc.FillRect(9, 11, 30, 7, dark);
                pc.FillRect(9, 30, 30, 7, dark);
                pc.BevelRect(11, 16, 26, 16, hc, 2, 0.22f);
                pc.FillCircle(22, 24, 7.5f, new Color("#22C55E"));
                pc.DrawThickLine(22, 24, 38, 24, 4f, new Color("#86EFAC"));
                break;
            case UnitType.Carryall:
                pc.FillRect(14, 17, 20, 14, hc);
                pc.FillRect(9, 21, 30, 6, light);
                pc.StrokeCircle(14, 24, 7, light, 1.6f);
                pc.StrokeCircle(34, 24, 7, light, 1.6f);
                break;
            case UnitType.Ornithopter:
                pc.DrawThickLine(10, 24, 38, 24, 4f, hc);
                pc.FillTriangle(24, 24, 14, 9, 28, 13, light, 0.85f);
                pc.FillTriangle(24, 24, 14, 39, 28, 35, light, 0.85f);
                break;
        }

        return pc.ToTexture();
    }

    private static void DrawMiniSoldier(PixelCanvas pc, float x, float y, Color armor, Color headAccent, bool heavy)
    {
        float r = heavy ? 5.2f : 4.2f;
        pc.FillCircle(x, y + 1, r + 1f, new Color(0, 0, 0, 0.45f));
        pc.FillCircle(x, y, r, armor);
        pc.FillCircle(x, y - 3.2f, heavy ? 3.5f : 3f, headAccent);
        pc.DrawThickLine(x + 1, y - 1, x + (heavy ? 8.5f : 7f), y - 2, heavy ? 2.8f : 1.8f, heavy ? new Color("#EF4444") : new Color("#E2E8F0"));
    }

    /// <summary>Fast RGBA byte-buffer rasterizer for crisp procedural sprites.</summary>
    private sealed class PixelCanvas
    {
        public readonly int Width;
        public readonly int Height;
        private readonly byte[] _data;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _data = new byte[width * height * 4];
        }

        public void SetPixel(int x, int y, Color col)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
            int idx = (y * Width + x) * 4;
            _data[idx] = (byte)Math.Clamp((int)(col.R * 255f), 0, 255);
            _data[idx + 1] = (byte)Math.Clamp((int)(col.G * 255f), 0, 255);
            _data[idx + 2] = (byte)Math.Clamp((int)(col.B * 255f), 0, 255);
            _data[idx + 3] = (byte)Math.Clamp((int)(col.A * 255f), 0, 255);
        }

        public void BlendPixel(int x, int y, Color col, float alphaScale = 1f)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
            float sa = Math.Clamp(col.A * alphaScale, 0f, 1f);
            if (sa <= 0.001f) return;
            int idx = (y * Width + x) * 4;
            if (sa >= 0.999f)
            {
                _data[idx] = (byte)Math.Clamp((int)(col.R * 255f), 0, 255);
                _data[idx + 1] = (byte)Math.Clamp((int)(col.G * 255f), 0, 255);
                _data[idx + 2] = (byte)Math.Clamp((int)(col.B * 255f), 0, 255);
                _data[idx + 3] = 255;
                return;
            }
            float da = _data[idx + 3] / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.0001f) return;
            float dr = _data[idx] / 255f;
            float dg = _data[idx + 1] / 255f;
            float db = _data[idx + 2] / 255f;
            _data[idx] = (byte)Math.Clamp((int)(((col.R * sa + dr * da * (1f - sa)) / outA) * 255f), 0, 255);
            _data[idx + 1] = (byte)Math.Clamp((int)(((col.G * sa + dg * da * (1f - sa)) / outA) * 255f), 0, 255);
            _data[idx + 2] = (byte)Math.Clamp((int)(((col.B * sa + db * da * (1f - sa)) / outA) * 255f), 0, 255);
            _data[idx + 3] = (byte)Math.Clamp((int)(outA * 255f), 0, 255);
        }

        public void FillRect(float x, float y, float w, float h, Color col, float alpha = 1f)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(x));
            int y0 = Math.Max(0, (int)MathF.Floor(y));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(x + w) - 1);
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(y + h) - 1);
            for (int py = y0; py <= y1; py++)
                for (int px = x0; px <= x1; px++)
                    BlendPixel(px, py, col, alpha);
        }

        public void StrokeRect(int x, int y, int w, int h, Color col, int thickness = 1)
        {
            FillRect(x, y, w, thickness, col);
            FillRect(x, y + h - thickness, w, thickness, col);
            FillRect(x, y, thickness, h, col);
            FillRect(x + w - thickness, y, thickness, h, col);
        }

        public void BevelRect(int x, int y, int w, int h, Color baseCol, int bevel = 3, float strength = 0.22f)
        {
            FillRect(x, y, w, h, baseCol);
            // NW lit bevel
            FillRect(x, y, w, bevel, baseCol.Lightened(strength));
            FillRect(x, y, bevel, h, baseCol.Lightened(strength * 0.85f));
            // SE dark bevel
            FillRect(x, y + h - bevel, w, bevel, baseCol.Darkened(strength * 1.15f));
            FillRect(x + w - bevel, y, bevel, h, baseCol.Darkened(strength));
        }

        public void DrawHazardStripes(int x, int y, int w, int h, Color c1, Color c2, int period = 10)
        {
            for (int py = y; py < y + h; py++)
                for (int px = x; px < x + w; px++)
                    BlendPixel(px, py, ((px + py) / period) % 2 == 0 ? c1 : c2);
        }

        public void DrawRivets(int x, int y, int w, int h, int cols, int rows, Color col)
        {
            for (int r = 0; r < rows; r++)
            {
                float ry = rows == 1 ? y + h * 0.5f : y + (h * r / (float)(rows - 1));
                for (int c = 0; c < cols; c++)
                {
                    if (r > 0 && r < rows - 1 && c > 0 && c < cols - 1) continue;
                    float rx = cols == 1 ? x + w * 0.5f : x + (w * c / (float)(cols - 1));
                    FillCircle(rx, ry, 1.4f, col);
                }
            }
        }

        public void FillCircle(float cx, float cy, float r, Color col, float alpha = 1f)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - r - 1));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - r - 1));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + r + 1));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + r + 1));
            for (int py = y0; py <= y1; py++)
            {
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px + 0.5f - cx;
                    float dy = py + 0.5f - cy;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    float cov = Math.Clamp(r - dist + 0.5f, 0f, 1f);
                    if (cov > 0f) BlendPixel(px, py, col, alpha * cov);
                }
            }
        }

        public void StrokeCircle(float cx, float cy, float r, Color col, float thickness = 2f, float alpha = 1f)
        {
            float inner = Math.Max(0f, r - thickness * 0.5f);
            float outer = r + thickness * 0.5f;
            int x0 = Math.Max(0, (int)MathF.Floor(cx - outer - 1));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - outer - 1));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + outer + 1));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + outer + 1));
            for (int py = y0; py <= y1; py++)
            {
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px + 0.5f - cx;
                    float dy = py + 0.5f - cy;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    float cov = Math.Min(Math.Clamp(dist - inner + 0.5f, 0f, 1f),
                                         Math.Clamp(outer - dist + 0.5f, 0f, 1f));
                    if (cov > 0f) BlendPixel(px, py, col, alpha * cov);
                }
            }
        }

        public void StrokeArc(float cx, float cy, float r, float startAngle, float endAngle, Color col, float thickness = 2f)
        {
            float inner = Math.Max(0f, r - thickness * 0.5f);
            float outer = r + thickness * 0.5f;
            int x0 = Math.Max(0, (int)MathF.Floor(cx - outer - 1));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - outer - 1));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + outer + 1));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + outer + 1));
            for (int py = y0; py <= y1; py++)
            {
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px + 0.5f - cx;
                    float dy = py + 0.5f - cy;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    if (dist < inner - 1f || dist > outer + 1f) continue;
                    float ang = MathF.Atan2(dy, dx);
                    if (ang < startAngle || ang > endAngle) continue;
                    float cov = Math.Min(Math.Clamp(dist - inner + 0.5f, 0f, 1f),
                                         Math.Clamp(outer - dist + 0.5f, 0f, 1f));
                    if (cov > 0f) BlendPixel(px, py, col, cov);
                }
            }
        }

        public void FillOctagon(float cx, float cy, float r, Color col)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - r));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - r));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + r));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + r));
            float diag = r * 1.38f;
            for (int py = y0; py <= y1; py++)
            {
                for (int px = x0; px <= x1; px++)
                {
                    float ax = MathF.Abs(px + 0.5f - cx);
                    float ay = MathF.Abs(py + 0.5f - cy);
                    if (ax <= r && ay <= r && ax + ay <= diag)
                    {
                        BlendPixel(px, py, col);
                    }
                }
            }
        }

        public void StrokeOctagon(float cx, float cy, float r, Color col, float thickness)
        {
            int x0 = Math.Max(0, (int)MathF.Floor(cx - r - 2));
            int y0 = Math.Max(0, (int)MathF.Floor(cy - r - 2));
            int x1 = Math.Min(Width - 1, (int)MathF.Ceiling(cx + r + 2));
            int y1 = Math.Min(Height - 1, (int)MathF.Ceiling(cy + r + 2));
            float outerDiag = r * 1.38f;
            float ri = r - thickness;
            float innerDiag = ri * 1.38f;
            for (int py = y0; py <= y1; py++)
            {
                for (int px = x0; px <= x1; px++)
                {
                    float ax = MathF.Abs(px + 0.5f - cx);
                    float ay = MathF.Abs(py + 0.5f - cy);
                    bool inOuter = ax <= r && ay <= r && ax + ay <= outerDiag;
                    bool inInner = ax <= ri && ay <= ri && ax + ay <= innerDiag;
                    if (inOuter && !inInner)
                    {
                        BlendPixel(px, py, col);
                    }
                }
            }
        }

        public void FillTriangle(float x1, float y1, float x2, float y2, float x3, float y3, Color col, float alpha = 1f)
        {
            int minX = Math.Max(0, (int)MathF.Floor(Math.Min(x1, Math.Min(x2, x3))));
            int maxX = Math.Min(Width - 1, (int)MathF.Ceiling(Math.Max(x1, Math.Max(x2, x3))));
            int minY = Math.Max(0, (int)MathF.Floor(Math.Min(y1, Math.Min(y2, y3))));
            int maxY = Math.Min(Height - 1, (int)MathF.Ceiling(Math.Max(y1, Math.Max(y2, y3))));
            float denom = (y2 - y3) * (x1 - x3) + (x3 - x2) * (y1 - y3);
            if (MathF.Abs(denom) < 1e-4f) return;

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float pxf = px + 0.5f;
                    float pyf = py + 0.5f;
                    float a = ((y2 - y3) * (pxf - x3) + (x3 - x2) * (pyf - y3)) / denom;
                    float b = ((y3 - y1) * (pxf - x3) + (x1 - x3) * (pyf - y3)) / denom;
                    float c = 1f - a - b;
                    if (a >= 0f && b >= 0f && c >= 0f)
                    {
                        BlendPixel(px, py, col, alpha);
                    }
                }
            }
        }

        public void DrawThickLine(float x0, float y0, float x1, float y1, float thickness, Color col, float alpha = 1f)
        {
            float r = thickness * 0.5f;
            int minX = Math.Max(0, (int)MathF.Floor(Math.Min(x0, x1) - r - 1));
            int maxX = Math.Min(Width - 1, (int)MathF.Ceiling(Math.Max(x0, x1) + r + 1));
            int minY = Math.Max(0, (int)MathF.Floor(Math.Min(y0, y1) - r - 1));
            int maxY = Math.Min(Height - 1, (int)MathF.Ceiling(Math.Max(y0, y1) + r + 1));
            float dx = x1 - x0;
            float dy = y1 - y0;
            float lenSq = dx * dx + dy * dy;

            for (int py = minY; py <= maxY; py++)
            {
                for (int px = minX; px <= maxX; px++)
                {
                    float pxf = px + 0.5f;
                    float pyf = py + 0.5f;
                    float t = lenSq < 1e-4f ? 0f : Math.Clamp(((pxf - x0) * dx + (pyf - y0) * dy) / lenSq, 0f, 1f);
                    float cx = x0 + t * dx;
                    float cy = y0 + t * dy;
                    float dist = MathF.Sqrt((pxf - cx) * (pxf - cx) + (pyf - cy) * (pyf - cy));
                    float cov = Math.Clamp(r - dist + 0.5f, 0f, 1f);
                    if (cov > 0f) BlendPixel(px, py, col, alpha * cov);
                }
            }
        }

        public ImageTexture ToTexture()
        {
            var img = Image.CreateFromData(Width, Height, false, Image.Format.Rgba8, _data);
            return ImageTexture.CreateFromImage(img);
        }
    }
}
