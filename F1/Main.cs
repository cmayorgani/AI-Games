using System;
using System.Collections.Generic;
using F1.GodotUi;
using F1.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private readonly IReadOnlyList<CircuitDefinition> _circuits = CircuitCatalog.All;
    private UserSettings _settings = new();
    private ChampionshipState _championship = new();
    private F1Session? _session;
    private F1PaletteId _paletteId = F1PaletteId.BroadcastTv;
    private F1Palette _palette = GameTheme.BroadcastTv;
    private float _uiScale = 1.0f;
    private bool _summaryShown;
    private bool _qualyModalShown;
    private int _lastLightsCount = -1;
    private bool _lastLightsOut;
    private bool _lastDrsActive;
    private int _lastGear = 1;
    private int _lastPitStops;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private Button _cameraToggleBtn = null!;
    private Button _racingLineBtn = null!;
    private TrackCanvas _trackCanvas = null!;
    private TimingTowerPanel _timingTower = null!;
    private TelemetryHudPanel _telemetryHud = null!;
    private TacticalAudio _audio = null!;
    private DriverHoverPopup _hoverPopup = null!;
    private ScreenStackOverlays _overlays = null!;

    private CircuitDefinition _lastCircuit = CircuitCatalog.All[0];
    private RaceMode _lastMode = RaceMode.GranPremio;
    private RaceLengthPreset _lastLength = RaceLengthPreset.Rapida5;
    private WeatherState _lastWeather = WeatherState.Seco;
    private TireCompound _lastStartTire = TireCompound.Soft;
    private string _lastDriverCode = "HAM";
    private bool _lastLocal2P;
    private bool _lastStartWithQualy;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _championship = _settings.LoadChampionship();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();

        _hoverPopup = new DriverHoverPopup();
        AddChild(_hoverPopup);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        ApplyPalette(_paletteId);
        ApplyUiScale(_uiScale, save: false);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        // Barra superior adaptable (HFlowContainer evita recortes con zoom 150-200%)
        var topBarPanel = new PanelContainer();
        _gameRoot.AddChild(topBarPanel);

        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "F1 — GRAN PREMIO TÁCTICO v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 12);
        topBar.AddChild(_topStatus);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom de interfaz (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Zoom global de pantalla (100%-200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom de interfaz (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _cameraToggleBtn = new Button
        {
            Text = "Vista: Arcade 3D (V)",
            TooltipText = "Alternar vista: Arcade 3D / 2D Racing / Arcade 2D / Mapa Circuito (V)"
        };
        _cameraToggleBtn.Pressed += CycleCameraMode;
        topBar.AddChild(_cameraToggleBtn);

        _racingLineBtn = new Button { Text = "Trazada: ON", ToggleMode = true, ButtonPressed = _settings.ShowRacingLine };
        _racingLineBtn.Toggled += pressed => SetRacingLine(pressed);
        topBar.AddChild(_racingLineBtn);

        var pauseBtn = new Button { Text = "Pausa" };
        pauseBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(pauseBtn);

        var champBtn = new Button { Text = "Campeonato" };
        champBtn.Pressed += OpenChampionshipStandings;
        topBar.AddChild(champBtn);

        var instrBtn = new Button { Text = "Instrucciones (?)" };
        instrBtn.Pressed += OpenInstructions;
        topBar.AddChild(instrBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        // Cuerpo principal: Torre de Tiempos | Lienzo de Circuito | Telemetría
        var body = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _timingTower = new TimingTowerPanel { ReducedMotion = _settings.ReducedMotion };
        _timingTower.CarSelected += car =>
        {
            _trackCanvas.SetFocusedCar(car);
            _audio.PlaySelect();
        };
        _timingTower.CarHoverStarted += (car, rect) =>
        {
            if (!_overlays.HasActiveOverlay)
            {
                _hoverPopup.ShowForCar(car, rect, _palette);
            }
        };
        _timingTower.CarHoverEnded += () => _hoverPopup.HidePopup();
        body.AddChild(_timingTower);

        _trackCanvas = new TrackCanvas
        {
            ShowRacingLine = _settings.ShowRacingLine,
            CameraMode = _settings.CameraMode,
            ReducedMotion = _settings.ReducedMotion
        };
        _trackCanvas.CarSelected += car =>
        {
            _timingTower.SetSelectedCar(car);
            _audio.PlaySelect();
        };
        body.AddChild(_trackCanvas);

        _telemetryHud = new TelemetryHudPanel();
        _telemetryHud.BoxRequested += () =>
        {
            if (_session == null) return;
            _session.TogglePlayerPitRequest();
            _audio.PlaySelect();
        };
        _telemetryHud.PitCompoundSelected += compound =>
        {
            if (_session == null) return;
            _session.SetPlayerPitCompound(compound);
            _audio.PlaySelect();
        };
        _telemetryHud.ErsModeCycleRequested += () =>
        {
            if (_session == null) return;
            _session.CyclePlayerErsMode();
            _audio.PlaySelect();
        };
        body.AddChild(_telemetryHud);

        UpdateCameraAndLineButtons();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_session == null || _session.Paused || _overlays.HasActiveOverlay)
        {
            _audio?.UpdateEngine(4200f, 0f, active: false);
            return;
        }

        double dt = Math.Min(delta, 0.05);
        var p1Input = ReadPlayerInput();
        if (_session.Local2PEnabled)
        {
            var p2Input = ReadPlayer2Input();
            _session.Step(dt, p1Input, p2Input);
        }
        else
        {
            _session.Step(dt, p1Input);
        }

        // Eventos sonoros procedurales
        var player = _session.PlayerCar;
        _audio.UpdateEngine((float)player.Rpm, (float)player.Throttle, active: true);

        if (!_session.LightsOut && _session.RedLightsCount != _lastLightsCount)
        {
            _lastLightsCount = _session.RedLightsCount;
            _audio.PlayStartLightBeep(lightsOut: false);
        }
        if (_session.LightsOut && !_lastLightsOut)
        {
            _lastLightsOut = true;
            _audio.PlayStartLightBeep(lightsOut: true);
        }
        if (player.Gear != _lastGear)
        {
            _lastGear = player.Gear;
            _audio.PlayShiftClick();
        }
        if (player.DrsActive && !_lastDrsActive)
        {
            _audio.PlayDrsChime();
        }
        _lastDrsActive = player.DrsActive;

        if (player.PitStops > _lastPitStops)
        {
            _lastPitStops = player.PitStops;
            _audio.PlayPitWheelGun();
        }

        UpdateTopStatus();

        if (_session.IsQualifyingSession && _session.QualifyingFinished && !_qualyModalShown)
        {
            _qualyModalShown = true;
            _session.SetPaused(true);
            _hoverPopup.HidePopup();
            _overlays.ShowQualifyingGrid(
                _session.QualifyingResults,
                _session.Circuit.Name,
                onStartRace: () =>
                {
                    _summaryShown = false;
                    _session.ApplyQualifyingGridAndStartRace();
                    _session.SetPaused(false);
                    _lastLightsCount = _session.RedLightsCount;
                    _lastLightsOut = _session.LightsOut;
                    _audio.PlaySelect();
                },
                onMainMenu: ShowMainMenu);
            return;
        }

        if (_session.RaceFinished && !_summaryShown && !_session.IsQualifyingSession)
        {
            _summaryShown = true;
            _audio.PlayCheckeredFanfare();
            _hoverPopup.HidePopup();
            var summary = _session.BuildSummary();
            if (_session.Mode == RaceMode.Campeonato)
            {
                _championship.RecordRaceResult(summary);
                _championship.AdvanceRound();
                _settings.SaveChampionship(_championship);
            }
            _overlays.ShowSummary(
                summary,
                RestartSession,
                ShowMainMenu,
                onShowChampionship: _session.Mode == RaceMode.Campeonato ? OpenChampionshipStandings : null);
        }
    }

    private DriverInput ReadPlayerInput()
    {
        bool allowArrows = _session == null || !_session.Local2PEnabled;
        double throttle = Input.IsKeyPressed(Key.W) || (allowArrows && Input.IsKeyPressed(Key.Up)) ? 1.0 : 0.0;
        double brake = Input.IsKeyPressed(Key.S) || (allowArrows && Input.IsKeyPressed(Key.Down)) ? 1.0 : 0.0;
        double steer = 0.0;
        if (Input.IsKeyPressed(Key.A) || (allowArrows && Input.IsKeyPressed(Key.Left))) steer -= 1.0;
        if (Input.IsKeyPressed(Key.D) || (allowArrows && Input.IsKeyPressed(Key.Right))) steer += 1.0;
        bool ersHold = Input.IsKeyPressed(Key.Space) || Input.IsKeyPressed(Key.E);

        return new DriverInput(throttle, brake, steer, RequestDrs: _session?.PlayerCar.DrsRequested ?? false, ErsOvertakeHold: ersHold);
    }

    private DriverInput ReadPlayer2Input()
    {
        double throttle = Input.IsKeyPressed(Key.Up) ? 1.0 : 0.0;
        double brake = Input.IsKeyPressed(Key.Down) ? 1.0 : 0.0;
        double steer = 0.0;
        if (Input.IsKeyPressed(Key.Left)) steer -= 1.0;
        if (Input.IsKeyPressed(Key.Right)) steer += 1.0;
        bool ersHold = Input.IsKeyPressed(Key.Enter) || Input.IsKeyPressed(Key.KpEnter);

        return new DriverInput(throttle, brake, steer, RequestDrs: _session?.Player2Car?.DrsRequested ?? false, ErsOvertakeHold: ersHold);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey k || !k.Pressed || k.Echo)
        {
            return;
        }

        // Atajos de zoom global (Ctrl++, Ctrl+-, Ctrl+0)
        if (k.CtrlPressed)
        {
            if (k.Keycode is Key.Equal or Key.Plus or Key.KpAdd)
            {
                StepUiScale(0.25f);
                AcceptEvent();
                return;
            }
            if (k.Keycode is Key.Minus or Key.KpSubtract)
            {
                StepUiScale(-0.25f);
                AcceptEvent();
                return;
            }
            if (k.Keycode is Key.Key0 or Key.Kp0)
            {
                ApplyUiScale(1.0f);
                AcceptEvent();
                return;
            }
        }

        // F1 abre/cierra instrucciones siempre
        if (k.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop)
            {
                _overlays.Pop();
                if (!_overlays.HasActiveOverlay) _session?.SetPaused(false);
            }
            else
            {
                OpenInstructions();
            }
            AcceptEvent();
            return;
        }

        if (k.Keycode is Key.Escape or Key.P)
        {
            if (_overlays.HasActiveOverlay)
            {
                if (_session != null)
                {
                    _overlays.Pop();
                    if (!_overlays.HasActiveOverlay) _session.SetPaused(false);
                }
            }
            else
            {
                OpenPauseSettings();
            }
            AcceptEvent();
            return;
        }

        if (_session == null || _overlays.HasActiveOverlay)
        {
            return;
        }

        switch (k.Keycode)
        {
            case Key.Q:
                _session.CyclePlayerErsMode();
                _audio.PlaySelect();
                break;
            case Key.D:
                // D también conduce a la derecha si está en carrera; solo alterna DRS si se pulsa Alt+D o se deja en F
                break;
            case Key.F:
                _session.TogglePlayerDrs();
                _audio.PlaySelect();
                break;
            case Key.B:
                _session.TogglePlayerPitRequest();
                _audio.PlaySelect();
                break;
            case Key.V:
                CycleCameraMode();
                _audio.PlaySelect();
                break;
            case Key.R:
                _session.RecoverPlayerToTrack();
                _audio.PlaySelect();
                break;
            case Key.M:
                if (_session.Local2PEnabled)
                {
                    _session.TogglePlayer2PitRequest();
                    _audio.PlaySelect();
                }
                break;
            case Key.Slash:
                if (_session.Local2PEnabled)
                {
                    _session.TogglePlayer2Drs();
                    _audio.PlaySelect();
                }
                break;
            case Key.Backspace:
                if (_session.Local2PEnabled)
                {
                    _session.RecoverPlayer2ToTrack();
                    _audio.PlaySelect();
                }
                break;
            case Key.Key1:
                _session.SetPlayerPitCompound(TireCompound.Soft);
                _audio.PlaySelect();
                break;
            case Key.Key2:
                _session.SetPlayerPitCompound(TireCompound.Medium);
                _audio.PlaySelect();
                break;
            case Key.Key3:
                _session.SetPlayerPitCompound(TireCompound.Hard);
                _audio.PlaySelect();
                break;
            case Key.Key4:
                _session.SetPlayerPitCompound(TireCompound.Intermediate);
                _audio.PlaySelect();
                break;
            case Key.Key5:
                _session.SetPlayerPitCompound(TireCompound.Wet);
                _audio.PlaySelect();
                break;
        }
    }

    private void StartSession(
        CircuitDefinition circuit,
        RaceMode mode,
        RaceLengthPreset length,
        WeatherState weather,
        TireCompound startTire,
        string driverCode,
        bool showRacingLine,
        bool local2P = false,
        bool startWithQualy = false)
    {
        _lastCircuit = circuit;
        _lastMode = mode;
        _lastLength = length;
        _lastWeather = weather;
        _lastStartTire = startTire;
        _lastDriverCode = driverCode;
        _lastLocal2P = local2P;
        _lastStartWithQualy = startWithQualy;
        _settings.PreferredWeather = WeatherHelper.ToWeatherCondition(weather);
        _settings.Save();

        SetRacingLine(showRacingLine);
        _summaryShown = false;
        _qualyModalShown = false;
        _session = new F1Session(circuit, mode, length, weather, startTire, driverCode, seed: 2026, local2P: local2P);
        if (startWithQualy && mode is RaceMode.GranPremio or RaceMode.Campeonato)
        {
            _session.StartQualifying();
        }
        if (local2P && _trackCanvas.CameraMode == CameraViewMode.Arcade3D)
        {
            SetCameraMode(CameraViewMode.TopDown2DRacing);
        }
        _lastLightsCount = _session.RedLightsCount;
        _lastLightsOut = _session.LightsOut;
        _lastDrsActive = false;
        _lastGear = _session.PlayerCar.Gear;
        _lastPitStops = 0;

        _overlays.ClearAll();
        _hoverPopup.HidePopup();
        _trackCanvas.AttachSession(_session);
        _timingTower.AttachSession(_session);
        _telemetryHud.AttachSession(_session);
        UpdateTopStatus();
        _audio.PlaySelect();
    }

    private void RestartSession()
    {
        StartSession(_lastCircuit, _lastMode, _lastLength, _lastWeather, _lastStartTire, _lastDriverCode, _trackCanvas.ShowRacingLine, _lastLocal2P, _lastStartWithQualy);
    }

    private void UpdateTopStatus()
    {
        if (_session == null)
        {
            _topStatus.Text = "F1 — GRAN PREMIO TÁCTICO v1.0.0";
            return;
        }
        string flag = _session.Flag switch
        {
            RaceFlag.Green => "VERDE",
            RaceFlag.Yellow => "AMARILLA",
            RaceFlag.Vsc => "VSC",
            RaceFlag.SafetyCar => "SC",
            RaceFlag.Blue => "AZUL",
            RaceFlag.Checkered => "CUADROS",
            _ => "VERDE"
        };
        string p2Tag = _session.Local2PEnabled && _session.Player2Car != null
            ? $" · P2:{_session.Player2Car.Code}(P{_session.Player2Car.PositionOrder})"
            : "";
        string wingTag = _session.PlayerCar.FrontWingHealth < 0.99
            ? $" · Alerón {_session.PlayerCar.FrontWingHealth * 100:0}%"
            : "";
        string wakeTag = _session.PlayerCar.SlipstreamActive ? " · REBUFO" : "";
        _topStatus.Text =
            $"{_session.Circuit.Name} · V{_session.PlayerCar.Lap}/{_session.TotalLaps} · " +
            $"P{_session.PlayerCar.PositionOrder}/{_session.Cars.Count}{p2Tag} · {flag} · {F1Session.FormatWeather(_session.Weather)}" +
            $"{wingTag}{wakeTag} · DRS(F)";
    }

    private void CycleCameraMode()
    {
        var next = _trackCanvas.CameraMode switch
        {
            CameraViewMode.Arcade3D => CameraViewMode.TopDown2DRacing,
            CameraViewMode.TopDown2DRacing => CameraViewMode.Arcade2D,
            CameraViewMode.Arcade2D => CameraViewMode.MapaCircuito,
            _ => CameraViewMode.Arcade3D
        };
        SetCameraMode(next);
    }

    private void SetCameraMode(CameraViewMode mode)
    {
        _trackCanvas.SetCameraMode(mode);
        _settings.CameraMode = mode;
        _settings.Save();
        UpdateCameraAndLineButtons();
    }

    private void SetRacingLine(bool show)
    {
        _trackCanvas.ShowRacingLine = show;
        _settings.ShowRacingLine = show;
        _settings.Save();
        UpdateCameraAndLineButtons();
    }

    private void UpdateCameraAndLineButtons()
    {
        if (_cameraToggleBtn != null)
        {
            _cameraToggleBtn.Text = _settings.CameraMode switch
            {
                CameraViewMode.Arcade3D => "Vista: Arcade 3D (V)",
                CameraViewMode.TopDown2DRacing => "Vista: 2D Racing (V)",
                CameraViewMode.Arcade2D => "Vista: Arcade 2D (V)",
                _ => "Vista: Mapa (V)"
            };
        }
        if (_racingLineBtn != null)
        {
            _racingLineBtn.SetPressedNoSignal(_settings.ShowRacingLine);
            _racingLineBtn.Text = _settings.ShowRacingLine ? "Trazada: ON" : "Trazada: OFF";
        }
    }

    private void OpenInstructions()
    {
        _hoverPopup?.HidePopup();
        _session?.SetPaused(true);
        _overlays.ShowInstructions();
    }

    private void OpenChampionshipStandings()
    {
        _hoverPopup?.HidePopup();
        _session?.SetPaused(true);
        _overlays.ShowChampionshipStandings(
            _championship,
            onStartNextRound: () => StartSession(
                _championship.CurrentCircuit,
                RaceMode.Campeonato,
                _lastLength,
                WeatherHelper.ToWeatherState(_settings.PreferredWeather),
                _lastStartTire,
                _lastDriverCode,
                _settings.ShowRacingLine),
            onResetChampionship: () =>
            {
                _championship.Reset();
                _settings.SaveChampionship(_championship);
                OpenChampionshipStandings();
            });
    }

    private void ShowMainMenu()
    {
        _hoverPopup?.HidePopup();
        _session?.SetPaused(true);
        _overlays.ShowMainMenu(
            _circuits,
            _championship,
            _settings.PreferredWeather,
            _uiScale,
            _settings.ShowRacingLine,
            scale => ApplyUiScale(scale),
            SetRacingLine,
            StartSession,
            OpenChampionshipStandings,
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        _hoverPopup?.HidePopup();
        _session?.SetPaused(true);
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _trackCanvas.ShowRacingLine,
            _trackCanvas.CameraMode,
            _trackCanvas.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            SetRacingLine,
            SetCameraMode,
            rm =>
            {
                _trackCanvas.ReducedMotion = rm;
                _timingTower.ReducedMotion = rm;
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
            RestartSession,
            OpenChampionshipStandings,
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
        _trackCanvas?.QueueRedraw();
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

    private void ApplyPalette(F1PaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = GameTheme.BuildGodotTheme(_palette);
        _trackCanvas?.ApplyPalette(_palette);
        _timingTower?.ApplyPalette(_palette);
        _telemetryHud?.ApplyPalette(_palette);
        _hoverPopup?.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
