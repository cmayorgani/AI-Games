using System;
using System.Collections.Generic;
using Godot;
using RobotsWars.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RobotsWars.GodotUi;

public partial class ArenaCanvas : Control
{
    private const int FloorTilePixels = 128; // 2x2 celdas de 64px

    private RobotsSession? _session;
    private GamePalette _palette = GameTheme.CyberCyan;
    private double _animTime;
    private GodotVec2 _cellSize = new(40, 40);
    private GodotVec2 _origin = GodotVec2.Zero;
    private GodotVec2 _mouseLocalPos = new(-100, -100);
    private bool _mouseInside;

    private readonly Dictionary<GamePaletteId, ImageTexture> _floorTileCache = new();
    private readonly List<GodotVec2> _shadowBuffer = new(8);

    public bool ReducedMotion { get; set; }
    public bool MouseAimEnabled { get; set; }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
        FocusMode = FocusModeEnum.None;
        MouseEntered += () => _mouseInside = true;
        MouseExited += () => _mouseInside = false;
    }

    public override void _ExitTree()
    {
        foreach (var tex in _floorTileCache.Values)
        {
            tex.Dispose();
        }
        _floorTileCache.Clear();
    }

    public void AttachSession(RobotsSession session)
    {
        _session = session;
        QueueRedraw();
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void AdvanceVisualClock(double dt)
    {
        if (!ReducedMotion)
        {
            _animTime += dt;
        }
        QueueRedraw();
    }

    public Vec2? GetMouseAimWorldDirection()
    {
        if (_session == null || !_mouseInside)
        {
            return null;
        }
        var local = GetLocalMousePosition();
        _mouseLocalPos = local;
        var world = new Vec2(
            (local.X - _origin.X) / Math.Max(1.0, _cellSize.X),
            (local.Y - _origin.Y) / Math.Max(1.0, _cellSize.Y));
        var dir = world - _session.Player.Position;
        return dir.LengthSquared > 1e-4 ? dir.Normalized() : null;
    }

    public override void _Draw()
    {
        var rect = new Rect2(GodotVec2.Zero, Size);
        DrawRect(rect, _palette.Background);

        if (_session == null)
        {
            return;
        }

        float scaleX = Size.X / ArenaMap.GridWidth;
        float scaleY = Size.Y / ArenaMap.GridHeight;
        float cell = MathF.Max(8f, MathF.Min(scaleX, scaleY));
        _cellSize = new GodotVec2(cell, cell);
        float boardW = cell * ArenaMap.GridWidth;
        float boardH = cell * ArenaMap.GridHeight;
        _origin = new GodotVec2((Size.X - boardW) * 0.5f, (Size.Y - boardH) * 0.5f);

        // Borde metálico sutil bajo toda la arena
        var boardRect = new Rect2(_origin, new GodotVec2(boardW, boardH));
        DrawRect(boardRect.Grow(4f), _palette.Surface.Darkened(0.4f), filled: true);

        DrawFloorAndGrid(cell);
        DrawElectricHazards(cell);
        DrawWallAndBarrierShadows(cell);
        DrawWallsAndBarriers(cell);
        DrawGates(cell);
        DrawPickups(cell);
        DrawTelegraphs(cell);
        DrawEntityShadows(cell);
        DrawEnemies(cell);
        DrawPlayer(cell);
        DrawBullets(cell);
        DrawExplosions(cell);

        if (MouseAimEnabled && _mouseInside && _session.State == GameState.Running)
        {
            DrawReticle(GetLocalMousePosition(), cell * 0.44f);
        }
    }

    private GodotVec2 ToScreen(Vec2 world) =>
        new(_origin.X + (float)world.X * _cellSize.X, _origin.Y + (float)world.Y * _cellSize.Y);

    private static GodotVec2 SafeNorm(GodotVec2 v, GodotVec2 fallback)
    {
        float lenSq = v.LengthSquared();
        return lenSq > 1e-6f ? v / MathF.Sqrt(lenSq) : fallback;
    }

    private static GodotVec2 SafeNorm(Vec2 v, GodotVec2 fallback)
    {
        double lenSq = v.X * v.X + v.Y * v.Y;
        if (lenSq <= 1e-8)
        {
            return fallback;
        }
        float inv = (float)(1.0 / Math.Sqrt(lenSq));
        return new GodotVec2((float)v.X * inv, (float)v.Y * inv);
    }

    private ImageTexture GetOrCreateFloorTexture(GamePalette palette)
    {
        if (_floorTileCache.TryGetValue(palette.Id, out var existing))
        {
            return existing;
        }

        bool highContrast = palette.Id == GamePaletteId.HighContrast;
        var img = Image.CreateEmpty(FloorTilePixels, FloorTilePixels, useMipmaps: false, Image.Format.Rgba8);
        const int half = FloorTilePixels / 2;

        // Generador determinista de grano metálico/desgaste
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + seed * 1442695041;
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
            }
        }

        int palSeed = (int)palette.Id * 97 + 13;

        for (int py = 0; py < FloorTilePixels; py++)
        {
            int ty = py / half;
            int ly = py % half;
            // Ruido horizontal sutil de acero cepillado
            float rowBrush = (Hash(0, py, palSeed + 3) - 0.5f) * (highContrast ? 0.0f : 0.045f);

            for (int px = 0; px < FloorTilePixels; px++)
            {
                int tx = px / half;
                int lx = px % half;
                bool isA = ((tx + ty) & 1) == 0;
                Color c = isA ? palette.FloorA : palette.FloorB;

                if (!highContrast)
                {
                    // Acero cepillado + micro-grano de desgaste
                    float brush = rowBrush + (Hash(px / 4, py, palSeed + 11) - 0.5f) * 0.025f;
                    float fine = (Hash(px, py, palSeed + 29) - 0.5f) * 0.028f;
                    c = AdjustBrightness(c, brush + fine);

                    // Mancha sutil de aceite/desgaste cerca de una esquina interior
                    float dx = (lx - 18f) / 14f;
                    float dy = (ly - 44f) / 11f;
                    float smudgeDist = dx * dx + dy * dy;
                    if (!isA && smudgeDist < 1.0f)
                    {
                        float smudge = (1.0f - smudgeDist) * (1.0f - smudgeDist) * 0.14f;
                        c = c.Darkened(smudge);
                    }

                    // Rejilla industrial tenue en el panel B
                    if (!isA && lx >= 10 && lx < half - 10 && ly >= 10 && ly < half - 10)
                    {
                        int gx = (lx - 10) % 6;
                        int gy = (ly - 10) % 6;
                        if (gx < 2 && gy < 4 && (lx >= 14 && lx < half - 14 && ly >= 18 && ly < half - 18))
                        {
                            c = c.Darkened(0.22f);
                        }
                        else if (gx == 2 && gy < 4 && (lx >= 14 && lx < half - 14 && ly >= 18 && ly < half - 18))
                        {
                            c = c.Lightened(0.05f);
                        }
                    }

                    // Sub-junta central muy tenue en panel A
                    if (isA && (lx == half / 2 || ly == half / 2))
                    {
                        c = c.Darkened(0.16f);
                    }

                    // Banda sutil de precaución diagonal en el borde inferior del subpanel B
                    if (!isA && ly >= half - 5 && ly < half - 1 && lx >= 4 && lx < half - 4)
                    {
                        bool stripe = ((lx + ly) / 5) % 2 == 0;
                        if (stripe)
                        {
                            c = c.Lerp(palette.Warning, 0.08f);
                        }
                    }
                }

                // Bisel del panel (resaltado arriba-izquierda, sombra abajo-derecha)
                if (lx == 0 || ly == 0)
                {
                    c = highContrast
                        ? c.Lerp(palette.GridLine, 0.45f)
                        : c.Darkened(0.32f);
                }
                else if (lx == 1 || ly == 1)
                {
                    c = highContrast
                        ? c
                        : c.Lightened(0.11f);
                }
                else if (lx == half - 1 || ly == half - 1)
                {
                    c = highContrast
                        ? c.Lerp(palette.GridLine, 0.35f)
                        : c.Darkened(0.35f);
                }

                // Remaches en las 4 esquinas del panel
                int rx = Math.Min(lx, half - 1 - lx);
                int ry = Math.Min(ly, half - 1 - ly);
                if (rx >= 4 && rx <= 6 && ry >= 4 && ry <= 6)
                {
                    if (rx == 4 && ry == 4)
                    {
                        c = highContrast ? c.Lerp(palette.TextMuted, 0.35f) : c.Lightened(0.24f);
                    }
                    else if (rx == 6 && ry == 6)
                    {
                        c = highContrast ? c : c.Darkened(0.36f);
                    }
                    else
                    {
                        c = highContrast ? c : c.Lightened(0.08f);
                    }
                }

                img.SetPixel(px, py, c);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _floorTileCache[palette.Id] = tex;
        return tex;
    }

    private static Color AdjustBrightness(Color c, float delta) =>
        new(
            Math.Clamp(c.R + delta, 0f, 1f),
            Math.Clamp(c.G + delta, 0f, 1f),
            Math.Clamp(c.B + delta, 0f, 1f),
            c.A);

    private void DrawFloorAndGrid(float cell)
    {
        var tileTex = GetOrCreateFloorTexture(_palette);
        int half = FloorTilePixels / 2;

        for (int y = 0; y < ArenaMap.GridHeight; y += 2)
        {
            int rows = Math.Min(2, ArenaMap.GridHeight - y);
            for (int x = 0; x < ArenaMap.GridWidth; x += 2)
            {
                int cols = Math.Min(2, ArenaMap.GridWidth - x);
                var dest = new Rect2(_origin.X + x * cell, _origin.Y + y * cell, cols * cell, rows * cell);
                if (cols == 2 && rows == 2)
                {
                    DrawTextureRect(tileTex, dest, tile: false);
                }
                else
                {
                    var src = new Rect2(0, 0, cols * half, rows * half);
                    DrawTextureRectRegion(tileTex, dest, src);
                }
            }
        }

        // Cuadrícula táctica sutil por encima de las baldosas
        float boardW = ArenaMap.GridWidth * cell;
        float boardH = ArenaMap.GridHeight * cell;
        var gridCol = new Color(_palette.GridLine.R, _palette.GridLine.G, _palette.GridLine.B, _palette.GridLine.A * 0.55f);
        for (int x = 0; x <= ArenaMap.GridWidth; x++)
        {
            float px = _origin.X + x * cell;
            DrawLine(new GodotVec2(px, _origin.Y), new GodotVec2(px, _origin.Y + boardH), gridCol, 1f);
        }
        for (int y = 0; y <= ArenaMap.GridHeight; y++)
        {
            float py = _origin.Y + y * cell;
            DrawLine(new GodotVec2(_origin.X, py), new GodotVec2(_origin.X + boardW, py), gridCol, 1f);
        }
    }

    private void DrawElectricHazards(float cell)
    {
        if (_session == null)
        {
            return;
        }

        float pulse = ReducedMotion ? 0.65f : (0.5f + 0.5f * MathF.Sin((float)_animTime * 9f));
        int timeBucket = ReducedMotion ? 0 : (int)(_animTime * 14.0);

        foreach (var tile in _session.Map.ElectricTiles)
        {
            var outer = new Rect2(_origin.X + tile.X * cell + 1f, _origin.Y + tile.Y * cell + 1f, cell - 2f, cell - 2f);
            var inner = outer.Grow(-MathF.Max(2f, cell * 0.08f));

            // Base empotrada de la rejilla eléctrica
            DrawRect(outer, _palette.Background.Lerp(_palette.WallFill, 0.45f), filled: true);
            DrawRect(outer, new Color(_palette.ElectricGlow, 0.35f + 0.25f * pulse), filled: false, width: 1.5f);

            // Campo eléctrico resplandeciente
            DrawRect(inner, new Color(_palette.ElectricGlow, 0.14f + 0.16f * pulse), filled: true);

            // Rejilla conductora sutil
            var grateCol = new Color(_palette.ElectricGlow, 0.18f);
            for (int g = 1; g <= 3; g++)
            {
                float gx = inner.Position.X + inner.Size.X * (g / 4f);
                DrawLine(new GodotVec2(gx, inner.Position.Y), new GodotVec2(gx, inner.End.Y), grateCol, 1f);
            }

            // 4 bobinas Tesla en las esquinas
            var c0 = new GodotVec2(inner.Position.X + 2f, inner.Position.Y + 2f);
            var c1 = new GodotVec2(inner.End.X - 2f, inner.Position.Y + 2f);
            var c2 = new GodotVec2(inner.End.X - 2f, inner.End.Y - 2f);
            var c3 = new GodotVec2(inner.Position.X + 2f, inner.End.Y - 2f);
            var coils = new[] { c0, c1, c2, c3 };
            float coilR = MathF.Max(2.2f, cell * 0.09f);

            foreach (var coil in coils)
            {
                DrawCircle(coil, coilR * 1.45f, new Color(_palette.ElectricGlow, 0.22f + 0.22f * pulse));
                DrawCircle(coil, coilR, _palette.WallFill.Lightened(0.15f));
                DrawCircle(coil, coilR * 0.55f, new Color(Colors.White, 0.65f + 0.35f * pulse));
            }

            // Arcos eléctricos dentados entre las bobinas
            int tileSeed = tile.X * 73856093 ^ tile.Y * 19349663 ^ (timeBucket * 83492791);
            var rng = new Random(tileSeed);

            var haloCol = new Color(_palette.ElectricGlow, 0.28f + 0.18f * pulse);
            var midCol = new Color(_palette.ElectricGlow, 0.78f + 0.20f * pulse);
            var coreCol = new Color(Colors.White, 0.72f + 0.25f * pulse);

            // Arcos perimetrales
            DrawLightningArc(c0, c1, rng, cell * 0.14f, 4, haloCol, midCol, coreCol);
            DrawLightningArc(c2, c3, rng, cell * 0.14f, 4, haloCol, midCol, coreCol);
            if (ReducedMotion || rng.NextDouble() < 0.75)
            {
                DrawLightningArc(c0, c3, rng, cell * 0.14f, 4, haloCol, midCol, coreCol);
            }
            if (ReducedMotion || rng.NextDouble() < 0.75)
            {
                DrawLightningArc(c1, c2, rng, cell * 0.14f, 4, haloCol, midCol, coreCol);
            }

            // Arco diagonal cruzado principal
            bool diagFlip = ReducedMotion ? ((tile.X + tile.Y) % 2 == 0) : rng.NextDouble() < 0.5;
            if (diagFlip)
            {
                DrawLightningArc(c0, c2, rng, cell * 0.20f, 5, haloCol, midCol, coreCol);
            }
            else
            {
                DrawLightningArc(c1, c3, rng, cell * 0.20f, 5, haloCol, midCol, coreCol);
            }
        }
    }

    private void DrawLightningArc(
        GodotVec2 a,
        GodotVec2 b,
        Random rng,
        float jitter,
        int segments,
        Color halo,
        Color mid,
        Color core)
    {
        var delta = b - a;
        var perp = SafeNorm(new GodotVec2(-delta.Y, delta.X), new GodotVec2(0, 1));
        var pts = new GodotVec2[segments + 1];
        pts[0] = a;
        pts[segments] = b;
        for (int i = 1; i < segments; i++)
        {
            float t = i / (float)segments;
            float offset = ReducedMotion
                ? ((i % 2 == 0 ? 1f : -1f) * jitter * 0.42f)
                : (((float)rng.NextDouble() * 2f - 1f) * jitter);
            pts[i] = a + delta * t + perp * offset;
        }

        DrawPolyline(pts, halo, 4.6f);
        DrawPolyline(pts, mid, 2.0f);
        DrawPolyline(pts, core, 1.0f);
    }

    private bool IsSolidForShadow(int x, int y)
    {
        if (_session == null)
        {
            return false;
        }
        if (x < 0 || y < 0 || x >= ArenaMap.GridWidth || y >= ArenaMap.GridHeight)
        {
            return true;
        }
        var t = _session.Map.GetCell(x, y);
        return t == CellType.Wall || t == CellType.Barrier;
    }

    private void DrawWallAndBarrierShadows(float cell)
    {
        if (_session == null)
        {
            return;
        }
        var map = _session.Map;
        var shadowCol = _palette.Id == GamePaletteId.HighContrast
            ? new Color(0f, 0f, 0f, 0.40f)
            : new Color(0f, 0f, 0f, 0.42f);
        float shX = cell * 0.16f;
        float shY = cell * 0.20f;

        for (int y = 0; y < ArenaMap.GridHeight; y++)
        {
            for (int x = 0; x < ArenaMap.GridWidth; x++)
            {
                var cellType = map.GetCell(x, y);
                if (cellType != CellType.Wall && cellType != CellType.Barrier)
                {
                    continue;
                }
                var r = new Rect2(_origin.X + x * cell, _origin.Y + y * cell, cell, cell);
                // Sombra proyectada hacia abajo-derecha solo si no hay otro bloque adyacente
                if (!IsSolidForShadow(x + 1, y))
                {
                    DrawRect(new Rect2(r.End.X, r.Position.Y + shY * 0.5f, shX, cell - shY * 0.5f), shadowCol, filled: true);
                }
                if (!IsSolidForShadow(x, y + 1))
                {
                    DrawRect(new Rect2(r.Position.X + shX * 0.5f, r.End.Y, cell - shX * 0.5f, shY), shadowCol, filled: true);
                }
                if (!IsSolidForShadow(x + 1, y + 1))
                {
                    DrawRect(new Rect2(r.End.X, r.End.Y, shX, shY), shadowCol, filled: true);
                }
            }
        }
    }

    private void DrawWallsAndBarriers(float cell)
    {
        if (_session == null)
        {
            return;
        }
        var map = _session.Map;
        float frontH = cell * 0.26f;
        float glowPulse = ReducedMotion ? 0.72f : (0.58f + 0.42f * MathF.Sin((float)_animTime * 7.5f));

        for (int y = 0; y < ArenaMap.GridHeight; y++)
        {
            for (int x = 0; x < ArenaMap.GridWidth; x++)
            {
                var cellType = map.GetCell(x, y);
                var r = new Rect2(_origin.X + x * cell, _origin.Y + y * cell, cell, cell);
                if (cellType == CellType.Wall)
                {
                    DrawBeveledWall(r, x, y, cell, frontH);
                }
                else if (cellType == CellType.Barrier)
                {
                    var state = map.GetBarrier(x, y);
                    int cracks = state?.CrackLevel ?? 0;
                    DrawDestructibleBarrier(r, cracks, cell, frontH, glowPulse);
                }
            }
        }
    }

    private void DrawBeveledWall(Rect2 r, int gx, int gy, float cell, float frontH)
    {
        bool exposedTop = gy > 0 && _session!.Map.GetCell(gx, gy - 1) != CellType.Wall;
        bool exposedBottom = gy < ArenaMap.GridHeight - 1 && _session!.Map.GetCell(gx, gy + 1) != CellType.Wall;
        bool exposedLeft = gx > 0 && _session!.Map.GetCell(gx - 1, gy) != CellType.Wall;
        bool exposedRight = gx < ArenaMap.GridWidth - 1 && _session!.Map.GetCell(gx + 1, gy) != CellType.Wall;

        var topRect = exposedBottom
            ? new Rect2(r.Position.X, r.Position.Y, r.Size.X, r.Size.Y - frontH)
            : r;

        // Cara frontal extruida 2.5D
        if (exposedBottom)
        {
            var frontRect = new Rect2(r.Position.X, r.End.Y - frontH, r.Size.X, frontH);
            DrawRect(frontRect, _palette.WallFill.Darkened(0.46f), filled: true);
            // Ranura horizontal de refuerzo
            DrawLine(
                new GodotVec2(frontRect.Position.X, frontRect.Position.Y + frontH * 0.42f),
                new GodotVec2(frontRect.End.X, frontRect.Position.Y + frontH * 0.42f),
                _palette.WallFill.Darkened(0.62f), 1.4f);
            // Costuras verticales
            float seamA = frontRect.Position.X + cell * 0.25f;
            float seamB = frontRect.Position.X + cell * 0.75f;
            DrawLine(new GodotVec2(seamA, frontRect.Position.Y + 1), new GodotVec2(seamA, frontRect.End.Y - 1), _palette.WallFill.Darkened(0.25f), 1f);
            DrawLine(new GodotVec2(seamB, frontRect.Position.Y + 1), new GodotVec2(seamB, frontRect.End.Y - 1), _palette.WallFill.Darkened(0.25f), 1f);
            // Línea de contacto en la base
            DrawLine(new GodotVec2(frontRect.Position.X, frontRect.End.Y - 0.8f), new GodotVec2(frontRect.End.X, frontRect.End.Y - 0.8f), Colors.Black, 1.4f);
        }

        // Tapa superior metálica biselada
        var topBase = _palette.WallFill.Lightened(0.06f);
        DrawRect(topRect, topBase, filled: true);

        // Panel interior ligeramente elevado
        float pad = MathF.Max(2f, cell * 0.11f);
        var inset = topRect.Grow(-pad);
        if (inset.Size.X > 4f && inset.Size.Y > 4f)
        {
            DrawRect(inset, _palette.WallFill.Lightened(0.14f), filled: true);
            // Brillo diagonal metálico
            if (_palette.Id != GamePaletteId.HighContrast)
            {
                var glintCol = new Color(Colors.White, 0.08f);
                DrawColoredPolygon(new[]
                {
                    inset.Position,
                    new GodotVec2(inset.End.X, inset.Position.Y),
                    new GodotVec2(inset.Position.X, inset.End.Y)
                }, glintCol);
            }
            // Remaches en las esquinas de la placa superior
            var boltCol = _palette.WallBorder.Darkened(0.35f);
            float br = MathF.Max(1.0f, cell * 0.032f);
            DrawCircle(inset.Position + new GodotVec2(br * 1.8f, br * 1.8f), br, boltCol);
            DrawCircle(new GodotVec2(inset.End.X - br * 1.8f, inset.Position.Y + br * 1.8f), br, boltCol);
            DrawCircle(new GodotVec2(inset.Position.X + br * 1.8f, inset.End.Y - br * 1.8f), br, boltCol);
            DrawCircle(inset.End - new GodotVec2(br * 1.8f, br * 1.8f), br, boltCol);
        }

        // Bisel superior-izquierdo luminoso y bordes expuestos
        var hiCol = _palette.WallBorder.Lightened(0.18f);
        var loCol = _palette.WallFill.Darkened(0.55f);
        DrawLine(topRect.Position + new GodotVec2(0, 1), new GodotVec2(topRect.End.X, topRect.Position.Y + 1), exposedTop ? hiCol : new Color(hiCol, 0.25f), exposedTop ? 1.9f : 1f);
        DrawLine(topRect.Position + new GodotVec2(1, 0), new GodotVec2(topRect.Position.X + 1, topRect.End.Y), exposedLeft ? hiCol : new Color(hiCol, 0.20f), exposedLeft ? 1.9f : 1f);
        DrawLine(new GodotVec2(topRect.End.X - 1, topRect.Position.Y), topRect.End - new GodotVec2(1, 0), exposedRight ? _palette.WallBorder : loCol, exposedRight ? 1.8f : 1f);
        DrawLine(new GodotVec2(topRect.Position.X, topRect.End.Y - 1), topRect.End - new GodotVec2(0, 1), exposedBottom ? _palette.WallBorder : loCol, exposedBottom ? 1.9f : 1f);
    }

    private void DrawDestructibleBarrier(Rect2 r, int cracks, float cell, float frontH, float glowPulse)
    {
        var outer = r.Grow(-1f);
        var topRect = new Rect2(outer.Position.X, outer.Position.Y, outer.Size.X, outer.Size.Y - frontH * 0.9f);
        var frontRect = new Rect2(outer.Position.X, topRect.End.Y, outer.Size.X, outer.End.Y - topRect.End.Y);

        var baseFill = cracks switch
        {
            1 => _palette.BarrierFill.Darkened(0.16f),
            2 => _palette.BarrierFill.Darkened(0.36f),
            _ => _palette.BarrierFill
        };

        // Cara frontal 2.5D con franjas de precaución diagonales
        DrawRect(frontRect, baseFill.Darkened(0.45f), filled: true);
        int stripeCount = 5;
        float sw = frontRect.Size.X / stripeCount;
        var stripeCol = new Color(_palette.Warning, cracks == 0 ? 0.52f : 0.72f);
        for (int i = 0; i < stripeCount; i += 2)
        {
            float sx0 = frontRect.Position.X + i * sw;
            float sx1 = MathF.Min(frontRect.End.X, sx0 + sw * 0.78f);
            float sx2 = MathF.Min(frontRect.End.X, sx1 + frontH * 0.35f);
            float sx3 = MathF.Min(frontRect.End.X, sx0 + frontH * 0.35f);
            DrawColoredPolygon(new[]
            {
                new GodotVec2(sx0, frontRect.End.Y - 1f),
                new GodotVec2(sx1, frontRect.End.Y - 1f),
                new GodotVec2(sx2, frontRect.Position.Y + 1f),
                new GodotVec2(sx3, frontRect.Position.Y + 1f)
            }, stripeCol);
        }

        // Placa superior metálica
        DrawRect(topRect, baseFill, filled: true);
        // Sombreado de faceta superior
        DrawRect(new Rect2(topRect.Position.X, topRect.Position.Y, topRect.Size.X, topRect.Size.Y * 0.36f), baseFill.Lightened(0.14f), filled: true);
        // Costura central reforzada
        float midX = topRect.GetCenter().X;
        DrawLine(new GodotVec2(midX, topRect.Position.Y + 3f), new GodotVec2(midX, topRect.End.Y - 3f), baseFill.Darkened(0.42f), 1.4f);

        // Remaches en las 4 esquinas
        float bolt = MathF.Max(1.2f, cell * 0.04f);
        var boltCol = _palette.BarrierEdge.Lightened(0.25f);
        DrawCircle(topRect.Position + new GodotVec2(bolt * 2.1f, bolt * 2.1f), bolt, boltCol);
        DrawCircle(new GodotVec2(topRect.End.X - bolt * 2.1f, topRect.Position.Y + bolt * 2.1f), bolt, boltCol);
        DrawCircle(new GodotVec2(topRect.Position.X + bolt * 2.1f, topRect.End.Y - bolt * 2.1f), bolt, boltCol);
        DrawCircle(topRect.End - new GodotVec2(bolt * 2.1f, bolt * 2.1f), bolt, boltCol);

        // Marco perimetral
        var edgeCol = cracks >= 2 ? _palette.Warning : _palette.BarrierEdge;
        DrawRect(outer, edgeCol, filled: false, width: 1.8f);
        DrawLine(topRect.Position + new GodotVec2(1, 1), new GodotVec2(topRect.End.X - 1, topRect.Position.Y + 1), edgeCol.Lightened(0.32f), 1.5f);

        // Grietas incandescentes progresivas según CrackLevel
        if (cracks >= 1)
        {
            float intensity = cracks >= 2 ? (0.78f + 0.22f * glowPulse) : (0.58f + 0.20f * glowPulse);
            var halo = new Color(_palette.Danger, 0.34f * intensity);
            var molten = new Color(_palette.Warning, 0.92f * intensity);
            var core = new Color(Colors.White, (cracks >= 2 ? 0.90f : 0.65f) * intensity);

            var p0 = outer.Position + new GodotVec2(cell * 0.16f, cell * 0.10f);
            var p1 = outer.Position + new GodotVec2(cell * 0.40f, cell * 0.34f);
            var p2 = outer.Position + new GodotVec2(cell * 0.52f, cell * 0.46f);
            var p3 = outer.Position + new GodotVec2(cell * 0.78f, cell * 0.68f);
            var mainCrack = new[] { p0, p1, p2, p3 };

            DrawPolyline(mainCrack, halo, 5.2f);
            DrawPolyline(mainCrack, molten, 2.3f);
            DrawPolyline(mainCrack, core, 1.0f);

            // Ramificación menor
            var b0 = new[] { p1, outer.Position + new GodotVec2(cell * 0.22f, cell * 0.56f) };
            DrawPolyline(b0, halo, 3.6f);
            DrawPolyline(b0, molten, 1.5f);

            if (cracks >= 2)
            {
                var q0 = outer.Position + new GodotVec2(cell * 0.84f, cell * 0.14f);
                var q1 = outer.Position + new GodotVec2(cell * 0.62f, cell * 0.36f);
                var q2 = p2;
                var q3 = outer.Position + new GodotVec2(cell * 0.30f, cell * 0.62f);
                var q4 = outer.Position + new GodotVec2(cell * 0.14f, cell * 0.82f);
                var crossCrack = new[] { q0, q1, q2, q3, q4 };

                DrawPolyline(crossCrack, halo, 5.8f);
                DrawPolyline(crossCrack, molten, 2.5f);
                DrawPolyline(crossCrack, core, 1.2f);

                // Brasas / puntos calientes en las fisuras
                DrawCircle(p2, MathF.Max(2.2f, cell * 0.08f), new Color(_palette.Warning, 0.45f * glowPulse));
                DrawCircle(p2, MathF.Max(1.2f, cell * 0.04f), core);
                DrawCircle(q1, MathF.Max(1.4f, cell * 0.04f), molten);
                DrawCircle(q3, MathF.Max(1.4f, cell * 0.04f), molten);
            }
        }
    }

    private void DrawGates(float cell)
    {
        if (_session == null)
        {
            return;
        }
        bool open = _session.ExitsOpen;
        float pulse = ReducedMotion ? 0.8f : (0.55f + 0.45f * MathF.Sin((float)_animTime * 4.5f));
        var color = open ? _palette.GateOpen : _palette.GateLocked;
        var fill = new Color(color, open ? 0.10f + 0.10f * pulse : 0.22f);

        float hx = _origin.X + ArenaMap.HorizontalExitStart * cell;
        float hw = ArenaMap.ExitWidth * cell;
        DrawGateBar(new Rect2(hx, _origin.Y, hw, cell), color, fill, open, new GodotVec2(0, -1), cell);
        DrawGateBar(new Rect2(hx, _origin.Y + (ArenaMap.GridHeight - 1) * cell, hw, cell), color, fill, open, new GodotVec2(0, 1), cell);

        float vy = _origin.Y + ArenaMap.VerticalExitStart * cell;
        float vh = ArenaMap.ExitWidth * cell;
        DrawGateBar(new Rect2(_origin.X, vy, cell, vh), color, fill, open, new GodotVec2(-1, 0), cell);
        DrawGateBar(new Rect2(_origin.X + (ArenaMap.GridWidth - 1) * cell, vy, cell, vh), color, fill, open, new GodotVec2(1, 0), cell);
    }

    private void DrawGateBar(Rect2 r, Color color, Color fill, bool open, GodotVec2 arrowDir, float cell)
    {
        bool horiz = MathF.Abs(arrowDir.Y) > 0.5f;
        var perp = new GodotVec2(-arrowDir.Y, arrowDir.X);
        var center = r.GetCenter();

        DrawRect(r, _palette.Background.Lerp(color, 0.08f), filled: true);
        DrawRect(r, fill, filled: true);

        // Balizas laterales de la compuerta
        GodotVec2 beaconA = horiz
            ? new GodotVec2(r.Position.X + cell * 0.18f, center.Y)
            : new GodotVec2(center.X, r.Position.Y + cell * 0.18f);
        GodotVec2 beaconB = horiz
            ? new GodotVec2(r.End.X - cell * 0.18f, center.Y)
            : new GodotVec2(center.X, r.End.Y - cell * 0.18f);

        if (!open)
        {
            // Compuerta blindada bloqueada con barrotes reforzados
            DrawRect(r.Grow(-1.5f), _palette.WallFill.Darkened(0.32f), filled: false, width: 3f);
            DrawRect(r.Grow(-2.5f), color, filled: false, width: 1.8f);

            int bars = 6;
            for (int i = 1; i < bars; i++)
            {
                if (horiz)
                {
                    float bx = r.Position.X + r.Size.X * (i / (float)bars);
                    DrawLine(new GodotVec2(bx, r.Position.Y + 3f), new GodotVec2(bx, r.End.Y - 3f), color.Darkened(0.3f), 3.6f);
                    DrawLine(new GodotVec2(bx, r.Position.Y + 3f), new GodotVec2(bx, r.End.Y - 3f), color, 1.5f);
                }
                else
                {
                    float by = r.Position.Y + r.Size.Y * (i / (float)bars);
                    DrawLine(new GodotVec2(r.Position.X + 3f, by), new GodotVec2(r.End.X - 3f, by), color.Darkened(0.3f), 3.6f);
                    DrawLine(new GodotVec2(r.Position.X + 3f, by), new GodotVec2(r.End.X - 3f, by), color, 1.5f);
                }
            }

            // Estrobos de advertencia rotatorios en los extremos
            float strobeR = cell * 0.44f;
            float baseAngle = ReducedMotion ? 0f : (float)_animTime * 4.2f;
            DrawGateStrobe(beaconA, strobeR, baseAngle, color);
            DrawGateStrobe(beaconB, strobeR, -baseAngle + MathF.PI, color);
            return;
        }

        // Compuerta abierta: guía luminosa de chevrones fluidos
        DrawRect(r.Grow(-1f), new Color(color, 0.52f), filled: false, width: 1.6f);
        int chevronCount = 3;
        float span = cell * 0.72f;
        float wing = cell * 0.42f;
        float tip = cell * 0.22f;

        for (int i = 0; i < chevronCount; i++)
        {
            float phase = ReducedMotion
                ? (i + 0.5f) / chevronCount
                : (((float)_animTime * 1.45f + i / (float)chevronCount) % 1.0f);
            float offset = (phase - 0.5f) * span;
            float fade = MathF.Sin(phase * MathF.PI);
            var chevCenter = center + arrowDir * offset;
            var chevCol = new Color(color, (ReducedMotion ? 0.55f + 0.35f * fade : 0.25f + 0.72f * fade));

            var left = chevCenter - arrowDir * (tip * 0.6f) - perp * wing;
            var apex = chevCenter + arrowDir * tip;
            var right = chevCenter - arrowDir * (tip * 0.6f) + perp * wing;
            var pts = new[] { left, apex, right };

            DrawPolyline(pts, new Color(color, chevCol.A * 0.35f), MathF.Max(5f, cell * 0.16f));
            DrawPolyline(pts, chevCol, MathF.Max(2.2f, cell * 0.07f));
            DrawPolyline(pts, new Color(Colors.White, chevCol.A * 0.55f), MathF.Max(1.0f, cell * 0.025f));
        }

        // Luces fijas verdes en las balizas
        float bRad = MathF.Max(3f, cell * 0.11f);
        DrawCircle(beaconA, bRad * 1.9f, new Color(color, 0.28f));
        DrawCircle(beaconA, bRad, color);
        DrawCircle(beaconA, bRad * 0.45f, Colors.White);
        DrawCircle(beaconB, bRad * 1.9f, new Color(color, 0.28f));
        DrawCircle(beaconB, bRad, color);
        DrawCircle(beaconB, bRad * 0.45f, Colors.White);
    }

    private void DrawGateStrobe(GodotVec2 pos, float radius, float angle, Color color)
    {
        float spread = 0.42f;
        var a0 = new GodotVec2(MathF.Cos(angle - spread), MathF.Sin(angle - spread));
        var a1 = new GodotVec2(MathF.Cos(angle), MathF.Sin(angle));
        var a2 = new GodotVec2(MathF.Cos(angle + spread), MathF.Sin(angle + spread));
        DrawColoredPolygon(new[] { pos, pos + a0 * radius, pos + a1 * radius * 1.06f, pos + a2 * radius }, new Color(color, 0.26f));

        float b0 = angle + MathF.PI;
        var c0 = new GodotVec2(MathF.Cos(b0 - spread), MathF.Sin(b0 - spread));
        var c1 = new GodotVec2(MathF.Cos(b0), MathF.Sin(b0));
        var c2 = new GodotVec2(MathF.Cos(b0 + spread), MathF.Sin(b0 + spread));
        DrawColoredPolygon(new[] { pos, pos + c0 * radius, pos + c1 * radius * 1.06f, pos + c2 * radius }, new Color(color, 0.26f));

        float core = MathF.Max(2.5f, radius * 0.20f);
        DrawCircle(pos, core * 1.6f, new Color(color, 0.35f));
        DrawCircle(pos, core, color);
        DrawCircle(pos, core * 0.48f, Colors.White);
    }

    private void DrawPickups(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var p in _session.Pickups)
        {
            var c = ToScreen(p.Position);
            float pulse = ReducedMotion ? 1f : (0.90f + 0.14f * MathF.Sin((float)p.PulsePhase));
            float r = cell * 0.31f * pulse;

            Color col = p.Kind switch
            {
                PickupKind.Reparacion => new Color("#22C55E"),
                PickupKind.PulsoEmp => _palette.SecondaryAccent,
                _ => _palette.Warning
            };

            // Sombra suave bajo el objeto flotante
            DrawEllipseShadow(c + new GodotVec2(cell * 0.04f, r * 0.92f), r * 0.85f, r * 0.38f, 0.35f);
            // Halo de resplandor
            DrawCircle(c, r * 1.48f, new Color(col, 0.12f));
            DrawCircle(c, r, new Color(col, 0.26f));
            DrawArc(c, r, 0, Mathf.Tau, 20, col, 2.2f);
            DrawArc(c, r * 0.82f, 0, Mathf.Tau, 16, new Color(Colors.White, 0.30f), 1.0f);

            if (p.Kind == PickupKind.Reparacion)
            {
                DrawLine(c + new GodotVec2(-r * 0.52f, 0), c + new GodotVec2(r * 0.52f, 0), col.Lightened(0.25f), 3.4f);
                DrawLine(c + new GodotVec2(0, -r * 0.52f), c + new GodotVec2(0, r * 0.52f), col.Lightened(0.25f), 3.4f);
            }
            else if (p.Kind == PickupKind.PulsoEmp)
            {
                DrawArc(c, r * 0.52f, 0, Mathf.Tau, 14, col.Lightened(0.2f), 2.2f);
                DrawCircle(c, r * 0.20f, Colors.White);
            }
            else
            {
                DrawRect(new Rect2(c.X - r * 0.45f, c.Y - r * 0.25f, r * 0.9f, r * 0.50f), col.Lightened(0.15f), filled: true);
                DrawRect(new Rect2(c.X - r * 0.45f, c.Y - r * 0.25f, r * 0.9f, r * 0.18f), Colors.White * new Color(1, 1, 1, 0.45f), filled: true);
            }
        }
    }

    private void DrawTelegraphs(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var e in _session.Enemies)
        {
            if (e.Kind != EnemyKind.Sniper || !e.IsTelegraphing)
            {
                continue;
            }
            var from = ToScreen(e.Position);
            var dir = SafeNorm(e.TelegraphTarget - e.Position, new GodotVec2(1, 0));
            var to = ToScreen(e.Position + (e.TelegraphTarget - e.Position).Normalized() * 24.0);
            float progress = Math.Clamp(1.0f - (float)(e.TelegraphTimer / Math.Max(0.01, e.TelegraphDuration)), 0f, 1f);
            float pulse = ReducedMotion ? 0.85f : (0.65f + 0.35f * MathF.Sin((float)_animTime * (12f + progress * 22f)));
            var baseCol = _palette.EnemySniper;

            // Resplandor difuso exterior del láser
            DrawLine(from + dir * (cell * 0.4f), to, new Color(baseCol, (0.16f + 0.22f * progress) * pulse), width: 6.5f + progress * 4.5f);
            // Haz punteado nítido medio
            DrawDashedLine(from + dir * (cell * 0.4f), to, new Color(baseCol, (0.58f + 0.40f * progress) * pulse), width: 2.0f + progress * 1.4f, dash: cell * 0.34f);
            // Núcleo brillante fino
            DrawLine(from + dir * (cell * 0.4f), to, new Color(Colors.White, (0.35f + 0.55f * progress) * pulse), width: 1.0f);

            // Retícula convergente sobre el blanco
            var targetPos = ToScreen(e.TelegraphTarget);
            float lockR = cell * (0.46f * (1.28f - progress * 0.55f));
            DrawCircle(targetPos, lockR, new Color(baseCol, 0.14f + 0.22f * progress));
            DrawArc(targetPos, lockR, 0, Mathf.Tau, 20, new Color(baseCol, 0.72f + 0.26f * progress), 1.8f);
            DrawLine(targetPos + new GodotVec2(-lockR * 1.35f, 0), targetPos + new GodotVec2(-lockR * 0.55f, 0), Colors.White, 1.4f);
            DrawLine(targetPos + new GodotVec2(lockR * 0.55f, 0), targetPos + new GodotVec2(lockR * 1.35f, 0), Colors.White, 1.4f);
            DrawLine(targetPos + new GodotVec2(0, -lockR * 1.35f), targetPos + new GodotVec2(0, -lockR * 0.55f), Colors.White, 1.4f);
            DrawLine(targetPos + new GodotVec2(0, lockR * 0.55f), targetPos + new GodotVec2(0, lockR * 1.35f), Colors.White, 1.4f);
        }
    }

    private void DrawEllipseShadow(GodotVec2 center, float rx, float ry, float alpha)
    {
        const int segs = 14;
        _shadowBuffer.Clear();
        for (int i = 0; i < segs; i++)
        {
            float a = i * (MathF.Tau / segs);
            _shadowBuffer.Add(new GodotVec2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry));
        }
        DrawColoredPolygon(_shadowBuffer.ToArray(), new Color(0f, 0f, 0f, alpha));
    }

    private void DrawEntityShadows(float cell)
    {
        if (_session == null)
        {
            return;
        }
        float shAlpha = _palette.Id == GamePaletteId.HighContrast ? 0.32f : 0.44f;

        foreach (var e in _session.Enemies)
        {
            var c = ToScreen(e.Position);
            float r = (float)e.Radius * cell;
            float yOff = e.Kind == EnemyKind.EmpDrone ? r * 0.85f : r * 0.62f;
            float xOff = r * 0.14f;
            float scaleX = e.Kind == EnemyKind.Heavy ? 1.18f : (e.IsBoss ? 1.08f : 0.96f);
            float scaleY = e.Kind == EnemyKind.EmpDrone ? 0.42f : 0.56f;
            DrawEllipseShadow(c + new GodotVec2(xOff, yOff), r * scaleX, r * scaleY, shAlpha);
        }

        var p = _session.Player;
        var pc = ToScreen(p.Position);
        float pr = (float)p.Radius * cell;
        DrawEllipseShadow(pc + new GodotVec2(pr * 0.14f, pr * 0.62f), pr * 0.96f, pr * 0.55f, shAlpha);
    }

    private void DrawPlayer(float cell)
    {
        if (_session == null)
        {
            return;
        }
        var p = _session.Player;
        var center = ToScreen(p.Position);
        float r = (float)p.Radius * cell;

        // Fantasmas / estelas de Dash con resplandor
        if (p.IsDashing)
        {
            var dashDir = SafeNorm(p.DashDir, new GodotVec2(1, 0));
            var tail = ToScreen(p.Position - p.DashDir * 1.15);
            DrawLine(tail, center, new Color(_palette.SecondaryAccent, 0.24f), r * 1.55f);
            DrawLine(tail, center, new Color(_palette.SecondaryAccent, 0.52f), r * 0.78f);

            if (!ReducedMotion)
            {
                int ghosts = 3;
                for (int g = ghosts; g >= 1; g--)
                {
                    var gPos = center - dashDir * (r * 0.82f * g);
                    float gAlpha = 0.34f * (1f - (g - 1) / (float)ghosts);
                    DrawArticulatedMech(
                        gPos,
                        r * (0.98f - g * 0.05f),
                        p.AimDir,
                        p.AnimPhase,
                        new Color(_palette.SecondaryAccent, gAlpha),
                        new Color(Colors.White, gAlpha * 0.8f),
                        isPlayer: true,
                        isGhost: true);
                }
            }
        }

        bool blinkDim = !ReducedMotion && p.InvulnerableTimer > 0 && ((int)(_animTime * 14) % 2 == 0);
        Color hull = blinkDim ? new Color(_palette.PlayerHull, 0.52f) : _palette.PlayerHull;
        Color trim = blinkDim ? new Color(_palette.PlayerTrim, 0.58f) : _palette.PlayerTrim;

        // Anillo de escudo rotatorio con halo luminoso
        if (_session.RulesMode == CombatRulesMode.Tactico && p.ShieldActive)
        {
            DrawCircle(center, r * 1.36f, new Color(_palette.ShieldColor, 0.09f));
            float baseAngle = ReducedMotion ? 0f : (float)_animTime * 2.2f;
            int segs = 6;
            float span = Mathf.Tau / segs * 0.60f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = baseAngle + i * (Mathf.Tau / segs);
                DrawArc(center, r * 1.38f, a0, a0 + span, 8, new Color(_palette.ShieldColor, 0.32f), 5.0f);
                DrawArc(center, r * 1.38f, a0, a0 + span, 8, _palette.ShieldColor, 2.0f);
            }
        }

        DrawArticulatedMech(center, r, p.AimDir, p.AnimPhase, hull, trim, isPlayer: true, isGhost: false);
    }

    private void DrawEnemies(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var e in _session.Enemies)
        {
            var c = ToScreen(e.Position);
            float r = (float)e.Radius * cell;

            if (e.IsStunned)
            {
                DrawArc(c, r * 1.28f, 0, Mathf.Tau, 18, new Color(_palette.SecondaryAccent, 0.32f), 5f);
                DrawArc(c, r * 1.28f, 0, Mathf.Tau, 18, _palette.SecondaryAccent, 2f);
            }

            switch (e.Kind)
            {
                case EnemyKind.Scout:
                    DrawScout(c, r, e.Facing, e.AnimPhase);
                    break;
                case EnemyKind.Trooper:
                    DrawArticulatedMech(c, r, e.Facing, e.AnimPhase, _palette.EnemyTrooper, _palette.Warning, isPlayer: false, isGhost: false);
                    break;
                case EnemyKind.Heavy:
                    DrawHeavy(c, r, e.Facing, e.AnimPhase);
                    break;
                case EnemyKind.Sniper:
                    DrawSniper(c, r, e.Facing, e.IsTelegraphing, e.TelegraphTimer, e.TelegraphDuration);
                    break;
                case EnemyKind.EmpDrone:
                    DrawEmpDrone(c, r, e.AnimPhase);
                    break;
                case EnemyKind.SectorBoss:
                    DrawSectorBoss(c, r, e);
                    break;
            }

            // Barra de HP estilizada si ha recibido daño o es jefe
            if (e.Hp < e.MaxHp || e.IsBoss)
            {
                float bw = r * (e.IsBoss ? 2.45f : 1.75f);
                float bh = e.IsBoss ? 7f : 4.5f;
                var barRect = new Rect2(c.X - bw * 0.5f, c.Y - r - bh - 6f, bw, bh);
                DrawRect(barRect.Grow(1f), new Color(0f, 0f, 0f, 0.80f), filled: true);
                float ratio = Math.Clamp((float)e.Hp / Math.Max(1, e.MaxHp), 0f, 1f);
                var barCol = e.IsBoss ? _palette.EnemyBoss : _palette.Danger;
                DrawRect(new Rect2(barRect.Position, new GodotVec2(bw * ratio, bh)), barCol, filled: true);
                DrawRect(new Rect2(barRect.Position, new GodotVec2(bw * ratio, bh * 0.4f)), barCol.Lightened(0.28f), filled: true);
                DrawRect(barRect, new Color(Colors.White, 0.25f), filled: false, width: 1f);
            }
        }
    }

    private void DrawArticulatedMech(GodotVec2 c, float r, Vec2 aim, double animPhase, Color hull, Color trim, bool isPlayer, bool isGhost)
    {
        float swing = ReducedMotion || isGhost ? 0f : MathF.Sin((float)animPhase) * r * 0.26f;

        // Piernas articuladas con rodilleras y sombra
        var legDark = hull.Darkened(0.36f);
        var legMid = hull.Darkened(0.18f);
        var legL = new Rect2(c.X - r * 0.62f, c.Y + r * 0.20f + swing, r * 0.36f, r * 0.60f);
        var legR = new Rect2(c.X + r * 0.26f, c.Y + r * 0.20f - swing, r * 0.36f, r * 0.60f);
        DrawRect(legL, legDark, filled: true);
        DrawRect(legR, legDark, filled: true);
        DrawRect(new Rect2(legL.Position.X, legL.Position.Y, legL.Size.X, legL.Size.Y * 0.48f), legMid, filled: true);
        DrawRect(new Rect2(legR.Position.X, legR.Position.Y, legR.Size.X, legR.Size.Y * 0.48f), legMid, filled: true);

        // Hombreras y brazos blindados
        var armL = new Rect2(c.X - r * 0.98f, c.Y - r * 0.32f - swing * 0.5f, r * 0.34f, r * 0.68f);
        var armR = new Rect2(c.X + r * 0.64f, c.Y - r * 0.32f + swing * 0.5f, r * 0.34f, r * 0.68f);
        DrawRect(armL, hull.Darkened(0.24f), filled: true);
        DrawRect(armR, hull.Darkened(0.24f), filled: true);
        DrawRect(new Rect2(armL.Position.X, armL.Position.Y, armL.Size.X, r * 0.26f), hull.Lightened(0.12f), filled: true);
        DrawRect(new Rect2(armR.Position.X, armR.Position.Y, armR.Size.X, r * 0.26f), hull.Lightened(0.12f), filled: true);

        // Torso sombreado 2.5D
        var torso = new Rect2(c.X - r * 0.64f, c.Y - r * 0.58f, r * 1.28f, r * 1.06f);
        DrawRect(torso, hull.Darkened(0.22f), filled: true);
        DrawRect(new Rect2(torso.Position.X, torso.Position.Y, torso.Size.X, torso.Size.Y * 0.72f), hull, filled: true);
        DrawRect(new Rect2(torso.Position.X, torso.Position.Y, torso.Size.X, torso.Size.Y * 0.26f), hull.Lightened(0.22f), filled: true);
        DrawRect(torso, trim, filled: false, width: isPlayer ? 2.0f : 1.5f);

        if (!isGhost)
        {
            // Reactor pectoral tenue
            var chestCol = isPlayer ? _palette.SecondaryAccent : _palette.Warning;
            DrawCircle(new GodotVec2(c.X, c.Y + r * 0.14f), r * 0.18f, new Color(chestCol, 0.35f));
            DrawCircle(new GodotVec2(c.X, c.Y + r * 0.14f), r * 0.09f, chestCol);
        }

        // Cabeza abovedada con brillo especular + visor brillante
        var headPos = new GodotVec2(c.X, c.Y - r * 0.42f);
        DrawCircle(headPos, r * 0.44f, hull.Darkened(0.15f));
        DrawCircle(headPos + new GodotVec2(-r * 0.06f, -r * 0.06f), r * 0.36f, hull.Lightened(0.14f));
        if (!isGhost)
        {
            DrawCircle(headPos + new GodotVec2(-r * 0.15f, -r * 0.18f), r * 0.11f, new Color(Colors.White, 0.35f));
        }

        var visorGlow = isPlayer ? _palette.SecondaryAccent : _palette.Warning;
        var visorRect = new Rect2(c.X - r * 0.29f, c.Y - r * 0.54f, r * 0.58f, r * 0.19f);
        DrawRect(visorRect.Grow(1.5f), new Color(visorGlow, isGhost ? 0.25f : 0.42f), filled: true);
        DrawRect(visorRect, _palette.Background, filled: true);
        DrawRect(visorRect.Grow(-1f), isPlayer ? visorGlow.Lightened(0.35f) : _palette.Warning, filled: true);

        // Cañón sombreado orientado hacia el objetivo
        var gunDir = SafeNorm(aim, new GodotVec2(1, 0));
        var muzzleStart = c + gunDir * (r * 0.25f);
        var muzzleEnd = c + gunDir * (r * 1.38f);
        DrawLine(muzzleStart, muzzleEnd, _palette.WallFill.Darkened(0.35f), MathF.Max(4.5f, r * 0.34f));
        DrawLine(muzzleStart, muzzleEnd, trim, MathF.Max(2.2f, r * 0.16f));
        if (!isGhost)
        {
            var tipGlow = isPlayer ? _palette.PrimaryAccent : _palette.Warning;
            DrawCircle(muzzleEnd, MathF.Max(2.2f, r * 0.16f), new Color(tipGlow, 0.40f));
            DrawCircle(muzzleEnd, MathF.Max(1.1f, r * 0.08f), Colors.White);
        }
    }

    private void DrawScout(GodotVec2 c, float r, Vec2 facing, double animPhase)
    {
        var dir = SafeNorm(facing, new GodotVec2(1, 0));
        var perp = new GodotVec2(-dir.Y, dir.X);
        float bob = ReducedMotion ? 0f : MathF.Sin((float)animPhase * 1.4f) * r * 0.12f;

        var nose = c + dir * (r * 1.25f + bob);
        var wingL = c - dir * (r * 0.72f) + perp * (r * 0.98f);
        var tail = c - dir * (r * 0.38f);
        var wingR = c - dir * (r * 0.72f) - perp * (r * 0.98f);
        var ridge = c + dir * (r * 0.15f);

        // Brillo de propulsores traseros
        var thrL = c - dir * (r * 0.62f) + perp * (r * 0.42f);
        var thrR = c - dir * (r * 0.62f) - perp * (r * 0.42f);
        DrawCircle(thrL, r * 0.24f, new Color(_palette.EnemyScout, 0.38f));
        DrawCircle(thrR, r * 0.24f, new Color(_palette.EnemyScout, 0.38f));

        // Facetas sombreadas izquierda/derecha
        DrawColoredPolygon(new[] { nose, wingL, tail, ridge }, _palette.EnemyScout.Lightened(0.18f));
        DrawColoredPolygon(new[] { nose, ridge, tail, wingR }, _palette.EnemyScout.Darkened(0.24f));
        DrawPolyline(new[] { nose, wingL, tail, wingR, nose }, _palette.EnemyScout.Lightened(0.35f), 1.5f);

        // Ojo sensor brillante
        var eye = c + dir * (r * 0.34f);
        DrawCircle(eye, r * 0.34f, new Color(_palette.Warning, 0.32f));
        DrawCircle(eye, r * 0.20f, _palette.Warning);
        DrawCircle(eye, r * 0.09f, Colors.White);
    }

    private void DrawHeavy(GodotVec2 c, float r, Vec2 facing, double animPhase)
    {
        float treadOffset = ReducedMotion ? 0f : MathF.Sin((float)animPhase * 2f) * r * 0.08f;

        // Orugas blindadas con eslabones animados
        var treadBg = _palette.WallFill.Darkened(0.50f);
        var treadL = new Rect2(c.X - r * 1.08f, c.Y - r * 0.80f, r * 0.42f, r * 1.60f);
        var treadR = new Rect2(c.X + r * 0.66f, c.Y - r * 0.80f, r * 0.42f, r * 1.60f);
        DrawRect(treadL, treadBg, filled: true);
        DrawRect(treadR, treadBg, filled: true);
        for (int i = 0; i < 5; i++)
        {
            float ly = treadL.Position.Y + ((i / 5f + (treadOffset / r) * 0.5f + 1f) % 1f) * treadL.Size.Y;
            DrawLine(new GodotVec2(treadL.Position.X + 2, ly), new GodotVec2(treadL.End.X - 2, ly), _palette.WallBorder.Darkened(0.35f), 1.6f);
            float ry = treadR.Position.Y + ((i / 5f - (treadOffset / r) * 0.5f + 1f) % 1f) * treadR.Size.Y;
            DrawLine(new GodotVec2(treadR.Position.X + 2, ry), new GodotVec2(treadR.End.X - 2, ry), _palette.WallBorder.Darkened(0.35f), 1.6f);
        }
        DrawRect(treadL, _palette.WallFill.Lightened(0.15f), filled: false, width: 1.4f);
        DrawRect(treadR, _palette.WallFill.Lightened(0.15f), filled: false, width: 1.4f);

        // Chasis blindado 2.5D
        var body = new Rect2(c.X - r * 0.74f, c.Y - r * 0.72f, r * 1.48f, r * 1.44f);
        DrawRect(body, _palette.EnemyHeavy.Darkened(0.30f), filled: true);
        DrawRect(new Rect2(body.Position.X, body.Position.Y, body.Size.X, body.Size.Y * 0.76f), _palette.EnemyHeavy, filled: true);
        DrawRect(new Rect2(body.Position.X, body.Position.Y, body.Size.X, body.Size.Y * 0.24f), _palette.EnemyHeavy.Lightened(0.20f), filled: true);
        DrawRect(body, _palette.Warning, filled: false, width: 2.0f);

        // Torreta octogonal central y cañones gemelos
        DrawCircle(c, r * 0.48f, _palette.EnemyHeavy.Darkened(0.22f));
        DrawCircle(c + new GodotVec2(-r * 0.05f, -r * 0.05f), r * 0.40f, _palette.EnemyHeavy.Lightened(0.15f));
        DrawArc(c, r * 0.46f, 0, Mathf.Tau, 16, _palette.Warning, 1.5f);

        var dir = SafeNorm(facing, new GodotVec2(1, 0));
        var perp = new GodotVec2(-dir.Y, dir.X);
        foreach (float side in new[] { -0.24f, 0.24f })
        {
            var baseP = c + perp * (r * side);
            var tipP = baseP + dir * (r * 1.32f);
            DrawLine(baseP, tipP, _palette.Background, MathF.Max(5.2f, r * 0.24f));
            DrawLine(baseP, tipP, _palette.TextPrimary, MathF.Max(2.6f, r * 0.12f));
            DrawCircle(tipP, MathF.Max(2.0f, r * 0.11f), _palette.Warning);
        }

        // Visor de cabina blindada
        var visor = c + dir * (r * 0.28f);
        DrawCircle(visor, r * 0.13f, _palette.Warning);
    }

    private void DrawSniper(GodotVec2 c, float r, Vec2 facing, bool telegraphing, double telTimer, double telDur)
    {
        var dir = SafeNorm(facing, new GodotVec2(1, 0));
        var perp = new GodotVec2(-dir.Y, dir.X);

        // Soportes estabilizadores
        var padA = c - dir * (r * 0.65f) + perp * (r * 0.80f);
        var padB = c - dir * (r * 0.65f) - perp * (r * 0.80f);
        DrawLine(c, padA, _palette.WallFill.Lightened(0.08f), r * 0.24f);
        DrawLine(c, padB, _palette.WallFill.Lightened(0.08f), r * 0.24f);

        // Cuerpo anguloso sombreado
        var body = new[]
        {
            c + dir * (r * 0.85f),
            c + dir * (r * 0.25f) + perp * (r * 0.62f),
            c - dir * (r * 0.72f) + perp * (r * 0.44f),
            c - dir * (r * 0.72f) - perp * (r * 0.44f),
            c + dir * (r * 0.25f) - perp * (r * 0.62f)
        };
        DrawColoredPolygon(body, _palette.EnemySniper);
        DrawColoredPolygon(new[] { body[0], body[1], body[2], c }, _palette.EnemySniper.Lightened(0.18f));
        DrawPolyline(new[] { body[0], body[1], body[2], body[3], body[4], body[0] }, _palette.EnemySniper.Lightened(0.42f), 1.6f);

        // Cañón de riel largo con bobinas
        var muzzle = c + dir * (r * 1.75f);
        DrawLine(c, muzzle, _palette.Background, MathF.Max(4.6f, r * 0.26f));
        DrawLine(c, muzzle, _palette.TextPrimary, MathF.Max(2.2f, r * 0.12f));
        var coilPos = c + dir * (r * 1.15f);
        DrawCircle(coilPos, r * 0.18f, new Color(_palette.EnemySniper, 0.55f));

        // Lente de carga brillante
        float charge = telegraphing
            ? Math.Clamp(1.0f - (float)(telTimer / Math.Max(0.01, telDur)), 0f, 1f)
            : 0.25f;
        float lensHalo = r * (0.40f + charge * 0.36f);
        DrawCircle(c, r * 0.36f, _palette.Background);
        DrawCircle(c, lensHalo, new Color(_palette.EnemySniper, 0.28f + charge * 0.35f));
        DrawCircle(c, r * 0.20f, _palette.EnemySniper.Lightened(0.35f + charge * 0.3f));
        DrawCircle(c, r * 0.10f, Colors.White);

        if (telegraphing)
        {
            DrawCircle(muzzle, r * (0.28f + charge * 0.24f), new Color(_palette.EnemySniper, 0.45f + charge * 0.35f));
            DrawCircle(muzzle, r * 0.13f, Colors.White);
        }
    }

    private void DrawEmpDrone(GodotVec2 c, float r, double animPhase)
    {
        float spin = ReducedMotion ? 0f : (float)_animTime * 4.5f + (float)animPhase * 0.25f;
        float pulse = ReducedMotion ? 0.7f : (0.55f + 0.45f * MathF.Sin((float)_animTime * 10f));

        // Halo eléctrico exterior
        DrawCircle(c, r * (1.28f + 0.12f * pulse), new Color(_palette.EnemyEmp, 0.12f + 0.10f * pulse));
        DrawCircle(c, r * 0.96f, new Color(_palette.EnemyEmp, 0.18f));

        // Esfera interior sombreada
        DrawCircle(c, r * 0.68f, _palette.EnemyEmp.Darkened(0.42f));
        DrawCircle(c + new GodotVec2(-r * 0.08f, -r * 0.08f), r * 0.56f, _palette.EnemyEmp.Darkened(0.12f));

        // 3 arcos rotores giratorios con puntas energizadas
        for (int i = 0; i < 3; i++)
        {
            float a0 = spin + i * (MathF.Tau / 3f);
            float a1 = a0 + MathF.PI * 0.42f;
            DrawArc(c, r * 0.96f, a0, a1, 8, new Color(_palette.EnemyEmp, 0.38f), 5.0f);
            DrawArc(c, r * 0.96f, a0, a1, 8, _palette.EnemyEmp.Lightened(0.25f), 2.3f);
            var tip = c + new GodotVec2(MathF.Cos(a1), MathF.Sin(a1)) * (r * 0.96f);
            DrawCircle(tip, r * 0.12f, Colors.White);
        }

        // Núcleo de pulso brillante
        DrawCircle(c, r * 0.36f, new Color(_palette.EnemyEmp, 0.50f));
        DrawCircle(c, r * 0.24f, Colors.White);
    }

    private void DrawSectorBoss(GodotVec2 c, float r, Enemy boss)
    {
        float pulse = ReducedMotion ? 0.72f : (0.52f + 0.48f * MathF.Sin((float)_animTime * 6.5f));
        var outerPts = new GodotVec2[8];
        var innerPts = new GodotVec2[8];
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8f) + Mathf.Pi / 8f;
            var dir = new GodotVec2(MathF.Cos(a), MathF.Sin(a));
            outerPts[i] = c + dir * r;
            innerPts[i] = c + dir * (r * 0.72f);
        }

        // Halo de amenaza tenue
        DrawCircle(c, r * 1.18f, new Color(_palette.EnemyBoss, 0.10f + 0.08f * pulse));

        // Chasis octogonal sombreado por facetas
        DrawColoredPolygon(outerPts, _palette.EnemyBoss.Darkened(0.28f));
        for (int i = 0; i < 8; i++)
        {
            int next = (i + 1) % 8;
            float facetAngle = (i + 0.5f) * (MathF.Tau / 8f) + Mathf.Pi / 8f;
            float light = MathF.Cos(facetAngle + MathF.PI * 0.75f); // Luz arriba-izquierda
            var facetCol = light > 0f
                ? _palette.EnemyBoss.Lightened(0.16f * light)
                : _palette.EnemyBoss.Darkened(0.24f * -light);
            DrawColoredPolygon(new[] { c, outerPts[i], outerPts[next] }, facetCol);
        }

        DrawPolyline(outerPts, _palette.Warning, 2.8f);
        DrawLine(outerPts[7], outerPts[0], _palette.Warning, 2.8f);

        // Plataforma interior elevada
        DrawColoredPolygon(innerPts, _palette.WallFill.Darkened(0.28f));
        DrawPolyline(innerPts, _palette.EnemyBoss.Lightened(0.28f), 1.8f);
        DrawLine(innerPts[7], innerPts[0], _palette.EnemyBoss.Lightened(0.28f), 1.8f);

        // Torretas orbitales destructibles sombreadas
        if (boss.TurretsActive)
        {
            var tDir = new GodotVec2(MathF.Cos((float)boss.TurretAngle), MathF.Sin((float)boss.TurretAngle));
            for (int s = -1; s <= 1; s += 2)
            {
                var tp = c + tDir * (r * 0.92f * s);
                DrawLine(c + tDir * (r * 0.52f * s), tp, _palette.WallFill, r * 0.20f);
                DrawCircle(tp + new GodotVec2(r * 0.05f, r * 0.08f), r * 0.28f, new Color(0, 0, 0, 0.45f));
                DrawCircle(tp, r * 0.29f, _palette.EnemyBoss.Darkened(0.25f));
                DrawCircle(tp + new GodotVec2(-r * 0.04f, -r * 0.04f), r * 0.23f, _palette.Warning);
                DrawCircle(tp, r * 0.11f, Colors.White);
            }
        }

        // Núcleo de turbina giratorio resplandeciente
        float coreR = r * (0.38f + 0.06f * pulse);
        DrawCircle(c, coreR * 1.48f, new Color(_palette.Warning, 0.22f + 0.16f * pulse));
        DrawCircle(c, coreR * 1.05f, _palette.Background);

        float bladeBase = ReducedMotion ? 0f : (float)_animTime * 3.8f;
        for (int i = 0; i < 6; i++)
        {
            float ba = bladeBase + i * (MathF.Tau / 6f);
            var bDir = new GodotVec2(MathF.Cos(ba), MathF.Sin(ba));
            DrawLine(c, c + bDir * (coreR * 0.95f), new Color(_palette.EnemyBoss.Lightened(0.35f), 0.92f), MathF.Max(2.2f, r * 0.08f));
        }
        DrawCircle(c, coreR * 0.62f, new Color(_palette.Warning, 0.85f));
        DrawCircle(c, coreR * 0.34f, Colors.White);
    }

    private void DrawBullets(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var b in _session.Bullets)
        {
            var c = ToScreen(b.Position);
            float r = MathF.Max(3f, (float)b.Radius * cell);
            var dir = SafeNorm(b.Velocity, new GodotVec2(1, 0));

            if (b.Weapon == WeaponKind.LaserPerforante && b.FromPlayer)
            {
                var tail = c - dir * (cell * 0.72f);
                var head = c + dir * (cell * 0.36f);
                DrawLine(tail, head, new Color(_palette.PrimaryAccent, 0.24f), r * 3.4f);
                DrawLine(tail, head, new Color(_palette.PrimaryAccent, 0.85f), r * 1.55f);
                DrawLine(c - dir * (cell * 0.56f), head - dir * (cell * 0.06f), Colors.White, MathF.Max(1.6f, r * 0.62f));
                DrawCircle(head, r * 1.25f, new Color(_palette.PrimaryAccent, 0.40f));
                DrawCircle(head, r * 0.55f, Colors.White);
            }
            else
            {
                var col = b.FromPlayer
                    ? _palette.BulletPlayer
                    : (b.Weapon == WeaponKind.PulsoEmp ? _palette.EnemyEmp : _palette.BulletEnemy);

                // Estela corta de plasma + halo de bloom en capas
                var trailStart = c - dir * (r * 2.2f);
                DrawLine(trailStart, c, new Color(col, 0.28f), r * 1.65f);
                DrawCircle(c, r * 2.15f, new Color(col, 0.16f));
                DrawCircle(c, r * 1.38f, new Color(col, 0.42f));
                DrawCircle(c, r * 0.96f, col);
                DrawCircle(c, r * 0.46f, Colors.White);
            }
        }
    }

    private void DrawExplosions(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var ex in _session.Explosions)
        {
            var c = ToScreen(ex.Position);
            float t = (float)ex.Progress;
            float maxR = (float)ex.MaxRadius * cell;
            float alpha = 1.0f - t;
            Color col = ex.IsEmp
                ? _palette.SecondaryAccent
                : (ex.ColorHint == "cyan" ? _palette.PrimaryAccent : (ex.ColorHint == "yellow" ? _palette.Warning : _palette.EnemyHeavy));

            float ringR = maxR * (0.22f + 0.78f * t);
            if (ex.IsEmp)
            {
                // Onda expansiva EMP en capas con halo de bloom
                DrawArc(c, ringR, 0, Mathf.Tau, 32, new Color(col, alpha * 0.26f), 11f * alpha + 3f);
                DrawArc(c, ringR, 0, Mathf.Tau, 32, new Color(col, alpha * 0.90f), 3.6f);
                DrawArc(c, ringR * 0.80f, 0, Mathf.Tau, 28, new Color(Colors.White, alpha * 0.55f), 1.6f);
                if (!ReducedMotion && t < 0.45f)
                {
                    DrawCircle(c, ringR * 0.65f, new Color(col, (1f - t / 0.45f) * 0.16f));
                }
            }
            else
            {
                DrawArc(c, ringR, 0, Mathf.Tau, 24, new Color(col, alpha * 0.30f), 6.5f);
                DrawArc(c, ringR, 0, Mathf.Tau, 24, new Color(col, alpha * 0.92f), 2.2f);
                DrawCircle(c, maxR * 0.52f * (1f - t), new Color(col, alpha * 0.45f));
                if (t < 0.35f)
                {
                    float flash = 1f - t / 0.35f;
                    DrawCircle(c, maxR * 0.28f * flash, new Color(Colors.White, flash * 0.75f));
                }

                // Chispas calientes deterministas (si no hay ReducedMotion)
                if (!ReducedMotion)
                {
                    int seed = ((int)(ex.Position.X * 100) * 73856093) ^ ((int)(ex.Position.Y * 100) * 19349663);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = ((seed + i * 97) & 0x3FF) / 1024f * MathF.Tau;
                        float dist = maxR * (0.35f + t * (0.55f + (i % 3) * 0.18f));
                        var sp = c + new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * dist;
                        DrawCircle(sp, MathF.Max(1.2f, cell * 0.05f * alpha), new Color(_palette.Warning, alpha * 0.85f));
                    }
                }
            }
        }
    }

    private void DrawReticle(GodotVec2 pos, float r)
    {
        var col = new Color(_palette.PrimaryAccent, 0.88f);
        DrawArc(pos, r, 0, Mathf.Tau, 20, new Color(col, 0.24f), 4.0f);
        DrawArc(pos, r, 0, Mathf.Tau, 20, col, 1.5f);
        DrawCircle(pos, 2.2f, Colors.White);
        DrawLine(pos + new GodotVec2(-r * 1.45f, 0), pos + new GodotVec2(-r * 0.48f, 0), col, 1.6f);
        DrawLine(pos + new GodotVec2(r * 0.48f, 0), pos + new GodotVec2(r * 1.45f, 0), col, 1.6f);
        DrawLine(pos + new GodotVec2(0, -r * 1.45f), pos + new GodotVec2(0, -r * 0.48f), col, 1.6f);
        DrawLine(pos + new GodotVec2(0, r * 0.48f), pos + new GodotVec2(0, r * 1.45f), col, 1.6f);
    }
}
