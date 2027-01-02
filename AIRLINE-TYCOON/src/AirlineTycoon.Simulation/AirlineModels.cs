namespace AirlineTycoon.Simulation;

public enum WorldRegion
{
    AmericaNorte,
    AmericaLatina,
    Europa,
    MedioOriente,
    AsiaPacifico,
    AfricaOceania
}

public enum AircraftCategory
{
    Regional,
    PasilloUnico,
    DoblePasillo,
    Carguero
}

public enum BusinessModel
{
    FullService,
    LowCost,
    CargaMixta
}

public enum AirlineGameMode
{
    StartupGlobal,
    Escenarios,
    Sandbox
}

public enum AirlineAudioEvent
{
    FlightCompleted,
    RouteOpened,
    AircraftBought,
    EventAlert,
    LoanWarning,
    ScenarioWon,
    ScenarioLost
}

public enum ScenarioOutcome
{
    EnCurso,
    Victoria,
    Derrota
}

public enum CabinConfig
{
    Standard,
    HighDensity,
    Premium,
    CargoFocus
}

public enum ServiceLevel
{
    Basico,
    Estandar,
    Premium
}

public sealed record WorldAirport(
    string Icao,
    string Iata,
    string Name,
    string City,
    string Country,
    WorldRegion Region,
    double LatDeg,
    double LonDeg,
    int RunwayMeters,
    int TotalSlots,
    int LandingFeeUsd,
    double PaxDemandIndex,
    double BusinessRatio,
    double CargoDemandIndex,
    bool IsMegaHub);

public sealed record AircraftModelSpec(
    string Code,
    string Name,
    AircraftCategory Category,
    int PaxCapacity,
    int CargoTons,
    int RangeKm,
    int CruiseKmh,
    int MinRunwayMeters,
    double FuelKgPerKm,
    long PurchasePriceUsd,
    long MonthlyLeaseUsd,
    int MaintenanceMonthlyUsd);

public sealed record FleetAircraft(
    int Id,
    string Registration,
    string ModelCode,
    bool IsLeased,
    double ConditionPercent,
    int HoursSinceCheckA,
    int HoursSinceCheckC,
    int? AssignedRouteId,
    double FlightProgress,
    bool Outbound,
    CabinConfig Cabin = CabinConfig.Standard);

public sealed record AirlineRoute(
    int Id,
    string OriginIcao,
    string DestIcao,
    double DistanceKm,
    double EconomyPriceUsd,
    double BusinessPriceUsd,
    double CargoRatePerTonUsd,
    double LastLoadFactor,
    long DailyRevenueUsd,
    long DailyCostUsd,
    long DailyProfitUsd,
    bool Active);

public sealed record RivalAirline(
    string Code,
    string Name,
    string HubIcao,
    double Aggressiveness,
    double MarketShare,
    long ValuationUsd,
    List<string> RoutePairs);

public sealed record WorldEvent(
    int Id,
    string Title,
    string Description,
    WorldRegion? AffectedRegion,
    double FuelMultiplier,
    double DemandMultiplier,
    string? ClosedAirportIcao,
    double DaysRemaining);

public sealed record FuelHedgeContract(
    double LockedPricePerTonUsd,
    double DaysRemaining);

public sealed record ScenarioSpec(
    string Id,
    string Title,
    string Briefing,
    string ObjectiveText,
    string StartHubIcao,
    long StartCashUsd,
    long TargetValuationUsd,
    long TargetDailyProfitUsd,
    int TargetRoutes,
    int TargetCargoPlanes,
    double MaxDays,
    double InitialFuelMultiplier);

public sealed record ActionResult(bool Accepted, string Message);

public sealed record AdvisorRecommendation(
    string Id,
    string Title,
    string Description,
    string ActionLabel,
    string TargetTab,
    string Severity);

public sealed record RoutePreview(
    bool Valid,
    string? InvalidReason,
    string OriginIcao,
    string DestIcao,
    double DistanceKm,
    int MinRunwayMeters,
    double EstimatedDemandIndex,
    double SuggestedEconomyPriceUsd,
    double SuggestedBusinessPriceUsd,
    double SuggestedCargoRateUsd,
    int EligibleFleetCount,
    int FreeEligibleFleetCount,
    string? BestFreeAircraftReg,
    long ProjectedDailyProfitUsd,
    RouteVisualTier ProjectedTier,
    string? FitWarning);

public sealed record DailyHistoryEntry(
    double Day,
    long CashUsd,
    long RevenueUsd,
    long CostUsd,
    long ProfitUsd,
    long ValuationUsd,
    double FuelPriceUsd);

public sealed record ExpenseBreakdown(
    long FuelUsd,
    long LandingAndCrewUsd,
    long LeasingUsd,
    long MaintenanceUsd,
    long InterestUsd)
{
    public long TotalUsd => FuelUsd + LandingAndCrewUsd + LeasingUsd + MaintenanceUsd + InterestUsd;
}

public sealed record AirlineSaveData(
    string AirlineName,
    string AirlineCode,
    BusinessModel Model,
    AirlineGameMode Mode,
    string? ScenarioId,
    int Seed,
    double ElapsedDays,
    long CashUsd,
    long DebtUsd,
    double Reputation,
    double FuelPricePerTonUsd,
    List<string> Hubs,
    List<FleetAircraft> Fleet,
    List<AirlineRoute> Routes,
    List<RivalAirline> Rivals,
    List<WorldEvent> Events,
    FuelHedgeContract? ActiveHedge,
    int NextId,
    List<DailyHistoryEntry>? History = null,
    ExpenseBreakdown? LastExpenses = null,
    Dictionary<string, int>? PurchasedSlots = null,
    ServiceLevel? ServiceLevel = null,
    bool? AutoMaintenanceEnabled = null,
    double? OnTimeRatePercent = null,
    string? AlliedRivalCode = null);

public sealed record AirlineSnapshot(
    string AirlineName,
    string AirlineCode,
    BusinessModel Model,
    AirlineGameMode Mode,
    ScenarioSpec? Scenario,
    ScenarioOutcome Outcome,
    double ElapsedDays,
    double TimeScale,
    bool Paused,
    long CashUsd,
    long DebtUsd,
    long CompanyValuationUsd,
    long DailyRevenueUsd,
    long DailyCostUsd,
    long DailyProfitUsd,
    double Reputation,
    double FuelPricePerTonUsd,
    double EffectiveFuelPriceUsd,
    FuelHedgeContract? ActiveHedge,
    IReadOnlyList<string> Hubs,
    IReadOnlyList<FleetAircraft> Fleet,
    IReadOnlyList<AirlineRoute> Routes,
    IReadOnlyList<RivalAirline> Rivals,
    IReadOnlyList<WorldEvent> Events,
    IReadOnlyList<string> Log,
    IReadOnlyList<AirlineAudioEvent> AudioEvents,
    string ObjectiveStatus,
    IReadOnlyList<DailyHistoryEntry> History,
    ExpenseBreakdown LastExpenses,
    AdvisorRecommendation RecommendedStep,
    int CurrentYear = 2026,
    int CurrentMonth = 1,
    int CurrentDay = 1,
    string CurrentSeasonName = "Invierno N / Verano S",
    ServiceLevel ServiceLevel = ServiceLevel.Estandar,
    bool AutoMaintenanceEnabled = false,
    double OnTimeRatePercent = 96.0,
    string? AlliedRivalCode = null,
    IReadOnlyDictionary<string, int>? PurchasedSlots = null);

public sealed record AirlineSummary(
    ScenarioOutcome Outcome,
    string AirlineName,
    string Reason,
    double DaysElapsed,
    long FinalCashUsd,
    long FinalValuationUsd,
    int TotalRoutes,
    int FleetSize,
    double FinalReputation);
