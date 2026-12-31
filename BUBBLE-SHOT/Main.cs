using System;
using BubbleShot.GodotUi;
using BubbleShot.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private const double FixedDt = 1.0 / 120.0;

    private UserSettings _settings = new();
    private BubbleShotSession? _session;
    private BubbleShotSession? _session2;
    private BubblePaletteId _paletteId = BubblePaletteId.NeonCristal;
    private BubblePalette _palette = GameTheme.NeonCristal;
    private float _uiScale = 1.0f;
    private double _accumulator;
    private bool _summaryShown;
    private bool _inMainMenu = true;
    private bool _fireQueued;
    private bool _swapQueued;
    private bool _p2FireQueued;
    private bool _p2SwapQueued;
    private double? _mouseAimAngle;
    private int _seedCounter = 2026;

    private Control _gameRoot = null!;
    private Label _statusLabel = null!;
    private Button _zoomBtn = null!;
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

        _canvas.SetShowSymbols(_settings.ShowSymbols);
        _canvas.SetReducedMotion(_settings.ReducedMotion);
        _canvas.SetAimGuide(_settings.AimGuide);

        _session = new BubbleShotSession(new BubbleShotConfig
        {
            Mode = _settings.SelectedMode,
            StartLevel = _settings.SelectedLevel,
            AimGuide = _settings.AimGuide,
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

        var title = new Label { Text = "Bubble Shot — Cañón Arcade" };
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

        _canvas = new ArenaCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _gameRoot.AddChild(_canvas);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm && !_overlays.HasActiveOverlay && !_inMainMenu && _session2 == null)
        {
            GodotVec2 local = _canvas.GetLocalMousePosition();
            _mouseAimAngle = _canvas.ScreenToAimAngleDegrees(local);
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed && !_overlays.HasActiveOverlay && !_inMainMenu && _session2 == null)
        {
            GodotVec2 local = _canvas.GetLocalMousePosition();
            if (_canvas.BoardRect.HasPoint(local))
            {
                if (mb.ButtonIndex == MouseButton.Left)
                {
                    _mouseAimAngle = _canvas.ScreenToAimAngleDegrees(local);
                    _fireQueued = true;
                }
                else if (mb.ButtonIndex == MouseButton.Right)
                {
                    _swapQueued = true;
                }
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
                if (_session2 != null)
                {
                    // P1: A/D apuntar, W/Espacio disparar, C/Tab swap
                    if (key.Keycode == Key.Space || key.Keycode == Key.W)
                    {
                        _fireQueued = true;
                        GetViewport().SetInputAsHandled();
                    }
                    else if (key.Keycode == Key.C || key.Keycode == Key.Tab)
                    {
                        _swapQueued = true;
                        GetViewport().SetInputAsHandled();
                    }
                    // P2: ←/→ apuntar, ↑/Enter disparar, Shift swap
                    else if (key.Keycode == Key.Enter || key.Keycode == Key.KpEnter || key.Keycode == Key.Up)
                    {
                        _p2FireQueued = true;
                        GetViewport().SetInputAsHandled();
                    }
                    else if (key.Keycode == Key.Shift)
                    {
                        _p2SwapQueued = true;
                        GetViewport().SetInputAsHandled();
                    }
                }
                else
                {
                    if (key.Keycode == Key.Space || key.Keycode == Key.Enter || key.Keycode == Key.KpEnter ||
                        key.Keycode == Key.Up || key.Keycode == Key.W)
                    {
                        _fireQueued = true;
                        GetViewport().SetInputAsHandled();
                    }
                    else if (key.Keycode == Key.Shift || key.Keycode == Key.C || key.Keycode == Key.Tab || key.Keycode == Key.Down || key.Keycode == Key.S)
                    {
                        _swapQueued = true;
                        GetViewport().SetInputAsHandled();
                    }
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        if (_overlays.HasActiveOverlay || _inMainMenu)
        {
            return;
        }

        if (_session2 != null)
        {
            ProcessVersusFrame(delta);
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

        _accumulator += Math.Min(delta, 0.05);
        while (_accumulator >= FixedDt)
        {
            var input = new BubbleShotInput(
                AimDeltaDegrees: turnDir * BubbleShotSession.AimTurnRateDegreesPerSec * FixedDt,
                DirectAimDegrees: _mouseAimAngle,
                FirePressed: _fireQueued,
                SwapPressed: _swapQueued);
            _fireQueued = false;
            _swapQueued = false;
            _session.Step(FixedDt, input);
            _accumulator -= FixedDt;
        }

        BubbleShotSnapshot snap = _session.GetSnapshot();
        foreach (BubbleShotAudioEvent evt in snap.AudioEvents)
        {
            _audio.PlayEvent(evt, snap.Streak);
        }

        _canvas.UpdateSnapshot(snap, delta);
        UpdateStatusLabel(snap);

        if (snap.Phase != GamePhase.Playing && !_summaryShown)
        {
            _summaryShown = true;
            ShowSummaryOverlay(_session.GetSummary());
        }
    }

    private void ProcessVersusFrame(double delta)
    {
        if (_session == null || _session2 == null)
        {
            return;
        }

        double p1Dir = (Input.IsKeyPressed(Key.D) ? 1.0 : 0.0) - (Input.IsKeyPressed(Key.A) ? 1.0 : 0.0);
        double p2Dir = (Input.IsKeyPressed(Key.Right) ? 1.0 : 0.0) - (Input.IsKeyPressed(Key.Left) ? 1.0 : 0.0);

        _accumulator += Math.Min(delta, 0.05);
        while (_accumulator >= FixedDt)
        {
            var p1Input = new BubbleShotInput(
                AimDeltaDegrees: p1Dir * BubbleShotSession.AimTurnRateDegreesPerSec * FixedDt,
                DirectAimDegrees: null,
                FirePressed: _fireQueued,
                SwapPressed: _swapQueued);
            var p2Input = new BubbleShotInput(
                AimDeltaDegrees: p2Dir * BubbleShotSession.AimTurnRateDegreesPerSec * FixedDt,
                DirectAimDegrees: null,
                FirePressed: _p2FireQueued,
                SwapPressed: _p2SwapQueued);

            _fireQueued = _swapQueued = _p2FireQueued = _p2SwapQueued = false;

            _session.Step(FixedDt, p1Input);
            _session2.Step(FixedDt, p2Input);

            int toP2 = _session.ConsumeOutgoingAttackBubbles();
            if (toP2 > 0) _session2.QueueAttackBubbles(toP2);
            int toP1 = _session2.ConsumeOutgoingAttackBubbles();
            if (toP1 > 0) _session.QueueAttackBubbles(toP1);

            _accumulator -= FixedDt;
        }

        if (_session.Phase == GamePhase.GameOver && _session2.Phase == GamePhase.Playing)
        {
            _session2.DeclareVersusVictory();
        }
        else if (_session2.Phase == GamePhase.GameOver && _session.Phase == GamePhase.Playing)
        {
            _session.DeclareVersusVictory();
        }

        BubbleShotSnapshot s1 = _session.GetSnapshot();
        BubbleShotSnapshot s2 = _session2.GetSnapshot();
        foreach (BubbleShotAudioEvent evt in s1.AudioEvents) _audio.PlayEvent(evt, s1.Streak);
        foreach (BubbleShotAudioEvent evt in s2.AudioEvents) _audio.PlayEvent(evt, s2.Streak);

        _canvas.UpdateVersusSnapshots(s1, s2, delta);
        _statusLabel.Text = $"VERSUS 2P  |  J1: {s1.Score:N0} pts · ATK {s1.AttackSent} (Pend {s1.PendingAttackBubbles})  ||  J2: {s2.Score:N0} pts · ATK {s2.AttackSent} (Pend {s2.PendingAttackBubbles})";

        if ((s1.Phase != GamePhase.Playing || s2.Phase != GamePhase.Playing) && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowVersusSummary(
                _session.GetSummary(),
                _session2.GetSummary(),
                _session.AttackSent,
                _session2.AttackSent,
                onRestart: () => StartSession(BubbleShotMode.Versus2P, 1),
                onMainMenu: ShowMainMenuOverlay);
        }
    }

    private void StartSession(BubbleShotMode mode, int startLevel)
    {
        _settings.SelectedMode = mode;
        _settings.SelectedLevel = Math.Clamp(startLevel, 1, LevelCatalog.TotalLevels);
        _settings.Save();

        _seedCounter += 13;
        _session = new BubbleShotSession(new BubbleShotConfig
        {
            Mode = mode,
            StartLevel = startLevel,
            AimGuide = _settings.AimGuide,
            Seed = _seedCounter
        });
        _session2 = mode == BubbleShotMode.Versus2P
            ? new BubbleShotSession(new BubbleShotConfig
            {
                Mode = mode,
                StartLevel = 1,
                AimGuide = _settings.AimGuide,
                Seed = _seedCounter
            })
            : null;

        _accumulator = 0.0;
        _summaryShown = false;
        _inMainMenu = false;
        _fireQueued = false;
        _swapQueued = false;
        _p2FireQueued = false;
        _p2SwapQueued = false;
        _mouseAimAngle = null;
        _overlays.ClearAll();

        if (_session2 != null)
        {
            BubbleShotSnapshot s1 = _session.GetSnapshot();
            BubbleShotSnapshot s2 = _session2.GetSnapshot();
            _canvas.UpdateVersusSnapshots(s1, s2, 0.0);
            _statusLabel.Text = "VERSUS 2P LOCAL · ¡Listos!";
        }
        else
        {
            BubbleShotSnapshot snap = _session.GetSnapshot();
            _canvas.UpdateSnapshot(snap, 0.0);
            UpdateStatusLabel(snap);
        }
    }

    private void ShowMainMenuOverlay()
    {
        _inMainMenu = true;
        _summaryShown = false;
        _session2 = null;
        _overlays.ShowMainMenu(
            _settings.SelectedMode,
            _settings.SelectedLevel,
            _settings.AimGuide,
            _paletteId,
            _uiScale,
            onStart: StartSession,
            onGuideChanged: SetAimGuide,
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
            onSymbolsToggled: SetShowSymbols,
            onGuideChanged: SetAimGuide,
            onReducedMotionToggled: SetReducedMotion,
            onMutedToggled: SetMuted,
            onResume: () => _overlays.ClearAll(),
            onRestart: () => StartSession(_settings.SelectedMode, _session?.LevelNumber ?? _settings.SelectedLevel),
            onInstructions: ToggleInstructions,
            onMainMenu: ShowMainMenuOverlay);
    }

    private void ShowSummaryOverlay(BubbleShotSummary summary)
    {
        _overlays.ShowSummary(
            summary,
            onPrimaryAction: () =>
            {
                if (_session != null && summary.IsLevelClear)
                {
                    _session.AdvanceNextLevelOrRestart();
                    _settings.SelectedLevel = _session.LevelNumber;
                    _settings.Save();
                    _summaryShown = false;
                    _overlays.ClearAll();
                    _canvas.UpdateSnapshot(_session.GetSnapshot(), 0.0);
                }
                else
                {
                    StartSession(_settings.SelectedMode, summary.Mode == BubbleShotMode.Puzzle ? summary.LevelReached : 1);
                }
            },
            onRestart: () => StartSession(_settings.SelectedMode, summary.LevelReached),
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

    private void ApplyPalette(BubblePaletteId id)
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

    private void SetShowSymbols(bool show)
    {
        _settings.ShowSymbols = show;
        _canvas.SetShowSymbols(show);
        _settings.Save();
    }

    private void SetAimGuide(AimGuideMode guide)
    {
        _settings.AimGuide = guide;
        _canvas.SetAimGuide(guide);
        _session?.SetAimGuide(guide);
        _settings.Save();
    }

    private void UpdateStatusLabel(BubbleShotSnapshot snap)
    {
        string modeStr = snap.Mode == BubbleShotMode.Puzzle
            ? $"Nivel {snap.LevelNumber}/{snap.TotalLevels} ({snap.LevelName})"
            : "Infinito Arcade";
        _statusLabel.Text = $"{modeStr} · Puntos: {snap.Score:N0} · Racha: x{Math.Max(1, snap.Streak)} · Especial: {Math.Round(snap.SpecialMeter)}%";
    }
}
