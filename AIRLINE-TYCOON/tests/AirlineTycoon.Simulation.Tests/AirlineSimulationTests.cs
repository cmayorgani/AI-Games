using AirlineTycoon.Simulation;

namespace AirlineTycoon.Simulation.Tests;

public sealed class AirlineSimulationTests
{
    [Fact]
    public void Catalog_HasFiftyAirportsFourteenModelsAndSixScenarios()
    {
        Assert.Equal(50, WorldCatalog.Airports.Count);
        Assert.Equal(50, WorldCatalog.Airports.Select(a => a.Icao).Distinct().Count());
        Assert.Equal(14, WorldCatalog.AircraftModels.Count);
        Assert.Equal(6, WorldCatalog.Scenarios.Count);

        // Incluye los 13 aeropuertos de ATC
        foreach (string icao in new[] { "MNMG", "MMMX", "KJFK", "KSAN", "SKBO", "SBGR", "LEMD", "EGKK", "EHAM", "OMDB", "FAOR", "RJTT", "YSSY" })
        {
            Assert.NotNull(WorldCatalog.FindAirport(icao));
        }
    }

    [Fact]
    public void HaversineKm_ComputesRealisticRealWorldDistances()
    {
        var jfk = WorldCatalog.FindAirport("KJFK")!;
        var mad = WorldCatalog.FindAirport("LEMD")!;
        double jfkMad = WorldCatalog.HaversineKm(jfk, mad);
        Assert.InRange(jfkMad, 5600.0, 5950.0);

        var mga = WorldCatalog.FindAirport("MNMG")!;
        var mex = WorldCatalog.FindAirport("MMMX")!;
        double mgaMex = WorldCatalog.HaversineKm(mga, mex);
        Assert.InRange(mgaMex, 1500.0, 1700.0);
    }

    [Fact]
    public void OpenRoute_RejectsDuplicateAndSameAirport()
    {
        var s = new AirlineSession(startHubIcao: "MMMX");
        Assert.False(s.OpenRoute("MMMX", "MMMX").Accepted);
        Assert.True(s.OpenRoute("MMMX", "KJFK").Accepted);
        Assert.False(s.OpenRoute("KJFK", "MMMX").Accepted);
    }

    [Fact]
    public void AssignAircraft_EnforcesRangeAndRunwayConstraints()
    {
        var s = new AirlineSession(startHubIcao: "MNMG", mode: AirlineGameMode.Sandbox);
        Assert.True(s.AcquireAircraft("AT76", lease: true).Accepted);
        var atr = s.Fleet.Last();

        Assert.True(s.OpenRoute("MNMG", "LEMD").Accepted);
        var longRoute = s.Routes.First();
        var tooFar = s.AssignAircraftToRoute(atr.Id, longRoute.Id);
        Assert.False(tooFar.Accepted);
        Assert.Contains("alcance", tooFar.Message, StringComparison.OrdinalIgnoreCase);

        Assert.True(s.AcquireAircraft("A388", lease: false).Accepted);
        var a380 = s.Fleet.Last();
        var shortRwy = s.AssignAircraftToRoute(a380.Id, longRoute.Id); // MNMG 2442m < 3300m
        Assert.False(shortRwy.Accepted);
        Assert.Contains("pista", shortRwy.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Fleet_LeasePurchaseMaintenanceAndSellWork()
    {
        var s = new AirlineSession(startHubIcao: "KJFK", mode: AirlineGameMode.Sandbox);
        long cash0 = s.CashUsd;
        Assert.True(s.AcquireAircraft("B38M", lease: false).Accepted);
        Assert.True(s.CashUsd < cash0);

        var ac = s.Fleet.Last();
        Assert.True(s.RunMaintenanceCheck(ac.Id).Accepted);
        Assert.Equal(100.0, s.Fleet.First(f => f.Id == ac.Id).ConditionPercent);

        long beforeSell = s.CashUsd;
        Assert.True(s.SellOrReturnAircraft(ac.Id).Accepted);
        Assert.True(s.CashUsd > beforeSell);
    }

    [Fact]
    public void DailySimulation_ProducesRevenueCostsAndValuation()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", seed: 100);
        Assert.True(s.OpenRoute("MMMX", "KJFK").Accepted);
        Assert.True(s.AssignAircraftToRoute(s.Fleet[0].Id, s.Routes[0].Id).Accepted);

        s.AdvanceDays(10.0);
        var snap = s.GetSnapshot();
        Assert.True(snap.ElapsedDays >= 10.0);
        Assert.True(snap.DailyRevenueUsd > 0);
        Assert.True(snap.DailyCostUsd > 0);
        Assert.True(snap.Routes[0].LastLoadFactor > 0.1);
        Assert.True(snap.CompanyValuationUsd > 0);
    }

    [Fact]
    public void PricingElasticity_HigherPriceLowersLoadFactor()
    {
        var low = new AirlineSession(startHubIcao: "MMMX", seed: 55);
        var high = new AirlineSession(startHubIcao: "MMMX", seed: 55);
        low.OpenRoute("MMMX", "MPTO", economyPrice: 120);
        high.OpenRoute("MMMX", "MPTO", economyPrice: 650);
        low.AssignAircraftToRoute(low.Fleet[0].Id, low.Routes[0].Id);
        high.AssignAircraftToRoute(high.Fleet[0].Id, high.Routes[0].Id);

        low.AdvanceDays(2.0);
        high.AdvanceDays(2.0);
        Assert.True(low.Routes[0].LastLoadFactor > high.Routes[0].LastLoadFactor);
    }

    [Fact]
    public void FuelHedge_ProtectsAgainstFuelSpikes()
    {
        var s = new AirlineSession(startHubIcao: "EHAM", scenario: WorldCatalog.Scenarios[3]);
        Assert.True(s.BuyFuelHedge(60).Accepted);
        Assert.NotNull(s.GetSnapshot().ActiveHedge);
        Assert.True(s.EffectiveFuelPriceUsd <= s.GetSnapshot().ActiveHedge!.LockedPricePerTonUsd + 0.01);
    }

    [Fact]
    public void Loans_IncreaseAndRepayDebtCorrectly()
    {
        var s = new AirlineSession();
        long c0 = s.CashUsd;
        Assert.True(s.TakeLoan(25_000_000).Accepted);
        Assert.Equal(c0 + 25_000_000, s.CashUsd);
        Assert.Equal(25_000_000, s.DebtUsd);

        Assert.True(s.RepayLoan(10_000_000).Accepted);
        Assert.Equal(15_000_000, s.DebtUsd);
    }

    [Fact]
    public void OpenHub_AddsHubAndBoostsReputation()
    {
        var s = new AirlineSession(startHubIcao: "MMMX");
        double rep0 = s.Reputation;
        Assert.True(s.OpenHub("LEMD").Accepted);
        Assert.Contains("LEMD", s.Hubs);
        Assert.True(s.Reputation > rep0);
        Assert.False(s.OpenHub("LEMD").Accepted);
    }

    [Fact]
    public void MarketingCampaign_RaisesReputation()
    {
        var s = new AirlineSession();
        double rep0 = s.Reputation;
        Assert.True(s.LaunchMarketingCampaign().Accepted);
        Assert.True(s.Reputation > rep0);
    }

    [Fact]
    public void SaveLoadJson_RoundtripsFullAirlineState()
    {
        var s = new AirlineSession("AeroNica", "AN", "MNMG", BusinessModel.LowCost, seed: 888);
        s.OpenRoute("MNMG", "MMMX");
        s.AssignAircraftToRoute(s.Fleet[0].Id, s.Routes[0].Id);
        s.TakeLoan(10_000_000);
        s.AdvanceDays(7.0);

        string json = s.ExportSaveJson();
        var loaded = AirlineSession.LoadFromSaveJson(json);

        Assert.Equal(s.AirlineName, loaded.AirlineName);
        Assert.Equal(s.AirlineCode, loaded.AirlineCode);
        Assert.Equal(s.CashUsd, loaded.CashUsd);
        Assert.Equal(s.DebtUsd, loaded.DebtUsd);
        Assert.Equal(s.Routes.Count, loaded.Routes.Count);
        Assert.Equal(s.Fleet.Count, loaded.Fleet.Count);
        Assert.Equal(s.ElapsedDays, loaded.ElapsedDays, 4);
    }

    [Fact]
    public void Rivals_ExpandRoutesOverTime()
    {
        var s = new AirlineSession(seed: 123);
        int initialRivalRoutes = s.Rivals.Sum(r => r.RoutePairs.Count);
        s.AdvanceDays(45.0);
        Assert.True(s.Rivals.Sum(r => r.RoutePairs.Count) >= initialRivalRoutes);
    }

    [Fact]
    public void CloseRoute_UnassignsFleetAircraft()
    {
        var s = new AirlineSession(startHubIcao: "MMMX");
        s.OpenRoute("MMMX", "MPTO");
        int rid = s.Routes[0].Id;
        s.AssignAircraftToRoute(s.Fleet[0].Id, rid);
        Assert.True(s.CloseRoute(rid).Accepted);
        Assert.Empty(s.Routes);
        Assert.Null(s.Fleet[0].AssignedRouteId);
    }

    [Fact]
    public void Determinism_SameSeedYieldsSameFinancials()
    {
        var a = new AirlineSession(startHubIcao: "KJFK", seed: 777);
        var b = new AirlineSession(startHubIcao: "KJFK", seed: 777);
        a.OpenRoute("KJFK", "LEMD");
        b.OpenRoute("KJFK", "LEMD");
        a.AdvanceDays(15.0);
        b.AdvanceDays(15.0);

        Assert.Equal(a.CashUsd, b.CashUsd);
        Assert.Equal(a.FuelPricePerTonUsd, b.FuelPricePerTonUsd, 6);
        Assert.Equal(a.Events.Count, b.Events.Count);
    }

    [Fact]
    public void Scenario_TimeoutResultsInDefeat()
    {
        var sc = WorldCatalog.Scenarios[0];
        var s = new AirlineSession(scenario: sc, seed: 42);
        s.AdvanceDays(sc.MaxDays + 2.0);
        Assert.Equal(ScenarioOutcome.Derrota, s.Outcome);
    }
}
