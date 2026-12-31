using System;
using BrickBreaker.GodotUi;
using BrickBreaker.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private BrickBreakerSession? _session;
    private ArenaPaletteId _paletteId = ArenaPaletteId.NeonArcade;
    private ArenaPalette _palette = GameTheme.NeonArcade;
    private float _uiScale = 1.0f;
    private int _currentStartLevel = 1;
    private int _currentSeed = 2026;
    private bool _summaryShown;
    private bool _launchOrFireQueued;
    private bool _mouseFireHeld;
    private double? _mouseTargetX;

    private Control _gameRoot = null!;
    private Label _statusLabel = null!;
    private Button _zoomCycleBtn = null!;
    private Button _pauseBtn = null!;
    private Button _muteBtn = null!;
    private ArenaCanvas _canvas = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;
        _currentStartLevel = _settings.SelectedLevel;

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

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Alternar zoom (100%–200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _statusLabel = new Label
        {
            Text = "BRICKBREAKER — MURO ARCADE v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        topBar.AddChild(_statusLabel);

        _muteBtn = new Button { Text = _settings.Muted ? "Audio OFF (M)" : "Audio ON (M)" };
        _muteBtn.Pressed += ToggleMute;
        topBar.AddChild(_muteBtn);

        _pauseBtn = new Button { Text = "Pausa (P)" };
        _pauseBtn.Pressed += TogglePause;
        topBar.AddChild(_pauseBtn);

        var restartBtn = new Button { Text = "Reiniciar (R)" };
        restartBtn.Pressed += RestartCurrentLevel;
        topBar.AddChild(restartBtn);

        var helpBtn = new Button { Text = "?", TooltipText = "Instrucciones (F1)" };
        helpBtn.Pressed += ToggleInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        _canvas = new ArenaCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(320, 300),
            ReducedMotion = _settings.ReducedMotion,
            UseMousePaddle = _settings.UseMousePaddle
        };
        _canvas.MousePaddleMoved += x => _mouseTargetX = x;
        _canvas.MouseFireChanged += pressed =>
        {
            _mouseFireHeld = pressed;
            if (pressed && !_overlays.HasActiveOverlay && _settings.UseMousePaddle)
            {
                _launchOrFireQueued = true;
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
            _canvas.UpdateSnapshot(_session.GetSnapshot());
            return;
        }

        var input = ReadInput();
        _launchOrFireQueued = false;
        _session.Update(delta, input);
        ProcessAudioEvents();
        SyncHighScore();

        var snap = _session.GetSnapshot();
        _canvas.UpdateSnapshot(snap);
        UpdateHud(snap);

        if (_session.IsFinished && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowSummary(_session.GetSummary(), RestartCurrentSession, ShowMainMenu);
        }
    }

    private BrickBreakerInput ReadInput()
    {
        double move = 0.0;
        if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A))
        {
            move -= 1.0;
        }
        if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D))
        {
            move += 1.0;
        }

        bool spaceHeld = Input.IsKeyPressed(Key.Space);
        bool fireHeld = spaceHeld || (_settings.UseMousePaddle && _mouseFireHeld);

        return new BrickBreakerInput(
            MoveAxis: move,
            LaunchOrFirePressed: _launchOrFireQueued,
            LaunchOrFireHeld: fireHeld,
            MouseTargetX: _settings.UseMousePaddle && Math.Abs(move) < 0.01 ? _mouseTargetX : null);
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
                if (!_overlays.HasActiveOverlay && _session != null)
                {
                    _session.Paused = false;
                }
            }
            else if (_session != null)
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

        if (key.Keycode == Key.M)
        {
            ToggleMute();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.P && _session != null)
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.R && _session != null)
        {
            RestartCurrentLevel();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Space && _session != null)
        {
            _launchOrFireQueued = true;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _mouseFireHeld = false;
            _launchOrFireQueued = false;
        }
    }

    private void StartSession(int startLevel, bool useMousePaddle, int seed)
    {
        _currentStartLevel = Math.Clamp(startLevel, 1, LevelCatalog.TotalLevels);
        _currentSeed = seed;
        _settings.SelectedLevel = _currentStartLevel;
        _settings.UseMousePaddle = useMousePaddle;
        _settings.Save();
        _canvas.UseMousePaddle = useMousePaddle;

        _session = new BrickBreakerSession(_currentStartLevel, seed, _settings.HighScore);
        _summaryShown = false;
        _launchOrFireQueued = false;
        _mouseFireHeld = false;
        _mouseTargetX = null;

        var snap = _session.GetSnapshot();
        _canvas.UpdateSnapshot(snap);
        UpdateHud(snap);
    }

    private void RestartCurrentSession() =>
        StartSession(_currentStartLevel, _settings.UseMousePaddle, _currentSeed);

    private void RestartCurrentLevel()
    {
        if (_session == null)
        {
            StartSession(_currentStartLevel, _settings.UseMousePaddle, _currentSeed);
            return;
        }
        _currentStartLevel = _session.LevelNumber;
        StartSession(_session.LevelNumber, _settings.UseMousePaddle, _currentSeed);
    }

    private void TogglePause()
    {
        if (_session == null)
        {
            return;
        }
        _session.Paused = !_session.Paused;
        UpdateHud(_session.GetSnapshot());
    }

    private void ToggleMute()
    {
        _settings.Muted = !_settings.Muted;
        _audio.Muted = _settings.Muted;
        _muteBtn.Text = _settings.Muted ? "Audio OFF (M)" : "Audio ON (M)";
        _settings.Save();
    }

    private void ToggleInstructions()
    {
        if (_overlays.IsInstructionsOnTop)
        {
            _overlays.Pop();
            if (!_overlays.HasActiveOverlay && _session != null)
            {
                _session.Paused = false;
            }
        }
        else
        {
            if (_session != null)
            {
                _session.Paused = true;
            }
            _overlays.ShowInstructions();
        }
    }

    private void ProcessAudioEvents()
    {
        if (_session == null)
        {
            return;
        }

        foreach (var ev in _session.ConsumeEvents())
        {
            switch (ev.Kind)
            {
                case GameEventKind.WallBounce:
                    _audio.PlayWallBounce();
                    break;
                case GameEventKind.PaddleBounce:
                    _audio.PlayPaddleBounce((float)ev.Intensity);
                    break;
                case GameEventKind.BrickHit:
                    _audio.PlayBrickHit(ev.Row, destroyed: false);
                    break;
                case GameEventKind.BrickDestroyed:
                    _audio.PlayBrickHit(ev.Row, destroyed: true);
                    break;
                case GameEventKind.BrickExploded:
                    _audio.PlayExplosion();
                    break;
                case GameEventKind.IndestructibleHit:
                    _audio.PlayIndestructibleClang();
                    break;
                case GameEventKind.LaserFired:
                    _audio.PlayLaser();
                    break;
                case GameEventKind.CapsuleCaught:
                    _audio.PlayCapsuleCaught();
                    break;
                case GameEventKind.ExtraLife:
                    _audio.PlayExtraLife();
                    break;
                case GameEventKind.LifeLost:
                case GameEventKind.GameOver:
                    _audio.PlayLifeLost();
                    break;
                case GameEventKind.LevelCleared:
                case GameEventKind.Victory:
                    _audio.PlayLevelCleared();
                    break;
                case GameEventKind.BallLaunched:
                    _audio.PlayBallLaunched();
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

    private void UpdateHud(BrickBreakerSnapshot snap)
    {
        string pauseTag = snap.Paused ? " [PAUSA]" : string.Empty;
        string mouseTag = _settings.UseMousePaddle ? " · Ratón ON" : string.Empty;
        _statusLabel.Text =
            $"NIVEL {snap.LevelNumber}/{snap.TotalLevels}  |  PTS {snap.Score:N0}  |  RÉCORD {snap.HighScore:N0}  |  " +
            $"VIDAS {snap.Lives}  |  COMBO x{snap.ComboMultiplier}{mouseTag}{pauseTag}";
        _pauseBtn.Text = snap.Paused ? "Reanudar (P)" : "Pausa (P)";
    }

    private void ShowMainMenu()
    {
        if (_session != null)
        {
            _session.Paused = true;
        }
        _overlays.ShowMainMenu(
            _currentStartLevel,
            _settings.UseMousePaddle,
            _settings.HighScore,
            _uiScale,
            scale => ApplyUiScale(scale),
            StartSession,
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        if (_session != null)
        {
            _session.Paused = true;
        }
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _settings.UseMousePaddle,
            _canvas.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            useMouse =>
            {
                _settings.UseMousePaddle = useMouse;
                _canvas.UseMousePaddle = useMouse;
                _settings.Save();
                if (_session != null) UpdateHud(_session.GetSnapshot());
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
                _muteBtn.Text = muted ? "Audio OFF (M)" : "Audio ON (M)";
                _settings.Save();
            },
            () => { if (_session != null) _session.Paused = false; },
            RestartCurrentLevel,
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

    private void ApplyPalette(ArenaPaletteId id)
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
