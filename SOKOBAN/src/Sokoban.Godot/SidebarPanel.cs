using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Sokoban.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Sokoban.GodotUi;

public partial class SidebarPanel : PanelContainer
{
    private Label _levelTitle = null!;
    private Label _chapterLabel = null!;
    private Label _movesValue = null!;
    private Label _pushesValue = null!;
    private Label _boxesValue = null!;
    private Label _parValue = null!;
    private Label _timeValue = null!;
    private Label _starsValue = null!;
    private PanelContainer _deadlockBanner = null!;
    private Label _deadlockText = null!;
    private Button _undoBtn = null!;
    private Button _redoBtn = null!;
    private Button _replayBtn = null!;
    private Button _prevBtn = null!;
    private Button _nextBtn = null!;
    private VBoxContainer _chapterList = null!;

    private SokobanSession? _session;
    private SokobanPalette _palette = GameTheme.WarehouseIndustrial;
    private ChapterId? _listedChapter;
    private readonly Dictionary<int, Button> _levelButtons = new();

    public event Action? UndoRequested;
    public event Action? RedoRequested;
    public event Action? RestartRequested;
    public event Action? HintRequested;
    public event Action? ReplayRequested;
    public event Action? UndoDeadlockRequested;
    public event Action? LevelSelectRequested;
    public event Action<int>? LevelSelected;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(300, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        _chapterLabel = new Label { Text = "CAPÍTULO 1", ClipText = true };
        _chapterLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_chapterLabel);

        _levelTitle = new Label { Text = "#001/100 · Nivel", AutowrapMode = TextServer.AutowrapMode.Word };
        _levelTitle.AddThemeFontSizeOverride("font_size", 16);
        vbox.AddChild(_levelTitle);

        vbox.AddChild(new HSeparator());

        // Métricas en cuadrícula legible
        var metrics = new GridContainer { Columns = 2 };
        metrics.AddThemeConstantOverride("h_separation", 6);
        metrics.AddThemeConstantOverride("v_separation", 6);
        vbox.AddChild(metrics);

        _movesValue = AddMetricCard(metrics, "PASOS", "0");
        _pushesValue = AddMetricCard(metrics, "EMPUJES", "0");
        _boxesValue = AddMetricCard(metrics, "CAJAS EN META", "0/0");
        _parValue = AddMetricCard(metrics, "PAR ★★ / ★★★", "--");
        _timeValue = AddMetricCard(metrics, "TIEMPO", "00:00");
        _starsValue = AddMetricCard(metrics, "ESTRELLAS TOTAL", "0/300 ★");

        // Banner de alerta de deadlock
        _deadlockBanner = new PanelContainer { Visible = false };
        var deadVbox = new VBoxContainer();
        deadVbox.AddThemeConstantOverride("separation", 4);
        _deadlockBanner.AddChild(deadVbox);
        _deadlockText = new Label
        {
            Text = "⚠ Caja bloqueada (Deadlock)",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _deadlockText.AddThemeFontSizeOverride("font_size", 12);
        deadVbox.AddChild(_deadlockText);
        var fixDeadBtn = new Button { Text = "Deshacer bloqueo" };
        fixDeadBtn.Pressed += () => UndoDeadlockRequested?.Invoke();
        deadVbox.AddChild(fixDeadBtn);
        vbox.AddChild(_deadlockBanner);

        // Botones tácticos
        var undoRow = new HBoxContainer();
        undoRow.AddThemeConstantOverride("separation", 6);
        _undoBtn = new Button { Text = "Deshacer (Z)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _undoBtn.Pressed += () => UndoRequested?.Invoke();
        undoRow.AddChild(_undoBtn);
        _redoBtn = new Button { Text = "Rehacer (Y)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _redoBtn.Pressed += () => RedoRequested?.Invoke();
        undoRow.AddChild(_redoBtn);
        vbox.AddChild(undoRow);

        var actRow = new HBoxContainer();
        actRow.AddThemeConstantOverride("separation", 6);
        var restartBtn = new Button { Text = "Reiniciar (R)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        restartBtn.Pressed += () => RestartRequested?.Invoke();
        actRow.AddChild(restartBtn);
        var hintBtn = new Button { Text = "Pista (H)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hintBtn.Pressed += () => HintRequested?.Invoke();
        actRow.AddChild(hintBtn);
        vbox.AddChild(actRow);

        _replayBtn = new Button { Text = "Replay solución", Disabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _replayBtn.Pressed += () => ReplayRequested?.Invoke();
        vbox.AddChild(_replayBtn);

        var navRow = new HBoxContainer();
        navRow.AddThemeConstantOverride("separation", 6);
        _prevBtn = new Button { Text = "◀ Ant.", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _prevBtn.Pressed += () =>
        {
            if (_session != null && _session.CurrentLevelIndex > 0)
            {
                LevelSelected?.Invoke(_session.CurrentLevelIndex - 1);
            }
        };
        navRow.AddChild(_prevBtn);
        var levelsBtn = new Button { Text = "Niveles (L)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        levelsBtn.Pressed += () => LevelSelectRequested?.Invoke();
        navRow.AddChild(levelsBtn);
        _nextBtn = new Button { Text = "Sig. ▶", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _nextBtn.Pressed += () =>
        {
            if (_session != null && _session.CurrentLevelIndex < _session.Levels.Count - 1)
            {
                LevelSelected?.Invoke(_session.CurrentLevelIndex + 1);
            }
        };
        navRow.AddChild(_nextBtn);
        vbox.AddChild(navRow);

        vbox.AddChild(new HSeparator());

        var listTitle = new Label { Text = "NIVELES DEL CAPÍTULO (25)" };
        listTitle.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(listTitle);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _chapterList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _chapterList.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_chapterList);
        vbox.AddChild(scroll);
    }

    private static Label AddMetricCard(GridContainer grid, string label, string initialValue)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 1);
        panel.AddChild(box);
        var l = new Label { Text = label };
        l.AddThemeFontSizeOverride("font_size", 10);
        box.AddChild(l);
        var v = new Label { Text = initialValue };
        v.AddThemeFontSizeOverride("font_size", 16);
        box.AddChild(v);
        grid.AddChild(panel);
        return v;
    }

    public void BindSession(SokobanSession session)
    {
        _session = session;
        Refresh(forceRebuildList: true);
    }

    public void ApplyPalette(SokobanPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 8));
        _deadlockBanner.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Critical.Darkened(0.65f), palette.Critical, 2, 4, 6));
        _chapterLabel.Modulate = palette.TextMuted;
        Refresh(forceRebuildList: true);
    }

    public void Refresh(bool forceRebuildList = false, bool showDeadlockWarnings = true)
    {
        if (_session == null)
        {
            return;
        }

        var lvl = _session.CurrentLevel;
        _chapterLabel.Text = $"{lvl.ChapterLabel}  ·  Dif. {lvl.Difficulty}/5";
        _levelTitle.Text = _session.IsCustomLevel
            ? $"EDITOR · {lvl.Name}"
            : $"#{lvl.Number:000}/{_session.Levels.Count} · {lvl.Name}";
        _movesValue.Text = _session.Moves.ToString();
        _pushesValue.Text = _session.Pushes.ToString();
        _boxesValue.Text = $"{_session.Board.BoxesOnGoalCount()}/{_session.Board.Goals.Count}";
        _parValue.Text = _session.IsCustomLevel ? "LIBRE" : $"{lvl.ParMoves}p / {lvl.ParPushes}e";

        int mins = (int)(_session.ElapsedSeconds / 60);
        int secs = (int)(_session.ElapsedSeconds % 60);
        _timeValue.Text = $"{mins:00}:{secs:00}";
        _starsValue.Text = $"{_session.TotalStarsEarned()}/{_session.Levels.Count * 3} ★";

        _undoBtn.Disabled = !_session.CanUndo;
        _redoBtn.Disabled = !_session.CanRedo;
        _replayBtn.Disabled = string.IsNullOrEmpty(_session.LastSolutionMoves);
        _prevBtn.Disabled = _session.IsCustomLevel || _session.CurrentLevelIndex <= 0;
        _nextBtn.Disabled = _session.IsCustomLevel || _session.CurrentLevelIndex >= _session.Levels.Count - 1;

        bool hasDeadlock = showDeadlockWarnings && _session.ActiveDeadlocks.Count > 0 && !_session.IsSolved;
        _deadlockBanner.Visible = hasDeadlock;
        if (hasDeadlock)
        {
            _deadlockText.Text = $"⚠ {_session.ActiveDeadlocks.Count} caja(s) bloqueada(s)\n{_session.ActiveDeadlocks[0].Reason}";
        }

        if (forceRebuildList || _listedChapter != lvl.Chapter)
        {
            RebuildChapterList(lvl.Chapter);
        }
        else
        {
            UpdateChapterListStyles();
        }
    }

    private void RebuildChapterList(ChapterId chapter)
    {
        _listedChapter = chapter;
        foreach (var child in _chapterList.GetChildren())
        {
            child.QueueFree();
        }
        _levelButtons.Clear();

        if (_session == null)
        {
            return;
        }

        for (int i = 0; i < _session.Levels.Count; i++)
        {
            var lvl = _session.Levels[i];
            if (lvl.Chapter != chapter)
            {
                continue;
            }

            int idx = i;
            var btn = new Button
            {
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            btn.AddThemeFontSizeOverride("font_size", 12);
            btn.Pressed += () => LevelSelected?.Invoke(idx);
            _chapterList.AddChild(btn);
            _levelButtons[i] = btn;
        }

        UpdateChapterListStyles();
    }

    private void UpdateChapterListStyles()
    {
        if (_session == null)
        {
            return;
        }

        foreach (var (idx, btn) in _levelButtons)
        {
            var lvl = _session.Levels[idx];
            var p = _session.GetProgress(lvl.Id);
            string stars = p.BestStars > 0 ? new string('★', p.BestStars) + new string('☆', 3 - p.BestStars) : "☆☆☆";
            bool current = idx == _session.CurrentLevelIndex;
            btn.Text = $"{(current ? "▸ " : "")}{lvl.Number:000}. {lvl.Name}   {stars}";
            var border = current ? _palette.Primary : (p.Completed ? _palette.Accent : _palette.Border);
            var bg = current ? _palette.SurfaceElevated.Lightened(0.08f) : _palette.SurfaceElevated;
            btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(bg, border, current ? 2 : 1, 4, 6));
        }
    }
}
