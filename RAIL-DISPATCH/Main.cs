using System;
using Godot;
using RailDispatch.GodotUi;
using RailDispatch.Simulation;
using GodotVec2 = Godot.Vector2;

public sealed partial class Main : Control
{
    private UserSettings _settings = new();
    private CampaignProgress _campaign = new();
    private RailSession? _session;
    private DispatchLaunchConfig? _lastConfig;

    private PanelContainer _topBar = null!;
    private Label _titleLabel = null!;
    private Label _statusBanner = null!;
    private Label _clockLabel = null!;
    private Button _speedBtn = null!;
    private Button _zoomBtn = null!;
    private Button _themeBtn = null!;
    private Button _pauseBtn = null!;
    private Button _helpBtn = null!;
    private Button _menuBtn = null!;

    private RailCanvas _canvas = null!;
    private DispatchSidebar _sidebar = null!;
    private ScreenStackOverlays _overlays = null!;
    private TacticalAudio _audio = null!;

    private bool _outcomeShown;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _settings = UserSettings.Load();
        _campaign = CampaignProgress.LoadFromFile(UserSettings.CampaignSavePath);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        var rootVBox = new VBoxContainer();
        rootVBox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        rootVBox.AddThemeConstantOverride("separation", 0);
        AddChild(rootVBox);

        // Top HUD bar
        _topBar = new PanelContainer();
        rootVBox.AddChild(_topBar);

        var topRow = new HFlowContainer();
        topRow.AddThemeConstantOverride("h_separation", 8);
        topRow.AddThemeConstantOverride("v_separation", 4);
        _topBar.AddChild(topRow);

        _titleLabel = new Label
        {
            Text = "RAIL DISPATCH",
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        topRow.AddChild(_titleLabel);

        _statusBanner = new Label
        {
            Text = "Centro de control ferroviario listo.",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusBanner.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        topRow.AddChild(_statusBanner);

        _clockLabel = new Label { Text = "00:00", VerticalAlignment = VerticalAlignment.Center };
        topRow.AddChild(_clockLabel);

        _speedBtn = MakeTopButton($"Vel {_settings.GameSpeed:0.00}×", CycleGameSpeed);
        topRow.AddChild(_speedBtn);

        var zOutBtn = MakeTopButton("A-", () => StepUiScale(-25));
        _zoomBtn = MakeTopButton($"Zoom {_settings.UiScalePercent}%", CycleUiScale);
        var zInBtn = MakeTopButton("A+", () => StepUiScale(25));
        topRow.AddChild(zOutBtn);
        topRow.AddChild(_zoomBtn);
        topRow.AddChild(zInBtn);

        _themeBtn = MakeTopButton(GetThemeButtonLabel(), TogglePalette);
        topRow.AddChild(_themeBtn);

        _pauseBtn = MakeTopButton("Pausa (P)", TogglePause);
        _helpBtn = MakeTopButton("Ayuda (F1)", OpenHelp);
        _menuBtn = MakeTopButton("Menú", OpenMenu);
        topRow.AddChild(_pauseBtn);
        topRow.AddChild(_helpBtn);
        topRow.AddChild(_menuBtn);

        // Main play area
        var body = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 0);
        rootVBox.AddChild(body);

        _canvas = new RailCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ReducedMotion = _settings.ReducedMotion,
            AllowInput = false
        };
        _canvas.OnStatusMessage = SetStatus;
        _canvas.OnAudioTrigger = PlayEventSound;
        _canvas.OnWorldChanged = () => _sidebar.RefreshImmediate();
        body.AddChild(_canvas);

        _sidebar = new DispatchSidebar();
        _sidebar.OnStatusMessage = SetStatus;
        _sidebar.OnAudioTrigger = PlayEventSound;
        body.AddChild(_sidebar);

        _overlays = new ScreenStackOverlays();
        _overlays.OnStartMatch = StartMatch;
        _overlays.OnResume = ResumeMatch;
        _overlays.OnRestart = RestartMatch;
        _overlays.OnReturnToMenu = OpenMenu;
        _overlays.OnNextNetwork = idx =>
        {
            int clamped = Math.Clamp(idx, 0, NetworkCatalog.Networks.Count - 1);
            StartMatch(new DispatchLaunchConfig(GameMode.Campaign, NetworkCatalog.Networks[clamped].Id));
        };
        _overlays.OnPaletteChanged = idx =>
        {
            _settings.PaletteIndex = idx;
            _settings.Save();
            ApplyPalette(idx);
        };
        _overlays.OnUiScaleChanged = pct => ApplyUiScale(pct, save: true);
        _overlays.OnMuteChanged = muted =>
        {
            _settings.Muted = muted;
            _settings.Save();
            _audio.Muted = muted;
        };
        _overlays.OnReducedMotionChanged = reduced =>
        {
            _settings.ReducedMotion = reduced;
            _settings.Save();
            _canvas.ReducedMotion = reduced;
        };
        AddChild(_overlays);

        _overlays.Initialize(_settings, _campaign);
        ApplyPalette(_settings.PaletteIndex);
        ApplyUiScale(_settings.UiScalePercent, save: false);
        Resized += UpdateSidebarWidth;
    }

    private string GetThemeButtonLabel() => _settings.PaletteIndex == 0 ? "Tema: Oscuro" : "Tema: Claro";

    private void TogglePalette()
    {
        int next = _settings.PaletteIndex == 0 ? 1 : 0;
        _settings.PaletteIndex = next;
        _settings.Save();
        _overlays.SyncPaletteSelection(next);
        ApplyPalette(next);
        _audio.PlayClick();
    }

    private void ApplyPalette(int index)
    {
        var p = GameTheme.GetPalette(index);
        Theme = GameTheme.BuildTheme(p);
        _topBar.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgHeader, p.Border, 1, 0, 8));
        _titleLabel.AddThemeColorOverride("font_color", p.Accent);
        _statusBanner.AddThemeColorOverride("font_color", p.TextPrimary);
        if (_themeBtn != null) _themeBtn.Text = GetThemeButtonLabel();
        _canvas.Palette = p;
        _sidebar.ApplyPalette(p);
        _overlays.ApplyPalette(p);
    }

    private void CycleGameSpeed()
    {
        double next = _settings.GameSpeed switch
        {
            < 0.9 => 1.0,
            < 1.25 => 1.50,
            _ => 0.75
        };
        _settings.GameSpeed = UserSettings.NormalizeGameSpeed(next);
        _speedBtn.Text = $"Vel {_settings.GameSpeed:0.00}×";
        _settings.Save();
        string label = _settings.GameSpeed switch
        {
            < 0.9 => "Lenta",
            < 1.25 => "Normal",
            _ => "Rápida"
        };
        SetStatus($"Velocidad de simulación: {label} ({_settings.GameSpeed:0.00}×)");
    }

    private void StepUiScale(int deltaPct) => ApplyUiScale(_settings.UiScalePercent + deltaPct, save: true);

    private void CycleUiScale()
    {
        int next = _settings.UiScalePercent >= 200 ? 100 : _settings.UiScalePercent + 25;
        ApplyUiScale(next, save: true);
    }

    private void ApplyUiScale(int percent, bool save = false)
    {
        int clamped = Math.Clamp((int)Math.Round(percent / 25.0) * 25, 100, 200);
        _settings.UiScalePercent = clamped;
        var win = GetWindow();
        if (win != null) win.ContentScaleFactor = clamped / 100.0f;
        if (_zoomBtn != null) _zoomBtn.Text = $"Zoom {clamped}%";
        _overlays?.SyncUiScale(clamped);
        UpdateSidebarWidth();
        CallDeferred(nameof(UpdateSidebarWidth));
        if (save) _settings.Save();
    }

    private void UpdateSidebarWidth()
    {
        if (_sidebar == null) return;
        float vpW = GetViewportRect().Size.X;
        float target = Math.Min(320f, Math.Max(220f, vpW * 0.28f));
        _sidebar.CustomMinimumSize = new GodotVec2(target, 0);
    }

    private void StartMatch(DispatchLaunchConfig cfg)
    {
        _lastConfig = cfg;
        _settings.LastNetworkId = cfg.NetworkId;
        _settings.LastMode = cfg.Mode;
        _settings.Save();

        _session = new RailSession(cfg.NetworkId, cfg.Mode);
        _outcomeShown = false;

        string modeBadge = cfg.Mode == GameMode.Endless ? "∞" : $"M{NetworkCatalog.GetIndexById(cfg.NetworkId) + 1}";
        _titleLabel.Text = $"RAIL DISPATCH · {modeBadge}";
        SetStatus($"{_session.Network.Name} — Clic en agujas y semáforos; Espacio para freno de emergencia.");

        _canvas.Session = _session;
        _canvas.AllowInput = true;
        _canvas.RequestFit();
        _sidebar.Bind(_session);
        _overlays.HideOverlay();
        _audio.PlayBellChime();
    }

    private void ResumeMatch()
    {
        if (_session != null) _session.IsPaused = false;
        _canvas.AllowInput = _session != null && _session.Outcome == GameOutcome.Playing;
        _overlays.HideOverlay();
    }

    private void RestartMatch()
    {
        if (_lastConfig != null) StartMatch(_lastConfig);
    }

    private void OpenMenu()
    {
        if (_session != null) _session.IsPaused = true;
        _canvas.AllowInput = false;
        _canvas.ClearHeldKeys();
        _overlays.ShowMenu();
    }

    private void OpenHelp()
    {
        if (_session != null) _session.IsPaused = true;
        _canvas.AllowInput = false;
        _canvas.ClearHeldKeys();
        _overlays.ShowHelp();
    }

    private void TogglePause()
    {
        if (_session == null) return;
        if (_overlays.IsAnyOpen && !_overlays.IsMenuOpen)
        {
            ResumeMatch();
            return;
        }
        _session.IsPaused = true;
        _canvas.AllowInput = false;
        _canvas.ClearHeldKeys();
        _overlays.ShowPause(hasActiveMatch: true);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey ke) return;
        if (IsTextInputFocused()) return;
        if (!_overlays.IsAnyOpen && _session != null && _session.Outcome == GameOutcome.Playing)
        {
            _canvas.HandleKeyEvent(ke);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey ke || !ke.Pressed || ke.Echo) return;
        if (IsTextInputFocused()) return;

        if (ke.CtrlPressed)
        {
            if (ke.Keycode is Key.Plus or Key.Equal or Key.KpAdd)
            {
                StepUiScale(25);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (ke.Keycode is Key.Minus or Key.KpSubtract)
            {
                StepUiScale(-25);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (ke.Keycode is Key.Key0 or Key.Kp0)
            {
                ApplyUiScale(100, save: true);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (ke.Keycode == Key.F1)
        {
            OpenHelp();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (ke.Keycode == Key.Escape)
        {
            if (_overlays.IsAnyOpen && !_overlays.IsMenuOpen) ResumeMatch();
            else if (_session != null) TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (ke.Keycode == Key.P && _session != null)
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (ke.Keycode == Key.Space && !_overlays.IsAnyOpen && _session != null && _session.Outcome == GameOutcome.Playing)
        {
            _session.ToggleEmergencyBrake();
            PlayEventSound(_session.EmergencyBrakeActive ? GameEventKind.EmergencyBrake : GameEventKind.Click);
            _sidebar.RefreshImmediate();
            GetViewport().SetInputAsHandled();
        }
    }

    private bool IsTextInputFocused()
    {
        var focus = GetViewport()?.GuiGetFocusOwner();
        return focus is LineEdit or TextEdit;
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.IsAnyOpen) return;

        double scaled = delta * _settings.GameSpeed;
        while (scaled > 1e-6)
        {
            double step = Math.Min(RailSession.FixedMaxDt, scaled);
            _session.Update(step);
            scaled -= step;
        }

        int mins = (int)(_session.ElapsedSeconds / 60.0);
        int secs = (int)(_session.ElapsedSeconds % 60.0);
        _clockLabel.Text = $"{mins:D2}:{secs:D2}";

        foreach (var ev in _session.DrainEvents())
        {
            if (!string.IsNullOrEmpty(ev.Message)) SetStatus(ev.Message);
            PlayEventSound(ev.Kind);
            if (ev.Kind == GameEventKind.Collision)
            {
                _canvas.SpawnWarningRing(ev.WorldX, ev.WorldY, isCollision: true);
                _canvas.TriggerShake(9.0, 0.36);
            }
            else if (ev.Kind == GameEventKind.NearMissWarning)
            {
                _canvas.SpawnWarningRing(ev.WorldX, ev.WorldY, isCollision: false);
            }
        }

        if (!_outcomeShown && _session.Outcome != GameOutcome.Playing)
        {
            _outcomeShown = true;
            _canvas.AllowInput = false;
            _canvas.ClearHeldKeys();

            if (_session.Outcome == GameOutcome.Victory && _session.Mode == GameMode.Campaign)
            {
                int curIdx = NetworkCatalog.GetIndexById(_session.Network.Id);
                int nextIdx = Math.Min(curIdx + 1, NetworkCatalog.Networks.Count - 1);
                _campaign.RecordCompletion(_session.Network.Id, _session.Score, _session.PunctualityPercent, _session.DeliveredCount, nextIdx, NetworkCatalog.Networks.Count);
                _campaign.SaveToFile(UserSettings.CampaignSavePath);
                _overlays.UpdateCampaignProgress(_campaign);
            }

            _overlays.ShowOutcome(_session);
        }
    }

    private void PlayEventSound(GameEventKind kind)
    {
        switch (kind)
        {
            case GameEventKind.Click: _audio.PlayClick(); break;
            case GameEventKind.SwitchToggled: _audio.PlaySwitchClack(); break;
            case GameEventKind.SignalToggled: _audio.PlaySignalBeep(); break;
            case GameEventKind.TrainSpawned: _audio.PlayTrainHorn(); break;
            case GameEventKind.TrainDeparted: _audio.PlayWhistle(); break;
            case GameEventKind.StationArrival: _audio.PlayBellChime(); break;
            case GameEventKind.TrainDelivered: _audio.PlayCashChime(); break;
            case GameEventKind.UpgradePurchased: _audio.PlayUpgrade(); break;
            case GameEventKind.NearMissWarning: _audio.PlayNearMiss(); break;
            case GameEventKind.Collision:
            case GameEventKind.EmergencyBrake: _audio.PlayCollisionAlarm(); break;
            case GameEventKind.LatePenalty:
            case GameEventKind.ErrorAlert: _audio.PlayAlert(); break;
        }
    }

    private void SetStatus(string msg) => _statusBanner.Text = msg;

    private static Button MakeTopButton(string label, Action onClick)
    {
        var btn = new Button
        {
            Text = label,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(10, 32)
        };
        btn.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        btn.Pressed += onClick;
        return btn;
    }
}
