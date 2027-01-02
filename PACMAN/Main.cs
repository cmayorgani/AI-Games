using System;
using Godot;
using PacMan.GodotUi;
using PacMan.Simulation;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private PacManSession _session = null!;
    private PacManPaletteId _paletteId = PacManPaletteId.ArcadeClassic1980;
    private PacManPalette _palette = GameTheme.ArcadeClassic1980;
    private float _uiScale = 1.0f;
    private bool _paused;
    private bool _summaryShown;
    private double _hudRefreshTimer;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Label _phasePill = null!;
    private Button _turboBtn = null!;
    private Button _zoomCycleBtn = null!;
    private Button _aiOverlayBtn = null!;
    private MazeCanvas _mazeCanvas = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        var initialMaze = MazeCatalog.GetById(_settings.LastMazeId);
        _session = new PacManSession(initialMaze, seed: 1980, initialHighScore: _settings.HighScore);
        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        _mazeCanvas.BindSession(_session);
        _mazeCanvas.ShowAiTargets = _settings.ShowAiTargets;
        _mazeCanvas.ReducedMotion = _settings.ReducedMotion;
        ApplyPalette(_paletteId, save: false);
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
            Text = "PAC-MAN v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_topStatus);

        _phasePill = new Label
        {
            Text = "SCATTER 7.0s",
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        _phasePill.AddThemeFontSizeOverride("font_size", 12);
        topBar.AddChild(_phasePill);

        _turboBtn = new Button { Text = "Turbo: OFF", TooltipText = "Alternar velocidad 1.25×", FocusMode = FocusModeEnum.None };
        _turboBtn.Pressed += () =>
        {
            _session.SetTurboMode(!_session.TurboMode);
            _audio.PlaySelect();
            UpdateTopBar();
        };
        topBar.AddChild(_turboBtn);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom (Ctrl+-)", FocusMode = FocusModeEnum.None };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom global (100%–200%)", FocusMode = FocusModeEnum.None };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom (Ctrl++)", FocusMode = FocusModeEnum.None };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _aiOverlayBtn = new Button { Text = "IA Overlay (T)", TooltipText = "Mostrar u ocultar objetivos de IA en vivo", FocusMode = FocusModeEnum.None };
        _aiOverlayBtn.Pressed += () => ToggleAiTargets(!_settings.ShowAiTargets);
        topBar.AddChild(_aiOverlayBtn);

        var pauseBtn = new Button { Text = "Pausa", TooltipText = "Pausar partida (P / Esc)", FocusMode = FocusModeEnum.None };
        pauseBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Guía e IA de fantasmas (F1)", FocusMode = FocusModeEnum.None };
        helpBtn.Pressed += ToggleInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes", TooltipText = "Opciones visuales y audio", FocusMode = FocusModeEnum.None };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        _mazeCanvas = new MazeCanvas();
        _gameRoot.AddChild(_mazeCanvas);
    }

    public override void _Process(double delta)
    {
        if (!_overlays.HasActiveOverlay && !_paused)
        {
            PollHeldDirection();
            _session.Step(delta);
            DrainAudio();

            if (_session.HighScore > _settings.HighScore)
            {
                _settings.HighScore = _session.HighScore;
                _settings.Save();
            }

            if (_session.Phase == SessionPhase.GameOver && !_summaryShown)
            {
                _summaryShown = true;
                var summary = _session.LastSummary ?? _session.GetSummary();
                _overlays.ShowSummary(
                    summary,
                    onRetry: DoRestart,
                    onMainMenu: ShowMainMenu);
            }
        }

        _hudRefreshTimer += delta;
        if (_hudRefreshTimer >= 0.08)
        {
            _hudRefreshTimer = 0.0;
            UpdateTopBar();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_overlays.HasActiveOverlay || _paused)
        {
            return;
        }

        if (@event is not InputEventKey key || !key.Pressed || key.Echo || key.CtrlPressed)
        {
            return;
        }

        Direction? dir = KeyToDirection(key.Keycode) ?? KeyToDirection(key.PhysicalKeycode);

        if (dir.HasValue)
        {
            _session.SetDesiredDirection(dir.Value);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode is Key.Space or Key.Enter or Key.KpEnter && _session.Phase == SessionPhase.Ready)
        {
            _session.StartPlaying();
            GetViewport().SetInputAsHandled();
        }
    }

    private static Direction? KeyToDirection(Key k) => k switch
    {
        Key.Up or Key.W or Key.Kp8 => Direction.Up,
        Key.Down or Key.S or Key.Kp2 => Direction.Down,
        Key.Left or Key.A or Key.Kp4 => Direction.Left,
        Key.Right or Key.D or Key.Kp6 => Direction.Right,
        _ => null
    };

    private static bool Held(Key k) => Input.IsKeyPressed(k) || Input.IsPhysicalKeyPressed(k);

    private void PollHeldDirection()
    {
        bool up = Held(Key.Up) || Held(Key.W) || Held(Key.Kp8);
        bool down = Held(Key.Down) || Held(Key.S) || Held(Key.Kp2);
        bool left = Held(Key.Left) || Held(Key.A) || Held(Key.Kp4);
        bool right = Held(Key.Right) || Held(Key.D) || Held(Key.Kp6);

        int count = (up ? 1 : 0) + (down ? 1 : 0) + (left ? 1 : 0) + (right ? 1 : 0);
        if (count != 1)
        {
            return;
        }

        Direction heldDir = up ? Direction.Up : down ? Direction.Down : left ? Direction.Left : Direction.Right;
        if (_session.Phase == SessionPhase.Ready || (_session.Player.BufferedDir == null && heldDir != _session.Player.Dir))
        {
            _session.SetDesiredDirection(heldDir);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        // Atajos de zoom globales Ctrl++ / Ctrl+- / Ctrl+0
        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Equal or Key.Plus or Key.KpAdd)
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
                ApplyUiScale(1.0f, save: true);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        // F1 siempre alterna la guía
        if (key.Keycode == Key.F1)
        {
            ToggleInstructions();
            GetViewport().SetInputAsHandled();
            return;
        }

        // T alterna overlay de objetivos de IA
        if (key.Keycode == Key.T)
        {
            ToggleAiTargets(!_settings.ShowAiTargets);
            GetViewport().SetInputAsHandled();
            return;
        }

        // Esc / P manejan modales y pausa
        if (key.Keycode == Key.Escape)
        {
            if (_overlays.HasActiveOverlay)
            {
                _overlays.Pop();
                if (!_overlays.HasActiveOverlay)
                {
                    _paused = false;
                }
            }
            else
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.P)
        {
            if (!_overlays.HasActiveOverlay)
            {
                OpenPauseSettings();
            }
            else
            {
                _overlays.Pop();
                if (!_overlays.HasActiveOverlay)
                {
                    _paused = false;
                }
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.R && !_overlays.HasActiveOverlay)
        {
            DoRestart();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay || _paused)
        {
            return;
        }
    }

    private void DrainAudio()
    {
        foreach (var evt in _session.DrainAudioEvents())
        {
            _audio.HandleEvent(evt);
        }
    }

    private void UpdateTopBar()
    {
        var (phaseName, remaining) = _session.GetGhostPhaseInfo();
        string phaseText = double.IsFinite(remaining) ? $"{phaseName} {remaining:F1}s" : phaseName;
        _phasePill.Text = $"[{phaseText}]";
        _phasePill.AddThemeColorOverride("font_color", phaseName switch
        {
            "FRIGHTENED" => _palette.Accent,
            "CHASE" => _palette.Critical,
            _ => _palette.Primary
        });
        _turboBtn.Text = _session.TurboMode ? "Turbo: ON 1.25×" : "Turbo: OFF";

        var blinky = _session.GetGhost(GhostId.Blinky);
        string elroyTag = blinky.IsCruiseElroy ? $" · ELROY{blinky.CruiseElroyStage}" : "";

        _topStatus.Text =
            $"PAC-MAN · {_session.Maze.Definition.Name}  |  " +
            $"Nv.{_session.Level}  |  " +
            $"Pts: {_session.Score:N0}  |  " +
            $"Récord: {_session.HighScore:N0}  |  " +
            $"Vidas: {_session.Lives}{elroyTag}  |  " +
            $"Bolas: {_session.Maze.RemainingPellets}/{_session.Maze.Definition.TotalPellets}";

        _aiOverlayBtn.Text = _settings.ShowAiTargets ? "IA Overlay: ON (T)" : "IA Overlay: OFF (T)";
        _zoomCycleBtn.Text = $"Zoom {Mathf.RoundToInt(_uiScale * 100)}%";
    }

    private void ToggleAiTargets(bool enabled)
    {
        _settings.ShowAiTargets = enabled;
        _settings.Save();
        _mazeCanvas.ShowAiTargets = enabled;
        _audio.PlaySelect();
        UpdateTopBar();
    }

    private void ApplyPalette(PacManPaletteId paletteId, bool save = true)
    {
        _paletteId = paletteId;
        _palette = GameTheme.Get(paletteId);
        Theme = GameTheme.BuildGodotTheme(_palette);
        _mazeCanvas.ApplyPalette(_palette);
        _overlays.ApplyPalette(_palette);

        if (save)
        {
            _settings.PaletteId = paletteId;
            _settings.Save();
        }
    }

    private void StepUiScale(float delta) => ApplyUiScale(_uiScale + delta, save: true);

    private void CycleUiScale()
    {
        float next = UserSettings.ZoomLevels[0];
        foreach (float level in UserSettings.ZoomLevels)
        {
            if (level > _uiScale + 0.01f)
            {
                next = level;
                break;
            }
        }
        ApplyUiScale(next, save: true);
    }

    private void ApplyUiScale(float scale, bool save)
    {
        _uiScale = Mathf.Clamp(scale, 1.0f, 2.0f);
        var window = GetWindow();
        if (window != null)
        {
            window.ContentScaleFactor = _uiScale;
        }
        if (save)
        {
            _settings.UiScale = _uiScale;
            _settings.Save();
        }
        UpdateTopBar();
    }

    private void DoRestart()
    {
        _summaryShown = false;
        _paused = false;
        GetViewport()?.GuiReleaseFocus();
        _session.Restart(_settings.LastMazeId);
        _mazeCanvas.BindSession(_session);
        _audio.PlaySelect();
        UpdateTopBar();
    }

    private void ShowMainMenu()
    {
        _paused = true;
        _summaryShown = false;
        _overlays.ShowMainMenu(
            selectedMazeId: _settings.LastMazeId,
            highScore: _settings.HighScore,
            showAiTargets: _settings.ShowAiTargets,
            currentUiScale: _uiScale,
            onSelectMaze: mazeId =>
            {
                _settings.LastMazeId = mazeId;
                _settings.Save();
                _session.SelectMaze(mazeId);
                _mazeCanvas.BindSession(_session);
                _audio.PlaySelect();
                UpdateTopBar();
            },
            onToggleAiTargets: ToggleAiTargets,
            onUiScaleChanged: scale => ApplyUiScale(scale, save: true),
            onStartGame: () =>
            {
                _paused = false;
                _summaryShown = false;
                GetViewport()?.GuiReleaseFocus();
                _session.Restart(_settings.LastMazeId);
                _mazeCanvas.BindSession(_session);
                _audio.PlaySelect();
                UpdateTopBar();
            },
            onShowInstructions: () => _overlays.ShowInstructions(),
            onShowCredits: () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        _paused = true;
        _overlays.ShowPauseSettings(
            currentPalette: _paletteId,
            showAiTargets: _settings.ShowAiTargets,
            reducedMotion: _settings.ReducedMotion,
            muted: _settings.Muted,
            currentUiScale: _uiScale,
            onPaletteChanged: pid =>
            {
                ApplyPalette(pid, save: true);
                _overlays.Pop();
                OpenPauseSettings();
            },
            onToggleAiTargets: ToggleAiTargets,
            onToggleReducedMotion: rm =>
            {
                _settings.ReducedMotion = rm;
                _settings.Save();
                _mazeCanvas.ReducedMotion = rm;
            },
            onToggleMuted: muted =>
            {
                _settings.Muted = muted;
                _settings.Save();
                _audio.Muted = muted;
            },
            onUiScaleChanged: scale => ApplyUiScale(scale, save: true),
            onResume: () =>
            {
                _paused = false;
                GetViewport()?.GuiReleaseFocus();
            },
            onRestart: DoRestart,
            onMainMenu: ShowMainMenu);
    }

    private void ToggleInstructions()
    {
        if (_overlays.IsInstructionsOnTop)
        {
            _overlays.Pop();
            if (!_overlays.HasActiveOverlay)
            {
                _paused = false;
            }
        }
        else
        {
            _paused = true;
            _overlays.ShowInstructions();
        }
    }
}
