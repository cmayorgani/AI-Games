using System;
using System.Collections.Generic;
using Godot;
using Sokoban.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Sokoban.GodotUi;

public partial class BoardCanvas : Control
{
    private struct DustPuff
    {
        public GodotVec2 Pos;      // In grid coordinates
        public GodotVec2 Velocity; // Grid coords per second
        public float Radius;       // Fraction of tile size
        public float Life;
        public float MaxLife;
        public Color Tint;
    }

    private SokobanSession? _session;
    private SokobanPalette _palette = GameTheme.WarehouseIndustrial;
    private readonly SokobanSpriteAtlas _atlas = new();
    private Font? _font;

    private float _zoom = 1.0f;
    private float _tileSize = 64f;
    private GodotVec2 _boardOrigin;

    private GodotVec2 _visualPlayer;
    private readonly Dictionary<GridPos, GodotVec2> _visualBoxes = new();
    private readonly List<DustPuff> _dustPuffs = new();
    private uint _particleSeed = 0x5A17u;

    private GridPos? _hoveredCell;
    private IReadOnlyList<Direction>? _hoverPath;
    private Direction? _hintDirection;
    private float _animTime;
    private float _pushExtend;
    private float _strideAmount;
    private Direction _pushDir = Direction.Right;

    public bool ReducedMotion { get; set; }
    public bool ShowGridLines { get; set; } = true;
    public bool ShowDeadlockWarnings { get; set; } = true;
    public bool ShowStaticDeadlockHints { get; set; }

    public event Action<GridPos>? CellClicked;

    public override void _Ready()
    {
        ClipContents = true;
        FocusMode = FocusModeEnum.Click;
        _font = ThemeDB.FallbackFont;
        TextureFilter = TextureFilterEnum.Linear;
        MouseExited += () =>
        {
            _hoveredCell = null;
            _hoverPath = null;
            QueueRedraw();
        };
    }

    public override void _ExitTree()
    {
        _atlas.Dispose();
        base._ExitTree();
    }

    public void BindSession(SokobanSession session, bool snapVisuals = true)
    {
        _session = session;
        _hintDirection = null;
        _hoverPath = null;
        _dustPuffs.Clear();
        _pushExtend = 0f;
        _strideAmount = 0f;
        if (snapVisuals)
        {
            SnapVisualPositions();
        }
        QueueRedraw();
    }

    public void ApplyPalette(SokobanPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void ResetView()
    {
        _zoom = 1.0f;
        QueueRedraw();
    }

    public void SetHint(Direction? direction)
    {
        _hintDirection = direction;
        QueueRedraw();
    }

    public void SnapVisualPositions()
    {
        if (_session == null)
        {
            return;
        }
        _visualPlayer = new GodotVec2(_session.Board.Player.X, _session.Board.Player.Y);
        _visualBoxes.Clear();
        foreach (var box in _session.Board.Boxes)
        {
            _visualBoxes[box] = new GodotVec2(box.X, box.Y);
        }
        _dustPuffs.Clear();
        _pushExtend = 0f;
        _strideAmount = 0f;
        QueueRedraw();
    }

    public void NotifyMove(MoveOutcome outcome)
    {
        _hintDirection = null;
        if (_session == null)
        {
            return;
        }
        if (ReducedMotion)
        {
            SnapVisualPositions();
            return;
        }

        _strideAmount = 1.0f;

        if (outcome.Pushed && outcome.PushedBoxFrom.HasValue && outcome.PushedBoxTo.HasValue)
        {
            var from = outcome.PushedBoxFrom.Value;
            var to = outcome.PushedBoxTo.Value;
            _pushDir = outcome.Direction;
            _pushExtend = 1.0f;

            if (_visualBoxes.TryGetValue(from, out var prevPos))
            {
                _visualBoxes.Remove(from);
                _visualBoxes[to] = prevPos;
            }
            else
            {
                _visualBoxes[to] = new GodotVec2(from.X, from.Y);
            }

            SpawnPushDust(from, to, outcome.Direction);
        }
        QueueRedraw();
    }

    private void SpawnPushDust(GridPos from, GridPos to, Direction dir)
    {
        var dv = DirectionVector(dir);
        var perp = new GodotVec2(-dv.Y, dv.X);
        var contactCenter = new GodotVec2(from.X + 0.5f, from.Y + 0.5f) - dv * 0.16f;
        bool ontoGoal = _session != null && _session.Board.IsGoal(to);
        var baseTint = ontoGoal
            ? _palette.BoxOnGoalBorder.Lightened(0.25f)
            : (_palette.Id == SokobanPaletteId.HighContrast
                ? new Color("#FDE047")
                : new Color("#D6C7B2"));

        // 10 dust puffs fanning laterally behind/beside the sliding crate
        for (int i = 0; i < 10; i++)
        {
            float side = (NextRand01() - 0.5f) * 0.72f;
            float along = (NextRand01() - 0.35f) * 0.38f;
            var spawnPos = contactCenter + perp * side + dv * along;
            var vel = -dv * (0.35f + NextRand01() * 0.55f) + perp * (side * 1.45f + (NextRand01() - 0.5f) * 0.35f);
            float life = 0.28f + NextRand01() * 0.24f;
            _dustPuffs.Add(new DustPuff
            {
                Pos = spawnPos,
                Velocity = vel,
                Radius = 0.065f + NextRand01() * 0.075f,
                Life = life,
                MaxLife = life,
                Tint = baseTint
            });
        }

        // Extra tiny burst at front corners of pushed box
        for (int s = -1; s <= 1; s += 2)
        {
            var corner = new GodotVec2(to.X + 0.5f, to.Y + 0.5f) - dv * 0.38f + perp * (s * 0.36f);
            var vel = perp * (s * (0.45f + NextRand01() * 0.35f)) - dv * 0.25f;
            float life = 0.24f + NextRand01() * 0.14f;
            _dustPuffs.Add(new DustPuff
            {
                Pos = corner,
                Velocity = vel,
                Radius = 0.055f + NextRand01() * 0.045f,
                Life = life,
                MaxLife = life,
                Tint = baseTint.Lightened(0.15f)
            });
        }
    }

    private float NextRand01()
    {
        uint x = _particleSeed;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _particleSeed = x;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        float dt = (float)delta;
        bool needsRedraw = !ReducedMotion;
        _animTime += dt;

        var targetPlayer = new GodotVec2(_session.Board.Player.X, _session.Board.Player.Y);
        if (ReducedMotion)
        {
            _visualPlayer = targetPlayer;
            _visualBoxes.Clear();
            foreach (var box in _session.Board.Boxes)
            {
                _visualBoxes[box] = new GodotVec2(box.X, box.Y);
            }
            if (_dustPuffs.Count > 0)
            {
                _dustPuffs.Clear();
                needsRedraw = true;
            }
            _pushExtend = 0f;
            _strideAmount = 0f;
        }
        else
        {
            float t = 1f - MathF.Exp(-18f * dt);
            if (_visualPlayer.DistanceTo(targetPlayer) > 0.002f)
            {
                _visualPlayer = _visualPlayer.Lerp(targetPlayer, t);
                needsRedraw = true;
            }
            else
            {
                _visualPlayer = targetPlayer;
            }

            if (_pushExtend > 0f)
            {
                _pushExtend = MathF.Max(0f, _pushExtend - dt * 3.8f);
                needsRedraw = true;
            }
            if (_strideAmount > 0f)
            {
                _strideAmount = MathF.Max(0f, _strideAmount - dt * 5.2f);
                needsRedraw = true;
            }

            // Sync box visuals smoothly
            var currentBoxes = _session.Board.Boxes;
            var toRemove = new List<GridPos>();
            foreach (var key in _visualBoxes.Keys)
            {
                if (!_session.Board.HasBox(key))
                {
                    toRemove.Add(key);
                }
            }
            foreach (var r in toRemove)
            {
                _visualBoxes.Remove(r);
            }

            foreach (var box in currentBoxes)
            {
                var target = new GodotVec2(box.X, box.Y);
                if (!_visualBoxes.TryGetValue(box, out var cur))
                {
                    _visualBoxes[box] = target;
                }
                else if (cur.DistanceTo(target) > 0.002f)
                {
                    _visualBoxes[box] = cur.Lerp(target, t);
                    needsRedraw = true;
                }
                else
                {
                    _visualBoxes[box] = target;
                }
            }

            // Update dust puff particles
            for (int i = _dustPuffs.Count - 1; i >= 0; i--)
            {
                var p = _dustPuffs[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    _dustPuffs.RemoveAt(i);
                }
                else
                {
                    p.Pos += p.Velocity * dt;
                    p.Velocity *= MathF.Exp(-4.5f * dt);
                    p.Radius += dt * 0.14f;
                    _dustPuffs[i] = p;
                }
                needsRedraw = true;
            }
        }

        if (needsRedraw)
        {
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_session == null)
        {
            return;
        }

        if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp)
            {
                _zoom = Mathf.Clamp(_zoom * 1.12f, 0.5f, 2.5f);
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.WheelDown)
            {
                _zoom = Mathf.Clamp(_zoom / 1.12f, 0.5f, 2.5f);
                QueueRedraw();
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.DoubleClick)
                {
                    ResetView();
                    AcceptEvent();
                    return;
                }

                var cell = ScreenToCell(mb.Position);
                if (cell.HasValue)
                {
                    CellClicked?.Invoke(cell.Value);
                    AcceptEvent();
                }
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            var cell = ScreenToCell(mm.Position);
            if (cell != _hoveredCell)
            {
                _hoveredCell = cell;
                _hoverPath = cell.HasValue ? _session.ComputeClickAction(cell.Value) : null;
                QueueRedraw();
            }
        }
    }

    private GridPos? ScreenToCell(GodotVec2 screenPos)
    {
        if (_session == null || _tileSize <= 1f)
        {
            return null;
        }
        int cx = (int)MathF.Floor((screenPos.X - _boardOrigin.X) / _tileSize);
        int cy = (int)MathF.Floor((screenPos.Y - _boardOrigin.Y) / _tileSize);
        var pos = new GridPos(cx, cy);
        return _session.Board.IsInBounds(pos) ? pos : null;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);
        if (_session == null)
        {
            return;
        }

        var atlas = _atlas.Get(_palette);
        bool hc = _palette.Id == SokobanPaletteId.HighContrast;
        var board = _session.Board;
        float pad = 28f;
        float availW = MathF.Max(120f, Size.X - pad * 2f);
        float availH = MathF.Max(120f, Size.Y - pad * 2f);
        float baseTile = MathF.Min(availW / board.Width, availH / board.Height);
        _tileSize = Mathf.Clamp(baseTile * _zoom, 24f, 180f);

        float boardW = board.Width * _tileSize;
        float boardH = board.Height * _tileSize;
        _boardOrigin = new GodotVec2((Size.X - boardW) * 0.5f, (Size.Y - boardH) * 0.5f);

        // Subtle dark apron glow behind board footprint (non-HC)
        if (!hc)
        {
            var apron = new Rect2(_boardOrigin - new GodotVec2(6, 6), new GodotVec2(boardW + 12, boardH + 12));
            DrawRect(apron, new Color(0, 0, 0, 0.35f));
        }

        var deadlockedBoxes = new HashSet<GridPos>();
        foreach (var d in _session.ActiveDeadlocks)
        {
            deadlockedBoxes.Add(d.Box);
        }

        // 1. Textured floor tiles, grid seams, wall shadows & goal pads
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var pos = new GridPos(x, y);
                var tile = board.GetTile(pos);
                if (tile == TileKind.Void || tile == TileKind.Wall)
                {
                    continue;
                }

                var rect = TileRect(x, y);
                var floorTex = ((x + y) % 2 == 0) ? atlas.FloorA : atlas.FloorB;
                DrawTextureRect(floorTex, rect, tile: false);

                if (ShowGridLines)
                {
                    DrawRect(rect, _palette.GridLine, filled: false, width: 1.0f);
                }

                // Soft 2.5D wall cast shadows falling onto adjacent south/east/SE floor tiles
                if (!hc)
                {
                    DrawWallCastShadow(board, x, y, rect);
                }

                if (ShowStaticDeadlockHints && tile == TileKind.Floor && _session.StaticDeadlockSquares.Contains(pos))
                {
                    DrawStaticDeadlockDot(rect);
                }

                if (tile == TileKind.Goal)
                {
                    DrawGoalTile(rect, x + y);
                }
            }
        }

        // 2. Walls (drawn after floor shadows so 2.5D caps sit cleanly above ground)
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                if (board.GetTile(new GridPos(x, y)) != TileKind.Wall)
                {
                    continue;
                }
                var rect = TileRect(x, y);
                DrawTextureRect(atlas.Wall, rect, tile: false);
            }
        }

        // 3. Click-to-move BFS preview path
        if (_hoverPath is { Count: > 0 })
        {
            DrawPreviewPath(board.Player, _hoverPath);
        }

        // 4. Hint arrow if active
        if (_hintDirection.HasValue)
        {
            DrawHintArrow(board.Player, _hintDirection.Value);
        }

        // 5. Dust puff particles (below/around pushed crates)
        DrawDustPuffs();

        // 6. Crates (sorted slightly back-to-front for natural 2.5D feel)
        var sortedBoxes = new List<GridPos>(board.Boxes);
        sortedBoxes.Sort((a, b) =>
        {
            int cy = a.Y.CompareTo(b.Y);
            return cy != 0 ? cy : a.X.CompareTo(b.X);
        });
        foreach (var box in sortedBoxes)
        {
            var vp = _visualBoxes.TryGetValue(box, out var cur) ? cur : new GodotVec2(box.X, box.Y);
            var rect = new Rect2(_boardOrigin.X + vp.X * _tileSize, _boardOrigin.Y + vp.Y * _tileSize, _tileSize, _tileSize);
            bool onGoal = board.IsGoal(box);
            bool deadlocked = ShowDeadlockWarnings && !onGoal && deadlockedBoxes.Contains(box);
            DrawBoxTile(atlas, rect, onGoal, deadlocked);
        }

        // 7. Articulated warehouse operator with rotating dashed focus ring
        var playerRect = new Rect2(_boardOrigin.X + _visualPlayer.X * _tileSize, _boardOrigin.Y + _visualPlayer.Y * _tileSize, _tileSize, _tileSize);
        bool pushingActive = !ReducedMotion && _pushExtend > 0.05f && _pushDir == board.Facing;
        DrawPlayerTile(playerRect, board.Facing, pushingActive ? _pushExtend : 0f);
    }

    private Rect2 TileRect(int x, int y) =>
        new(_boardOrigin.X + x * _tileSize, _boardOrigin.Y + y * _tileSize, _tileSize, _tileSize);

    private static bool IsWallAt(SokobanBoard board, int x, int y)
    {
        var p = new GridPos(x, y);
        return board.IsInBounds(p) && board.GetTile(p) == TileKind.Wall;
    }

    private void DrawWallCastShadow(SokobanBoard board, int x, int y, Rect2 rect)
    {
        bool wallN = IsWallAt(board, x, y - 1);
        bool wallW = IsWallAt(board, x - 1, y);
        bool wallNW = IsWallAt(board, x - 1, y - 1);

        if (!wallN && !wallW && !wallNW)
        {
            return;
        }

        float shadowDepth = _tileSize * 0.24f;
        const int bands = 4;

        if (wallN)
        {
            for (int i = 0; i < bands; i++)
            {
                float t0 = i / (float)bands;
                float bandH = shadowDepth / bands;
                float alpha = (1f - t0) * (1f - t0) * 0.36f;
                DrawRect(
                    new Rect2(rect.Position.X, rect.Position.Y + t0 * shadowDepth, rect.Size.X, bandH + 0.5f),
                    new Color(0, 0, 0, alpha));
            }
        }

        if (wallW)
        {
            for (int i = 0; i < bands; i++)
            {
                float t0 = i / (float)bands;
                float bandW = shadowDepth / bands;
                float alpha = (1f - t0) * (1f - t0) * 0.28f;
                DrawRect(
                    new Rect2(rect.Position.X + t0 * shadowDepth, rect.Position.Y, bandW + 0.5f, rect.Size.Y),
                    new Color(0, 0, 0, alpha));
            }
        }

        if (wallNW && !wallN && !wallW)
        {
            // Soft triangular/square corner shadow cast diagonally SE
            for (int i = 0; i < 3; i++)
            {
                float s = shadowDepth * (1f - i * 0.25f);
                float alpha = 0.08f + i * 0.06f;
                DrawRect(new Rect2(rect.Position.X, rect.Position.Y, s, s), new Color(0, 0, 0, alpha));
            }
        }
    }

    private void DrawGoalTile(Rect2 rect, int phaseSeed)
    {
        float inset = _tileSize * 0.13f;
        var inner = new Rect2(rect.Position.X + inset, rect.Position.Y + inset, rect.Size.X - inset * 2f, rect.Size.Y - inset * 2f);
        var center = rect.GetCenter();

        // Recessed dark pad bevel
        DrawRect(inner, new Color(0, 0, 0, 0.32f));
        var plateInset = MathF.Max(2f, _tileSize * 0.03f);
        var plate = new Rect2(inner.Position + new GodotVec2(plateInset, plateInset), inner.Size - new GodotVec2(plateInset * 2f, plateInset * 2f));
        DrawRect(plate, _palette.GoalFill);

        // Recessed top-left inner shadow + bottom-right catch light
        DrawLine(inner.Position, new GodotVec2(inner.End.X, inner.Position.Y), new Color(0, 0, 0, 0.55f), 2f);
        DrawLine(inner.Position, new GodotVec2(inner.Position.X, inner.End.Y), new Color(0, 0, 0, 0.55f), 2f);
        DrawLine(new GodotVec2(inner.Position.X, inner.End.Y), inner.End, _palette.GoalBorder with { A = 0.45f }, 1.5f);
        DrawLine(new GodotVec2(inner.End.X, inner.Position.Y), inner.End, _palette.GoalBorder with { A = 0.45f }, 1.5f);

        // Crisp recessed frame
        DrawRect(inner, _palette.GoalBorder with { A = 0.80f }, filled: false, width: MathF.Max(1.6f, _tileSize * 0.035f));

        // Animated pulse ring (respects ReducedMotion)
        float pulsePhase = ReducedMotion ? 0.45f : ((_animTime * 0.85f + phaseSeed * 0.13f) % 1.0f);
        float ringR = _tileSize * (ReducedMotion ? 0.25f : (0.16f + pulsePhase * 0.22f));
        float ringAlpha = ReducedMotion ? 0.45f : (1f - pulsePhase) * 0.65f;
        DrawArc(center, ringR, 0f, MathF.Tau, 24, _palette.GoalBorder with { A = ringAlpha }, MathF.Max(1.6f, _tileSize * 0.032f), true);

        // Multi-layered central diamond emblem (accessible non-color shape cue)
        float rOuter = _tileSize * 0.19f;
        float rInner = _tileSize * 0.095f;
        var outerPts = new GodotVec2[]
        {
            new(center.X, center.Y - rOuter),
            new(center.X + rOuter, center.Y),
            new(center.X, center.Y + rOuter),
            new(center.X - rOuter, center.Y)
        };
        var innerPts = new GodotVec2[]
        {
            new(center.X, center.Y - rInner),
            new(center.X + rInner, center.Y),
            new(center.X, center.Y + rInner),
            new(center.X - rInner, center.Y)
        };
        DrawColoredPolygon(outerPts, _palette.GoalBorder.Lightened(0.12f) with { A = 0.72f });
        DrawPolyline(new[] { outerPts[0], outerPts[1], outerPts[2], outerPts[3], outerPts[0] }, _palette.GoalBorder.Lightened(0.35f), 1.4f, true);
        DrawColoredPolygon(innerPts, Colors.White with { A = 0.70f });

        // Corner calibration ticks
        float tick = _tileSize * 0.07f;
        var tc = _palette.GoalBorder.Lightened(0.2f);
        DrawLine(inner.Position, inner.Position + new GodotVec2(tick, 0), tc, 2f);
        DrawLine(inner.Position, inner.Position + new GodotVec2(0, tick), tc, 2f);
        DrawLine(new GodotVec2(inner.End.X, inner.Position.Y), new GodotVec2(inner.End.X - tick, inner.Position.Y), tc, 2f);
        DrawLine(new GodotVec2(inner.End.X, inner.Position.Y), new GodotVec2(inner.End.X, inner.Position.Y + tick), tc, 2f);
        DrawLine(new GodotVec2(inner.Position.X, inner.End.Y), new GodotVec2(inner.Position.X + tick, inner.End.Y), tc, 2f);
        DrawLine(new GodotVec2(inner.Position.X, inner.End.Y), new GodotVec2(inner.Position.X, inner.End.Y - tick), tc, 2f);
        DrawLine(inner.End, inner.End - new GodotVec2(tick, 0), tc, 2f);
        DrawLine(inner.End, inner.End - new GodotVec2(0, tick), tc, 2f);
    }

    private void DrawStaticDeadlockDot(Rect2 rect)
    {
        var c = rect.GetCenter();
        float r = MathF.Max(3.5f, _tileSize * 0.08f);
        var col = _palette.Critical with { A = 0.55f };
        DrawArc(c, r * 1.45f, 0f, MathF.Tau, 12, col with { A = 0.30f }, 1.2f, true);
        DrawLine(c + new GodotVec2(-r, -r), c + new GodotVec2(r, r), col, 2f, true);
        DrawLine(c + new GodotVec2(r, -r), c + new GodotVec2(-r, r), col, 2f, true);
    }

    private void DrawBoxTile(SokobanSpriteAtlas.AtlasSet atlas, Rect2 rect, bool onGoal, bool deadlocked)
    {
        // Sprite texture includes a small 4px glow margin on a 96px canvas (~4.16%)
        float pad = _tileSize * 0.04f;
        var crateRect = new Rect2(rect.Position.X + pad, rect.Position.Y + pad, rect.Size.X - pad * 2f, rect.Size.Y - pad * 2f);

        // Soft grounding drop shadow under crate
        float bodyInset = _tileSize * 0.08f;
        var shadowRect = new Rect2(
            rect.Position.X + bodyInset + _tileSize * 0.045f,
            rect.Position.Y + bodyInset + _tileSize * 0.065f,
            rect.Size.X - bodyInset * 2f,
            rect.Size.Y - bodyInset * 2f);
        DrawRect(shadowRect, new Color(0, 0, 0, 0.42f));

        // Ambient glow behind locked crate on goal
        if (onGoal)
        {
            float glowPulse = ReducedMotion ? 0.55f : (0.50f + 0.16f * MathF.Sin(_animTime * 3.2f));
            var glowRect = new Rect2(
                crateRect.Position - new GodotVec2(_tileSize * 0.03f, _tileSize * 0.03f),
                crateRect.Size + new GodotVec2(_tileSize * 0.06f, _tileSize * 0.06f));
            DrawRect(glowRect, _palette.BoxOnGoalBorder with { A = 0.20f * glowPulse });
        }

        // Textured procedural crate sprite
        var tex = deadlocked
            ? atlas.CrateDeadlocked
            : (onGoal ? atlas.CrateOnGoal : atlas.CrateNormal);
        DrawTextureRect(tex, crateRect, tile: false);

        // Animated warning pulse outline for deadlocked crates (static when ReducedMotion)
        if (deadlocked)
        {
            float pulse = ReducedMotion ? 0.9f : (0.55f + 0.45f * MathF.Sin(_animTime * 7.5f));
            var outlineRect = new Rect2(
                rect.Position.X + bodyInset,
                rect.Position.Y + bodyInset,
                rect.Size.X - bodyInset * 2f,
                rect.Size.Y - bodyInset * 2f);
            var alertCol = _palette.Critical.Lerp(Colors.White, 0.30f * pulse);
            DrawRect(outlineRect, alertCol with { A = 0.55f + 0.45f * pulse }, filled: false, width: MathF.Max(2.2f, _tileSize * 0.055f));
        }
    }

    private void DrawPlayerTile(Rect2 rect, Direction facing, float pushExtend)
    {
        var center = rect.GetCenter();
        var dir = DirectionVector(facing);
        var perp = new GodotVec2(-dir.Y, dir.X);
        float s = _tileSize;
        bool hc = _palette.Id == SokobanPaletteId.HighContrast;

        // Rotating dashed focus ring around operator (respects ReducedMotion)
        float ringRadius = s * 0.44f;
        float baseAngle = ReducedMotion ? 0f : _animTime * 1.4f;
        const int segments = 10;
        float step = MathF.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float a0 = baseAngle + i * step;
            float a1 = a0 + step * 0.58f;
            DrawArc(center, ringRadius, a0, a1, 6, _palette.Primary, MathF.Max(2f, s * 0.038f), true);
        }

        // Subtle forward lean when pushing a crate
        var bodyCenter = center + dir * (s * 0.055f * pushExtend);

        // Soft elliptical ground shadow offset SE
        DrawEllipse(bodyCenter + new GodotVec2(s * 0.04f, s * 0.08f), s * 0.28f, s * 0.23f, new Color(0, 0, 0, 0.42f));

        // Boots / stride feet peeking out under vest during movement
        float stride = ReducedMotion ? 0f : MathF.Sin(_animTime * 24f) * _strideAmount * s * 0.07f;
        var bootCol = new Color("#1E293B");
        DrawCircle(bodyCenter - dir * (s * 0.06f) + perp * (s * 0.13f) + dir * stride, s * 0.072f, bootCol);
        DrawCircle(bodyCenter - dir * (s * 0.06f) - perp * (s * 0.13f) - dir * stride, s * 0.072f, bootCol);

        // Color palette for warehouse operator gear
        Color vestCol = _palette.Id switch
        {
            SokobanPaletteId.LogisticsP31 => new Color("#22D3EE"),
            SokobanPaletteId.HighContrast => new Color("#FDE047"),
            _ => new Color("#F97316") // Classic high-vis safety orange vest
        };
        Color vestDark = vestCol.Darkened(0.32f);
        Color helmetCol = _palette.Id switch
        {
            SokobanPaletteId.HighContrast => new Color("#FFFFFF"),
            SokobanPaletteId.LogisticsP31 => new Color("#FACC15"),
            _ => new Color("#FACC15") // Industrial safety yellow hard hat
        };
        Color sleeveCol = _palette.PlayerBody.Darkened(0.18f);
        Color gloveCol = hc ? new Color("#22D3EE") : new Color("#E2E8F0");
        Color stripeCol = hc ? new Color("#000000") : new Color(0.95f, 0.98f, 0.85f, 0.92f);

        // Direction-facing articulated arms (reach further forward when pushing!)
        float armReach = s * (0.21f + pushExtend * 0.15f);
        float armSpread = s * (0.235f - pushExtend * 0.025f);
        float shoulderFwd = s * 0.03f;

        for (int side = -1; side <= 1; side += 2)
        {
            var shoulder = bodyCenter + perp * (side * s * 0.21f) + dir * shoulderFwd;
            var hand = bodyCenter + perp * (side * armSpread) + dir * armReach;
            // Arm outline + sleeve
            DrawLine(shoulder, hand, new Color(0, 0, 0, 0.55f), MathF.Max(3.5f, s * 0.13f), true);
            DrawLine(shoulder, hand, sleeveCol, MathF.Max(2.5f, s * 0.095f), true);
            // Gloved hand
            DrawCircle(hand, s * 0.068f, new Color(0, 0, 0, 0.55f));
            DrawCircle(hand, s * 0.054f, gloveCol);
        }

        // Torso / high-vis safety vest shoulders (rounded capsule along perp axis)
        var shoulderL = bodyCenter + perp * (s * 0.16f) - dir * (s * 0.03f);
        var shoulderR = bodyCenter - perp * (s * 0.16f) - dir * (s * 0.03f);
        float torsoW = s * 0.28f;
        DrawLine(shoulderL, shoulderR, new Color(0, 0, 0, 0.55f), torsoW + 3f, true);
        DrawLine(shoulderL, shoulderR, vestDark, torsoW, true);
        DrawLine(shoulderL + dir * (s * 0.015f), shoulderR + dir * (s * 0.015f), vestCol, torsoW * 0.82f, true);

        // Reflective shoulder stripes across safety vest
        for (int side = -1; side <= 1; side += 2)
        {
            var stA = bodyCenter + perp * (side * s * 0.145f) - dir * (s * 0.11f);
            var stB = bodyCenter + perp * (side * s * 0.145f) + dir * (s * 0.08f);
            DrawLine(stA, stB, stripeCol, MathF.Max(2f, s * 0.036f), true);
        }

        // Hard hat brim facing forward
        var headCenter = bodyCenter + dir * (s * 0.03f);
        var brimCenter = headCenter + dir * (s * 0.095f);
        float hatR = s * 0.185f;
        DrawCircle(brimCenter, hatR * 0.88f, new Color(0, 0, 0, 0.42f));
        DrawCircle(brimCenter, hatR * 0.80f, helmetCol.Darkened(0.24f));

        // Hard hat dome
        DrawCircle(headCenter, hatR + 1.5f, new Color(0, 0, 0, 0.58f));
        DrawCircle(headCenter, hatR, helmetCol.Darkened(0.14f));
        DrawCircle(headCenter + new GodotVec2(-s * 0.018f, -s * 0.018f), hatR * 0.82f, helmetCol);

        // Central structural ridge rib along facing axis
        var ribBack = headCenter - dir * (hatR * 0.78f);
        var ribFront = headCenter + dir * (hatR * 0.82f);
        DrawLine(ribBack, ribFront, helmetCol.Darkened(0.28f), MathF.Max(2.2f, s * 0.068f), true);
        DrawLine(ribBack + new GodotVec2(-1f, -1f), ribFront + new GodotVec2(-1f, -1f), helmetCol.Lightened(0.32f), MathF.Max(1.4f, s * 0.034f), true);

        // Crisp specular highlight arc on upper-left of hard hat
        var specCenter = headCenter + new GodotVec2(-s * 0.052f, -s * 0.055f);
        DrawCircle(specCenter, hatR * 0.28f, Colors.White with { A = 0.78f });
        DrawCircle(specCenter + new GodotVec2(-s * 0.01f, -s * 0.01f), hatR * 0.13f, Colors.White with { A = 0.95f });

        // Subtle crisp outline on hard hat
        DrawArc(headCenter, hatR, 0f, MathF.Tau, 24, helmetCol.Darkened(0.45f), MathF.Max(1.2f, s * 0.024f), true);
    }

    private void DrawEllipse(GodotVec2 center, float rx, float ry, Color color)
    {
        const int segs = 18;
        var pts = new GodotVec2[segs];
        for (int i = 0; i < segs; i++)
        {
            float a = i * MathF.Tau / segs;
            pts[i] = new GodotVec2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry);
        }
        DrawColoredPolygon(pts, color);
    }

    private void DrawDustPuffs()
    {
        foreach (var p in _dustPuffs)
        {
            float t = Mathf.Clamp(p.Life / MathF.Max(0.01f, p.MaxLife), 0f, 1f);
            var screenPos = _boardOrigin + p.Pos * _tileSize;
            float r = p.Radius * _tileSize;
            DrawCircle(screenPos, r, p.Tint with { A = t * 0.48f });
            DrawCircle(screenPos + new GodotVec2(-r * 0.18f, -r * 0.18f), r * 0.55f, Colors.White with { A = t * 0.24f });
        }
    }

    private void DrawPreviewPath(GridPos start, IReadOnlyList<Direction> path)
    {
        var cur = start;
        var prevScreen = _boardOrigin + new GodotVec2(cur.X + 0.5f, cur.Y + 0.5f) * _tileSize;
        foreach (var dir in path)
        {
            cur = cur.Move(dir);
            var nextScreen = _boardOrigin + new GodotVec2(cur.X + 0.5f, cur.Y + 0.5f) * _tileSize;
            DrawLine(prevScreen, nextScreen, _palette.Accent with { A = 0.72f }, MathF.Max(2.5f, _tileSize * 0.055f), true);
            DrawCircle(nextScreen, MathF.Max(3f, _tileSize * 0.075f), _palette.Accent with { A = 0.88f });
            prevScreen = nextScreen;
        }
        // Subtle target ring at end of path
        DrawArc(prevScreen, MathF.Max(6f, _tileSize * 0.18f), 0f, MathF.Tau, 18, _palette.Accent, 2f, true);
    }

    private void DrawHintArrow(GridPos player, Direction dir)
    {
        var start = _boardOrigin + new GodotVec2(player.X + 0.5f, player.Y + 0.5f) * _tileSize;
        var dv = DirectionVector(dir);
        var perp = new GodotVec2(-dv.Y, dv.X);
        var end = start + dv * (_tileSize * 0.92f);

        // Glow backing line
        DrawLine(start, end, _palette.Warning with { A = 0.35f }, MathF.Max(7f, _tileSize * 0.16f), true);
        DrawLine(start, end, _palette.Warning, MathF.Max(3.5f, _tileSize * 0.085f), true);

        // Arrowhead chevron
        float headLen = _tileSize * 0.22f;
        var tip = end + dv * (_tileSize * 0.10f);
        var left = end - dv * (headLen * 0.45f) + perp * (headLen * 0.65f);
        var right = end - dv * (headLen * 0.45f) - perp * (headLen * 0.65f);
        DrawColoredPolygon(new[] { tip, left, right }, _palette.Warning);

        if (_font != null)
        {
            var labelPos = end + new GodotVec2(10, 5);
            DrawRect(new Rect2(labelPos + new GodotVec2(-4, -14), new GodotVec2(50, 19)), new Color(0, 0, 0, 0.72f));
            DrawString(_font, labelPos, "PISTA", HorizontalAlignment.Left, -1, 13, _palette.Warning);
        }
    }

    private static GodotVec2 DirectionVector(Direction dir) => dir switch
    {
        Direction.Up => new GodotVec2(0, -1),
        Direction.Down => new GodotVec2(0, 1),
        Direction.Left => new GodotVec2(-1, 0),
        _ => new GodotVec2(1, 0)
    };
}
