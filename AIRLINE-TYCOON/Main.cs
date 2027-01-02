using System;
using AirlineTycoon.GodotUi;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private AirlineSession? _session;
    private bool _summaryShown;

    private VBoxContainer _gameRoot = null!;
    private PanelContainer _topPanel = null!;
    private Label _brandLbl = null!;
    private Label _cashChip = null!;
    private Label _revChip = null!;
    private Label _profitChip = null!;
    private Label _valChip = null!;
    private Label _objLbl = null!;
    private Button _pauseBtn = null!;
    private Button _paletteBtn = null!;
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
        GetViewport().SizeChanged += OnViewportSizeChanged;
        ShowMainMenu();
    }

    private void OnViewportSizeChanged()
    {
        _panel?.ApplyUiScale(_settings.UiScale, GetViewportRect().Size.X);
        _overlays?.ApplyUiScale(_settings.UiScale);
    }

    private static Button MakeTopBtn(string text, Action onClick)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 14);
        b.Pressed += onClick;
        return b;
    }

    private static Label MakeMetricChip(string text, int fontSize = 15)
    {
        var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", fontSize);
        return l;
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        _topPanel = new PanelContainer();
        _gameRoot.AddChild(_topPanel);
        var topStack = new VBoxContainer();
        topStack.AddThemeConstantOverride("separation", 4);
        _topPanel.AddChild(topStack);

        var bar = new HFlowContainer();
        bar.AddThemeConstantOverride("h_separation", 10);
        bar.AddThemeConstantOverride("v_separation", 4);
        topStack.AddChild(bar);

        _brandLbl = MakeMetricChip("SKYLINE CEO v1.0.0", 16);
        bar.AddChild(_brandLbl);
        _cashChip = MakeMetricChip("Caja: —");
        bar.AddChild(_cashChip);
        _revChip = MakeMetricChip("Ingr: —");
        bar.AddChild(_revChip);
        _profitChip = MakeMetricChip("Benef: —");
        bar.AddChild(_profitChip);
        _valChip = MakeMetricChip("Val: —");
        bar.AddChild(_valChip);

        var spacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(8, 0) };
        bar.AddChild(spacer);

        _pauseBtn = MakeTopBtn("Pausa", () => _session?.SetPaused(!_session.Paused));
        bar.AddChild(_pauseBtn);
        foreach (double spd in new[] { 1.0, 5.0, 20.0, 60.0 })
        {
            double s = spd;
            bar.AddChild(MakeTopBtn($"{s:0}x", () => { if (_session != null) { _session.SetPaused(false); _session.SetTimeScale(s); } }));
        }

        _paletteBtn = MakeTopBtn("Tema", () =>
        {
            int next = ((int)_settings.PaletteId + 1) % 3;
            ApplyPalette((AirlinePaletteId)next, true);
        });
        bar.AddChild(_paletteBtn);

        bar.AddChild(MakeTopBtn("A-", () => ApplyUiScale(_settings.UiScale - 0.25f, true)));
        _zoomBtn = MakeTopBtn("Zoom 100%", () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f, true));
        bar.AddChild(_zoomBtn);
        bar.AddChild(MakeTopBtn("A+", () => ApplyUiScale(_settings.UiScale + 0.25f, true)));
        bar.AddChild(MakeTopBtn("Ayuda (F1)", () => _overlays.ShowInstructions()));
        bar.AddChild(MakeTopBtn("Menú", ShowMainMenu));

        _objLbl = new Label
        {
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _objLbl.AddThemeFontSizeOverride("font_size", 13);
        topStack.AddChild(_objLbl);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 6);
        _gameRoot.AddChild(body);

        _map = new WorldMapCanvas { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _map.SetReducedMotion(_settings.ReducedMotion);
        _map.AirportClicked += icao =>
        {
            _panel.SelectAirportFromMap(icao);
            SyncMapSelection();
        };
        _map.SetOriginRequested += icao =>
        {
            _panel.SetOrigin(icao);
            SyncMapSelection();
        };
        _map.SetDestRequested += icao =>
        {
            _panel.SetDest(icao);
            SyncMapSelection();
        };
        _map.OpenHubRequested += icao => _panel.OpenHubFromMap(icao);
        _map.OpenRouteRequested += (o, d) => _panel.OpenRouteFromMap(o, d);
        body.AddChild(_map);

        _panel = new ManagementTabsPanel();
        _panel.StateChanged += SyncMapSelection;
        _panel.FeedbackRaised += (msg, ok) => _map.ShowToast(msg, ok);
        _panel.SaveRequested += () => { if (_session != null) UserSettings.WriteSaveJson(_session.ExportSaveJson()); };
        body.AddChild(_panel);
    }

    private void SyncMapSelection()
    {
        _map.SetSelection(_panel.OriginIcao, _panel.DestIcao, _panel.SelectedRouteId);
        _map.SetRoutePreview(_panel.CurrentPreview);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay) return;
        _session.Update(delta);
        var snap = _session.GetSnapshot();
        _map.UpdateSnapshot(snap);
        foreach (var e in snap.AudioEvents) _audio.PlayEvent(e);

        string state = snap.Paused ? "PAUSA" : $"{snap.TimeScale:0}x";
        _pauseBtn.Text = snap.Paused ? "Reanudar" : "Pausa";
        _brandLbl.Text = $"{snap.AirlineName} ({snap.AirlineCode}) · {snap.CurrentDay:00}/{snap.CurrentMonth:00}/{snap.CurrentYear} · OTP {snap.OnTimeRatePercent:0.0}% [{state}]";
        _brandLbl.AddThemeColorOverride("font_color", _palette.Accent);

        _cashChip.Text = $"Caja: ${snap.CashUsd / 1_000_000.0:0.0}M";
        _cashChip.AddThemeColorOverride("font_color", snap.CashUsd >= 25_000_000 ? _palette.Text : snap.CashUsd >= 0 ? _palette.Warn : _palette.Loss);

        _revChip.Text = $"Ingr: ${snap.DailyRevenueUsd / 1000.0:0}K/d";
        _revChip.AddThemeColorOverride("font_color", snap.DailyRevenueUsd > 0 ? _palette.Profit : _palette.TextMuted);

        string arrow = snap.DailyProfitUsd > 0 ? "▲" : snap.DailyProfitUsd < 0 ? "▼" : "●";
        _profitChip.Text = $"Benef: {arrow} {snap.DailyProfitUsd / 1000.0:+0;-0;0}K/d";
        _profitChip.AddThemeColorOverride("font_color", snap.DailyProfitUsd > 0 ? _palette.Profit : snap.DailyProfitUsd < 0 ? _palette.Loss : _palette.Warn);

        _valChip.Text = $"Val: ${snap.CompanyValuationUsd / 1_000_000.0:0.0}M";
        _valChip.AddThemeColorOverride("font_color", _palette.HubGold);

        _objLbl.Text = snap.ObjectiveStatus;
        _objLbl.AddThemeColorOverride("font_color", _palette.TextMuted);

        if (snap.Outcome != ScenarioOutcome.EnCurso && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowSummary(_session.GetSummary(), snap.History, ShowMainMenu);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
        Control? focused = GetViewport().GuiGetFocusOwner();
        bool typing = focused is LineEdit or TextEdit;

        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { ApplyUiScale(_settings.UiScale + 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Minus or Key.KpSubtract) { ApplyUiScale(_settings.UiScale - 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Key0 or Key.Kp0) { ApplyUiScale(1.0f, true); GetViewport().SetInputAsHandled(); return; }
        }
        if (typing) return;

        if (key.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop) _overlays.PopTop();
            else _overlays.ShowInstructions();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Escape && _overlays.HasActiveOverlay && _session != null)
        {
            _overlays.PopTop();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Space && !_overlays.HasActiveOverlay && _session != null)
        {
            _session.SetPaused(!_session.Paused);
            GetViewport().SetInputAsHandled();
        }
    }

    private void StartSession(string name, string code, string hub, BusinessModel model, AirlineGameMode mode, ScenarioSpec? scenario)
    {
        _summaryShown = false;
        _session = new AirlineSession(name, code, hub, model, mode, scenario, (int)(Time.GetTicksMsec() & 0x7FFFFFFF));
        _panel.BindSession(_session);
        SyncMapSelection();
        _map.ResetView();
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
            SyncMapSelection();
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
        int bw = _palette.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
        _topPanel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, bw, 6, 10, 6));
        _brandLbl.AddThemeColorOverride("font_color", _palette.Accent);
        _paletteBtn.Text = _palette.Id switch
        {
            AirlinePaletteId.DiurnoCarta => "Tema: Diurno",
            AirlinePaletteId.AltoContraste => "Tema: A. Contraste",
            _ => "Tema: Nocturno"
        };
        _map.ApplyPalette(_palette);
        _panel.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
        if (save) _settings.Save();
    }

    private void ApplyUiScale(float scale, bool save = true)
    {
        _settings.UiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        _zoomBtn.Text = $"Zoom {Mathf.RoundToInt(_settings.UiScale * 100f)}%";
        var root = GetTree()?.Root;
        if (root != null) root.ContentScaleFactor = _settings.UiScale;
        _panel?.ApplyUiScale(_settings.UiScale, GetViewportRect().Size.X);
        _overlays?.ApplyUiScale(_settings.UiScale);
        if (save) _settings.Save();
    }
}
