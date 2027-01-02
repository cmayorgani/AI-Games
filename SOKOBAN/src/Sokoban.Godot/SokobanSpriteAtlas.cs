using System;
using System.Collections.Generic;
using Godot;

namespace Sokoban.GodotUi;

/// <summary>
/// Caché de sprites procedurales (ImageTexture) por paleta para el almacén 2.5D.
/// 100% procedural, sin recursos externos, con liberación limpia en Dispose().
/// </summary>
public sealed class SokobanSpriteAtlas : IDisposable
{
    public const int TilePx = 96;

    public sealed class AtlasSet : IDisposable
    {
        public required ImageTexture FloorA { get; init; }
        public required ImageTexture FloorB { get; init; }
        public required ImageTexture Wall { get; init; }
        public required ImageTexture CrateNormal { get; init; }
        public required ImageTexture CrateOnGoal { get; init; }
        public required ImageTexture CrateDeadlocked { get; init; }

        public void Dispose()
        {
            FloorA.Dispose();
            FloorB.Dispose();
            Wall.Dispose();
            CrateNormal.Dispose();
            CrateOnGoal.Dispose();
            CrateDeadlocked.Dispose();
        }
    }

    private readonly Dictionary<SokobanPaletteId, AtlasSet> _cache = new();
    private bool _disposed;

    public AtlasSet Get(SokobanPalette palette)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_cache.TryGetValue(palette.Id, out var existing))
        {
            return existing;
        }

        var set = new AtlasSet
        {
            FloorA = BuildFloorTexture(palette, variant: 0),
            FloorB = BuildFloorTexture(palette, variant: 1),
            Wall = BuildWallTexture(palette),
            CrateNormal = BuildCrateNormalTexture(palette),
            CrateOnGoal = BuildCrateOnGoalTexture(palette),
            CrateDeadlocked = BuildCrateDeadlockedTexture(palette)
        };
        _cache[palette.Id] = set;
        return set;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        foreach (var set in _cache.Values)
        {
            set.Dispose();
        }
        _cache.Clear();
    }

    private static ImageTexture BuildFloorTexture(SokobanPalette palette, int variant)
    {
        bool hc = palette.Id == SokobanPaletteId.HighContrast;
        var img = Image.CreateEmpty(TilePx, TilePx, false, Image.Format.Rgba8);
        var baseCol = variant == 0 ? palette.FloorA : palette.FloorB;
        int seed = variant == 0 ? 131 : 739;

        for (int y = 0; y < TilePx; y++)
        {
            for (int x = 0; x < TilePx; x++)
            {
                float n1 = Hash01(x, y, seed) - 0.5f;
                float n2 = ValueNoise(x * 0.14f, y * 0.14f, seed + 17) - 0.5f;
                float grain = hc ? (n1 * 0.015f) : (n1 * 0.038f + n2 * 0.048f);

                // Subtle concrete aggregate / speckling
                if (!hc)
                {
                    float speck = Hash01(x, y, seed + 97);
                    if (speck > 0.990f) grain += 0.06f;
                    else if (speck < 0.008f) grain -= 0.055f;
                }

                // Subtle worn radial patina toward tile center
                float dx = (x - TilePx * 0.5f) / (TilePx * 0.5f);
                float dy = (y - TilePx * 0.5f) / (TilePx * 0.5f);
                float dist2 = dx * dx + dy * dy;
                float wear = hc ? 0f : (1f - Math.Clamp(dist2, 0f, 1.2f)) * 0.025f;

                // Subtle diagonal micro-scuff on variant 1 (non-HC)
                if (!hc && variant == 1)
                {
                    float dScuff = MathF.Abs((x - 18) * 0.6f + (y - 54));
                    if (x > 20 && x < 72 && dScuff < 1.2f && Hash01(x, y, seed + 221) > 0.35f)
                    {
                        grain -= 0.04f;
                    }
                }

                float adj = grain + wear;
                // Worn joint bevel along outer edges
                int edgeDist = Math.Min(Math.Min(x, TilePx - 1 - x), Math.Min(y, TilePx - 1 - y));
                if (edgeDist <= 1)
                {
                    adj += hc ? 0.04f : -0.09f;
                }
                else if (edgeDist == 2)
                {
                    adj += (x < 4 || y < 4) ? (hc ? 0.02f : 0.045f) : (hc ? 0f : -0.035f);
                }
                else if (!hc && edgeDist <= 5 && (x < 6 || y < 6))
                {
                    adj += 0.015f;
                }

                // Subtle industrial floor bolt/corner dimples on non-HC
                if (!hc && variant == 0)
                {
                    bool corner = (x is 7 or TilePx - 8) && (y is 7 or TilePx - 8);
                    if (corner) adj -= 0.07f;
                }

                var c = ShiftLuminance(baseCol, adj);
                img.SetPixel(x, y, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildWallTexture(SokobanPalette palette)
    {
        bool hc = palette.Id == SokobanPaletteId.HighContrast;
        var img = Image.CreateEmpty(TilePx, TilePx, false, Image.Format.Rgba8);

        int capHeight = (int)(TilePx * 0.64f); // 2.5D top slab occupies upper 64%
        var topBase = palette.WallTop;
        var faceBase = palette.WallFill.Darkened(hc ? 0.12f : 0.22f);
        var mortarCol = palette.Background.Lerp(palette.WallFill, hc ? 0.28f : 0.32f);
        var metalTrim = palette.WallBorder.Lightened(hc ? 0.1f : 0.12f);

        for (int y = 0; y < TilePx; y++)
        {
            for (int x = 0; x < TilePx; x++)
            {
                Color c;
                if (y < capHeight)
                {
                    // Raised stone/brick top bevel
                    float n = ValueNoise(x * 0.16f, y * 0.16f, 307) - 0.5f;
                    float fine = Hash01(x, y, 419) - 0.5f;
                    float lum = hc ? fine * 0.015f : (n * 0.09f + fine * 0.045f);

                    // Top slab brick seams (3 rows on top face)
                    int rowH = capHeight / 3;
                    int row = Math.Min(2, y / rowH);
                    int localY = y % rowH;
                    int xOff = (row % 2) * (TilePx / 4);
                    int localX = (x + xOff) % (TilePx / 2);

                    bool isMortar = (localY == 0 && y > 3) || (localX == 0 && x > 3 && x < TilePx - 4);
                    if (isMortar)
                    {
                        c = mortarCol.Lerp(topBase, hc ? 0.35f : 0.22f);
                    }
                    else
                    {
                        // Subtle per-brick tonal variation
                        int brickId = row * 7 + ((x + xOff) / (TilePx / 2)) * 13;
                        float brickTint = hc ? 0f : (Hash01(brickId, 11, 509) - 0.5f) * 0.06f;
                        c = ShiftLuminance(topBase, lum + brickTint);
                        // Slight top highlight inside each brick
                        if (localY == 1) c = c.Lightened(hc ? 0.04f : 0.08f);
                        if (localY == rowH - 1) c = c.Darkened(hc ? 0.04f : 0.07f);
                    }

                    // Bevel around raised top slab
                    if (y < 4 || x < 4)
                    {
                        c = c.Lightened(hc ? 0.28f : 0.18f);
                    }
                    else if (y >= capHeight - 4 || x >= TilePx - 4)
                    {
                        c = c.Darkened(hc ? 0.14f : 0.20f);
                    }
                }
                else
                {
                    // Front vertical masonry face
                    int fy = y - capHeight;
                    int faceH = TilePx - capHeight;
                    int rows = 2;
                    int rowH = Math.Max(1, faceH / rows);
                    int row = Math.Min(rows - 1, fy / rowH);
                    int localY = fy % rowH;
                    int brickW = TilePx / 3;
                    int xOff = (row % 2) * (brickW / 2);
                    int localX = (x + xOff) % brickW;

                    if (fy <= 2)
                    {
                        // Under-lip overhang shadow from top slab
                        c = faceBase.Darkened(0.45f);
                    }
                    else if (localY == 0 || localX == 0)
                    {
                        // Mortar seam
                        c = mortarCol;
                    }
                    else
                    {
                        float fine = Hash01(x, y, 617) - 0.5f;
                        int brickId = row * 19 + ((x + xOff) / brickW) * 23;
                        float brickTint = hc ? 0f : (Hash01(brickId, 5, 701) - 0.5f) * 0.09f;
                        float verticalGrad = -0.08f * (fy / (float)faceH);
                        c = ShiftLuminance(faceBase, brickTint + verticalGrad + fine * (hc ? 0.015f : 0.05f));
                        if (localY == 1) c = c.Lightened(0.06f);
                    }

                    // Grounding lip at bottom
                    if (y >= TilePx - 3)
                    {
                        c = c.Darkened(0.35f);
                    }
                }

                // Crisp ridge separating top cap and front face
                if (y == capHeight - 1 || y == capHeight)
                {
                    c = y == capHeight - 1
                        ? metalTrim.Lightened(0.18f)
                        : palette.Background.Lerp(faceBase, 0.25f);
                }

                // Metallic corner trim brackets + rivets on the top slab
                bool inCornerX = x is >= 2 and < 14 || x is >= TilePx - 14 and < TilePx - 2;
                bool inCornerY = y is >= 2 and < 14 || (y >= capHeight - 13 && y < capHeight - 1);
                bool isBracket = inCornerX && inCornerY &&
                                 (x < 6 || x >= TilePx - 6 || y < 6 || y >= capHeight - 5);
                if (isBracket)
                {
                    c = metalTrim;
                    bool innerLine = x == 5 || x == TilePx - 6 || y == 5 || y == capHeight - 5;
                    if (innerLine) c = c.Darkened(0.28f);
                }

                // Rivets inside corner brackets
                if (IsNearPoint(x, y, 4.5f, 4.5f, 1.8f) ||
                    IsNearPoint(x, y, TilePx - 5.5f, 4.5f, 1.8f) ||
                    IsNearPoint(x, y, 4.5f, capHeight - 4.5f, 1.8f) ||
                    IsNearPoint(x, y, TilePx - 5.5f, capHeight - 4.5f, 1.8f))
                {
                    c = Colors.White.Lerp(metalTrim, 0.35f);
                }

                // Outer crisp frame border
                bool outerBorder = x == 0 || y == 0 || x == TilePx - 1 || y == TilePx - 1 ||
                                   (hc && (x == 1 || y == 1 || x == TilePx - 2 || y == TilePx - 2));
                if (outerBorder)
                {
                    c = palette.WallBorder;
                }

                img.SetPixel(x, y, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BuildCrateNormalTexture(SokobanPalette palette)
    {
        return BuildCrateCore(
            palette,
            woodBase: palette.BoxFill,
            frameCol: palette.BoxBorder.Darkened(0.18f),
            highlightCol: palette.BoxBorder.Lightened(0.18f),
            bracketCol: palette.Id == SokobanPaletteId.LogisticsP31
                ? new Color("#94D2B0")
                : new Color("#94A3B8"),
            rimGlow: null,
            badgeKind: CrateBadge.None);
    }

    private static ImageTexture BuildCrateOnGoalTexture(SokobanPalette palette)
    {
        var brass = palette.Id == SokobanPaletteId.HighContrast
            ? new Color("#FFFFFF")
            : new Color("#FCD34D");
        return BuildCrateCore(
            palette,
            woodBase: palette.BoxOnGoalFill,
            frameCol: palette.BoxOnGoalBorder.Darkened(0.12f),
            highlightCol: palette.BoxOnGoalBorder.Lightened(0.28f),
            bracketCol: brass,
            rimGlow: palette.BoxOnGoalBorder.Lerp(new Color("#FDE047"), 0.25f),
            badgeKind: CrateBadge.Checkmark);
    }

    private static ImageTexture BuildCrateDeadlockedTexture(SokobanPalette palette)
    {
        var baseDark = palette.BoxFill.Darkened(0.32f).Lerp(palette.Critical.Darkened(0.42f), 0.38f);
        var frameDanger = palette.Critical.Darkened(0.15f);
        return BuildCrateCore(
            palette,
            woodBase: baseDark,
            frameCol: frameDanger,
            highlightCol: palette.Critical.Lightened(0.22f),
            bracketCol: new Color("#475569"),
            rimGlow: palette.Critical,
            badgeKind: CrateBadge.DeadlockX);
    }

    private enum CrateBadge
    {
        None,
        Checkmark,
        DeadlockX
    }

    private static ImageTexture BuildCrateCore(
        SokobanPalette palette,
        Color woodBase,
        Color frameCol,
        Color highlightCol,
        Color bracketCol,
        Color? rimGlow,
        CrateBadge badgeKind)
    {
        bool hc = palette.Id == SokobanPaletteId.HighContrast;
        var img = Image.CreateEmpty(TilePx, TilePx, false, Image.Format.Rgba8);

        const int outer = 4; // subtle glow margin around crate body
        const int frameW = 12;
        int minP = outer;
        int maxP = TilePx - 1 - outer;
        int innerMin = minP + frameW;
        int innerMax = maxP - frameW;
        float center = (TilePx - 1) * 0.5f;

        for (int y = 0; y < TilePx; y++)
        {
            for (int x = 0; x < TilePx; x++)
            {
                // Transparent margin outside crate for soft rim glow
                if (x < minP || x > maxP || y < minP || y > maxP)
                {
                    if (rimGlow.HasValue)
                    {
                        float dOutX = MathF.Max(0f, MathF.Max(minP - x, x - maxP));
                        float dOutY = MathF.Max(0f, MathF.Max(minP - y, y - maxP));
                        float dOut = MathF.Sqrt(dOutX * dOutX + dOutY * dOutY);
                        float glowA = MathF.Max(0f, 1f - dOut / (outer + 0.5f));
                        glowA = glowA * glowA * (hc ? 0.9f : 0.72f);
                        img.SetPixel(x, y, new Color(rimGlow.Value.R, rimGlow.Value.G, rimGlow.Value.B, glowA));
                    }
                    else
                    {
                        img.SetPixel(x, y, Colors.Transparent);
                    }
                    continue;
                }

                // Slightly round outer crate corners
                int cxDist = Math.Min(x - minP, maxP - x);
                int cyDist = Math.Min(y - minP, maxP - y);
                if (cxDist == 0 && cyDist == 0)
                {
                    img.SetPixel(x, y, Colors.Transparent);
                    continue;
                }

                bool inFrame = x < innerMin || x > innerMax || y < innerMin || y > innerMax;
                Color c;

                if (inFrame)
                {
                    // Outer perimeter wooden frame with directional bevel
                    float grain = (ValueNoise(x * 0.12f, y * 0.5f, 809) - 0.5f) * (hc ? 0.02f : 0.08f);
                    bool topOrLeft = x < innerMin || y < innerMin;
                    float bevel = topOrLeft ? 0.05f : -0.08f;
                    c = ShiftLuminance(frameCol, grain + bevel);

                    // Top-left crisp highlight edge
                    if (x == minP + 1 || y == minP + 1)
                    {
                        c = highlightCol.Lerp(c, 0.25f);
                    }
                    else if (x == maxP - 1 || y == maxP - 1)
                    {
                        c = c.Darkened(0.32f);
                    }

                    // Caution hazard stripes on deadlocked frame
                    if (badgeKind == CrateBadge.DeadlockX)
                    {
                        int stripe = ((x + y) / 8) % 2;
                        c = stripe == 0
                            ? palette.Critical
                            : (hc ? new Color("#000000") : new Color("#1F2937"));
                    }
                }
                else
                {
                    // Inner wooden planks (4 horizontal planks)
                    int innerH = innerMax - innerMin + 1;
                    int relY = y - innerMin;
                    int relX = x - innerMin;
                    int plankCount = 4;
                    int plankH = innerH / plankCount;
                    int plankIdx = Math.Min(plankCount - 1, relY / plankH);
                    int plankLocalY = relY % plankH;

                    float plankShift = (Hash01(plankIdx, 31, 911) - 0.5f) * (hc ? 0.04f : 0.11f);
                    float woodFiber = (ValueNoise(x * 0.06f, y * 0.55f + plankIdx * 5f, 947) - 0.5f) * (hc ? 0.02f : 0.09f);
                    c = ShiftLuminance(woodBase, plankShift + woodFiber);

                    // Horizontal plank seam & shadow lip
                    if (plankLocalY == 0 && plankIdx > 0)
                    {
                        c = c.Darkened(0.45f);
                    }
                    else if (plankLocalY == 1 && plankIdx > 0)
                    {
                        c = c.Lightened(0.10f);
                    }

                    // Diagonal wooden cross-brace (on unplaced & subtle on goal/deadlock)
                    if (badgeKind == CrateBadge.None)
                    {
                        float dDiag = MathF.Abs(relX - relY);
                        float braceW = 6.2f;
                        if (dDiag < braceW)
                        {
                            float braceGrain = (ValueNoise((x + y) * 0.1f, (x - y) * 0.4f, 1013) - 0.5f) * 0.08f;
                            var braceCol = ShiftLuminance(frameCol.Lightened(0.08f), braceGrain);
                            if (dDiag > braceW - 1.4f)
                            {
                                braceCol = braceCol.Darkened(0.32f);
                            }
                            else if (relX - relY < -braceW + 2.2f)
                            {
                                braceCol = braceCol.Lightened(0.14f);
                            }
                            c = braceCol;
                        }
                    }
                    else if (badgeKind == CrateBadge.Checkmark)
                    {
                        // Subtle warm diagonal inner sheen on locked goal crate
                        float sheen = MathF.Max(0f, 1f - MathF.Abs((relX + relY) - innerH * 0.72f) / 14f);
                        if (sheen > 0f)
                        {
                            c = c.Lerp(Colors.White, sheen * 0.16f);
                        }
                    }

                    // Inner inset shadow where planks meet frame
                    int innerEdge = Math.Min(Math.Min(x - innerMin, innerMax - x), Math.Min(y - innerMin, innerMax - y));
                    if (innerEdge <= 2)
                    {
                        float shade = (3 - innerEdge) * (x < innerMin + 3 || y < innerMin + 3 ? 0.16f : 0.10f);
                        c = c.Darkened(shade);
                    }
                }

                // Corner L-shaped metal brackets + embossed rivets
                bool inCornerBox = (x < minP + 18 || x > maxP - 18) && (y < minP + 18 || y > maxP - 18);
                bool onBracketBand = inCornerBox && (x < minP + 9 || x > maxP - 9 || y < minP + 9 || y > maxP - 9);
                if (onBracketBand)
                {
                    float metalGrad = ((x + y) % 10) * 0.008f;
                    var mc = ShiftLuminance(bracketCol, metalGrad - 0.03f);
                    if (x == minP + 9 || x == maxP - 9 || y == minP + 9 || y == maxP - 9)
                    {
                        mc = mc.Darkened(0.35f);
                    }
                    c = mc;
                }

                // Brass/steel rivets at corners
                float rOff = minP + 5.5f;
                float rMax = maxP - 5.5f;
                if (IsNearPoint(x, y, rOff, rOff, 2.3f) ||
                    IsNearPoint(x, y, rMax, rOff, 2.3f) ||
                    IsNearPoint(x, y, rOff, rMax, 2.3f) ||
                    IsNearPoint(x, y, rMax, rMax, 2.3f))
                {
                    c = Colors.White.Lerp(bracketCol, 0.25f);
                }
                else if (IsNearPoint(x, y, rOff + 0.6f, rOff + 0.8f, 2.8f) ||
                         IsNearPoint(x, y, rMax + 0.6f, rOff + 0.8f, 2.8f) ||
                         IsNearPoint(x, y, rOff + 0.6f, rMax + 0.8f, 2.8f) ||
                         IsNearPoint(x, y, rMax + 0.6f, rMax + 0.8f, 2.8f))
                {
                    c = c.Darkened(0.45f);
                }

                // Outer crisp rim border
                if (x == minP || x == maxP || y == minP || y == maxP)
                {
                    c = rimGlow.HasValue ? rimGlow.Value.Lightened(0.22f) : palette.Background.Lerp(frameCol, 0.45f);
                }

                // Central accessible emblem badges
                if (badgeKind == CrateBadge.Checkmark)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d <= 21f)
                    {
                        if (d >= 18f)
                        {
                            c = bracketCol;
                        }
                        else if (d >= 16f)
                        {
                            c = palette.Background.Lerp(woodBase, 0.25f);
                        }
                        else
                        {
                            c = palette.Background.Lerp(palette.BoxOnGoalFill, 0.35f);
                        }
                    }

                    // Crisp white checkmark segments
                    float d1 = DistToSegment(dx, dy, -9.5f, 1.0f, -2.5f, 8.0f);
                    float d2 = DistToSegment(dx, dy, -2.5f, 8.0f, 10.5f, -7.5f);
                    if (d1 <= 3.1f || d2 <= 3.1f)
                    {
                        c = Colors.White;
                    }
                    else if (d1 <= 4.3f || d2 <= 4.3f)
                    {
                        c = c.Darkened(0.35f);
                    }
                }
                else if (badgeKind == CrateBadge.DeadlockX)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d <= 21f)
                    {
                        if (d >= 17.5f)
                        {
                            c = palette.Critical.Lightened(0.2f);
                        }
                        else
                        {
                            c = new Color("#110709");
                        }
                    }

                    // Explicit bold X badge
                    float d1 = DistToSegment(dx, dy, -9.0f, -9.0f, 9.0f, 9.0f);
                    float d2 = DistToSegment(dx, dy, 9.0f, -9.0f, -9.0f, 9.0f);
                    if (d1 <= 3.3f || d2 <= 3.3f)
                    {
                        c = palette.Critical.Lightened(0.18f);
                    }
                }

                img.SetPixel(x, y, c);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }

    private static Color ShiftLuminance(Color c, float delta)
    {
        return new Color(
            Math.Clamp(c.R + delta, 0f, 1f),
            Math.Clamp(c.G + delta, 0f, 1f),
            Math.Clamp(c.B + delta, 0f, 1f),
            c.A);
    }

    private static bool IsNearPoint(float x, float y, float px, float py, float radius)
    {
        float dx = x - px;
        float dy = y - py;
        return dx * dx + dy * dy <= radius * radius;
    }

    private static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax;
        float aby = by - ay;
        float apx = px - ax;
        float apy = py - ay;
        float denom = abx * abx + aby * aby;
        float t = denom <= 0.0001f ? 0f : Math.Clamp((apx * abx + apy * aby) / denom, 0f, 1f);
        float cx = ax + t * abx;
        float cy = ay + t * aby;
        float dx = px - cx;
        float dy = py - cy;
        return MathF.Sqrt(dx * dx + dy * dy);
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
