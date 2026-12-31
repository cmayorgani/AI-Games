using System;
using Godot;
using RobotsWars.GodotUi;
using RobotsWars.Simulation;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private const double FixedDt = 1.0 / 60.0;
    private const int MaxSimStepsPerFrame = 4;

    private UserSettings _settings = new();
    private RobotsSession _session = null!;
    private GamePaletteId _paletteId = GamePaletteId.CyberCyan;
    private GamePalette _palette = GameTheme.CyberCyan;
    private float _uiScale = 1.0f;
    private bool _summaryShown;
    private int _lastSeed = 2026;
    private double _simAccumulator;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private Button _pauseBtn = null!;
    private ArenaCanvas _arena = null!;
    private ChassisHudPanel _hud = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        _session = new RobotsSession(CombatRulesMode.Tactico, _settings.PaceMode, _lastSeed);

        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();
        ApplyPalette(_paletteId);
        _arena.ReducedMotion = _settings.ReducedMotion;
        _arena.MouseAimEnabled = _settings.MouseAim;
        _arena.AttachSession(_session);
        _hud.AttachSession(_session);
        _hud.SetPaceSelection(_settings.PaceMode);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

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

        var topBarPanel = new PanelContainer();
        _gameRoot.AddChild(topBarPanel);

        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "ROBOTS-WARS v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_topStatus);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom (100% - 200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _pauseBtn = new Button { Text = "Pausa (P)" };
        _pauseBtn.Pressed += TogglePause;
        topBar.AddChild(_pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)" };
        helpBtn.Pressed += ToggleInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        var body = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 6);
        _gameRoot.AddChild(body);

        _arena = new ArenaCanvas();
        body.AddChild(_arena);

        _hud = new ChassisHudPanel();
        _hud.OnPaceChanged = pace =>
        {
            _session.SetPaceMode(pace);
            _settings.PaceMode = pace;
            _settings.Save();
            UpdateTopBar();
        };
        _hud.OnWeaponSelected = weapon =>
        {
            if (weapon == WeaponKind.PulsoEmp)
            {
                _session.TriggerEmpPulse();
            }
            else
            {
                _session.TrySelectWeapon(weapon);
            }
            _hud.Refresh();
        };
        body.AddChild(_hud);
    }

    public override void _Process(double delta)
    {
        if (!_overlays.HasActiveOverlay && _session.State == GameState.Running)
        {
            PollContinuousControls();
            _simAccumulator = Math.Min(_simAccumulator + Math.Min(delta, 0.05), FixedDt * MaxSimStepsPerFrame);
            int steps = 0;
            while (_simAccumulator >= FixedDt && steps < MaxSimStepsPerFrame && _session.State == GameState.Running)
            {
                _session.Step(FixedDt);
                foreach (var ev in _session.DrainAudioEvents())
                {
                    _audio.PlayEvent(ev);
                }
                _simAccumulator -= FixedDt;
                steps++;
            }

            if (_session.State == GameState.GameOver && !_summaryShown)
            {
                _summaryShown = true;
                _simAccumulator = 0.0;
                _overlays.ShowSummary(
                    _session.BuildSummary(),
                    () => StartNewSession(_session.RulesMode, _session.PaceMode, _settings.MouseAim, _session.Seed),
                    ShowMainMenu);
            }
        }
        else
        {
            _simAccumulator = 0.0;
            _session.ClearInputs();
        }

        _arena.AdvanceVisualClock(delta);
        _hud.Refresh();
        UpdateTopBar();
    }

    private void PollContinuousControls()
    {
        double mx = 0;
        double my = 0;
        if (Input.IsKeyPressed(Key.Left)) mx -= 1;
        if (Input.IsKeyPressed(Key.Right)) mx += 1;
        if (Input.IsKeyPressed(Key.Up)) my -= 1;
        if (Input.IsKeyPressed(Key.Down)) my += 1;
        _session.SetMovementInput(new Vec2(mx, my));

        double fx = 0;
        double fy = 0;
        if (Input.IsKeyPressed(Key.A)) fx -= 1;
        if (Input.IsKeyPressed(Key.D)) fx += 1;
        if (Input.IsKeyPressed(Key.W)) fy -= 1;
        if (Input.IsKeyPressed(Key.S)) fy += 1;
        _session.SetFireInput(new Vec2(fx, fy));

        if (_settings.MouseAim)
        {
            var aimDir = _arena.GetMouseAimWorldDirection();
            bool fireHeld = Input.IsMouseButtonPressed(MouseButton.Left);
            _session.SetMouseAim(aimDir, fireHeld);
        }
        else
        {
            _session.SetMouseAim(null, false);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        // Atajos de zoom global (Ctrl++, Ctrl+-, Ctrl+0)
        if (keyEvent.CtrlPressed)
        {
            if (keyEvent.Keycode == Key.Equal || keyEvent.Keycode == Key.Plus || keyEvent.Keycode == Key.KpAdd)
            {
                StepUiScale(0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (keyEvent.Keycode == Key.Minus || keyEvent.Keycode == Key.KpSubtract)
            {
                StepUiScale(-0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (keyEvent.Keycode == Key.Key0 || keyEvent.Keycode == Key.Kp0)
            {
                ApplyUiScale(1.0f);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        switch (keyEvent.Keycode)
        {
            case Key.F1:
                ToggleInstructions();
                GetViewport().SetInputAsHandled();
                break;

            case Key.Escape:
                if (_overlays.IsInstructionsOnTop)
                {
                    _overlays.Pop();
                }
                else if (_overlays.HasActiveOverlay && _session.State == GameState.Paused)
                {
                    _overlays.Pop();
                    _session.SetPaused(false);
                }
                else if (!_overlays.HasActiveOverlay)
                {
                    OpenPauseSettings();
                }
                GetViewport().SetInputAsHandled();
                break;

            case Key.P:
                if (!_overlays.HasActiveOverlay || _session.State == GameState.Paused)
                {
                    TogglePause();
                    GetViewport().SetInputAsHandled();
                }
                break;

            case Key.R:
                if (!_overlays.IsInstructionsOnTop)
                {
                    StartNewSession(_session.RulesMode, _session.PaceMode, _settings.MouseAim, _session.Seed);
                    GetViewport().SetInputAsHandled();
                }
                break;

            case Key.Shift:
                if (!_overlays.HasActiveOverlay && _session.State == GameState.Running)
                {
                    _session.TriggerDash();
                }
                break;

            case Key.Key1:
                _session.TrySelectWeapon(WeaponKind.Plasma);
                break;
            case Key.Key2:
                _session.TrySelectWeapon(WeaponKind.LaserPerforante);
                break;
            case Key.Key3:
                _session.TrySelectWeapon(WeaponKind.Dispersion);
                break;
            case Key.Key4:
                if (!_overlays.HasActiveOverlay && _session.State == GameState.Running)
                {
                    _session.TriggerEmpPulse();
                }
                break;
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _session?.ClearInputs();
        }
    }

    private void StartNewSession(CombatRulesMode rules, PaceMode pace, bool mouseAim, int seed)
    {
        _lastSeed = seed;
        _summaryShown = false;
        _simAccumulator = 0.0;
        _settings.MouseAim = mouseAim;
        _settings.PaceMode = pace;
        _settings.Save();
        _arena.MouseAimEnabled = mouseAim;

        _overlays.ClearAll();
        _session.ResetRun(rules, pace, seed, startImmediately: true);
        _hud.SetPaceSelection(pace);
        _hud.Refresh();
        UpdateTopBar();
    }

    private void TogglePause()
    {
        if (_session.State == GameState.Running)
        {
            OpenPauseSettings();
        }
        else if (_session.State == GameState.Paused)
        {
            _overlays.ClearAll();
            _session.SetPaused(false);
        }
    }

    private void ToggleInstructions()
    {
        _overlays.ShowInstructions();
    }

    private void ShowMainMenu()
    {
        _session.SetPaused(true);
        _overlays.ShowMainMenu(
            _session.RulesMode,
            _settings.PaceMode,
            _settings.MouseAim,
            _uiScale,
            _lastSeed,
            scale => ApplyUiScale(scale),
            StartNewSession,
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        if (_session.State == GameState.Running)
        {
            _session.SetPaused(true);
        }
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _session.PaceMode,
            _settings.MouseAim,
            _settings.ReducedMotion,
            _settings.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            pace =>
            {
                _session.SetPaceMode(pace);
                _settings.PaceMode = pace;
                _settings.Save();
                _hud.SetPaceSelection(pace);
            },
            ma =>
            {
                _settings.MouseAim = ma;
                _arena.MouseAimEnabled = ma;
                _settings.Save();
            },
            rm =>
            {
                _settings.ReducedMotion = rm;
                _arena.ReducedMotion = rm;
                _settings.Save();
            },
            muted =>
            {
                _settings.Muted = muted;
                _audio.Muted = muted;
                _settings.Save();
            },
            () => _session.SetPaused(false),
            () => StartNewSession(_session.RulesMode, _session.PaceMode, _settings.MouseAim, _session.Seed),
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits(),
            ShowMainMenu);
    }

    private void UpdateTopBar()
    {
        string gateText = _session.ExitsOpen ? "SALIDAS ABIERTAS" : "SALIDAS BLOQUEADAS";
        string bossTag = _session.IsBossRoom ? " [JEFE]" : string.Empty;
        string modeShort = _session.RulesMode == CombatRulesMode.Tactico ? "Táctico" : "Arcade";
        _topStatus.Text =
            $"ROBOTS-WARS v1.0.0  ·  Sala {_session.RoomNumber}{bossTag}  ·  Hostiles: {_session.Enemies.Count}  ·  Puntos: {_session.Score}  ·  {modeShort}  ·  {gateText}";
        _pauseBtn.Text = _session.State == GameState.Paused ? "Reanudar (P)" : "Pausa (P)";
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
        _arena?.QueueRedraw();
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
        _arena?.ApplyPalette(_palette);
        _hud?.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
