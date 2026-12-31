using System;
using System.Collections.Generic;
using Godot;
using Sokoban.GodotUi;
using Sokoban.Simulation;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private SokobanSession _session = null!;
    private SokobanPaletteId _paletteId = SokobanPaletteId.WarehouseIndustrial;
    private SokobanPalette _palette = GameTheme.WarehouseIndustrial;
    private float _uiScale = 1.0f;
    private bool _victoryShown;

    private readonly Queue<Direction> _autoWalkQueue = new();
    private double _autoWalkTimer;
    private bool _isReplaying;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private BoardCanvas _board = null!;
    private SidebarPanel _sidebar = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        _session = new SokobanSession(LevelCatalog.All, _settings.Progress);
        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();
        ApplyVisualSettings();
        ApplyPalette(_paletteId);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        _board.BindSession(_session, snapVisuals: true);
        _sidebar.BindSession(_session);
        ApplyUiScale(_uiScale, save: false);
        UpdateTopBar();
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var topPanel = new PanelContainer();
        _gameRoot.AddChild(topPanel);
        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "SOKOBAN v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_topStatus);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom de pantalla (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom global de pantalla (100%–200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom de pantalla (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        var levelsBtn = new Button { Text = "Niveles (L)" };
        levelsBtn.Pressed += OpenLevelSelect;
        topBar.AddChild(levelsBtn);

        var undoBtn = new Button { Text = "Deshacer (Z)" };
        undoBtn.Pressed += DoUndo;
        topBar.AddChild(undoBtn);

        var restartBtn = new Button { Text = "Reiniciar (R)" };
        restartBtn.Pressed += DoRestart;
        topBar.AddChild(restartBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Abrir guía completa (F1)" };
        helpBtn.Pressed += OpenInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        var body = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 6);
        _gameRoot.AddChild(body);

        _board = new BoardCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(320, 260)
        };
        _board.CellClicked += OnBoardCellClicked;
        body.AddChild(_board);

        _sidebar = new SidebarPanel();
        _sidebar.UndoRequested += DoUndo;
        _sidebar.RedoRequested += DoRedo;
        _sidebar.RestartRequested += DoRestart;
        _sidebar.HintRequested += ShowHint;
        _sidebar.ReplayRequested += StartReplayLastSolution;
        _sidebar.UndoDeadlockRequested += DoUndoDeadlock;
        _sidebar.LevelSelectRequested += OpenLevelSelect;
        _sidebar.LevelSelected += LoadLevel;
        body.AddChild(_sidebar);
    }

    public override void _Process(double delta)
    {
        if (_overlays.HasActiveOverlay)
        {
            return;
        }

        _session.UpdateClock(delta);

        if (_autoWalkQueue.Count > 0)
        {
            _autoWalkTimer -= delta;
            if (_autoWalkTimer <= 0)
            {
                var dir = _autoWalkQueue.Dequeue();
                var outcome = ExecuteMove(dir);
                if (!outcome.Moved || outcome.Solved)
                {
                    _autoWalkQueue.Clear();
                    _isReplaying = false;
                }
                _autoWalkTimer = _isReplaying
                    ? (_settings.ReducedMotion ? 0.08 : 0.22)
                    : (_settings.ReducedMotion ? 0.035 : 0.09);
            }
        }
        else if (_isReplaying)
        {
            _isReplaying = false;
        }

        _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
        UpdateTopBar();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd)
            {
                StepUiScale(0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode is Key.Minus or Key.KpSubtract)
            {
                StepUiScale(-0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode is Key.Key0 or Key.Kp0)
            {
                ApplyUiScale(1.0f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Z && !_overlays.HasActiveOverlay)
            {
                DoUndo();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Y && !_overlays.HasActiveOverlay)
            {
                DoRedo();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (key.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop)
            {
                _overlays.Pop();
            }
            else
            {
                OpenInstructions();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (_overlays.HasActiveOverlay)
            {
                _overlays.Pop();
            }
            else
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay)
        {
            return;
        }

        Direction? moveDir = key.Keycode switch
        {
            Key.Up or Key.W => Direction.Up,
            Key.Down or Key.S => Direction.Down,
            Key.Left or Key.A => Direction.Left,
            Key.Right or Key.D => Direction.Right,
            _ => null
        };

        if (moveDir.HasValue)
        {
            _autoWalkQueue.Clear();
            _isReplaying = false;
            ExecuteMove(moveDir.Value);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode is Key.Z or Key.Backspace)
        {
            DoUndo();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Y)
        {
            DoRedo();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.R)
        {
            DoRestart();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.H)
        {
            ShowHint();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.L)
        {
            OpenLevelSelect();
            GetViewport().SetInputAsHandled();
        }
    }

    private void OnBoardCellClicked(GridPos cell)
    {
        if (_overlays.HasActiveOverlay || _session.IsSolved)
        {
            return;
        }

        _autoWalkQueue.Clear();
        _isReplaying = false;
        var action = _session.ComputeClickAction(cell);
        if (action == null || action.Count == 0)
        {
            return;
        }

        if (action.Count == 1)
        {
            ExecuteMove(action[0]);
            return;
        }

        foreach (var dir in action)
        {
            _autoWalkQueue.Enqueue(dir);
        }
        _autoWalkTimer = 0;
    }

    private MoveOutcome ExecuteMove(Direction direction)
    {
        var outcome = _session.TryMove(direction);
        if (!outcome.Moved)
        {
            _audio.PlayBlocked();
            return outcome;
        }

        _board.NotifyMove(outcome);

        if (outcome.Solved)
        {
            _audio.PlayVictory();
            _settings.SyncProgressFrom(_session.GetAllProgress());
            _settings.Save();
            _sidebar.Refresh(forceRebuildList: true, showDeadlockWarnings: _settings.ShowDeadlockWarnings);
            UpdateTopBar();
            if (!_victoryShown && _session.LastSummary != null)
            {
                _victoryShown = true;
                bool hasNext = !_session.IsCustomLevel && _session.CurrentLevelIndex < _session.Levels.Count - 1;
                Action? replayAction = !string.IsNullOrEmpty(_session.LastSolutionMoves) ? StartReplayLastSolution : null;
                _overlays.ShowLevelVictory(
                    _session.LastSummary,
                    hasNext,
                    () => LoadLevel(_session.CurrentLevelIndex + 1),
                    DoRestart,
                    OpenLevelSelect,
                    replayAction);
            }
            return outcome;
        }

        if (outcome.Pushed && outcome.PushedBoxTo.HasValue && _session.Board.IsGoal(outcome.PushedBoxTo.Value))
        {
            _audio.PlayGoalLock();
        }
        else if (_settings.ShowDeadlockWarnings && outcome.NewDeadlocks.Count > 0)
        {
            _audio.PlayDeadlock();
        }
        else if (outcome.Pushed)
        {
            _audio.PlayPush();
        }
        else
        {
            _audio.PlayStep();
        }

        _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
        UpdateTopBar();
        return outcome;
    }

    private void LoadLevel(int index)
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        _victoryShown = false;
        _session.LoadLevel(index);
        _board.BindSession(_session, snapVisuals: true);
        _sidebar.BindSession(_session);
        UpdateTopBar();
    }

    private void LoadCustomLevel(LevelDefinition customLevel)
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        _victoryShown = false;
        _session.LoadCustomLevel(customLevel);
        _board.BindSession(_session, snapVisuals: true);
        _sidebar.BindSession(_session);
        UpdateTopBar();
    }

    private void StartReplayLastSolution()
    {
        string moves = _session.LastSolutionMoves;
        if (string.IsNullOrEmpty(moves))
        {
            _audio.PlayBlocked();
            return;
        }

        _autoWalkQueue.Clear();
        _victoryShown = false;
        _session.RestartLevel();
        _board.SetHint(null);
        _board.SnapVisualPositions();
        foreach (char c in moves)
        {
            if (DirectionExtensions.TryParseCode(c, out var dir))
            {
                _autoWalkQueue.Enqueue(dir);
            }
        }
        _isReplaying = _autoWalkQueue.Count > 0;
        _autoWalkTimer = _settings.ReducedMotion ? 0.08 : 0.22;
        _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
        UpdateTopBar();
    }

    private void DoUndo()
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        if (_session.TryUndo())
        {
            _victoryShown = false;
            _audio.PlayUndo();
            _board.SetHint(null);
            _board.SnapVisualPositions();
            _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
            UpdateTopBar();
        }
    }

    private void DoRedo()
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        if (_session.TryRedo())
        {
            _audio.PlayStep();
            _board.SetHint(null);
            _board.SnapVisualPositions();
            _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
            UpdateTopBar();
        }
    }

    private void DoRestart()
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        _victoryShown = false;
        _session.RestartLevel();
        _audio.PlayUndo();
        _board.SetHint(null);
        _board.SnapVisualPositions();
        _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
        UpdateTopBar();
    }

    private void DoUndoDeadlock()
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        if (_session.UndoToLastSafeState() > 0)
        {
            _audio.PlayUndo();
            _board.SetHint(null);
            _board.SnapVisualPositions();
            _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
        }
    }

    private void ShowHint()
    {
        var hint = _session.GetNextHintDirection();
        if (hint.HasValue)
        {
            _board.SetHint(hint.Value);
            _audio.PlayUndo();
        }
        else if (_session.ActiveDeadlocks.Count > 0)
        {
            _audio.PlayDeadlock();
        }
        else
        {
            _audio.PlayBlocked();
        }
    }

    private void UpdateTopBar()
    {
        var lvl = _session.CurrentLevel;
        string prefix = _session.IsCustomLevel
            ? $"EDITOR: {lvl.Name}"
            : $"Nv. {lvl.Number:000}/{_session.Levels.Count}: {lvl.Name}";
        string replayTag = _isReplaying ? "  |  [REPLAY]" : "";
        _topStatus.Text =
            $"SOKOBAN v1.0.0  |  {prefix}{replayTag}  |  " +
            $"Pasos: {_session.Moves}  Empujes: {_session.Pushes}  |  " +
            $"Metas: {_session.Board.BoxesOnGoalCount()}/{_session.Board.Goals.Count}  |  " +
            $"{_session.TotalStarsEarned()}/{_session.Levels.Count * 3} ★";
    }

    private void ShowMainMenu()
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        _overlays.ShowMainMenu(
            _session,
            _uiScale,
            scale => ApplyUiScale(scale),
            LoadLevel,
            OpenLevelSelect,
            OpenLevelEditor,
            OpenInstructions,
            () => _overlays.ShowCredits());
    }

    private void OpenLevelEditor()
    {
        _autoWalkQueue.Clear();
        _isReplaying = false;
        string currentXsb = LevelEditorService.ExportXsb(_session.Board);
        _overlays.ShowLevelEditor(currentXsb, LoadCustomLevel);
    }

    private void OpenLevelSelect()
    {
        _autoWalkQueue.Clear();
        _overlays.ShowLevelSelect(_session, LoadLevel);
    }

    private void OpenInstructions()
    {
        _autoWalkQueue.Clear();
        _overlays.ShowInstructions();
    }

    private void OpenPauseSettings()
    {
        _autoWalkQueue.Clear();
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _settings.ShowDeadlockWarnings,
            _settings.ShowGridLines,
            _settings.ShowStaticDeadlockHints,
            _settings.ReducedMotion,
            _settings.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            v => { _settings.ShowDeadlockWarnings = v; ApplyVisualSettings(); _settings.Save(); },
            v => { _settings.ShowGridLines = v; ApplyVisualSettings(); _settings.Save(); },
            v => { _settings.ShowStaticDeadlockHints = v; ApplyVisualSettings(); _settings.Save(); },
            v => { _settings.ReducedMotion = v; ApplyVisualSettings(); _settings.Save(); },
            v => { _settings.Muted = v; _audio.Muted = v; _settings.Save(); },
            () => { },
            DoRestart,
            OpenInstructions,
            () => _overlays.ShowCredits(),
            ShowMainMenu);
    }

    private void ApplyVisualSettings()
    {
        _board.ShowDeadlockWarnings = _settings.ShowDeadlockWarnings;
        _board.ShowGridLines = _settings.ShowGridLines;
        _board.ShowStaticDeadlockHints = _settings.ShowStaticDeadlockHints;
        _board.ReducedMotion = _settings.ReducedMotion;
        _audio.Muted = _settings.Muted;
        _board.QueueRedraw();
        _sidebar.Refresh(showDeadlockWarnings: _settings.ShowDeadlockWarnings);
    }

    private void ApplyUiScale(float scale, bool save = true)
    {
        _uiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        var root = GetTree()?.Root;
        if (root != null)
        {
            root.ContentScaleFactor = _uiScale;
        }
        if (_zoomCycleBtn != null)
        {
            _zoomCycleBtn.Text = $"Zoom {(int)MathF.Round(_uiScale * 100f)}%";
        }
        _board?.QueueRedraw();
        if (save)
        {
            _settings.UiScale = _uiScale;
            _settings.Save();
        }
    }

    private void StepUiScale(float delta) => ApplyUiScale(_uiScale + delta);
    private void CycleUiScale() => ApplyUiScale(_uiScale >= 2.0f ? 1.0f : _uiScale + 0.25f);

    private void ApplyPalette(SokobanPaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = GameTheme.BuildGodotTheme(_palette);
        _board.ApplyPalette(_palette);
        _sidebar.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
