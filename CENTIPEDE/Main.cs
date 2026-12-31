using System;
using Centipede.GodotUi;
using Centipede.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private CentipedeSession? _session;
    private GardenPaletteId _paletteId = GardenPaletteId.NeonArcade1981;
    private GardenPalette _palette = GameTheme.NeonArcade1981;
    private float _uiScale = 1.0f;
    private int _currentSeed = 2026;
    private bool _summaryShown;
    private bool _mouseFireHeld;

    private Control _gameRoot = null!;
    private Label _statusLabel = null!;
    private Button _zoomCycleBtn = null!;
    private OptionButton _fireModeSelector = null!;
    private Button _pauseBtn = null!;
    private GardenCanvas _canvas = null!;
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
        ApplyPalette(_paletteId);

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
        topBar.AddThemeConstantOverride("h_separation", 8);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom de pantalla (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Alternar zoom global (100% - 200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom de pantalla (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _statusLabel = new Label
        {
            Text = "CENTIPEDE v1.0.0 · JARDÍN TÁCTICO",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_statusLabel);

        _fireModeSelector = new OptionButton();
        _fireModeSelector.AddItem("Clásico (1)");
        _fireModeSelector.AddItem("Rápido (3)");
        _fireModeSelector.Select((int)_settings.FireMode);
        _fireModeSelector.ItemSelected += idx =>
        {
            var mode = (FireMode)(int)idx;
            _settings.FireMode = mode;
            _settings.Save();
            _session?.SetFireMode(mode);
            UpdateHud();
        };
        topBar.AddChild(_fireModeSelector);

        _pauseBtn = new Button { Text = "Pausa (P)" };
        _pauseBtn.Pressed += TogglePause;
        topBar.AddChild(_pauseBtn);

        var restartBtn = new Button { Text = "Reiniciar (R)" };
        restartBtn.Pressed += RestartCurrentSession;
        topBar.AddChild(restartBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Abrir o cerrar guía (F1)" };
        helpBtn.Pressed += ToggleInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        _canvas = new GardenCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(320, 320),
            ReducedMotion = _settings.ReducedMotion
        };
        _canvas.MouseTargetMoved += (gx, gy) =>
        {
            if (_session != null && !_overlays.HasActiveOverlay)
            {
                _session.SetMouseTarget(gx, gy);
            }
        };
        _canvas.MouseFireChanged += pressed =>
        {
            _mouseFireHeld = pressed;
            if (pressed && _session != null && !_overlays.HasActiveOverlay && _session.MouseControlEnabled)
            {
                _session.TryFire();
            }
        };
        _gameRoot.AddChild(_canvas);
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        if (_overlays.HasActiveOverlay)
        {
            _session.SetMoveInput(0, 0);
            _session.SetFireHeld(false);
            return;
        }

        ReadKeyboardInputs();
        _session.Update(delta);
        ProcessAudioEvents();
        SyncHighScore();
        UpdateHud();

        if (_session.IsFinished && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowSummary(
                _session.GetSummary(),
                RestartCurrentSession,
                ShowMainMenu);
        }
    }

    private void ReadKeyboardInputs()
    {
        if (_session == null)
        {
            return;
        }

        int dx = 0;
        int dy = 0;
        if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A))
        {
            dx -= 1;
        }
        if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D))
        {
            dx += 1;
        }
        if (Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.W))
        {
            dy -= 1;
        }
        if (Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S))
        {
            dy += 1;
        }

        _session.SetMoveInput(dx, dy);
        bool fireHeld = Input.IsKeyPressed(Key.Space) || (_session.MouseControlEnabled && _mouseFireHeld);
        _session.SetFireHeld(fireHeld);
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
                _overlays.Pop();
                if (!_overlays.HasActiveOverlay)
                {
                    _session?.SetPaused(false);
                }
            }
            else if (_session != null)
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay || _session == null)
        {
            return;
        }

        if (key.Keycode == Key.P)
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.R)
        {
            RestartCurrentSession();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Space)
        {
            _session.TryFire();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _mouseFireHeld = false;
            _session?.SetMoveInput(0, 0);
            _session?.SetFireHeld(false);
        }
    }

    private void StartSession(FireMode fireMode, bool mouseControl, int seed)
    {
        _currentSeed = seed;
        _settings.FireMode = fireMode;
        _settings.MouseControl = mouseControl;
        _settings.Save();

        _session = new CentipedeSession(
            seed: seed,
            fireMode: fireMode,
            initialHighScore: _settings.HighScore,
            populateInitialField: true,
            mouseControlEnabled: mouseControl);
        _summaryShown = false;
        _mouseFireHeld = false;

        _fireModeSelector.Select((int)fireMode);
        _canvas.Bind(_session);
        _pauseBtn.Text = "Pausa (P)";
        UpdateHud();
    }

    private void RestartCurrentSession()
    {
        if (_session == null)
        {
            StartSession(_settings.FireMode, _settings.MouseControl, _currentSeed);
            return;
        }
        StartSession(_session.FireMode, _session.MouseControlEnabled, _currentSeed);
    }

    private void TogglePause()
    {
        if (_session == null)
        {
            return;
        }
        _session.SetPaused(!_session.Paused);
        _pauseBtn.Text = _session.Paused ? "Reanudar (P)" : "Pausa (P)";
        UpdateHud();
    }

    private void ToggleInstructions()
    {
        if (_overlays.IsInstructionsOnTop)
        {
            _overlays.Pop();
            if (!_overlays.HasActiveOverlay)
            {
                _session?.SetPaused(false);
            }
        }
        else
        {
            _session?.SetPaused(true);
            _overlays.ShowInstructions();
        }
    }

    private void ProcessAudioEvents()
    {
        if (_session == null)
        {
            return;
        }
        var events = _session.ConsumeEvents();
        foreach (var ev in events)
        {
            switch (ev)
            {
                case GameEventKind.ShotFired:
                    _audio.PlayLaserPip();
                    break;
                case GameEventKind.MushroomHit:
                    _audio.PlayMushroomCrunch(destroyed: false);
                    break;
                case GameEventKind.MushroomDestroyed:
                    _audio.PlayMushroomCrunch(destroyed: true);
                    break;
                case GameEventKind.MushroomRegenerated:
                    _audio.PlayMushroomRegen();
                    break;
                case GameEventKind.SegmentHit:
                    _audio.PlaySegmentSplit(isHead: false);
                    break;
                case GameEventKind.HeadDestroyed:
                    _audio.PlaySegmentSplit(isHead: true);
                    break;
                case GameEventKind.PoisonDive:
                    _audio.PlayPoisonDive();
                    break;
                case GameEventKind.SpiderHit:
                    _audio.PlaySpiderWarble();
                    break;
                case GameEventKind.FleaHit:
                    _audio.PlayFleaDrop(destroyed: false);
                    break;
                case GameEventKind.FleaDestroyed:
                    _audio.PlayFleaDrop(destroyed: true);
                    break;
                case GameEventKind.ScorpionDestroyed:
                    _audio.PlayScorpionHiss();
                    break;
                case GameEventKind.LifeLost:
                    _audio.PlayLifeLostBurst();
                    break;
                case GameEventKind.ExtraLife:
                    _audio.PlayExtraLifeChime();
                    break;
                case GameEventKind.WaveCleared:
                    _audio.PlayWaveFanfare();
                    break;
            }
        }
    }

    private void SyncHighScore()
    {
        if (_session != null && _session.HighScore > _settings.HighScore)
        {
            _settings.HighScore = _session.HighScore;
            _settings.Save();
        }
    }

    private void UpdateHud()
    {
        if (_session == null)
        {
            return;
        }

        string state = _session.Paused ? " [PAUSA]" : string.Empty;
        string mouseTag = _session.MouseControlEnabled ? " · Ratón ON" : string.Empty;
        _statusLabel.Text =
            $"OLEADA {_session.Wave}  |  PTS {_session.Score:N0}  |  RÉCORD {_session.HighScore:N0}  |  " +
            $"VIDAS {_session.Lives}  |  HONGOS {_session.Mushrooms.Count} (BAJO: {_session.BottomZoneMushroomCount}){mouseTag}{state}";
        _pauseBtn.Text = _session.Paused ? "Reanudar (P)" : "Pausa (P)";
    }

    private void ShowMainMenu()
    {
        _session?.SetPaused(true);
        _overlays.ShowMainMenu(
            _settings.FireMode,
            _settings.MouseControl,
            _settings.HighScore,
            _uiScale,
            scale => ApplyUiScale(scale),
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
            _session?.FireMode ?? _settings.FireMode,
            _session?.MouseControlEnabled ?? _settings.MouseControl,
            _canvas.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            mode =>
            {
                _settings.FireMode = mode;
                _settings.Save();
                _session?.SetFireMode(mode);
                _fireModeSelector.Select((int)mode);
                UpdateHud();
            },
            useMouse =>
            {
                _settings.MouseControl = useMouse;
                _settings.Save();
                _session?.SetMouseControl(useMouse);
                UpdateHud();
            },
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
            RestartCurrentSession,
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
        _canvas?.QueueRedraw();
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

    private void ApplyPalette(GardenPaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = GameTheme.BuildGodotTheme(_palette);
        _canvas.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
