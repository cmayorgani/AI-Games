using AirlineTycoon.Simulation;

namespace AirlineTycoon.Simulation.Tests;

public sealed class AirlineSimulationTests
{
    [Fact]
    public void Catalog_HasFiftyAirportsFourteenModelsAndNineScenarios()
    {
        Assert.Equal(50, WorldCatalog.Airports.Count);
        Assert.Equal(50, WorldCatalog.Airports.Select(a => a.Icao).Distinct().Count());
        Assert.Equal(14, WorldCatalog.AircraftModels.Count);
        Assert.Equal(9, WorldCatalog.Scenarios.Count);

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

    [Fact]
    public void AirportSlots_TrackUsageAndBuyBonusSlots()
    {
        var s = new AirlineSession(startHubIcao: "MNMG", mode: AirlineGameMode.Sandbox);
        var initial = s.GetAirportSlots("MNMG");
        Assert.Equal(0, initial.Used);
        Assert.Equal(16, initial.Total);

        Assert.True(s.OpenRoute("MNMG", "MMMX").Accepted);
        var afterRoute = s.GetAirportSlots("MNMG");
        Assert.Equal(1, afterRoute.Used);

        // KJFK already includes rival routes
        var jfkSlots = s.GetAirportSlots("KJFK");
        Assert.True(jfkSlots.Used >= 2);

        long cashBefore = s.CashUsd;
        Assert.True(s.BuyAirportSlots("MNMG").Accepted);
        Assert.Equal(cashBefore - AirlineSession.SlotBundleCostUsd, s.CashUsd);
        Assert.Equal(20, s.GetAirportSlots("MNMG").Total);
    }

    [Fact]
    public void CabinConfig_AdjustsRevenueBetweenProfiles()
    {
        var std = new AirlineSession(startHubIcao: "KJFK", seed: 300);
        var hd = new AirlineSession(startHubIcao: "KJFK", seed: 300);
        var cargo = new AirlineSession(startHubIcao: "KJFK", seed: 300);

        std.OpenRoute("KJFK", "LEMD");
        hd.OpenRoute("KJFK", "LEMD");
        cargo.OpenRoute("KJFK", "LEMD");

        Assert.True(hd.SetAircraftCabin(hd.Fleet[0].Id, CabinConfig.HighDensity).Accepted);
        Assert.True(cargo.SetAircraftCabin(cargo.Fleet[0].Id, CabinConfig.CargoFocus).Accepted);

        std.AssignAircraftToRoute(std.Fleet[0].Id, std.Routes[0].Id);
        hd.AssignAircraftToRoute(hd.Fleet[0].Id, hd.Routes[0].Id);
        cargo.AssignAircraftToRoute(cargo.Fleet[0].Id, cargo.Routes[0].Id);

        std.AdvanceDays(3.0);
        hd.AdvanceDays(3.0);
        cargo.AdvanceDays(3.0);

        Assert.Equal(CabinConfig.HighDensity, hd.Fleet[0].Cabin);
        Assert.Equal(CabinConfig.CargoFocus, cargo.Fleet[0].Cabin);
        Assert.NotEqual(std.Routes[0].DailyRevenueUsd, hd.Routes[0].DailyRevenueUsd);
        Assert.NotEqual(std.Routes[0].DailyRevenueUsd, cargo.Routes[0].DailyRevenueUsd);
    }

    [Fact]
    public void ServiceLevel_AffectsCostsAndReputationDrift()
    {
        var basic = new AirlineSession(startHubIcao: "MMMX", model: BusinessModel.FullService, seed: 310);
        var prem = new AirlineSession(startHubIcao: "MMMX", model: BusinessModel.FullService, seed: 310);

        Assert.True(basic.SetServiceLevel(ServiceLevel.Basico).Accepted);
        Assert.True(prem.SetServiceLevel(ServiceLevel.Premium).Accepted);

        basic.OpenRoute("MMMX", "KJFK");
        prem.OpenRoute("MMMX", "KJFK");
        basic.AssignAircraftToRoute(basic.Fleet[0].Id, basic.Routes[0].Id);
        prem.AssignAircraftToRoute(prem.Fleet[0].Id, prem.Routes[0].Id);

        basic.AdvanceDays(10.0);
        prem.AdvanceDays(10.0);

        Assert.True(prem.Reputation > basic.Reputation);
        Assert.True(prem.Routes[0].DailyCostUsd > basic.Routes[0].DailyCostUsd);
    }

    [Fact]
    public void RealCalendarAndSeasonality_DeriveDateAndMultiplier()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", seed: 12);
        Assert.Equal(2026, s.CurrentYear);
        Assert.Equal(1, s.CurrentMonth);
        Assert.Equal(1, s.CurrentDay);

        s.AdvanceDays(190.0); // Early July 2026
        Assert.Equal(2026, s.CurrentYear);
        Assert.Equal(7, s.CurrentMonth);
        Assert.Contains("Verano N", s.CurrentSeasonName);

        var jfk = WorldCatalog.FindAirport("KJFK")!;
        var lhr = WorldCatalog.FindAirport("EGLL")!;
        var gru = WorldCatalog.FindAirport("SBGR")!;
        var eze = WorldCatalog.FindAirport("SAEZ")!;

        Assert.True(AirlineSession.GetSeasonalityMultiplier(jfk, lhr, 7) > AirlineSession.GetSeasonalityMultiplier(jfk, lhr, 1));
        Assert.True(AirlineSession.GetSeasonalityMultiplier(gru, eze, 1) > AirlineSession.GetSeasonalityMultiplier(gru, eze, 7));
        Assert.True(AirlineSession.GetSeasonalityMultiplier(jfk, lhr, 12) > 1.15);
    }

    [Fact]
    public void TechnicalIncidents_LowerOnTimeRateWhenConditionLow()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", mode: AirlineGameMode.Sandbox, seed: 91);
        s.OpenRoute("MMMX", "KJFK");
        s.AssignAircraftToRoute(s.Fleet[0].Id, s.Routes[0].Id);
        // Save/load to force low aircraft condition (< 60%) cleanly
        string json = s.ExportSaveJson();
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        node["Fleet"]![0]!["ConditionPercent"] = 35.0;
        var worn = AirlineSession.LoadFromSaveJson(node.ToJsonString());

        double otpBefore = worn.OnTimeRatePercent;
        worn.AdvanceDays(12.0);
        Assert.True(worn.OnTimeRatePercent < otpBefore);
    }

    [Fact]
    public void AutoMaintenance_AutomaticallyChecksAircraftBelowThreshold()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", mode: AirlineGameMode.Sandbox, seed: 42);
        s.OpenRoute("MMMX", "KJFK");
        s.AssignAircraftToRoute(s.Fleet[0].Id, s.Routes[0].Id);
        string json = s.ExportSaveJson();
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        node["Fleet"]![0]!["ConditionPercent"] = 70.0; // Below 75% threshold
        var loaded = AirlineSession.LoadFromSaveJson(node.ToJsonString());

        Assert.True(loaded.SetAutoMaintenance(true).Accepted);
        loaded.AdvanceDays(1.0);
        Assert.True(loaded.Fleet[0].ConditionPercent >= 95.0);
    }

    [Fact]
    public void RouteCompetitionAndCodeshareAlliance_EliminatePenaltyAndBoostShare()
    {
        var s = new AirlineSession(startHubIcao: "KJFK", mode: AirlineGameMode.Sandbox, seed: 500);
        // GlobalAir Group (GL) already operates KJFK-EGLL
        Assert.True(s.OpenRoute("KJFK", "EGLL").Accepted);
        int rid = s.Routes[0].Id;

        var before = s.GetRouteCompetition(rid);
        Assert.True(before.RivalCount >= 1);
        Assert.True(before.AvgRivalFareUsd > 0);
        Assert.True(before.PlayerSharePercent < 100.0);

        Assert.True(s.SignCodeshareAlliance("GL").Accepted);
        Assert.Equal("GL", s.AlliedRivalCode);
        var after = s.GetRouteCompetition(rid);
        Assert.True(after.PlayerSharePercent > before.PlayerSharePercent);
        Assert.Equal(100.0, after.PlayerSharePercent);

        Assert.True(s.CancelAlliance().Accepted);
        Assert.Null(s.AlliedRivalCode);
    }

    [Fact]
    public void HubConnectivityBonus_ScalesUpToMax24Percent()
    {
        var s = new AirlineSession(startHubIcao: "MMMX", mode: AirlineGameMode.Sandbox, seed: 600);
        Assert.Equal(0.0, s.GetHubConnectivityBonus("MMMX", "KJFK"), 6);

        string[] dests = { "KJFK", "KLAX", "KMIA", "MPTO", "SKBO", "SPJC", "LEMD", "KATL" };
        foreach (var d in dests)
            Assert.True(s.OpenRoute("MMMX", d).Accepted);

        Assert.Equal(0.24, s.GetHubConnectivityBonus("MMMX", "KJFK"), 6);
    }

    [Fact]
    public void OptimizeRoutePricing_AndOptimizeAllRoutesPricing_AdjustFares()
    {
        var s = new AirlineSession(startHubIcao: "KJFK", model: BusinessModel.LowCost, seed: 700);
        s.OpenRoute("KJFK", "EGLL", economyPrice: 2000, businessPrice: 6000, cargoRate: 9999);
        s.OpenRoute("KJFK", "LEMD", economyPrice: 50, businessPrice: 120, cargoRate: 25);

        int r1 = s.Routes[0].Id;
        Assert.True(s.OptimizeRoutePricing(r1).Accepted);
        Assert.True(s.Routes[0].EconomyPriceUsd < 2000);
        Assert.True(s.Routes[0].BusinessPriceUsd < 6000);

        Assert.True(s.OptimizeAllRoutesPricing().Accepted);
        Assert.True(s.Routes[1].EconomyPriceUsd > 150);
    }

    [Fact]
    public void Scenarios_NewEntriesExistAndSaveJsonRoundtripsNewFields()
    {
        Assert.Equal("OMDB", WorldCatalog.Scenarios[6].StartHubIcao);
        Assert.Equal("RJTT", WorldCatalog.Scenarios[7].StartHubIcao);
        Assert.Equal("KJFK", WorldCatalog.Scenarios[8].StartHubIcao);
        Assert.Equal(600_000_000, WorldCatalog.Scenarios[8].TargetValuationUsd);

        var s = new AirlineSession(startHubIcao: "OMDB", scenario: WorldCatalog.Scenarios[6], seed: 812);
        s.BuyAirportSlots("OMDB");
        s.SetServiceLevel(ServiceLevel.Premium);
        s.SetAutoMaintenance(true);
        s.SetAircraftCabin(s.Fleet[0].Id, CabinConfig.Premium);
        s.SignCodeshareAlliance("EU");
        s.AdvanceDays(2.0);

        string json = s.ExportSaveJson();
        var loaded = AirlineSession.LoadFromSaveJson(json);

        Assert.Equal(ServiceLevel.Premium, loaded.ServiceLevel);
        Assert.True(loaded.AutoMaintenanceEnabled);
        Assert.Equal("EU", loaded.AlliedRivalCode);
        Assert.Equal(CabinConfig.Premium, loaded.Fleet[0].Cabin);
        Assert.Equal(4, loaded.PurchasedSlots["OMDB"]);
        Assert.Equal(s.OnTimeRatePercent, loaded.OnTimeRatePercent, 4);

        // Ensure old save files missing all new fields load cleanly
        var legacy = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
        legacy.Remove("PurchasedSlots");
        legacy.Remove("ServiceLevel");
        legacy.Remove("AutoMaintenanceEnabled");
        legacy.Remove("OnTimeRatePercent");
        legacy.Remove("AlliedRivalCode");
        var legacyLoaded = AirlineSession.LoadFromSaveJson(legacy.ToJsonString());
        Assert.Equal(ServiceLevel.Estandar, legacyLoaded.ServiceLevel);
        Assert.False(legacyLoaded.AutoMaintenanceEnabled);
        Assert.Null(legacyLoaded.AlliedRivalCode);
        Assert.Equal(96.0, legacyLoaded.OnTimeRatePercent, 4);
    }
}
