using System;
using System.IO;
using System.Linq;
using MiniMetro.Simulation;
using Xunit;

namespace MiniMetro.Simulation.Tests;

public sealed class MiniMetroTests
{
    [Fact]
    public void CityCatalog_HasTwentyUniqueValidCities()
    {
        Assert.Equal(20, CityCatalog.Cities.Count);
        var ids = CityCatalog.Cities.Select(c => c.Id).Distinct().ToList();
        Assert.Equal(20, ids.Count);

        foreach (var city in CityCatalog.Cities)
        {
            Assert.False(string.IsNullOrWhiteSpace(city.Name));
            Assert.False(string.IsNullOrWhiteSpace(city.Country));
            Assert.True(city.InitialLines >= 2 && city.InitialLines <= city.MaxLines);
            Assert.Equal(8, city.MaxLines);
            Assert.True(city.InitialLocomotives >= 3);
            Assert.True(city.InitialTunnels >= 2);
            Assert.True(city.InitialStations.Count >= 3);
            Assert.True(city.WaterRivers.Count >= 1);
            Assert.Equal(45f, city.OvercrowdSeconds);

            // Initial stations must be inside visible world bounds and not sit inside water
            foreach (var st in city.InitialStations)
            {
                Assert.InRange(st.X, 40f, CityCatalog.WorldWidth - 40f);
                Assert.InRange(st.Y, 40f, CityCatalog.WorldHeight - 40f);
                Assert.False(
                    Geometry2D.IsPointInAnyWater(new Vec2f(st.X, st.Y), city.WaterRivers, 4f),
                    $"Station in {city.Name} at ({st.X},{st.Y}) should be on dry land.");
            }
        }
    }

    [Fact]
    public void Tokyo_HasShinkansenEnabled_AndManaguaHasXolotlanAndLagoons()
    {
        var tokyo = CityCatalog.GetById("tokyo");
        Assert.True(tokyo.HasShinkansen);
        var tokyoSession = new MetroSession(tokyo, GameMode.Normal, 1);
        Assert.True(tokyoSession.AvailableExpressTrains >= 1);

        var osaka = CityCatalog.GetById("osaka");
        Assert.True(osaka.HasShinkansen);
        var osakaSession = new MetroSession(osaka, GameMode.Normal, 2);
        Assert.True(osakaSession.AvailableExpressTrains >= 1);

        var managua = CityCatalog.GetById("managua");
        Assert.Contains(managua.WaterRivers, w => w.Id == "xolotlan");
        Assert.Contains(managua.WaterRivers, w => w.Id == "tiscapa");
        Assert.Contains(managua.WaterRivers, w => w.Id == "asososca");

        var istanbul = CityCatalog.GetById("istanbul");
        Assert.Contains(istanbul.WaterRivers, w => w.Id == "bosphorus");
        Assert.Contains(istanbul.WaterRivers, w => w.Id == "golden_horn");
    }

    [Fact]
    public void LineCreation_AutoAssignsLocomotive_AndMarksLineActive()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 10);
        int initLocos = session.AvailableLocomotives;
        bool ok = session.ConnectStations(0, 1, 2);

        Assert.True(ok);
        var line = session.GetLine(0)!;
        Assert.True(line.Active);
        Assert.Equal(new[] { 1, 2 }, line.StationIds);
        Assert.Single(line.Trains);
        Assert.Equal(initLocos - 1, session.AvailableLocomotives);
    }

    [Fact]
    public void LineExtension_WorksAtBothEnds()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 10);
        var s4 = session.ForceAddStationForTesting(600, 300, StationShape.Star);
        var s5 = session.ForceAddStationForTesting(1250, 420, StationShape.Cross);

        Assert.True(session.ConnectStations(0, 1, 2));
        Assert.True(session.ConnectStations(0, 2, s5.Id)); // extend end
        Assert.True(session.ConnectStations(0, 1, s4.Id)); // extend start

        var line = session.GetLine(0)!;
        Assert.Equal(new[] { s4.Id, 1, 2, s5.Id }, line.StationIds);
        Assert.False(line.IsLoop);
        Assert.Equal(3, line.SegmentCount);
    }

    [Fact]
    public void LineInsertion_InsertsStationOnSegment()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 11);
        var mid = session.ForceAddStationForTesting(920, 330, StationShape.Diamond);

        Assert.True(session.ConnectStations(0, 1, 2));
        Assert.True(session.InsertStationOnSegment(0, 0, mid.Id));

        var line = session.GetLine(0)!;
        Assert.Equal(new[] { 1, mid.Id, 2 }, line.StationIds);
        Assert.Equal(2, line.SegmentCount);
    }

    [Fact]
    public void LineLoop_ClosesWhenConnectingOppositeEndpoints()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 12);
        Assert.True(session.ConnectStations(0, 1, 2));
        Assert.True(session.ConnectStations(0, 2, 3));
        Assert.True(session.ConnectStations(0, 3, 1));

        var line = session.GetLine(0)!;
        Assert.True(line.IsLoop);
        Assert.Equal(3, line.SegmentCount);
    }

    [Fact]
    public void RiverCrossing_ConsumesAndRefundsTunnelsAccurately()
    {
        var london = CityCatalog.GetById("london");
        var session = new MetroSession(london, GameMode.Normal, 13);
        int initTunnels = session.AvailableTunnels;

        // Station 1 (Circle, y=310) north of Thames -> Station 3 (Square, y=620) south of Thames
        int cost = session.PreviewWaterCrossings(1, 3);
        Assert.True(cost >= 1);

        Assert.True(session.ConnectStations(0, 1, 3));
        Assert.Equal(initTunnels - cost, session.AvailableTunnels);
        Assert.Equal(cost, session.UsedTunnels);

        Assert.True(session.RemoveSegment(0, 1, 3));
        Assert.Equal(initTunnels, session.AvailableTunnels);
        Assert.Equal(0, session.UsedTunnels);
    }

    [Fact]
    public void RiverCrossing_RejectsConnectionWhenNoTunnelsRemain()
    {
        var london = CityCatalog.GetById("london");
        var session = new MetroSession(london, GameMode.Normal, 14);

        // Exhaust tunnels by crossing river repeatedly with multiple lines
        var n1 = session.ForceAddStationForTesting(400, 300, StationShape.Circle);
        var s1 = session.ForceAddStationForTesting(400, 700, StationShape.Square);
        var n2 = session.ForceAddStationForTesting(1100, 300, StationShape.Triangle);
        var s2 = session.ForceAddStationForTesting(1100, 700, StationShape.Star);

        Assert.True(session.ConnectStations(0, 1, 3));     // -1 (2 left)
        Assert.True(session.ConnectStations(1, n1.Id, s1.Id)); // -1 (1 left)
        Assert.True(session.ConnectStations(2, n2.Id, s2.Id)); // -1 (0 left)
        Assert.Equal(0, session.AvailableTunnels);

        // Unlock a 4th line? No, test extending line 0 from south station 3 to north station 2
        bool blocked = session.ConnectStations(0, 3, 2);
        Assert.False(blocked);
        Assert.Equal(0, session.AvailableTunnels);
    }

    [Fact]
    public void DirectRouting_BoardsAndDeliversPassenger()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 15);
        // Clear initial passengers for deterministic verification
        foreach (var s in session.Stations) s.Passengers.Clear();

        var st1 = session.GetStation(1)!; // Circle
        var st2 = session.GetStation(2)!; // Triangle
        session.ForceSpawnPassengerForTesting(st1.Id, StationShape.Triangle);

        Assert.True(session.ConnectStations(0, st1.Id, st2.Id));

        int deliveredEvents = 0;
        session.DeliveredEvent += (_, _, _) => deliveredEvents++;

        // Simulate enough time for train to travel back and forth and deliver
        session.Tick(12f);

        Assert.True(session.DeliveredCount >= 1);
        Assert.True(deliveredEvents >= 1);
        Assert.Empty(st1.Passengers);
    }

    [Fact]
    public void MultiHopBfsRouting_TransfersPassengerAcrossTwoLines()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 16);
        // Stop natural spawning interference by testing in Creative (still runs full BFS!)
        var creative = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Creative, 16);
        foreach (var s in creative.Stations) s.Passengers.Clear();

        // Topology: L0 connects Circle(1) <-> Square(3); L1 connects Square(3) <-> Star(4)
        // Passenger at Circle(1) wants Star(4) -> must board L0, alight/transfer at Square(3), board L1, deliver at Star(4)!
        var stCircle = creative.GetStation(1)!;
        var stTriangle = creative.GetStation(2)!;
        var stSquare = creative.GetStation(3)!;
        // Make sure no other station has Star shape
        stTriangle.Shape = StationShape.Circle;
        var stStar = creative.AddCreativeStation(1250, 620, StationShape.Star)!;

        // Verify BFS distances from Circle to Star
        Assert.True(creative.ConnectStations(0, stCircle.Id, stSquare.Id));
        Assert.True(creative.ConnectStations(1, stSquare.Id, stStar.Id));

        var dists = creative.ComputeDistancesToShape(StationShape.Star);
        Assert.Equal(0, dists[stStar.Id]);
        Assert.Equal(1, dists[stSquare.Id]);
        Assert.Equal(2, dists[stCircle.Id]);

        creative.ForceSpawnPassengerForTesting(stCircle.Id, StationShape.Star);
        int starDelivered = 0;
        creative.DeliveredEvent += (_, shape, _) =>
        {
            if (shape == StationShape.Star) starDelivered++;
        };
        creative.Tick(25f);

        Assert.True(starDelivered >= 1);
        Assert.True(creative.DeliveredCount >= 1);
    }

    [Fact]
    public void CarriageUpgrade_IncreasesTrainCapacityBySix_UpToMaxThreeExtra()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Creative, 17);
        Assert.True(session.ConnectStations(0, 1, 2));
        var train = session.GetLine(0)!.Trains[0];

        Assert.Equal(6, train.Capacity);
        Assert.True(session.AddCarriageToTrain(train.Id));
        Assert.Equal(12, train.Capacity);
        Assert.True(session.AddCarriageToTrain(train.Id));
        Assert.Equal(18, train.Capacity);
        Assert.True(session.AddCarriageToTrain(train.Id));
        Assert.Equal(24, train.Capacity);
        Assert.False(session.AddCarriageToTrain(train.Id)); // capped at 3 extra carriages
        Assert.Equal(24, train.Capacity);
    }

    [Fact]
    public void InterchangeUpgrade_DoublesStationCapacityFromSixToTwelve()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Creative, 18);
        var st = session.GetStation(1)!;
        Assert.Equal(6, st.Capacity);

        Assert.True(session.UpgradeStationToInterchange(st.Id));
        Assert.True(st.HasInterchange);
        Assert.Equal(12, st.Capacity);
        Assert.False(session.UpgradeStationToInterchange(st.Id)); // already upgraded
    }

    [Fact]
    public void Shinkansen_Has165SpeedMultiplier_AndSkipsExpressBypassStations()
    {
        var session = new MetroSession(CityCatalog.GetById("tokyo"), GameMode.Creative, 19);
        foreach (var s in session.Stations) s.Passengers.Clear();

        var st1 = session.GetStation(1)!;
        var st2 = session.GetStation(2)!;
        var st3 = session.GetStation(3)!;
        st2.ExpressBypass = true;
        // Put a passenger at bypassed station st2 wanting st3
        session.ForceSpawnPassengerForTesting(st2.Id, st3.Shape);

        // Build line 1 -> 2 -> 3 and place a Shinkansen
        Assert.True(session.ConnectStations(0, st1.Id, st2.Id));
        Assert.True(session.ConnectStations(0, st2.Id, st3.Id));
        // Clear auto normal train and add Shinkansen
        session.ClearLine(0);
        Assert.True(session.ConnectStations(0, st1.Id, st2.Id));
        Assert.True(session.ConnectStations(0, st2.Id, st3.Id));
        var line = session.GetLine(0)!;
        line.Trains.Clear();
        Assert.True(session.AddLocomotiveToLine(0, preferShinkansen: true));
        var shinkansen = line.Trains[0];

        Assert.True(shinkansen.IsShinkansen);
        Assert.Equal(1.65f, shinkansen.SpeedMultiplier);

        // Run train through st2 (bypassed) -> should NOT pick up any passenger at st2
        int pickupsAtBypassed = 0;
        session.PickupEvent += (stationId, _, _) =>
        {
            if (stationId == st2.Id) pickupsAtBypassed++;
        };
        session.Tick(4f);
        Assert.Equal(0, pickupsAtBypassed);
        Assert.True(st2.Passengers.Count >= 1);
        Assert.Equal(0, session.DeliveredCount);
    }

    [Fact]
    public void Overcrowd_TriggersGameOverInNormalMode()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 20);
        var st = session.GetStation(1)!;
        st.Passengers.Clear();
        for (int i = 0; i < 8; i++) st.Passengers.Add(StationShape.Triangle);

        bool eventFired = false;
        session.GameOverEvent += (_, _, _) => eventFired = true;

        // OvercrowdSeconds is 45f; tick slightly past 45s without connecting lines
        session.Tick(46f);

        Assert.True(session.GameOver);
        Assert.True(eventFired);
    }

    [Fact]
    public void Overcrowd_IsImmuneToGameOverInEndlessMode()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Endless, 21);
        var st = session.GetStation(1)!;
        st.Passengers.Clear();
        for (int i = 0; i < 10; i++) st.Passengers.Add(StationShape.Triangle);

        session.Tick(70f);
        Assert.False(session.GameOver);
    }

    [Fact]
    public void Overcrowd_IsImmuneToGameOverInCreativeMode()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Creative, 22);
        var st = session.GetStation(1)!;
        st.Passengers.Clear();
        for (int i = 0; i < 10; i++) st.Passengers.Add(StationShape.Triangle);

        session.Tick(70f);
        Assert.False(session.GameOver);
    }

    [Fact]
    public void ExtremeMode_BlocksDeletingClearingAndUndo()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Extreme, 23);
        Assert.True(session.ConnectStations(0, 1, 2));
        Assert.False(session.CanUndo);
        Assert.False(session.RemoveSegment(0, 1, 2));
        Assert.False(session.RemoveEndpoint(0, 2));
        Assert.False(session.ClearLine(0));
        Assert.False(session.Undo());
        Assert.Equal(new[] { 1, 2 }, session.GetLine(0)!.StationIds);
    }

    [Fact]
    public void NormalMode_UndoRestoresTopologyAndTunnels()
    {
        var session = new MetroSession(CityCatalog.GetById("london"), GameMode.Normal, 24);
        int initTunnels = session.AvailableTunnels;

        Assert.True(session.ConnectStations(0, 1, 3)); // crosses Thames
        Assert.Equal(initTunnels - 1, session.AvailableTunnels);
        Assert.True(session.CanUndo);

        Assert.True(session.Undo());
        Assert.Empty(session.GetLine(0)!.StationIds);
        Assert.Equal(initTunnels, session.AvailableTunnels);
        Assert.Equal(0, session.UsedTunnels);
    }

    [Theory]
    [InlineData(WeeklyUpgradeType.NewLine)]
    [InlineData(WeeklyUpgradeType.Carriage)]
    [InlineData(WeeklyUpgradeType.Tunnels)]
    [InlineData(WeeklyUpgradeType.Interchange)]
    [InlineData(WeeklyUpgradeType.ExpressTrain)]
    public void WeeklyUpgrade_GrantsBaseLocomotiveAndSelectedBonus(WeeklyUpgradeType bonus)
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 25);
        int baseLocos = session.AvailableLocomotives;
        int baseLines = session.UnlockedLineCount;
        int baseCarriages = session.AvailableCarriages;
        int baseTunnels = session.AvailableTunnels;
        int baseInterchanges = session.AvailableInterchanges;
        int baseExpress = session.AvailableExpressTrains;

        session.ForceGrantUpgradeForTesting(bonus);
        Assert.True(session.ApplyWeeklyUpgrade(bonus));
        Assert.Null(session.PendingUpgrade);
        Assert.Equal(baseLocos + 1, session.AvailableLocomotives);

        switch (bonus)
        {
            case WeeklyUpgradeType.NewLine:
                Assert.Equal(baseLines + 1, session.UnlockedLineCount);
                break;
            case WeeklyUpgradeType.Carriage:
                Assert.Equal(baseCarriages + 1, session.AvailableCarriages);
                break;
            case WeeklyUpgradeType.Tunnels:
                Assert.Equal(baseTunnels + 2, session.AvailableTunnels);
                break;
            case WeeklyUpgradeType.Interchange:
                Assert.Equal(baseInterchanges + 1, session.AvailableInterchanges);
                break;
            case WeeklyUpgradeType.ExpressTrain:
                Assert.Equal(baseExpress + 1, session.AvailableExpressTrains);
                break;
        }
    }

    [Fact]
    public void WeeklyUpgrade_TriggersAutomaticallyOnSundayTransition()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Endless, 26);
        WeeklyUpgradeOffer? offer = null;
        session.WeeklyUpgradeReadyEvent += o => offer = o;

        // 7 days * 12s = 84s per week
        session.Tick(85f);

        Assert.NotNull(offer);
        Assert.NotNull(session.PendingUpgrade);
        Assert.Equal(2, offer!.WeekNumber);
        Assert.Equal(1, offer.BaseLocomotives);
    }

    [Fact]
    public void Determinism_SameSeedProducesIdenticalState()
    {
        var city = CityCatalog.GetById("paris");
        var a = new MetroSession(city, GameMode.Endless, 777);
        var b = new MetroSession(city, GameMode.Endless, 777);

        a.ConnectStations(0, 1, 2);
        b.ConnectStations(0, 1, 2);
        a.Tick(35f);
        b.Tick(35f);

        Assert.Equal(a.Stations.Count, b.Stations.Count);
        Assert.Equal(a.DeliveredCount, b.DeliveredCount);
        Assert.Equal(a.TotalPassengersSpawned, b.TotalPassengersSpawned);
        for (int i = 0; i < a.Stations.Count; i++)
        {
            Assert.Equal(a.Stations[i].X, b.Stations[i].X);
            Assert.Equal(a.Stations[i].Y, b.Stations[i].Y);
            Assert.Equal(a.Stations[i].Shape, b.Stations[i].Shape);
        }
    }

    [Fact]
    public void ScoreStore_PersistsRecordsPerCityAndModeAsJson()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"minimetro_test_{Guid.NewGuid():N}.json");
        try
        {
            var store = new MetroScoreStore();
            bool r1 = store.RecordResult("managua", GameMode.Normal, 142, 4, 2);
            bool r2 = store.RecordResult("managua", GameMode.Normal, 95, 2, 5);
            bool r3 = store.RecordResult("london", GameMode.Extreme, 210, 5, 1);

            Assert.True(r1);
            Assert.False(r2);
            Assert.True(r3);

            store.SaveToFile(tempPath);
            var loaded = MetroScoreStore.LoadFromFile(tempPath);

            var managuaNormal = loaded.GetEntry("managua", GameMode.Normal);
            Assert.Equal(142, managuaNormal.BestDelivered);
            Assert.Equal(2, managuaNormal.GamesPlayed);
            Assert.Equal(4, managuaNormal.BestWeeks);

            var londonExtreme = loaded.GetEntry("london", GameMode.Extreme);
            Assert.Equal(210, londonExtreme.BestDelivered);
            Assert.Equal(1, londonExtreme.GamesPlayed);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void CreativeMode_CanAddStationAndCycleShape_AndBlockedInNormal()
    {
        var normal = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Normal, 28);
        Assert.Null(normal.AddCreativeStation(900, 400, StationShape.Gem));
        Assert.False(normal.CycleCreativeStationShape(1));

        var creative = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Creative, 28);
        var added = creative.AddCreativeStation(900, 400, StationShape.Gem);
        Assert.NotNull(added);
        Assert.Equal(StationShape.Gem, added!.Shape);
        Assert.True(creative.CycleCreativeStationShape(added.Id));
        Assert.Equal(StationShape.Circle, added.Shape);
    }

    [Fact]
    public void UndoStack_IsCappedAtTwentySnapshots()
    {
        var session = new MetroSession(CityCatalog.GetById("madrid"), GameMode.Creative, 29);
        for (int i = 0; i < 25; i++)
        {
            session.ConnectStations(0, 1, 2);
            session.RemoveSegment(0, 1, 2);
        }
        Assert.Equal(MetroSession.MaxUndoDepth, session.UndoDepth);
    }

    [Fact]
    public void StationAlertLevel_ProgressesThroughThreeLevels_ForNormalStation()
    {
        var st = new StationNode { Id = 1, X = 100, Y = 100, Shape = StationShape.Circle, HasInterchange = false };
        const float limit = 45f;

        // 0..3 passengers -> None
        st.Passengers.AddRange([StationShape.Triangle, StationShape.Triangle, StationShape.Square]);
        Assert.Equal(StationAlertLevel.None, st.GetAlertLevel(limit));

        // 4/6 passengers -> Level 1 (WarningSpin)
        st.Passengers.Add(StationShape.Square);
        Assert.Equal(StationAlertLevel.WarningSpin, st.GetAlertLevel(limit));

        // 8/6 passengers (Capacity + 2) -> Level 2 (EscalatingMediumBlink)
        st.Passengers.AddRange([StationShape.Triangle, StationShape.Square, StationShape.Triangle, StationShape.Square]);
        Assert.Equal(StationAlertLevel.EscalatingMediumBlink, st.GetAlertLevel(limit));

        // Timer at 30% also triggers Level 2 even with 7/6
        st.Passengers.RemoveAt(st.Passengers.Count - 1);
        st.OvercrowdTimer = limit * 0.30f;
        Assert.Equal(StationAlertLevel.EscalatingMediumBlink, st.GetAlertLevel(limit));

        // Timer at 66% -> Level 3 (CriticalIntenseBlink)
        st.OvercrowdTimer = limit * 0.66f;
        Assert.Equal(StationAlertLevel.CriticalIntenseBlink, st.GetAlertLevel(limit));

        // 10/6 (Capacity + 4) -> Level 3 even with timer = 0
        st.OvercrowdTimer = 0f;
        st.Passengers.AddRange([StationShape.Triangle, StationShape.Square, StationShape.Triangle]);
        Assert.Equal(StationAlertLevel.CriticalIntenseBlink, st.GetAlertLevel(limit));
    }

    [Fact]
    public void StationAlertLevel_ScalesWithInterchangeCapacity()
    {
        var st = new StationNode { Id = 2, X = 200, Y = 200, Shape = StationShape.Square, HasInterchange = true };
        const float limit = 45f;

        for (int i = 0; i < 7; i++) st.Passengers.Add(StationShape.Circle);
        Assert.Equal(StationAlertLevel.None, st.GetAlertLevel(limit));

        // 8/12 (2/3 of Interchange capacity) -> WarningSpin
        st.Passengers.Add(StationShape.Circle);
        Assert.Equal(StationAlertLevel.WarningSpin, st.GetAlertLevel(limit));

        while (st.Passengers.Count < 14) st.Passengers.Add(StationShape.Circle); // Capacity + 2
        Assert.Equal(StationAlertLevel.EscalatingMediumBlink, st.GetAlertLevel(limit));

        while (st.Passengers.Count < 16) st.Passengers.Add(StationShape.Circle); // Capacity + 4
        Assert.Equal(StationAlertLevel.CriticalIntenseBlink, st.GetAlertLevel(limit));
    }
}
