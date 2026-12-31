using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Tetris.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Tetris.GodotUi;

public partial class TetrisBoardCanvas : Control
{
    private TetrisPalette _palette = GameTheme.NeonArcade;
    private TetrisSnapshot? _snapshot;
    private bool _showGhost = true;
    private bool _showPatterns = true;
    private bool _reducedMotion;
    private float _uiScale = 1.0f;
    private double _bestSprintSeconds;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
    }

    public void ApplyPalette(TetrisPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void SetDisplayOptions(bool showGhost, bool showPatterns, bool reducedMotion, float uiScale, double bestSprintSeconds)
    {
        _showGhost = showGhost;
        _showPatterns = showPatterns;
        _reducedMotion = reducedMotion;
        _uiScale = Mathf.Clamp(uiScale, 1.0f, 2.0f);
        _bestSprintSeconds = bestSprintSeconds;
        QueueRedraw();
    }

    public void UpdateSnapshot(TetrisSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Bg, filled: true);

        const int cols = TetrisSession.Columns;
        const int rows = TetrisSession.VisibleRows;
        float margin = 16f;
        float sideUnits = 6.2f; // Hold + Next panels relative to cell size
        float gapUnits = 0.8f;
        float totalWidthUnits = cols + (sideUnits * 2f) + (gapUnits * 2f);

        float maxCellH = Math.Max(10f, (Size.Y - (margin * 2f)) / rows);
        float maxCellW = Math.Max(10f, (Size.X - (margin * 2f)) / totalWidthUnits);
        float cell = Math.Min(maxCellH, maxCellW);

        float boardW = cell * cols;
        float boardH = cell * rows;
        float sideW = cell * sideUnits;
        float gap = cell * gapUnits;
        float totalW = boardW + (sideW * 2f) + (gap * 2f);

        float originX = (Size.X - totalW) * 0.5f;
        float originY = (Size.Y - boardH) * 0.5f;

        var leftRect = new Rect2(originX, originY, sideW, boardH);
        var boardRect = new Rect2(originX + sideW + gap, originY, boardW, boardH);
        var rightRect = new Rect2(boardRect.End.X + gap, originY, sideW, boardH);

        DrawSidePanelLeft(leftRect, cell);
        DrawBoard(boardRect, cell, cols, rows);
        DrawSidePanelRight(rightRect, cell);
    }

    private void DrawBoard(Rect2 boardRect, float cell, int cols, int rows)
    {
        DrawRect(boardRect, _palette.Surface, filled: true);

        // Cuadrícula sutil
        for (int c = 1; c < cols; c++)
        {
            float x = boardRect.Position.X + (c * cell);
            DrawLine(new GodotVec2(x, boardRect.Position.Y), new GodotVec2(x, boardRect.End.Y), _palette.GridLine, 1f);
        }
        for (int r = 1; r < rows; r++)
        {
            float y = boardRect.Position.Y + (r * cell);
            DrawLine(new GodotVec2(boardRect.Position.X, y), new GodotVec2(boardRect.End.X, y), _palette.GridLine, 1f);
        }

        if (_snapshot != null)
        {
            var clearingSet = _snapshot.ClearingRows.Count > 0 ? _snapshot.ClearingRows.ToHashSet() : null;

            // Bloques fijados
            for (int r = 0; r < rows; r++)
            {
                bool isClearing = clearingSet != null && clearingSet.Contains(r);
                for (int c = 0; c < cols; c++)
                {
                    var piece = _snapshot.VisibleBoard[(r * cols) + c];
                    if (!piece.HasValue)
                    {
                        continue;
                    }

                    var rect = new Rect2(boardRect.Position.X + (c * cell), boardRect.Position.Y + (r * cell), cell, cell);
                    if (isClearing)
                    {
                        Color flash = _reducedMotion ? _palette.Accent : Colors.White;
                        DrawRect(rect.Grow(-1f), flash, filled: true);
                    }
                    else
                    {
                        DrawBlock(rect, piece.Value, cell, alpha: 1f);
                    }
                }
            }

            // Ghost piece
            if (_showGhost && _snapshot.Active != null && _snapshot.Phase == GamePhase.Playing)
            {
                Color ghostCol = _palette.GetPieceColor(_snapshot.Active.Type);
                ghostCol = new Color(ghostCol.R, ghostCol.G, ghostCol.B, 0.22f);
                Color ghostBorder = new Color(_palette.GhostColor.R, _palette.GhostColor.G, _palette.GhostColor.B, 0.65f);
                foreach (var cellPos in _snapshot.GhostCells)
                {
                    if (cellPos.Row < 0 || cellPos.Row >= rows)
                    {
                        continue;
                    }
                    var rect = new Rect2(boardRect.Position.X + (cellPos.Col * cell), boardRect.Position.Y + (cellPos.Row * cell), cell, cell).Grow(-1.5f);
                    DrawRect(rect, ghostCol, filled: true);
                    DrawRect(rect, ghostBorder, filled: false, width: 1.5f);
                }
            }

            // Pieza activa
            if (_snapshot.Active != null)
            {
                foreach (var cellPos in _snapshot.ActiveCells)
                {
                    if (cellPos.Row < 0 || cellPos.Row >= rows)
                    {
                        continue;
                    }
                    var rect = new Rect2(boardRect.Position.X + (cellPos.Col * cell), boardRect.Position.Y + (cellPos.Row * cell), cell, cell);
                    DrawBlock(rect, _snapshot.Active.Type, cell, alpha: 1f);
                }
            }

            // Cartel flotante (TETRIS!, T-SPIN!, COMBO, PERFECT CLEAR!)
            if (!string.IsNullOrEmpty(_snapshot.CalloutText) && _snapshot.CalloutTimer > 0.0)
            {
                Font? font = ThemeDB.FallbackFont;
                if (font != null)
                {
                    float alpha = _reducedMotion ? 1f : Mathf.Clamp((float)(_snapshot.CalloutTimer / 0.6), 0f, 1f);
                    int fSize = (int)Mathf.Clamp(cell * 0.72f, 14f, 34f);
                    float bannerY = boardRect.Position.Y + (boardRect.Size.Y * 0.36f);
                    var bgRect = new Rect2(boardRect.Position.X + 8f, bannerY - fSize - 8f, boardRect.Size.X - 16f, fSize + 22f);
                    DrawRect(bgRect, new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.85f * alpha), filled: true);
                    DrawRect(bgRect, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, alpha), filled: false, width: 2f);
                    DrawString(
                        font,
                        new GodotVec2(bgRect.Position.X, bannerY + 4f),
                        _snapshot.CalloutText,
                        HorizontalAlignment.Center,
                        bgRect.Size.X,
                        fSize,
                        new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, alpha));
                }
            }
        }

        DrawRect(boardRect, _palette.Border, filled: false, width: 2.5f);
    }

    private void DrawSidePanelLeft(Rect2 rect, float cell)
    {
        Font? font = ThemeDB.FallbackFont;
        int titleSize = (int)Mathf.Clamp(cell * 0.48f, 12f, 22f);
        int valueSize = (int)Mathf.Clamp(cell * 0.66f, 14f, 28f);

        // Caja HOLD
        float holdH = cell * 4.4f;
        var holdBox = new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, holdH);
        DrawRect(holdBox, _palette.Surface, filled: true);
        DrawRect(holdBox, _palette.Border, filled: false, width: 2f);
        if (font != null)
        {
            DrawString(font, new GodotVec2(holdBox.Position.X, holdBox.Position.Y + titleSize + 8f), "HOLD (C)", HorizontalAlignment.Center, holdBox.Size.X, titleSize, _palette.Accent);
        }

        if (_snapshot?.HoldPiece is TetrominoType held)
        {
            float alpha = _snapshot.CanHold ? 1f : 0.42f;
            DrawMiniPiece(new Rect2(holdBox.Position.X + 8f, holdBox.Position.Y + titleSize + 14f, holdBox.Size.X - 16f, holdBox.Size.Y - titleSize - 22f), held, cell * 0.72f, alpha);
        }

        // Tarjeta de estadísticas
        float statsY = holdBox.End.Y + (cell * 0.6f);
        var statsBox = new Rect2(rect.Position.X, statsY, rect.Size.X, rect.End.Y - statsY);
        DrawRect(statsBox, _palette.Surface, filled: true);
        DrawRect(statsBox, _palette.Border, filled: false, width: 1.5f);

        if (font == null || _snapshot == null)
        {
            return;
        }

        float y = statsBox.Position.Y + titleSize + 14f;
        float step = (valueSize + titleSize) * 1.05f;
        DrawStat(font, statsBox, ref y, step, titleSize, valueSize, "PUNTOS", $"{_snapshot.Score:N0}", _palette.Accent);
        DrawStat(font, statsBox, ref y, step, titleSize, valueSize, "NIVEL", $"{_snapshot.Level}", _palette.Text);

        string linesTxt = _snapshot.TargetLines > 0
            ? $"{_snapshot.Lines} / {_snapshot.TargetLines}"
            : $"{_snapshot.Lines}";
        DrawStat(font, statsBox, ref y, step, titleSize, valueSize, "LÍNEAS", linesTxt, _palette.Text);

        string timeVal = _snapshot.Mode == TetrisMode.Ultra2Min
            ? FormatTime(_snapshot.RemainingSeconds)
            : FormatTime(_snapshot.ElapsedSeconds);
        Color timeCol = _snapshot.Mode == TetrisMode.Ultra2Min && _snapshot.RemainingSeconds <= 15.0
            ? _palette.Danger
            : _palette.Text;
        DrawStat(font, statsBox, ref y, step, titleSize, valueSize, _snapshot.Mode == TetrisMode.Ultra2Min ? "RESTANTE" : "TIEMPO", timeVal, timeCol);

        if (_snapshot.Combo > 0)
        {
            DrawStat(font, statsBox, ref y, step, titleSize, valueSize, "COMBO", $"x{_snapshot.Combo + 1}", _palette.Success);
        }
        if (_snapshot.BackToBack)
        {
            DrawString(font, new GodotVec2(statsBox.Position.X, Math.Min(statsBox.End.Y - 12f, y + titleSize)), "B2B ACTIVO (×1.5)", HorizontalAlignment.Center, statsBox.Size.X, titleSize - 1, _palette.Success);
        }
    }

    private void DrawSidePanelRight(Rect2 rect, float cell)
    {
        Font? font = ThemeDB.FallbackFont;
        int titleSize = (int)Mathf.Clamp(cell * 0.48f, 12f, 22f);
        int valueSize = (int)Mathf.Clamp(cell * 0.56f, 12f, 24f);

        float nextH = cell * 14.5f;
        var nextBox = new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, nextH);
        DrawRect(nextBox, _palette.Surface, filled: true);
        DrawRect(nextBox, _palette.Border, filled: false, width: 2f);

        if (font != null)
        {
            DrawString(font, new GodotVec2(nextBox.Position.X, nextBox.Position.Y + titleSize + 8f), "SIGUIENTES", HorizontalAlignment.Center, nextBox.Size.X, titleSize, _palette.Accent);
        }

        if (_snapshot != null)
        {
            float slotTop = nextBox.Position.Y + titleSize + 18f;
            float slotH = (nextBox.Size.Y - titleSize - 26f) / TetrisSession.PreviewCount;
            for (int i = 0; i < _snapshot.NextQueue.Count; i++)
            {
                var slot = new Rect2(nextBox.Position.X + 8f, slotTop + (i * slotH), nextBox.Size.X - 16f, slotH);
                float miniCell = Math.Min(cell * 0.65f, slotH * 0.34f);
                DrawMiniPiece(slot, _snapshot.NextQueue[i], miniCell, 1f);
            }
        }

        // Récord del modo
        float recY = nextBox.End.Y + (cell * 0.6f);
        var recBox = new Rect2(rect.Position.X, recY, rect.Size.X, rect.End.Y - recY);
        DrawRect(recBox, _palette.Surface, filled: true);
        DrawRect(recBox, _palette.Border, filled: false, width: 1.5f);

        if (font != null && _snapshot != null)
        {
            string recLabel = _snapshot.Mode == TetrisMode.Sprint40 ? "MEJOR SPRINT" : "RÉCORD";
            string recValue = _snapshot.Mode == TetrisMode.Sprint40
                ? (_bestSprintSeconds > 0.0 ? FormatTime(_bestSprintSeconds) : "--:--")
                : $"{_snapshot.HighScore:N0}";
            float y = recBox.Position.Y + titleSize + 16f;
            DrawStat(font, recBox, ref y, titleSize + valueSize + 8f, titleSize, valueSize, recLabel, recValue, _palette.Accent);

            string hint = "F1: Ayuda · Esc: Pausa";
            DrawString(font, new GodotVec2(recBox.Position.X, recBox.End.Y - 14f), hint, HorizontalAlignment.Center, recBox.Size.X, Math.Max(10, titleSize - 3), _palette.TextMuted);
        }
    }

    private void DrawStat(Font font, Rect2 box, ref float y, float step, int labelSize, int valSize, string label, string value, Color valColor)
    {
        if (y + valSize > box.End.Y - 8f)
        {
            return;
        }
        DrawString(font, new GodotVec2(box.Position.X, y), label, HorizontalAlignment.Center, box.Size.X, labelSize, _palette.TextMuted);
        DrawString(font, new GodotVec2(box.Position.X, y + valSize + 4f), value, HorizontalAlignment.Center, box.Size.X, valSize, valColor);
        y += step;
    }

    private void DrawMiniPiece(Rect2 slot, TetrominoType type, float cell, float alpha)
    {
        var cells = SrsTables.GetCells(type, 0);
        int minC = cells.Min(p => p.Col);
        int maxC = cells.Max(p => p.Col);
        int minR = cells.Min(p => p.Row);
        int maxR = cells.Max(p => p.Row);
        float w = (maxC - minC + 1) * cell;
        float h = (maxR - minR + 1) * cell;
        float startX = slot.Position.X + ((slot.Size.X - w) * 0.5f);
        float startY = slot.Position.Y + ((slot.Size.Y - h) * 0.5f);

        foreach (var p in cells)
        {
            var r = new Rect2(startX + ((p.Col - minC) * cell), startY + ((p.Row - minR) * cell), cell, cell);
            DrawBlock(r, type, cell, alpha);
        }
    }

    private void DrawBlock(Rect2 rect, TetrominoType type, float cell, float alpha)
    {
        Color baseColor = _palette.GetPieceColor(type);
        baseColor = new Color(baseColor.R, baseColor.G, baseColor.B, alpha);
        var inner = rect.Grow(-1f);
        DrawRect(inner, baseColor, filled: true);

        // Bisel claro superior-izquierdo y sombra inferior-derecha
        Color hi = new Color(1f, 1f, 1f, 0.36f * alpha);
        Color lo = new Color(0f, 0f, 0f, 0.38f * alpha);
        float bev = Math.Max(1.5f, cell * 0.12f);
        DrawLine(inner.Position, new GodotVec2(inner.End.X, inner.Position.Y), hi, bev);
        DrawLine(inner.Position, new GodotVec2(inner.Position.X, inner.End.Y), hi, bev);
        DrawLine(new GodotVec2(inner.Position.X, inner.End.Y), inner.End, lo, bev);
        DrawLine(new GodotVec2(inner.End.X, inner.Position.Y), inner.End, lo, bev);

        // Patrón geométrico único por pieza (accesibilidad para daltonismo / baja visión)
        if (!_showPatterns || cell < 12f)
        {
            return;
        }

        Color mark = new Color(0f, 0f, 0f, 0.38f * alpha);
        GodotVec2 center = inner.Position + (inner.Size * 0.5f);
        float r = inner.Size.X * 0.22f;
        switch (type)
        {
            case TetrominoType.I:
                DrawLine(new GodotVec2(inner.Position.X + 4f, center.Y), new GodotVec2(inner.End.X - 4f, center.Y), mark, 2f);
                break;
            case TetrominoType.O:
                DrawRect(new Rect2(center - new GodotVec2(r, r), new GodotVec2(r * 2f, r * 2f)), mark, filled: false, width: 1.8f);
                break;
            case TetrominoType.T:
                DrawCircle(center, r * 0.85f, mark);
                break;
            case TetrominoType.S:
                DrawLine(new GodotVec2(center.X - r, center.Y + r), new GodotVec2(center.X + r, center.Y - r), mark, 2f);
                break;
            case TetrominoType.Z:
                DrawLine(new GodotVec2(center.X - r, center.Y - r), new GodotVec2(center.X + r, center.Y + r), mark, 2f);
                break;
            case TetrominoType.J:
                DrawCircle(center + new GodotVec2(-r * 0.5f, r * 0.5f), r * 0.45f, mark);
                DrawCircle(center + new GodotVec2(r * 0.5f, -r * 0.5f), r * 0.45f, mark);
                break;
            case TetrominoType.L:
                DrawLine(new GodotVec2(center.X, inner.Position.Y + 4f), new GodotVec2(center.X, inner.End.Y - 4f), mark, 2f);
                break;
        }
    }

    private static string FormatTime(double seconds)
    {
        double clamped = Math.Max(0.0, seconds);
        int mins = (int)(clamped / 60.0);
        int secs = (int)(clamped % 60.0);
        return $"{mins:00}:{secs:00}";
    }
}
