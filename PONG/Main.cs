using System;
using global::Godot;
using Pong.Godot;
using Pong.Simulation;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private PongConfig _currentConfig = new();
    private PongSession? _session;
    private PongPaletteId _paletteId = PongPaletteId.CrtRetroClasico;
    private PongPalette _palette = GameTheme.CrtRetroClasico;
    private float _uiScale = 1.0f;
    private int _matchCounter;
    private double _accumulator;
    private bool _summaryShown;
    private bool _inMainMenu = true;
    private bool _tournamentEnabled;
    private int _tournamentStageIndex;

    private Control _gameRoot = null!;
    private Label _statusLabel = null!;
    private Button _tournamentBtn = null!;
    private Button _zoomBtn = null!;
    private Button _muteBtn = null!;
    private CourtCanvas _canvas = null!;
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
        AddChild(_overlays);

        ApplyPalette(_paletteId);
        ApplyZoom(_uiScale);

        // Start a background demo/idle court snapshot so the menu floats over a crisp court.
        _session = new PongSession(_currentConfig);
        _canvas.UpdateSnapshot(_session.GetSnapshot(), 0.0);

        ShowMainMenuOverlay();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_gameRoot);

        // Top compact HUD toolbar
        var bar = new PanelContainer();
        bar.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 0, 0, 8));
        _gameRoot.AddChild(bar);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        bar.AddChild(row);

        var title = new Label { Text = "Pong — Duelo Arcade" };
        title.AddThemeFontSizeOverride("font_size", 18);
        row.AddChild(title);

        _statusLabel = new Label
        {
            Text = "1P vs IA · Normal · Clásico Puro",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        row.AddChild(_statusLabel);

        _tournamentBtn = new Button { Text = "Torneo: OFF", TooltipText = "Alternar / avanzar rival del Torneo Arcade", FocusMode = FocusModeEnum.None };
        _tournamentBtn.Pressed += CycleTournamentStage;
        row.AddChild(_tournamentBtn);

        var zoomDown = new Button { Text = "A-", FocusMode = FocusModeEnum.None };
        zoomDown.Pressed += () => StepZoom(-0.25f);
        row.AddChild(zoomDown);

        _zoomBtn = new Button { Text = $"{Mathf.RoundToInt(_uiScale * 100f)}%", FocusMode = FocusModeEnum.None };
        _zoomBtn.Pressed += () => ApplyZoom(1.0f);
        row.AddChild(_zoomBtn);

        var zoomUp = new Button { Text = "A+", FocusMode = FocusModeEnum.None };
        zoomUp.Pressed += () => StepZoom(0.25f);
        row.AddChild(zoomUp);

        _muteBtn = new Button { Text = _settings.Muted ? "Audio OFF" : "Audio ON", FocusMode = FocusModeEnum.None };
        _muteBtn.Pressed += ToggleMute;
        row.AddChild(_muteBtn);

        var helpBtn = new Button { Text = "?", FocusMode = FocusModeEnum.None };
        helpBtn.Pressed += ToggleInstructions;
        row.AddChild(helpBtn);

        var pauseBtn = new Button { Text = "Pausa", FocusMode = FocusModeEnum.None };
        pauseBtn.Pressed += TogglePause;
        row.AddChild(pauseBtn);

        // Court canvas fills the remaining space.
        _canvas = new CourtCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _canvas.SetReducedMotion(_settings.ReducedMotion);
        _canvas.SetUiScale(_uiScale);
        _gameRoot.AddChild(_canvas);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _inMainMenu || _overlays.HasActiveOverlay)
        {
            return;
        }

        if (_session.IsFinished)
        {
            if (!_summaryShown)
            {
                _summaryShown = true;
                _overlays.ShowSummary(_session.BuildSummary(), Rematch, ShowMainMenuOverlay);
            }
            return;
        }

        double leftAxis = ReadLeftInput();
        double rightAxis = _currentConfig.Mode == PongMode.TwoPlayersLocal ? ReadRightInput() : 0.0;
        var input = new PongInput(leftAxis, rightAxis);

        _accumulator += Math.Min(delta, 0.05);
        while (_accumulator >= PongSession.FixedDt && !_session.IsFinished)
        {
            var snap = _session.Step(input, PongSession.FixedDt);
            HandleAudioEvents(snap);
            _canvas.UpdateSnapshot(snap, PongSession.FixedDt);
            _accumulator -= PongSession.FixedDt;
        }

        if (_session.IsFinished && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowSummary(_session.BuildSummary(), Rematch, ShowMainMenuOverlay);
        }
    }

    private double ReadLeftInput()
    {
        double axis = 0.0;
        if (Input.IsKeyPressed(Key.W)) axis -= 1.0;
        if (Input.IsKeyPressed(Key.S)) axis += 1.0;

        // In 1P mode, both W/S and Up/Down drive Player 1 for maximum comfort.
        if (_currentConfig.Mode == PongMode.OnePlayerVsAi)
        {
            if (Input.IsKeyPressed(Key.Up)) axis -= 1.0;
            if (Input.IsKeyPressed(Key.Down)) axis += 1.0;
        }

        return Math.Clamp(axis, -1.0, 1.0);
    }

    private static double ReadRightInput()
    {
        double axis = 0.0;
        if (Input.IsKeyPressed(Key.Up)) axis -= 1.0;
        if (Input.IsKeyPressed(Key.Down)) axis += 1.0;
        return Math.Clamp(axis, -1.0, 1.0);
    }

    private void HandleAudioEvents(PongSnapshot snap)
    {
        for (int i = 0; i < snap.Events.Count; i++)
        {
            var ev = snap.Events[i];
            switch (ev.Type)
            {
                case PongEventType.PaddleHitLeft:
                    _audio.PlayPaddleLeft(ev.Spin);
                    break;
                case PongEventType.PaddleHitRight:
                    _audio.PlayPaddleRight(ev.Spin);
                    break;
                case PongEventType.WallBounce:
                    _audio.PlayWallBounce();
                    break;
                case PongEventType.PortalWrap:
                    _audio.PlayPortalWrap();
                    break;
                case PongEventType.BumperHit:
                    _audio.PlayBumperHit();
                    break;
                case PongEventType.MultiballSpawned:
                    _audio.PlayMultiballSpawn();
                    break;
                case PongEventType.ServeReleased:
                    _audio.PlayServeRelease();
                    break;
                case PongEventType.PointScoredLeft:
                case PongEventType.PointScoredRight:
                    _audio.PlayPointScored();
                    break;
                case PongEventType.MatchWon:
                    _audio.PlayVictory();
                    break;
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        // Global zoom shortcuts: Ctrl++ / Ctrl+- / Ctrl+0
        if (key.CtrlPressed)
        {
            if (key.Keycode == Key.Equal || key.Keycode == Key.Plus || key.Keycode == Key.KpAdd)
            {
                StepZoom(0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Minus || key.Keycode == Key.KpSubtract)
            {
                StepZoom(-0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Key0 || key.Keycode == Key.Kp0)
            {
                ApplyZoom(1.0f);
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

        if (key.Keycode == Key.M)
        {
            ToggleMute();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.R && _session != null && !_inMainMenu && (_session.IsFinished || !_overlays.HasActiveOverlay))
        {
            Rematch();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Escape || key.Keycode == Key.P)
        {
            if (_overlays.IsInstructionsOnTop)
            {
                _overlays.Pop();
            }
            else if (!_inMainMenu && !(_session?.IsFinished ?? false))
            {
                TogglePause();
            }
            GetViewport().SetInputAsHandled();
        }
    }

    private void CycleTournamentStage()
    {
        if (!_tournamentEnabled)
        {
            _tournamentEnabled = true;
            _tournamentStageIndex = 0;
        }
        else if (_tournamentStageIndex + 1 < PongSession.TournamentOpponents.Count)
        {
            _tournamentStageIndex++;
        }
        else
        {
            _tournamentEnabled = false;
            _tournamentStageIndex = 0;
        }

        if (_tournamentEnabled)
        {
            _matchCounter++;
            _session = new PongSession(_currentConfig with { Seed = 2026 + (_matchCounter * 17) });
            var opp = _session.SetTournamentStage(_tournamentStageIndex);
            _currentConfig = _session.Config;
            _accumulator = 0.0;
            _summaryShown = false;
            _inMainMenu = false;
            _overlays.ClearAll();
            _canvas.ResetEffects();
            _canvas.SetActiveOpponentLabel($"TORNEO {opp.Stage + 1}/4 · {opp.Name.ToUpperInvariant()} ({opp.Title})");
            _canvas.UpdateSnapshot(_session.GetSnapshot(), 0.0);
        }
        else
        {
            _canvas.SetActiveOpponentLabel(null);
            StartMatch(_currentConfig);
        }

        UpdateStatusLabel();
    }

    private void StartMatch(PongConfig config)
    {
        _matchCounter++;
        _currentConfig = config with { Seed = 2026 + (_matchCounter * 17) };
        _session = new PongSession(_currentConfig);
        if (_tournamentEnabled)
        {
            var opp = _session.SetTournamentStage(_tournamentStageIndex);
            _currentConfig = _session.Config;
            _canvas.SetActiveOpponentLabel($"TORNEO {opp.Stage + 1}/4 · {opp.Name.ToUpperInvariant()} ({opp.Title})");
        }
        else
        {
            _canvas.SetActiveOpponentLabel(null);
        }
        _accumulator = 0.0;
        _summaryShown = false;
        _inMainMenu = false;

        _overlays.ClearAll();
        _canvas.ResetEffects();
        _canvas.UpdateSnapshot(_session.GetSnapshot(), 0.0);
        UpdateStatusLabel();
    }

    private void Rematch()
    {
        StartMatch(_currentConfig);
    }

    private void ShowMainMenuOverlay()
    {
        _inMainMenu = true;
        _summaryShown = false;
        _overlays.ShowMainMenu(
            _currentConfig,
            _paletteId,
            _uiScale,
            _settings.ReducedMotion,
            _settings.Muted,
            StartMatch,
            ApplyPalette,
            ApplyZoom,
            SetReducedMotion,
            SetMuted,
            ToggleInstructions,
            () => _overlays.ShowCredits(),
            () => GetTree().Quit());
    }

    private void TogglePause()
    {
        if (_inMainMenu) return;

        if (_overlays.HasActiveOverlay)
        {
            _overlays.Pop();
            return;
        }

        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _settings.ReducedMotion,
            _settings.Muted,
            () => _overlays.Pop(),
            Rematch,
            ShowMainMenuOverlay,
            ApplyPalette,
            ApplyZoom,
            SetReducedMotion,
            SetMuted,
            ToggleInstructions,
            () => _overlays.ShowCredits());
    }

    private void ToggleInstructions()
    {
        _overlays.ShowInstructions();
    }

    private void ToggleMute()
    {
        SetMuted(!_settings.Muted);
    }

    private void SetMuted(bool muted)
    {
        _settings.Muted = muted;
        _audio.Muted = muted;
        _muteBtn.Text = muted ? "Audio OFF" : "Audio ON";
        _settings.Save();
    }

    private void SetReducedMotion(bool reducedMotion)
    {
        _settings.ReducedMotion = reducedMotion;
        _canvas.SetReducedMotion(reducedMotion);
        _settings.Save();
    }

    private void ApplyPalette(PongPaletteId paletteId)
    {
        _paletteId = paletteId;
        _palette = GameTheme.Get(paletteId);
        _settings.PaletteId = paletteId;
        Theme = GameTheme.BuildGodotTheme(_palette);
        _canvas.ApplyPalette(_palette);
        _overlays.ApplyPalette(_palette);
        _settings.Save();
    }

    private void StepZoom(float delta)
    {
        ApplyZoom(_uiScale + delta);
    }

    private void ApplyZoom(float nextScale)
    {
        _uiScale = Mathf.Clamp(nextScale, 1.0f, 2.0f);
        _settings.UiScale = _uiScale;
        _zoomBtn.Text = $"{Mathf.RoundToInt(_uiScale * 100f)}%";
        _canvas.SetUiScale(_uiScale);
        if (Theme != null)
        {
            Theme.DefaultFontSize = Mathf.RoundToInt(15f * Math.Min(_uiScale, 1.6f));
        }
        _settings.Save();
    }

    private void UpdateStatusLabel()
    {
        if (_tournamentEnabled && _session?.ActiveOpponent is TournamentOpponent opp)
        {
            _tournamentBtn.Text = $"Torneo: {opp.Name} ({opp.Stage + 1}/4)";
            _statusLabel.Text = $"Torneo {opp.Stage + 1}/4: {opp.Name} ({opp.Difficulty}) · Meta {opp.TargetScore} · {opp.Modifier}";
            return;
        }

        _tournamentBtn.Text = "Torneo: OFF";
        string modeText = _currentConfig.Mode == PongMode.OnePlayerVsAi
            ? $"1P vs IA ({_currentConfig.Difficulty})"
            : "2P Local";
        _statusLabel.Text = $"{modeText} · Meta {_currentConfig.TargetScore} · {_currentConfig.Modifier}";
    }
}
