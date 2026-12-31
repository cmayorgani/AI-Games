using System;
using Asteroides.GodotUi;
using Asteroides.Simulation;
using Godot;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private AsteroidesSession? _session;
    private SpacePaletteId _paletteId = SpacePaletteId.NeonCyan;
    private SpacePalette _palette = GameTheme.NeonCyan;
    private float _uiScale = 1.0f;
    private bool _summaryShown;
    private readonly Random _seedRng = new();

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Label _hudDetails = null!;
    private Button _zoomCycleBtn = null!;
    private Button _pauseBtn = null!;
    private SpaceCanvas _canvas = null!;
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
        _canvas.ApplyPalette(_palette);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        ApplyUiScale(_uiScale, save: false);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var topBarPanel = new PanelContainer();
        _gameRoot.AddChild(topBarPanel);

        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "ASTEROIDES — Gravedad Cero v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_topStatus);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom de pantalla (Ctrl+-)", FocusMode = FocusModeEnum.None };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom de toda la pantalla (100% - 200%)", FocusMode = FocusModeEnum.None };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom de pantalla (Ctrl++)", FocusMode = FocusModeEnum.None };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _pauseBtn = new Button { Text = "Pausa", TooltipText = "Pausar partida (P / Esc)", FocusMode = FocusModeEnum.None };
        _pauseBtn.Pressed += TogglePause;
        topBar.AddChild(_pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Mostrar u ocultar instrucciones (F1)", FocusMode = FocusModeEnum.None };
        helpBtn.Pressed += ToggleInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes", TooltipText = "Abrir pausa y ajustes (Esc)", FocusMode = FocusModeEnum.None };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        _canvas = new SpaceCanvas();
        _gameRoot.AddChild(_canvas);

        var footer = new PanelContainer();
        _gameRoot.AddChild(footer);
        _hudDetails = new Label
        {
            Text = "↑↓←→ / WASD propulsión 0G · Espacio disparar · Shift freno inercial · P/Esc pausa · F1 instrucciones",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _hudDetails.AddThemeFontSizeOverride("font_size", 12);
        footer.AddChild(_hudDetails);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay)
        {
            _audio.UpdateThruster((float)delta, active: false);
            return;
        }

        float dt = (float)delta;
        var input = BuildInputFrame();
        _session.Step(dt, input);
        _audio.UpdateThruster(dt, !_session.Paused && !_session.IsGameOver && _session.Ship.IsThrusting);

        foreach (var ev in _session.DrainAudioEvents())
        {
            _audio.PlayEvent(ev);
        }

        UpdateHud();

        if (_session.IsGameOver && !_summaryShown)
        {
            _summaryShown = true;
            var summary = _session.BuildSummary();
            if (summary.HighScore > _settings.HighScore)
            {
                _settings.HighScore = summary.HighScore;
                _settings.Save();
            }
            _overlays.ShowSummary(
                summary,
                () => StartSession(_session.Mode, _session.Seed),
                () => StartSession(_session.Mode, _seedRng.Next(1, 999999)),
                ShowMainMenu);
        }
    }

    private InputFrame BuildInputFrame()
    {
        bool up = Input.IsPhysicalKeyPressed(Key.Up) || Input.IsPhysicalKeyPressed(Key.W);
        bool down = Input.IsPhysicalKeyPressed(Key.Down) || Input.IsPhysicalKeyPressed(Key.S);
        bool left = Input.IsPhysicalKeyPressed(Key.Left) || Input.IsPhysicalKeyPressed(Key.A);
        bool right = Input.IsPhysicalKeyPressed(Key.Right) || Input.IsPhysicalKeyPressed(Key.D);
        bool fire = Input.IsPhysicalKeyPressed(Key.Space);
        bool brake = Input.IsPhysicalKeyPressed(Key.Shift);

        float? mouseAim = null;
        if (_settings.MouseAim && _canvas.TryGetMouseAimAngle(out float angle))
        {
            mouseAim = angle;
        }

        return new InputFrame(
            ThrustUp: up,
            ThrustDown: down,
            ThrustLeft: left,
            ThrustRight: right,
            Fire: fire,
            Brake: brake,
            MouseAimAngle: mouseAim);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        // Atajos globales de zoom (Ctrl++ / Ctrl+- / Ctrl+0)
        if (key.CtrlPressed)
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

        if (key.Keycode == Key.F1)
        {
            ToggleInstructions();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (_overlays.HasActiveOverlay)
            {
                if (_session != null && !_session.IsGameOver)
                {
                    _overlays.Pop();
                    if (!_overlays.HasActiveOverlay)
                    {
                        _session.SetPaused(false);
                    }
                }
            }
            else if (_session != null)
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.P && _session != null && !_overlays.HasActiveOverlay)
        {
            OpenPauseSettings();
            GetViewport().SetInputAsHandled();
        }
    }

    private void StartSession(GameMode mode, int seed)
    {
        _summaryShown = false;
        _session = new AsteroidesSession(
            mode: mode,
            seed: seed,
            initialHighScore: _settings.HighScore,
            inertiaAssist: _settings.InertiaAssist,
            spawnInitialWave: true);
        _canvas.AttachSession(_session);
        UpdateHud();
    }

    private void UpdateHud()
    {
        if (_session == null)
        {
            _topStatus.Text = "ASTEROIDES — Gravedad Cero v1.0.0";
            return;
        }

        string shieldText = _session.Ship.ShieldActive
            ? "ESCUDO OK"
            : $"ESC {(int)MathF.Round(_session.Ship.ShieldRegenProgress * 100f)}%";
        string livesText = _session.Mode == GameMode.Practica ? "∞" : _session.Ship.Lives.ToString();
        string comboText = _session.Combo > 1 ? $" · x{_session.ComboMultiplier} ({_session.Combo})" : "";
        _topStatus.Text =
            $"[{_session.Mode}] OL {_session.Wave} · PTS {_session.Score:N0}{comboText} · VIDAS {livesText} · {shieldText} · ROCAS {_session.Asteroids.Count}";

        string speed = $"{_session.Ship.Velocity.Length:0} u/s";
        string activePowers = "";
        if (_session.Ship.HasDoubleShot)
        {
            activePowers += $" · 2X {_session.Ship.DoubleShotTimer:0.0}s";
        }
        if (_session.Ship.HasPiercingLaser)
        {
            activePowers += $" · PF {_session.Ship.PiercingLaserTimer:0.0}s";
        }
        string assistTag = _session.InertiaAssist ? "ASIST" : "0G PURO";
        string aimTag = _settings.MouseAim ? "RATÓN" : "TECLADO";
        _hudDetails.Text =
            $"Vel: {speed} · Física: {assistTag} · Puntería: {aimTag} · Récord: {_session.HighScore:N0}{activePowers}";
        _pauseBtn.Text = _session.Paused ? "Reanudar" : "Pausa";
    }

    private void TogglePause()
    {
        if (_session == null)
        {
            return;
        }
        if (_overlays.HasActiveOverlay)
        {
            return;
        }
        OpenPauseSettings();
    }

    private void ToggleInstructions()
    {
        if (_overlays.IsInstructionsOnTop)
        {
            _overlays.Pop();
            if (!_overlays.HasActiveOverlay && _session != null && !_session.IsGameOver)
            {
                _session.SetPaused(false);
            }
            return;
        }

        _session?.SetPaused(true);
        _overlays.ShowInstructions();
    }

    private void ShowMainMenu()
    {
        _session?.SetPaused(true);
        _overlays.ShowMainMenu(
            _uiScale,
            _settings.InertiaAssist,
            _settings.MouseAim,
            _settings.HighScore,
            scale => ApplyUiScale(scale),
            assist =>
            {
                _settings.InertiaAssist = assist;
                _settings.Save();
                if (_session != null) _session.InertiaAssist = assist;
            },
            mouseAim => { _settings.MouseAim = mouseAim; _settings.Save(); },
            StartSession,
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        _session?.SetPaused(true);
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _settings.ReducedMotion,
            _settings.Muted,
            _settings.InertiaAssist,
            _settings.MouseAim,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            rm =>
            {
                _settings.ReducedMotion = rm;
                _canvas.ReducedMotion = rm;
                _settings.Save();
            },
            muted =>
            {
                _settings.Muted = muted;
                _audio.Muted = muted;
                _settings.Save();
            },
            assist =>
            {
                _settings.InertiaAssist = assist;
                _settings.Save();
                if (_session != null) _session.InertiaAssist = assist;
            },
            mouseAim => { _settings.MouseAim = mouseAim; _settings.Save(); },
            () => _session?.SetPaused(false),
            () =>
            {
                if (_session != null)
                {
                    StartSession(_session.Mode, _session.Seed);
                }
            },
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

    private void ApplyPalette(SpacePaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = GameTheme.BuildGodotTheme(_palette);
        _canvas.ApplyPalette(_palette);
        _overlays.ApplyPalette(_palette);
    }
}
