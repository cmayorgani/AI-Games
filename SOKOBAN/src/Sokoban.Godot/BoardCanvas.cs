using System;
using System.Collections.Generic;
using Godot;
using Sokoban.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Sokoban.GodotUi;

public partial class BoardCanvas : Control
{
    private SokobanSession? _session;
    private SokobanPalette _palette = GameTheme.WarehouseIndustrial;
    private Font? _font;

    private float _zoom = 1.0f;
    private float _tileSize = 64f;
    private GodotVec2 _boardOrigin;

    private GodotVec2 _visualPlayer;
    private readonly Dictionary<GridPos, GodotVec2> _visualBoxes = new();
    private GridPos? _hoveredCell;
    private IReadOnlyList<Direction>? _hoverPath;
    private Direction? _hintDirection;
    private float _animTime;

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
        MouseExited += () =>
        {
            _hoveredCell = null;
            _hoverPath = null;
            QueueRedraw();
        };
    }

    public void BindSession(SokobanSession session, bool snapVisuals = true)
    {
        _session = session;
        _hintDirection = null;
        _hoverPath = null;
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

        if (outcome.Pushed && outcome.PushedBoxFrom.HasValue && outcome.PushedBoxTo.HasValue)
        {
            if (_visualBoxes.TryGetValue(outcome.PushedBoxFrom.Value, out var prevPos))
            {
                _visualBoxes.Remove(outcome.PushedBoxFrom.Value);
                _visualBoxes[outcome.PushedBoxTo.Value] = prevPos;
            }
            else
            {
                _visualBoxes[outcome.PushedBoxTo.Value] = new GodotVec2(outcome.PushedBoxFrom.Value.X, outcome.PushedBoxFrom.Value.Y);
            }
        }
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        bool needsRedraw = !ReducedMotion;
        _animTime += (float)delta;

        var targetPlayer = new GodotVec2(_session.Board.Player.X, _session.Board.Player.Y);
        if (ReducedMotion)
        {
            _visualPlayer = targetPlayer;
            _visualBoxes.Clear();
            foreach (var box in _session.Board.Boxes)
            {
                _visualBoxes[box] = new GodotVec2(box.X, box.Y);
            }
        }
        else
        {
            float t = 1f - MathF.Exp(-18f * (float)delta);
            if (_visualPlayer.DistanceTo(targetPlayer) > 0.002f)
            {
                _visualPlayer = _visualPlayer.Lerp(targetPlayer, t);
                needsRedraw = true;
            }
            else
            {
                _visualPlayer = targetPlayer;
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

        var board = _session.Board;
        float pad = 28f;
        float availW = MathF.Max(120f, Size.X - pad * 2f);
        float availH = MathF.Max(120f, Size.Y - pad * 2f);
        float baseTile = MathF.Min(availW / board.Width, availH / board.Height);
        _tileSize = Mathf.Clamp(baseTile * _zoom, 24f, 180f);

        float boardW = board.Width * _tileSize;
        float boardH = board.Height * _tileSize;
        _boardOrigin = new GodotVec2((Size.X - boardW) * 0.5f, (Size.Y - boardH) * 0.5f);

        var deadlockedBoxes = new HashSet<GridPos>();
        foreach (var d in _session.ActiveDeadlocks)
        {
            deadlockedBoxes.Add(d.Box);
        }

        // 1. Floor, walls & goals
        for (int y = 0; y < board.Height; y++)
        {
            for (int x = 0; x < board.Width; x++)
            {
                var pos = new GridPos(x, y);
                var tile = board.GetTile(pos);
                if (tile == TileKind.Void)
                {
                    continue;
                }

                var rect = new Rect2(_boardOrigin.X + x * _tileSize, _boardOrigin.Y + y * _tileSize, _tileSize, _tileSize);
                if (tile == TileKind.Wall)
                {
                    DrawWallTile(rect);
                }
                else
                {
                    Color floorColor = ((x + y) % 2 == 0) ? _palette.FloorA : _palette.FloorB;
                    DrawRect(rect, floorColor);

                    if (ShowGridLines)
                    {
                        DrawRect(rect, _palette.GridLine, filled: false, width: 1.0f);
                    }

                    if (ShowStaticDeadlockHints && tile == TileKind.Floor && _session.StaticDeadlockSquares.Contains(pos))
                    {
                        DrawStaticDeadlockDot(rect);
                    }

                    if (tile == TileKind.Goal)
                    {
                        DrawGoalTile(rect);
                    }
                }
            }
        }

        // 2. Click-to-move BFS preview path
        if (_hoverPath is { Count: > 0 })
        {
            DrawPreviewPath(board.Player, _hoverPath);
        }

        // 3. Hint arrow if active
        if (_hintDirection.HasValue)
        {
            DrawHintArrow(board.Player, _hintDirection.Value);
        }

        // 4. Boxes
        foreach (var box in board.Boxes)
        {
            var vp = _visualBoxes.TryGetValue(box, out var cur) ? cur : new GodotVec2(box.X, box.Y);
            var rect = new Rect2(_boardOrigin.X + vp.X * _tileSize, _boardOrigin.Y + vp.Y * _tileSize, _tileSize, _tileSize);
            bool onGoal = board.IsGoal(box);
            bool deadlocked = ShowDeadlockWarnings && !onGoal && deadlockedBoxes.Contains(box);
            DrawBoxTile(rect, onGoal, deadlocked);
        }

        // 5. Player with rotating dashed focus ring
        var playerRect = new Rect2(_boardOrigin.X + _visualPlayer.X * _tileSize, _boardOrigin.Y + _visualPlayer.Y * _tileSize, _tileSize, _tileSize);
        DrawPlayerTile(playerRect, board.Facing);
    }

    private void DrawWallTile(Rect2 rect)
    {
        DrawRect(rect, _palette.WallFill);
        float bevel = MathF.Max(3f, _tileSize * 0.12f);
        var topRect = new Rect2(rect.Position.X + bevel * 0.4f, rect.Position.Y + bevel * 0.4f, rect.Size.X - bevel * 0.8f, rect.Size.Y - bevel * 1.1f);
        DrawRect(topRect, _palette.WallTop);
        DrawRect(rect, _palette.WallBorder, filled: false, width: MathF.Max(1.2f, _tileSize * 0.03f));
        // Brick joint detail
        float midY = rect.Position.Y + rect.Size.Y * 0.5f;
        DrawLine(new GodotVec2(rect.Position.X + 4, midY), new GodotVec2(rect.End.X - 4, midY), _palette.WallFill, 1.5f);
    }

    private void DrawGoalTile(Rect2 rect)
    {
        float inset = _tileSize * 0.14f;
        var inner = new Rect2(rect.Position.X + inset, rect.Position.Y + inset, rect.Size.X - inset * 2f, rect.Size.Y - inset * 2f);
        DrawRect(inner, _palette.GoalFill);
        DrawRect(inner, _palette.GoalBorder, filled: false, width: MathF.Max(1.8f, _tileSize * 0.04f));

        // Central diamond (accessible non-color shape cue)
        var center = rect.GetCenter();
        float r = _tileSize * 0.19f;
        var pts = new GodotVec2[]
        {
            new(center.X, center.Y - r),
            new(center.X + r, center.Y),
            new(center.X, center.Y + r),
            new(center.X - r, center.Y)
        };
        DrawColoredPolygon(pts, _palette.GoalBorder.Lightened(0.15f) with { A = 0.65f });
    }

    private void DrawStaticDeadlockDot(Rect2 rect)
    {
        var c = rect.GetCenter();
        float r = MathF.Max(3f, _tileSize * 0.07f);
        DrawLine(c + new GodotVec2(-r, -r), c + new GodotVec2(r, r), _palette.Critical with { A = 0.45f }, 2f);
        DrawLine(c + new GodotVec2(r, -r), c + new GodotVec2(-r, r), _palette.Critical with { A = 0.45f }, 2f);
    }

    private void DrawBoxTile(Rect2 rect, bool onGoal, bool deadlocked)
    {
        float inset = _tileSize * 0.09f;
        var boxRect = new Rect2(rect.Position.X + inset, rect.Position.Y + inset, rect.Size.X - inset * 2f, rect.Size.Y - inset * 2f);

        Color fill = onGoal ? _palette.BoxOnGoalFill : _palette.BoxFill;
        Color border = onGoal ? _palette.BoxOnGoalBorder : _palette.BoxBorder;

        if (deadlocked)
        {
            float pulse = ReducedMotion ? 1.0f : (0.65f + 0.35f * MathF.Sin(_animTime * 7f));
            border = _palette.Critical.Lerp(new Color("#FFFFFF"), 0.25f * pulse);
        }

        // Subtle drop shadow
        var shadow = new Rect2(boxRect.Position + new GodotVec2(2f, 3f), boxRect.Size);
        DrawRect(shadow, new Color(0, 0, 0, 0.35f));

        DrawRect(boxRect, fill);
        DrawRect(boxRect, border, filled: false, width: MathF.Max(2.5f, _tileSize * (deadlocked ? 0.075f : 0.055f)));

        var c = boxRect.GetCenter();
        float s = boxRect.Size.X * 0.26f;

        if (deadlocked)
        {
            // Explicit X icon for deadlock (shape + color)
            DrawLine(c + new GodotVec2(-s, -s), c + new GodotVec2(s, s), _palette.Critical, MathF.Max(3f, _tileSize * 0.07f), true);
            DrawLine(c + new GodotVec2(s, -s), c + new GodotVec2(-s, s), _palette.Critical, MathF.Max(3f, _tileSize * 0.07f), true);
        }
        else if (onGoal)
        {
            // Explicit checkmark icon when locked onto goal
            DrawLine(c + new GodotVec2(-s * 0.9f, s * 0.05f), c + new GodotVec2(-s * 0.2f, s * 0.75f), Colors.White, MathF.Max(3f, _tileSize * 0.08f), true);
            DrawLine(c + new GodotVec2(-s * 0.2f, s * 0.75f), c + new GodotVec2(s * 0.95f, -s * 0.7f), Colors.White, MathF.Max(3f, _tileSize * 0.08f), true);
        }
        else
        {
            // Classic warehouse crate diagonal bracing
            float m = boxRect.Size.X * 0.16f;
            var p1 = boxRect.Position + new GodotVec2(m, m);
            var p2 = new GodotVec2(boxRect.End.X - m, boxRect.Position.Y + m);
            var p3 = boxRect.End - new GodotVec2(m, m);
            var p4 = new GodotVec2(boxRect.Position.X + m, boxRect.End.Y - m);
            DrawLine(p1, p3, border with { A = 0.65f }, 2f, true);
            DrawLine(p2, p4, border with { A = 0.65f }, 2f, true);
            DrawRect(new Rect2(p1, p3 - p1), border with { A = 0.45f }, filled: false, width: 1.5f);
        }
    }

    private void DrawPlayerTile(Rect2 rect, Direction facing)
    {
        var center = rect.GetCenter();
        float r = _tileSize * 0.30f;

        // Rotating dashed focus ring around player (respects ReducedMotion)
        float ringRadius = _tileSize * 0.43f;
        float baseAngle = ReducedMotion ? 0f : _animTime * 1.4f;
        const int segments = 10;
        float step = MathF.Tau / segments;
        for (int i = 0; i < segments; i++)
        {
            float a0 = baseAngle + i * step;
            float a1 = a0 + step * 0.58f;
            DrawArc(center, ringRadius, a0, a1, 6, _palette.Primary, MathF.Max(2f, _tileSize * 0.04f), true);
        }

        // Facing triangle / operator body
        DrawCircle(center, r, _palette.PlayerBody);
        DrawArc(center, r, 0, MathF.Tau, 24, _palette.PlayerAccent, MathF.Max(2f, _tileSize * 0.045f), true);

        GodotVec2 dirVec = facing switch
        {
            Direction.Up => new GodotVec2(0, -1),
            Direction.Down => new GodotVec2(0, 1),
            Direction.Left => new GodotVec2(-1, 0),
            _ => new GodotVec2(1, 0)
        };
        GodotVec2 perp = new(-dirVec.Y, dirVec.X);
        var tip = center + dirVec * (r * 0.92f);
        var left = center + dirVec * (r * 0.15f) + perp * (r * 0.48f);
        var right = center + dirVec * (r * 0.15f) - perp * (r * 0.48f);
        DrawColoredPolygon(new[] { tip, left, right }, _palette.Background);
    }

    private void DrawPreviewPath(GridPos start, IReadOnlyList<Direction> path)
    {
        var cur = start;
        var prevScreen = _boardOrigin + new GodotVec2(cur.X + 0.5f, cur.Y + 0.5f) * _tileSize;
        foreach (var dir in path)
        {
            cur = cur.Move(dir);
            var nextScreen = _boardOrigin + new GodotVec2(cur.X + 0.5f, cur.Y + 0.5f) * _tileSize;
            DrawLine(prevScreen, nextScreen, _palette.Accent with { A = 0.72f }, MathF.Max(2.5f, _tileSize * 0.06f), true);
            DrawCircle(nextScreen, MathF.Max(3f, _tileSize * 0.08f), _palette.Accent with { A = 0.85f });
            prevScreen = nextScreen;
        }
    }

    private void DrawHintArrow(GridPos player, Direction dir)
    {
        var start = _boardOrigin + new GodotVec2(player.X + 0.5f, player.Y + 0.5f) * _tileSize;
        GodotVec2 dv = dir switch
        {
            Direction.Up => new GodotVec2(0, -1),
            Direction.Down => new GodotVec2(0, 1),
            Direction.Left => new GodotVec2(-1, 0),
            _ => new GodotVec2(1, 0)
        };
        var end = start + dv * (_tileSize * 0.95f);
        DrawLine(start, end, _palette.Warning, MathF.Max(4f, _tileSize * 0.09f), true);
        DrawCircle(end, MathF.Max(5f, _tileSize * 0.11f), _palette.Warning);
        if (_font != null)
        {
            DrawString(_font, end + new GodotVec2(8, 6), "PISTA", HorizontalAlignment.Left, -1, 14, _palette.Warning);
        }
    }
}
