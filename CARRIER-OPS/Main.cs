using System;
using System.Linq;
using CarrierOps.GodotUi;
using CarrierOps.Simulation;
using Godot;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private CampaignProgress _campaign = new();
    private bool _hasSavedCampaign;
    private CarrierPalette _palette = GameTheme.PriFlyNocturno;
    private CarrierSession? _session;
    private bool _summaryShown;
    private CarrierGameMode _lastMode = CarrierGameMode.Academia;
    private CarrierClassId _lastCarrier = CarrierClassId.NimitzCvn68;
    private MissionSpec? _lastMission;
    private Difficulty _lastDifficulty = Difficulty.Aviador;

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomBtn = null!;
    private PanelContainer _recBanner = null!;
    private Label _recLabel = null!;
    private Button _recViewBtn = null!;
    private Button _recExecBtn = null!;
    private NextActionRecommendation? _currentRec;
    private CarrierStationCanvas _canvas = null!;
    private PriFlyControlPanel _panel = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        LoadCampaign();
        _palette = GameTheme.Get(_settings.PaletteId);
        Theme = GameTheme.BuildTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();
        // Crear overlays ANTES de ApplyPalette / ApplyUiScale
        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        AddChild(_overlays);

        ApplyPalette(_settings.PaletteId, false);
        ApplyUiScale(_settings.UiScale, false);
        ShowMainMenu();
    }

    private void LoadCampaign()
    {
        try
        {
            var loaded = CampaignProgress.LoadFromFile(UserSettings.GetCampaignSaveAbsPath());
            if (loaded != null)
            {
                _campaign = loaded;
                _hasSavedCampaign = true;
            }
            else
            {
                _campaign = new CampaignProgress { Difficulty = _settings.Difficulty };
                _hasSavedCampaign = false;
            }
        }
        catch
        {
            _campaign = new CampaignProgress { Difficulty = _settings.Difficulty };
            _hasSavedCampaign = false;
        }
    }

    private void SaveCampaign()
    {
        try
        {
            _campaign.SaveToFile(UserSettings.GetCampaignSaveAbsPath());
            _hasSavedCampaign = true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"No se pudo guardar campaña: {ex.Message}");
        }
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var top = new PanelContainer();
        _gameRoot.AddChild(top);
        var bar = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bar.AddThemeConstantOverride("h_separation", 6);
        bar.AddThemeConstantOverride("v_separation", 4);
        top.AddChild(bar);

        _topStatus = new Label
        {
            Text = "CARRIER OPS v1.0.0",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new Godot.Vector2(10, 0)
        };
        bar.AddChild(_topStatus);

        bar.AddChild(MakeTopBtn("Cubierta (1)", () => _canvas.CurrentView = CarrierStationView.FlightDeck));
        bar.AddChild(MakeTopBtn("CATCC (2)", () => _canvas.CurrentView = CarrierStationView.CatccRadar));
        bar.AddChild(MakeTopBtn("LSO Bola (3)", () => _canvas.CurrentView = CarrierStationView.LsoBall));
        bar.AddChild(MakeTopBtn("CIC (4)", () => _canvas.CurrentView = CarrierStationView.CicBattleGroup));
        bar.AddChild(MakeTopBtn("A-", () => ApplyUiScale(_settings.UiScale - 0.25f, true)));
        _zoomBtn = MakeTopBtn("Zoom 100%", () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f, true));
        bar.AddChild(_zoomBtn);
        bar.AddChild(MakeTopBtn("A+", () => ApplyUiScale(_settings.UiScale + 0.25f, true)));
        bar.AddChild(MakeTopBtn("Ayuda (F1)", () => _overlays.ShowInstructions()));
        bar.AddChild(MakeTopBtn("Menú", ShowMainMenu));

        // Banner visible de "Siguiente acción recomendada" (prioridad táctica)
        _recBanner = new PanelContainer();
        _gameRoot.AddChild(_recBanner);
        var recRow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        recRow.AddThemeConstantOverride("h_separation", 8);
        recRow.AddThemeConstantOverride("v_separation", 4);
        _recBanner.AddChild(recRow);

        _recLabel = new Label
        {
            Text = "Siguiente acción: esperando inicio de operaciones…",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new Godot.Vector2(10, 0)
        };
        recRow.AddChild(_recLabel);

        _recViewBtn = MakeTopBtn("Ir a vista", () =>
        {
            if (_currentRec == null) return;
            _canvas.CurrentView = _currentRec.SuggestedView switch
            {
                "CatccRadar" => CarrierStationView.CatccRadar,
                "LsoBall" => CarrierStationView.LsoBall,
                "CicBattleGroup" => CarrierStationView.CicBattleGroup,
                _ => CarrierStationView.FlightDeck
            };
        });
        recRow.AddChild(_recViewBtn);

        _recExecBtn = MakeTopBtn("Ejecutar", () =>
        {
            if (_session == null || _currentRec == null || string.IsNullOrEmpty(_currentRec.Command)) return;
            var r = _session.ExecuteTextCommand(_currentRec.Command, _panel.SelectedAircraftId);
            _panel.ShowFeedback(r.Message, r.Accepted);
        });
        recRow.AddChild(_recExecBtn);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _canvas = new CarrierStationCanvas { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _canvas.AircraftClicked += aid =>
        {
            _panel.SelectAircraft(aid);
            var ac = _session?.Aircraft.FirstOrDefault(a => a.Id == aid);
            if (ac != null)
            {
                string st = CarrierSession.StatusLabelEs(ac.Status, ac.Emergency);
                _panel.ShowFeedback($"Seleccionado {ac.Callsign} ({CarrierCatalog.GetAircraftType(ac.Role).Name}) — [{st}] Comb: {ac.FuelMinutes:0.0} min.", true);
            }
        };
        _canvas.CatapultClicked += catNum =>
        {
            if (_session == null) return;
            var cat = _session.Catapults.FirstOrDefault(c => c.Number == catNum);
            if (cat == null) return;
            if (cat.LoadedAircraftId.HasValue)
            {
                var r = _session.ExecuteTextCommand($"LANZAR {catNum}", _panel.SelectedAircraftId);
                _panel.ShowFeedback(r.Message, r.Accepted);
            }
            else
            {
                int? selId = _panel.SelectedAircraftId;
                var selAc = selId.HasValue ? _session.Aircraft.FirstOrDefault(a => a.Id == selId.Value) : null;
                if (selAc != null && selAc.Status == AircraftStatus.Hangar)
                {
                    var up = _session.MoveHangarToDeck(selAc.Id);
                    if (!up.Accepted) { _panel.ShowFeedback(up.Message, false); return; }
                }
                string cmd = selId.HasValue ? $"CAT {selId.Value} {catNum}" : $"CAT {catNum}";
                if (!selId.HasValue)
                {
                    var parked = _session.Aircraft.FirstOrDefault(a => a.Status == AircraftStatus.DeckParked && a.TurnaroundSec <= 0.0);
                    cmd = parked != null ? $"CAT {parked.Id} {catNum}" : "CAT";
                }
                var r = _session.ExecuteTextCommand(cmd, selId);
                _panel.ShowFeedback(r.Message, r.Accepted);
            }
        };
        body.AddChild(_canvas);

        _panel = new PriFlyControlPanel();
        _panel.CommandSubmitted += raw =>
        {
            if (_session == null) return;
            var r = _session.ExecuteTextCommand(raw, _panel.SelectedAircraftId);
            _panel.ShowFeedback(r.Message, r.Accepted);
        };
        _panel.AircraftSelected += aid =>
        {
            _canvas.SelectedAircraftId = aid;
            var ac = _session?.Aircraft.FirstOrDefault(a => a.Id == aid);
            if (ac != null)
            {
                string st = CarrierSession.StatusLabelEs(ac.Status, ac.Emergency);
                _panel.ShowFeedback($"Seleccionado {ac.Callsign} — [{st}] Comb: {ac.FuelMinutes:0.0} min.", true);
            }
        };
        _panel.PauseToggled += () =>
        {
            if (_session == null) return;
            _session.SetPaused(!_session.Paused);
        };
        _panel.SpeedCycled += () =>
        {
            if (_session == null) return;
            double next = _session.TimeScale < 1.5 ? 2.0 : _session.TimeScale < 3.0 ? 4.0 : _session.TimeScale < 6.0 ? 8.0 : 1.0;
            _session.SetTimeScale(next);
        };
        body.AddChild(_panel);
    }

    private static Button MakeTopBtn(string text, Action onPressed)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.Pressed += onPressed;
        return b;
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay) return;
        _session.Update(delta);
        var snap = _session.GetSnapshot();
        _canvas.UpdateSnapshot(snap, delta);
        _panel.SetLsoViewActive(_canvas.CurrentView == CarrierStationView.LsoBall);
        _panel.UpdateFromSnapshot(snap);
        foreach (var e in snap.AudioEvents) _audio.PlayEvent(e);

        string pauseTag = snap.Paused ? " [PAUSA]" : "";
        _topStatus.Text = $"{snap.CarrierSpec.Name} | {snap.ObjectiveStatus} | WOD {snap.WindOverDeckKnots:0}kt | {snap.CaseMode}{pauseTag}";
        UpdateRecommendationBanner(snap.Extras?.RecommendedAction);

        if (snap.Outcome != CarrierOutcome.EnCurso && !_summaryShown)
        {
            _summaryShown = true;
            var sum = _session.GetSummary();
            if (snap.Outcome == CarrierOutcome.Victoria && snap.Mission != null)
            {
                _settings.CompletedMissions.Add(snap.Mission.Id);
                _settings.Save();
                if (_lastMode == CarrierGameMode.Campana)
                {
                    _campaign.RecordMissionVictory(snap.Mission, sum, snap.Extras?.ClockHours ?? 8.0);
                    SaveCampaign();
                }
            }
            bool isCamp = _lastMode == CarrierGameMode.Campana;
            bool hasNext = isCamp && !_campaign.IsCompleted;
            _overlays.ShowSummary(
                sum,
                isCamp,
                hasNext,
                snap.Extras?.LsoLog,
                hasNext ? StartNextCampaignMission : null,
                () => StartSession(_lastMode, _lastCarrier, _lastMission, _lastDifficulty),
                ShowMainMenu);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { ApplyUiScale(_settings.UiScale + 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Minus or Key.KpSubtract) { ApplyUiScale(_settings.UiScale - 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Key0 or Key.Kp0) { ApplyUiScale(1.0f, true); GetViewport().SetInputAsHandled(); return; }
        }
        if (key.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop) _overlays.PopTop();
            else _overlays.ShowInstructions();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key.Keycode == Key.Escape)
        {
            if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
            {
                GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_overlays.HasActiveOverlay && _session != null) _overlays.PopTop();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_overlays.HasActiveOverlay || _session == null) return;
        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;

        if (_canvas.CurrentView == CarrierStationView.LsoBall)
        {
            switch (key.Keycode)
            {
                case Key.Up:
                    {
                        var r = _session.ExecuteTextCommand("POWER", _panel.SelectedAircraftId);
                        _panel.ShowFeedback(r.Message, r.Accepted);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                case Key.Down:
                    {
                        var r = _session.ExecuteTextCommand("REDUCIR", _panel.SelectedAircraftId);
                        _panel.ShowFeedback(r.Message, r.Accepted);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                case Key.Left:
                    {
                        var r = _session.ExecuteTextCommand("IZQ", _panel.SelectedAircraftId);
                        _panel.ShowFeedback(r.Message, r.Accepted);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                case Key.Right:
                    {
                        var r = _session.ExecuteTextCommand("DER", _panel.SelectedAircraftId);
                        _panel.ShowFeedback(r.Message, r.Accepted);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                case Key.Space:
                    if (_session.Aircraft.Any(a => a.Status == AircraftStatus.FinalApproach))
                    {
                        var r = _session.ExecuteTextCommand("WAVEOFF", _panel.SelectedAircraftId);
                        _panel.ShowFeedback(r.Message, r.Accepted);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                    break;
            }
        }

        switch (key.Keycode)
        {
            case Key.Slash:
            case Key.Enter:
            case Key.KpEnter:
                _panel.FocusCommandInput();
                GetViewport().SetInputAsHandled();
                break;
            case Key.Key1:
                _canvas.CurrentView = CarrierStationView.FlightDeck;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Key2:
                _canvas.CurrentView = CarrierStationView.CatccRadar;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Key3:
                _canvas.CurrentView = CarrierStationView.LsoBall;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Key4:
                _canvas.CurrentView = CarrierStationView.CicBattleGroup;
                GetViewport().SetInputAsHandled();
                break;
            case Key.P:
            case Key.Space:
                _session.SetPaused(!_session.Paused);
                GetViewport().SetInputAsHandled();
                break;
            case Key.M:
                _settings.Muted = !_settings.Muted;
                _audio.Muted = _settings.Muted;
                _settings.Save();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void StartSession(CarrierGameMode mode, CarrierClassId carrier, MissionSpec? mission, Difficulty diff)
    {
        _lastMode = mode;
        _lastCarrier = carrier;
        _lastMission = mission;
        _lastDifficulty = diff;
        _summaryShown = false;
        _canvas.ResetTrails();
        _session = new CarrierSession(carrier, mode, mission, (int)(Time.GetTicksMsec() & 0x7FFFFFFF), diff);
        _canvas.CurrentView = CarrierStationView.FlightDeck;
        _overlays.ClearAll();
    }

    private void StartCampaign(bool reset, Difficulty diff)
    {
        if (reset || !_hasSavedCampaign)
        {
            _campaign.Reset(diff);
            SaveCampaign();
        }
        else
        {
            _campaign.Difficulty = diff;
        }
        var mission = _campaign.CurrentMission ?? CarrierCatalog.Campaign[0];
        StartSession(CarrierGameMode.Campana, mission.DefaultCarrier, mission, _campaign.Difficulty);
    }

    private void StartNextCampaignMission()
    {
        var mission = _campaign.CurrentMission;
        if (mission == null) { ShowMainMenu(); return; }
        StartSession(CarrierGameMode.Campana, mission.DefaultCarrier, mission, _campaign.Difficulty);
    }

    private void ShowMainMenu()
    {
        _overlays.ShowMainMenu(
            _settings,
            _campaign,
            _hasSavedCampaign,
            StartSession,
            StartCampaign,
            id => ApplyPalette(id, true),
            reduced => { _settings.ReducedMotion = reduced; _canvas.ReducedMotion = reduced; _settings.Save(); },
            muted => { _settings.Muted = muted; _audio.Muted = muted; _settings.Save(); },
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits(),
            () => GetTree().Quit());
    }

    private void UpdateRecommendationBanner(NextActionRecommendation? rec)
    {
        _currentRec = rec;
        if (rec == null) return;
        Color urgCol = rec.Urgency switch
        {
            "CRITICA" => _palette.Danger,
            "ALTA" => _palette.Warn,
            "MEDIA" => _palette.Accent,
            _ => _palette.Safe
        };
        _recBanner.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, urgCol, rec.Urgency == "CRITICA" ? 3 : 2, 5, 6));
        _recLabel.Text = $"[{rec.Urgency}] Siguiente acción: {rec.Title} — {rec.Detail}";
        _recLabel.AddThemeColorOverride("font_color", urgCol == _palette.Danger ? Colors.White : urgCol);
        _recViewBtn.Text = rec.SuggestedView switch
        {
            "CatccRadar" => "Ver CATCC (2)",
            "LsoBall" => "Ver LSO (3)",
            "CicBattleGroup" => "Ver CIC (4)",
            _ => "Ver Cubierta (1)"
        };
        bool hasCmd = !string.IsNullOrEmpty(rec.Command);
        _recExecBtn.Visible = hasCmd;
        if (hasCmd) _recExecBtn.Text = $"Ejecutar: {rec.Command}";
    }

    private void ApplyPalette(CarrierPaletteId id, bool save)
    {
        _settings.PaletteId = id;
        _palette = GameTheme.Get(id);
        Theme = GameTheme.BuildTheme(_palette);
        _canvas.ApplyPalette(_palette);
        _canvas.ReducedMotion = _settings.ReducedMotion;
        _panel.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
        UpdateRecommendationBanner(_currentRec);
        if (save) _settings.Save();
    }

    private void ApplyUiScale(float scale, bool save = true)
    {
        _settings.UiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        _zoomBtn.Text = $"Zoom {Mathf.RoundToInt(_settings.UiScale * 100f)}%";
        var win = GetWindow();
        if (win != null) win.ContentScaleFactor = _settings.UiScale;
        _overlays?.RefreshSizing();
        if (save) _settings.Save();
    }
}
