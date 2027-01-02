using System;
using System.Linq;
using Dune2000.GodotUi;
using Dune2000.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

public sealed partial class Main : Control
{
    private UserSettings _settings = new();
    private CampaignProgress _campaign = new();
    private DuneSession? _session;
    private MatchLaunchConfig? _lastConfig;

    private PanelContainer _topBar = null!;
    private Label _titleLabel = null!;
    private Label _statusBanner = null!;
    private Label _clockLabel = null!;
    private Button _speedBtn = null!;
    private Button _zoomBtn = null!;
    private Button _pauseBtn = null!;
    private Button _helpBtn = null!;
    private Button _menuBtn = null!;

    private BattlefieldCanvas _canvas = null!;
    private CommandSidebar _sidebar = null!;
    private ScreenStackOverlays _overlays = null!;
    private TacticalAudio _audio = null!;

    private double _lastAudioCooldown;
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

        // Top HUD bar (FocusMode = None on all buttons, HFlowContainer wraps cleanly with zoom)
        _topBar = new PanelContainer();
        rootVBox.AddChild(_topBar);

        var topRow = new HFlowContainer();
        topRow.AddThemeConstantOverride("h_separation", 8);
        topRow.AddThemeConstantOverride("v_separation", 4);
        _topBar.AddChild(topRow);

        _titleLabel = new Label
        {
            Text = "DUNE 2000",
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        topRow.AddChild(_titleLabel);

        _statusBanner = new Label
        {
            Text = "Listo para conquistar Arrakis.",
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

        _pauseBtn = MakeTopButton("Pausa (P)", TogglePause);
        _helpBtn = MakeTopButton("Ayuda (F1)", () => OpenHelp());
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

        _canvas = new BattlefieldCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ReducedMotion = _settings.ReducedMotion,
            AllowInput = false
        };
        _canvas.OnStatusMessage = SetStatus;
        _canvas.OnAudioTrigger = PlayEventSound;
        _canvas.OnSelectionChanged = () => _sidebar.RefreshImmediate();
        _canvas.OnPlacementCompleted = () => _sidebar.RefreshImmediate();
        _canvas.OnSuperweaponCompleted = () => _sidebar.RefreshImmediate();
        body.AddChild(_canvas);

        _sidebar = new CommandSidebar();
        _sidebar.OnStatusMessage = SetStatus;
        _sidebar.OnAudioTrigger = PlayEventSound;
        body.AddChild(_sidebar);

        // Create overlays BEFORE calling ApplyPalette / ApplyUiScale
        _overlays = new ScreenStackOverlays();
        _overlays.OnStartMatch = StartMatch;
        _overlays.OnResume = ResumeMatch;
        _overlays.OnRestart = RestartMatch;
        _overlays.OnReturnToMenu = OpenMenu;
        _overlays.OnNextCampaignMission = idx =>
        {
            if (_lastConfig == null) return;
            StartMatch(_lastConfig with { Mode = GameMode.Campaign, MissionIndex = idx });
        };
        _overlays.OnPaletteChanged = idx =>
        {
            _settings.PaletteIndex = idx;
            _settings.Save();
            ApplyPalette(idx);
        };
        _overlays.OnUiScaleChanged = pct =>
        {
            ApplyUiScale(pct, save: true);
        };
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

    private void ApplyPalette(int index)
    {
        var p = GameTheme.GetPalette(index);
        Theme = GameTheme.BuildTheme(p);
        _topBar.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgHeader, p.Border, 1, 0, 8));
        _titleLabel.AddThemeColorOverride("font_color", p.Accent);
        _statusBanner.AddThemeColorOverride("font_color", p.TextPrimary);
        _canvas.Palette = p;
        _sidebar.ApplyPalette(p);
        _overlays.ApplyPalette(p);
    }

    private void CycleGameSpeed()
    {
        double next = _settings.GameSpeed switch
        {
            < 0.9 => 1.0,
            < 1.2 => 1.35,
            _ => 0.75
        };
        _settings.GameSpeed = UserSettings.NormalizeGameSpeed(next);
        _speedBtn.Text = $"Vel {_settings.GameSpeed:0.00}×";
        _settings.Save();
        string label = _settings.GameSpeed switch
        {
            < 0.9 => "Lenta",
            < 1.2 => "Normal",
            _ => "Rápida"
        };
        SetStatus($"Velocidad de juego: {label} ({_settings.GameSpeed:0.00}×)");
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
        float factor = clamped / 100.0f;
        var win = GetWindow();
        if (win != null)
        {
            win.ContentScaleFactor = factor;
        }
        if (_zoomBtn != null)
        {
            _zoomBtn.Text = $"Zoom {clamped}%";
        }
        _overlays?.SyncUiScale(clamped);
        UpdateSidebarWidth();
        CallDeferred(nameof(UpdateSidebarWidth));
        if (save)
        {
            _settings.Save();
        }
    }

    private void UpdateSidebarWidth()
    {
        if (_sidebar == null) return;
        float vpW = GetViewportRect().Size.X;
        float target = Math.Min(320f, Math.Max(220f, vpW * 0.30f));
        _sidebar.CustomMinimumSize = new GodotVec2(target, 0);
    }

    private void StartMatch(MatchLaunchConfig cfg)
    {
        _lastConfig = cfg;
        _settings.LastHouse = cfg.PlayerHouse;
        _settings.LastMapId = cfg.MapId;
        _settings.LastDifficulty = cfg.Difficulty;
        _settings.Save();

        if (cfg.Mode == GameMode.Campaign)
        {
            var mission = CampaignCatalog.Missions[Math.Clamp(cfg.MissionIndex, 0, CampaignCatalog.Missions.Count - 1)];
            var enemy = CampaignCatalog.ResolveEnemyHouse(cfg.PlayerHouse, mission.DefaultEnemyHouse);
            _campaign.House = cfg.PlayerHouse;
            _campaign.CurrentMissionIndex = mission.Index;
            _campaign.SaveToFile(UserSettings.CampaignSavePath);
            _session = new DuneSession(cfg.PlayerHouse, enemy, mission.MapId, mission.Difficulty, GameMode.Campaign, mission);
            _titleLabel.Text = $"DUNE 2000 · M{mission.Index + 1}";
            SetStatus($"{mission.Title}: {mission.ObjectiveText}");
        }
        else
        {
            _session = new DuneSession(
                cfg.PlayerHouse,
                cfg.EnemyHouse,
                cfg.MapId,
                cfg.Difficulty,
                GameMode.Skirmish,
                threeHouseSkirmish: cfg.ThreeHouseSkirmish);
            _titleLabel.Text = cfg.ThreeHouseSkirmish
                ? $"DUNE 2000 · 3 CASAS ({HouseCatalog.HousesById[cfg.PlayerHouse].ShortName})"
                : $"DUNE 2000 · {HouseCatalog.HousesById[cfg.PlayerHouse].ShortName}";
            SetStatus($"{_session.CurrentMap.Name} ({_session.Width}×{_session.Height}) — ¡Conquista la especia!");
        }

        _outcomeShown = false;
        _canvas.Session = _session;
        _canvas.PendingPlacement = null;
        _canvas.PendingSuperweapon = null;
        _canvas.SelectedBuildingId = 0;
        _canvas.AllowInput = true;
        _canvas.CenterOnPlayerBase();
        _sidebar.Bind(_session, _canvas);
        _overlays.HideOverlay();
        _audio.PlayClick();
    }

    private void ResumeMatch()
    {
        if (_session != null) _session.IsPaused = false;
        _canvas.AllowInput = _session != null && _session.Outcome == GameOutcome.Playing;
        _overlays.HideOverlay();
    }

    private void RestartMatch()
    {
        if (_lastConfig != null)
        {
            StartMatch(_lastConfig);
        }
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

        // Forward directional keys to BattlefieldCanvas when playing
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
            if (_canvas.PendingPlacement.HasValue || _canvas.PendingSuperweapon.HasValue)
            {
                _canvas.PendingPlacement = null;
                _canvas.PendingSuperweapon = null;
                SetStatus("Acción cancelada.");
            }
            else if (_overlays.IsAnyOpen && !_overlays.IsMenuOpen)
            {
                ResumeMatch();
            }
            else if (_session != null)
            {
                TogglePause();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (ke.Keycode == Key.P && _session != null)
        {
            TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.IsAnyOpen || _session == null) return;

        int groupSlot = ke.Keycode switch
        {
            Key.Key1 or Key.Kp1 => 1,
            Key.Key2 or Key.Kp2 => 2,
            Key.Key3 or Key.Kp3 => 3,
            Key.Key4 or Key.Kp4 => 4,
            Key.Key5 or Key.Kp5 => 5,
            Key.Key6 or Key.Kp6 => 6,
            Key.Key7 or Key.Kp7 => 7,
            Key.Key8 or Key.Kp8 => 8,
            Key.Key9 or Key.Kp9 => 9,
            _ => 0
        };
        if (groupSlot > 0)
        {
            if (ke.CtrlPressed)
            {
                var selected = _session.GetSelectedPlayerUnits();
                _session.AssignControlGroup(groupSlot, selected.Select(u => u.Id));
                SetStatus(selected.Count > 0
                    ? $"Grupo {groupSlot} asignado ({selected.Count} unidad(es))."
                    : $"Grupo {groupSlot} limpiado.");
            }
            else
            {
                var group = _session.SelectControlGroup(groupSlot);
                if (group.Count > 0)
                {
                    _canvas.SelectedBuildingId = 0;
                    _sidebar.RefreshImmediate();
                    SetStatus($"Grupo {groupSlot} seleccionado ({group.Count} unidad(es)).");
                }
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        switch (ke.Keycode)
        {
            case Key.H:
                _canvas.CenterOnPlayerBase();
                break;
            case Key.K:
                _sidebar.TriggerQuickOrder("stop");
                break;
            case Key.E:
                _sidebar.TriggerQuickOrder("deploy");
                break;
            case Key.X:
                _sidebar.TriggerQuickOrder("selfdestruct");
                break;
        }
    }

    private bool IsTextInputFocused()
    {
        var focus = GetViewport()?.GuiGetFocusOwner();
        return focus is LineEdit or TextEdit;
    }

    public override void _Process(double delta)
    {
        if (_lastAudioCooldown > 0.0) _lastAudioCooldown = Math.Max(0.0, _lastAudioCooldown - delta);

        if (_session == null || _overlays.IsAnyOpen)
        {
            return;
        }

        double scaled = delta * _settings.GameSpeed;
        while (scaled > 1e-6)
        {
            double step = Math.Min(DuneSession.FixedMaxDt, scaled);
            _session.Update(step);
            scaled -= step;
        }

        int mins = (int)(_session.ElapsedSeconds / 60.0);
        int secs = (int)(_session.ElapsedSeconds % 60.0);
        _clockLabel.Text = $"{mins:D2}:{secs:D2}";

        foreach (var ev in _session.DrainEvents())
        {
            if (!string.IsNullOrEmpty(ev.Message) && ev.Team == TeamId.Player)
            {
                SetStatus(ev.Message);
            }
            PlayEventSound(ev.Kind);
            if (ev.Kind == GameEventKind.BigExplosion)
            {
                _canvas.TriggerShake(8.0, 0.35);
            }
            else if (ev.Kind == GameEventKind.WormAttack)
            {
                _canvas.TriggerShake(6.5, 0.28);
            }
        }

        if (!_outcomeShown && _session.Outcome != GameOutcome.Playing)
        {
            _outcomeShown = true;
            _canvas.AllowInput = false;
            _canvas.ClearHeldKeys();
            if (_session.Outcome == GameOutcome.Victory && _session.Mode == GameMode.Campaign && _session.CurrentMission != null)
            {
                _campaign.MarkMissionCompleted(_session.CurrentMission.Index, _session.ElapsedSeconds);
                _campaign.SaveToFile(UserSettings.CampaignSavePath);
                _overlays.UpdateCampaignProgress(_campaign);
            }
            _overlays.ShowOutcome(_session);
        }
    }

    private void PlayEventSound(GameEventKind kind)
    {
        if (_lastAudioCooldown > 0.0 && kind == GameEventKind.WeaponFire) return;
        switch (kind)
        {
            case GameEventKind.WeaponFire:
                _audio.PlayUnitFire();
                _lastAudioCooldown = 0.09;
                break;
            case GameEventKind.SonicBeam:
                _audio.PlaySonicBeam();
                break;
            case GameEventKind.Explosion:
                _audio.PlayExplosion();
                break;
            case GameEventKind.BigExplosion:
                _audio.PlayBigExplosion();
                break;
            case GameEventKind.BuildingPlaced:
            case GameEventKind.BuildingCaptured:
                _audio.PlayBuildPlaced();
                break;
            case GameEventKind.WormWarning:
            case GameEventKind.WormAttack:
                _audio.PlayWormAlarm();
                break;
            case GameEventKind.SuperweaponLaunched:
            case GameEventKind.SuperweaponReady:
                _audio.PlaySuperweapon();
                break;
            case GameEventKind.ErrorAlert:
            case GameEventKind.LowPower:
                _audio.PlayAlert();
                break;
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
