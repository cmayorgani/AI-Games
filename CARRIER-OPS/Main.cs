using System;
using CarrierOps.GodotUi;
using CarrierOps.Simulation;
using Godot;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private CarrierPalette _palette = GameTheme.PriFlyNocturno;
    private CarrierSession? _session;
    private bool _summaryShown;
    private CarrierGameMode _lastMode = CarrierGameMode.Academia;
    private CarrierClassId _lastCarrier = CarrierClassId.NimitzCvn68;
    private MissionSpec? _lastMission;

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomBtn = null!;
    private CarrierStationCanvas _canvas = null!;
    private PriFlyControlPanel _panel = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _palette = GameTheme.Get(_settings.PaletteId);
        Theme = GameTheme.BuildTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();
        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        AddChild(_overlays);

        ApplyPalette(_settings.PaletteId, false);
        ApplyUiScale(_settings.UiScale, false);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var top = new PanelContainer(); _gameRoot.AddChild(top);
        var bar = new HFlowContainer(); bar.AddThemeConstantOverride("h_separation", 6); bar.AddThemeConstantOverride("v_separation", 4); top.AddChild(bar);
        _topStatus = new Label { Text = "CARRIER OPS v1.0.0", SizeFlagsHorizontal = SizeFlags.ExpandFill }; bar.AddChild(_topStatus);

        var v1 = new Button { Text = "Cubierta (1)" }; v1.Pressed += () => _canvas.CurrentView = CarrierStationView.FlightDeck; bar.AddChild(v1);
        var v2 = new Button { Text = "CATCC (2)" }; v2.Pressed += () => _canvas.CurrentView = CarrierStationView.CatccRadar; bar.AddChild(v2);
        var v3 = new Button { Text = "LSO Bola (3)" }; v3.Pressed += () => _canvas.CurrentView = CarrierStationView.LsoBall; bar.AddChild(v3);
        var v4 = new Button { Text = "CIC (4)" }; v4.Pressed += () => _canvas.CurrentView = CarrierStationView.CicBattleGroup; bar.AddChild(v4);

        var zOut = new Button { Text = "A-" }; zOut.Pressed += () => ApplyUiScale(_settings.UiScale - 0.25f, true); bar.AddChild(zOut);
        _zoomBtn = new Button { Text = "Zoom 100%" }; _zoomBtn.Pressed += () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f, true); bar.AddChild(_zoomBtn);
        var zIn = new Button { Text = "A+" }; zIn.Pressed += () => ApplyUiScale(_settings.UiScale + 0.25f, true); bar.AddChild(zIn);
        var hBtn = new Button { Text = "Ayuda (F1)" }; hBtn.Pressed += () => _overlays.ShowInstructions(); bar.AddChild(hBtn);
        var mBtn = new Button { Text = "Menú" }; mBtn.Pressed += ShowMainMenu; bar.AddChild(mBtn);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _canvas = new CarrierStationCanvas { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(_canvas);

        _panel = new PriFlyControlPanel();
        _panel.CommandSubmitted += raw =>
        {
            if (_session == null) return;
            var r = _session.ExecuteTextCommand(raw);
            _panel.ShowFeedback(r.Message, r.Accepted);
        };
        body.AddChild(_panel);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay) return;
        _session.Update(delta);
        var snap = _session.GetSnapshot();
        _canvas.UpdateSnapshot(snap, delta);
        _panel.UpdateFromSnapshot(snap);
        foreach (var e in snap.AudioEvents) _audio.PlayEvent(e);
        _topStatus.Text = $"{snap.CarrierSpec.Name}  |  {snap.ObjectiveStatus}  |  WOD {snap.WindOverDeckKnots:0}kt";

        if (snap.Outcome != CarrierOutcome.EnCurso && !_summaryShown)
        {
            _summaryShown = true;
            if (snap.Outcome == CarrierOutcome.Victoria && snap.Mission != null)
            {
                _settings.CompletedMissions.Add(snap.Mission.Id);
                _settings.Save();
            }
            _overlays.ShowSummary(_session.GetSummary(), () => StartSession(_lastMode, _lastCarrier, _lastMission), ShowMainMenu);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { ApplyUiScale(_settings.UiScale + 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Minus or Key.KpSubtract) { ApplyUiScale(_settings.UiScale - 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Key0 or Key.Kp0) { ApplyUiScale(1.0f, true); GetViewport().SetInputAsHandled(); return; }
        }
        if (key.Keycode == Key.F1) { if (_overlays.IsInstructionsOnTop) _overlays.PopTop(); else _overlays.ShowInstructions(); GetViewport().SetInputAsHandled(); return; }
        if (key.Keycode == Key.Escape)
        {
            if (GetViewport().GuiGetFocusOwner() is LineEdit le) { le.ReleaseFocus(); GetViewport().SetInputAsHandled(); return; }
            if (_overlays.HasActiveOverlay && _session != null) _overlays.PopTop();
            GetViewport().SetInputAsHandled(); return;
        }
        if (_overlays.HasActiveOverlay || _session == null || GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
        if (key.Keycode is Key.Slash or Key.Enter or Key.KpEnter) { _panel.FocusCommandInput(); GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.Key1) _canvas.CurrentView = CarrierStationView.FlightDeck;
        else if (key.Keycode == Key.Key2) _canvas.CurrentView = CarrierStationView.CatccRadar;
        else if (key.Keycode == Key.Key3) _canvas.CurrentView = CarrierStationView.LsoBall;
        else if (key.Keycode == Key.Key4) _canvas.CurrentView = CarrierStationView.CicBattleGroup;
        else if (key.Keycode == Key.M) { _settings.Muted = !_settings.Muted; _audio.Muted = _settings.Muted; _settings.Save(); }
    }

    private void StartSession(CarrierGameMode mode, CarrierClassId carrier, MissionSpec? mission)
    {
        _lastMode = mode; _lastCarrier = carrier; _lastMission = mission; _summaryShown = false;
        _session = new CarrierSession(carrier, mode, mission, (int)(Time.GetTicksMsec() & 0x7FFFFFFF));
        _canvas.CurrentView = CarrierStationView.FlightDeck;
        _overlays.ClearAll();
    }

    private void ShowMainMenu()
    {
        _overlays.ShowMainMenu(_settings, StartSession, id => ApplyPalette(id, true),
            () => _overlays.ShowInstructions(), () => _overlays.ShowCredits(), () => GetTree().Quit());
    }

    private void ApplyPalette(CarrierPaletteId id, bool save)
    {
        _settings.PaletteId = id; _palette = GameTheme.Get(id);
        Theme = GameTheme.BuildTheme(_palette);
        _canvas.ApplyPalette(_palette); _canvas.ReducedMotion = _settings.ReducedMotion;
        _panel.ApplyPalette(_palette); _overlays?.ApplyPalette(_palette);
        if (save) _settings.Save();
    }

    private void ApplyUiScale(float scale, bool save = true)
    {
        _settings.UiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        _zoomBtn.Text = $"Zoom {Mathf.RoundToInt(_settings.UiScale * 100f)}%";
        Theme.DefaultFontSize = Mathf.RoundToInt(14f * _settings.UiScale);
        if (save) _settings.Save();
    }
}
