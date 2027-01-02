using System;
using Godot;
using MiniMetro.GodotUi;
using MiniMetro.Simulation;
using GodotVec2 = global::Godot.Vector2;

public sealed partial class WeekClockControl : Control
{
    public float WeekProgress { get; set; }
    public string DayText { get; set; } = "Lun";
    public int WeekNumber { get; set; } = 1;
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(96, 40);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var center = new GodotVec2(20f, Size.Y * 0.5f);
        const float radius = 14f;

        DrawCircle(center, radius, Palette.UiCard);
        DrawArc(center, radius, 0f, Mathf.Tau, 28, Palette.UiBorder, 2f, true);
        DrawArc(center, radius - 2.5f, -MathF.PI * 0.5f, (-MathF.PI * 0.5f) + (MathF.Tau * Math.Clamp(WeekProgress, 0.02f, 1f)), 28, Palette.Accent, 3.5f, true);

        float handAngle = (-MathF.PI * 0.5f) + (MathF.Tau * WeekProgress);
        DrawLine(center, center + new GodotVec2(MathF.Cos(handAngle) * (radius - 4f), MathF.Sin(handAngle) * (radius - 4f)), Palette.Ink, 2f, true);

        var font = ThemeDB.FallbackFont;
        DrawString(font, new GodotVec2(40f, (Size.Y * 0.5f) - 1f), $"S{WeekNumber}", HorizontalAlignment.Left, -1, 13, Palette.TextMuted);
        DrawString(font, new GodotVec2(40f, (Size.Y * 0.5f) + 13f), DayText, HorizontalAlignment.Left, -1, 15, Palette.TextPrimary);
    }
}

public sealed partial class Main : Control
{
    private UserSettings _settings = new();
    private MetroScoreStore _scores = new();
    private MetroSession? _session;
    private MetroLaunchConfig? _lastConfig;

    private PanelContainer _topBar = null!;
    private PanelContainer _bottomDock = null!;
    private Label _cityLabel = null!;
    private WeekClockControl _clockWidget = null!;
    private Label _deliveredLabel = null!;
    private Label _statusLabel = null!;
    private Button _speedPauseBtn = null!;
    private Button _speed1Btn = null!;
    private Button _speed2Btn = null!;
    private Button _undoBtn = null!;
    private Button _zoomBtn = null!;
    private Button _themeBtn = null!;
    private Button _helpBtn = null!;
    private Button _menuBtn = null!;

    private readonly Button[] _lineButtons = new Button[8];
    private Button _toolEditBtn = null!;
    private Button _toolLocoBtn = null!;
    private Button _toolCarBtn = null!;
    private Button _toolHubBtn = null!;
    private Button _toolExpressBtn = null!;
    private Label _tunnelsLabel = null!;
    private Button _creativeAddBtn = null!;
    private Button _creativeShapeBtn = null!;

    private MetroCanvas _canvas = null!;
    private ScreenStackOverlays _overlays = null!;
    private TacticalAudio _audio = null!;

    private int _simSpeed = 1; // 0 = Paused, 1 = 1x, 2 = 2x
    private bool _outcomeShown;
    private float _uiRefreshAccum;
    private float _overcrowdAudioCooldown;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _settings = UserSettings.Load();
        _scores = MetroScoreStore.LoadFromFile(UserSettings.ScoresPath);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        var rootVBox = new VBoxContainer();
        rootVBox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        rootVBox.AddThemeConstantOverride("separation", 0);
        AddChild(rootVBox);

        BuildTopBar(rootVBox);

        _canvas = new MetroCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ReducedMotion = _settings.ReducedMotion,
            AllowInput = false
        };
        _canvas.OnStatusMessage = SetStatus;
        _canvas.OnWorldChanged = RefreshHud;
        _canvas.OnLineConnectAudio = () => _audio.PlayLineConnect();
        _canvas.OnLineRemoveAudio = () => _audio.PlayLineRemove();
        _canvas.OnErrorAudio = () => _audio.PlayError();
        _canvas.OnClickAudio = () => _audio.PlayClick();
        rootVBox.AddChild(_canvas);

        BuildBottomDock(rootVBox);

        _overlays = new ScreenStackOverlays();
        _overlays.OnStartGame = StartGame;
        _overlays.OnResume = ResumeFromOverlay;
        _overlays.OnRestart = () => RequestConfirmedAction(
            "REINICIAR CIUDAD",
            "¿Seguro que deseas reiniciar la red actual? Se perderá el progreso de esta partida.",
            RestartGameImmediate);
        _overlays.OnReturnToMenu = () => RequestConfirmedAction(
            "VOLVER AL MENÚ",
            "¿Seguro que deseas regresar al menú principal?",
            ReturnToMenuImmediate);
        _overlays.OnUpgradeChosen = ApplyWeeklyUpgrade;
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
        _overlays.OnConfirmRestartChanged = confirm =>
        {
            _settings.ConfirmOnRestart = confirm;
            _settings.Save();
        };
        AddChild(_overlays);

        _overlays.Initialize(_settings, _scores);
        ApplyPalette(_settings.PaletteIndex);
        ApplyUiScale(_settings.UiScalePercent, save: false);
        RefreshHud();
    }

    private void BuildTopBar(VBoxContainer rootVBox)
    {
        _topBar = new PanelContainer();
        rootVBox.AddChild(_topBar);

        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 8);
        row.AddThemeConstantOverride("v_separation", 4);
        _topBar.AddChild(row);

        _cityLabel = new Label
        {
            Text = "MINI METRO+",
            VerticalAlignment = VerticalAlignment.Center
        };
        _cityLabel.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        row.AddChild(_cityLabel);

        _clockWidget = new WeekClockControl();
        row.AddChild(_clockWidget);

        _deliveredLabel = new Label
        {
            Text = "Entregados: 0",
            VerticalAlignment = VerticalAlignment.Center
        };
        row.AddChild(_deliveredLabel);

        _statusLabel = new Label
        {
            Text = "Arrastra entre estaciones para diseñar líneas.",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(60, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        row.AddChild(_statusLabel);

        _speedPauseBtn = MakeHudButton("Pausa", () => SetSimSpeed(0));
        _speed1Btn = MakeHudButton("1×", () => SetSimSpeed(1));
        _speed2Btn = MakeHudButton("2×", () => SetSimSpeed(2));
        row.AddChild(_speedPauseBtn);
        row.AddChild(_speed1Btn);
        row.AddChild(_speed2Btn);

        _undoBtn = MakeHudButton("Deshacer (Ctrl+Z)", TriggerUndo);
        row.AddChild(_undoBtn);

        row.AddChild(MakeHudButton("A-", () => StepUiScale(-25)));
        _zoomBtn = MakeHudButton($"Zoom {_settings.UiScalePercent}%", CycleUiScale);
        row.AddChild(_zoomBtn);
        row.AddChild(MakeHudButton("A+", () => StepUiScale(25)));

        _themeBtn = MakeHudButton(GetThemeButtonLabel(), TogglePalette);
        row.AddChild(_themeBtn);

        _helpBtn = MakeHudButton("Ayuda (F1)", OpenHelp);
        _menuBtn = MakeHudButton("Menú", OpenMenuOrPause);
        row.AddChild(_helpBtn);
        row.AddChild(_menuBtn);
    }

    private void BuildBottomDock(VBoxContainer rootVBox)
    {
        _bottomDock = new PanelContainer();
        rootVBox.AddChild(_bottomDock);

        var row = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("h_separation", 8);
        row.AddThemeConstantOverride("v_separation", 6);
        _bottomDock.AddChild(row);

        for (int i = 0; i < 8; i++)
        {
            int lineId = i;
            var btn = MakeHudButton(GameTheme.GetLineLabel(i), () => SelectLine(lineId));
            btn.CustomMinimumSize = new GodotVec2(58, 38);
            btn.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                {
                    ClearLineWithFeedback(lineId);
                }
            };
            _lineButtons[i] = btn;
            row.AddChild(btn);
        }

        _toolEditBtn = MakeHudButton("Trazar", () => SetTool(CanvasTool.EditLines));
        _toolLocoBtn = MakeHudButton("+Locomotora (0)", () => SetTool(CanvasTool.AddLocomotive));
        _toolCarBtn = MakeHudButton("+Vagón (0)", () => SetTool(CanvasTool.AddCarriage));
        _toolHubBtn = MakeHudButton("+Intercambiador (0)", () => SetTool(CanvasTool.AddInterchange));
        _toolExpressBtn = MakeHudButton("Exprés", () => SetTool(CanvasTool.ToggleExpress));
        row.AddChild(_toolEditBtn);
        row.AddChild(_toolLocoBtn);
        row.AddChild(_toolCarBtn);
        row.AddChild(_toolHubBtn);
        row.AddChild(_toolExpressBtn);

        _tunnelsLabel = new Label
        {
            Text = "Túneles: 0",
            VerticalAlignment = VerticalAlignment.Center
        };
        row.AddChild(_tunnelsLabel);

        _creativeAddBtn = MakeHudButton("+Estación", () => SetTool(CanvasTool.CreativeAddStation));
        _creativeShapeBtn = MakeHudButton("Forma: Círculo", CycleCreativeShape);
        _creativeAddBtn.Visible = false;
        _creativeShapeBtn.Visible = false;
        row.AddChild(_creativeAddBtn);
        row.AddChild(_creativeShapeBtn);
    }

    private static Button MakeHudButton(string text, Action onPress)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(48, 36)
        };
        btn.Pressed += onPress;
        return btn;
    }

    private void StartGame(MetroLaunchConfig cfg)
    {
        _lastConfig = cfg;
        _settings.LastCityId = cfg.CityId;
        _settings.LastMode = cfg.Mode;
        _settings.Save();

        var city = CityCatalog.GetById(cfg.CityId);
        int seed = Math.Abs(cfg.CityId.GetHashCode() ^ (int)cfg.Mode ^ (int)(Time.GetTicksMsec() & 0xFFFF));
        _session = new MetroSession(city, cfg.Mode, seed);
        _outcomeShown = false;

        _session.DeliveredEvent += (_, shape, _) => _audio.PlayDelivery((int)shape);
        _session.PickupEvent += (_, _, shape) => _audio.PlayPickup((int)shape);
        _session.StationSpawnEvent += st =>
        {
            _audio.PlayStationSpawn();
            _canvas.TriggerRipple(st.X, st.Y, GameTheme.GetPalette(_settings.PaletteIndex).Accent);
            SetStatus($"Nueva estación {st.Shape.ToSpanishName()} abierta.");
        };
        _session.OvercrowdWarningEvent += (st, _) =>
        {
            if (_overcrowdAudioCooldown <= 0f)
            {
                _audio.PlayOvercrowdPulse();
                _overcrowdAudioCooldown = 3.5f;
            }
            SetStatus($"¡Atención! Estación {st.Shape.ToSpanishName()} (#{st.Id}) saturándose.");
        };
        _session.WeeklyUpgradeReadyEvent += offer =>
        {
            _audio.PlayWeeklyUpgradeChord();
            _overlays.ShowWeeklyUpgrade(offer);
            _canvas.AllowInput = false;
            RefreshHud();
        };
        _session.GameOverEvent += (reason, delivered, week) =>
        {
            if (_outcomeShown) return;
            _outcomeShown = true;
            _audio.PlayGameOver();
            bool isRecord = _scores.RecordResult(_session.City.Id, _session.Mode, delivered, week, _session.DayOfWeekIndex);
            _scores.SaveToFile(UserSettings.ScoresPath);
            _overlays.SyncScores(_scores);
            _overlays.ShowOutcome(_session, isRecord);
            _canvas.AllowInput = false;
            RefreshHud();
        };

        _canvas.Session = _session;
        _canvas.SelectedLineId = 0;
        _canvas.ActiveTool = CanvasTool.EditLines;
        _canvas.ResetCamera();
        _canvas.AllowInput = true;
        _simSpeed = 1;

        _overlays.HideOverlay();
        SetStatus($"{city.Name} ({cfg.Mode.ToDisplayName()}): arrastra estación → estación para abrir L1.");
        RefreshHud();
    }

    private void ApplyWeeklyUpgrade(WeeklyUpgradeType choice)
    {
        if (_session == null) return;
        _session.ApplyWeeklyUpgrade(choice);
        _audio.PlayClick();
        _canvas.AllowInput = true;
        SetStatus($"Mejora aplicada: +1 Locomotora y {choice.ToDisplayTitle()}.");
        RefreshHud();
    }

    private void RequestConfirmedAction(string title, string body, Action action)
    {
        if (_session != null && !_session.GameOver && _settings.ConfirmOnRestart)
        {
            _canvas.AllowInput = false;
            _overlays.ShowConfirm(title, body, action);
        }
        else
        {
            action();
        }
    }

    private void RestartGameImmediate()
    {
        if (_lastConfig != null) StartGame(_lastConfig);
        else ReturnToMenuImmediate();
    }

    private void ReturnToMenuImmediate()
    {
        _canvas.AllowInput = false;
        _overlays.ShowMenu();
        RefreshHud();
    }

    private void ResumeFromOverlay()
    {
        _overlays.HideOverlay();
        _canvas.AllowInput = _session != null && !_session.GameOver;
        RefreshHud();
    }

    private void OpenHelp()
    {
        _canvas.AllowInput = false;
        _overlays.ShowHelp();
    }

    private void OpenMenuOrPause()
    {
        if (_session == null || _session.GameOver)
        {
            ReturnToMenuImmediate();
        }
        else
        {
            _canvas.AllowInput = false;
            _overlays.ShowPause(hasActiveMatch: true);
        }
    }

    private void SetSimSpeed(int speed)
    {
        _simSpeed = Math.Clamp(speed, 0, 2);
        _canvas.SimulationPaused = _simSpeed == 0;
        _audio.PlayClick();
        RefreshHud();
    }

    private void SelectLine(int lineId)
    {
        if (_session == null) return;
        var line = _session.GetLine(lineId);
        if (line == null || !line.Unlocked)
        {
            _audio.PlayError();
            SetStatus($"L{lineId + 1} aún está bloqueada (desbloquéala los domingos).");
            return;
        }
        _canvas.SelectedLineId = lineId;
        _canvas.ActiveTool = CanvasTool.EditLines;
        _audio.PlayClick();
        SetStatus($"Línea seleccionada: {GameTheme.GetLineLabel(lineId)} (clic derecho en el botón para vaciar).");
        RefreshHud();
    }

    private void ClearLineWithFeedback(int lineId)
    {
        if (_session == null) return;
        if (_session.ClearLine(lineId))
        {
            _audio.PlayLineRemove();
            SetStatus($"{GameTheme.GetLineLabel(lineId)} vaciada y recursos devueltos.");
            RefreshHud();
        }
        else if (!string.IsNullOrWhiteSpace(_session.LastError))
        {
            _audio.PlayError();
            SetStatus(_session.LastError);
        }
    }

    private void SetTool(CanvasTool tool)
    {
        _canvas.ActiveTool = tool;
        _audio.PlayClick();
        string msg = tool switch
        {
            CanvasTool.EditLines => "Herramienta Trazar: arrastra entre estaciones o desde un segmento.",
            CanvasTool.AddLocomotive => "Haz clic en una línea activa para añadir una locomotora.",
            CanvasTool.AddCarriage => "Haz clic en una línea activa para añadir un vagón (+6 plazas).",
            CanvasTool.AddInterchange => "Haz clic en una estación para mejorarla a Intercambiador (cap. 12).",
            CanvasTool.ToggleExpress => "Haz clic en una estación (bypass EXP) o tramo (línea exprés).",
            CanvasTool.CreativeAddStation => "Creativo: clic en tierra para añadir estación, o en estación para cambiar forma.",
            _ => string.Empty
        };
        if (!string.IsNullOrEmpty(msg)) SetStatus(msg);
        RefreshHud();
    }

    private void CycleCreativeShape()
    {
        _canvas.CreativeNextShape = (StationShape)(((int)_canvas.CreativeNextShape + 1) % 8);
        _canvas.ActiveTool = CanvasTool.CreativeAddStation;
        _audio.PlayClick();
        RefreshHud();
    }

    private void TriggerUndo()
    {
        if (_session == null) return;
        if (_session.Undo())
        {
            _audio.PlayLineRemove();
            SetStatus("Último cambio de topología deshecho.");
            RefreshHud();
        }
        else if (!string.IsNullOrWhiteSpace(_session.LastError))
        {
            _audio.PlayError();
            SetStatus(_session.LastError);
        }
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
        _topBar.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.UiPanel, p.UiBorder, 0, 0, 8));
        _bottomDock.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.UiPanel, p.UiBorder, 0, 0, 8));
        if (_themeBtn != null) _themeBtn.Text = GetThemeButtonLabel();
        _canvas.Palette = p;
        _clockWidget.Palette = p;
        _overlays.ApplyPalette(p);
        RefreshHud();
    }

    private void StepUiScale(int delta)
    {
        ApplyUiScale(Math.Clamp(_settings.UiScalePercent + delta, 100, 200), save: true);
    }

    private void CycleUiScale()
    {
        int next = _settings.UiScalePercent >= 200 ? 100 : _settings.UiScalePercent + 25;
        ApplyUiScale(next, save: true);
    }

    private void ApplyUiScale(int percent, bool save)
    {
        int clamped = Math.Clamp(percent, 100, 200);
        _settings.UiScalePercent = clamped;
        if (save) _settings.Save();

        float scale = clamped / 100f;
        var win = GetWindow();
        if (win != null) win.ContentScaleFactor = scale;
        _zoomBtn.Text = $"Zoom {clamped}%";
        _overlays.SyncUiScale(clamped);
    }

    private void SetStatus(string text)
    {
        _statusLabel.Text = text;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_overcrowdAudioCooldown > 0f) _overcrowdAudioCooldown = MathF.Max(0f, _overcrowdAudioCooldown - dt);

        if (_session != null && !_overlays.IsAnyOpen && !_session.GameOver && _simSpeed > 0)
        {
            _session.Tick(dt * _simSpeed);
        }

        _uiRefreshAccum += dt;
        if (_uiRefreshAccum >= 0.12f)
        {
            _uiRefreshAccum = 0f;
            RefreshHud();
        }
    }

    private void RefreshHud()
    {
        var p = GameTheme.GetPalette(_settings.PaletteIndex);

        if (_session == null)
        {
            _cityLabel.Text = "MINI METRO+";
            _deliveredLabel.Text = "Entregados: 0";
            _tunnelsLabel.Text = "Túneles: 0";
            _undoBtn.Disabled = true;
            _creativeAddBtn.Visible = false;
            _creativeShapeBtn.Visible = false;
            return;
        }

        _cityLabel.Text = $"{_session.City.Name} · {_session.Mode.ToDisplayName()}";
        _clockWidget.WeekNumber = _session.WeekNumber;
        _clockWidget.DayText = _session.DayOfWeekName;
        _clockWidget.WeekProgress = _session.WeekProgress;
        _clockWidget.QueueRedraw();

        _deliveredLabel.Text = $"Entregados: {_session.DeliveredCount}";
        _tunnelsLabel.Text = $"Túneles: {_session.AvailableTunnels}";
        _undoBtn.Disabled = !_session.CanUndo;

        StyleActiveToggle(_speedPauseBtn, _simSpeed == 0, p);
        StyleActiveToggle(_speed1Btn, _simSpeed == 1, p);
        StyleActiveToggle(_speed2Btn, _simSpeed == 2, p);

        for (int i = 0; i < 8; i++)
        {
            var btn = _lineButtons[i];
            var line = _session.GetLine(i);
            bool unlocked = line != null && line.Unlocked;
            bool selected = _canvas.SelectedLineId == i;
            btn.Disabled = !unlocked;
            var lc = GameTheme.GetLineColor(i, p);
            int trainCount = line?.Trains.Count ?? 0;
            btn.Text = trainCount > 0 ? $"L{i + 1} ({trainCount})" : $"L{i + 1}";

            if (unlocked)
            {
                var bg = selected ? lc : p.UiCard;
                var border = selected ? p.Ink : lc;
                var fg = selected ? GameTheme.GetContrastTextColor(lc) : p.TextPrimary;
                var hoverFg = GameTheme.GetContrastTextColor(lc);
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(bg, border, selected ? 3 : 2, 18, 6));
                btn.AddThemeStyleboxOverride("hover", GameTheme.MakePanelStyle(lc, p.Ink, 2, 18, 6));
                btn.AddThemeColorOverride("font_color", fg);
                btn.AddThemeColorOverride("font_hover_color", hoverFg);
            }
            else
            {
                btn.RemoveThemeStyleboxOverride("normal");
                btn.RemoveThemeStyleboxOverride("hover");
                btn.RemoveThemeColorOverride("font_color");
            }
        }

        int totalLocos = _session.AvailableLocomotives + _session.AvailableExpressTrains;
        _toolLocoBtn.Text = _session.AvailableExpressTrains > 0
            ? $"+Loc ({_session.AvailableLocomotives}) / ★{_session.AvailableExpressTrains}"
            : $"+Locomotora ({totalLocos})";
        _toolCarBtn.Text = $"+Vagón ({_session.AvailableCarriages})";
        _toolHubBtn.Text = $"+Interc. ({_session.AvailableInterchanges})";

        StyleActiveToggle(_toolEditBtn, _canvas.ActiveTool == CanvasTool.EditLines, p);
        StyleActiveToggle(_toolLocoBtn, _canvas.ActiveTool == CanvasTool.AddLocomotive, p);
        StyleActiveToggle(_toolCarBtn, _canvas.ActiveTool == CanvasTool.AddCarriage, p);
        StyleActiveToggle(_toolHubBtn, _canvas.ActiveTool == CanvasTool.AddInterchange, p);
        StyleActiveToggle(_toolExpressBtn, _canvas.ActiveTool == CanvasTool.ToggleExpress, p);

        bool isCreative = _session.Mode == GameMode.Creative;
        _creativeAddBtn.Visible = isCreative;
        _creativeShapeBtn.Visible = isCreative;
        if (isCreative)
        {
            _creativeShapeBtn.Text = $"Forma: {_canvas.CreativeNextShape.ToSpanishName()}";
            StyleActiveToggle(_creativeAddBtn, _canvas.ActiveTool == CanvasTool.CreativeAddStation, p);
        }
    }

    private static void StyleActiveToggle(Button btn, bool active, GamePalette p)
    {
        if (active)
        {
            Color fg = p.IsDark ? p.UiWindow : new Color("#FFFFFF");
            btn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(p.Accent, p.Ink, 2, 6, 7));
            btn.AddThemeColorOverride("font_color", fg);
            btn.AddThemeColorOverride("font_hover_color", fg);
        }
        else
        {
            btn.RemoveThemeStyleboxOverride("normal");
            btn.RemoveThemeColorOverride("font_color");
            btn.RemoveThemeColorOverride("font_hover_color");
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey k || !k.Pressed || k.Echo) return;

        // UI Zoom shortcuts
        if (k.CtrlPressed)
        {
            if (k.Keycode is Key.Equal or Key.Plus or Key.KpAdd) { StepUiScale(25); return; }
            if (k.Keycode is Key.Minus or Key.KpSubtract) { StepUiScale(-25); return; }
            if (k.Keycode == Key.Key0) { ApplyUiScale(100, save: true); return; }
            if (k.Keycode == Key.Z) { TriggerUndo(); return; }
        }

        if (k.Keycode == Key.F1)
        {
            OpenHelp();
            return;
        }

        if (_overlays.IsUpgradeOpen) return;

        if (k.Keycode == Key.Escape)
        {
            if (_overlays.IsAnyOpen && !_overlays.IsMenuOpen)
            {
                ResumeFromOverlay();
            }
            else if (_canvas.ActiveTool != CanvasTool.EditLines)
            {
                SetTool(CanvasTool.EditLines);
            }
            else
            {
                OpenMenuOrPause();
            }
            return;
        }

        if (_overlays.IsAnyOpen || _session == null) return;

        if (k.Keycode is Key.P or Key.Space)
        {
            SetSimSpeed(_simSpeed == 0 ? 1 : 0);
            return;
        }

        if (k.Keycode >= Key.Key1 && k.Keycode <= Key.Key8)
        {
            SelectLine((int)(k.Keycode - Key.Key1));
        }
    }
}
