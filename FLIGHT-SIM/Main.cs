using System;
using FlightSim.GodotUi;
using FlightSim.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

public sealed partial class Main : Control
{
    private UserSettings _settings = new();
    private ProgressSave _progress = new();
    private FlightSession? _session;
    private FlightLaunchConfig? _lastConfig;

    private PanelContainer _topBar = null!;
    private Label _statusBanner = null!;
    private Button _camBtn = null!;
    private Button _replayBtn = null!;
    private Button _zoomBtn = null!;
    private SubViewportContainer _vpContainer = null!;
    private SubViewport _viewport = null!;
    private FlightWorld3D _world = null!;
    private GlassCockpitOverlay _hud = null!;
    private ScreenStackOverlays _overlays = null!;
    private TacticalAudio _audio = null!;

    private bool _paused;
    private bool _mouseYokeEnabled;
    private bool _summaryShown;
    private CameraMode _preReplayCamMode = CameraMode.Chase;
    private double _accum;
    private bool _throttleHintSet;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _settings = UserSettings.Load();
        _progress = ProgressSave.LoadFromFile(UserSettings.ProgressSavePath);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        var rootVBox = new VBoxContainer();
        rootVBox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        rootVBox.AddThemeConstantOverride("separation", 0);
        AddChild(rootVBox);

        // Top toolbar (HFlowContainer wraps cleanly with zoom, FocusMode = None on all buttons)
        _topBar = new PanelContainer();
        rootVBox.AddChild(_topBar);

        var topRow = new HFlowContainer();
        topRow.AddThemeConstantOverride("h_separation", 8);
        topRow.AddThemeConstantOverride("v_separation", 4);
        _topBar.AddChild(topRow);

        var title = new Label { Text = "SKYLINE FLIGHT", VerticalAlignment = VerticalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        topRow.AddChild(title);

        _statusBanner = new Label
        {
            Text = "Listo para despegar — F1 ayuda",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(12, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusBanner.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        topRow.AddChild(_statusBanner);

        _camBtn = MakeTopButton("Cám: Exterior", CycleCamera);
        topRow.AddChild(_camBtn);

        _replayBtn = MakeTopButton("Replay 12s", ToggleReplay);
        topRow.AddChild(_replayBtn);

        topRow.AddChild(MakeTopButton("A-", () => StepUiScale(-25)));
        _zoomBtn = MakeTopButton($"Zoom {_settings.UiScalePercent}%", CycleUiScale);
        topRow.AddChild(_zoomBtn);
        topRow.AddChild(MakeTopButton("A+", () => StepUiScale(25)));

        topRow.AddChild(MakeTopButton("Pausa (P)", TogglePause));
        topRow.AddChild(MakeTopButton("Ayuda (F1)", () => _overlays.ToggleHelp()));
        topRow.AddChild(MakeTopButton("Menú", OpenMenu));

        // 3D viewport area with Glass Cockpit HUD overlaid
        var playLayer = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        rootVBox.AddChild(playLayer);

        _vpContainer = new SubViewportContainer
        {
            Stretch = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Pass
        };
        _vpContainer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        playLayer.AddChild(_vpContainer);

        _viewport = new SubViewport
        {
            OwnWorld3D = true,
            HandleInputLocally = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        _vpContainer.AddChild(_viewport);

        _world = new FlightWorld3D { ReducedMotion = _settings.ReducedMotion };
        _viewport.AddChild(_world);

        _hud = new GlassCockpitOverlay
        {
            OnToggleCam = CycleCamera,
            OnHudChanged = () => _audio.PlayClick()
        };
        playLayer.AddChild(_hud);

        _overlays = new ScreenStackOverlays
        {
            OnStartFlight = StartFlight,
            OnResume = () => { _paused = false; _audio.PlayClick(); },
            OnRestart = RestartFlight,
            OnReturnToMenu = () => { _paused = true; },
            OnNextCurriculum = StartNextCurriculum,
            OnReplay = StartReplayFromSummary,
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
                _world.ReducedMotion = reduced;
            }
        };
        AddChild(_overlays);

        _overlays.Initialize(_settings, _progress);
        ApplyPalette(_settings.PaletteIndex);
        ApplyUiScale(_settings.UiScalePercent, save: false);

        // Start a background preview scene immediately so menu floats over live 3D world
        _session = new FlightSession(new FlightLaunchConfig(
            FlightMode.FreeFlight, _settings.LastAircraft, _settings.LastRegionId, _settings.LastWeather, _settings.LastTime));
        _world.SyncWorld(_session, 0.016);
        _hud.SetState(null, _world, GameTheme.GetPalette(_settings.PaletteIndex));
        _paused = true;
    }

    private Button MakeTopButton(string text, Action onClick)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.Pressed += () => { _audio.PlayClick(); onClick(); };
        return b;
    }

    private void ApplyPalette(int index)
    {
        var p = GameTheme.GetPalette(index);
        Theme = GameTheme.BuildTheme(p);
        _topBar.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgHeader, p.Border, 1, 0, 6));
    }

    private void ApplyUiScale(int pct, bool save)
    {
        int clamped = Math.Clamp(pct, 100, 200);
        _settings.UiScalePercent = clamped;
        _zoomBtn.Text = $"Zoom {clamped}%";
        _overlays.SyncScale(clamped);

        var win = GetWindow();
        if (win != null)
        {
            win.ContentScaleFactor = clamped / 100.0f;
        }
        if (save) _settings.Save();
    }

    private void StepUiScale(int delta) => ApplyUiScale(_settings.UiScalePercent + delta, save: true);

    private void CycleUiScale()
    {
        int next = _settings.UiScalePercent switch
        {
            < 125 => 125,
            < 150 => 150,
            < 175 => 175,
            < 200 => 200,
            _ => 100
        };
        ApplyUiScale(next, save: true);
    }

    private void StartFlight(FlightLaunchConfig config)
    {
        _lastConfig = config;
        _session = new FlightSession(config);
        _paused = false;
        _summaryShown = false;
        _throttleHintSet = false;
        _replayBtn.Text = "Replay 12s";
        _world.ResetOrbit();
        _world.SyncWorld(_session, 0.016);
        _statusBanner.Text = _session.ObjectiveStatus;
        _audio.PlayAtcBeep();
    }

    private void ToggleReplay()
    {
        if (_session == null) return;
        bool nowReplaying = _session.ToggleReplay();
        if (nowReplaying)
        {
            _preReplayCamMode = _world.CamMode;
            _world.CamMode = CameraMode.Tower;
            _camBtn.Text = "Cám: Torre";
            _replayBtn.Text = "Salir Replay";
            _paused = false;
            _overlays.HideAll();
            _statusBanner.Text = "Replay 12s activo (vista desde Torre) — pulsa Salir Replay para continuar.";
        }
        else
        {
            _world.CamMode = _preReplayCamMode;
            _camBtn.Text = _world.CamMode switch
            {
                CameraMode.Cockpit => "Cám: Cabina",
                CameraMode.Tower => "Cám: Torre",
                _ => "Cám: Exterior"
            };
            _replayBtn.Text = "Replay 12s";
            _statusBanner.Text = _session.ObjectiveStatus;
        }
    }

    private void StartReplayFromSummary()
    {
        if (_session == null) return;
        if (!_session.IsReplaying) ToggleReplay();
    }

    private void RestartFlight()
    {
        if (_lastConfig != null) StartFlight(_lastConfig);
    }

    private void StartNextCurriculum()
    {
        if (_lastConfig == null) return;
        int nextIdx = _lastConfig.CurriculumIndex + 1;
        int max = _lastConfig.Mode == FlightMode.FlightSchool ? FlightCurriculum.Lessons.Count : FlightCurriculum.Challenges.Count;
        if (nextIdx >= max) nextIdx = 0;
        StartFlight(_lastConfig with { CurriculumIndex = nextIdx });
    }

    private void CycleCamera()
    {
        _world.CycleCamera();
        _camBtn.Text = _world.CamMode switch
        {
            CameraMode.Cockpit => "Cám: Cabina",
            CameraMode.Tower => "Cám: Torre",
            _ => "Cám: Exterior"
        };
    }

    private void TogglePause()
    {
        if (_session == null || _summaryShown) return;
        if (_overlays.IsAnyBlockingOpen)
        {
            _overlays.HideAll();
            _paused = false;
        }
        else
        {
            _paused = true;
            _overlays.ShowPause();
        }
    }

    private void OpenMenu()
    {
        _paused = true;
        _overlays.ShowMenu();
        _hud.SetState(null, _world, GameTheme.GetPalette(_settings.PaletteIndex));
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton or InputEventMouseMotion)
        {
            _world.HandleOrbitInput(@event);
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.CtrlPressed)
            {
                if (key.Keycode is Key.Equal or Key.Plus or Key.KpAdd) { StepUiScale(25); return; }
                if (key.Keycode is Key.Minus or Key.KpSubtract) { StepUiScale(-25); return; }
                if (key.Keycode is Key.Key0 or Key.Kp0) { ApplyUiScale(100, save: true); return; }
            }

            switch (key.Keycode)
            {
                case Key.F1: _overlays.ToggleHelp(); return;
                case Key.P: TogglePause(); return;
                case Key.Escape:
                    if (_overlays.IsAnyBlockingOpen) _overlays.HideAll();
                    else OpenMenu();
                    return;
                case Key.C: CycleCamera(); return;
                case Key.M:
                    _mouseYokeEnabled = !_mouseYokeEnabled;
                    _statusBanner.Text = _mouseYokeEnabled ? "Mouse yoke ACTIVADO" : "Mouse yoke desactivado";
                    return;
            }

            if (_session != null && !_paused && !_overlays.IsAnyBlockingOpen)
            {
                switch (key.Keycode)
                {
                    case Key.F: _session.CycleFlaps(); _audio.PlayGearFlap(); break;
                    case Key.G: _session.ToggleGear(); _audio.PlayGearFlap(); break;
                    case Key.B: _session.ToggleBrakes(); _audio.PlayClick(); break;
                    case Key.X: _session.ToggleSpoilersOrReverse(); _audio.PlayGearFlap(); break;
                    case Key.Z: _session.ToggleAutopilot(); _audio.PlayClick(); break;
                    case Key.Space:
                        if (_session.IsTacticalMission)
                        {
                            if (_session.TryInterceptTarget()) _audio.PlayTargetIntercept();
                            else _audio.PlayClick();
                        }
                        else if (_session.OnGround)
                        {
                            _session.ToggleBrakes();
                        }
                        break;
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;

        var palette = GameTheme.GetPalette(_settings.PaletteIndex);
        if (_session.IsReplaying && !_overlays.IsAnyBlockingOpen)
        {
            _session.AdvanceReplay(delta);
            _audio.UpdateFlightState(null);
            _hud.SetState(_session, _world, palette);
        }
        else if (!_paused && !_overlays.IsAnyBlockingOpen)
        {
            _accum += Math.Min(delta, 0.05);
            var input = PollControls();
            while (_accum >= FlightSession.FixedDt)
            {
                _session.Step(FlightSession.FixedDt, input);
                _accum -= FlightSession.FixedDt;
            }
            DrainSessionEvents(_session);
            _audio.UpdateFlightState(_session);
            _hud.SetState(_session, _world, palette);
        }
        else
        {
            _audio.UpdateFlightState(null);
            if (_overlays.IsAnyBlockingOpen) _hud.SetState(null, _world, palette);
        }

        _world.SyncWorld(_session, delta);
    }

    private ControlInput PollControls()
    {
        double pitch = 0.0;
        double roll = 0.0;
        double yaw = 0.0;
        double thrDelta = 0.0;
        double trimDelta = 0.0;

        if (Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S)) pitch += 0.9;
        if (Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.W)) pitch -= 0.9;
        if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D)) roll += 0.9;
        if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A)) roll -= 0.9;
        if (Input.IsKeyPressed(Key.E)) yaw += 0.85;
        if (Input.IsKeyPressed(Key.Q)) yaw -= 0.85;
        if (Input.IsKeyPressed(Key.Shift) || Input.IsKeyPressed(Key.Equal)) thrDelta += 0.55;
        if (Input.IsKeyPressed(Key.Ctrl) || Input.IsKeyPressed(Key.Minus)) thrDelta -= 0.55;
        if (Input.IsKeyPressed(Key.Pageup)) trimDelta += 0.6;
        if (Input.IsKeyPressed(Key.Pagedown)) trimDelta -= 0.6;

        // Optional mouse yoke (M)
        if (_mouseYokeEnabled)
        {
            var vpSize = _vpContainer.Size;
            if (vpSize.X > 10 && vpSize.Y > 10)
            {
                var mp = _vpContainer.GetLocalMousePosition();
                roll += Math.Clamp((mp.X / vpSize.X - 0.5) * 2.0, -1.0, 1.0);
                pitch += Math.Clamp((mp.Y / vpSize.Y - 0.5) * 2.0, -1.0, 1.0);
            }
        }

        // Optional gamepad axes
        var pads = Input.GetConnectedJoypads();
        if (pads.Count > 0)
        {
            int pad = pads[0];
            float axRoll = Input.GetJoyAxis(pad, JoyAxis.LeftX);
            float axPitch = Input.GetJoyAxis(pad, JoyAxis.LeftY);
            float axYaw = Input.GetJoyAxis(pad, JoyAxis.RightX);
            if (Math.Abs(axRoll) > 0.12f) roll += axRoll;
            if (Math.Abs(axPitch) > 0.12f) pitch += axPitch;
            if (Math.Abs(axYaw) > 0.12f) yaw += axYaw;
        }

        bool brakes = Input.IsKeyPressed(Key.B) || (_session != null && _session.OnGround && Input.IsKeyPressed(Key.Space));

        if (!_throttleHintSet && Math.Abs(thrDelta) > 0.01)
        {
            _throttleHintSet = true;
        }

        return new ControlInput
        {
            Pitch = Math.Clamp(pitch, -1.0, 1.0),
            Roll = Math.Clamp(roll, -1.0, 1.0),
            Yaw = Math.Clamp(yaw, -1.0, 1.0),
            ThrottleDelta = thrDelta,
            TrimDelta = trimDelta,
            Brakes = brakes
        };
    }

    private void DrainSessionEvents(FlightSession s)
    {
        while (s.PendingEvents.Count > 0)
        {
            var ev = s.PendingEvents.Dequeue();
            _statusBanner.Text = ev.Message;

            switch (ev.Kind)
            {
                case FlightEventKind.Atc: _audio.PlayAtcBeep(); break;
                case FlightEventKind.Gpws: _audio.PlayGpwsAlert(); break;
                case FlightEventKind.TargetLocked: _audio.PlayTargetLock(); break;
                case FlightEventKind.TargetIntercepted: _audio.PlayTargetIntercept(); break;
                case FlightEventKind.Touchdown:
                    _audio.PlayTouchdown();
                    if (s.LastLanding != null && !_summaryShown && s.ActiveLesson == null && s.ActiveChallenge == null)
                    {
                        _progress.TotalLandings++;
                        _progress.SaveToFile(UserSettings.ProgressSavePath);
                    }
                    break;
                case FlightEventKind.Victory:
                    _audio.PlayVictory();
                    RecordProgressAndShowSummary(s, true, ev.Message);
                    break;
                case FlightEventKind.Crash:
                    _audio.PlayCrash();
                    RecordProgressAndShowSummary(s, false, ev.Message);
                    break;
            }
        }
    }

    private void RecordProgressAndShowSummary(FlightSession s, bool victory, string message)
    {
        if (_summaryShown) return;
        _summaryShown = true;
        _paused = true;

        if (victory)
        {
            if (s.ActiveLesson != null) _progress.CompletedLessons.Add(s.ActiveLesson.Id);
            if (s.ActiveChallenge != null) _progress.CompletedChallenges.Add(s.ActiveChallenge.Id);
            if (s.LastLanding != null) _progress.TotalLandings++;
            if (s.IsTacticalMission) _progress.TotalIntercepts += s.TargetsIntercepted;
            _progress.SaveToFile(UserSettings.ProgressSavePath);
        }

        string details = message;
        if (s.LastLanding != null)
        {
            var g = s.LastLanding;
            details += $"\n\nGrado: {g.Grade} ({g.Label})\nTasa de toque: {g.TouchdownFpm:0} fpm\nDesvío de eje: {g.CenterlineOffsetM:0.0} m\nPuntuación: {g.Score}";
        }
        bool hasNext = victory && (s.ActiveLesson != null || s.ActiveChallenge != null);
        _overlays.ShowSummary(victory ? "¡OBJETIVO COMPLETADO!" : "INCIDENTE DE VUELO", details, hasNext);
    }
}
