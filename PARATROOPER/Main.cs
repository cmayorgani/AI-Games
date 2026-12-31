using System;
using Godot;
using Paratrooper.GodotUi;
using Paratrooper.Simulation;
using GodotVec2 = global::Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private const double FixedDt = 1.0 / 120.0;

    private UserSettings _settings = new();
    private ParatrooperSession? _session;
    private ParatrooperPaletteId _paletteId = ParatrooperPaletteId.CgaClasico1982;
    private ParatrooperPalette _palette = GameTheme.CgaClasico1982;
    private float _uiScale = 1.0f;
    private double _accumulator;
    private bool _summaryShown;
    private bool _inMainMenu = true;
    private bool _fireQueued;
    private double? _mouseAimAngle;
    private int _seedCounter = 1982;

    private Control _gameRoot = null!;
    private Label _statusLabel = null!;
    private Button _zoomBtn = null!;
    private Button _muteBtn = null!;
    private SkyCanvas _canvas = null!;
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

        // Create and attach overlays BEFORE applying palette/zoom so _overlays is never null.
        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        AddChild(_overlays);

        ApplyPalette(_paletteId);
        ApplyUiScale(_uiScale, save: false);

        _canvas.SetReducedMotion(_settings.ReducedMotion);
        _canvas.SetUseMouseAim(_settings.UseMouseAim);

        _session = new ParatrooperSession(new ParatrooperConfig
        {
            Mode = _settings.SelectedMode,
            Seed = _seedCounter
        });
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
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var bar = new PanelContainer();
        bar.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 0, 0, 8));
        _gameRoot.AddChild(bar);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        bar.AddChild(row);

        var title = new Label { Text = "Paratrooper — Defensa Antiaérea" };
        title.AddThemeFontSizeOverride("font_size", 18);
        row.AddChild(title);

        _statusLabel = new Label
        {
            Text = "Listo",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        row.AddChild(_statusLabel);

        var zoomDown = new Button { Text = "A-", TooltipText = "Reducir zoom (Ctrl+-)" };
        zoomDown.Pressed += () => StepZoom(-0.25f);
        row.AddChild(zoomDown);

        _zoomBtn = new Button { Text = "100%", TooltipText = "Ciclar zoom (100%–200%)" };
        _zoomBtn.Pressed += CycleZoom;
        row.AddChild(_zoomBtn);

        var zoomUp = new Button { Text = "A+", TooltipText = "Aumentar zoom (Ctrl++)" };
        zoomUp.Pressed += () => StepZoom(0.25f);
        row.AddChild(zoomUp);

        _muteBtn = new Button { Text = _settings.Muted ? "🔇" : "🔊", TooltipText = "Silenciar (M)" };
        _muteBtn.Pressed += () => SetMuted(!_settings.Muted);
        row.AddChild(_muteBtn);

        var helpBtn = new Button { Text = "?", TooltipText = "Instrucciones (F1)" };
        helpBtn.Pressed += ToggleInstructions;
        row.AddChild(helpBtn);

        var pauseBtn = new Button { Text = "Pausa", TooltipText = "Pausa y ajustes (P / Esc)" };
        pauseBtn.Pressed += ShowPauseOverlay;
        row.AddChild(pauseBtn);

        _canvas = new SkyCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _gameRoot.AddChild(_canvas);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion && _settings.UseMouseAim && !_overlays.HasActiveOverlay && !_inMainMenu)
        {
            GodotVec2 local = _canvas.GetLocalMousePosition();
            if (_canvas.BoardRect.HasPoint(local))
            {
                _mouseAimAngle = _canvas.ScreenToAimAngleDegrees(local);
            }
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left &&
                 !_overlays.HasActiveOverlay && !_inMainMenu)
        {
            GodotVec2 local = _canvas.GetLocalMousePosition();
            if (_canvas.BoardRect.HasPoint(local))
            {
                if (_settings.UseMouseAim)
                {
                    _mouseAimAngle = _canvas.ScreenToAimAngleDegrees(local);
                }
                _fireQueued = true;
            }
        }
        else if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.CtrlPressed && (key.Keycode == Key.Equal || key.Keycode == Key.Plus || key.Keycode == Key.KpAdd))
            {
                StepZoom(0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.CtrlPressed && (key.Keycode == Key.Minus || key.Keycode == Key.KpSubtract))
            {
                StepZoom(-0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.CtrlPressed && (key.Keycode == Key.Key0 || key.Keycode == Key.Kp0))
            {
                ApplyUiScale(1.0f, save: true);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode == Key.F1)
            {
                ToggleInstructions();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode == Key.M && !_inMainMenu)
            {
                SetMuted(!_settings.Muted);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode == Key.Escape || key.Keycode == Key.P)
            {
                if (_overlays.IsInstructionsOnTop)
                {
                    _overlays.PopTop();
                }
                else if (_overlays.HasActiveOverlay && !_inMainMenu && !_summaryShown)
                {
                    _overlays.ClearAll();
                }
                else if (!_inMainMenu && !_summaryShown)
                {
                    ShowPauseOverlay();
                }
                GetViewport().SetInputAsHandled();
                return;
            }

            if (!_overlays.HasActiveOverlay && !_inMainMenu)
            {
                if (key.Keycode == Key.Space || key.Keycode == Key.Enter || key.Keycode == Key.KpEnter ||
                    key.Keycode == Key.Up || key.Keycode == Key.W)
                {
                    _fireQueued = true;
                    GetViewport().SetInputAsHandled();
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay || _inMainMenu)
        {
            return;
        }

        double turnDir = 0.0;
        if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A))
        {
            turnDir -= 1.0;
        }
        if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D))
        {
            turnDir += 1.0;
        }

        if (Math.Abs(turnDir) > 0.01)
        {
            _mouseAimAngle = null; // keyboard takes priority when pressed
        }

        bool fireHeld = Input.IsKeyPressed(Key.Space) || Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up);

        _accumulator += Math.Min(delta, 0.05);
        while (_accumulator >= FixedDt)
        {
            var input = new ParatrooperInput(
                AimDeltaDegrees: turnDir * ParatrooperSession.AimTurnRateDegreesPerSec * FixedDt,
                DirectAimDegrees: _settings.UseMouseAim ? _mouseAimAngle : null,
                FirePressed: _fireQueued || fireHeld);
            _fireQueued = false;
            _session.Step(FixedDt, input);
            _accumulator -= FixedDt;
        }

        ParatrooperSnapshot snap = _session.GetSnapshot();
        foreach (ParatrooperAudioEvent evt in snap.AudioEvents)
        {
            _audio.PlayEvent(evt);
        }

        _canvas.UpdateSnapshot(snap, delta);
        UpdateStatusLabel(snap);

        if (snap.Phase != GamePhase.Playing && !_summaryShown)
        {
            _summaryShown = true;
            ShowSummaryOverlay(_session.GetSummary());
        }
    }

    private void StartSession(ParatrooperMode mode)
    {
        _settings.SelectedMode = mode;
        _settings.Save();

        _seedCounter += 17;
        _session = new ParatrooperSession(new ParatrooperConfig
        {
            Mode = mode,
            Seed = _seedCounter
        });
        _accumulator = 0.0;
        _summaryShown = false;
        _inMainMenu = false;
        _fireQueued = false;
        _mouseAimAngle = null;
        _overlays.ClearAll();

        ParatrooperSnapshot snap = _session.GetSnapshot();
        _canvas.UpdateSnapshot(snap, 0.0);
        UpdateStatusLabel(snap);
    }

    private void ShowMainMenuOverlay()
    {
        _inMainMenu = true;
        _summaryShown = false;
        _overlays.ShowMainMenu(
            _settings.SelectedMode,
            _settings.UseMouseAim,
            _paletteId,
            _uiScale,
            onStart: StartSession,
            onMouseAimChanged: SetUseMouseAim,
            onPaletteChanged: ApplyPalette,
            onZoomChanged: scale => ApplyUiScale(scale, save: true),
            onInstructions: ToggleInstructions,
            onCredits: () => _overlays.ShowCredits(),
            onQuit: () => GetTree().Quit());
    }

    private void ShowPauseOverlay()
    {
        if (_inMainMenu || _summaryShown)
        {
            return;
        }

        _overlays.ShowPauseSettings(
            _settings,
            onPaletteChanged: ApplyPalette,
            onZoomChanged: scale => ApplyUiScale(scale, save: true),
            onMouseAimToggled: SetUseMouseAim,
            onReducedMotionToggled: SetReducedMotion,
            onMutedToggled: SetMuted,
            onResume: () => _overlays.ClearAll(),
            onRestart: () => StartSession(_settings.SelectedMode),
            onInstructions: ToggleInstructions,
            onMainMenu: ShowMainMenuOverlay);
    }

    private void ShowSummaryOverlay(ParatrooperSummary summary)
    {
        _overlays.ShowSummary(
            summary,
            onRestart: () => StartSession(summary.Mode),
            onMainMenu: ShowMainMenuOverlay);
    }

    private void ToggleInstructions()
    {
        if (_overlays.IsInstructionsOnTop)
        {
            _overlays.PopTop();
        }
        else
        {
            _overlays.ShowInstructions();
        }
    }

    private void ApplyPalette(ParatrooperPaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        Theme = GameTheme.BuildGodotTheme(_palette);
        _canvas.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
        _settings.Save();
    }

    private void StepZoom(float delta) => ApplyUiScale(_uiScale + delta, save: true);

    private void CycleZoom()
    {
        float next = _uiScale switch
        {
            < 1.24f => 1.25f,
            < 1.49f => 1.5f,
            < 1.74f => 1.75f,
            < 1.99f => 2.0f,
            _ => 1.0f
        };
        ApplyUiScale(next, save: true);
    }

    private void ApplyUiScale(float scale, bool save)
    {
        _uiScale = Mathf.Clamp(scale, 1.0f, 2.0f);
        _settings.UiScale = _uiScale;
        _zoomBtn.Text = $"{Mathf.RoundToInt(_uiScale * 100f)}%";
        _canvas.SetUiScale(_uiScale);
        if (Theme != null)
        {
            Theme.DefaultFontSize = Mathf.RoundToInt(15f * Math.Min(_uiScale, 1.6f));
        }
        if (save)
        {
            _settings.Save();
        }
    }

    private void SetMuted(bool muted)
    {
        _settings.Muted = muted;
        _audio.Muted = muted;
        _muteBtn.Text = muted ? "🔇" : "🔊";
        _settings.Save();
    }

    private void SetReducedMotion(bool reduced)
    {
        _settings.ReducedMotion = reduced;
        _canvas.SetReducedMotion(reduced);
        _settings.Save();
    }

    private void SetUseMouseAim(bool useMouse)
    {
        _settings.UseMouseAim = useMouse;
        if (!useMouse)
        {
            _mouseAimAngle = null;
        }
        _canvas.SetUseMouseAim(useMouse);
        _settings.Save();
    }

    private void UpdateStatusLabel(ParatrooperSnapshot snap)
    {
        string modeStr = snap.Mode == ParatrooperMode.Clasico1982 ? "Clásico 1982" : "Táctico Moderno";
        string comboStr = snap.Mode == ParatrooperMode.TacticoModerno ? $" · Combo: x{snap.ComboMultiplier}" : "";
        _statusLabel.Text = $"{modeStr} · Oleada {snap.Wave} ({snap.WaveKills}/{snap.WaveTarget}) · Pts: {snap.Score:N0}{comboStr} · Vidas: {snap.Lives}/{snap.MaxLives}";
    }
}
