using System;
using System.Collections.Generic;
using Godot;
using PacMan.Simulation;
using GodotVec2 = Godot.Vector2;

namespace PacMan.GodotUi;

/// <summary>
/// Lienzo 2.5D procedural de Pac-Man con fondo arcade en caché (ImageTexture),
/// paredes neón con doble bisel y esquinas redondeadas, halos pulsantes,
/// Pac-Man sombreado, fantasmas esculpidos con falda animada y partículas burst.
/// </summary>
public partial class MazeCanvas : Control
{
    private struct BurstParticle
    {
        public GodotVec2 Pos;
        public GodotVec2 Vel;
        public float Life;
        public float MaxLife;
        public float Radius;
        public Color Color;
    }

    private struct TrailNode
    {
        public GodotVec2 GridPos;
        public float Alpha;
    }

    private readonly List<BurstParticle> _particles = [];
    private readonly List<TrailNode> _pacTrail = [];
    private readonly Random _fxRng = new(1980);

    private PacManSession? _session;
    private PacManPalette _palette = GameTheme.ArcadeClassic1980;
    private ImageTexture? _backdropTexture;
    private PacManPaletteId _cachedPaletteId = (PacManPaletteId)(-1);
    private int _cachedTexW;
    private int _cachedTexH;

    private bool _reducedMotion;
    private bool _showAiTargets;
    private double _animTime;
    private double _trailAccum;
    private int _lastGhostsEaten;
    private int _lastFruitsEaten;
    private int _lastEnergizersRemaining = -1;
    private float _lastOriginX;
    private float _lastOriginY;
    private float _lastCellSize = 20f;
    private GodotVec2 _lastFruitScreenPos;
    private bool _hadFruit;

    public bool ShowAiTargets
    {
        get => _showAiTargets;
        set
        {
            _showAiTargets = value;
            QueueRedraw();
        }
    }

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            if (value)
            {
                _particles.Clear();
                _pacTrail.Clear();
            }
            QueueRedraw();
        }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    public override void _ExitTree()
    {
        DisposeBackdropTexture();
    }

    private void DisposeBackdropTexture()
    {
        if (_backdropTexture != null)
        {
            _backdropTexture.Dispose();
            _backdropTexture = null;
        }
    }

    public void BindSession(PacManSession session)
    {
        _session = session;
        _particles.Clear();
        _pacTrail.Clear();
        _lastGhostsEaten = session.GhostsEatenTotal;
        _lastFruitsEaten = session.FruitsEatenTotal;
        _lastEnergizersRemaining = session.Maze.RemainingEnergizers;
        _hadFruit = session.ActiveFruit != null;
        QueueRedraw();
    }

    public void ApplyPalette(PacManPalette palette)
    {
        _palette = palette;
        _cachedPaletteId = (PacManPaletteId)(-1);
        QueueRedraw();
    }

    private void EnsureBackdropTexture(int width, int height)
    {
        int w = Math.Clamp(width, 64, 1024);
        int h = Math.Clamp(height, 64, 1024);
        // Quantize to reduce frequent regeneration during live resize.
        w = ((w + 31) / 32) * 32;
        h = ((h + 31) / 32) * 32;

        if (_backdropTexture != null &&
            _cachedPaletteId == _palette.Id &&
            _cachedTexW == w &&
            _cachedTexH == h)
        {
            return;
        }

        DisposeBackdropTexture();
        _cachedPaletteId = _palette.Id;
        _cachedTexW = w;
        _cachedTexH = h;

        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

        if (_palette.Id == PacManPaletteId.HighContrast)
        {
            img.Fill(_palette.MazeBg);
            _backdropTexture = ImageTexture.CreateFromImage(img);
            return;
        }

        Color bgBase = _palette.MazeBg;
        Color accentTint = _palette.WallStroke;
        float invW = 1.0f / Math.Max(1, w - 1);
        float invH = 1.0f / Math.Max(1, h - 1);

        for (int y = 0; y < h; y++)
        {
            float ny = (y * invH) * 2.0f - 1.0f;
            bool scanline = (y % 4) == 0;
            bool gridY = (y % 32) == 0;

            for (int x = 0; x < w; x++)
            {
                float nx = (x * invW) * 2.0f - 1.0f;
                float dist2 = nx * nx + ny * ny;
                float vignette = Math.Clamp(1.0f - dist2 * 0.28f, 0.55f, 1.0f);

                // Subtle deterministic micro-grain.
                uint hash = (uint)(x * 73856093 ^ y * 19349663);
                float grain = ((hash & 0xFF) / 255.0f - 0.5f) * 0.018f;

                bool gridX = (x % 32) == 0;
                float gridBoost = (gridX || gridY) ? 0.045f : 0.0f;
                float centerLift = Math.Clamp(1.0f - MathF.Sqrt(dist2) * 0.65f, 0.0f, 1.0f) * 0.055f;

                float r = bgBase.R * vignette + accentTint.R * (gridBoost + centerLift) + grain;
                float g = bgBase.G * vignette + accentTint.G * (gridBoost + centerLift) + grain;
                float b = bgBase.B * vignette + accentTint.B * (gridBoost + centerLift) + grain;

                if (scanline)
                {
                    r *= 0.88f;
                    g *= 0.88f;
                    b *= 0.88f;
                }

                img.SetPixel(x, y, new Color(
                    Math.Clamp(r, 0f, 1f),
                    Math.Clamp(g, 0f, 1f),
                    Math.Clamp(b, 0f, 1f),
                    1.0f));
            }
        }

        _backdropTexture = ImageTexture.CreateFromImage(img);
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        _animTime += delta;

        if (_session != null)
        {
            if (!_reducedMotion)
            {
                TrackBurstTriggers();
                UpdateTrail(dt);
            }
            else
            {
                SyncCountersOnly();
            }
        }

        UpdateParticles(dt);
        QueueRedraw();
    }

    private void SyncCountersOnly()
    {
        if (_session == null) return;
        _lastGhostsEaten = _session.GhostsEatenTotal;
        _lastFruitsEaten = _session.FruitsEatenTotal;
        _lastEnergizersRemaining = _session.Maze.RemainingEnergizers;
        _hadFruit = _session.ActiveFruit != null;
    }

    private void TrackBurstTriggers()
    {
        if (_session == null) return;

        var playerScreen = new GodotVec2(
            _lastOriginX + ((float)_session.Player.VisualX + 0.5f) * _lastCellSize,
            _lastOriginY + ((float)_session.Player.VisualY + 0.5f) * _lastCellSize);

        if (_session.GhostsEatenTotal > _lastGhostsEaten)
        {
            _lastGhostsEaten = _session.GhostsEatenTotal;
            SpawnBurst(playerScreen, _palette.Accent, 18, _lastCellSize * 6.5f);
            SpawnBurst(playerScreen, Colors.White, 8, _lastCellSize * 4.0f);
        }
        else if (_session.GhostsEatenTotal < _lastGhostsEaten)
        {
            _lastGhostsEaten = _session.GhostsEatenTotal;
        }

        if (_session.FruitsEatenTotal > _lastFruitsEaten)
        {
            _lastFruitsEaten = _session.FruitsEatenTotal;
            var pos = _hadFruit ? _lastFruitScreenPos : playerScreen;
            SpawnBurst(pos, _palette.FruitColor, 16, _lastCellSize * 5.8f);
            SpawnBurst(pos, _palette.Primary, 8, _lastCellSize * 3.8f);
        }
        else if (_session.FruitsEatenTotal < _lastFruitsEaten)
        {
            _lastFruitsEaten = _session.FruitsEatenTotal;
        }

        if (_session.Maze.RemainingEnergizers < _lastEnergizersRemaining && _lastEnergizersRemaining >= 0)
        {
            SpawnBurst(playerScreen, _palette.EnergizerColor, 14, _lastCellSize * 4.8f);
        }
        _lastEnergizersRemaining = _session.Maze.RemainingEnergizers;

        if (_session.ActiveFruit != null)
        {
            _hadFruit = true;
            _lastFruitScreenPos = new GodotVec2(
                _lastOriginX + (_session.ActiveFruit.Position.Col + 0.5f) * _lastCellSize,
                _lastOriginY + (_session.ActiveFruit.Position.Row + 0.5f) * _lastCellSize);
        }
        else
        {
            _hadFruit = false;
        }
    }

    private void SpawnBurst(GodotVec2 origin, Color color, int count, float maxSpeed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (float)(_fxRng.NextDouble() * Math.PI * 2.0);
            float speed = (0.30f + (float)_fxRng.NextDouble() * 0.70f) * maxSpeed;
            float maxLife = 0.25f + (float)_fxRng.NextDouble() * 0.30f;
            _particles.Add(new BurstParticle
            {
                Pos = origin,
                Vel = new GodotVec2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed),
                Life = maxLife,
                MaxLife = maxLife,
                Radius = Math.Max(1.8f, _lastCellSize * (0.09f + (float)_fxRng.NextDouble() * 0.11f)),
                Color = color
            });
        }

        if (_particles.Count > 140)
        {
            _particles.RemoveRange(0, _particles.Count - 140);
        }
    }

    private void UpdateTrail(float dt)
    {
        if (_session == null) return;

        for (int i = _pacTrail.Count - 1; i >= 0; i--)
        {
            var node = _pacTrail[i];
            node.Alpha -= dt * 3.8f;
            if (node.Alpha <= 0f)
            {
                _pacTrail.RemoveAt(i);
            }
            else
            {
                _pacTrail[i] = node;
            }
        }

        if (_session.Phase == SessionPhase.Playing && _session.Player.IsMoving)
        {
            _trailAccum += dt;
            if (_trailAccum >= 0.032)
            {
                _trailAccum = 0.0;
                _pacTrail.Add(new TrailNode
                {
                    GridPos = new GodotVec2((float)_session.Player.VisualX, (float)_session.Player.VisualY),
                    Alpha = _session.TurboMode ? 0.50f : 0.30f
                });
                if (_pacTrail.Count > 10)
                {
                    _pacTrail.RemoveAt(0);
                }
            }
        }
    }

    private void UpdateParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Pos += p.Vel * dt;
            p.Vel *= 0.92f;
            _particles[i] = p;
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);
        if (_session == null)
        {
            return;
        }

        var maze = _session.Maze.Definition;
        float margin = 12.0f;
        float availW = Math.Max(64.0f, Size.X - margin * 2.0f);
        float availH = Math.Max(64.0f, Size.Y - margin * 2.0f);

        float cellSize = Math.Min(availW / maze.Width, availH / maze.Height);
        float boardW = cellSize * maze.Width;
        float boardH = cellSize * maze.Height;
        var origin = new GodotVec2((Size.X - boardW) * 0.5f, (Size.Y - boardH) * 0.5f);

        _lastOriginX = origin.X;
        _lastOriginY = origin.Y;
        _lastCellSize = cellSize;

        // Marco biselado del tablero
        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        var outerFrame = new Rect2(origin.X - 6, origin.Y - 6, boardW + 12, boardH + 12);
        DrawRect(outerFrame, isHc ? _palette.Border : _palette.SurfaceElevated);
        DrawRect(new Rect2(origin.X - 3, origin.Y - 3, boardW + 6, boardH + 6), _palette.Border);

        // Fondo arcade procedural en caché
        EnsureBackdropTexture((int)boardW, (int)boardH);
        var boardRect = new Rect2(origin.X, origin.Y, boardW, boardH);
        if (_backdropTexture != null && !isHc)
        {
            DrawTextureRect(_backdropTexture, boardRect, tile: false);
        }
        else
        {
            DrawRect(boardRect, _palette.MazeBg);
        }

        // 1. Túneles, resplandor sutil en suelo junto a paredes y casa de fantasmas
        DrawSpecialFloorTiles(maze, origin, cellSize);

        // 2. Paredes neón 2.5D con doble bisel y esquinas redondeadas
        DrawWalls(maze, origin, cellSize);

        // 3. Bolas y energizers con halo pulsante
        DrawPellets(origin, cellSize);

        // 4. Fruta bonus
        if (_session.ActiveFruit != null)
        {
            DrawBonusFruit(_session.ActiveFruit, origin, cellSize);
        }

        // 5. Overlay opcional de objetivos de IA
        if (_showAiTargets)
        {
            DrawAiTargetOverlay(origin, cellSize);
        }

        // 6. Estela luminosa de Pac-Man
        if (!_reducedMotion)
        {
            DrawPacTrail(origin, cellSize);
        }

        // 7. Pac-Man sombreado
        DrawPacMan(_session.Player, origin, cellSize);

        // 8. Fantasmas esculpidos con falda animada y pupilas direccionales
        foreach (var ghost in _session.Ghosts)
        {
            DrawGhost(ghost, origin, cellSize);
        }

        // 9. Partículas de explosión al comer fantasmas/frutas/energizers
        DrawParticles();

        // 10. Popups flotantes de puntuación
        DrawScorePopups(origin, cellSize);

        // 11. Banner de estado en pantalla
        DrawPhaseBanner(maze, origin, cellSize);
    }

    private void DrawSpecialFloorTiles(MazeDefinition maze, GodotVec2 origin, float cell)
    {
        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        Color floorGlow = _palette.WallGlow;
        floorGlow.A = isHc ? 0.0f : 0.085f;

        for (int r = 0; r < maze.Height; r++)
        {
            for (int c = 0; c < maze.Width; c++)
            {
                var tile = maze.Tiles[c, r];
                var rect = new Rect2(origin.X + c * cell, origin.Y + r * cell, cell, cell);
                if (tile == TileKind.Tunnel)
                {
                    DrawRect(rect, _palette.TunnelTint);
                }
                else if (tile == TileKind.GhostHouse)
                {
                    var houseTint = _palette.GhostDoor;
                    houseTint.A = isHc ? 0.06f : 0.09f;
                    DrawRect(rect, houseTint);
                }
                else if (tile == TileKind.GhostDoor)
                {
                    float h = Math.Max(3.0f, cell * 0.24f);
                    float y = rect.Position.Y + (cell - h) * 0.5f;
                    if (!isHc)
                    {
                        var doorGlow = _palette.GhostDoor;
                        doorGlow.A = 0.28f;
                        DrawRect(new Rect2(rect.Position.X, y - 2.0f, cell, h + 4.0f), doorGlow);
                    }
                    DrawRect(new Rect2(rect.Position.X, y, cell, h), _palette.GhostDoor);
                    if (!isHc)
                    {
                        DrawLine(
                            new GodotVec2(rect.Position.X, y + 1.0f),
                            new GodotVec2(rect.End.X, y + 1.0f),
                            Colors.White with { A = 0.55f },
                            Math.Max(1.0f, cell * 0.05f),
                            true);
                    }
                }
                else if (!isHc && tile != TileKind.Wall)
                {
                    bool adjWall =
                        (r > 0 && maze.Tiles[c, r - 1] == TileKind.Wall) ||
                        (r < maze.Height - 1 && maze.Tiles[c, r + 1] == TileKind.Wall) ||
                        (c > 0 && maze.Tiles[c - 1, r] == TileKind.Wall) ||
                        (c < maze.Width - 1 && maze.Tiles[c + 1, r] == TileKind.Wall);
                    if (adjWall)
                    {
                        DrawRect(rect, floorGlow);
                    }
                }
            }
        }
    }

    private void DrawWalls(MazeDefinition maze, GodotVec2 origin, float cell)
    {
        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        float pad = Math.Max(1.2f, cell * 0.14f);
        float strokeW = Math.Max(1.8f, cell * 0.105f);
        float innerCoreW = Math.Max(0.9f, strokeW * 0.42f);
        Color coreColor = isHc ? _palette.WallStroke : _palette.WallStroke.Lightened(0.55f);
        Color bevelTop = _palette.WallFill.Lightened(isHc ? 0.0f : 0.16f);
        Color bevelShadow = _palette.WallFill.Darkened(isHc ? 0.0f : 0.35f);
        Color shadowDrop = new Color(0f, 0f, 0f, isHc ? 0.0f : 0.38f);

        for (int r = 0; r < maze.Height; r++)
        {
            for (int c = 0; c < maze.Width; c++)
            {
                if (maze.Tiles[c, r] != TileKind.Wall)
                {
                    continue;
                }

                bool upWall = r == 0 || maze.Tiles[c, r - 1] == TileKind.Wall;
                bool downWall = r == maze.Height - 1 || maze.Tiles[c, r + 1] == TileKind.Wall;
                bool leftWall = c == 0 || maze.Tiles[c - 1, r] == TileKind.Wall;
                bool rightWall = c == maze.Width - 1 || maze.Tiles[c + 1, r] == TileKind.Wall;

                float x = origin.X + c * cell;
                float y = origin.Y + r * cell;
                float insetL = leftWall ? 0.0f : pad;
                float insetR = rightWall ? 0.0f : pad;
                float insetT = upWall ? 0.0f : pad;
                float insetB = downWall ? 0.0f : pad;

                var fillRect = new Rect2(
                    x + insetL,
                    y + insetT,
                    Math.Max(1.0f, cell - insetL - insetR),
                    Math.Max(1.0f, cell - insetT - insetB));

                float x0 = fillRect.Position.X;
                float y0 = fillRect.Position.Y;
                float x1 = x0 + fillRect.Size.X;
                float y1 = y0 + fillRect.Size.Y;

                // Sombra 2.5D inferior suave
                if (!isHc && !downWall)
                {
                    DrawRect(new Rect2(x0, y1, fillRect.Size.X, Math.Max(1.5f, pad * 0.72f)), shadowDrop);
                }

                // Cuerpo relleno + bisel interior superior/inferior
                DrawRect(fillRect, _palette.WallFill);
                if (!isHc)
                {
                    float bevelH = Math.Max(1.5f, fillRect.Size.Y * 0.24f);
                    if (!upWall)
                    {
                        DrawRect(new Rect2(x0, y0, fillRect.Size.X, bevelH), bevelTop);
                    }
                    if (!downWall)
                    {
                        DrawRect(new Rect2(x0, y1 - bevelH, fillRect.Size.X, bevelH), bevelShadow);
                    }
                }

                // Bordes neón de doble bisel (halo + trazo principal + núcleo brillante)
                void DrawBevelEdge(GodotVec2 a, GodotVec2 b)
                {
                    if (!isHc)
                    {
                        DrawLine(a, b, _palette.WallGlow, strokeW * 2.4f, true);
                    }
                    DrawLine(a, b, _palette.WallStroke, strokeW, true);
                    if (!isHc)
                    {
                        DrawLine(a, b, coreColor, innerCoreW, true);
                    }
                }

                if (!upWall) DrawBevelEdge(new GodotVec2(x0, y0), new GodotVec2(x1, y0));
                if (!downWall) DrawBevelEdge(new GodotVec2(x0, y1), new GodotVec2(x1, y1));
                if (!leftWall) DrawBevelEdge(new GodotVec2(x0, y0), new GodotVec2(x0, y1));
                if (!rightWall) DrawBevelEdge(new GodotVec2(x1, y0), new GodotVec2(x1, y1));

                // Uniones de esquina redondeadas para acabado arcade continuo
                float jr = strokeW * 0.56f;
                if (!upWall && !leftWall) DrawCircle(new GodotVec2(x0, y0), jr, _palette.WallStroke);
                if (!upWall && !rightWall) DrawCircle(new GodotVec2(x1, y0), jr, _palette.WallStroke);
                if (!downWall && !leftWall) DrawCircle(new GodotVec2(x0, y1), jr, _palette.WallStroke);
                if (!downWall && !rightWall) DrawCircle(new GodotVec2(x1, y1), jr, _palette.WallStroke);
            }
        }
    }

    private void DrawPellets(GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        var maze = _session.Maze;
        float dotRadius = Math.Max(2.0f, cell * 0.135f);
        float pulse = _reducedMotion ? 1.0f : 0.84f + 0.22f * MathF.Sin((float)_animTime * 6.5f);
        float energizerRadius = Math.Max(4.2f, cell * 0.30f) * pulse;

        for (int r = 0; r < maze.Definition.Height; r++)
        {
            for (int c = 0; c < maze.Definition.Width; c++)
            {
                var tile = maze.GetTile(c, r);
                if (tile != TileKind.Dot && tile != TileKind.Energizer)
                {
                    continue;
                }

                var center = new GodotVec2(origin.X + (c + 0.5f) * cell, origin.Y + (r + 0.5f) * cell);
                if (tile == TileKind.Dot)
                {
                    if (!isHc)
                    {
                        DrawCircle(center + new GodotVec2(0, dotRadius * 0.35f), dotRadius, new Color(0f, 0f, 0f, 0.35f));
                    }
                    DrawCircle(center, dotRadius, _palette.DotColor);
                    if (!isHc)
                    {
                        DrawCircle(center + new GodotVec2(-dotRadius * 0.28f, -dotRadius * 0.28f), dotRadius * 0.34f, Colors.White with { A = 0.72f });
                    }
                }
                else
                {
                    if (!isHc)
                    {
                        var outerHalo = _palette.EnergizerColor;
                        outerHalo.A = _reducedMotion ? 0.16f : 0.18f * pulse;
                        DrawCircle(center, energizerRadius * 2.0f, outerHalo);

                        var innerHalo = _palette.EnergizerColor;
                        innerHalo.A = _reducedMotion ? 0.30f : 0.34f * pulse;
                        DrawCircle(center, energizerRadius * 1.42f, innerHalo);
                    }
                    DrawCircle(center, energizerRadius, _palette.EnergizerColor);
                    if (!isHc)
                    {
                        DrawCircle(center + new GodotVec2(-energizerRadius * 0.28f, -energizerRadius * 0.28f), energizerRadius * 0.36f, Colors.White with { A = 0.85f });
                    }
                }
            }
        }
    }

    private void DrawBonusFruit(BonusFruit fruit, GodotVec2 origin, float cell)
    {
        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        var center = new GodotVec2(
            origin.X + (fruit.Position.Col + 0.5f) * cell,
            origin.Y + (fruit.Position.Row + 0.5f) * cell);
        float radius = cell * 0.36f;

        if (!isHc)
        {
            DrawCircle(center + new GodotVec2(0, radius * 0.45f), radius * 0.95f, new Color(0f, 0f, 0f, 0.40f));
            var halo = _palette.FruitColor;
            halo.A = _reducedMotion ? 0.24f : 0.25f + 0.16f * MathF.Sin((float)_animTime * 7.0f);
            DrawCircle(center, radius * 1.65f, halo);
        }

        DrawCircle(center, radius, _palette.FruitColor.Darkened(isHc ? 0.0f : 0.18f));
        DrawCircle(center + new GodotVec2(-radius * 0.08f, -radius * 0.08f), radius * 0.86f, _palette.FruitColor);
        DrawArc(center, radius, 0, Mathf.Tau, 20, _palette.TextPrimary, Math.Max(1.0f, cell * 0.06f), true);

        if (!isHc)
        {
            DrawCircle(center + new GodotVec2(-radius * 0.30f, -radius * 0.32f), radius * 0.22f, Colors.White with { A = 0.65f });
        }

        // Tallo
        DrawLine(
            center + new GodotVec2(0, -radius * 0.7f),
            center + new GodotVec2(radius * 0.4f, -radius * 1.25f),
            new Color("#4ADE80"),
            Math.Max(1.5f, cell * 0.09f),
            true);

        var font = ThemeDB.FallbackFont;
        int fSize = Math.Max(9, (int)(cell * 0.42f));
        DrawString(
            font,
            center + new GodotVec2(-fSize * 0.30f, fSize * 0.35f),
            fruit.Symbol,
            HorizontalAlignment.Left,
            -1,
            fSize,
            _palette.Background);
    }

    private void DrawPacTrail(GodotVec2 origin, float cell)
    {
        if (_pacTrail.Count == 0) return;

        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        if (isHc) return;

        float baseR = cell * 0.36f;
        foreach (var node in _pacTrail)
        {
            var pt = new GodotVec2(
                origin.X + (node.GridPos.X + 0.5f) * cell,
                origin.Y + (node.GridPos.Y + 0.5f) * cell);
            var col = _session != null && _session.TurboMode ? _palette.Accent : _palette.PacManColor;
            col.A = node.Alpha * 0.38f;
            DrawCircle(pt, baseR * Math.Clamp(node.Alpha + 0.3f, 0.3f, 0.9f), col);
        }
    }

    private void DrawPacMan(PacManState player, GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        var center = new GodotVec2(
            origin.X + ((float)player.VisualX + 0.5f) * cell,
            origin.Y + ((float)player.VisualY + 0.5f) * cell);
        float radius = cell * 0.44f;

        float baseAngle = player.Dir switch
        {
            Direction.Right => 0.0f,
            Direction.Down => Mathf.Pi * 0.5f,
            Direction.Left => Mathf.Pi,
            Direction.Up => -Mathf.Pi * 0.5f,
            _ => Mathf.Pi
        };

        float mouthOpen;
        if (_session.Phase == SessionPhase.Dying)
        {
            mouthOpen = Mathf.Pi * 0.92f;
        }
        else if (_reducedMotion)
        {
            mouthOpen = 0.45f;
        }
        else
        {
            mouthOpen = player.IsMoving
                ? 0.08f + MathF.Abs(MathF.Sin((float)player.MouthPhase)) * 0.62f
                : 0.38f;
        }

        GodotVec2[] BuildWedge(GodotVec2 c, float r)
        {
            const int segments = 24;
            float startAngle = baseAngle + mouthOpen;
            float endAngle = baseAngle + Mathf.Tau - mouthOpen;
            var points = new GodotVec2[segments + 2];
            points[0] = c;
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(startAngle, endAngle, (float)i / segments);
                points[i + 1] = c + new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * r;
            }
            return points;
        }

        // Sombra suave 2.5D + halo turbo
        if (!isHc)
        {
            DrawCircle(center + new GodotVec2(0, radius * 0.25f), radius * 0.92f, new Color(0f, 0f, 0f, 0.38f));
            var aura = _session.TurboMode ? _palette.Accent : _palette.PacManColor;
            aura.A = _session.TurboMode ? 0.28f : 0.14f;
            DrawCircle(center, radius * (_session.TurboMode ? 1.38f : 1.18f), aura);
        }

        // Borde exterior más oscuro para sombreado esférico
        DrawColoredPolygon(BuildWedge(center, radius), isHc ? _palette.PacManColor : _palette.PacManColor.Darkened(0.22f));
        if (!isHc)
        {
            DrawColoredPolygon(BuildWedge(center + new GodotVec2(-radius * 0.05f, -radius * 0.06f), radius * 0.88f), _palette.PacManColor);
            float glintAngle = baseAngle - 1.1f;
            var glintPos = center + new GodotVec2(MathF.Cos(glintAngle), MathF.Sin(glintAngle)) * (radius * 0.56f);
            DrawCircle(glintPos, Math.Max(1.2f, radius * 0.14f), Colors.White with { A = 0.55f });
        }

        // Ojo con brillo discreto para lectura clara de orientación
        float eyeAngle = baseAngle - 0.65f;
        var eyePos = center + new GodotVec2(MathF.Cos(eyeAngle), MathF.Sin(eyeAngle)) * (radius * 0.44f);
        float eyeR = Math.Max(1.5f, radius * 0.15f);
        DrawCircle(eyePos, eyeR, _palette.Background);
        if (!isHc)
        {
            DrawCircle(eyePos + new GodotVec2(-eyeR * 0.30f, -eyeR * 0.30f), eyeR * 0.34f, Colors.White with { A = 0.85f });
        }
    }

    private void DrawGhost(GhostState ghost, GodotVec2 origin, float cell)
    {
        bool isHc = _palette.Id == PacManPaletteId.HighContrast;
        var center = new GodotVec2(
            origin.X + ((float)ghost.VisualX + 0.5f) * cell,
            origin.Y + ((float)ghost.VisualY + 0.5f) * cell);
        float r = cell * 0.43f;

        if (ghost.Mode != GhostMode.Eaten)
        {
            Color bodyColor;
            if (ghost.Mode == GhostMode.Frightened)
            {
                bool flashWhite = ghost.FrightenedFlash &&
                                  !_reducedMotion &&
                                  ((int)(_animTime * 8.0) % 2 == 0);
                bodyColor = flashWhite ? _palette.FrightenedFlash : _palette.FrightenedBlue;
            }
            else
            {
                bodyColor = GameTheme.GetGhostColor(_palette, ghost.Id);
            }

            if (!isHc)
            {
                DrawCircle(center + new GodotVec2(0, r * 0.36f), r * 0.90f, new Color(0f, 0f, 0f, 0.36f));
                var aura = bodyColor;
                aura.A = 0.16f;
                DrawCircle(center, r * 1.25f, aura);
            }

            GodotVec2[] BuildGhostShape(GodotVec2 c, float rad, float phase)
            {
                var pts = new List<GodotVec2>(26);
                for (int i = 0; i <= 14; i++)
                {
                    float a = Mathf.Lerp(Mathf.Pi, Mathf.Tau, i / 14.0f);
                    pts.Add(c + new GodotVec2(MathF.Cos(a) * rad, MathF.Sin(a) * rad * 0.95f));
                }

                // Falda ondulada de 3 vuelos animados
                float bottomY = c.Y + rad * 0.94f;
                const int scallops = 6;
                for (int i = 0; i <= scallops; i++)
                {
                    float t = i / (float)scallops;
                    float sx = Mathf.Lerp(c.X + rad, c.X - rad, t);
                    float wave = _reducedMotion
                        ? (i % 2 == 1 ? -rad * 0.18f : 0f)
                        : MathF.Sin(phase + i * 1.95f) * (rad * 0.14f) - (i % 2 == 1 ? rad * 0.16f : 0f);
                    pts.Add(new GodotVec2(sx, bottomY + wave));
                }
                return pts.ToArray();
            }

            float skirtPhase = (float)_animTime * 11.0f + (int)ghost.Id * 1.3f;
            var outerPts = BuildGhostShape(center, r, skirtPhase);
            DrawColoredPolygon(outerPts, isHc ? bodyColor : bodyColor.Darkened(0.20f));
            if (!isHc)
            {
                var innerPts = BuildGhostShape(center + new GodotVec2(-r * 0.05f, -r * 0.06f), r * 0.89f, skirtPhase);
                DrawColoredPolygon(innerPts, bodyColor);
                DrawArc(center + new GodotVec2(-r * 0.18f, -r * 0.25f), r * 0.44f, Mathf.Pi * 1.05f, Mathf.Pi * 1.65f, 10, Colors.White with { A = 0.42f }, Math.Max(1.2f, r * 0.13f), true);
            }
        }

        // Ojos direccionales (siguen dirección de movimiento y ligeramente al objetivo)
        float eyeOffsetX = r * 0.34f;
        float eyeOffsetY = -r * 0.12f;
        float eyeR = Math.Max(2.2f, r * 0.27f);
        float pupilR = Math.Max(1.2f, eyeR * 0.52f);
        var (dc, dr) = ghost.Dir.Delta();
        var lookDir = new GodotVec2(dc, dr);

        if (_session != null && ghost.Mode is GhostMode.Chase or GhostMode.Scatter or GhostMode.Eaten)
        {
            var target = _session.GetGhostTargetTile(ghost.Id);
            var toTarget = new GodotVec2(target.Col - (float)ghost.VisualX, target.Row - (float)ghost.VisualY);
            if (toTarget.LengthSquared() > 0.25f)
            {
                lookDir = (lookDir * 0.65f + toTarget.Normalized() * 0.35f).Normalized();
            }
        }
        var lookOffset = lookDir * (eyeR * 0.38f);

        var leftEye = center + new GodotVec2(-eyeOffsetX, eyeOffsetY);
        var rightEye = center + new GodotVec2(eyeOffsetX, eyeOffsetY);

        if (ghost.Mode == GhostMode.Frightened)
        {
            var faceColor = ghost.FrightenedFlash && !_reducedMotion && ((int)(_animTime * 8.0) % 2 == 0)
                ? _palette.Critical
                : _palette.TextPrimary;
            DrawCircle(leftEye, Math.Max(1.4f, r * 0.12f), faceColor);
            DrawCircle(rightEye, Math.Max(1.4f, r * 0.12f), faceColor);
            float mouthY = center.Y + r * 0.32f;
            DrawLine(new GodotVec2(center.X - r * 0.45f, mouthY), new GodotVec2(center.X + r * 0.45f, mouthY),
                faceColor, Math.Max(1.2f, cell * 0.06f), true);
        }
        else
        {
            DrawCircle(leftEye, eyeR, Colors.White);
            DrawCircle(rightEye, eyeR, Colors.White);
            DrawCircle(leftEye + lookOffset, pupilR, new Color("#1D4ED8"));
            DrawCircle(rightEye + lookOffset, pupilR, new Color("#1D4ED8"));
            if (!isHc)
            {
                DrawCircle(leftEye + lookOffset + new GodotVec2(-pupilR * 0.30f, -pupilR * 0.30f), pupilR * 0.32f, Colors.White with { A = 0.85f });
                DrawCircle(rightEye + lookOffset + new GodotVec2(-pupilR * 0.30f, -pupilR * 0.30f), pupilR * 0.32f, Colors.White with { A = 0.85f });
            }
        }

        // Inicial accesible (B / P / I / C)
        if (ghost.Mode != GhostMode.Eaten && cell >= 16.0f)
        {
            var font = ThemeDB.FallbackFont;
            int fSize = Math.Max(8, (int)(cell * 0.34f));
            var badgeColor = ghost.Mode == GhostMode.Frightened ? _palette.TextPrimary : _palette.Background;
            DrawString(
                font,
                new GodotVec2(center.X - fSize * 0.30f, center.Y + r * 0.66f),
                ghost.Initial,
                HorizontalAlignment.Left,
                -1,
                fSize,
                badgeColor);
        }
    }

    private void DrawParticles()
    {
        if (_reducedMotion || _particles.Count == 0) return;

        foreach (var p in _particles)
        {
            float alpha = Math.Clamp(p.Life / Math.Max(0.01f, p.MaxLife), 0f, 1f);
            var col = p.Color;
            col.A = alpha;
            DrawCircle(p.Pos, p.Radius * alpha, col);
        }
    }

    private void DrawAiTargetOverlay(GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

        var maze = _session.Maze.Definition;
        var font = ThemeDB.FallbackFont;
        int fSize = Math.Max(9, (int)(cell * 0.38f));

        foreach (var ghost in _session.Ghosts)
        {
            var target = _session.GetGhostTargetTile(ghost.Id);
            var col = GameTheme.GetGhostColor(_palette, ghost.Id);
            var lineCol = col;
            lineCol.A = 0.72f;

            var from = new GodotVec2(
                origin.X + ((float)ghost.VisualX + 0.5f) * cell,
                origin.Y + ((float)ghost.VisualY + 0.5f) * cell);

            float clampedCol = Math.Clamp(target.Col, 0, maze.Width - 1);
            float clampedRow = Math.Clamp(target.Row, 0, maze.Height - 1);
            var to = new GodotVec2(
                origin.X + (clampedCol + 0.5f) * cell,
                origin.Y + (clampedRow + 0.5f) * cell);

            DrawDashedLine(from, to, lineCol, Math.Max(1.4f, cell * 0.08f), Math.Max(4.0f, cell * 0.28f));

            float s = cell * 0.38f;
            DrawArc(to, s, 0, Mathf.Tau, 16, col, Math.Max(1.5f, cell * 0.08f), true);
            DrawLine(to + new GodotVec2(-s * 1.25f, 0), to + new GodotVec2(s * 1.25f, 0), col, 1.3f, true);
            DrawLine(to + new GodotVec2(0, -s * 1.25f), to + new GodotVec2(0, s * 1.25f), col, 1.3f, true);
            DrawString(font, to + new GodotVec2(s * 0.55f, -s * 0.45f), ghost.Initial, HorizontalAlignment.Left, -1, fSize, col);

            if (ghost.Id == GhostId.Inky && ghost.Mode is GhostMode.Chase)
            {
                var blinky = _session.GetGhost(GhostId.Blinky);
                var pivot = _session.Player.Pos.Offset(_session.Player.Dir, 2);
                var bPt = new GodotVec2(origin.X + ((float)blinky.VisualX + 0.5f) * cell, origin.Y + ((float)blinky.VisualY + 0.5f) * cell);
                var pPt = new GodotVec2(origin.X + (Math.Clamp(pivot.Col, 0, maze.Width - 1) + 0.5f) * cell, origin.Y + (Math.Clamp(pivot.Row, 0, maze.Height - 1) + 0.5f) * cell);
                var pvCol = _palette.InkyColor;
                pvCol.A = 0.42f;
                DrawDashedLine(bPt, pPt, pvCol, 1.3f, 5.0f);
                DrawCircle(pPt, Math.Max(2.5f, cell * 0.14f), pvCol);
            }
        }
    }

    private void DrawScorePopups(GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

        var font = ThemeDB.FallbackFont;
        int fSize = Math.Max(11, (int)(cell * 0.58f));
        foreach (var popup in _session.Popups)
        {
            float alpha = Math.Clamp((float)(popup.TimeRemaining / Math.Max(0.1, popup.MaxDuration)), 0.0f, 1.0f);
            var color = _palette.Primary;
            color.A = alpha;
            var pos = new GodotVec2(
                origin.X + ((float)popup.X + 0.1f) * cell,
                origin.Y + ((float)popup.Y + 0.6f) * cell);
            DrawString(font, pos, popup.Label, HorizontalAlignment.Left, -1, fSize, color);
        }
    }

    private void DrawPhaseBanner(MazeDefinition maze, GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

        string? banner = _session.Phase switch
        {
            SessionPhase.Ready => "¡LISTO!",
            SessionPhase.LevelCleared => "¡NIVEL SUPERADO!",
            SessionPhase.GameOver => "FIN DEL JUEGO",
            _ => null
        };

        if (banner == null)
        {
            return;
        }

        var bannerColor = _session.Phase switch
        {
            SessionPhase.LevelCleared => _palette.Accent,
            SessionPhase.GameOver => _palette.Critical,
            _ => _palette.Primary
        };

        var font = ThemeDB.FallbackFont;
        int fSize = Math.Max(14, (int)(cell * 0.85f));
        var center = new GodotVec2(
            origin.X + (maze.Width * 0.5f) * cell,
            origin.Y + (maze.BonusFruitSpawn.Row + 0.72f) * cell);
        float textW = font.GetStringSize(banner, HorizontalAlignment.Left, -1, fSize).X;
        var bgRect = new Rect2(center.X - textW * 0.5f - 10, center.Y - fSize * 0.9f, textW + 20, fSize * 1.25f);
        DrawRect(bgRect, new Color(_palette.MazeBg.R, _palette.MazeBg.G, _palette.MazeBg.B, 0.88f));
        DrawString(font, new GodotVec2(center.X - textW * 0.5f, center.Y + 2), banner, HorizontalAlignment.Left, -1, fSize, bannerColor);
    }
}
