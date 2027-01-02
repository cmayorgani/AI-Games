using System;
using FlightSim.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace FlightSim.GodotUi;

public sealed partial class ScreenStackOverlays : Control
{
    private PanelContainer _menuPanel = null!;
    private PanelContainer _pausePanel = null!;
    private PanelContainer _helpPanel = null!;
    private PanelContainer _creditsPanel = null!;
    private PanelContainer _summaryPanel = null!;

    private OptionButton _modeOpt = null!;
    private OptionButton _curriculumOpt = null!;
    private Label _curriculumLabel = null!;
    private Label _curriculumDesc = null!;
    private OptionButton _aircraftOpt = null!;
    private OptionButton _regionOpt = null!;
    private OptionButton _weatherOpt = null!;
    private OptionButton _timeOpt = null!;
    private OptionButton _paletteOpt = null!;
    private OptionButton _zoomOpt = null!;
    private CheckBox _muteChk = null!;
    private CheckBox _reducedChk = null!;

    private Label _summaryTitle = null!;
    private Label _summaryBody = null!;
    private Button _summaryNextBtn = null!;

    private UserSettings _settings = new();
    private ProgressSave _progress = new();

    public Action<FlightLaunchConfig>? OnStartFlight { get; set; }
    public Action? OnResume { get; set; }
    public Action? OnRestart { get; set; }
    public Action? OnReturnToMenu { get; set; }
    public Action? OnNextCurriculum { get; set; }
    public Action? OnReplay { get; set; }
    public Action<int>? OnPaletteChanged { get; set; }
    public Action<int>? OnUiScaleChanged { get; set; }
    public Action<bool>? OnMuteChanged { get; set; }
    public Action<bool>? OnReducedMotionChanged { get; set; }

    public bool IsAnyBlockingOpen =>
        _menuPanel.Visible || _pausePanel.Visible || _helpPanel.Visible || _creditsPanel.Visible || _summaryPanel.Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        BuildMenu();
        BuildPause();
        BuildHelp();
        BuildCredits();
        BuildSummary();
    }

    public void Initialize(UserSettings settings, ProgressSave progress)
    {
        _settings = settings;
        _progress = progress;

        _aircraftOpt.Select((int)_settings.LastAircraft);
        for (int i = 0; i < RegionCatalog.All.Count; i++)
        {
            if (RegionCatalog.All[i].Id == _settings.LastRegionId) _regionOpt.Select(i);
        }
        _weatherOpt.Select((int)_settings.LastWeather);
        _timeOpt.Select((int)_settings.LastTime);
        _paletteOpt.Select(_settings.PaletteIndex);
        SelectZoomOption(_settings.UiScalePercent);
        _muteChk.ButtonPressed = _settings.Muted;
        _reducedChk.ButtonPressed = _settings.ReducedMotion;

        RefreshCurriculumList();
        ShowMenu();
    }

    private void SelectZoomOption(int pct)
    {
        int[] values = { 100, 125, 150, 175, 200 };
        int idx = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (Math.Abs(values[i] - pct) < Math.Abs(values[idx] - pct)) idx = i;
        }
        _zoomOpt.Select(idx);
    }

    public void SyncScale(int pct) => SelectZoomOption(pct);

    private PanelContainer CreateCenteredCard(string name, float width, float height)
    {
        var card = new PanelContainer
        {
            Name = name,
            Visible = false,
            CustomMinimumSize = new GodotVec2(width, height),
            MouseFilter = MouseFilterEnum.Stop
        };
        card.SetAnchorsPreset(LayoutPreset.Center);
        card.GrowHorizontal = GrowDirection.Both;
        card.GrowVertical = GrowDirection.Both;
        AddChild(card);
        return card;
    }

    private static OptionButton MakeOption()
    {
        return new OptionButton
        {
            ClipText = true,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
    }

    private static Button MakeBtn(string text, Action onClick)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.Pressed += onClick;
        return b;
    }

    private void BuildMenu()
    {
        _menuPanel = CreateCenteredCard("MenuPanel", 680, 500);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _menuPanel.AddChild(scroll);

        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(v);

        var title = new Label { Text = "SKYLINE FLIGHT — Simulador de Vuelo 3D", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 24);
        v.AddChild(title);

        var sub = new Label { Text = "AI-Games Series #22 · 4 Aeronaves · 6 Regiones · 6-DOF · ILS/PAPI · GPL-3.0", HorizontalAlignment = HorizontalAlignment.Center };
        sub.AddThemeFontSizeOverride("font_size", 12);
        v.AddChild(sub);

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 6);
        v.AddChild(grid);

        grid.AddChild(new Label { Text = "Modo:" });
        _modeOpt = MakeOption();
        _modeOpt.AddItem("Vuelo Libre");
        _modeOpt.AddItem("Escuela de Vuelo (6 lecciones)");
        _modeOpt.AddItem("Desafíos y Misiones (5)");
        _modeOpt.ItemSelected += _ => RefreshCurriculumList();
        grid.AddChild(_modeOpt);

        _curriculumLabel = new Label { Text = "Selección:" };
        grid.AddChild(_curriculumLabel);
        _curriculumOpt = MakeOption();
        _curriculumOpt.ItemSelected += _ => ApplyCurriculumDefaults();
        grid.AddChild(_curriculumOpt);

        grid.AddChild(new Label { Text = "Aeronave:" });
        _aircraftOpt = MakeOption();
        foreach (var a in AircraftCatalog.All) _aircraftOpt.AddItem($"{a.Name} ({a.ShortName})");
        grid.AddChild(_aircraftOpt);

        grid.AddChild(new Label { Text = "Región (16×16 km):" });
        _regionOpt = MakeOption();
        foreach (var r in RegionCatalog.All) _regionOpt.AddItem(r.Name);
        grid.AddChild(_regionOpt);

        grid.AddChild(new Label { Text = "Clima:" });
        _weatherOpt = MakeOption();
        _weatherOpt.AddItem("Despejado");
        _weatherOpt.AddItem("Nublado");
        _weatherOpt.AddItem("Niebla ILS");
        _weatherOpt.AddItem("Tormenta");
        grid.AddChild(_weatherOpt);

        grid.AddChild(new Label { Text = "Hora:" });
        _timeOpt = MakeOption();
        _timeOpt.AddItem("Día");
        _timeOpt.AddItem("Atardecer");
        _timeOpt.AddItem("Noche");
        grid.AddChild(_timeOpt);

        grid.AddChild(new Label { Text = "Paleta:" });
        _paletteOpt = MakeOption();
        foreach (var p in GameTheme.Palettes) _paletteOpt.AddItem(p.DisplayName);
        _paletteOpt.ItemSelected += idx => OnPaletteChanged?.Invoke((int)idx);
        grid.AddChild(_paletteOpt);

        grid.AddChild(new Label { Text = "Zoom UI:" });
        _zoomOpt = MakeOption();
        foreach (int z in new[] { 100, 125, 150, 175, 200 }) _zoomOpt.AddItem($"{z}%");
        _zoomOpt.ItemSelected += idx =>
        {
            int[] values = { 100, 125, 150, 175, 200 };
            OnUiScaleChanged?.Invoke(values[Math.Clamp((int)idx, 0, values.Length - 1)]);
        };
        grid.AddChild(_zoomOpt);

        _curriculumDesc = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 38)
        };
        _curriculumDesc.AddThemeFontSizeOverride("font_size", 12);
        v.AddChild(_curriculumDesc);

        var toggles = new HBoxContainer();
        toggles.AddThemeConstantOverride("separation", 18);
        _muteChk = new CheckBox { Text = "Silenciar audio (Mute)", FocusMode = FocusModeEnum.None };
        _muteChk.Toggled += on => OnMuteChanged?.Invoke(on);
        _reducedChk = new CheckBox { Text = "Movimiento reducido", FocusMode = FocusModeEnum.None };
        _reducedChk.Toggled += on => OnReducedMotionChanged?.Invoke(on);
        toggles.AddChild(_muteChk);
        toggles.AddChild(_reducedChk);
        v.AddChild(toggles);

        var startBtn = MakeBtn("DESPEGAR / INICIAR VUELO", LaunchSelectedFlight);
        startBtn.CustomMinimumSize = new GodotVec2(0, 40);
        v.AddChild(startBtn);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 8);
        bottomRow.AddChild(MakeBtn("Ayuda (F1)", ShowHelp));
        bottomRow.AddChild(MakeBtn("Créditos GPL-3.0", ShowCredits));
        bottomRow.AddChild(MakeBtn("Salir", () => GetTree().Quit()));
        v.AddChild(bottomRow);
    }

    private void RefreshCurriculumList()
    {
        var mode = (FlightMode)_modeOpt.Selected;
        _curriculumOpt.Clear();

        if (mode == FlightMode.FreeFlight)
        {
            _curriculumLabel.Visible = false;
            _curriculumOpt.Visible = false;
            _curriculumDesc.Text = "Vuelo libre: elige aeronave, región, clima y hora para despegar desde pista o practicar aproximaciones.";
            return;
        }

        _curriculumLabel.Visible = true;
        _curriculumOpt.Visible = true;

        if (mode == FlightMode.FlightSchool)
        {
            _curriculumLabel.Text = "Lección:";
            foreach (var l in FlightCurriculum.Lessons)
            {
                string done = _progress.CompletedLessons.Contains(l.Id) ? " [OK]" : "";
                _curriculumOpt.AddItem(l.Title + done);
            }
        }
        else
        {
            _curriculumLabel.Text = "Desafío:";
            foreach (var c in FlightCurriculum.Challenges)
            {
                string done = _progress.CompletedChallenges.Contains(c.Id) ? " [OK]" : "";
                _curriculumOpt.AddItem(c.Title + done);
            }
        }
        _curriculumOpt.Select(0);
        ApplyCurriculumDefaults();
    }

    private void ApplyCurriculumDefaults()
    {
        var mode = (FlightMode)_modeOpt.Selected;
        int idx = Math.Max(0, _curriculumOpt.Selected);

        if (mode == FlightMode.FlightSchool && idx < FlightCurriculum.Lessons.Count)
        {
            var l = FlightCurriculum.Lessons[idx];
            _aircraftOpt.Select((int)l.RecommendedAircraft);
            SelectRegionById(l.RegionId);
            _weatherOpt.Select((int)l.Weather);
            _timeOpt.Select((int)l.Time);
            _curriculumDesc.Text = $"{l.Summary}\nObjetivo: {l.ObjectiveHint}";
        }
        else if (mode == FlightMode.Challenge && idx < FlightCurriculum.Challenges.Count)
        {
            var c = FlightCurriculum.Challenges[idx];
            _aircraftOpt.Select((int)c.Aircraft);
            SelectRegionById(c.RegionId);
            _weatherOpt.Select((int)c.Weather);
            _timeOpt.Select((int)c.Time);
            _curriculumDesc.Text = $"{c.Summary}\nObjetivo: {c.ObjectiveHint}";
        }
    }

    private void SelectRegionById(string id)
    {
        for (int i = 0; i < RegionCatalog.All.Count; i++)
        {
            if (RegionCatalog.All[i].Id == id)
            {
                _regionOpt.Select(i);
                return;
            }
        }
    }

    private void LaunchSelectedFlight()
    {
        var mode = (FlightMode)_modeOpt.Selected;
        var aircraft = (AircraftId)Math.Max(0, _aircraftOpt.Selected);
        var region = RegionCatalog.All[Math.Clamp(_regionOpt.Selected, 0, RegionCatalog.All.Count - 1)];
        var weather = (WeatherKind)Math.Max(0, _weatherOpt.Selected);
        var time = (TimeOfDay)Math.Max(0, _timeOpt.Selected);
        int cIdx = Math.Max(0, _curriculumOpt.Selected);

        _settings.LastAircraft = aircraft;
        _settings.LastRegionId = region.Id;
        _settings.LastWeather = weather;
        _settings.LastTime = time;
        _settings.Save();

        HideAll();
        OnStartFlight?.Invoke(new FlightLaunchConfig(mode, aircraft, region.Id, weather, time, cIdx, System.Environment.TickCount));
    }

    private void BuildPause()
    {
        _pausePanel = CreateCenteredCard("PausePanel", 380, 260);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        _pausePanel.AddChild(v);
        var t = new Label { Text = "PAUSA", HorizontalAlignment = HorizontalAlignment.Center };
        t.AddThemeFontSizeOverride("font_size", 24);
        v.AddChild(t);
        v.AddChild(MakeBtn("Reanudar (P)", () => { HideAll(); OnResume?.Invoke(); }));
        v.AddChild(MakeBtn("Reiniciar vuelo", () => { HideAll(); OnRestart?.Invoke(); }));
        v.AddChild(MakeBtn("Ayuda (F1)", ShowHelp));
        v.AddChild(MakeBtn("Volver al Menú", ShowMenu));
    }

    private void BuildHelp()
    {
        _helpPanel = CreateCenteredCard("HelpPanel", 620, 440);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        _helpPanel.AddChild(v);
        var t = new Label { Text = "AYUDA Y CONTROLES — SKYLINE FLIGHT", HorizontalAlignment = HorizontalAlignment.Center };
        t.AddThemeFontSizeOverride("font_size", 20);
        v.AddChild(t);

        var body = new Label
        {
            Text =
                "W / S o ↑ / ↓   → Cabeceo (pitch: bajar / subir morro)\n" +
                "A / D o ← / →   → Alabeo (roll) / dirección en tierra\n" +
                "Q / E           → Timón de dirección (rudder)\n" +
                "Shift / Ctrl    → Aumentar / reducir potencia (también = / -)\n" +
                "F               → Ciclar Flaps     |  G → Tren de aterrizaje\n" +
                "B               → Frenos de rueda  |  X → Spoilers / Reversa en tierra\n" +
                "Z               → Piloto automático (AP)  |  C → Cámara (Cabina/Ext/Torre)\n" +
                "M               → Control por ratón (mouse yoke) ON/OFF\n" +
                "Arrastre Der.   → Orbitar cámara exterior (rueda = zoom)\n" +
                "Espacio         → Interceptar blanco (táctico) / freno rápido en tierra\n" +
                "P / Esc         → Pausa / Menú     |  F1 → Esta ayuda\n" +
                "Ctrl++ / Ctrl+- / Ctrl+0 → Zoom UI 100%–200%\n\n" +
                "PAPI: 2 blancas + 2 rojas = senda ideal de 3°.\n" +
                "ILS: diamantes magenta en el PFD (centrado = alineado con la pista).",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        body.AddThemeFontSizeOverride("font_size", 13);
        v.AddChild(body);
        v.AddChild(MakeBtn("Cerrar (F1 / Esc)", () => { _helpPanel.Visible = false; }));
    }

    private void BuildCredits()
    {
        _creditsPanel = CreateCenteredCard("CreditsPanel", 520, 260);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        _creditsPanel.AddChild(v);
        var t = new Label { Text = "CRÉDITOS Y LICENCIA GPL-3.0", HorizontalAlignment = HorizontalAlignment.Center };
        t.AddThemeFontSizeOverride("font_size", 20);
        v.AddChild(t);
        v.AddChild(new Label
        {
            Text =
                "Skyline Flight — Simulador de Vuelo 3D (AI-Games Series #22)\n" +
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: GNU GPL-3.0 (ver archivo LICENSE)\n" +
                "Motor: Godot Engine 4.5 .NET / C# .NET 8 / xUnit\n" +
                "Gráficos 3D, terreno, cabina y audio 100 % procedurales.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        v.AddChild(MakeBtn("Volver al Menú", ShowMenu));
    }

    private void BuildSummary()
    {
        _summaryPanel = CreateCenteredCard("SummaryPanel", 460, 290);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        _summaryPanel.AddChild(v);
        _summaryTitle = new Label { Text = "RESUMEN DE VUELO", HorizontalAlignment = HorizontalAlignment.Center };
        _summaryTitle.AddThemeFontSizeOverride("font_size", 22);
        v.AddChild(_summaryTitle);
        _summaryBody = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        v.AddChild(_summaryBody);
        _summaryNextBtn = MakeBtn("Siguiente lección / desafío", () => { HideAll(); OnNextCurriculum?.Invoke(); });
        v.AddChild(_summaryNextBtn);
        v.AddChild(MakeBtn("Replay 12s (Torre)", () => { HideAll(); OnReplay?.Invoke(); }));
        v.AddChild(MakeBtn("Reintentar", () => { HideAll(); OnRestart?.Invoke(); }));
        v.AddChild(MakeBtn("Volver al Menú", ShowMenu));
    }

    public void HideAll()
    {
        _menuPanel.Visible = false;
        _pausePanel.Visible = false;
        _helpPanel.Visible = false;
        _creditsPanel.Visible = false;
        _summaryPanel.Visible = false;
    }

    public void ShowMenu()
    {
        HideAll();
        RefreshCurriculumList();
        _menuPanel.Visible = true;
        OnReturnToMenu?.Invoke();
    }

    public void ShowPause()
    {
        HideAll();
        _pausePanel.Visible = true;
    }

    public void ToggleHelp()
    {
        bool open = !_helpPanel.Visible;
        _helpPanel.Visible = open;
    }

    public void ShowHelp()
    {
        HideAll();
        _helpPanel.Visible = true;
    }

    public void ShowCredits()
    {
        HideAll();
        _creditsPanel.Visible = true;
    }

    public void ShowSummary(string title, string body, bool allowNext)
    {
        HideAll();
        _summaryTitle.Text = title;
        _summaryBody.Text = body;
        _summaryNextBtn.Visible = allowNext;
        _summaryPanel.Visible = true;
    }
}
