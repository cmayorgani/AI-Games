using System;
using Godot;
using Pinball.GodotUi;
using Pinball.Simulation;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private PinballPaletteId _paletteId = PinballPaletteId.NeonArcade1985;
    private PinballPalette _palette = GameTheme.NeonArcade1985;
    private float _uiScale = 1.0f;
    private PinballSession? _session;
    private TableDefinition _currentTable = TableCatalog.All[0];
    private int _currentSeed = 2026;
    private bool _summaryShown;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private TableCanvas _tableCanvas = null!;
    private DmdPanel _dmdPanel = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        ApplyPalette(_paletteId);
        ApplyUiScale(_uiScale, save: false);

        StartSession(_currentTable, _currentSeed, startPaused: true);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        // Barra superior adaptable (HFlowContainer evita recortes en zoom 150-200%)
        var topPanel = new PanelContainer();
        _gameRoot.AddChild(topPanel);
        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "PINBALL — MESA ARCADE v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_topStatus);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom global (100%-200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        var pauseBtn = new Button { Text = "Pausa" };
        pauseBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)" };
        helpBtn.Pressed += () => _overlays.ShowInstructions();
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        // Área principal: mesa vectorial + panel DMD derecho
        var body = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 6);
        _gameRoot.AddChild(body);

        _tableCanvas = new TableCanvas { ReducedMotion = _settings.ReducedMotion };
        _tableCanvas.MouseLeftFlipper += pressed => _session?.SetLeftFlipperPressed(pressed);
        _tableCanvas.MouseRightFlipper += pressed => _session?.SetRightFlipperPressed(pressed);
        body.AddChild(_tableCanvas);

        _dmdPanel = new DmdPanel();
        _dmdPanel.LaunchButtonStateChanged += charging => _session?.SetPlungerCharging(charging);
        _dmdPanel.NudgeButtonPressed += () => _session?.Nudge(0.0, -1.0);
        body.AddChild(_dmdPanel);
    }

    private void StartSession(TableDefinition table, int seed, bool startPaused = false, bool applyTablePalette = false)
    {
        _currentTable = table;
        _currentSeed = seed;
        _summaryShown = false;

        if (applyTablePalette)
        {
            ApplyPalette(GameTheme.FromTableHint(table.RecommendedPalette));
        }

        _session = new PinballSession(table, seed, _settings.HighScore);
        _session.SetPaused(startPaused);
        _tableCanvas.BindSession(_session);
        _dmdPanel.UpdateFromSession(_session);
        UpdateTopBar();
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;

        if (!_overlays.HasActiveOverlay && !_session.IsPaused && !_session.IsGameOver)
        {
            _session.Update(delta);
            ProcessEvents();
        }

        if (_session.HighScore > _settings.HighScore)
        {
            _settings.HighScore = _session.HighScore;
            _settings.Save();
        }

        _dmdPanel.UpdateFromSession(_session);
        UpdateTopBar();

        if (_session.IsGameOver && !_summaryShown)
        {
            _summaryShown = true;
            _settings.Save();
            _overlays.ShowSummary(
                _session.BuildSummary(),
                () => StartSession(_currentTable, _currentSeed),
                ShowMainMenu);
        }
    }

    private void ProcessEvents()
    {
        if (_session == null) return;
        foreach (var ev in _session.DrainEvents())
        {
            switch (ev.Kind)
            {
                case PinballEventKind.FlipperUp: _audio.PlayFlipperClack(); break;
                case PinballEventKind.BumperHit: _audio.PlayBumperPop(); break;
                case PinballEventKind.SlingshotHit: _audio.PlaySlingshotBoing(); break;
                case PinballEventKind.DropTargetHit: _audio.PlayDropTargetSnap(); break;
                case PinballEventKind.Launch: _audio.PlaySpringLaunch(); break;
                case PinballEventKind.RolloverLit: _audio.PlayRolloverPing(); break;
                case PinballEventKind.DropBankComplete:
                case PinballEventKind.RolloverComplete:
                case PinballEventKind.MultiballStart:
                case PinballEventKind.Jackpot:
                case PinballEventKind.ExtraBall:
                case PinballEventKind.SkillShot:
                    _audio.PlayMultiballFanfare();
                    break;
                case PinballEventKind.BallSaved:
                case PinballEventKind.KickbackFired:
                    _audio.PlayBallSaveChime();
                    break;
                case PinballEventKind.NudgeWarning: _audio.PlayWarningBlip(); break;
                case PinballEventKind.Tilt: _audio.PlayTiltBuzzer(); break;
                case PinballEventKind.BallDrained:
                case PinballEventKind.GameOver:
                    _audio.PlayDrainTone();
                    break;
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || key.Echo) return;

        // Atajos globales de zoom Ctrl++ / Ctrl+- / Ctrl+0
        if (key.Pressed && key.CtrlPressed)
        {
            if (key.Keycode == Key.Equal || key.Keycode == Key.Plus || key.Keycode == Key.KpAdd)
            {
                StepUiScale(0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Minus || key.Keycode == Key.KpSubtract)
            {
                StepUiScale(-0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Key0 || key.Keycode == Key.Kp0)
            {
                ApplyUiScale(1.0f);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        // Toggle instrucciones con F1
        if (key.Pressed && key.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop)
            {
                _overlays.Pop();
            }
            else
            {
                _overlays.ShowInstructions();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        // Pausa / cerrar modal con Escape o P
        if (key.Pressed && (key.Keycode == Key.Escape || key.Keycode == Key.P))
        {
            if (_overlays.HasActiveOverlay)
            {
                _overlays.Pop();
                if (!_overlays.HasActiveOverlay)
                {
                    _session?.SetPaused(false);
                }
            }
            else
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay || _session == null) return;

        // Reiniciar partida
        if (key.Pressed && key.Keycode == Key.R)
        {
            StartSession(_currentTable, _currentSeed);
            GetViewport().SetInputAsHandled();
            return;
        }

        // Flipper izquierdo (distinguiendo Shift izquierdo)
        bool isLeftShift = key.Keycode == Key.Shift && key.Location == KeyLocation.Left;
        if (key.Keycode == Key.Left || key.Keycode == Key.Z || isLeftShift)
        {
            _session.SetLeftFlipperPressed(key.Pressed);
            GetViewport().SetInputAsHandled();
            return;
        }

        // Flipper derecho (distinguiendo Shift derecho)
        bool isRightShift = key.Keycode == Key.Shift && key.Location == KeyLocation.Right;
        if (key.Keycode == Key.Right || key.Keycode == Key.M || key.Keycode == Key.Slash || isRightShift)
        {
            _session.SetRightFlipperPressed(key.Pressed);
            GetViewport().SetInputAsHandled();
            return;
        }

        // Plunger (Space / Down)
        if (key.Keycode == Key.Space || key.Keycode == Key.Down)
        {
            _session.SetPlungerCharging(key.Pressed);
            GetViewport().SetInputAsHandled();
            return;
        }

        // Nudge (X / Up)
        if (key.Pressed && (key.Keycode == Key.X || key.Keycode == Key.Up))
        {
            _session.Nudge(0.0, -1.0);
            GetViewport().SetInputAsHandled();
        }
    }

    private void UpdateTopBar()
    {
        if (_session == null) return;
        _topStatus.Text = $"{_currentTable.Name}  ·  Pts: {_session.Score:N0}  ·  Bola {_session.CurrentBallNumber}/{PinballSession.TotalBallsPerGame + _session.ExtraBalls}  ·  x{_session.Multiplier}";
    }

    private void ShowMainMenu()
    {
        _session?.SetPaused(true);
        _overlays.ShowMainMenu(
            TableCatalog.All,
            _currentTable.Id,
            _uiScale,
            _settings.HighScore,
            scale => ApplyUiScale(scale),
            (table, seed) => StartSession(table, seed, applyTablePalette: true),
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        _session?.SetPaused(true);
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _tableCanvas.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            rm => { _tableCanvas.ReducedMotion = rm; _settings.ReducedMotion = rm; _settings.Save(); },
            muted => { _audio.Muted = muted; _settings.Muted = muted; _settings.Save(); },
            () => _session?.SetPaused(false),
            () => StartSession(_currentTable, _currentSeed),
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits(),
            ShowMainMenu);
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
        _tableCanvas?.QueueRedraw();
        if (save)
        {
            _settings.UiScale = _uiScale;
            _settings.Save();
        }
    }

    private void StepUiScale(float delta) => ApplyUiScale(_uiScale + delta);

    private void CycleUiScale()
    {
        float next = _uiScale >= 2.0f ? 1.0f : _uiScale + 0.25f;
        ApplyUiScale(next);
    }

    private void ApplyPalette(PinballPaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = GameTheme.BuildGodotTheme(_palette);
        _tableCanvas.ApplyPalette(_palette);
        _dmdPanel.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
