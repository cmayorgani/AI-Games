using System;
using System.Collections.Generic;
using System.Linq;
using Atc.GodotUi;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private readonly List<AirportDefinition> _airports = new();
    private UserSettings _settings = new();
    private AtcSession? _session;
    private Flight? _selected;
    private RadarPaletteId _paletteId = RadarPaletteId.MilitaryP31;
    private RadarPalette _palette = RadarTheme.MilitaryP31;
    private float _uiScale = 1.0f;
    private bool _summaryShown;
    private int _lastAlertCount;

    private Control _gameRoot = null!;
    private Label _topStatus = null!;
    private Label _alertBanner = null!;
    private Button _zoomCycleBtn = null!;
    private Button _sweepToggleBtn = null!;
    private Button _navaidsToggleBtn = null!;
    private Button _airspacesToggleBtn = null!;
    private Button _replayToggleBtn = null!;
    private HSlider _replaySlider = null!;
    private bool _replayActive;
    private int _lastReadbackErrCount;
    private int _lastEmergencyCount;
    private OptionButton _airportSelector = null!;
    private OptionButton _flowSelector = null!;
    private OptionButton _configSelector = null!;
    private RadarCanvas _radar = null!;
    private ChartViewerPanel _chartViewer = null!;
    private ControlSidebar _sidebar = null!;
    private RadioLogPanel _radioLog = null!;
    private TacticalAudio _audio = null!;
    private FlightCardHoverPopup _hoverPopup = null!;
    private ScreenStackOverlays _overlays = null!;
    private const float DefaultSidebarWidth = 320f;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = RadarTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        LoadAirports();
        Theme = RadarTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();
        _radar.SweepOpacity = _settings.SweepOpacity;
        _radar.SweepEnabled = _settings.SweepEnabled;
        _radar.ShowNavaids = _settings.ShowNavaids;
        _radar.ShowAirspaces = _settings.ShowAirspaces;
        _radar.ReducedMotion = _settings.ReducedMotion;
        _sidebar.ReducedMotion = _settings.ReducedMotion;
        _sweepToggleBtn.ButtonPressed = _settings.SweepEnabled;
        _sweepToggleBtn.Text = _settings.SweepEnabled ? "Barrido: ON" : "Barrido: OFF";
        _navaidsToggleBtn.ButtonPressed = _settings.ShowNavaids;
        _navaidsToggleBtn.Text = _settings.ShowNavaids ? "VOR/ILS: ON" : "VOR/ILS: OFF";
        _airspacesToggleBtn.ButtonPressed = _settings.ShowAirspaces;
        _airspacesToggleBtn.Text = _settings.ShowAirspaces ? "Espacios: ON" : "Espacios: OFF";
        ApplyPalette(_paletteId);

        _hoverPopup = new FlightCardHoverPopup();
        AddChild(_hoverPopup);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        Resized += UpdateSidebarWidth;
        ApplyUiScale(_uiScale, save: false);
        ShowMainMenu();
    }

    private void LoadAirports()
    {
        foreach (var id in AirportRepository.DefaultAirportIds)
        {
            string resPath = $"res://data/airports/{id}.json";
            using var file = FileAccess.Open(resPath, FileAccess.ModeFlags.Read);
            if (file == null)
            {
                GD.PushError($"No se pudo abrir aeropuerto: {resPath}");
                continue;
            }
            string json = file.GetAsText();
            var airport = AirportRepository.LoadFromJson(json);
            var validation = AirportValidator.Validate(airport);
            if (!validation.IsValid)
            {
                GD.PushError($"{airport.Icao} inválido: {string.Join("; ", validation.Errors)}");
            }
            _airports.Add(airport);
        }

        _airports.Sort((a, b) =>
        {
            int cmp = a.Difficulty.CompareTo(b.Difficulty);
            if (cmp != 0)
            {
                return cmp;
            }
            int rwyCmp = a.EffectivePhysicalRunways.CompareTo(b.EffectivePhysicalRunways);
            return rwyCmp != 0 ? rwyCmp : string.CompareOrdinal(a.Icao, b.Icao);
        });
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        // Barra superior táctica adaptable (HFlowContainer evita recortes al hacer zoom 150-200%)
        var topBarPanel = new PanelContainer();
        _gameRoot.AddChild(topBarPanel);
        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        _topStatus = new Label
        {
            Text = "ATC v1.0.0 · CONSOLA PPI",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 12);
        topBar.AddChild(_topStatus);

        // Zoom global de pantalla para baja visión (100% - 200%)
        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom de pantalla (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom de toda la pantalla (100% - 200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom de pantalla (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _airportSelector = new OptionButton { ClipText = true, CustomMinimumSize = new GodotVec2(120, 0) };
        foreach (var a in _airports)
        {
            _airportSelector.AddItem($"Nv.{a.Difficulty}·{a.EffectivePhysicalRunways}P·{a.Icao}");
        }
        _airportSelector.ItemSelected += idx =>
        {
            if (_session != null && idx >= 0 && idx < _airports.Count)
            {
                var next = _airports[(int)idx];
                if (next.Icao != _session.Airport.Icao)
                {
                    StartSession(next, _session.Mode, _session.FlowMode, _session.Seed);
                }
            }
        };
        topBar.AddChild(_airportSelector);

        _flowSelector = new OptionButton { ClipText = true, CustomMinimumSize = new GodotVec2(95, 0) };
        _flowSelector.AddItem("Ambos");
        _flowSelector.AddItem("Solo Entr.");
        _flowSelector.AddItem("Solo Sal.");
        _flowSelector.ItemSelected += idx =>
        {
            if (_session == null)
            {
                return;
            }
            var flow = (int)idx switch
            {
                1 => TrafficFlowMode.ArrivalsOnly,
                2 => TrafficFlowMode.DeparturesOnly,
                _ => TrafficFlowMode.Both
            };
            _session.SetFlowMode(flow);
            UpdateHud();
        };
        topBar.AddChild(_flowSelector);

        _configSelector = new OptionButton { ClipText = true, CustomMinimumSize = new GodotVec2(110, 0) };
        _configSelector.ItemSelected += idx => _session?.SwitchRunwayConfiguration((int)idx);
        topBar.AddChild(_configSelector);

        var pauseBtn = new Button { Text = "Pausa" };
        pauseBtn.Pressed += () => _session?.SetPaused(!_session.Paused);
        topBar.AddChild(pauseBtn);

        foreach (double scale in new[] { 1.0, 2.0, 4.0, 8.0 })
        {
            double s = scale;
            var btn = new Button { Text = $"{s:0}x" };
            btn.Pressed += () => _session?.SetTimeScale(s);
            topBar.AddChild(btn);
        }

        _sweepToggleBtn = new Button
        {
            Text = "Barrido: ON",
            ToggleMode = true,
            ButtonPressed = true,
            TooltipText = "Activar o desactivar el efecto de escaneo del radar PPI"
        };
        _sweepToggleBtn.Toggled += pressed => SetSweepEnabled(pressed);
        topBar.AddChild(_sweepToggleBtn);

        var jringBtn = new Button { Text = "J-Ring", ToggleMode = true, ButtonPressed = true };
        jringBtn.Toggled += pressed => _radar.ShowJRings = pressed;
        topBar.AddChild(jringBtn);

        _navaidsToggleBtn = new Button
        {
            Text = "VOR/ILS: ON",
            ToggleMode = true,
            ButtonPressed = true,
            TooltipText = "Mostrar u ocultar balizas VOR/DME y plumas ILS (OM/MM)"
        };
        _navaidsToggleBtn.Toggled += pressed => SetNavaidsEnabled(pressed);
        topBar.AddChild(_navaidsToggleBtn);

        _airspacesToggleBtn = new Button
        {
            Text = "Espacios: ON",
            ToggleMode = true,
            ButtonPressed = true,
            TooltipText = "Mostrar u ocultar CTR, TMA, aeropuertos y zonas militares cercanas"
        };
        _airspacesToggleBtn.Toggled += pressed => SetAirspacesEnabled(pressed);
        topBar.AddChild(_airspacesToggleBtn);

        _replayToggleBtn = new Button
        {
            Text = "Replay 60s",
            ToggleMode = true,
            TooltipText = "Pausar y revisar los últimos 60 segundos en el radar"
        };
        _replayToggleBtn.Toggled += pressed => ToggleReplay(pressed);
        topBar.AddChild(_replayToggleBtn);

        _replaySlider = new HSlider
        {
            MinValue = -60,
            MaxValue = 0,
            Step = 1,
            Value = 0,
            CustomMinimumSize = new GodotVec2(110, 0),
            Visible = false
        };
        _replaySlider.ValueChanged += val =>
        {
            if (_replayActive && _session != null)
            {
                double secsBack = Math.Abs(val);
                _radar.SetReplayFrame(_session.GetReplayFrameAtOffset(secsBack), secsBack);
            }
        };
        topBar.AddChild(_replaySlider);

        var chartBtn = new Button { Text = "Cartillas (C)" };
        chartBtn.Pressed += ToggleCharts;
        topBar.AddChild(chartBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Abrir guía completa del juego (F1)" };
        helpBtn.Pressed += OpenInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        // Banner de alertas multimodales (solo visible con alertas)
        _alertBanner = new Label
        {
            Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _alertBanner.AddThemeFontSizeOverride("font_size", 13);
        _gameRoot.AddChild(_alertBanner);

        // Cuerpo principal NO redimensionable manualmente (solo maximizar al 50% o tamaño por defecto)
        var body = new HBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _radar = new RadarCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(240, 180)
        };
        _radar.FlightSelected += f =>
        {
            _selected = f;
            _sidebar.SetSelected(f);
            _audio.PlaySelect();
        };
        _radar.CommandRequested += IssueCommand;
        _radar.CorrectReadbackRequested += HandleCorrectReadback;
        _radar.FocusCommandConsoleRequested += () => _sidebar.FocusCommandInput();
        body.AddChild(_radar);

        _chartViewer = new ChartViewerPanel { Visible = false };
        _chartViewer.HoverFixChanged += fixId => _radar.HighlightedFixId = fixId;
        _chartViewer.OverlayProcedureChanged += procId => _radar.OverlayProcedureId = procId;
        _chartViewer.CloseRequested += () => _chartViewer.Visible = false;
        body.AddChild(_chartViewer);

        _sidebar = new ControlSidebar();
        _sidebar.FlightSelected += f =>
        {
            _selected = f;
            _radar.SetSelected(f);
            _audio.PlaySelect();
        };
        _sidebar.TextCommandSubmitted += HandleTextCommand;
        _sidebar.MaydayRequested += flight =>
        {
            if (_session != null && _session.DeclareMayday(flight, EmergencyKind.EngineFailure))
            {
                _audio.PlayMaydayAlert();
                _radioLog.UpdateFromSession(_session, _selected?.Callsign);
                UpdateHud();
            }
        };
        _sidebar.MaximizeToggled += maximized =>
        {
            if (maximized && _chartViewer.Visible)
            {
                _chartViewer.Visible = false;
            }
            _hoverPopup?.HidePopup();
            UpdateSidebarWidth();
        };
        _sidebar.CardHovered += (flight, rect) =>
        {
            if (flight == null || _overlays.HasActiveOverlay)
            {
                _hoverPopup?.HidePopup();
            }
            else
            {
                _hoverPopup?.ShowForFlight(flight, rect, _palette);
            }
        };
        body.AddChild(_sidebar);
        UpdateSidebarWidth();

        // Registro de radio inferior
        _radioLog = new RadioLogPanel();
        _radioLog.CorrectReadbackRequested += () =>
        {
            if (_selected != null)
            {
                HandleCorrectReadback(_selected);
            }
        };
        _gameRoot.AddChild(_radioLog);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay)
        {
            return;
        }

        _session.Update(delta);
        UpdateHud();

        if (_session.IsFinished && !_summaryShown)
        {
            _summaryShown = true;
            _hoverPopup?.HidePopup();
            _overlays.ShowSummary(
                _session.GetSummary(),
                () => StartSession(_session.Airport, _session.Mode, _session.FlowMode, _session.Seed),
                ShowMainMenu);
        }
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
            if (_overlays.IsInstructionsOnTop)
            {
                _overlays.Pop();
            }
            else
            {
                OpenInstructions();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (GetViewport().GuiGetFocusOwner() is LineEdit focusedInput)
            {
                focusedInput.ReleaseFocus();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_overlays.HasActiveOverlay)
            {
                _overlays.Pop();
            }
            else if (_session != null)
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay || _session == null)
        {
            return;
        }

        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
        {
            return;
        }

        if (key.Keycode is Key.Slash or Key.Enter or Key.KpEnter)
        {
            _sidebar.FocusCommandInput();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Space)
        {
            _session.SetPaused(!_session.Paused);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.C)
        {
            ToggleCharts();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.J)
        {
            _radar.ShowJRings = !_radar.ShowJRings;
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.R)
        {
            _radar.ResetView();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Tab)
        {
            CycleSelectedFlight(key.ShiftPressed ? -1 : 1);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd)
        {
            _session.SetTimeScale(Math.Min(8.0, _session.TimeScale * 2.0));
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode is Key.Minus or Key.KpSubtract)
        {
            _session.SetTimeScale(Math.Max(0.5, _session.TimeScale * 0.5));
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode >= Key.Key1 && key.Keycode <= Key.Key9)
        {
            int idx = (int)(key.Keycode - Key.Key1);
            var active = _session.Flights.Where(f => f.IsActive).ToArray();
            if (idx < active.Length)
            {
                _selected = active[idx];
                _radar.SetSelected(_selected);
                _sidebar.SetSelected(_selected);
                _audio.PlaySelect();
            }
            GetViewport().SetInputAsHandled();
        }
        else if (_selected != null && GetViewport().GuiGetFocusOwner() is not LineEdit && GetViewport().GuiGetFocusOwner() is not SpinBox)
        {
            // Atajos rápidos estilo EuroScope
            switch (key.Keycode)
            {
                case Key.Q:
                    IssueCommand(_selected, new HeadingCommand(Atc.Simulation.Vector2.NormalizeDegrees(_selected.TargetHeadingDegrees - 15)));
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.E:
                    IssueCommand(_selected, new HeadingCommand(Atc.Simulation.Vector2.NormalizeDegrees(_selected.TargetHeadingDegrees + 15)));
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.L:
                    {
                        string rwyId = _selected.AssignedRunwayId ?? _session.UnlockedArrivalRunways.FirstOrDefault() ?? _session.ActiveConfiguration.Arrivals[0];
                        var rwy = _session.Airport.FindRunway(rwyId);
                        if (rwy != null)
                        {
                            IssueCommand(_selected, new ClearApproachCommand(rwy.Id, _session.Projection.ToLocalNm(rwy.ThresholdCoordinate), rwy.HeadingMag, rwy.TdzeFeet));
                        }
                        GetViewport().SetInputAsHandled();
                        break;
                    }
                case Key.G:
                    {
                        var rwy = _session.Airport.FindRunway(_selected.AssignedRunwayId);
                        double missedHdg = rwy?.Ils?.MissedHeadingMag ?? _selected.HeadingDegrees;
                        double missedAlt = rwy?.Ils?.MissedAltitudeFeet ?? (_session.Airport.ElevationFeet + 4000);
                        IssueCommand(_selected, new GoAroundCommand(missedHdg, missedAlt));
                        GetViewport().SetInputAsHandled();
                        break;
                    }
                case Key.O:
                    {
                        var nearest = _session.Airport.Fixes
                            .OrderByDescending(fx => fx.IsVor ? 1 : 0)
                            .ThenBy(fx => _session.Projection.ToLocalNm(fx.Coordinate).DistanceTo(_selected.Position))
                            .FirstOrDefault();
                        if (nearest != null)
                        {
                            var pos = _session.Projection.ToLocalNm(nearest.Coordinate);
                            IssueCommand(_selected, new HoldAtFixCommand(nearest.Id, pos, _session.Projection.BearingMagnetic(_selected.Position, pos)));
                        }
                        GetViewport().SetInputAsHandled();
                        break;
                    }
                case Key.T:
                    {
                        string rwyId = _selected.AssignedRunwayId ?? _session.UnlockedDepartureRunways.FirstOrDefault() ?? _session.ActiveConfiguration.Departures[0];
                        var rwy = _session.Airport.FindRunway(rwyId);
                        var sid = _session.Airport.Sids.FirstOrDefault(s => s.Id == _selected.AssignedProcedureId);
                        if (rwy != null)
                        {
                            IssueCommand(_selected, new TakeoffCommand(rwy.Id, rwy.HeadingMag, _session.Airport.ElevationFeet + 6000, sid));
                        }
                        GetViewport().SetInputAsHandled();
                        break;
                    }
                case Key.K:
                    HandleCorrectReadback(_selected);
                    GetViewport().SetInputAsHandled();
                    break;
            }
        }
    }

    private void StartSession(AirportDefinition airport, SessionMode mode, TrafficFlowMode flowMode, int seed)
    {
        _hoverPopup?.HidePopup();
        _session = new AtcSession(airport, mode, seed, flowMode);
        _selected = _session.Flights.FirstOrDefault(f => f.IsActive);
        _summaryShown = false;
        _lastAlertCount = 0;
        _lastReadbackErrCount = 0;
        _lastEmergencyCount = 0;
        if (_replayActive)
        {
            ToggleReplay(false);
            _replayToggleBtn.SetPressedNoSignal(false);
        }

        int airportIdx = _airports.FindIndex(a => a.Icao == airport.Icao);
        if (airportIdx >= 0)
        {
            _airportSelector.Select(airportIdx);
        }

        _flowSelector.Select(flowMode switch
        {
            TrafficFlowMode.ArrivalsOnly => 1,
            TrafficFlowMode.DeparturesOnly => 2,
            _ => 0
        });

        _configSelector.Clear();
        foreach (var cfg in airport.Configurations)
        {
            _configSelector.AddItem(cfg.Name);
        }
        _configSelector.Select(_session.ActiveConfigurationIndex);

        _radar.Bind(_session, _selected);
        _radar.ResetView();
        _chartViewer.BindAirport(airport);
        _sidebar.BindSession(_session, _selected);
        _radioLog.UpdateFromSession(_session);
        UpdateHud();
    }

    private void IssueCommand(Flight flight, FlightCommand command)
    {
        if (_session == null)
        {
            return;
        }

        var res = _session.IssueCommand(flight, command);
        if (res.Accepted)
        {
            _audio.PlayReadback();
        }
        else
        {
            _audio.PlayWarning();
        }
        _radioLog.UpdateFromSession(_session, _selected?.Callsign);
    }

    private void HandleTextCommand(string rawText)
    {
        if (_session == null)
        {
            return;
        }

        var res = _session.ExecuteTextCommand(rawText, _selected);
        if (res.TargetFlight != null && !ReferenceEquals(res.TargetFlight, _selected))
        {
            _selected = res.TargetFlight;
            _radar.SetSelected(_selected);
            _sidebar.SetSelected(_selected);
        }

        if (res.Accepted)
        {
            _audio.PlayReadback();
            _configSelector.Select(_session.ActiveConfigurationIndex);
        }
        else
        {
            _audio.PlayWarning();
        }

        _sidebar.ShowCommandFeedback(res.Message, res.Accepted);
        _radioLog.UpdateFromSession(_session, _selected?.Callsign);
        UpdateHud();
    }

    private void UpdateHud()
    {
        if (_session == null)
        {
            return;
        }

        int mins = (int)(_session.ElapsedSeconds / 60);
        int secs = (int)(_session.ElapsedSeconds % 60);
        string state = _session.Paused ? "PAUSADA" : $"{_session.TimeScale:0.#}x";
        string arrOpen = string.Join("/", _session.UnlockedArrivalRunways);
        string depOpen = string.Join("/", _session.UnlockedDepartureRunways);
        _topStatus.Text =
            $"{_session.Airport.Icao} ({_session.DifficultyLabel})  |  ARR:{arrOpen} DEP:{depOpen}  |  " +
            $"{_session.CurrentWind.DirectionDeg:000}/{_session.CurrentWind.SpeedKnots:0}kt (REC {_session.GetPreferredRunwayHint()})  |  " +
            $"{_session.CurrentTrafficPeriod.ToString().ToUpperInvariant()}  |  OL.{_session.Wave}  |  {mins:00}:{secs:00} ({state})  |  " +
            $"A:{_session.LandingsCompleted} D:{_session.DeparturesCompleted}  |  {_session.Score}pts";

        int totalAlerts = _session.ActiveConflicts.Count + _session.ActiveMsawAlerts.Count + _session.ActiveExclusionAlerts.Count;
        int emgCount = _session.Flights.Count(f => f.IsActive && f.Transponder.Kind == SquawkKind.Emergency7700);
        if (emgCount > _lastEmergencyCount)
        {
            _audio.PlayMaydayAlert();
        }
        else if (_session.PendingReadbackErrorsCount > _lastReadbackErrCount)
        {
            _audio.PlayReadbackError();
        }
        else if (totalAlerts > _lastAlertCount)
        {
            bool hasStca = _session.ActiveConflicts.Any(c => c.Severity == ConflictSeverity.Critico)
                || _session.ActiveExclusionAlerts.Any(z => z.Severity == ConflictSeverity.Critico);
            if (hasStca)
            {
                _audio.PlayStcaAlert();
            }
            else if (_session.ActiveMsawAlerts.Count > 0)
            {
                _audio.PlayMsawAlert();
            }
            else
            {
                _audio.PlayTrafficWarning();
            }
        }
        _lastEmergencyCount = emgCount;
        _lastReadbackErrCount = _session.PendingReadbackErrorsCount;
        _lastAlertCount = totalAlerts;

        var wxAdvisories = _session.GetIlsWeatherAdvisories();
        bool hasWindNotice = !string.IsNullOrEmpty(_session.WindShiftNotice);
        if (totalAlerts == 0 && wxAdvisories.Count == 0 && !hasWindNotice)
        {
            _alertBanner.Visible = false;
        }
        else
        {
            var parts = new List<string>();
            if (hasWindNotice)
            {
                parts.Add(_session.WindShiftNotice!);
            }
            foreach (var c in _session.ActiveConflicts.Take(2))
            {
                parts.Add($"[{(c.Severity == ConflictSeverity.Critico ? "CA" : "PROX")}] {c.First.Callsign}↔{c.Second.Callsign} {c.Reason} {c.TimeToClosestSeconds:0}s");
            }
            foreach (var m in _session.ActiveMsawAlerts.Take(1))
            {
                parts.Add($"[MSAW] {m.Flight.Callsign} < {m.MinimumSafeAltitudeFeet:0}ft");
            }
            foreach (var z in _session.ActiveExclusionAlerts.Take(1))
            {
                parts.Add($"[EXCL {z.Zone.Id}] {z.Flight.Callsign}");
            }
            foreach (var wx in wxAdvisories.Take(2))
            {
                parts.Add(wx);
            }
            _alertBanner.Text = "▲  " + string.Join("   |   ", parts);
            _alertBanner.Modulate = totalAlerts > 0 ? _palette.Critical : _palette.Warning;
            _alertBanner.Visible = true;
        }

        _radioLog.UpdateFromSession(_session, _selected?.Callsign);
    }

    private void HandleCorrectReadback(Flight flight)
    {
        if (_session == null)
        {
            return;
        }
        if (_session.CorrectReadback(flight))
        {
            _audio.PlayReadback();
        }
        else
        {
            _audio.PlayWarning();
        }
        _radioLog.UpdateFromSession(_session, _selected?.Callsign);
    }

    private void SetNavaidsEnabled(bool enabled)
    {
        _radar.ShowNavaids = enabled;
        _navaidsToggleBtn.SetPressedNoSignal(enabled);
        _navaidsToggleBtn.Text = enabled ? "VOR/ILS: ON" : "VOR/ILS: OFF";
        _settings.ShowNavaids = enabled;
        _settings.Save();
    }

    private void SetAirspacesEnabled(bool enabled)
    {
        _radar.ShowAirspaces = enabled;
        _airspacesToggleBtn.SetPressedNoSignal(enabled);
        _airspacesToggleBtn.Text = enabled ? "Espacios: ON" : "Espacios: OFF";
        _settings.ShowAirspaces = enabled;
        _settings.Save();
    }

    private void ToggleReplay(bool enabled)
    {
        _replayActive = enabled;
        _replaySlider.Visible = enabled;
        if (_session == null)
        {
            _radar.SetReplayFrame(null);
            return;
        }
        if (enabled)
        {
            _session.SetPaused(true);
            _replaySlider.Value = 0;
            _radar.SetReplayFrame(_session.GetReplayFrameAtOffset(0.0), 0.0);
        }
        else
        {
            _radar.SetReplayFrame(null);
            _session.SetPaused(false);
        }
    }

    private void CycleSelectedFlight(int direction)
    {
        if (_session == null)
        {
            return;
        }

        var active = _session.Flights.Where(f => f.IsActive).ToArray();
        if (active.Length == 0)
        {
            return;
        }

        int current = Array.IndexOf(active, _selected);
        int next = (current + direction + active.Length) % active.Length;
        _selected = active[next];
        _radar.SetSelected(_selected);
        _sidebar.SetSelected(_selected);
        _audio.PlaySelect();
    }

    private void ToggleCharts()
    {
        bool next = !_chartViewer.Visible;
        if (next && _sidebar.IsMaximized)
        {
            _sidebar.SetMaximized(false, notify: false);
            UpdateSidebarWidth();
        }
        _chartViewer.Visible = next;
    }

    private void UpdateSidebarWidth()
    {
        if (_sidebar == null)
        {
            return;
        }
        float vpWidth = GetViewportRect().Size.X;
        float targetWidth = _sidebar.IsMaximized
            ? Math.Max(260f, vpWidth * 0.5f)
            : Math.Min(DefaultSidebarWidth, Math.Max(240f, vpWidth * 0.34f));
        _sidebar.CustomMinimumSize = new GodotVec2(targetWidth, 0);
        _radar?.QueueRedraw();
    }

    private void SetSweepEnabled(bool enabled)
    {
        _radar.SweepEnabled = enabled;
        _sweepToggleBtn.SetPressedNoSignal(enabled);
        _sweepToggleBtn.Text = enabled ? "Barrido: ON" : "Barrido: OFF";
        _settings.SweepEnabled = enabled;
        _settings.Save();
    }

    private void OpenInstructions()
    {
        _hoverPopup?.HidePopup();
        _overlays.ShowInstructions();
    }

    private void ShowMainMenu()
    {
        _hoverPopup?.HidePopup();
        _session?.SetPaused(true);
        _overlays.ShowMainMenu(
            _airports,
            _uiScale,
            scale => ApplyUiScale(scale),
            StartSession,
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
            _radar.SweepEnabled,
            _radar.SweepOpacity,
            _radar.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            SetSweepEnabled,
            op => { _radar.SweepOpacity = op; _settings.SweepOpacity = op; _settings.Save(); },
            rm => { _radar.ReducedMotion = rm; _sidebar.ReducedMotion = rm; _settings.ReducedMotion = rm; _settings.Save(); },
            muted => { _audio.Muted = muted; _settings.Muted = muted; _settings.Save(); },
            () => _session?.SetPaused(false),
            () =>
            {
                if (_session != null)
                {
                    StartSession(_session.Airport, _session.Mode, _session.FlowMode, _session.Seed);
                }
            },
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
        _sidebar?.ApplyUiScale(_uiScale);
        _radioLog?.SetCompactHeight(_uiScale);
        UpdateSidebarWidth();
        CallDeferred(nameof(UpdateSidebarWidth));
        _radar?.QueueRedraw();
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

    private void ApplyPalette(RadarPaletteId id)
    {
        _paletteId = id;
        _palette = RadarTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();
        Theme = RadarTheme.BuildGodotTheme(_palette);
        _radar.ApplyPalette(_palette);
        _chartViewer.ApplyPalette(_palette);
        _sidebar.ApplyPalette(_palette);
        _radioLog.ApplyPalette(_palette);
        _hoverPopup?.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
    }
}
