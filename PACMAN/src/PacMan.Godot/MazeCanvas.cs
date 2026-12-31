using System;
using Godot;
using PacMan.Simulation;
using GodotVec2 = Godot.Vector2;

namespace PacMan.GodotUi;

/// <summary>
/// Lienzo vectorial de Pac-Man con paredes neón redondeadas, túneles, frutas,
/// animación de boca, fantasmas expresivos con iniciales accesibles y overlay de IA en vivo.
/// </summary>
public partial class MazeCanvas : Control
{
    private PacManSession? _session;
    private PacManPalette _palette = GameTheme.ArcadeClassic1980;
    private bool _reducedMotion;
    private bool _showAiTargets;
    private double _animTime;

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

    public void BindSession(PacManSession session)
    {
        _session = session;
        QueueRedraw();
    }

    public void ApplyPalette(PacManPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        _animTime += delta;
        QueueRedraw();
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

        // Fondo del laberinto con borde sutil
        DrawRect(new Rect2(origin.X - 4, origin.Y - 4, boardW + 8, boardH + 8), _palette.Border);
        DrawRect(new Rect2(origin.X, origin.Y, boardW, boardH), _palette.MazeBg);

        // 1. Túneles y casa de fantasmas
        DrawSpecialFloorTiles(maze, origin, cellSize);

        // 2. Paredes neón redondeadas
        DrawWalls(maze, origin, cellSize);

        // 3. Bolas y energizers
        DrawPellets(origin, cellSize);

        // 4. Fruta bonus
        if (_session.ActiveFruit != null)
        {
            DrawBonusFruit(_session.ActiveFruit, origin, cellSize);
        }

        // 5. Overlay opcional de objetivos de IA (líneas punteadas + miras)
        if (_showAiTargets)
        {
            DrawAiTargetOverlay(origin, cellSize);
        }

        // 6. Pac-Man
        DrawPacMan(_session.Player, origin, cellSize);

        // 7. Fantasmas
        foreach (var ghost in _session.Ghosts)
        {
            DrawGhost(ghost, origin, cellSize);
        }

        // 8. Popups flotantes de puntuación
        DrawScorePopups(origin, cellSize);

        // 9. Banner de estado en pantalla
        DrawPhaseBanner(maze, origin, cellSize);
    }

    private void DrawSpecialFloorTiles(MazeDefinition maze, GodotVec2 origin, float cell)
    {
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
                else if (tile == TileKind.GhostDoor)
                {
                    float h = Math.Max(3.0f, cell * 0.24f);
                    var doorRect = new Rect2(rect.Position.X, rect.Position.Y + (cell - h) * 0.5f, cell, h);
                    DrawRect(doorRect, _palette.GhostDoor);
                }
            }
        }
    }

    private void DrawWalls(MazeDefinition maze, GodotVec2 origin, float cell)
    {
        float pad = Math.Max(1.0f, cell * 0.14f);
        float strokeW = Math.Max(1.8f, cell * 0.11f);
        var wallStyle = new StyleBoxFlat
        {
            BgColor = _palette.WallFill,
            BorderColor = _palette.WallStroke,
            CornerRadiusTopLeft = (int)Math.Max(2, cell * 0.24f),
            CornerRadiusTopRight = (int)Math.Max(2, cell * 0.24f),
            CornerRadiusBottomRight = (int)Math.Max(2, cell * 0.24f),
            CornerRadiusBottomLeft = (int)Math.Max(2, cell * 0.24f),
            BorderWidthTop = 0,
            BorderWidthBottom = 0,
            BorderWidthLeft = 0,
            BorderWidthRight = 0
        };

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

                _ = wallStyle;
                DrawRect(fillRect, _palette.WallFill);

                // Bordes neón solo donde colinda con pasillo abierto
                float x0 = fillRect.Position.X;
                float y0 = fillRect.Position.Y;
                float x1 = x0 + fillRect.Size.X;
                float y1 = y0 + fillRect.Size.Y;

                if (!upWall)
                {
                    DrawLine(new GodotVec2(x0, y0), new GodotVec2(x1, y0), _palette.WallGlow, strokeW * 2.1f, true);
                    DrawLine(new GodotVec2(x0, y0), new GodotVec2(x1, y0), _palette.WallStroke, strokeW, true);
                }
                if (!downWall)
                {
                    DrawLine(new GodotVec2(x0, y1), new GodotVec2(x1, y1), _palette.WallGlow, strokeW * 2.1f, true);
                    DrawLine(new GodotVec2(x0, y1), new GodotVec2(x1, y1), _palette.WallStroke, strokeW, true);
                }
                if (!leftWall)
                {
                    DrawLine(new GodotVec2(x0, y0), new GodotVec2(x0, y1), _palette.WallGlow, strokeW * 2.1f, true);
                    DrawLine(new GodotVec2(x0, y0), new GodotVec2(x0, y1), _palette.WallStroke, strokeW, true);
                }
                if (!rightWall)
                {
                    DrawLine(new GodotVec2(x1, y0), new GodotVec2(x1, y1), _palette.WallGlow, strokeW * 2.1f, true);
                    DrawLine(new GodotVec2(x1, y0), new GodotVec2(x1, y1), _palette.WallStroke, strokeW, true);
                }
            }
        }
    }

    private void DrawPellets(GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

        var maze = _session.Maze;
        float dotRadius = Math.Max(2.0f, cell * 0.13f);
        float pulse = _reducedMotion ? 1.0f : 0.82f + 0.24f * MathF.Sin((float)_animTime * 6.5f);
        float energizerRadius = Math.Max(4.0f, cell * 0.30f) * pulse;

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
                    DrawCircle(center, dotRadius, _palette.DotColor);
                }
                else
                {
                    var glow = _palette.EnergizerColor;
                    glow.A = _reducedMotion ? 0.25f : 0.30f * pulse;
                    DrawCircle(center, energizerRadius * 1.45f, glow);
                    DrawCircle(center, energizerRadius, _palette.EnergizerColor);
                }
            }
        }
    }

    private void DrawBonusFruit(BonusFruit fruit, GodotVec2 origin, float cell)
    {
        var center = new GodotVec2(
            origin.X + (fruit.Position.Col + 0.5f) * cell,
            origin.Y + (fruit.Position.Row + 0.5f) * cell);
        float radius = cell * 0.36f;

        var halo = _palette.FruitColor;
        halo.A = _reducedMotion ? 0.25f : 0.25f + 0.15f * MathF.Sin((float)_animTime * 7.0f);
        DrawCircle(center, radius * 1.4f, halo);
        DrawCircle(center, radius, _palette.FruitColor);
        DrawArc(center, radius, 0, Mathf.Tau, 20, _palette.TextPrimary, Math.Max(1.0f, cell * 0.06f), true);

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

    private void DrawPacMan(PacManState player, GodotVec2 origin, float cell)
    {
        if (_session == null)
        {
            return;
        }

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

        int segments = 24;
        float startAngle = baseAngle + mouthOpen;
        float endAngle = baseAngle + Mathf.Tau - mouthOpen;
        var points = new GodotVec2[segments + 2];
        points[0] = center;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(startAngle, endAngle, (float)i / segments);
            points[i + 1] = center + new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * radius;
        }

        DrawColoredPolygon(points, _palette.PacManColor);

        // Ojo discreto para mejor lectura de orientación
        float eyeAngle = baseAngle - 0.65f;
        var eyePos = center + new GodotVec2(MathF.Cos(eyeAngle), MathF.Sin(eyeAngle)) * (radius * 0.45f);
        DrawCircle(eyePos, Math.Max(1.4f, radius * 0.14f), _palette.Background);
    }

    private void DrawGhost(GhostState ghost, GodotVec2 origin, float cell)
    {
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

            // Cabeza redondeada + falda ondulada clásica
            var pts = new System.Collections.Generic.List<GodotVec2>();
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(Mathf.Pi, Mathf.Tau, i / 14.0f);
                pts.Add(center + new GodotVec2(MathF.Cos(a) * r, MathF.Sin(a) * r * 0.95f));
            }

            float bottomY = center.Y + r * 0.92f;
            float wave = _reducedMotion ? 0.0f : MathF.Sin((float)_animTime * 12.0f + (int)ghost.Id) * (r * 0.12f);
            pts.Add(new GodotVec2(center.X + r, bottomY));
            pts.Add(new GodotVec2(center.X + r * 0.5f, bottomY - r * 0.24f + wave));
            pts.Add(new GodotVec2(center.X, bottomY));
            pts.Add(new GodotVec2(center.X - r * 0.5f, bottomY - r * 0.24f - wave));
            pts.Add(new GodotVec2(center.X - r, bottomY));

            DrawColoredPolygon(pts.ToArray(), bodyColor);
        }

        // Ojos direccionales (siempre visibles, también en modo Eaten!)
        float eyeOffsetX = r * 0.34f;
        float eyeOffsetY = -r * 0.12f;
        float eyeR = Math.Max(2.2f, r * 0.26f);
        float pupilR = Math.Max(1.2f, eyeR * 0.52f);
        var (dc, dr) = ghost.Dir.Delta();
        var lookOffset = new GodotVec2(dc, dr) * (eyeR * 0.36f);

        var leftEye = center + new GodotVec2(-eyeOffsetX, eyeOffsetY);
        var rightEye = center + new GodotVec2(eyeOffsetX, eyeOffsetY);

        if (ghost.Mode == GhostMode.Frightened)
        {
            var faceColor = ghost.FrightenedFlash && !_reducedMotion && ((int)(_animTime * 8.0) % 2 == 0)
                ? _palette.Critical
                : _palette.TextPrimary;
            DrawCircle(leftEye, Math.Max(1.4f, r * 0.12f), faceColor);
            DrawCircle(rightEye, Math.Max(1.4f, r * 0.12f), faceColor);
            // Boca ondulada de susto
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
        }

        // Inicial accesible (B / P / I / C) para daltonismo y lectura rápida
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

            // Clampeamos el punto visual de mira al borde del tablero para objetivos fuera de límites (Pinky/Inky)
            float clampedCol = Mathf.Clamp(target.Col, 0, maze.Width - 1);
            float clampedRow = Mathf.Clamp(target.Row, 0, maze.Height - 1);
            var to = new GodotVec2(
                origin.X + (clampedCol + 0.5f) * cell,
                origin.Y + (clampedRow + 0.5f) * cell);

            DrawDashedLine(from, to, lineCol, Math.Max(1.4f, cell * 0.08f), Math.Max(4.0f, cell * 0.28f));

            // Mira en la casilla objetivo
            float s = cell * 0.38f;
            DrawArc(to, s, 0, Mathf.Tau, 16, col, Math.Max(1.5f, cell * 0.08f), true);
            DrawLine(to + new GodotVec2(-s * 1.25f, 0), to + new GodotVec2(s * 1.25f, 0), col, 1.3f, true);
            DrawLine(to + new GodotVec2(0, -s * 1.25f), to + new GodotVec2(0, s * 1.25f), col, 1.3f, true);
            DrawString(font, to + new GodotVec2(s * 0.55f, -s * 0.45f), ghost.Initial, HorizontalAlignment.Left, -1, fSize, col);

            // Mostrar vector de pivote de Inky desde Blinky cuando esté activo
            if (ghost.Id == GhostId.Inky && ghost.Mode is GhostMode.Chase)
            {
                var blinky = _session.GetGhost(GhostId.Blinky);
                var pivot = _session.Player.Pos.Offset(_session.Player.Dir, 2);
                var bPt = new GodotVec2(origin.X + ((float)blinky.VisualX + 0.5f) * cell, origin.Y + ((float)blinky.VisualY + 0.5f) * cell);
                var pPt = new GodotVec2(origin.X + (Mathf.Clamp(pivot.Col, 0, maze.Width - 1) + 0.5f) * cell, origin.Y + (Mathf.Clamp(pivot.Row, 0, maze.Height - 1) + 0.5f) * cell);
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
            float alpha = Mathf.Clamp((float)(popup.TimeRemaining / Math.Max(0.1, popup.MaxDuration)), 0.0f, 1.0f);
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
