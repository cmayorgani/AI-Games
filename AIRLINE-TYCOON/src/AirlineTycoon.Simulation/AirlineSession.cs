using System.Text.Json;

namespace AirlineTycoon.Simulation;

public sealed class AirlineSession
{
    public const double SecondsPerDayAt1x = 24.0;
    public const double BaseFuelPricePerTonUsd = 820.0;
    public const long HubOpeningCostUsd = 28_000_000;
    public const long LoanInterestAnnualRate = 8;
    public const long SlotBundleCostUsd = 12_000_000;
    public const int SlotBundleSize = 4;
    public const double AutoMaintenanceThresholdPercent = 75.0;
    public const long CodeshareUpfrontFeeUsd = 8_000_000;
    public const long CodeshareDailyFeeUsd = 25_000;

    private readonly Random _rng;
    private int _seed;
    private int _nextId = 1;

    private string _airlineName;
    private string _airlineCode;
    private BusinessModel _model;
    private AirlineGameMode _mode;
    private ScenarioSpec? _scenario;
    private ScenarioOutcome _outcome = ScenarioOutcome.EnCurso;
    private string _endReason = "";

    private double _elapsedDays;
    private double _dayProgressAccum;
    private double _timeScale = 5.0;
    private bool _paused;

    private long _cashUsd;
    private long _debtUsd;
    private double _reputation = 72.0;
    private double _fuelPricePerTonUsd = BaseFuelPricePerTonUsd;
    private FuelHedgeContract? _activeHedge;
    private double _marketingBoostDays;

    private long _dailyRevenue;
    private long _dailyCost;
    private long _dailyProfit;

    private readonly List<string> _hubs = new();
    private readonly List<FleetAircraft> _fleet = new();
    private readonly List<AirlineRoute> _routes = new();
    private readonly List<RivalAirline> _rivals = new();
    private readonly List<WorldEvent> _events = new();
    private readonly List<string> _log = new();
    private readonly List<AirlineAudioEvent> _audioEvents = new();
    private readonly List<DailyHistoryEntry> _history = new();
    private readonly Dictionary<string, int> _purchasedSlots = new(StringComparer.OrdinalIgnoreCase);
    private ServiceLevel _serviceLevel = ServiceLevel.Estandar;
    private bool _autoMaintenanceEnabled;
    private double _onTimeRatePercent = 96.0;
    private string? _alliedRivalCode;
    private ExpenseBreakdown _lastExpenses = new(0, 0, 0, 0, 0);
    private const int MaxHistoryDays = 180;

    public AirlineSession(
        string airlineName = "Skyline Global",
        string airlineCode = "SK",
        string startHubIcao = "MMMX",
        BusinessModel model = BusinessModel.FullService,
        AirlineGameMode mode = AirlineGameMode.StartupGlobal,
        ScenarioSpec? scenario = null,
        int seed = 2026)
    {
        _seed = seed;
        _rng = new Random(seed);
        _airlineName = string.IsNullOrWhiteSpace(airlineName) ? "Skyline Global" : airlineName.Trim();
        _airlineCode = string.IsNullOrWhiteSpace(airlineCode) ? "SK" : airlineCode.Trim().ToUpperInvariant();
        if (_airlineCode.Length > 3) _airlineCode = _airlineCode[..3];
        _model = model;
        _scenario = scenario;
        _mode = scenario != null ? AirlineGameMode.Escenarios : mode;

        string hub = scenario?.StartHubIcao ?? startHubIcao;
        if (WorldCatalog.FindAirport(hub) == null) hub = "MMMX";
        _hubs.Add(hub.ToUpperInvariant());

        _cashUsd = scenario?.StartCashUsd ?? (_mode == AirlineGameMode.Sandbox ? 900_000_000 : 120_000_000);
        if (scenario != null && scenario.InitialFuelMultiplier > 1.01)
        {
            _fuelPricePerTonUsd = BaseFuelPricePerTonUsd * scenario.InitialFuelMultiplier;
        }

        // Flota inicial: 1 pasillo único en leasing para despegar de inmediato
        string starterModel = _model == BusinessModel.CargaMixta ? "B73F" : "A223";
        _fleet.Add(new FleetAircraft(_nextId++, $"{_airlineCode}-001", starterModel, IsLeased: true, ConditionPercent: 98.0, 0, 0, null, 0.0, true));

        SeedRivals();
        _history.Add(new DailyHistoryEntry(0.0, _cashUsd, 0, 0, 0, CompanyValuationUsd, EffectiveFuelPriceUsd));
        AddLog($"¡Bienvenido a {_airlineName} ({_airlineCode})! Sede inicial: {hub}.");
    }

    public string AirlineName => _airlineName;
    public string AirlineCode => _airlineCode;
    public BusinessModel Model => _model;
    public AirlineGameMode Mode => _mode;
    public ScenarioSpec? Scenario => _scenario;
    public ScenarioOutcome Outcome => _outcome;
    public double ElapsedDays => _elapsedDays;
    public double TimeScale => _timeScale;
    public bool Paused => _paused;
    public long CashUsd => _cashUsd;
    public long DebtUsd => _debtUsd;
    public double Reputation => _reputation;
    public double FuelPricePerTonUsd => _fuelPricePerTonUsd;
    public IReadOnlyList<string> Hubs => _hubs;
    public IReadOnlyList<FleetAircraft> Fleet => _fleet;
    public IReadOnlyList<AirlineRoute> Routes => _routes;
    public IReadOnlyList<RivalAirline> Rivals => _rivals;
    public IReadOnlyList<WorldEvent> Events => _events;
    public ServiceLevel ServiceLevel => _serviceLevel;
    public bool AutoMaintenanceEnabled => _autoMaintenanceEnabled;
    public double OnTimeRatePercent => _onTimeRatePercent;
    public string? AlliedRivalCode => _alliedRivalCode;
    public IReadOnlyDictionary<string, int> PurchasedSlots => _purchasedSlots;

    public DateTime CurrentDate => new DateTime(2026, 1, 1).AddDays((int)Math.Floor(_elapsedDays));
    public int CurrentYear => CurrentDate.Year;
    public int CurrentMonth => CurrentDate.Month;
    public int CurrentDay => CurrentDate.Day;
    public string CurrentSeasonName => GetSeasonName(CurrentMonth);

    public static string GetSeasonName(int month) => month switch
    {
        12 => "Fiestas Decembrinas / Verano S",
        1 or 2 => "Invierno N / Verano S",
        3 or 4 or 5 => "Primavera N / Otoño S",
        6 or 7 or 8 => "Verano N / Invierno S",
        _ => "Otoño N / Primavera S"
    };

    public static double GetSeasonalityMultiplier(WorldAirport o, WorldAirport d, int month)
    {
        static double ForAirport(WorldAirport apt, int m)
        {
            if (m == 12) return 1.22; // Pico festivo global de diciembre
            if (apt.LatDeg >= 0)
            {
                if (m is >= 6 and <= 8) return 1.16; // Verano boreal
                if (m is 1 or 2) return 0.88; // Invierno boreal bajo
                return 1.00;
            }
            else
            {
                if (m is 1 or 2) return 1.15; // Verano austral
                if (m is >= 6 and <= 8) return 0.90; // Invierno austral bajo
                return 1.00;
            }
        }
        return (ForAirport(o, month) + ForAirport(d, month)) * 0.5;
    }

    public static string CabinLabel(CabinConfig cabin) => cabin switch
    {
        CabinConfig.HighDensity => "Alta Densidad",
        CabinConfig.Premium => "Premium",
        CabinConfig.CargoFocus => "Enfoque Carga",
        _ => "Estándar"
    };

    public static string ServiceLevelLabel(ServiceLevel level) => level switch
    {
        ServiceLevel.Basico => "Básico",
        ServiceLevel.Premium => "Premium",
        _ => "Estándar"
    };

    public double EffectiveFuelPriceUsd
    {
        get
        {
            double market = _fuelPricePerTonUsd;
            foreach (var e in _events) market *= e.FuelMultiplier;
            return _activeHedge != null ? Math.Min(market, _activeHedge.LockedPricePerTonUsd) : market;
        }
    }

    public long CompanyValuationUsd
    {
        get
        {
            long assets = 0;
            foreach (var f in _fleet)
            {
                var spec = WorldCatalog.FindModel(f.ModelCode);
                if (spec == null) continue;
                assets += f.IsLeased ? spec.MonthlyLeaseUsd * 6 : (long)(spec.PurchasePriceUsd * (0.65 + (f.ConditionPercent / 300.0)));
            }
            long hubsVal = _hubs.Count * 22_000_000;
            long routeVal = _routes.Where(r => r.Active).Sum(r => Math.Max(0, r.DailyProfitUsd) * 28);
            return Math.Max(0, _cashUsd + assets + hubsVal + routeVal - _debtUsd);
        }
    }

    public void SetPaused(bool paused) => _paused = paused;
    public void SetTimeScale(double scale) => _timeScale = Math.Clamp(scale, 1.0, 60.0);
    public void SetBusinessModel(BusinessModel model) => _model = model;

    public ActionResult SetServiceLevel(ServiceLevel level)
    {
        _serviceLevel = level;
        string msg = $"Nivel de servicio actualizado a {ServiceLevelLabel(level)}.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult SetAutoMaintenance(bool enabled)
    {
        _autoMaintenanceEnabled = enabled;
        string msg = enabled
            ? $"Auto-mantenimiento activado (umbral {AutoMaintenanceThresholdPercent:0}%)."
            : "Auto-mantenimiento desactivado.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult SetAircraftCabin(int aircraftId, CabinConfig cabin)
    {
        int idx = _fleet.FindIndex(f => f.Id == aircraftId);
        if (idx < 0) return new ActionResult(false, "Aeronave no encontrada.");
        var ac = _fleet[idx];
        _fleet[idx] = ac with { Cabin = cabin };
        string msg = $"Cabina de {ac.Registration} configurada a {CabinLabel(cabin)}.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public (int Used, int Total) GetAirportSlots(string icao)
    {
        var apt = WorldCatalog.FindAirport(icao);
        if (apt == null) return (0, 0);
        int ownUsed = _routes.Count(r => string.Equals(r.OriginIcao, apt.Icao, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(r.DestIcao, apt.Icao, StringComparison.OrdinalIgnoreCase));
        int rivalUsed = _rivals.Sum(rv => rv.RoutePairs.Count(pair =>
        {
            var parts = pair.Split('-');
            return parts.Length == 2 && (string.Equals(parts[0], apt.Icao, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(parts[1], apt.Icao, StringComparison.OrdinalIgnoreCase));
        }));
        int bonus = _purchasedSlots.TryGetValue(apt.Icao, out int b) ? b : 0;
        return (ownUsed + rivalUsed, apt.TotalSlots + bonus);
    }

    public ActionResult BuyAirportSlots(string icao)
    {
        var apt = WorldCatalog.FindAirport(icao);
        if (apt == null) return new ActionResult(false, "Aeropuerto inválido.");
        if (_cashUsd < SlotBundleCostUsd)
            return new ActionResult(false, $"Se requieren ${SlotBundleCostUsd:N0} para +{SlotBundleSize} slots en {apt.Iata}.");
        _cashUsd -= SlotBundleCostUsd;
        _purchasedSlots[apt.Icao] = (_purchasedSlots.TryGetValue(apt.Icao, out int cur) ? cur : 0) + SlotBundleSize;
        string msg = $"+{SlotBundleSize} slots comprados en {apt.Iata} ({apt.Icao}) por ${SlotBundleCostUsd:N0}.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public double GetHubConnectivityBonus(string originIcao, string destIcao)
    {
        int bestExtra = 0;
        if (_hubs.Contains(originIcao))
        {
            int count = _routes.Count(r => r.OriginIcao == originIcao || r.DestIcao == originIcao);
            bestExtra = Math.Max(bestExtra, Math.Max(0, count - 1));
        }
        if (_hubs.Contains(destIcao))
        {
            int count = _routes.Count(r => r.OriginIcao == destIcao || r.DestIcao == destIcao);
            bestExtra = Math.Max(bestExtra, Math.Max(0, count - 1));
        }
        return Math.Min(0.24, bestExtra * 0.04);
    }

    public (int RivalCount, double AvgRivalFareUsd, double PlayerSharePercent) GetRouteCompetition(int routeId)
    {
        var r = _routes.FirstOrDefault(x => x.Id == routeId);
        if (r == null) return (0, 0, 100.0);
        string key = PairKey(r.OriginIcao, r.DestIcao);
        var competing = _rivals.Where(rv => rv.RoutePairs.Contains(key)).ToList();
        if (competing.Count == 0) return (0, 0, 100.0);

        double refEcon = Math.Max(65.0, 45.0 + (r.DistanceKm * 0.115));
        double avgRivalFare = competing.Average(rv => Math.Round(refEcon * (1.06 - rv.Aggressiveness * 0.18)));
        int hostileCount = competing.Count(rv => rv.Code != _alliedRivalCode);
        if (hostileCount == 0) return (competing.Count, Math.Round(avgRivalFare), 100.0);

        double priceAdvantage = Math.Clamp(avgRivalFare / Math.Max(25.0, r.EconomyPriceUsd), 0.5, 1.6);
        double repBonus = 0.85 + (_reputation / 250.0);
        double alliedBoost = competing.Any(rv => rv.Code == _alliedRivalCode) ? 1.15 : 1.0;

        double playerWeight = priceAdvantage * repBonus * alliedBoost;
        double rivalWeight = hostileCount * 0.95;
        double share = Math.Clamp((playerWeight / (playerWeight + rivalWeight)) * 100.0, 10.0, 95.0);
        return (competing.Count, Math.Round(avgRivalFare), Math.Round(share, 1));
    }

    public ActionResult SignCodeshareAlliance(string rivalCode)
    {
        var rival = _rivals.FirstOrDefault(r => string.Equals(r.Code, rivalCode, StringComparison.OrdinalIgnoreCase));
        if (rival == null) return new ActionResult(false, "Aerolínea rival no encontrada.");
        if (_alliedRivalCode == rival.Code) return new ActionResult(false, $"Ya tienes alianza con {rival.Name}.");
        if (_cashUsd < CodeshareUpfrontFeeUsd)
            return new ActionResult(false, $"Se requieren ${CodeshareUpfrontFeeUsd:N0} para firmar alianza.");

        _cashUsd -= CodeshareUpfrontFeeUsd;
        _alliedRivalCode = rival.Code;
        _reputation = Math.Min(100.0, _reputation + 2.0);
        string msg = $"Alianza de códigos compartidos con {rival.Name} (${CodeshareUpfrontFeeUsd:N0} + ${CodeshareDailyFeeUsd:N0}/día).";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult CancelAlliance()
    {
        if (_alliedRivalCode == null) return new ActionResult(false, "No hay alianza activa.");
        string prev = _alliedRivalCode;
        _alliedRivalCode = null;
        string msg = $"Alianza con {prev} cancelada.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult OptimizeRoutePricing(int routeId)
    {
        int idx = _routes.FindIndex(r => r.Id == routeId);
        if (idx < 0) return new ActionResult(false, "Ruta no encontrada.");
        var r = _routes[idx];
        var o = WorldCatalog.FindAirport(r.OriginIcao);
        var d = WorldCatalog.FindAirport(r.DestIcao);
        if (o == null || d == null) return new ActionResult(false, "Aeropuertos inválidos.");

        double refEcon = Math.Max(65.0, 45.0 + (r.DistanceKm * 0.115));
        double demandIdx = (o.PaxDemandIndex + d.PaxDemandIndex) * 0.5;
        double season = GetSeasonalityMultiplier(o, d, CurrentMonth);
        double hubBonus = 1.0 + GetHubConnectivityBonus(r.OriginIcao, r.DestIcao);
        var (rivalCount, avgRivalFare, _) = GetRouteCompetition(r.Id);

        double modelFactor = _model switch
        {
            BusinessModel.LowCost => 0.88,
            BusinessModel.FullService => 1.08,
            _ => 1.00
        };
        double serviceFactor = _serviceLevel switch
        {
            ServiceLevel.Basico => 0.93,
            ServiceLevel.Premium => 1.10,
            _ => 1.00
        };
        double demandFactor = Math.Clamp(0.88 + (demandIdx * 0.08), 0.90, 1.16);
        double optEcon = refEcon * modelFactor * serviceFactor * demandFactor * Math.Clamp(season, 0.90, 1.18) * Math.Clamp(hubBonus, 1.0, 1.12);

        if (rivalCount > 0 && avgRivalFare > 0)
        {
            string key = PairKey(r.OriginIcao, r.DestIcao);
            bool alliedOnly = _rivals.Where(rv => rv.RoutePairs.Contains(key)).All(rv => rv.Code == _alliedRivalCode);
            if (!alliedOnly)
                optEcon = (optEcon * 0.65) + (avgRivalFare * 0.96 * 0.35);
        }

        optEcon = Math.Round(Math.Max(35.0, optEcon));
        double bizMult = _serviceLevel == ServiceLevel.Premium ? 3.05 : _serviceLevel == ServiceLevel.Basico ? 2.45 : 2.80;
        double optBiz = Math.Round(Math.Max(95.0, optEcon * bizMult));
        double cargoDemand = (o.CargoDemandIndex + d.CargoDemandIndex) * 0.5;
        double refCargo = Math.Max(80.0, r.DistanceKm * 0.45);
        double optCargo = Math.Round(Math.Max(40.0, refCargo * Math.Clamp(0.85 + cargoDemand * 0.12, 0.90, 1.25)));

        _routes[idx] = r with
        {
            EconomyPriceUsd = optEcon,
            BusinessPriceUsd = optBiz,
            CargoRatePerTonUsd = optCargo
        };
        string msg = $"Tarifa óptima en {o.Iata}–{d.Iata}: Eco ${optEcon:0} · Biz ${optBiz:0} · Carga ${optCargo:0}/t.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult OptimizeAllRoutesPricing()
    {
        if (_routes.Count == 0) return new ActionResult(false, "No hay rutas abiertas.");
        foreach (var r in _routes.ToList())
        {
            OptimizeRoutePricing(r.Id);
        }
        string msg = $"Tarifas optimizadas en {_routes.Count} ruta(s).";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult AcquireAircraft(string modelCode, bool lease)
    {
        var spec = WorldCatalog.FindModel(modelCode);
        if (spec == null) return new ActionResult(false, $"Modelo '{modelCode}' no encontrado.");

        long cost = lease ? spec.MonthlyLeaseUsd * 2 : spec.PurchasePriceUsd;
        if (_cashUsd < cost)
        {
            return new ActionResult(false, $"Fondos insuficientes (requiere ${cost:N0}, disponible ${_cashUsd:N0}).");
        }

        _cashUsd -= cost;
        int id = _nextId++;
        string reg = $"{_airlineCode}-{_fleet.Count + 1:000}";
        _fleet.Add(new FleetAircraft(id, reg, spec.Code, lease, 100.0, 0, 0, null, 0.0, true));
        EmitAudio(AirlineAudioEvent.AircraftBought);
        string msg = $"{(lease ? "Leasing" : "Compra")}: {spec.Name} ({reg}) por ${cost:N0}.";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult SellOrReturnAircraft(int aircraftId)
    {
        int idx = _fleet.FindIndex(f => f.Id == aircraftId);
        if (idx < 0) return new ActionResult(false, "Aeronave no encontrada.");
        var ac = _fleet[idx];
        var spec = WorldCatalog.FindModel(ac.ModelCode);
        if (spec != null && !ac.IsLeased)
        {
            long sale = (long)(spec.PurchasePriceUsd * 0.65 * (ac.ConditionPercent / 100.0));
            _cashUsd += sale;
            AddLog($"Venta de {ac.Registration} ({spec.Code}) por ${sale:N0}.");
        }
        else
        {
            AddLog($"Devolución de leasing {ac.Registration}.");
        }
        _fleet.RemoveAt(idx);
        return new ActionResult(true, "Operación completada.");
    }

    public ActionResult RunMaintenanceCheck(int aircraftId)
    {
        int idx = _fleet.FindIndex(f => f.Id == aircraftId);
        if (idx < 0) return new ActionResult(false, "Aeronave no encontrada.");
        var ac = _fleet[idx];
        var spec = WorldCatalog.FindModel(ac.ModelCode);
        long cost = (long)((spec?.MaintenanceMonthlyUsd ?? 100_000) * 1.2);
        if (_cashUsd < cost) return new ActionResult(false, $"Fondos insuficientes para mantenimiento (${cost:N0}).");
        _cashUsd -= cost;
        _fleet[idx] = ac with { ConditionPercent = 100.0, HoursSinceCheckA = 0, HoursSinceCheckC = 0 };
        AddLog($"Mantenimiento Check completado en {ac.Registration} (${cost:N0}).");
        return new ActionResult(true, $"{ac.Registration} al 100%.");
    }

    public ActionResult OpenHub(string icao)
    {
        var apt = WorldCatalog.FindAirport(icao);
        if (apt == null) return new ActionResult(false, "Aeropuerto inválido.");
        if (_hubs.Contains(apt.Icao)) return new ActionResult(false, $"{apt.Icao} ya es uno de tus hubs.");
        if (_cashUsd < HubOpeningCostUsd) return new ActionResult(false, $"Se requieren ${HubOpeningCostUsd:N0} para abrir hub.");
        _cashUsd -= HubOpeningCostUsd;
        _hubs.Add(apt.Icao);
        _reputation = Math.Min(100.0, _reputation + 2.5);
        AddLog($"Nuevo hub inaugurado en {apt.City} ({apt.Icao}) por ${HubOpeningCostUsd:N0}.");
        return new ActionResult(true, $"Hub {apt.Icao} abierto.");
    }

    public ActionResult OpenRoute(string originIcao, string destIcao, double economyPrice = 0, double businessPrice = 0, double cargoRate = 0)
    {
        var o = WorldCatalog.FindAirport(originIcao);
        var d = WorldCatalog.FindAirport(destIcao);
        if (o == null || d == null) return new ActionResult(false, "Aeropuerto de origen o destino inválido.");
        if (o.Icao == d.Icao) return new ActionResult(false, "El origen y destino no pueden ser iguales.");
        if (_routes.Any(r => (r.OriginIcao == o.Icao && r.DestIcao == d.Icao) || (r.OriginIcao == d.Icao && r.DestIcao == o.Icao)))
        {
            return new ActionResult(false, $"La ruta {o.Icao}–{d.Icao} ya existe.");
        }
        var oSlots = GetAirportSlots(o.Icao);
        if (oSlots.Used >= oSlots.Total)
        {
            return new ActionResult(false, $"Sin slots disponibles en {o.Iata} ({oSlots.Used}/{oSlots.Total}). Compra +4 slots.");
        }
        var dSlots = GetAirportSlots(d.Icao);
        if (dSlots.Used >= dSlots.Total)
        {
            return new ActionResult(false, $"Sin slots disponibles en {d.Iata} ({dSlots.Used}/{dSlots.Total}). Compra +4 slots.");
        }

        double distKm = WorldCatalog.HaversineKm(o, d);
        double refEcon = Math.Max(65.0, 45.0 + (distKm * 0.115));
        double refBiz = refEcon * 2.8;
        double refCargo = Math.Max(80.0, distKm * 0.45);

        var route = new AirlineRoute(
            Id: _nextId++,
            OriginIcao: o.Icao,
            DestIcao: d.Icao,
            DistanceKm: distKm,
            EconomyPriceUsd: economyPrice > 0 ? economyPrice : Math.Round(refEcon),
            BusinessPriceUsd: businessPrice > 0 ? businessPrice : Math.Round(refBiz),
            CargoRatePerTonUsd: cargoRate > 0 ? cargoRate : Math.Round(refCargo),
            LastLoadFactor: 0.72,
            DailyRevenueUsd: 0,
            DailyCostUsd: 0,
            DailyProfitUsd: 0,
            Active: true);

        _routes.Add(route);
        EmitAudio(AirlineAudioEvent.RouteOpened);
        string msg = $"Ruta abierta: {o.Iata}–{d.Iata} ({distKm:0} km).";
        AddLog(msg);
        return new ActionResult(true, msg);
    }

    public ActionResult CloseRoute(int routeId)
    {
        int idx = _routes.FindIndex(r => r.Id == routeId);
        if (idx < 0) return new ActionResult(false, "Ruta no encontrada.");
        for (int i = 0; i < _fleet.Count; i++)
        {
            if (_fleet[i].AssignedRouteId == routeId)
                _fleet[i] = _fleet[i] with { AssignedRouteId = null, FlightProgress = 0.0 };
        }
        _routes.RemoveAt(idx);
        return new ActionResult(true, "Ruta cerrada.");
    }

    public ActionResult UpdateRoutePricing(int routeId, double economyPrice, double businessPrice, double cargoRate)
    {
        int idx = _routes.FindIndex(r => r.Id == routeId);
        if (idx < 0) return new ActionResult(false, "Ruta no encontrada.");
        _routes[idx] = _routes[idx] with
        {
            EconomyPriceUsd = Math.Max(25.0, economyPrice),
            BusinessPriceUsd = Math.Max(80.0, businessPrice),
            CargoRatePerTonUsd = Math.Max(20.0, cargoRate)
        };
        return new ActionResult(true, "Tarifas actualizadas.");
    }

    public ActionResult AssignAircraftToRoute(int aircraftId, int routeId)
    {
        int aIdx = _fleet.FindIndex(f => f.Id == aircraftId);
        var route = _routes.FirstOrDefault(r => r.Id == routeId);
        if (aIdx < 0 || route == null) return new ActionResult(false, "Aeronave o ruta no encontrada.");

        var ac = _fleet[aIdx];
        var spec = WorldCatalog.FindModel(ac.ModelCode);
        var o = WorldCatalog.FindAirport(route.OriginIcao);
        var d = WorldCatalog.FindAirport(route.DestIcao);
        if (spec == null || o == null || d == null) return new ActionResult(false, "Datos inválidos.");

        if (route.DistanceKm > spec.RangeKm)
        {
            return new ActionResult(false, $"{spec.Name} excede alcance ({route.DistanceKm:0} km > {spec.RangeKm} km).");
        }
        if (o.RunwayMeters < spec.MinRunwayMeters || d.RunwayMeters < spec.MinRunwayMeters)
        {
            return new ActionResult(false, $"Pista insuficiente para {spec.Name} (req. {spec.MinRunwayMeters} m).");
        }

        _fleet[aIdx] = ac with { AssignedRouteId = route.Id, FlightProgress = 0.0, Outbound = true };
        AddLog($"{ac.Registration} ({spec.Code}) asignado a {o.Iata}–{d.Iata}.");
        return new ActionResult(true, "Aeronave asignada.");
    }

    public ActionResult TakeLoan(long amountUsd)
    {
        if (amountUsd <= 0 || amountUsd > 200_000_000) return new ActionResult(false, "Monto de préstamo inválido.");
        if (_debtUsd + amountUsd > 500_000_000) return new ActionResult(false, "Límite de crédito excedido ($500M).");
        _cashUsd += amountUsd;
        _debtUsd += amountUsd;
        AddLog($"Préstamo bancario aprobado: +${amountUsd:N0} (deuda total: ${_debtUsd:N0}).");
        return new ActionResult(true, $"Préstamo +${amountUsd:N0}");
    }

    public ActionResult RepayLoan(long amountUsd)
    {
        long pay = Math.Min(amountUsd, Math.Min(_debtUsd, _cashUsd));
        if (pay <= 0) return new ActionResult(false, "No hay deuda o fondos disponibles.");
        _cashUsd -= pay;
        _debtUsd -= pay;
        AddLog($"Amortización de deuda: -${pay:N0} (deuda restante: ${_debtUsd:N0}).");
        return new ActionResult(true, $"Pagado ${pay:N0}");
    }

    public ActionResult BuyFuelHedge(double days = 60.0)
    {
        long fee = 4_500_000;
        if (_cashUsd < fee) return new ActionResult(false, $"Se requieren ${fee:N0} para cobertura Jet-A1.");
        _cashUsd -= fee;
        _activeHedge = new FuelHedgeContract(Math.Round(_fuelPricePerTonUsd * 1.02), days);
        AddLog($"Cobertura Jet-A1 contratada a ${_activeHedge.LockedPricePerTonUsd:0}/ton por {days:0} días.");
        return new ActionResult(true, "Cobertura activa.");
    }

    public ActionResult LaunchMarketingCampaign()
    {
        long cost = 3_500_000;
        if (_cashUsd < cost) return new ActionResult(false, $"Se requieren ${cost:N0} para campaña.");
        _cashUsd -= cost;
        _marketingBoostDays = Math.Min(60.0, _marketingBoostDays + 30.0);
        _reputation = Math.Min(100.0, _reputation + 4.0);
        AddLog("Campaña global de marketing iniciada (+Demanda y +Reputación).");
        return new ActionResult(true, "Campaña activa.");
    }

    public void Update(double realSeconds)
    {
        if (_paused || _outcome != ScenarioOutcome.EnCurso || realSeconds <= 0.0) return;
        double daysDelta = (Math.Min(realSeconds, 0.25) * _timeScale) / SecondsPerDayAt1x;
        AdvanceDays(daysDelta);
    }

    public void AdvanceDays(double days)
    {
        if (days <= 0.0 || _outcome != ScenarioOutcome.EnCurso) return;
        _elapsedDays += days;
        _dayProgressAccum += days;

        // Mover aviones visualmente sobre las rutas
        for (int i = 0; i < _fleet.Count; i++)
        {
            var f = _fleet[i];
            if (!f.AssignedRouteId.HasValue) continue;
            var r = _routes.FirstOrDefault(x => x.Id == f.AssignedRouteId.Value);
            var spec = WorldCatalog.FindModel(f.ModelCode);
            if (r == null || spec == null) continue;
            double flightDays = Math.Max(0.08, (r.DistanceKm / spec.CruiseKmh) / 24.0);
            double nextProg = f.FlightProgress + (days / flightDays);
            bool outbound = f.Outbound;
            while (nextProg >= 1.0)
            {
                nextProg -= 1.0;
                outbound = !outbound;
            }
            _fleet[i] = f with { FlightProgress = nextProg, Outbound = outbound };
        }

        // Procesar ticks económicos diarios completos
        while (_dayProgressAccum >= 1.0)
        {
            _dayProgressAccum -= 1.0;
            ProcessDailyTick();
            if (_outcome != ScenarioOutcome.EnCurso) break;
        }
    }

    private void ProcessDailyTick()
    {
        // Fluctuar precio de combustible
        _fuelPricePerTonUsd = Math.Clamp(_fuelPricePerTonUsd + ((_rng.NextDouble() - 0.49) * 32.0), 520.0, 1750.0);
        if (_activeHedge != null)
        {
            double rem = _activeHedge.DaysRemaining - 1.0;
            _activeHedge = rem > 0 ? _activeHedge with { DaysRemaining = rem } : null;
        }
        if (_marketingBoostDays > 0) _marketingBoostDays = Math.Max(0.0, _marketingBoostDays - 1.0);

        // Actualizar eventos mundiales
        for (int i = _events.Count - 1; i >= 0; i--)
        {
            var e = _events[i];
            if (e.DaysRemaining - 1.0 <= 0) _events.RemoveAt(i);
            else _events[i] = e with { DaysRemaining = e.DaysRemaining - 1.0 };
        }
        if (_rng.NextDouble() < 0.045 && _events.Count < 2)
        {
            SpawnWorldEvent();
        }

        // Calcular ingresos y costos por ruta
        long totalRev = 0;
        long totalCost = 0;
        long expFuel = 0;
        long expOps = 0;
        int incidentsToday = 0;
        double fuelTonPrice = EffectiveFuelPriceUsd;
        int currentMonth = CurrentMonth;

        double serviceCostPerPax = _serviceLevel switch
        {
            ServiceLevel.Basico => _model == BusinessModel.LowCost ? 2.0 : 4.0,
            ServiceLevel.Premium => 34.0,
            _ => 14.0
        };
        double serviceBizMult = _serviceLevel switch
        {
            ServiceLevel.Basico => 0.70,
            ServiceLevel.Premium => 1.28,
            _ => 1.00
        };
        double serviceEconMult = (_model, _serviceLevel) switch
        {
            (BusinessModel.LowCost, ServiceLevel.Basico) => 1.06,
            (BusinessModel.FullService, ServiceLevel.Premium) => 1.06,
            (BusinessModel.FullService, ServiceLevel.Basico) => 0.94,
            _ => 1.00
        };

        for (int ri = 0; ri < _routes.Count; ri++)
        {
            var r = _routes[ri];
            var o = WorldCatalog.FindAirport(r.OriginIcao);
            var d = WorldCatalog.FindAirport(r.DestIcao);
            if (o == null || d == null) continue;

            var assigned = _fleet.Where(f => f.AssignedRouteId == r.Id).ToArray();
            if (assigned.Length == 0)
            {
                _routes[ri] = r with { DailyRevenueUsd = 0, DailyCostUsd = 0, DailyProfitUsd = 0, LastLoadFactor = 0.0 };
                continue;
            }

            bool closed = _events.Any(e => e.ClosedAirportIcao == o.Icao || e.ClosedAirportIcao == d.Icao);
            if (closed)
            {
                _routes[ri] = r with { DailyRevenueUsd = 0, DailyCostUsd = 0, DailyProfitUsd = 0, LastLoadFactor = 0.0 };
                continue;
            }

            double evDemand = 1.0;
            double evCargoMult = 1.0;
            foreach (var e in _events)
            {
                if (!e.AffectedRegion.HasValue || e.AffectedRegion == o.Region || e.AffectedRegion == d.Region)
                {
                    evDemand *= e.DemandMultiplier;
                    if (e.Title.Contains("Carga", StringComparison.OrdinalIgnoreCase)) evCargoMult *= 1.30;
                }
            }

            double seasonMult = GetSeasonalityMultiplier(o, d, currentMonth);
            double hubBonus = 1.0 + GetHubConnectivityBonus(r.OriginIcao, r.DestIcao);

            string pairKey = PairKey(r.OriginIcao, r.DestIcao);
            var competingRivals = _rivals.Where(rv => rv.RoutePairs.Contains(pairKey)).ToList();
            bool hasHostileRival = competingRivals.Any(rv => rv.Code != _alliedRivalCode);
            bool hasAlliedBenefit = _alliedRivalCode != null && (
                competingRivals.Any(rv => rv.Code == _alliedRivalCode) ||
                _rivals.Any(rv => rv.Code == _alliedRivalCode && (r.OriginIcao == rv.HubIcao || r.DestIcao == rv.HubIcao || _hubs.Contains(rv.HubIcao))));
            double rivalFactor = hasHostileRival ? 0.86 : 1.0;
            double allyFeeder = hasAlliedBenefit ? 1.12 : 1.0;

            double refEcon = Math.Max(65.0, 45.0 + (r.DistanceKm * 0.115));
            double priceRatio = r.EconomyPriceUsd / refEcon;
            double elasticity = Math.Clamp(1.35 - (priceRatio - 0.85) * 0.9, 0.18, 1.0);
            double modelBonus = _model == BusinessModel.LowCost ? 1.10 : _model == BusinessModel.FullService ? 1.04 : 0.96;
            double mktBonus = _marketingBoostDays > 0 ? 1.14 : 1.0;
            double repFactor = 0.72 + (_reputation / 250.0);
            double baseDemand = ((o.PaxDemandIndex + d.PaxDemandIndex) * 0.5) * evDemand * seasonMult * modelBonus * serviceEconMult * mktBonus * repFactor * hubBonus * allyFeeder;
            double loadFactor = Math.Clamp(elasticity * baseDemand * rivalFactor * 0.72, 0.18, 0.98);

            long routeRev = 0;
            long routeCost = 0;
            foreach (var ac in assigned)
            {
                var spec = WorldCatalog.FindModel(ac.ModelCode);
                if (spec == null) continue;
                double flightsPerDay = Math.Clamp(14.0 / Math.Max(1.0, (r.DistanceKm / spec.CruiseKmh) + 1.1), 0.5, 6.0);
                double bizRatio = (o.BusinessRatio + d.BusinessRatio) * 0.5;
                if (_model == BusinessModel.LowCost) bizRatio *= 0.4;

                var (paxMult, bizCfgMult, cargoCfgMult) = ac.Cabin switch
                {
                    CabinConfig.HighDensity => (1.15, 0.55, 0.85),
                    CabinConfig.Premium => (0.88, 1.65, 0.90),
                    CabinConfig.CargoFocus => (0.65, 0.45, spec.Category == AircraftCategory.Carguero ? 1.25 : 1.95),
                    _ => (1.0, 1.0, 1.0)
                };

                double effBizRatio = Math.Clamp(bizRatio * bizCfgMult, 0.02, 0.65);
                double effPaxCap = spec.PaxCapacity * paxMult;
                double econPax = effPaxCap * (1.0 - effBizRatio) * loadFactor;
                double bizPax = effPaxCap * effBizRatio * Math.Clamp(loadFactor * 0.92 * serviceBizMult, 0.08, 0.98);
                double cargoTons = spec.CargoTons * cargoCfgMult * Math.Clamp((o.CargoDemandIndex + d.CargoDemandIndex) * 0.42 * evDemand * evCargoMult, 0.25, 0.98);

                long revFlight = (long)((econPax * r.EconomyPriceUsd) + (bizPax * r.BusinessPriceUsd) + (cargoTons * r.CargoRatePerTonUsd));

                // Incidencia técnica por baja condición (< 60%)
                if (ac.ConditionPercent < 60.0)
                {
                    double incidentChance = Math.Clamp((60.0 - ac.ConditionPercent) / 50.0, 0.12, 0.85);
                    if (_rng.NextDouble() < incidentChance)
                    {
                        revFlight = (long)(revFlight * 0.72);
                        _onTimeRatePercent = Math.Max(45.0, _onTimeRatePercent - 2.4);
                        _reputation = Math.Max(20.0, _reputation - 0.8);
                        incidentsToday++;
                        AddLog($"INCIDENCIA: Retraso técnico en {ac.Registration} ({o.Iata}–{d.Iata}, cond. {ac.ConditionPercent:0}%).");
                    }
                }

                double fuelKg = spec.FuelKgPerKm * r.DistanceKm;
                long fuelCost = (long)((fuelKg / 1000.0) * fuelTonPrice);
                long landing = o.LandingFeeUsd + d.LandingFeeUsd;
                long crew = (long)(450 + r.DistanceKm * 0.65);
                long svcCost = (long)((econPax + bizPax) * serviceCostPerPax);

                routeRev += (long)(revFlight * flightsPerDay);
                routeCost += (long)((fuelCost + landing + crew + svcCost) * flightsPerDay);
                expFuel += (long)(fuelCost * flightsPerDay);
                expOps += (long)((landing + crew + svcCost) * flightsPerDay);

                // Desgaste diario
                int fi = _fleet.FindIndex(x => x.Id == ac.Id);
                if (fi >= 0)
                {
                    double nextCond = Math.Max(20.0, ac.ConditionPercent - (0.35 + flightsPerDay * 0.12));
                    _fleet[fi] = _fleet[fi] with { ConditionPercent = nextCond, HoursSinceCheckA = ac.HoursSinceCheckA + (int)(flightsPerDay * 2) };
                }
            }

            _routes[ri] = r with
            {
                LastLoadFactor = loadFactor,
                DailyRevenueUsd = routeRev,
                DailyCostUsd = routeCost,
                DailyProfitUsd = routeRev - routeCost
            };
            totalRev += routeRev;
            totalCost += routeCost;
        }

        // Auto-mantenimiento (< 75%) si está habilitado
        if (_autoMaintenanceEnabled)
        {
            for (int i = 0; i < _fleet.Count; i++)
            {
                var ac = _fleet[i];
                if (ac.ConditionPercent < AutoMaintenanceThresholdPercent)
                {
                    var spec = WorldCatalog.FindModel(ac.ModelCode);
                    long mCost = (long)((spec?.MaintenanceMonthlyUsd ?? 100_000) * 1.2);
                    if (_cashUsd >= mCost)
                    {
                        RunMaintenanceCheck(ac.Id);
                    }
                }
            }
        }

        // Costos fijos diarios (leasing, mantenimiento, intereses bancarios, alianza codeshare)
        long expLease = 0;
        long expMaint = 0;
        foreach (var ac in _fleet)
        {
            var spec = WorldCatalog.FindModel(ac.ModelCode);
            if (spec == null) continue;
            if (ac.IsLeased) expLease += spec.MonthlyLeaseUsd / 30;
            expMaint += spec.MaintenanceMonthlyUsd / 30;
        }
        long interestDaily = (long)((_debtUsd * (LoanInterestAnnualRate / 100.0)) / 365.0);
        long allianceFee = _alliedRivalCode != null ? CodeshareDailyFeeUsd : 0;
        expOps += allianceFee;
        totalCost += expLease + expMaint + interestDaily + allianceFee;

        _lastExpenses = new ExpenseBreakdown(expFuel, expOps, expLease, expMaint, interestDaily);
        _dailyRevenue = totalRev;
        _dailyCost = totalCost;
        _dailyProfit = totalRev - totalCost;
        _cashUsd += _dailyProfit;

        _history.Add(new DailyHistoryEntry(
            Math.Round(_elapsedDays, 2),
            _cashUsd,
            _dailyRevenue,
            _dailyCost,
            _dailyProfit,
            CompanyValuationUsd,
            EffectiveFuelPriceUsd));
        if (_history.Count > MaxHistoryDays) _history.RemoveAt(0);

        // Impacto de mantenimiento, puntualidad y nivel de servicio en reputación
        double avgCond = _fleet.Count > 0 ? _fleet.Average(f => f.ConditionPercent) : 100.0;
        if (incidentsToday == 0 && avgCond >= 75.0)
        {
            _onTimeRatePercent = Math.Min(99.2, _onTimeRatePercent + 0.35);
        }
        if (avgCond < 65.0) _reputation = Math.Max(20.0, _reputation - 0.6);
        else if (avgCond > 85.0 && _dailyProfit > 0) _reputation = Math.Min(100.0, _reputation + 0.15);

        double svcRepDrift = _serviceLevel switch
        {
            ServiceLevel.Basico => _model == BusinessModel.LowCost ? 0.05 : -0.12,
            ServiceLevel.Premium => _model == BusinessModel.FullService ? 0.25 : 0.14,
            _ => 0.02
        };
        _reputation = Math.Clamp(_reputation + svcRepDrift, 20.0, 100.0);

        // Expansión periódica de rivales IA
        if ((int)_elapsedDays % 10 == 0)
        {
            UpdateRivals();
        }

        EvaluateOutcome();
    }

    private void SpawnWorldEvent()
    {
        var regions = Enum.GetValues<WorldRegion>();
        WorldRegion randRegion = regions[_rng.Next(regions.Length)];
        WorldAirport randApt = WorldCatalog.Airports[_rng.Next(WorldCatalog.Airports.Count)];
        string[] monsoonApts = { "VTBS", "RPLL", "VIDP", "WMKK" };
        string monsoonIcao = monsoonApts[_rng.Next(monsoonApts.Length)];

        int roll = _rng.Next(13);
        WorldEvent ev = roll switch
        {
            0 => new WorldEvent(_nextId++, "Pico Petrolero", "El Jet-A1 sube +35% temporalmente por tensiones energéticas.", null, 1.35, 1.0, null, 18),
            1 => new WorldEvent(_nextId++, "Desplome Petrolero", "Caída del crudo: el Jet-A1 baja −26%.", null, 0.74, 1.0, null, 20),
            2 => new WorldEvent(_nextId++, "Temporada Alta Global", "Auge turístico internacional (+25% demanda mundial).", null, 1.0, 1.25, null, 20),
            3 => new WorldEvent(_nextId++, "Mundial / JJ. OO.", $"Gran evento deportivo en {randRegion}: +38% demanda regional.", randRegion, 1.0, 1.38, null, 24),
            4 => new WorldEvent(_nextId++, "Huelga Regional ATC", $"Paro de controladores en {randRegion}: −22% demanda regional.", randRegion, 1.0, 0.78, null, 8),
            5 => new WorldEvent(_nextId++, "Erupción Volcánica", $"Ceniza volcánica cierra {randApt.City} ({randApt.Iata}) temporalmente.", randApt.Region, 1.0, 0.94, randApt.Icao, 4),
            6 => new WorldEvent(_nextId++, "Auge E-Commerce Carga", "Fuerte subida en envíos express globales (+30% carga).", null, 1.0, 1.12, null, 18),
            7 => new WorldEvent(_nextId++, "Recesión Ejecutiva", "Recorte de viajes corporativos en Europa (−20% demanda).", WorldRegion.Europa, 1.0, 0.80, null, 16),
            8 => new WorldEvent(_nextId++, "Subsidio Aviación Verde", "Incentivos fiscales reducen costos de combustible (−15%).", null, 0.85, 1.06, null, 22),
            9 => new WorldEvent(_nextId++, "Devaluación Monetaria", "Volatilidad cambiaria frena turismo en América Latina.", WorldRegion.AmericaLatina, 1.08, 0.84, null, 15),
            10 => new WorldEvent(_nextId++, "Cumbre Tecnológica Global", "Feria internacional impulsa Asia-Pacífico (+26% demanda).", WorldRegion.AsiaPacifico, 1.0, 1.26, null, 14),
            11 => new WorldEvent(_nextId++, "Monzón Severo", $"Lluvias extremas cierran {monsoonIcao} y frenan vuelos en Asia.", WorldRegion.AsiaPacifico, 1.0, 0.82, monsoonIcao, 5),
            _ => new WorldEvent(_nextId++, "Cierre por Tormenta", "Cierre temporal de EGLL por clima extremo.", WorldRegion.Europa, 1.0, 1.0, "EGLL", 3)
        };
        _events.Add(ev);
        EmitAudio(AirlineAudioEvent.EventAlert);
        AddLog($"EVENTO MUNDIAL: {ev.Title} — {ev.Description}");
    }

    private void UpdateRivals()
    {
        for (int i = 0; i < _rivals.Count; i++)
        {
            var rv = _rivals[i];
            if (_rng.NextDouble() < rv.Aggressiveness * 0.4 && rv.RoutePairs.Count < 16)
            {
                var other = WorldCatalog.Airports[_rng.Next(WorldCatalog.Airports.Count)];
                string key = PairKey(rv.HubIcao, other.Icao);
                if (other.Icao != rv.HubIcao && !rv.RoutePairs.Contains(key))
                {
                    rv.RoutePairs.Add(key);
                }
            }
            _rivals[i] = rv with { ValuationUsd = rv.ValuationUsd + _rng.Next(500_000, 3_000_000) };
        }
    }

    private void EvaluateOutcome()
    {
        if (_cashUsd < -35_000_000 && _debtUsd >= 450_000_000)
        {
            _outcome = ScenarioOutcome.Derrota;
            _endReason = "Quiebra financiera por insolvencia prolongada.";
            EmitAudio(AirlineAudioEvent.ScenarioLost);
            return;
        }
        if (_scenario == null) return;

        bool valOk = CompanyValuationUsd >= _scenario.TargetValuationUsd;
        bool profOk = _dailyProfit >= _scenario.TargetDailyProfitUsd;
        bool routesOk = _routes.Count >= _scenario.TargetRoutes;
        int cargoCount = _fleet.Count(f => WorldCatalog.FindModel(f.ModelCode)?.Category == AircraftCategory.Carguero);
        bool cargoOk = cargoCount >= _scenario.TargetCargoPlanes;

        if (valOk && profOk && routesOk && cargoOk)
        {
            _outcome = ScenarioOutcome.Victoria;
            _endReason = $"Escenario completado: {_scenario.Title}";
            EmitAudio(AirlineAudioEvent.ScenarioWon);
        }
        else if (_elapsedDays >= _scenario.MaxDays)
        {
            _outcome = ScenarioOutcome.Derrota;
            _endReason = $"Plazo agotado ({_scenario.MaxDays:0} días).";
            EmitAudio(AirlineAudioEvent.ScenarioLost);
        }
    }

    public string ExportSaveJson()
    {
        var data = new AirlineSaveData(
            _airlineName, _airlineCode, _model, _mode, _scenario?.Id, _seed,
            _elapsedDays, _cashUsd, _debtUsd, _reputation, _fuelPricePerTonUsd,
            _hubs.ToList(), _fleet.ToList(), _routes.ToList(), _rivals.ToList(),
            _events.ToList(), _activeHedge, _nextId,
            _history.ToList(), _lastExpenses,
            new Dictionary<string, int>(_purchasedSlots),
            _serviceLevel,
            _autoMaintenanceEnabled,
            _onTimeRatePercent,
            _alliedRivalCode);
        return JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
    }

    public static AirlineSession LoadFromSaveJson(string json)
    {
        var d = JsonSerializer.Deserialize<AirlineSaveData>(json)
            ?? throw new InvalidOperationException("Guardado inválido.");
        var scen = d.ScenarioId != null ? WorldCatalog.Scenarios.FirstOrDefault(s => s.Id == d.ScenarioId) : null;
        var session = new AirlineSession(d.AirlineName, d.AirlineCode, d.Hubs.FirstOrDefault() ?? "MMMX", d.Model, d.Mode, scen, d.Seed);
        session._elapsedDays = d.ElapsedDays;
        session._cashUsd = d.CashUsd;
        session._debtUsd = d.DebtUsd;
        session._reputation = d.Reputation;
        session._fuelPricePerTonUsd = d.FuelPricePerTonUsd;
        session._activeHedge = d.ActiveHedge;
        session._nextId = d.NextId;
        session._hubs.Clear(); session._hubs.AddRange(d.Hubs);
        session._fleet.Clear(); session._fleet.AddRange(d.Fleet);
        session._routes.Clear(); session._routes.AddRange(d.Routes);
        session._rivals.Clear(); session._rivals.AddRange(d.Rivals);
        session._events.Clear(); session._events.AddRange(d.Events);
        session._history.Clear();
        if (d.History != null && d.History.Count > 0)
        {
            session._history.AddRange(d.History);
        }
        else
        {
            session._history.Add(new DailyHistoryEntry(Math.Round(d.ElapsedDays, 2), d.CashUsd, 0, 0, 0, session.CompanyValuationUsd, session.EffectiveFuelPriceUsd));
        }
        session._lastExpenses = d.LastExpenses ?? new ExpenseBreakdown(0, 0, 0, 0, 0);
        session._purchasedSlots.Clear();
        if (d.PurchasedSlots != null)
        {
            foreach (var kv in d.PurchasedSlots)
                session._purchasedSlots[kv.Key] = kv.Value;
        }
        session._serviceLevel = d.ServiceLevel ?? ServiceLevel.Estandar;
        session._autoMaintenanceEnabled = d.AutoMaintenanceEnabled ?? false;
        session._onTimeRatePercent = d.OnTimeRatePercent ?? 96.0;
        session._alliedRivalCode = d.AlliedRivalCode;
        return session;
    }

    public RoutePreview PreviewRoute(string? originIcao, string? destIcao)
    {
        var o = WorldCatalog.FindAirport(originIcao);
        var d = WorldCatalog.FindAirport(destIcao);
        if (o == null || d == null)
        {
            return new RoutePreview(false, "Selecciona dos aeropuertos válidos en el mapa.",
                originIcao ?? "", destIcao ?? "", 0, 0, 0, 0, 0, 0, 0, 0, null, 0, RouteVisualTier.SinAvion, null);
        }

        double distKm = WorldCatalog.HaversineKm(o, d);
        int minRwy = Math.Min(o.RunwayMeters, d.RunwayMeters);
        double demandIdx = (o.PaxDemandIndex + d.PaxDemandIndex) * 0.5;
        double refEcon = Math.Max(65.0, 45.0 + (distKm * 0.115));
        double refBiz = refEcon * 2.8;
        double refCargo = Math.Max(80.0, distKm * 0.45);

        if (o.Icao == d.Icao)
        {
            return new RoutePreview(false, "El origen y el destino no pueden ser iguales.",
                o.Icao, d.Icao, 0, o.RunwayMeters, demandIdx, Math.Round(refEcon), Math.Round(refBiz), Math.Round(refCargo),
                0, 0, null, 0, RouteVisualTier.SinAvion, null);
        }

        bool duplicate = _routes.Any(r =>
            (r.OriginIcao == o.Icao && r.DestIcao == d.Icao) ||
            (r.OriginIcao == d.Icao && r.DestIcao == o.Icao));
        if (duplicate)
        {
            return new RoutePreview(false, $"La ruta {o.Iata}–{d.Iata} ya está abierta en tu red.",
                o.Icao, d.Icao, distKm, minRwy, demandIdx, Math.Round(refEcon), Math.Round(refBiz), Math.Round(refCargo),
                0, 0, null, 0, RouteVisualTier.SinAvion, null);
        }

        var eligible = new List<FleetAircraft>();
        var freeEligible = new List<FleetAircraft>();
        foreach (var ac in _fleet)
        {
            var spec = WorldCatalog.FindModel(ac.ModelCode);
            if (spec == null) continue;
            if (distKm <= spec.RangeKm && o.RunwayMeters >= spec.MinRunwayMeters && d.RunwayMeters >= spec.MinRunwayMeters)
            {
                eligible.Add(ac);
                if (!ac.AssignedRouteId.HasValue) freeEligible.Add(ac);
            }
        }

        string? fitWarning = null;
        if (_fleet.Count == 0)
            fitWarning = "Sin aviones en la flota. Compra o haz leasing en Flota.";
        else if (eligible.Count == 0)
            fitWarning = $"Ningún avión alcanza {distKm:0} km o la pista de {minRwy:N0} m.";
        else if (freeEligible.Count == 0)
            fitWarning = "Todos los aviones elegibles están ocupados en otras rutas.";

        // Proyectar beneficio usando el mejor avión libre elegible, o un elegible, o el modelo base más cercano
        AircraftModelSpec? projSpec = freeEligible.Count > 0
            ? WorldCatalog.FindModel(freeEligible[0].ModelCode)
            : eligible.Count > 0
                ? WorldCatalog.FindModel(eligible[0].ModelCode)
                : WorldCatalog.AircraftModels.FirstOrDefault(m => m.RangeKm >= distKm && m.MinRunwayMeters <= minRwy);

        long projProfit = 0;
        RouteVisualTier tier = RouteVisualTier.SinAvion;
        if (projSpec != null)
        {
            double evDemand = 1.0;
            foreach (var e in _events)
            {
                if (!e.AffectedRegion.HasValue || e.AffectedRegion == o.Region || e.AffectedRegion == d.Region)
                    evDemand *= e.DemandMultiplier;
            }
            double modelBonus = _model == BusinessModel.LowCost ? 1.10 : _model == BusinessModel.FullService ? 1.04 : 0.96;
            double mktBonus = _marketingBoostDays > 0 ? 1.14 : 1.0;
            double repFactor = 0.72 + (_reputation / 250.0);
            double rivalFactor = _rivals.Any(rv => rv.RoutePairs.Contains(PairKey(o.Icao, d.Icao))) ? 0.86 : 1.0;
            double loadFactor = Math.Clamp(1.215 * demandIdx * evDemand * modelBonus * mktBonus * repFactor * rivalFactor * 0.72, 0.18, 0.98);
            double flightsPerDay = Math.Clamp(14.0 / Math.Max(1.0, (distKm / projSpec.CruiseKmh) + 1.1), 0.5, 6.0);
            double bizRatio = (o.BusinessRatio + d.BusinessRatio) * 0.5;
            if (_model == BusinessModel.LowCost) bizRatio *= 0.4;

            double econPax = projSpec.PaxCapacity * (1.0 - bizRatio) * loadFactor;
            double bizPax = projSpec.PaxCapacity * bizRatio * Math.Clamp(loadFactor * 0.92, 0.1, 0.98);
            double cargoTons = projSpec.CargoTons * Math.Clamp((o.CargoDemandIndex + d.CargoDemandIndex) * 0.42 * evDemand, 0.25, 0.98);

            long revFlight = (long)((econPax * refEcon) + (bizPax * refBiz) + (cargoTons * refCargo));
            long fuelCost = (long)(((projSpec.FuelKgPerKm * distKm) / 1000.0) * EffectiveFuelPriceUsd);
            long landing = o.LandingFeeUsd + d.LandingFeeUsd;
            long crew = (long)(450 + distKm * 0.65);

            long dailyRev = (long)(revFlight * flightsPerDay);
            long dailyCost = (long)((fuelCost + landing + crew) * flightsPerDay);
            projProfit = dailyRev - dailyCost;

            tier = projProfit < 0 ? RouteVisualTier.Perdidas
                : projProfit < 18_000 || loadFactor < 0.48 ? RouteVisualTier.Limite
                : projProfit >= 65_000 && loadFactor >= 0.65 ? RouteVisualTier.MuyRentable
                : RouteVisualTier.Rentable;
        }

        return new RoutePreview(
            Valid: true,
            InvalidReason: null,
            OriginIcao: o.Icao,
            DestIcao: d.Icao,
            DistanceKm: distKm,
            MinRunwayMeters: minRwy,
            EstimatedDemandIndex: demandIdx,
            SuggestedEconomyPriceUsd: Math.Round(refEcon),
            SuggestedBusinessPriceUsd: Math.Round(refBiz),
            SuggestedCargoRateUsd: Math.Round(refCargo),
            EligibleFleetCount: eligible.Count,
            FreeEligibleFleetCount: freeEligible.Count,
            BestFreeAircraftReg: freeEligible.FirstOrDefault()?.Registration,
            ProjectedDailyProfitUsd: projProfit,
            ProjectedTier: tier,
            FitWarning: fitWarning);
    }

    public AdvisorRecommendation GetNextRecommendedStep()
    {
        var urgentAc = _fleet.FirstOrDefault(f => f.ConditionPercent < 55.0);
        if (urgentAc != null)
        {
            return new AdvisorRecommendation(
                "maint_urgent",
                $"Mantenimiento urgente: {urgentAc.Registration}",
                $"Condición al {urgentAc.ConditionPercent:0}%. Si baja de 65% caerá tu reputación.",
                "Ir a Flota",
                "flota",
                "critical");
        }

        var lossRoute = _routes.FirstOrDefault(r =>
            _fleet.Any(f => f.AssignedRouteId == r.Id) && r.DailyProfitUsd < -5_000);
        if (lossRoute != null)
        {
            var o = WorldCatalog.FindAirport(lossRoute.OriginIcao);
            var d = WorldCatalog.FindAirport(lossRoute.DestIcao);
            return new AdvisorRecommendation(
                "route_loss",
                $"Ruta con pérdidas: {o?.Iata ?? lossRoute.OriginIcao}–{d?.Iata ?? lossRoute.DestIcao}",
                $"Pierde ${Math.Abs(lossRoute.DailyProfitUsd):N0}/día. Ajusta tarifa, cambia de avión o ciérrala.",
                "Ir a Rutas",
                "rutas",
                "critical");
        }

        if (_fleet.Count == 0)
        {
            return new AdvisorRecommendation(
                "buy_first_plane",
                "Adquiere tu primer avión",
                "Necesitas al menos una aeronave para operar rutas comerciales.",
                "Ir a Flota",
                "flota",
                "warn");
        }

        if (_routes.Count == 0)
        {
            return new AdvisorRecommendation(
                "open_first_route",
                "Abre tu primera ruta",
                "Haz clic en dos aeropuertos del mapa (o usa la vista previa) y confirma '+ Abrir Ruta'.",
                "Ir a Rutas",
                "rutas",
                "warn");
        }

        var unassignedRoute = _routes.FirstOrDefault(r => !_fleet.Any(f => f.AssignedRouteId == r.Id));
        var freeAc = _fleet.FirstOrDefault(f => !f.AssignedRouteId.HasValue);
        if (unassignedRoute != null && freeAc != null)
        {
            var o = WorldCatalog.FindAirport(unassignedRoute.OriginIcao);
            var d = WorldCatalog.FindAirport(unassignedRoute.DestIcao);
            return new AdvisorRecommendation(
                "assign_route",
                $"Asigna {freeAc.Registration} a {o?.Iata ?? unassignedRoute.OriginIcao}–{d?.Iata ?? unassignedRoute.DestIcao}",
                "La ruta está abierta sin avión asignado y no genera ingresos.",
                "Ir a Rutas",
                "rutas",
                "warn");
        }

        if (freeAc != null)
        {
            return new AdvisorRecommendation(
                "free_aircraft",
                $"Avión libre: {freeAc.Registration}",
                "Abre una nueva ruta rentable o asígnalo para aumentar ingresos diarios.",
                "Ir a Rutas",
                "rutas",
                "info");
        }

        if (EffectiveFuelPriceUsd > 1020.0 && _activeHedge == null && _cashUsd >= 4_500_000)
        {
            return new AdvisorRecommendation(
                "fuel_hedge",
                "Cubre combustible Jet-A1",
                $"El Jet-A1 está alto (${EffectiveFuelPriceUsd:0}/t). Bloquea el precio 60 días.",
                "Ir a Finanzas",
                "finanzas",
                "warn");
        }

        var lowLf = _routes.FirstOrDefault(r => _fleet.Any(f => f.AssignedRouteId == r.Id) && r.LastLoadFactor < 0.48);
        if (lowLf != null)
        {
            var o = WorldCatalog.FindAirport(lowLf.OriginIcao);
            var d = WorldCatalog.FindAirport(lowLf.DestIcao);
            return new AdvisorRecommendation(
                "low_lf",
                $"Baja ocupación en {o?.Iata ?? lowLf.OriginIcao}–{d?.Iata ?? lowLf.DestIcao}",
                $"Ocupación {lowLf.LastLoadFactor * 100:0}%. Prueba bajar la tarifa −10%.",
                "Ir a Rutas",
                "rutas",
                "warn");
        }

        return new AdvisorRecommendation(
            "expand",
            "Red operativa en buen rumbo",
            _cashUsd >= HubOpeningCostUsd && _hubs.Count < 4
                ? "Tienes capital para inaugurar un nuevo Hub estratégico o sumar aviones."
                : "Sigue monitorizando tus rutas, eventos globales y la competencia IA.",
            _cashUsd >= HubOpeningCostUsd && _hubs.Count < 4 ? "Ir a Hubs" : "Ver Mundo",
            _cashUsd >= HubOpeningCostUsd && _hubs.Count < 4 ? "hubs" : "mundo",
            "ok");
    }

    public AirlineSnapshot GetSnapshot()
    {
        var audioCopy = _audioEvents.ToArray();
        _audioEvents.Clear();
        return new AirlineSnapshot(
            _airlineName, _airlineCode, _model, _mode, _scenario, _outcome,
            _elapsedDays, _timeScale, _paused, _cashUsd, _debtUsd, CompanyValuationUsd,
            _dailyRevenue, _dailyCost, _dailyProfit, _reputation,
            _fuelPricePerTonUsd, EffectiveFuelPriceUsd, _activeHedge,
            _hubs.ToArray(), _fleet.ToArray(), _routes.ToArray(), _rivals.ToArray(),
            _events.ToArray(), _log.ToArray(), audioCopy, BuildObjectiveStatus(),
            _history.ToArray(), _lastExpenses, GetNextRecommendedStep(),
            CurrentYear, CurrentMonth, CurrentDay, CurrentSeasonName,
            _serviceLevel, _autoMaintenanceEnabled, _onTimeRatePercent,
            _alliedRivalCode, new Dictionary<string, int>(_purchasedSlots));
    }

    public AirlineSummary GetSummary() => new(
        _outcome, _airlineName, string.IsNullOrEmpty(_endReason) ? BuildObjectiveStatus() : _endReason,
        _elapsedDays, _cashUsd, CompanyValuationUsd, _routes.Count, _fleet.Count, _reputation);

    private string BuildObjectiveStatus() =>
        _scenario == null
            ? $"Valoración ${CompanyValuationUsd / 1_000_000.0:0.0}M · {_routes.Count} rutas · {_fleet.Count} aviones"
            : $"{_scenario.ObjectiveText} (Día {_elapsedDays:0}/{_scenario.MaxDays:0})";

    private void SeedRivals()
    {
        _rivals.Add(new RivalAirline("GL", "GlobalAir Group", "KJFK", 0.75, 0.24, 620_000_000, new List<string> { PairKey("KJFK", "EGLL"), PairKey("KJFK", "LFPG") }));
        _rivals.Add(new RivalAirline("EU", "EuroWings Alliance", "EDDF", 0.70, 0.22, 540_000_000, new List<string> { PairKey("EDDF", "LEMD"), PairKey("EHAM", "OMDB") }));
        _rivals.Add(new RivalAirline("AP", "Pacific Star", "WSSS", 0.80, 0.21, 590_000_000, new List<string> { PairKey("WSSS", "RJTT"), PairKey("VHHH", "YSSY") }));
        _rivals.Add(new RivalAirline("LA", "AndesJet", "SBGR", 0.65, 0.14, 310_000_000, new List<string> { PairKey("SBGR", "SAEZ"), PairKey("SKBO", "MMMX") }));
    }

    private static string PairKey(string a, string b) =>
        string.CompareOrdinal(a, b) <= 0 ? $"{a}-{b}" : $"{b}-{a}";

    private void AddLog(string msg)
    {
        _log.Add($"[D{(int)_elapsedDays + 1}] {msg}");
        if (_log.Count > 45) _log.RemoveAt(0);
    }

    private void EmitAudio(AirlineAudioEvent evt) => _audioEvents.Add(evt);
}
