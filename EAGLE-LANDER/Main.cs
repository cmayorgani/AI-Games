using System;
using EagleLander.GodotUi;
using EagleLander.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private LanderSession? _session;
    private CelestialBody _selectedBody = CelestialBody.Luna;
    private FlightControlMode _selectedMode = FlightControlMode.ClasicoAsistido;
    private int _selectedSeed = 2026;
    private bool _infiniteFuel;
    private GamePaletteId _paletteId = GamePaletteId.ApolloP31;
    private GamePalette _palette = GameTheme.ApolloP31;
    private float _uiScale = 1.0f;
    private double _accumulator;
    private bool _summaryShown;
    private double _summaryDelay;
    private bool _lastRcsSoundState;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private OptionButton _bodySelector = null!;
    private OptionButton _modeSelector = null!;
    private Button _pauseBtn = null!;
    private Button _startBtn = null!;
    private LanderCanvas _canvas = null!;
    private DskyPanel _dsky = null!;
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

        _canvas.ReducedMotion = _settings.ReducedMotion;
        ApplyPalette(_paletteId);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        ApplyUiScale(_uiScale, save: false);
        StartSession(_selectedBody, _selectedMode, _selectedSeed, _infiniteFuel, showMenu: true);
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        // Barra superior adaptable (HFlowContainer evita recortes en zoom 150-200%)
        var topBarPanel = new PanelContainer();
        _gameRoot.AddChild(topBarPanel);
        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "EAGLE LANDER v1.0.0 · PREPARADO",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_topStatus);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom global (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Ciclar zoom global (100%–200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom global (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _bodySelector = new OptionButton { ClipText = true, CustomMinimumSize = new GodotVec2(130, 0) };
        foreach (var body in CelestialBody.All)
        {
            _bodySelector.AddItem($"Nv.{body.Difficulty} · {body.Name}");
        }
        _bodySelector.ItemSelected += idx =>
        {
            int i = (int)idx;
            if (i >= 0 && i < CelestialBody.All.Count)
            {
                var next = CelestialBody.All[i];
                if (next.Id != _selectedBody.Id)
                {
                    StartSession(next, _selectedMode, _selectedSeed, _infiniteFuel, showMenu: false);
                }
            }
        };
        topBar.AddChild(_bodySelector);

        _modeSelector = new OptionButton { ClipText = true, CustomMinimumSize = new GodotVec2(90, 0) };
        _modeSelector.AddItem("Clásico");
        _modeSelector.AddItem("Apollo");
        _modeSelector.ItemSelected += idx =>
        {
            var nextMode = idx == 1 ? FlightControlMode.SimulacionApollo : FlightControlMode.ClasicoAsistido;
            if (nextMode != _selectedMode)
            {
                StartSession(_selectedBody, nextMode, _selectedSeed, _infiniteFuel, showMenu: false);
            }
        };
        topBar.AddChild(_modeSelector);

        _startBtn = new Button { Text = "Iniciar", FocusMode = FocusModeEnum.None };
        _startBtn.Pressed += OnStartOrRestart;
        topBar.AddChild(_startBtn);

        _pauseBtn = new Button { Text = "Pausa", FocusMode = FocusModeEnum.None };
        _pauseBtn.Pressed += TogglePause;
        topBar.AddChild(_pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", FocusMode = FocusModeEnum.None, TooltipText = "Abrir o cerrar instrucciones (F1)" };
        helpBtn.Pressed += () => _overlays.ShowInstructions();
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes", FocusMode = FocusModeEnum.None, TooltipText = "Pausa y configuración (Esc)" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        // Cuerpo principal: lienzo orbital + consola DSKY lateral
        var bodyRow = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        bodyRow.AddThemeConstantOverride("separation", 6);
        _gameRoot.AddChild(bodyRow);

        _canvas = new LanderCanvas();
        bodyRow.AddChild(_canvas);

        _dsky = new DskyPanel
        {
            OnAcknowledgeAlarm = () => AcknowledgeAlarm(),
            OnInfiniteFuelToggled = enabled =>
            {
                _infiniteFuel = enabled;
                _session?.SetInfiniteFuel(enabled);
                _dsky.UpdateTelemetry(_session);
            }
        };
        bodyRow.AddChild(_dsky);
    }

    private void StartSession(CelestialBody body, FlightControlMode mode, int seed, bool infiniteFuel, bool showMenu)
    {
        _selectedBody = body;
        _selectedMode = mode;
        _selectedSeed = seed;
        _infiniteFuel = infiniteFuel;
        _accumulator = 0.0;
        _summaryShown = false;
        _summaryDelay = 0.0;

        _session = new LanderSession(body, mode, seed, infiniteFuel);
        _canvas.AttachSession(_session);
        _dsky.SetInfiniteFuelChecked(infiniteFuel);
        _dsky.UpdateTelemetry(_session);

        for (int i = 0; i < CelestialBody.All.Count; i++)
        {
            if (CelestialBody.All[i].Id == body.Id)
            {
                _bodySelector.Select(i);
                break;
            }
        }
        _modeSelector.Select(mode == FlightControlMode.SimulacionApollo ? 1 : 0);

        UpdateTopStatus();
        if (showMenu)
        {
            ShowMainMenu();
        }
        else
        {
            _overlays.ClearAll();
            _canvas.GrabFocus();
        }
    }

    public override void _Process(double delta)
    {
        float dt = Math.Min((float)delta, 0.05f);
        if (_session == null)
        {
            return;
        }

        bool overlaysOpen = _overlays.HasActiveOverlay;
        if (!overlaysOpen && _session.Phase == LanderPhase.Running && !_session.Paused)
        {
            var input = ReadFlightInput();
            _accumulator += dt;
            while (_accumulator >= LanderSession.FixedStep)
            {
                var prevPhase = _session.Phase;
                _session.Step(LanderSession.FixedStep, input);
                _accumulator -= LanderSession.FixedStep;

                if (prevPhase == LanderPhase.Running && _session.Phase != LanderPhase.Running)
                {
                    if (_session.Phase == LanderPhase.Landed)
                    {
                        _audio.PlayTouchdownFanfare();
                        _summaryDelay = 0.65;
                    }
                    else if (_session.Phase == LanderPhase.Crashed)
                    {
                        _audio.PlayCrashBurst();
                        _summaryDelay = 1.25;
                    }
                    break;
                }
            }
        }

        bool rcsActive = _session.Phase == LanderPhase.Running && (_session.LeftThrusterFiring || _session.RightThrusterFiring);
        _audio.UpdateFlightAudio(
            dt,
            !overlaysOpen && _session.Phase == LanderPhase.Running && !_session.Paused,
            (float)_session.Throttle,
            rcsActive && !_lastRcsSoundState,
            (float)_session.AltitudeMeters,
            _session.ActiveAlarm != ProgramAlarm.None);
        _lastRcsSoundState = rcsActive;

        _canvas.UpdateVisuals(dt);
        _dsky.UpdateTelemetry(_session);
        UpdateTopStatus();

        if (!_summaryShown && (_session.Phase == LanderPhase.Landed || _session.Phase == LanderPhase.Crashed) && !_overlays.HasActiveOverlay)
        {
            _summaryDelay -= dt;
            if (_summaryDelay <= 0.0)
            {
                _summaryShown = true;
                _overlays.ShowSummary(
                    _session.BuildSummary(),
                    () => StartSession(_selectedBody, _selectedMode, _selectedSeed, _infiniteFuel, showMenu: false),
                    ShowMainMenu);
            }
        }
    }

    private static ControlInput ReadFlightInput()
    {
        bool left = Input.IsKeyPressed(Key.Left);
        bool right = Input.IsKeyPressed(Key.Right);
        bool up = Input.IsKeyPressed(Key.Up);
        bool down = Input.IsKeyPressed(Key.Down);
        bool w = Input.IsKeyPressed(Key.W);
        bool s = Input.IsKeyPressed(Key.S);
        bool a = Input.IsKeyPressed(Key.A);
        bool d = Input.IsKeyPressed(Key.D);
        bool q = Input.IsKeyPressed(Key.Q);
        bool e = Input.IsKeyPressed(Key.E);

        return new ControlInput(
            Main: up || w,
            Left: left || a,
            Right: right || d,
            ThrottleUp: up || w,
            ThrottleDown: down || s,
            RotateLeft: left || q || a,
            RotateRight: right || e || d);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        // Atajos de zoom global (Ctrl++ / Ctrl+- / Ctrl+0)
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
                ApplyUiScale(1.0f);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        // Toggle instrucciones con F1
        if (key.Keycode == Key.F1)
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

        // Escape cierra modal superior o abre pausa/ajustes
        if (key.Keycode == Key.Escape)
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

        // P pausa/reanuda
        if (key.Keycode == Key.P && !_overlays.HasActiveOverlay)
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }

        // R reinicia misma semilla
        if (key.Keycode == Key.R && !_overlays.HasActiveOverlay)
        {
            StartSession(_selectedBody, _selectedMode, _selectedSeed, _infiniteFuel, showMenu: false);
            GetViewport().SetInputAsHandled();
            return;
        }

        // Enter (PRO) limpia alarmas Apollo 1201 / 1202
        if (key.Keycode is Key.Enter or Key.KpEnter && !_overlays.HasActiveOverlay)
        {
            if (AcknowledgeAlarm())
            {
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        // Espacio inicia descenso en fase Ready
        if (key.Keycode == Key.Space && !_overlays.HasActiveOverlay && _session != null && _session.Phase == LanderPhase.Ready)
        {
            _session.Start();
            UpdateTopStatus();
            GetViewport().SetInputAsHandled();
        }
    }

    private void OnStartOrRestart()
    {
        if (_session == null)
        {
            return;
        }
        if (_session.Phase == LanderPhase.Ready)
        {
            _session.Start();
            _canvas.GrabFocus();
        }
        else
        {
            StartSession(_selectedBody, _selectedMode, _selectedSeed, _infiniteFuel, showMenu: false);
        }
        UpdateTopStatus();
    }

    private void TogglePause()
    {
        if (_session == null || _session.Phase != LanderPhase.Running)
        {
            return;
        }
        _session.SetPaused(!_session.Paused);
        UpdateTopStatus();
    }

    private bool AcknowledgeAlarm()
    {
        if (_session == null)
        {
            return false;
        }
        bool cleared = _session.AcknowledgeAlarm();
        if (cleared)
        {
            _audio.PlayAltimeterPing(40.0f);
            _dsky.UpdateTelemetry(_session);
        }
        return cleared;
    }

    private void UpdateTopStatus()
    {
        if (_session == null)
        {
            return;
        }

        string state = _session.Phase switch
        {
            LanderPhase.Ready => "PREPARADO",
            LanderPhase.Running => _session.Paused ? "PAUSA" : "DESCENSO ACTIVO",
            LanderPhase.Landed => "CONTACTO SEGURO",
            LanderPhase.Crashed => "SINIESTRO",
            _ => "LISTO"
        };

        int mins = (int)(_session.ElapsedSeconds / 60.0);
        int secs = (int)(_session.ElapsedSeconds % 60.0);
        _topStatus.Text = $"EAGLE LANDER v1.0.0  ·  {_session.Body.Name} ({_session.Body.DifficultyLabel})  ·  T+{mins:00}:{secs:00}  ·  {state}";
        _startBtn.Text = _session.Phase == LanderPhase.Ready ? "Iniciar" : "Reiniciar";
        _pauseBtn.Text = _session.Paused ? "Reanudar" : "Pausa";
    }

    private void ShowMainMenu()
    {
        _session?.SetPaused(true);
        _overlays.ShowMainMenu(
            CelestialBody.All,
            _selectedBody.Id,
            _selectedMode,
            _infiniteFuel,
            _uiScale,
            scale => ApplyUiScale(scale),
            (body, mode, seed, inf) => StartSession(body, mode, seed, inf, showMenu: false),
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        _session?.SetPaused(true);
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _canvas.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            rm =>
            {
                _canvas.ReducedMotion = rm;
                _settings.ReducedMotion = rm;
                _settings.Save();
            },
            muted =>
            {
                _audio.Muted = muted;
                _settings.Muted = muted;
                _settings.Save();
            },
            () => _session?.SetPaused(false),
            () => StartSession(_selectedBody, _selectedMode, _selectedSeed, _infiniteFuel, showMenu: false),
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

    private void ApplyPalette(GamePaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = GameTheme.BuildGodotTheme(_palette);
        _canvas?.ApplyPalette(_palette);
        _dsky?.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
