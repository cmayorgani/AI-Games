using System;
using Godot;
using ScorchedTanks.GodotUi;
using ScorchedTanks.Simulation;
using GodotVec2 = Godot.Vector2;

public sealed partial class Main : Control
{
    private UserSettings _settings = new();
    private ScorchedSession? _session;
    private MatchConfig? _lastConfig;

    private PanelContainer _topBar = null!;
    private Label _titleLabel = null!;
    private Label _statusBanner = null!;
    private Label _roundLabel = null!;
    private Label _windLabel = null!;
    private Button _zoomBtn = null!;
    private Button _pauseBtn = null!;
    private Button _helpBtn = null!;
    private Button _menuBtn = null!;

    private BattlefieldCanvas _canvas = null!;
    private HudControlBar _hudBar = null!;
    private ScreenStackOverlays _overlays = null!;
    private TacticalAudio _audio = null!;

    private bool _aiWaiting;
    private double _aiDelayTimer;
    private bool _roundModalShown;
    private bool _matchModalShown;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _settings = UserSettings.Load();
        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        var rootVBox = new VBoxContainer();
        rootVBox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        rootVBox.AddThemeConstantOverride("separation", 0);
        AddChild(rootVBox);

        // Top HUD bar (FocusMode = None on all buttons, HFlowContainer wraps cleanly at zoom 100–200%)
        _topBar = new PanelContainer();
        rootVBox.AddChild(_topBar);

        var topRow = new HFlowContainer();
        topRow.AddThemeConstantOverride("h_separation", 8);
        topRow.AddThemeConstantOverride("v_separation", 4);
        _topBar.AddChild(topRow);

        _titleLabel = new Label
        {
            Text = "SCORCHED TANKS",
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        topRow.AddChild(_titleLabel);

        _statusBanner = new Label
        {
            Text = "Listo para la batalla balística.",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusBanner.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        topRow.AddChild(_statusBanner);

        _roundLabel = new Label { Text = "Ronda -/-", VerticalAlignment = VerticalAlignment.Center };
        _roundLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        topRow.AddChild(_roundLabel);

        _windLabel = new Label { Text = "Viento 0.0", VerticalAlignment = VerticalAlignment.Center };
        _windLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        topRow.AddChild(_windLabel);

        var zOutBtn = MakeTopButton("A-", () => StepUiScale(-25));
        _zoomBtn = MakeTopButton($"Zoom {_settings.UiScalePercent}%", CycleUiScale);
        var zInBtn = MakeTopButton("A+", () => StepUiScale(25));
        topRow.AddChild(zOutBtn);
        topRow.AddChild(_zoomBtn);
        topRow.AddChild(zInBtn);

        _pauseBtn = MakeTopButton("Pausa (P)", TogglePause);
        _helpBtn = MakeTopButton("Ayuda (F1)", OpenHelp);
        _menuBtn = MakeTopButton("Menú", OpenMenu);
        topRow.AddChild(_pauseBtn);
        topRow.AddChild(_helpBtn);
        topRow.AddChild(_menuBtn);

        // Battlefield canvas
        _canvas = new BattlefieldCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ReducedMotion = _settings.ReducedMotion,
            AllowInput = false
        };
        _canvas.OnAimChangedByPointer = (_, _) => _hudBar.Refresh();
        _canvas.OnTeleportClick = x =>
        {
            if (_session != null && _session.TeleportActiveTank(x))
            {
                _hudBar.Refresh();
            }
        };
        _canvas.OnStatusMessage = SetStatus;
        rootVBox.AddChild(_canvas);

        // Bottom control bar
        _hudBar = new HudControlBar();
        _hudBar.OnAimEdited = (angle, power) =>
        {
            _session?.SetAim(angle, power);
            _hudBar.Refresh();
        };
        _hudBar.OnWeaponSelected = w =>
        {
            _session?.SelectWeapon(w);
            _hudBar.Refresh();
        };
        _hudBar.OnFirePressed = FireHumanWeapon;
        _hudBar.OnShieldPressed = () =>
        {
            _session?.ActivateShield();
            _hudBar.Refresh();
        };
        _hudBar.OnTeleportPressed = () =>
        {
            if (_session != null)
            {
                _session.SelectWeapon(WeaponId.Teleport);
                SetStatus("Haz clic en el campo para teletransportarte.");
                _hudBar.Refresh();
            }
        };
        _hudBar.OnMoveTankPressed = dx =>
        {
            _session?.MoveActiveTank(dx);
            _hudBar.Refresh();
        };
        rootVBox.AddChild(_hudBar);

        // Overlay stack
        _overlays = new ScreenStackOverlays
        {
            OnStartMatch = StartMatch,
            OnResume = ResumeMatch,
            OnRestart = RestartMatch,
            OnReturnToMenu = OpenMenu,
            OnNextRound = StartNextRound,
            OnPaletteChanged = idx =>
            {
                _settings.PaletteIndex = idx;
                _settings.Save();
                ApplyPalette(idx);
            },
            OnUiScaleChanged = pct => ApplyUiScale(pct, save: true),
            OnMuteChanged = muted =>
            {
                _settings.Muted = muted;
                _settings.Save();
                _audio.Muted = muted;
            },
            OnReducedMotionChanged = reduced =>
            {
                _settings.ReducedMotion = reduced;
                _settings.Save();
                _canvas.ReducedMotion = reduced;
            },
            OnPlaySfx = PlayEventSound,
            OnStatusMessage = SetStatus
        };
        AddChild(_overlays);

        _overlays.Initialize(_settings);
        ApplyPalette(_settings.PaletteIndex);
        ApplyUiScale(_settings.UiScalePercent, save: false);
    }

    private void ApplyPalette(int index)
    {
        var p = GameTheme.GetPalette(index);
        Theme = GameTheme.BuildTheme(p);
        _topBar.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgHeader, p.Border, 1, 0, 8));
        _titleLabel.AddThemeColorOverride("font_color", p.Accent);
        _windLabel.AddThemeColorOverride("font_color", p.Accent);
        _canvas.Palette = p;
        _hudBar.ApplyPalette(p);
        _overlays.ApplyPalette(p);
    }

    private void StepUiScale(int deltaPct) => ApplyUiScale(_settings.UiScalePercent + deltaPct, save: true);

    private void CycleUiScale()
    {
        int next = _settings.UiScalePercent >= 200 ? 100 : _settings.UiScalePercent + 25;
        ApplyUiScale(next, save: true);
    }

    private void ApplyUiScale(int percent, bool save)
    {
        int clamped = Math.Clamp((int)Math.Round(percent / 25.0) * 25, 100, 200);
        _settings.UiScalePercent = clamped;
        var win = GetWindow();
        if (win != null)
        {
            win.ContentScaleFactor = clamped / 100.0f;
        }
        _zoomBtn.Text = $"Zoom {clamped}%";
        _overlays.SyncUiScale(clamped);
        if (save) _settings.Save();
    }

    private void StartMatch(MatchConfig cfg)
    {
        _lastConfig = cfg;
        _session = new ScorchedSession(cfg);
        _roundModalShown = false;
        _matchModalShown = false;
        _aiWaiting = false;

        _canvas.Session = _session;
        _canvas.AllowInput = true;
        _hudBar.Bind(_session);
        _overlays.HideOverlay();
        _titleLabel.Text = $"SCORCHED TANKS · {_session.Biome.Name}";
        UpdateHeaderReadouts();
        SetStatus($"Ronda 1/{_session.TotalRounds} — Turno de {_session.ActiveTank.Name}");
        _audio.PlayClick();
    }

    private void StartNextRound()
    {
        if (_session == null) return;
        _session.ProceedToNextRound();
        _roundModalShown = false;
        _aiWaiting = false;
        _canvas.AllowInput = true;
        _overlays.HideOverlay();
        _hudBar.Refresh();
        UpdateHeaderReadouts();
        _audio.PlayClick();
    }

    private void ResumeMatch()
    {
        if (_session != null) _session.IsPaused = false;
        _canvas.AllowInput = _session != null && _session.Phase == TurnPhase.Aiming;
        _overlays.HideOverlay();
    }

    private void RestartMatch()
    {
        if (_lastConfig != null)
        {
            StartMatch(_lastConfig with { Seed = System.Environment.TickCount });
        }
    }

    private void OpenMenu()
    {
        if (_session != null) _session.IsPaused = true;
        _canvas.AllowInput = false;
        _overlays.ShowMenu();
    }

    private void OpenHelp()
    {
        if (_session != null) _session.IsPaused = true;
        _canvas.AllowInput = false;
        _overlays.ShowHelp();
    }

    private void TogglePause()
    {
        if (_session == null) return;
        if (_overlays.IsShopOpen) return;
        if (_overlays.IsAnyOpen && !_overlays.IsMenuOpen)
        {
            ResumeMatch();
            return;
        }
        _session.IsPaused = true;
        _canvas.AllowInput = false;
        _overlays.ShowPause();
    }

    private void FireHumanWeapon()
    {
        if (_session == null || _session.Phase != TurnPhase.Aiming || _session.ActiveTank.IsAi) return;
        _session.FireSelectedWeapon();
        _hudBar.Refresh();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey ke || !ke.Pressed) return;

        if (ke.CtrlPressed && !ke.Echo)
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

        if (!ke.Echo)
        {
            if (ke.Keycode == Key.F1)
            {
                OpenHelp();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (ke.Keycode == Key.Escape)
            {
                if (_session != null && _session.TeleportTargetMode)
                {
                    _session.TeleportTargetMode = false;
                    _session.SelectWeapon(WeaponId.StandardShell);
                    _hudBar.Refresh();
                    SetStatus("Teletransporte cancelado.");
                }
                else if (_overlays.IsAnyOpen && !_overlays.IsMenuOpen && !_overlays.IsShopOpen)
                {
                    ResumeMatch();
                }
                else if (_session != null && !_overlays.IsShopOpen)
                {
                    TogglePause();
                }
                GetViewport().SetInputAsHandled();
                return;
            }
            if (ke.Keycode == Key.P && _session != null && !_overlays.IsShopOpen)
            {
                TogglePause();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (_overlays.IsAnyOpen || _session == null || _session.Phase != TurnPhase.Aiming || _session.ActiveTank.IsAi)
        {
            return;
        }

        float step = ke.ShiftPressed ? 5f : 1f;
        switch (ke.Keycode)
        {
            case Key.Left:
                _session.AdjustAim(step, 0f);
                _hudBar.Refresh();
                break;
            case Key.Right:
                _session.AdjustAim(-step, 0f);
                _hudBar.Refresh();
                break;
            case Key.Up:
                _session.AdjustAim(0f, step);
                _hudBar.Refresh();
                break;
            case Key.Down:
                _session.AdjustAim(0f, -step);
                _hudBar.Refresh();
                break;
            case Key.Q:
                if (!ke.Echo) { _session.CycleWeapon(-1); _hudBar.Refresh(); }
                break;
            case Key.E:
                if (!ke.Echo) { _session.CycleWeapon(1); _hudBar.Refresh(); }
                break;
            case Key.A:
                _session.MoveActiveTank(-4f);
                _hudBar.Refresh();
                break;
            case Key.D:
                _session.MoveActiveTank(4f);
                _hudBar.Refresh();
                break;
            case Key.Space:
            case Key.Enter:
            case Key.KpEnter:
                if (!ke.Echo) FireHumanWeapon();
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.IsAnyOpen) return;

        double remaining = delta;
        while (remaining > 1e-6)
        {
            double step = Math.Min(SimulationConstants.FixedMaxDt, remaining);
            _session.Update(step);
            remaining -= step;
        }

        // Handle AI turn pacing
        if (_session.Phase == TurnPhase.Aiming && _session.ActiveTank.IsAi && _session.ActiveTank.Alive)
        {
            if (!_aiWaiting)
            {
                _aiWaiting = true;
                _aiDelayTimer = _settings.ReducedMotion ? 0.35 : 0.78;
                var sol = _session.ComputeAiShot();
                _session.SelectWeapon(sol.Weapon);
                _session.SetAim(sol.AngleDeg, sol.Power);
                _hudBar.Refresh();
                SetStatus($"{_session.ActiveTank.Name} calculando tiro...");
            }
            else
            {
                _aiDelayTimer -= delta;
                if (_aiDelayTimer <= 0.0)
                {
                    _aiWaiting = false;
                    _session.FireSelectedWeapon();
                    _hudBar.Refresh();
                }
            }
        }
        else
        {
            _aiWaiting = false;
        }

        foreach (var ev in _session.DrainEvents())
        {
            if (!string.IsNullOrEmpty(ev.Message)) SetStatus(ev.Message);
            PlayEventSound(ev.Kind);
            if (ev.Kind is GameEventKind.Explosion or GameEventKind.NuclearRumble)
            {
                var w = ev.Kind == GameEventKind.NuclearRumble ? WeaponId.TacticalNuke : WeaponId.HeavyMortar;
                _canvas.TriggerExplosionEffects(ev.X, ev.Y, ev.Radius, w);
            }
        }

        UpdateHeaderReadouts();
        _hudBar.Refresh();

        if (!_roundModalShown && _session.Phase == TurnPhase.RoundOver)
        {
            _roundModalShown = true;
            _canvas.AllowInput = false;
            _overlays.ShowShop(_session);
        }
        else if (!_matchModalShown && _session.Phase == TurnPhase.MatchOver)
        {
            _matchModalShown = true;
            _canvas.AllowInput = false;
            _overlays.ShowSummary(_session);
        }
    }

    private void UpdateHeaderReadouts()
    {
        if (_session == null) return;
        _roundLabel.Text = $"Ronda {_session.CurrentRound}/{_session.TotalRounds}";
        string arrow = _session.Wind > 0.2f ? "→" : _session.Wind < -0.2f ? "←" : "·";
        _windLabel.Text = $"Viento {arrow} {Math.Abs(_session.Wind):0.0}";
    }

    private void PlayEventSound(GameEventKind kind)
    {
        switch (kind)
        {
            case GameEventKind.CannonFire: _audio.PlayCannonBoom(); break;
            case GameEventKind.MortarFire: _audio.PlayMortarThump(); break;
            case GameEventKind.LaserZap: _audio.PlayLaserZap(); break;
            case GameEventKind.RailCrack: _audio.PlayRailCrack(); break;
            case GameEventKind.MirvSplit: _audio.PlayMirvPop(); break;
            case GameEventKind.DirtRumble: _audio.PlayDirtRumble(); break;
            case GameEventKind.Explosion: _audio.PlayExplosion(); break;
            case GameEventKind.NuclearRumble: _audio.PlayNuclearRumble(); break;
            case GameEventKind.ShieldPing: _audio.PlayShieldPing(); break;
            case GameEventKind.TeleportHum: _audio.PlayTeleportHum(); break;
            case GameEventKind.ParachuteDeploy: _audio.PlayParachuteDeploy(); break;
            case GameEventKind.NapalmBurn: _audio.PlayNapalmBurn(); break;
            case GameEventKind.CashChime: _audio.PlayCashChime(); break;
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
