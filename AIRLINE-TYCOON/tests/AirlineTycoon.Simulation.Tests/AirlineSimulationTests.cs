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

    [Fact]
    public void GeoMath_MillerProjectionRoundtripsAccurately()
    {
        foreach (var apt in WorldCatalog.Airports)
        {
            var p = GeoMath.ProjectMiller(apt.LonDeg, apt.LatDeg);
            Assert.InRange(p.X, 0f, 1f);
            Assert.InRange(p.Y, -0.05f, 1.05f);
            var back = GeoMath.UnprojectMiller(p.X, p.Y);
            Assert.InRange(Math.Abs(back.LonDeg - apt.LonDeg), 0.0, 0.05);
            Assert.InRange(Math.Abs(back.LatDeg - apt.LatDeg), 0.0, 0.05);
        }
        var north = GeoMath.ProjectMiller(0, 60);
        var south = GeoMath.ProjectMiller(0, -30);
        Assert.True(north.Y < south.Y);
    }

    [Fact]
    public void GeoMath_GreatCircleSplitsAtAntimeridian()
    {
        var normal = GeoMath.SampleGreatCircle(-73.78, 40.64, -3.56, 40.47, 24);
        Assert.Single(normal);
        Assert.Equal(25, normal[0].Count);

        // Tokio a Los Ángeles cruza el antimeridiano ±180°
        var pacific = GeoMath.SampleGreatCircle(139.78, 35.55, -118.41, 33.94, 40);
        Assert.True(pacific.Count >= 2);
        Assert.All(pacific, seg => Assert.True(seg.Count >= 2));
    }

    [Fact]
    public void GeoMath_SolarTerminatorVariesAcrossGlobe()
    {
        double subLon = GeoMath.SolarSubpointLonDeg(0.5); // mediodía UTC -> sol en 0°
        Assert.InRange(Math.Abs(subLon), 0.0, 0.1);
        double decl = GeoMath.SolarDeclinationDeg(172.0); // solsticio junio
        Assert.True(decl > 20.0);

        double noon = GeoMath.SolarElevationSin(0.0, 20.0, subLon, decl);
        double midnight = GeoMath.SolarElevationSin(180.0, 20.0, subLon, decl);
        Assert.True(noon > 0.0);
        Assert.True(midnight < 0.0);
    }

    [Fact]
    public void GeoMath_ContinentsArePopulatedBoundedAndSimple()
    {
        Assert.True(GeoMath.Continents.Count >= 6);
        static bool Ccw(GeoPoint a, GeoPoint b, GeoPoint c) =>
            (c.LatDeg - a.LatDeg) * (b.LonDeg - a.LonDeg) > (b.LatDeg - a.LatDeg) * (c.LonDeg - a.LonDeg);
        static bool Intersects(GeoPoint a, GeoPoint b, GeoPoint c, GeoPoint d) =>
            Ccw(a, c, d) != Ccw(b, c, d) && Ccw(a, b, c) != Ccw(a, b, d);

        foreach (var c in GeoMath.Continents)
        {
            Assert.True(c.Points.Count >= 3);
            Assert.All(c.Points, pt =>
            {
                Assert.InRange(pt.LonDeg, -180.0, 180.0);
                Assert.InRange(pt.LatDeg, -85.0, 85.0);
            });
            int n = c.Points.Count;
            for (int i = 0; i < n; i++)
            {
                var a = c.Points[i];
                var b = c.Points[(i + 1) % n];
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    var p = c.Points[j];
                    var q = c.Points[(j + 1) % n];
                    Assert.False(Intersects(a, b, p, q), $"Auto-intersección en {c.Name} ({i},{j})");
                }
            }
        }
    }

    [Fact]
    public void GeoMath_ClassifyRouteTierAndLabelCollision()
    {
        var baseRoute = new AirlineRoute(1, "MMMX", "KJFK", 3360, 400, 1100, 1500, 0.80, 200_000, 100_000, 100_000, true);
        Assert.Equal(RouteVisualTier.SinAvion, GeoMath.ClassifyRouteTier(baseRoute, 0));
        Assert.Equal(RouteVisualTier.MuyRentable, GeoMath.ClassifyRouteTier(baseRoute, 1));
        Assert.Equal(RouteVisualTier.Rentable, GeoMath.ClassifyRouteTier(baseRoute with { DailyProfitUsd = 35_000 }, 1));
        Assert.Equal(RouteVisualTier.Limite, GeoMath.ClassifyRouteTier(baseRoute with { DailyProfitUsd = 8_000 }, 1));
        Assert.Equal(RouteVisualTier.Perdidas, GeoMath.ClassifyRouteTier(baseRoute with { DailyProfitUsd = -5_000 }, 1));

        Assert.True(GeoMath.RouteLineWidth(0.9, true) > GeoMath.RouteLineWidth(0.3, false));

        var boxes = new[]
        {
            new LabelBox(10, 10, 40, 16),
            new LabelBox(20, 12, 40, 16), // se solapa con #0
            new LabelBox(80, 10, 40, 16)  // libre
        };
        var visible = GeoMath.ResolveNonOverlappingLabels(boxes);
        Assert.Equal(new[] { 0, 2 }, visible);
    }

    [Fact]
    public void DailyHistoryAndExpenseBreakdown_TrackSimulation()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", seed: 2027);
        s.OpenRoute("MMMX", "KJFK");
        s.AssignAircraftToRoute(s.Fleet[0].Id, s.Routes[0].Id);
        s.AdvanceDays(6.0);

        var snap = s.GetSnapshot();
        Assert.True(snap.History.Count >= 6);
        Assert.True(snap.LastExpenses.TotalUsd > 0);
        Assert.True(snap.LastExpenses.FuelUsd > 0);
        Assert.True(snap.LastExpenses.LeasingUsd > 0);
        Assert.True(snap.LastExpenses.MaintenanceUsd > 0);
    }

    [Fact]
    public void LoadFromSaveJson_BackwardCompatibleWithoutHistoryOrExpenses()
    {
        var s = new AirlineSession("LegacyAir", "LG", "LEMD", seed: 99);
        s.OpenRoute("LEMD", "EGKK");
        s.AdvanceDays(3.0);
        string json = s.ExportSaveJson();

        // Quitar campos nuevos para simular un guardado v1.0.0 antiguo
        var doc = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        doc.Remove("History");
        doc.Remove("LastExpenses");
        string legacyJson = doc.ToJsonString();

        var loaded = AirlineSession.LoadFromSaveJson(legacyJson);
        var snap = loaded.GetSnapshot();
        Assert.Equal("LegacyAir", snap.AirlineName);
        Assert.Single(snap.History);
        Assert.Equal(0, snap.LastExpenses.TotalUsd);
        Assert.Equal(1, snap.Routes.Count);
    }

    [Fact]
    public void PreviewRoute_ComputesDistanceFitAndTrafficLight()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", seed: 101);

        var same = s.PreviewRoute("MMMX", "MMMX");
        Assert.False(same.Valid);
        Assert.NotNull(same.InvalidReason);

        var shortOk = s.PreviewRoute("MMMX", "KJFK"); // A223 range 6300km >= ~3360km
        Assert.True(shortOk.Valid);
        Assert.InRange(shortOk.DistanceKm, 3200.0, 3550.0);
        Assert.Equal(1, shortOk.EligibleFleetCount);
        Assert.Equal(1, shortOk.FreeEligibleFleetCount);
        Assert.NotNull(shortOk.BestFreeAircraftReg);
        Assert.True(shortOk.ProjectedDailyProfitUsd > 0);
        Assert.True(shortOk.ProjectedTier is RouteVisualTier.Rentable or RouteVisualTier.MuyRentable or RouteVisualTier.Limite);

        var tooLong = s.PreviewRoute("MMMX", "YSSY"); // A223 cannot reach Sydney
        Assert.True(tooLong.Valid);
        Assert.Equal(0, tooLong.EligibleFleetCount);
        Assert.NotNull(tooLong.FitWarning);

        s.OpenRoute("MMMX", "KJFK");
        var dup = s.PreviewRoute("KJFK", "MMMX");
        Assert.False(dup.Valid);
        Assert.Contains("ya está abierta", dup.InvalidReason!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Advisor_GuidesPlayerThroughPrioritySteps()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", seed: 404);
        // Al inicio: tiene 1 avión, 0 rutas -> recomienda abrir primera ruta
        Assert.Equal("open_first_route", s.GetNextRecommendedStep().Id);
        Assert.Equal("rutas", s.GetNextRecommendedStep().TargetTab);

        // Abre ruta sin asignar avión -> recomienda asignar
        s.OpenRoute("MMMX", "KJFK");
        Assert.Equal("assign_route", s.GetNextRecommendedStep().Id);

        // Asigna avión -> red en marcha
        s.AssignAircraftToRoute(s.Fleet[0].Id, s.Routes[0].Id);
        Assert.NotEqual("open_first_route", s.GetNextRecommendedStep().Id);

        // Vende único avión -> recomienda comprar primero
        s.SellOrReturnAircraft(s.Fleet[0].Id);
        Assert.Equal("buy_first_plane", s.GetNextRecommendedStep().Id);
        Assert.Equal("flota", s.GetNextRecommendedStep().TargetTab);

        // Escenario con combustible alto -> recomienda cobertura
        var oil = new AirlineSession(scenario: WorldCatalog.Scenarios[3], seed: 404); // crisis petrolera 1.85x
        oil.OpenRoute("EHAM", "LEMD");
        oil.AssignAircraftToRoute(oil.Fleet[0].Id, oil.Routes[0].Id);
        var oilStep = oil.GetNextRecommendedStep();
        Assert.Equal("fuel_hedge", oilStep.Id);
        Assert.Equal("finanzas", oilStep.TargetTab);
    }
}
