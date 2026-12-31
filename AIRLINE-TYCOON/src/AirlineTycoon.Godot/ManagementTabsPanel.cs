using System;
using System.Linq;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public partial class ManagementTabsPanel : PanelContainer
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private AirlineSession? _session;
    private string? _originIcao = "MMMX";
    private string? _destIcao = "KJFK";

    private TabContainer _tabs = null!;
    private Label _routeSelectionLbl = null!;
    private VBoxContainer _routesList = null!;
    private VBoxContainer _fleetList = null!;
    private VBoxContainer _marketList = null!;
    private Label _financeLabel = null!;
    private VBoxContainer _hubsList = null!;
    private Label _worldLabel = null!;
    private Label _feedbackLbl = null!;
    private double _refreshTimer;

    public event Action? StateChanged;
    public event Action? SaveRequested;

    public string? OriginIcao => _originIcao;
    public string? DestIcao => _destIcao;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(360, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 5);
        AddChild(root);

        _feedbackLbl = new Label { Text = "Clic en el mapa para elegir origen y destino.", AutowrapMode = TextServer.AutowrapMode.Word };
        _feedbackLbl.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(_feedbackLbl);

        _tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(_tabs);

        BuildRoutesTab();
        BuildFleetTab();
        BuildFinanceTab();
        BuildHubsTab();
        BuildWorldTab();
    }

    private void BuildRoutesTab()
    {
        var tab = new VBoxContainer { Name = "Rutas" };
        _routeSelectionLbl = new Label { Text = "Origen: MMMX  →  Destino: KJFK", AutowrapMode = TextServer.AutowrapMode.Word };
        tab.AddChild(_routeSelectionLbl);

        var openBtn = new Button { Text = "+ Abrir Ruta" };
        openBtn.Pressed += () =>
        {
            if (_session == null || _originIcao == null || _destIcao == null) return;
            var res = _session.OpenRoute(_originIcao, _destIcao);
            ShowMsg(res);
        };
        tab.AddChild(openBtn);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _routesList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_routesList);
        tab.AddChild(scroll);
        _tabs.AddChild(tab);
    }

    private void BuildFleetTab()
    {
        var tab = new VBoxContainer { Name = "Flota" };
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        var inner = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddChild(new Label { Text = "TU FLOTA" });
        _fleetList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddChild(_fleetList);
        inner.AddChild(new HSeparator());
        inner.AddChild(new Label { Text = "MERCADO DE AERONAVES" });
        _marketList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        inner.AddChild(_marketList);
        scroll.AddChild(inner);
        tab.AddChild(scroll);
        _tabs.AddChild(tab);
    }

    private void BuildFinanceTab()
    {
        var tab = new VBoxContainer { Name = "Finanzas" };
        _financeLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.Word };
        tab.AddChild(_financeLabel);

        var loanBtn = new Button { Text = "Préstamo +$25M" };
        loanBtn.Pressed += () => { if (_session != null) ShowMsg(_session.TakeLoan(25_000_000)); };
        tab.AddChild(loanBtn);

        var payBtn = new Button { Text = "Pagar deuda -$25M" };
        payBtn.Pressed += () => { if (_session != null) ShowMsg(_session.RepayLoan(25_000_000)); };
        tab.AddChild(payBtn);

        var hedgeBtn = new Button { Text = "Cobertura Jet-A1 (60 días · $4.5M)" };
        hedgeBtn.Pressed += () => { if (_session != null) ShowMsg(_session.BuyFuelHedge(60)); };
        tab.AddChild(hedgeBtn);

        var mktBtn = new Button { Text = "Campaña Marketing ($3.5M)" };
        mktBtn.Pressed += () => { if (_session != null) ShowMsg(_session.LaunchMarketingCampaign()); };
        tab.AddChild(mktBtn);

        var saveBtn = new Button { Text = "Guardar Partida (JSON)" };
        saveBtn.Pressed += () => { SaveRequested?.Invoke(); ShowMsg(new ActionResult(true, "Partida guardada localmente.")); };
        tab.AddChild(saveBtn);
        _tabs.AddChild(tab);
    }

    private void BuildHubsTab()
    {
        var tab = new VBoxContainer { Name = "Hubs" };
        var openHubBtn = new Button { Text = "Abrir Hub en destino ($28M)" };
        openHubBtn.Pressed += () => { if (_session != null && _destIcao != null) ShowMsg(_session.OpenHub(_destIcao)); };
        tab.AddChild(openHubBtn);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _hubsList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(_hubsList);
        tab.AddChild(scroll);
        _tabs.AddChild(tab);
    }

    private void BuildWorldTab()
    {
        var tab = new VBoxContainer { Name = "Mundo" };
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _worldLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.Word, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _worldLabel.AddThemeFontSizeOverride("font_size", 11);
        scroll.AddChild(_worldLabel);
        tab.AddChild(scroll);
        _tabs.AddChild(tab);
    }

    public void ApplyPalette(AirlinePalette p)
    {
        _palette = p;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.Surface, p.Border, 1, 6, 7));
    }

    public void SelectAirportFromMap(string icao)
    {
        if (_originIcao == null || _originIcao == icao) _originIcao = icao;
        else if (_destIcao == null || _destIcao != icao) { _originIcao = _destIcao; _destIcao = icao; }
        UpdateSelectionLabel();
    }

    public void BindSession(AirlineSession session)
    {
        _session = session;
        _originIcao = session.Hubs.FirstOrDefault() ?? "MMMX";
        _destIcao = _originIcao == "KJFK" ? "LEMD" : "KJFK";
        UpdateSelectionLabel();
        RefreshLists();
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;
        _refreshTimer += delta;
        if (_refreshTimer >= 0.7)
        {
            _refreshTimer = 0;
            RefreshLists();
        }
    }

    private void UpdateSelectionLabel()
    {
        var o = WorldCatalog.FindAirport(_originIcao);
        var d = WorldCatalog.FindAirport(_destIcao);
        string dist = o != null && d != null ? $" ({WorldCatalog.HaversineKm(o, d):0} km)" : "";
        _routeSelectionLbl.Text = $"Origen: {o?.Iata ?? "--"} ({o?.Icao ?? "--"}) → Destino: {d?.Iata ?? "--"} ({d?.Icao ?? "--"}){dist}";
    }

    private void ShowMsg(ActionResult res)
    {
        _feedbackLbl.Text = res.Message;
        _feedbackLbl.AddThemeColorOverride("font_color", res.Accepted ? _palette.Profit : _palette.Loss);
        RefreshLists();
        StateChanged?.Invoke();
    }

    private void RefreshLists()
    {
        if (_session == null) return;
        var snap = _session.GetSnapshot();

        // Rutas
        foreach (Node ch in _routesList.GetChildren()) ch.QueueFree();
        foreach (var r in snap.Routes)
        {
            var box = new VBoxContainer();
            var lbl = new Label { Text = $"{r.OriginIcao}–{r.DestIcao} ({r.DistanceKm:0}km) · LF {r.LastLoadFactor * 100:0}% · Benef: ${r.DailyProfitUsd:N0}/d" };
            lbl.AddThemeFontSizeOverride("font_size", 11);
            box.AddChild(lbl);
            var btns = new HBoxContainer();
            var freeAc = snap.Fleet.FirstOrDefault(f => !f.AssignedRouteId.HasValue);
            if (freeAc != null)
            {
                int acId = freeAc.Id, rId = r.Id;
                var assignBtn = new Button { Text = $"Asignar {freeAc.Registration}" };
                assignBtn.Pressed += () => ShowMsg(_session.AssignAircraftToRoute(acId, rId));
                btns.AddChild(assignBtn);
            }
            int closeId = r.Id;
            var closeBtn = new Button { Text = "Cerrar" };
            closeBtn.Pressed += () => ShowMsg(_session.CloseRoute(closeId));
            btns.AddChild(closeBtn);
            box.AddChild(btns);
            _routesList.AddChild(box);
        }

        // Flota
        foreach (Node ch in _fleetList.GetChildren()) ch.QueueFree();
        foreach (var ac in snap.Fleet)
        {
            var row = new HBoxContainer();
            string routeTxt = ac.AssignedRouteId.HasValue ? $"R#{ac.AssignedRouteId}" : "LIBRE";
            row.AddChild(new Label { Text = $"{ac.Registration} {ac.ModelCode} ({ac.ConditionPercent:0}%) [{routeTxt}]", SizeFlagsHorizontal = SizeFlags.ExpandFill });
            int id = ac.Id;
            var mBtn = new Button { Text = "Mant." };
            mBtn.Pressed += () => ShowMsg(_session.RunMaintenanceCheck(id));
            row.AddChild(mBtn);
            _fleetList.AddChild(row);
        }

        // Mercado
        if (_marketList.GetChildCount() == 0)
        {
            foreach (var m in WorldCatalog.AircraftModels)
            {
                var row = new VBoxContainer();
                var lbl = new Label { Text = $"{m.Name} · {m.PaxCapacity}pax/{m.CargoTons}t · {m.RangeKm}km" };
                lbl.AddThemeFontSizeOverride("font_size", 11);
                row.AddChild(lbl);
                var btns = new HBoxContainer();
                string code = m.Code;
                var leaseBtn = new Button { Text = $"Lease ${m.MonthlyLeaseUsd / 1000:0}K" };
                leaseBtn.Pressed += () => ShowMsg(_session.AcquireAircraft(code, lease: true));
                var buyBtn = new Button { Text = $"Comprar ${m.PurchasePriceUsd / 1_000_000:0}M" };
                buyBtn.Pressed += () => ShowMsg(_session.AcquireAircraft(code, lease: false));
                btns.AddChild(leaseBtn); btns.AddChild(buyBtn);
                row.AddChild(btns);
                _marketList.AddChild(row);
            }
        }

        // Finanzas
        string hedge = snap.ActiveHedge != null ? $"Cobertura: ${snap.ActiveHedge.LockedPricePerTonUsd:0}/t ({snap.ActiveHedge.DaysRemaining:0}d)" : "Sin cobertura";
        _financeLabel.Text =
            $"Efectivo: ${snap.CashUsd:N0}\n" +
            $"Deuda: ${snap.DebtUsd:N0}\n" +
            $"Valoración: ${snap.CompanyValuationUsd:N0}\n" +
            $"Ingresos/día: ${snap.DailyRevenueUsd:N0}\n" +
            $"Costos/día: ${snap.DailyCostUsd:N0}\n" +
            $"Beneficio/día: ${snap.DailyProfitUsd:N0}\n" +
            $"Reputación: {snap.Reputation:0.0}/100\n" +
            $"Jet-A1: ${snap.EffectiveFuelPriceUsd:0}/ton · {hedge}";

        // Hubs
        foreach (Node ch in _hubsList.GetChildren()) ch.QueueFree();
        foreach (var h in snap.Hubs)
        {
            var apt = WorldCatalog.FindAirport(h);
            _hubsList.AddChild(new Label { Text = $"★ {h} — {apt?.City}, {apt?.Country}" });
        }

        // Mundo (eventos + rivales + log)
        string evTxt = snap.Events.Count == 0
            ? "Sin eventos activos."
            : string.Join("\n", snap.Events.Select(e => $"• {e.Title} ({e.DaysRemaining:0}d): {e.Description}"));
        string rvTxt = string.Join("\n", snap.Rivals.Select(r => $"• {r.Name} ({r.HubIcao}) · {r.RoutePairs.Count} rutas · ${r.ValuationUsd / 1_000_000:0}M"));
        string logTxt = string.Join("\n", snap.Log.TakeLast(8));
        _worldLabel.Text = $"EVENTOS MUNDIALES:\n{evTxt}\n\nRIVALES IA:\n{rvTxt}\n\nREGISTRO:\n{logTxt}";
    }
}
