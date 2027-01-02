using System;
using System.Collections.Generic;
using System.Linq;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public sealed partial class ManagementTabsPanel : PanelContainer
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private AirlineSession? _session;
    private string? _originIcao = "MMMX";
    private string? _destIcao = "KJFK";
    private int? _selectedRouteId;
    private AircraftCategory? _marketFilter;
    private bool _marketDirty = true;
    private double _refreshTimer;
    private float _uiScale = 1.0f;
    private int _openPopups;

    // Header / KPIs
    private PanelContainer _feedbackBox = null!;
    private Label _feedbackLbl = null!;
    private Label _opsStatusLbl = null!;
    private PanelContainer _advisorCard = null!;
    private Label _advisorTitle = null!;
    private Label _advisorDesc = null!;
    private Button _advisorBtn = null!;
    private string _advisorTargetTab = "rutas";
    private GridContainer _kpiGrid = null!;
    private KpiCardView _kpiVal = null!;
    private KpiCardView _kpiRep = null!;
    private KpiCardView _kpiFleet = null!;
    private KpiCardView _kpiRoutes = null!;
    private TabContainer _tabs = null!;

    // Rutas
    private PanelContainer _routeSelCard = null!;
    private Label _routeSelectionLbl = null!;
    private Label _routeHintLbl = null!;
    private RouteProfitChart _routeProfitChart = null!;
    private VBoxContainer _routesList = null!;

    // Flota
    private OptionButton _serviceLevelOpt = null!;
    private CheckBox _autoMaintCb = null!;
    private bool _syncingFleetControls;
    private VBoxContainer _fleetList = null!;
    private VBoxContainer _marketList = null!;
    private HFlowContainer _filterFlow = null!;

    // Finanzas
    private CashHistoryChart _cashChart = null!;
    private CashHistoryChart _revCostChart = null!;
    private ExpenseDonutChart _expenseDonut = null!;
    private FuelGaugeView _fuelGauge = null!;
    private Label _financeSummaryLbl = null!;
    private Label _monthlyPnlLbl = null!;

    // Hubs
    private Button _openHubBtn = null!;
    private VBoxContainer _hubsList = null!;
    private VBoxContainer _hubOppsList = null!;

    // Mundo
    private VBoxContainer _eventsList = null!;
    private VBoxContainer _rivalsList = null!;
    private VBoxContainer _logList = null!;

    public event Action? StateChanged;
    public event Action? SaveRequested;
    public event Action<string, bool>? FeedbackRaised;

    public string? OriginIcao => _originIcao;
    public string? DestIcao => _destIcao;
    public int? SelectedRouteId => _selectedRouteId;
    public RoutePreview? CurrentPreview => _session != null ? _session.PreviewRoute(_originIcao, _destIcao) : null;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(360, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        AddChild(root);

        _feedbackBox = new PanelContainer();
        _feedbackLbl = MakeWrapLabel("Clic en el mapa para elegir origen y destino.", 13);
        _feedbackBox.AddChild(_feedbackLbl);
        root.AddChild(_feedbackBox);

        _opsStatusLbl = MakeWrapLabel("01/01/2026 · Invierno N / Verano S · Puntualidad 96.0%", 12);
        root.AddChild(_opsStatusLbl);

        // Tarjeta dinámica "Siguiente paso recomendado" (asesor guiado)
        _advisorCard = new PanelContainer();
        var advRow = new HBoxContainer();
        advRow.AddThemeConstantOverride("separation", 8);
        var advCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        advCol.AddThemeConstantOverride("separation", 1);
        _advisorTitle = MakeWrapLabel("Siguiente paso", 13);
        _advisorDesc = MakeWrapLabel("", 12);
        advCol.AddChild(_advisorTitle);
        advCol.AddChild(_advisorDesc);
        advRow.AddChild(advCol);
        _advisorBtn = MakeBtn("Ir", () => JumpToTab(_advisorTargetTab), 12);
        _advisorBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        advRow.AddChild(_advisorBtn);
        _advisorCard.AddChild(advRow);
        root.AddChild(_advisorCard);

        _kpiGrid = new GridContainer { Columns = 2 };
        _kpiGrid.AddThemeConstantOverride("h_separation", 6);
        _kpiGrid.AddThemeConstantOverride("v_separation", 6);
        _kpiVal = new KpiCardView(KpiIconKind.Valuation, "Valoración");
        _kpiRep = new KpiCardView(KpiIconKind.Reputation, "Reputación");
        _kpiFleet = new KpiCardView(KpiIconKind.Fleet, "Flota");
        _kpiRoutes = new KpiCardView(KpiIconKind.Routes, "Rutas");
        _kpiGrid.AddChild(_kpiVal);
        _kpiGrid.AddChild(_kpiRep);
        _kpiGrid.AddChild(_kpiFleet);
        _kpiGrid.AddChild(_kpiRoutes);
        root.AddChild(_kpiGrid);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(_tabs);

        BuildRoutesTab();
        BuildFleetTab();
        BuildFinanceTab();
        BuildHubsTab();
        BuildWorldTab();

        ApplyPalette(_palette);
    }

    private static Label MakeWrapLabel(string text, int fontSize = 14)
    {
        var l = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        l.AddThemeFontSizeOverride("font_size", fontSize);
        return l;
    }

    private static ScrollContainer MakeVerticalScroll() => new()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill,
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
    };

    private static Button MakeBtn(string text, Action onClick, int fontSize = 13)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", fontSize);
        b.Pressed += onClick;
        return b;
    }

    private void BuildRoutesTab()
    {
        var tab = new VBoxContainer { Name = "Rutas" };
        tab.AddThemeConstantOverride("separation", 6);
        var scroll = MakeVerticalScroll();
        var inner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(inner);
        tab.AddChild(scroll);

        _routeSelCard = new PanelContainer();
        var selBox = new VBoxContainer();
        selBox.AddThemeConstantOverride("separation", 4);
        _routeSelectionLbl = MakeWrapLabel("Origen: MMMX → Destino: KJFK", 14);
        _routeHintLbl = MakeWrapLabel("Selecciona dos aeropuertos en el mapa.", 12);
        selBox.AddChild(_routeSelectionLbl);
        selBox.AddChild(_routeHintLbl);
        var openBtn = MakeBtn("+ Abrir Ruta", () =>
        {
            if (_session == null || _originIcao == null || _destIcao == null) return;
            ShowMsg(_session.OpenRoute(_originIcao, _destIcao));
        }, 14);
        selBox.AddChild(openBtn);
        _routeSelCard.AddChild(selBox);
        inner.AddChild(_routeSelCard);

        _routeProfitChart = new RouteProfitChart();
        inner.AddChild(_routeProfitChart);

        var routesHeaderRow = new HBoxContainer();
        routesHeaderRow.AddChild(MakeSectionHeader("RUTAS OPERATIVAS"));
        routesHeaderRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        routesHeaderRow.AddChild(MakeBtn("Optimizar todas", () =>
        {
            if (_session != null) ShowMsg(_session.OptimizeAllRoutesPricing());
        }, 12));
        inner.AddChild(routesHeaderRow);
        _routesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _routesList.AddThemeConstantOverride("separation", 6);
        inner.AddChild(_routesList);
        _tabs.AddChild(tab);
    }

    private void BuildFleetTab()
    {
        var tab = new VBoxContainer { Name = "Flota" };
        var scroll = MakeVerticalScroll();
        var inner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(inner);
        tab.AddChild(scroll);

        inner.AddChild(MakeSectionHeader("POLÍTICA DE SERVICIO Y MANTENIMIENTO"));
        var policyRow = new HFlowContainer();
        policyRow.AddThemeConstantOverride("h_separation", 8);
        policyRow.AddThemeConstantOverride("v_separation", 4);

        var svcLbl = new Label { Text = "Servicio:", VerticalAlignment = VerticalAlignment.Center };
        svcLbl.AddThemeFontSizeOverride("font_size", 12);
        _serviceLevelOpt = new OptionButton { ClipText = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new GodotVec2(126, 0) };
        _serviceLevelOpt.AddItem("Básico", (int)ServiceLevel.Basico);
        _serviceLevelOpt.AddItem("Estándar", (int)ServiceLevel.Estandar);
        _serviceLevelOpt.AddItem("Premium", (int)ServiceLevel.Premium);
        _serviceLevelOpt.Selected = (int)ServiceLevel.Estandar;
        TrackOptionPopup(_serviceLevelOpt);
        _serviceLevelOpt.ItemSelected += idx =>
        {
            if (_syncingFleetControls || _session == null) return;
            ShowMsg(_session.SetServiceLevel((ServiceLevel)(int)idx));
        };

        _autoMaintCb = new CheckBox { Text = "Auto-Mant. (<75%)", FocusMode = FocusModeEnum.None };
        _autoMaintCb.AddThemeFontSizeOverride("font_size", 12);
        _autoMaintCb.Toggled += pressed =>
        {
            if (_syncingFleetControls || _session == null) return;
            ShowMsg(_session.SetAutoMaintenance(pressed));
        };

        policyRow.AddChild(svcLbl);
        policyRow.AddChild(_serviceLevelOpt);
        policyRow.AddChild(_autoMaintCb);
        inner.AddChild(policyRow);

        inner.AddChild(MakeSectionHeader("TU FLOTA"));
        _fleetList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _fleetList.AddThemeConstantOverride("separation", 6);
        inner.AddChild(_fleetList);

        inner.AddChild(new HSeparator());
        inner.AddChild(MakeSectionHeader("MERCADO DE AERONAVES"));

        _filterFlow = new HFlowContainer();
        _filterFlow.AddThemeConstantOverride("h_separation", 4);
        _filterFlow.AddThemeConstantOverride("v_separation", 4);
        AddFilterButton("Todos", null);
        AddFilterButton("Regional", AircraftCategory.Regional);
        AddFilterButton("Pasillo", AircraftCategory.PasilloUnico);
        AddFilterButton("Doble", AircraftCategory.DoblePasillo);
        AddFilterButton("Carga", AircraftCategory.Carguero);
        inner.AddChild(_filterFlow);

        _marketList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _marketList.AddThemeConstantOverride("separation", 6);
        inner.AddChild(_marketList);
        _tabs.AddChild(tab);
    }

    private void AddFilterButton(string label, AircraftCategory? category)
    {
        var b = MakeBtn(label, () =>
        {
            _marketFilter = category;
            _marketDirty = true;
            RefreshMarket();
        }, 12);
        _filterFlow.AddChild(b);
    }

    private void BuildFinanceTab()
    {
        var tab = new VBoxContainer { Name = "Finanzas" };
        var scroll = MakeVerticalScroll();
        var inner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(inner);
        tab.AddChild(scroll);

        _cashChart = new CashHistoryChart(showRevCost: false);
        inner.AddChild(_cashChart);

        _revCostChart = new CashHistoryChart(showRevCost: true);
        inner.AddChild(_revCostChart);

        _expenseDonut = new ExpenseDonutChart();
        inner.AddChild(_expenseDonut);

        _fuelGauge = new FuelGaugeView();
        inner.AddChild(_fuelGauge);

        _financeSummaryLbl = MakeWrapLabel("", 13);
        inner.AddChild(_financeSummaryLbl);

        _monthlyPnlLbl = MakeWrapLabel("", 13);
        inner.AddChild(_monthlyPnlLbl);

        var actions = new HFlowContainer();
        actions.AddThemeConstantOverride("h_separation", 6);
        actions.AddThemeConstantOverride("v_separation", 6);
        actions.AddChild(MakeBtn("Préstamo +$25M", () => { if (_session != null) ShowMsg(_session.TakeLoan(25_000_000)); }));
        actions.AddChild(MakeBtn("Pagar deuda -$25M", () => { if (_session != null) ShowMsg(_session.RepayLoan(25_000_000)); }));
        actions.AddChild(MakeBtn("Cobertura Jet-A1 ($4.5M)", () => { if (_session != null) ShowMsg(_session.BuyFuelHedge(60)); }));
        actions.AddChild(MakeBtn("Marketing ($3.5M)", () => { if (_session != null) ShowMsg(_session.LaunchMarketingCampaign()); }));
        actions.AddChild(MakeBtn("Guardar JSON", () => { SaveRequested?.Invoke(); ShowMsg(new ActionResult(true, "Partida guardada localmente.")); }));
        inner.AddChild(actions);
        _tabs.AddChild(tab);
    }

    private void BuildHubsTab()
    {
        var tab = new VBoxContainer { Name = "Hubs" };
        var scroll = MakeVerticalScroll();
        var inner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(inner);
        tab.AddChild(scroll);

        _openHubBtn = MakeBtn("Abrir Hub en destino ($28M)", () =>
        {
            if (_session != null && _destIcao != null) ShowMsg(_session.OpenHub(_destIcao));
        }, 14);
        inner.AddChild(_openHubBtn);

        inner.AddChild(MakeSectionHeader("TUS HUBS"));
        _hubsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hubsList.AddThemeConstantOverride("separation", 6);
        inner.AddChild(_hubsList);

        inner.AddChild(new HSeparator());
        inner.AddChild(MakeSectionHeader("MEGAHUBS DISPONIBLES"));
        _hubOppsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hubOppsList.AddThemeConstantOverride("separation", 4);
        inner.AddChild(_hubOppsList);
        _tabs.AddChild(tab);
    }

    private void BuildWorldTab()
    {
        var tab = new VBoxContainer { Name = "Mundo" };
        var scroll = MakeVerticalScroll();
        var inner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(inner);
        tab.AddChild(scroll);

        inner.AddChild(MakeSectionHeader("EVENTOS MUNDIALES"));
        _eventsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _eventsList.AddThemeConstantOverride("separation", 6);
        inner.AddChild(_eventsList);

        inner.AddChild(new HSeparator());
        inner.AddChild(MakeSectionHeader("COMPETIDORES IA"));
        _rivalsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rivalsList.AddThemeConstantOverride("separation", 6);
        inner.AddChild(_rivalsList);

        inner.AddChild(new HSeparator());
        inner.AddChild(MakeSectionHeader("REGISTRO OPERATIVO"));
        _logList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _logList.AddThemeConstantOverride("separation", 3);
        inner.AddChild(_logList);
        _tabs.AddChild(tab);
    }

    private Label MakeSectionHeader(string text)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", 12);
        l.AddThemeColorOverride("font_color", _palette.Accent);
        return l;
    }

    private PanelContainer MakeCard(Color? borderOverride = null)
    {
        int bw = _palette.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
        var p = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        p.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.CardBg, borderOverride ?? _palette.Border, bw, 7, 8, 7));
        return p;
    }

    public void ApplyPalette(AirlinePalette p)
    {
        _palette = p;
        int bw = p.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.Surface, p.Border, bw, 8, 8, 8));
        if (_feedbackBox != null)
            _feedbackBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.CardBg, p.Accent, bw, 6, 8, 5));
        if (_advisorCard != null)
            _advisorCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.CardBg, p.Accent, bw, 7, 9, 6));
        if (_routeSelCard != null)
            _routeSelCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.CardBg, p.Accent, bw, 7, 8, 7));
        _marketDirty = true;
        RefreshLists();
    }

    public void ApplyUiScale(float scale, float viewportWidth)
    {
        _uiScale = scale;
        // Mantener espacio suficiente para el mapa a cualquier zoom (en 200% viewport = 960px ancho lógico)
        float targetW = Mathf.Clamp(viewportWidth * 0.34f, 320f, 540f);
        CustomMinimumSize = new GodotVec2(targetW, 0);
        if (_kpiGrid != null)
            _kpiGrid.Columns = targetW < 360f ? 1 : 2;
    }

    public void SelectAirportFromMap(string icao)
    {
        if (_originIcao == null || _originIcao == icao) _originIcao = icao;
        else if (_destIcao == null || _destIcao != icao) { _originIcao = _destIcao; _destIcao = icao; }
        _selectedRouteId = null;
        UpdateSelectionLabel();
        StateChanged?.Invoke();
    }

    public void SetOrigin(string icao)
    {
        _originIcao = icao;
        _selectedRouteId = null;
        UpdateSelectionLabel();
        StateChanged?.Invoke();
    }

    public void SetDest(string icao)
    {
        _destIcao = icao;
        _selectedRouteId = null;
        UpdateSelectionLabel();
        StateChanged?.Invoke();
    }

    public void OpenHubFromMap(string icao)
    {
        if (_session == null) return;
        ShowMsg(_session.OpenHub(icao));
    }

    public void OpenRouteFromMap(string originIcao, string destIcao)
    {
        if (_session == null) return;
        _originIcao = originIcao;
        _destIcao = destIcao;
        UpdateSelectionLabel();
        ShowMsg(_session.OpenRoute(originIcao, destIcao));
    }

    private void JumpToTab(string tabKey)
    {
        int idx = tabKey switch
        {
            "rutas" => 0,
            "flota" => 1,
            "finanzas" => 2,
            "hubs" => 3,
            "mundo" => 4,
            _ => 0
        };
        if (_tabs != null && idx >= 0 && idx < _tabs.GetTabCount())
            _tabs.CurrentTab = idx;
    }

    public void BindSession(AirlineSession session)
    {
        _session = session;
        _originIcao = session.Hubs.FirstOrDefault() ?? "MMMX";
        _destIcao = _originIcao == "KJFK" ? "LEMD" : "KJFK";
        _selectedRouteId = null;
        _marketDirty = true;
        UpdateSelectionLabel();
        RefreshLists();
    }

    private void TrackOptionPopup(OptionButton opt)
    {
        var popup = opt.GetPopup();
        popup.AboutToPopup += () => _openPopups++;
        popup.PopupHide += () => _openPopups = Math.Max(0, _openPopups - 1);
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;
        _refreshTimer += delta;
        if (_refreshTimer >= 0.7)
        {
            _refreshTimer = 0;
            if (_openPopups == 0)
                RefreshLists();
        }
    }

    private void UpdateSelectionLabel()
    {
        var o = WorldCatalog.FindAirport(_originIcao);
        var d = WorldCatalog.FindAirport(_destIcao);
        if (_session != null && o != null && d != null)
        {
            var pv = _session.PreviewRoute(o.Icao, d.Icao);
            if (pv.Valid)
            {
                string sem = pv.ProjectedTier switch
                {
                    RouteVisualTier.MuyRentable => "Muy rentable",
                    RouteVisualTier.Rentable => "Rentable",
                    RouteVisualTier.Limite => "Límite",
                    RouteVisualTier.Perdidas => "Pérdidas",
                    _ => "Sin proyección"
                };
                Color semCol = pv.ProjectedTier switch
                {
                    RouteVisualTier.MuyRentable => _palette.ProfitStrong,
                    RouteVisualTier.Rentable => _palette.Profit,
                    RouteVisualTier.Limite => _palette.Warn,
                    RouteVisualTier.Perdidas => _palette.Loss,
                    _ => _palette.TextMuted
                };
                _routeSelectionLbl.Text = $"{o.Iata} ({o.City})  →  {d.Iata} ({d.City})";
                string warn = !string.IsNullOrEmpty(pv.FitWarning) ? $"\n⚠ {pv.FitWarning}" : "";
                _routeHintLbl.Text =
                    $"{pv.DistanceKm:0} km · Demanda {pv.EstimatedDemandIndex:0.0} · Elegibles: {pv.EligibleFleetCount} ({pv.FreeEligibleFleetCount} libres)\n" +
                    $"Proy.: {sem} ({pv.ProjectedDailyProfitUsd / 1000.0:+0;-0;0}K/d){warn}";
                _routeHintLbl.AddThemeColorOverride("font_color", semCol);
            }
            else
            {
                _routeSelectionLbl.Text = $"{o.Iata} ({o.City})  →  {d.Iata} ({d.City})";
                _routeHintLbl.Text = $"⚠ {pv.InvalidReason}";
                _routeHintLbl.AddThemeColorOverride("font_color", _palette.Warn);
            }
            if (_openHubBtn != null) _openHubBtn.Text = $"Abrir Hub en {d.Iata} ($28M)";
            return;
        }
        _routeSelectionLbl.Text = $"Origen: {o?.Iata ?? "--"}  →  Destino: {d?.Iata ?? "--"}";
        _routeHintLbl.Text = "Elige dos aeropuertos distintos en el mapa.";
        _routeHintLbl.AddThemeColorOverride("font_color", _palette.Warn);
    }

    private void ShowMsg(ActionResult res)
    {
        _feedbackLbl.Text = (res.Accepted ? "✓ " : "⚠ ") + res.Message;
        _feedbackLbl.AddThemeColorOverride("font_color", res.Accepted ? _palette.Profit : _palette.Loss);
        int bw = _palette.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
        _feedbackBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.CardBg, res.Accepted ? _palette.Profit : _palette.Loss, bw, 6, 8, 5));
        FeedbackRaised?.Invoke(res.Message, res.Accepted);
        RefreshLists();
        StateChanged?.Invoke();
    }

    private void RefreshLists()
    {
        if (_session == null) return;
        var snap = _session.GetSnapshot();
        UpdateSelectionLabel();

        // Asesor guiado
        var rec = snap.RecommendedStep;
        Color advCol = rec.Severity switch
        {
            "critical" => _palette.Loss,
            "warn" => _palette.Warn,
            "ok" => _palette.Profit,
            _ => _palette.Accent
        };
        int abw = _palette.Id == AirlinePaletteId.AltoContraste ? 3 : 2;
        _advisorCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.CardBg, advCol, abw, 7, 9, 6));
        _advisorTitle.Text = $"SIGUIENTE PASO · {rec.Title}";
        _advisorTitle.AddThemeColorOverride("font_color", advCol);
        _advisorDesc.Text = rec.Description;
        _advisorDesc.AddThemeColorOverride("font_color", _palette.Text);
        _advisorBtn.Text = rec.ActionLabel;
        _advisorTargetTab = rec.TargetTab;

        // Estado operativo: calendario real, temporada y puntualidad
        if (_opsStatusLbl != null)
        {
            _opsStatusLbl.Text = $"📅 {snap.CurrentDay:00}/{snap.CurrentMonth:00}/{snap.CurrentYear} ({snap.CurrentSeasonName}) · Puntualidad: {snap.OnTimeRatePercent:0.0}%";
            Color otpCol = snap.OnTimeRatePercent >= 90 ? _palette.Profit : snap.OnTimeRatePercent >= 78 ? _palette.Warn : _palette.Loss;
            _opsStatusLbl.AddThemeColorOverride("font_color", otpCol);
        }

        // KPIs
        _kpiVal.UpdateData($"${snap.CompanyValuationUsd / 1_000_000.0:0.0}M", _palette, _palette.Accent);
        Color repCol = snap.Reputation >= 75 ? _palette.Profit : snap.Reputation >= 50 ? _palette.Warn : _palette.Loss;
        _kpiRep.UpdateData($"{snap.Reputation:0.0}/100", _palette, repCol);
        int assignedCnt = snap.Fleet.Count(f => f.AssignedRouteId.HasValue);
        _kpiFleet.UpdateData($"{snap.Fleet.Count}", _palette, _palette.Text, $"{assignedCnt} en vuelo");
        int profRoutes = snap.Routes.Count(r => r.DailyProfitUsd > 0);
        _kpiRoutes.UpdateData($"{snap.Routes.Count}", _palette, _palette.Text, $"{profRoutes} rentables");

        RefreshRoutesTab(snap);
        RefreshFleetTab(snap);
        if (_marketDirty) RefreshMarket();
        RefreshFinanceTab(snap);
        RefreshHubsTab(snap);
        RefreshWorldTab(snap);
    }

    private void RefreshRoutesTab(AirlineSnapshot snap)
    {
        _routeProfitChart.UpdateData(snap.Routes, _palette);

        foreach (Node ch in _routesList.GetChildren()) ch.QueueFree();
        if (snap.Routes.Count == 0)
        {
            _routesList.AddChild(MakeWrapLabel("Abre tu primera ruta desde la tarjeta superior para empezar a generar ingresos.", 13));
            return;
        }

        foreach (var r in snap.Routes)
        {
            var o = WorldCatalog.FindAirport(r.OriginIcao);
            var d = WorldCatalog.FindAirport(r.DestIcao);
            var assigned = snap.Fleet.Where(f => f.AssignedRouteId == r.Id).ToList();
            var tier = GeoMath.ClassifyRouteTier(r, assigned.Count);
            Color tierCol = tier switch
            {
                RouteVisualTier.MuyRentable => _palette.ProfitStrong,
                RouteVisualTier.Rentable => _palette.Profit,
                RouteVisualTier.Limite => _palette.Warn,
                RouteVisualTier.Perdidas => _palette.Loss,
                _ => _palette.Border
            };

            var card = MakeCard(_selectedRouteId == r.Id ? _palette.Accent : tierCol);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 4);
            card.AddChild(box);

            var head = new HBoxContainer();
            var title = MakeWrapLabel($"{o?.Iata ?? r.OriginIcao}–{d?.Iata ?? r.DestIcao} · {r.DistanceKm:0} km", 14);
            title.AddThemeColorOverride("font_color", _palette.Text);
            string badgeTxt = tier switch
            {
                RouteVisualTier.MuyRentable => "MUY RENTABLE",
                RouteVisualTier.Rentable => "RENTABLE",
                RouteVisualTier.Limite => "LÍMITE",
                RouteVisualTier.Perdidas => "PÉRDIDAS",
                _ => "SIN AVIÓN"
            };
            var badge = MakeBadge(badgeTxt, tierCol);
            var profitLbl = new Label { Text = $"{r.DailyProfitUsd / 1000.0:+0;-0;0}K/d" };
            profitLbl.AddThemeFontSizeOverride("font_size", 14);
            profitLbl.AddThemeColorOverride("font_color", tierCol);
            head.AddChild(title);
            head.AddChild(badge);
            head.AddChild(profitLbl);
            box.AddChild(head);

            var lfBar = new MetricBar();
            lfBar.Configure($"Ocupación · {assigned.Count} avión(es)", $"{r.LastLoadFactor * 100:0}% · Eco ${r.EconomyPriceUsd:0}", (float)r.LastLoadFactor, tierCol, _palette);
            box.AddChild(lfBar);

            var (rivalCnt, avgRivalFare, playerShare) = _session!.GetRouteCompetition(r.Id);
            double hubBonusPct = _session.GetHubConnectivityBonus(r.OriginIcao, r.DestIcao) * 100.0;
            string metaInfo = rivalCnt > 0
                ? $"Competencia: {rivalCnt} rival(es) · Tarifa rival ~${avgRivalFare:0} · Cuota: {playerShare:0}%"
                : "Sin rivales directos · Cuota: 100%";
            if (hubBonusPct > 0.1) metaInfo += $" · Hub +{hubBonusPct:0}%";
            var metaLbl = MakeWrapLabel(metaInfo, 11);
            metaLbl.AddThemeColorOverride("font_color", rivalCnt > 0 && playerShare < 55 ? _palette.Warn : _palette.TextMuted);
            box.AddChild(metaLbl);

            var btns = new HFlowContainer();
            btns.AddThemeConstantOverride("h_separation", 4);
            btns.AddThemeConstantOverride("v_separation", 4);

            int rId = r.Id;
            double eco = r.EconomyPriceUsd, biz = r.BusinessPriceUsd, crg = r.CargoRatePerTonUsd;
            btns.AddChild(MakeBtn("Ver", () =>
            {
                _selectedRouteId = rId;
                _originIcao = r.OriginIcao;
                _destIcao = r.DestIcao;
                UpdateSelectionLabel();
                StateChanged?.Invoke();
            }, 12));
            btns.AddChild(MakeBtn("-10%", () => ShowMsg(_session!.UpdateRoutePricing(rId, eco * 0.9, biz * 0.9, crg)), 12));
            btns.AddChild(MakeBtn("+10%", () => ShowMsg(_session!.UpdateRoutePricing(rId, eco * 1.1, biz * 1.1, crg)), 12));
            btns.AddChild(MakeBtn("Optimizar tarifa", () => ShowMsg(_session!.OptimizeRoutePricing(rId)), 12));

            var freeAc = snap.Fleet.FirstOrDefault(f => !f.AssignedRouteId.HasValue);
            if (freeAc != null)
            {
                int acId = freeAc.Id;
                btns.AddChild(MakeBtn($"Asignar {freeAc.Registration}", () => ShowMsg(_session!.AssignAircraftToRoute(acId, rId)), 12));
            }
            btns.AddChild(MakeBtn("Cerrar", () => ShowMsg(_session!.CloseRoute(rId)), 12));
            box.AddChild(btns);
            _routesList.AddChild(card);
        }
    }

    private void RefreshFleetTab(AirlineSnapshot snap)
    {
        _syncingFleetControls = true;
        if (_serviceLevelOpt != null) _serviceLevelOpt.Selected = (int)snap.ServiceLevel;
        if (_autoMaintCb != null) _autoMaintCb.ButtonPressed = snap.AutoMaintenanceEnabled;
        _syncingFleetControls = false;

        foreach (Node ch in _fleetList.GetChildren()) ch.QueueFree();
        foreach (var ac in snap.Fleet)
        {
            var spec = WorldCatalog.FindModel(ac.ModelCode);
            var card = MakeCard();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 4);
            card.AddChild(box);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 8);
            if (spec != null)
            {
                var sil = new AircraftSilhouetteView();
                sil.Configure(spec, _palette, ac.IsLeased ? _palette.Warn : _palette.Accent);
                top.AddChild(sil);
            }

            var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            info.AddThemeConstantOverride("separation", 3);
            string ownTag = ac.IsLeased ? "LEASING" : "PROPIO";
            var title = MakeWrapLabel($"{ac.Registration} · {spec?.Name ?? ac.ModelCode}", 13);
            var badges = new HFlowContainer();
            badges.AddThemeConstantOverride("h_separation", 4);
            badges.AddThemeConstantOverride("v_separation", 2);
            badges.AddChild(MakeBadge(ownTag, ac.IsLeased ? _palette.Warn : _palette.Accent));
            badges.AddChild(MakeBadge(ac.AssignedRouteId.HasValue ? $"RUTA #{ac.AssignedRouteId}" : "LIBRE",
                ac.AssignedRouteId.HasValue ? _palette.Profit : _palette.Warn));
            if (ac.ConditionPercent < 55.0)
                badges.AddChild(MakeBadge("MANT. URGENTE", _palette.Loss));
            else if (ac.ConditionPercent < 65.0)
                badges.AddChild(MakeBadge("REVISAR", _palette.Warn));
            info.AddChild(title);
            info.AddChild(badges);
            top.AddChild(info);
            box.AddChild(top);

            Color condCol = ac.ConditionPercent >= 75 ? _palette.Profit : ac.ConditionPercent >= 50 ? _palette.Warn : _palette.Loss;
            var condBar = new MetricBar();
            condBar.Configure($"Condición / Mant. ({ac.HoursSinceCheckA}h)", $"{ac.ConditionPercent:0}%", (float)(ac.ConditionPercent / 100.0), condCol, _palette);
            box.AddChild(condBar);

            var btns = new HFlowContainer();
            btns.AddThemeConstantOverride("h_separation", 4);
            btns.AddThemeConstantOverride("v_separation", 4);
            int id = ac.Id;

            var cabinOpt = new OptionButton { ClipText = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new GodotVec2(124, 0) };
            cabinOpt.AddThemeFontSizeOverride("font_size", 11);
            cabinOpt.AddItem("Cabina: Estándar", (int)CabinConfig.Standard);
            cabinOpt.AddItem("Alta Densidad", (int)CabinConfig.HighDensity);
            cabinOpt.AddItem("Premium", (int)CabinConfig.Premium);
            cabinOpt.AddItem("Enfoque Carga", (int)CabinConfig.CargoFocus);
            cabinOpt.Selected = (int)ac.Cabin;
            TrackOptionPopup(cabinOpt);
            cabinOpt.ItemSelected += idx =>
            {
                if (_session != null) ShowMsg(_session.SetAircraftCabin(id, (CabinConfig)(int)idx));
            };
            btns.AddChild(cabinOpt);
            btns.AddChild(MakeBtn("Mant. Check", () => ShowMsg(_session!.RunMaintenanceCheck(id)), 12));
            btns.AddChild(MakeBtn(ac.IsLeased ? "Devolver" : "Vender", () => ShowMsg(_session!.SellOrReturnAircraft(id)), 12));
            box.AddChild(btns);
            _fleetList.AddChild(card);
        }
    }

    private void RefreshMarket()
    {
        _marketDirty = false;
        foreach (Node ch in _marketList.GetChildren()) ch.QueueFree();

        var models = _marketFilter.HasValue
            ? WorldCatalog.AircraftModels.Where(m => m.Category == _marketFilter.Value)
            : WorldCatalog.AircraftModels;

        const float maxRange = 15000f;
        const float maxPax = 540f;
        const float maxCargo = 102f;

        foreach (var m in models)
        {
            var card = MakeCard();
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 4);
            card.AddChild(box);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 8);
            var sil = new AircraftSilhouetteView();
            sil.Configure(m, _palette);
            top.AddChild(sil);

            var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            info.AddThemeConstantOverride("separation", 1);
            var nameLbl = MakeWrapLabel(m.Name, 13);
            var catLbl = MakeWrapLabel($"{CategoryLabel(m.Category)} · Pista ≥ {m.MinRunwayMeters:N0} m · {m.CruiseKmh} km/h", 11);
            catLbl.AddThemeColorOverride("font_color", _palette.TextMuted);
            info.AddChild(nameLbl);
            info.AddChild(catLbl);
            top.AddChild(info);
            box.AddChild(top);

            var rangeBar = new MetricBar();
            rangeBar.Configure("Alcance", $"{m.RangeKm:N0} km", m.RangeKm / maxRange, _palette.Accent, _palette);
            var capBar = new MetricBar();
            if (m.Category == AircraftCategory.Carguero)
                capBar.Configure("Capacidad Carga", $"{m.CargoTons} t", m.CargoTons / maxCargo, _palette.Warn, _palette);
            else
                capBar.Configure("Capacidad", $"{m.PaxCapacity} pax / {m.CargoTons}t", m.PaxCapacity / maxPax, _palette.HubGold, _palette);

            // Eficiencia inversa (menor consumo = barra más verde y larga)
            float effRatio = Mathf.Clamp(1f - (float)(m.FuelKgPerKm / 12.0), 0.12f, 0.96f);
            var effBar = new MetricBar();
            effBar.Configure("Eficiencia", $"{m.FuelKgPerKm:0.0} kg/km", effRatio, _palette.Profit, _palette);

            box.AddChild(rangeBar);
            box.AddChild(capBar);
            box.AddChild(effBar);

            var btns = new HFlowContainer();
            btns.AddThemeConstantOverride("h_separation", 4);
            btns.AddThemeConstantOverride("v_separation", 4);
            string code = m.Code;
            btns.AddChild(MakeBtn($"Lease ${m.MonthlyLeaseUsd / 1000:0}K/m", () => ShowMsg(_session!.AcquireAircraft(code, lease: true)), 12));
            btns.AddChild(MakeBtn($"Comprar ${m.PurchasePriceUsd / 1_000_000:0}M", () => ShowMsg(_session!.AcquireAircraft(code, lease: false)), 12));
            box.AddChild(btns);
            _marketList.AddChild(card);
        }
    }

    private void RefreshFinanceTab(AirlineSnapshot snap)
    {
        _cashChart.UpdateData(snap.History, _palette);
        _revCostChart.UpdateData(snap.History, _palette);
        _expenseDonut.UpdateData(snap.LastExpenses, _palette);
        _fuelGauge.UpdateData(snap.FuelPricePerTonUsd, snap.EffectiveFuelPriceUsd, snap.ActiveHedge, _palette);

        _financeSummaryLbl.Text =
            $"Efectivo: ${snap.CashUsd:N0}\n" +
            $"Deuda bancaria: ${snap.DebtUsd:N0} (8% anual)\n" +
            $"Valoración: ${snap.CompanyValuationUsd:N0}\n" +
            $"Ingresos/día: ${snap.DailyRevenueUsd:N0} · Costos/día: ${snap.DailyCostUsd:N0}";
        _financeSummaryLbl.AddThemeColorOverride("font_color", _palette.Text);

        long monthlyRev = snap.DailyRevenueUsd * 30;
        long monthlyCost = snap.DailyCostUsd * 30;
        long monthlyProfit = snap.DailyProfitUsd * 30;
        _monthlyPnlLbl.Text =
            $"P&L MENSUAL PROYECTADO (30 días):\n" +
            $"  Ingresos: +${monthlyRev:N0} · Costos: -${monthlyCost:N0}\n" +
            $"  Resultado neto: {(monthlyProfit >= 0 ? "+" : "-")}${Math.Abs(monthlyProfit):N0}";
        _monthlyPnlLbl.AddThemeColorOverride("font_color", monthlyProfit >= 0 ? _palette.Profit : _palette.Loss);
    }

    private void RefreshHubsTab(AirlineSnapshot snap)
    {
        foreach (Node ch in _hubsList.GetChildren()) ch.QueueFree();
        foreach (var h in snap.Hubs)
        {
            var apt = WorldCatalog.FindAirport(h);
            int rCount = snap.Routes.Count(r => r.OriginIcao == h || r.DestIcao == h);
            var (usedSlots, totalSlots) = _session!.GetAirportSlots(h);
            double connBonus = Math.Min(24.0, Math.Max(0, rCount - 1) * 4.0);
            var card = MakeCard(_palette.HubGold);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 3);
            var title = MakeWrapLabel($"★ {apt?.Iata ?? h} — {apt?.City}, {apt?.Country}", 14);
            title.AddThemeColorOverride("font_color", _palette.HubGold);
            var detail = MakeWrapLabel($"{h} · Pista {apt?.RunwayMeters:N0} m · {rCount} rutas (+{connBonus:0}% conexión) · Slots: {usedSlots}/{totalSlots}", 12);
            detail.AddThemeColorOverride("font_color", _palette.TextMuted);
            box.AddChild(title);
            box.AddChild(detail);
            string hubIcao = h;
            box.AddChild(MakeBtn("+4 Slots ($12M)", () => ShowMsg(_session!.BuyAirportSlots(hubIcao)), 12));
            card.AddChild(box);
            _hubsList.AddChild(card);
        }

        foreach (Node ch in _hubOppsList.GetChildren()) ch.QueueFree();
        foreach (var apt in WorldCatalog.Airports.Where(a => a.IsMegaHub && !snap.Hubs.Contains(a.Icao)).OrderByDescending(a => a.PaxDemandIndex).Take(8))
        {
            var (u, tot) = _session!.GetAirportSlots(apt.Icao);
            var row = new HBoxContainer();
            var lbl = MakeWrapLabel($"{apt.Iata} {apt.City} · Pax {apt.PaxDemandIndex:0.0} · Slots {u}/{tot}", 12);
            row.AddChild(lbl);
            string icao = apt.Icao;
            row.AddChild(MakeBtn("Elegir", () =>
            {
                _destIcao = icao;
                UpdateSelectionLabel();
                StateChanged?.Invoke();
            }, 11));
            _hubOppsList.AddChild(row);
        }
    }

    private void RefreshWorldTab(AirlineSnapshot snap)
    {
        foreach (Node ch in _eventsList.GetChildren()) ch.QueueFree();
        if (snap.Events.Count == 0)
        {
            _eventsList.AddChild(MakeWrapLabel("Entorno global estable. Sin eventos activos.", 13));
        }
        else
        {
            foreach (var ev in snap.Events)
            {
                Color evCol = ev.ClosedAirportIcao != null || ev.FuelMultiplier > 1.05 || ev.DemandMultiplier < 0.95
                    ? _palette.Loss
                    : _palette.Profit;
                var card = MakeCard(evCol);
                var box = new VBoxContainer();
                box.AddThemeConstantOverride("separation", 2);
                var t = MakeWrapLabel($"{ev.Title} ({ev.DaysRemaining:0}d)", 13);
                t.AddThemeColorOverride("font_color", evCol);
                var d = MakeWrapLabel(ev.Description, 12);
                d.AddThemeColorOverride("font_color", _palette.TextMuted);
                box.AddChild(t);
                box.AddChild(d);
                card.AddChild(box);
                _eventsList.AddChild(card);
            }
        }

        foreach (Node ch in _rivalsList.GetChildren()) ch.QueueFree();
        long maxVal = Math.Max(100_000_000, Math.Max(snap.CompanyValuationUsd, snap.Rivals.Max(r => r.ValuationUsd)));
        for (int i = 0; i < snap.Rivals.Count; i++)
        {
            var rv = snap.Rivals[i];
            bool isAlly = snap.AlliedRivalCode == rv.Code;
            Color rCol = _palette.RivalColors[i % _palette.RivalColors.Length];
            Color solid = isAlly ? _palette.Profit : new(rCol.R, rCol.G, rCol.B, 1f);
            var card = MakeCard(solid);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 3);
            var headRow = new HBoxContainer();
            var t = MakeWrapLabel($"{rv.Name} ({rv.HubIcao}) · {rv.RoutePairs.Count} rutas", 13);
            headRow.AddChild(t);
            if (isAlly) headRow.AddChild(MakeBadge("ALIANZA", _palette.Profit));
            box.AddChild(headRow);

            var bar = new MetricBar();
            bar.Configure("Valoración", $"${rv.ValuationUsd / 1_000_000.0:0}M", (float)(rv.ValuationUsd / (double)maxVal), solid, _palette);
            box.AddChild(bar);

            string rvCode = rv.Code;
            if (isAlly)
                box.AddChild(MakeBtn("Cancelar Alianza", () => ShowMsg(_session!.CancelAlliance()), 12));
            else
                box.AddChild(MakeBtn("Alianza Códigos ($8M + $25K/d)", () => ShowMsg(_session!.SignCodeshareAlliance(rvCode)), 12));

            card.AddChild(box);
            _rivalsList.AddChild(card);
        }

        foreach (Node ch in _logList.GetChildren()) ch.QueueFree();
        foreach (var line in snap.Log.TakeLast(10).Reverse())
        {
            var lbl = MakeWrapLabel(line, 12);
            lbl.AddThemeColorOverride("font_color", _palette.TextMuted);
            _logList.AddChild(lbl);
        }
    }

    private PanelContainer MakeBadge(string text, Color color)
    {
        var p = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        p.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(new Color(color.R, color.G, color.B, 0.18f), color, 1, 5, 6, 2));
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", 10);
        l.AddThemeColorOverride("font_color", _palette.IsLight ? color.Darkened(0.18f) : color);
        p.AddChild(l);
        return p;
    }

    private static string CategoryLabel(AircraftCategory cat) => cat switch
    {
        AircraftCategory.Regional => "Regional",
        AircraftCategory.PasilloUnico => "Pasillo único",
        AircraftCategory.DoblePasillo => "Doble pasillo",
        AircraftCategory.Carguero => "Carguero",
        _ => cat.ToString()
    };
}
