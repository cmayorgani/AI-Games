using System;
using AirlineTycoon.GodotUi;
using AirlineTycoon.Simulation;
using Godot;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private AirlineSession? _session;
    private bool _summaryShown;

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomBtn = null!;
    private WorldMapCanvas _map = null!;
    private ManagementTabsPanel _panel = null!;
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

        // Instanciar overlays ANTES de ApplyPalette / ApplyUiScale
        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        AddChild(_overlays);

        ApplyPalette(_settings.PaletteId, save: false);
        ApplyUiScale(_settings.UiScale, save: false);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var topPanel = new PanelContainer();
        _gameRoot.AddChild(topPanel);
        var bar = new HFlowContainer();
        bar.AddThemeConstantOverride("h_separation", 6);
        bar.AddThemeConstantOverride("v_separation", 4);
        topPanel.AddChild(bar);

        _topStatus = new Label { Text = "SKYLINE CEO v1.0.0", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bar.AddChild(_topStatus);

        var pBtn = new Button { Text = "Pausa" }; pBtn.Pressed += () => _session?.SetPaused(!_session.Paused); bar.AddChild(pBtn);
        foreach (double spd in new[] { 1.0, 5.0, 20.0, 60.0 })
        {
            double s = spd;
            var b = new Button { Text = $"{s:0}x" };
            b.Pressed += () => _session?.SetTimeScale(s);
            bar.AddChild(b);
        }
        var zOut = new Button { Text = "A-" }; zOut.Pressed += () => ApplyUiScale(_settings.UiScale - 0.25f, true); bar.AddChild(zOut);
        _zoomBtn = new Button { Text = "Zoom 100%" }; _zoomBtn.Pressed += () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f, true); bar.AddChild(_zoomBtn);
        var zIn = new Button { Text = "A+" }; zIn.Pressed += () => ApplyUiScale(_settings.UiScale + 0.25f, true); bar.AddChild(zIn);
        var hBtn = new Button { Text = "Ayuda (F1)" }; hBtn.Pressed += () => _overlays.ShowInstructions(); bar.AddChild(hBtn);
        var mBtn = new Button { Text = "Menú" }; mBtn.Pressed += ShowMainMenu; bar.AddChild(mBtn);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _map = new WorldMapCanvas { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _map.AirportClicked += icao =>
        {
            _panel.SelectAirportFromMap(icao);
            _map.SetSelection(_panel.OriginIcao, _panel.DestIcao);
        };
        body.AddChild(_map);

        _panel = new ManagementTabsPanel();
        _panel.StateChanged += () => _map.SetSelection(_panel.OriginIcao, _panel.DestIcao);
        _panel.SaveRequested += () => { if (_session != null) UserSettings.WriteSaveJson(_session.ExportSaveJson()); };
        body.AddChild(_panel);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay) return;
        _session.Update(delta);
        var snap = _session.GetSnapshot();
        _map.UpdateSnapshot(snap);
        foreach (var e in snap.AudioEvents) _audio.PlayEvent(e);
        string state = snap.Paused ? "PAUSA" : $"{snap.TimeScale:0}x";
        _topStatus.Text = $"{snap.AirlineName} ({snap.AirlineCode})  |  Día {snap.ElapsedDays:0} ({state})  |  Caja: ${snap.CashUsd / 1_000_000.0:0.0}M  |  Benef: ${snap.DailyProfitUsd:N0}/d  |  {snap.ObjectiveStatus}";

        if (snap.Outcome != ScenarioOutcome.EnCurso && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowSummary(_session.GetSummary(), ShowMainMenu);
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
        if (key.Keycode == Key.F1) { if (_overlays.IsInstructionsOnTop) _overlays.PopTop(); else _overlays.ShowInstructions(); GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.Escape && _overlays.HasActiveOverlay && _session != null) { _overlays.PopTop(); GetViewport().SetInputAsHandled(); }
    }

    private void StartSession(string name, string code, string hub, BusinessModel model, AirlineGameMode mode, ScenarioSpec? scenario)
    {
        _summaryShown = false;
        _session = new AirlineSession(name, code, hub, model, mode, scenario, (int)(Time.GetTicksMsec() & 0x7FFFFFFF));
        _panel.BindSession(_session);
        _map.SetSelection(_panel.OriginIcao, _panel.DestIcao);
        _overlays.ClearAll();
    }

    private void ContinueSaved()
    {
        string? json = UserSettings.ReadSaveJson();
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            _summaryShown = false;
            _session = AirlineSession.LoadFromSaveJson(json);
            _panel.BindSession(_session);
            _map.SetSelection(_panel.OriginIcao, _panel.DestIcao);
            _overlays.ClearAll();
        }
        catch (Exception ex)
        {
            GD.PushError($"Error cargando partida: {ex.Message}");
        }
    }

    private void ShowMainMenu()
    {
        _overlays.ShowMainMenu(_settings, UserSettings.HasSavedGame(), StartSession, ContinueSaved,
            id => ApplyPalette(id, true), s => ApplyUiScale(s, true),
            () => _overlays.ShowInstructions(), () => _overlays.ShowCredits(), () => GetTree().Quit());
    }

    private void ApplyPalette(AirlinePaletteId id, bool save)
    {
        _settings.PaletteId = id;
        _palette = GameTheme.Get(id);
        Theme = GameTheme.BuildTheme(_palette);
        _map.ApplyPalette(_palette);
        _panel.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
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
