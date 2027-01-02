using System;
using System.IO;
using System.Linq;
using RailDispatch.Simulation;
using Xunit;

namespace RailDispatch.Simulation.Tests;

public class RailDispatchTests
{
    [Fact]
    public void NetworkCatalog_ContainsEightUniqueNetworks()
    {
        Assert.Equal(8, NetworkCatalog.Networks.Count);
        var ids = NetworkCatalog.Networks.Select(n => n.Id).Distinct().ToList();
        Assert.Equal(8, ids.Count);

        foreach (var net in NetworkCatalog.Networks)
        {
            Assert.True(net.WorldWidth >= 1200);
            Assert.True(net.WorldHeight >= 720);
            Assert.True(net.TargetDeliveries >= 5);
            Assert.True(net.Timetable.Count >= net.TargetDeliveries);
        }
    }

    [Fact]
    public void AllNetworks_HaveStationsPortalsAndValidReferences()
    {
        foreach (var net in NetworkCatalog.Networks)
        {
            var nodeIds = net.Nodes.Select(n => n.Id).ToHashSet();
            var trackIds = net.Tracks.Select(t => t.Id).ToHashSet();

            Assert.True(net.Nodes.Count(n => n.Kind == NodeKind.Station) >= 2, $"{net.Id}: needs >= 2 stations");
            Assert.True(net.Nodes.Any(n => n.IsEntryPortal), $"{net.Id}: needs entry portal");
            Assert.True(net.Nodes.Any(n => n.IsExitPortal), $"{net.Id}: needs exit portal");
            Assert.True(net.Signals.Count >= 2, $"{net.Id}: needs signals");

            foreach (var tr in net.Tracks)
            {
                Assert.Contains(tr.FromNodeId, nodeIds);
                Assert.Contains(tr.ToNodeId, nodeIds);
                Assert.True(tr.TotalLength > 40.0, $"{net.Id}/{tr.Id}: invalid length");
                Assert.True(tr.SpeedLimit >= 60.0);
            }

            foreach (var sig in net.Signals)
            {
                Assert.Contains(sig.NodeId, nodeIds);
                Assert.Contains(sig.ProtectedTrackId, trackIds);
                if (!string.IsNullOrEmpty(sig.ApproachTrackId))
                {
                    Assert.Contains(sig.ApproachTrackId, trackIds);
                }
            }
        }
    }

    [Fact]
    public void AllNetworks_AreConnectedAndTimetableRoutesAreReachable()
    {
        foreach (var net in NetworkCatalog.Networks)
        {
            var session = new RailSession(net, GameMode.Campaign);
            var exits = net.Nodes.Where(n => n.IsExitPortal).ToList();

            // Every entry portal reaches at least one exit portal
            foreach (var entry in net.Nodes.Where(n => n.IsEntryPortal))
            {
                Assert.True(exits.Any(ex => session.CanReachNode(entry.Id, ex.Id)),
                    $"{net.Id}: entry {entry.Id} cannot reach any exit");
            }

            // Every timetable entry can reach its target exit portal
            foreach (var tt in net.Timetable)
            {
                Assert.True(session.CanReachNode(tt.EntryPortalId, tt.ExitPortalId),
                    $"{net.Id}/{tt.Id}: cannot reach exit {tt.ExitPortalId} from {tt.EntryPortalId}");
            }

            // Every unlocked non-exit node has at least one unlocked outgoing track
            foreach (var node in net.Nodes.Where(n => !n.IsExitPortal))
            {
                bool hasUnlockedOut = node.OutgoingTrackIds.Any(id => session.GetTrack(id)!.IsUnlocked);
                Assert.True(hasUnlockedOut, $"{net.Id}/{node.Id}: dead end node");
            }
        }
    }

    [Fact]
    public void TrackSplineSampling_ProducesValidNormalizedTangents()
    {
        var net = NetworkCatalog.GetById("cruce_del_rio");
        foreach (var tr in net.Tracks)
        {
            for (double f = 0.0; f <= 1.0; f += 0.25)
            {
                var (pos, tan) = tr.SampleAtDistance(tr.TotalLength * f);
                Assert.False(double.IsNaN(pos.X) || double.IsNaN(pos.Y));
                Assert.InRange(tan.Length, 0.99, 1.01);
            }
        }
    }

    [Fact]
    public void Train_SpawnsOnTimetableScheduleWithCorrectSpec()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        Assert.Empty(session.Trains);

        session.Update(2.0);
        Assert.Single(session.Trains);
        var train = session.Trains[0];
        Assert.Equal("CER-101", train.Callsign);
        Assert.Equal(TrainType.Commuter, train.Type);
        Assert.Equal(TrainSpec.Catalog[TrainType.Commuter].CarsCount, train.CarsCount);
        Assert.True(train.Trail.Count > 2);
    }

    [Fact]
    public void Train_AcceleratesAndRespectsTrackSpeedLimit()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        var entry = new TimetableEntry
        {
            Id = "test_exp",
            Callsign = "EXP-T",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 30
        };
        var train = session.TrySpawnTrain(entry)!;
        double initialSpeed = train.Speed;

        session.Update(2.0);
        var track = session.GetTrack(train.CurrentTrackId)!;
        Assert.True(train.Speed > initialSpeed);
        Assert.True(train.Speed <= track.SpeedLimit + 0.5);
    }

    [Fact]
    public void Train_StopsAtRedSignal()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        session.Network.Timetable.Clear();
        var sig = session.GetSignal("sig_j1_m")!;
        sig.Aspect = SignalAspect.Red;

        var entry = new TimetableEntry
        {
            Id = "hold_test",
            Callsign = "CER-H",
            Type = TrainType.Commuter,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 40
        };
        var train = session.TrySpawnTrain(entry)!;

        // Advance enough time for train to reach red signal at end of t1
        for (int i = 0; i < 120; i++) session.Update(0.05);

        Assert.Equal("t1", train.CurrentTrackId);
        Assert.Equal(TrainState.StoppedAtSignal, train.State);
        Assert.Equal(0.0, train.Speed, 2);
        Assert.Equal("sig_j1_m", train.WaitingAtSignalId);
    }

    [Fact]
    public void YellowSignal_LimitsTrainToCautionSpeed()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        var sig = session.GetSignal("sig_j1_m")!;
        sig.Aspect = SignalAspect.Yellow;

        var train = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "y_test",
            Callsign = "EXP-Y",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 40
        })!;

        for (int i = 0; i < 40; i++) session.Update(0.05);
        var track = session.GetTrack("t1")!;
        Assert.True(train.TargetSpeed <= track.SpeedLimit * 0.55);
    }

    [Fact]
    public void ManualSignal_CyclesGreenYellowRedGreen()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        var sig = session.GetSignal("sig_j1_m")!;
        Assert.Equal(SignalAspect.Green, sig.Aspect);

        Assert.True(session.ToggleSignal("sig_j1_m"));
        Assert.Equal(SignalAspect.Yellow, sig.Aspect);

        Assert.True(session.ToggleSignal("sig_j1_m"));
        Assert.Equal(SignalAspect.Red, sig.Aspect);

        Assert.True(session.ToggleSignal("sig_j1_m"));
        Assert.Equal(SignalAspect.Green, sig.Aspect);
    }

    [Fact]
    public void AutoBlockSignal_UpdatesAspectFromOccupancy()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        Assert.True(session.PurchaseUpgrade(UpgradeKind.AutoSignal, "sig_j1_m"));

        var sig = session.GetSignal("sig_j1_m")!;
        Assert.True(sig.IsAutomatic);
        Assert.Equal(SignalAspect.Green, sig.Aspect);

        // Place train on downstream track (t_main2) -> Yellow
        var train = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "abs1",
            Callsign = "CER-A1",
            Type = TrainType.Commuter,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 40
        })!;
        train.CurrentTrackId = "t_main2";
        train.DistanceOnTrack = 50;
        session.Update(0.05);
        Assert.Equal(SignalAspect.Yellow, sig.Aspect);

        // Place train on protected track (t_main) -> Red
        train.CurrentTrackId = "t_main";
        train.DistanceOnTrack = 50;
        session.Update(0.05);
        Assert.Equal(SignalAspect.Red, sig.Aspect);

        // Switch j1 to empty passing loop (t_loop1) -> Green!
        Assert.True(session.ToggleJunction("j1"));
        Assert.Equal(SignalAspect.Green, sig.Aspect);
    }

    [Fact]
    public void JunctionToggle_RoutesTrainOntoSelectedBranch()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        var j1 = session.GetNode("j1")!;
        Assert.Equal(0, j1.ActiveBranchIndex);

        Assert.True(session.ToggleJunction("j1"));
        Assert.Equal(1, j1.ActiveBranchIndex);
        string expectedTrack = j1.OutgoingTrackIds[1]; // t_loop1

        var train = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "route_test",
            Callsign = "EXP-R",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 40
        })!;

        for (int i = 0; i < 100; i++)
        {
            session.Update(0.05);
            if (train.CurrentTrackId != "t1") break;
        }
        Assert.Equal(expectedTrack, train.CurrentTrackId);
    }

    [Fact]
    public void CommuterStopsAndDwellsAtStation_ExpressSkips()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        session.Network.Timetable.Clear();
        var commuter = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "com1",
            Callsign = "CER-ST",
            Type = TrainType.Commuter,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            StopStationIds = new() { "sa" },
            SpawnTime = 0,
            TargetArrivalTime = 45
        })!;

        bool dwelled = false;
        for (int i = 0; i < 200; i++)
        {
            session.Update(0.05);
            if (commuter.State == TrainState.DwellingAtStation)
            {
                dwelled = true;
                Assert.Equal("sa", commuter.DwellingStationId);
                break;
            }
        }
        Assert.True(dwelled);

        // Wait for departure
        for (int i = 0; i < 140; i++) session.Update(0.05);
        Assert.Contains("sa", commuter.CompletedStops);

        // Express without stop skips station sa completely
        var session2 = new RailSession("valle_verde", GameMode.Campaign);
        session2.Network.Timetable.Clear();
        var express = session2.TrySpawnTrain(new TimetableEntry
        {
            Id = "exp1",
            Callsign = "EXP-SK",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 35
        })!;
        bool expDwelled = false;
        for (int i = 0; i < 240; i++)
        {
            session2.Update(0.05);
            if (express.State == TrainState.DwellingAtStation) expDwelled = true;
        }
        Assert.False(expDwelled);
    }

    [Fact]
    public void TrainDelivery_AwardsCreditsScoreAndPunctuality()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        int startCredits = session.Credits;
        session.TrySpawnTrain(new TimetableEntry
        {
            Id = "del1",
            Callsign = "EXP-D1",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 60,
            RewardBonus = 50
        });

        for (int i = 0; i < 600 && session.DeliveredCount == 0; i++)
        {
            session.Update(0.05);
        }

        Assert.Equal(1, session.DeliveredCount);
        Assert.Equal(1, session.OnTimeCount);
        Assert.Equal(100, session.PunctualityPercent);
        Assert.True(session.Credits > startCredits + 200);
        Assert.True(session.Score > 100);
    }

    [Fact]
    public void LateDelivery_LowersPunctualityRating()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        session.Network.Timetable.Clear();
        session.TrySpawnTrain(new TimetableEntry
        {
            Id = "late1",
            Callsign = "CRG-L",
            Type = TrainType.Freight,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 5.0 // unrealistically early -> guaranteed late
        });

        for (int i = 0; i < 900 && session.DeliveredCount == 0; i++)
        {
            session.Update(0.05);
        }

        Assert.Equal(1, session.DeliveredCount);
        Assert.Equal(0, session.OnTimeCount);
        Assert.True(session.PunctualityPercent < 80);
        Assert.True(session.TotalDelaySeconds > 10.0);
    }

    [Fact]
    public void CollisionDetection_TriggersOnOverlappingTrains()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        var a = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "ca",
            Callsign = "CER-A",
            Type = TrainType.Commuter,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 40
        })!;
        var b = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "cb",
            Callsign = "EXP-B",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe",
            SpawnTime = 0,
            TargetArrivalTime = 40
        })!;

        // Place both inside playable bounds at the exact same spot on t_main
        var track = session.GetTrack("t_main")!;
        var (pt, tan) = track.SampleAtDistance(track.TotalLength * 0.5);
        a.CurrentTrackId = "t_main";
        b.CurrentTrackId = "t_main";
        a.DistanceOnTrack = track.TotalLength * 0.5;
        b.DistanceOnTrack = track.TotalLength * 0.5;
        a.Trail.Clear();
        b.Trail.Clear();
        a.RecordHead(pt, tan);
        b.RecordHead(pt, tan);

        session.Update(0.05);

        Assert.Equal(1, session.CollisionCount);
        var events = session.DrainEvents();
        Assert.Contains(events, e => e.Kind == GameEventKind.Collision);
    }

    [Fact]
    public void ExceedingMaxCollisions_TriggersDefeat()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        var track = session.GetTrack("t_main")!;
        var (pt, tan) = track.SampleAtDistance(track.TotalLength * 0.5);

        for (int c = 0; c < session.Network.MaxCollisions; c++)
        {
            var a = session.TrySpawnTrain(new TimetableEntry { Id = $"a{c}", Callsign = $"A{c}", Type = TrainType.Commuter, EntryPortalId = "pw", ExitPortalId = "pe" })!;
            var b = session.TrySpawnTrain(new TimetableEntry { Id = $"b{c}", Callsign = $"B{c}", Type = TrainType.Commuter, EntryPortalId = "pw", ExitPortalId = "pe" })!;
            a.CurrentTrackId = "t_main";
            b.CurrentTrackId = "t_main";
            a.DistanceOnTrack = track.TotalLength * 0.5;
            b.DistanceOnTrack = track.TotalLength * 0.5;
            a.Trail.Clear();
            b.Trail.Clear();
            a.RecordHead(pt, tan);
            b.RecordHead(pt, tan);
            session.Update(0.05);
        }

        Assert.Equal(GameOutcome.Defeat, session.Outcome);
    }

    [Fact]
    public void EmergencyBrake_HaltsAndResumesAllTrains()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        session.Network.Timetable.Clear();
        var train = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "eb1",
            Callsign = "EXP-EB",
            Type = TrainType.Express,
            EntryPortalId = "pw",
            ExitPortalId = "pe"
        })!;
        session.Update(1.0);
        Assert.True(train.Speed > 10.0);

        session.SetEmergencyBrake(true);
        Assert.True(session.EmergencyBrakeActive);
        Assert.Equal(TrainState.EmergencyStopped, train.State);
        Assert.Equal(0.0, train.Speed);

        double frozenDist = train.DistanceOnTrack;
        session.Update(2.0);
        Assert.Equal(frozenDist, train.DistanceOnTrack, 3);

        session.SetEmergencyBrake(false);
        Assert.False(session.EmergencyBrakeActive);
        Assert.Equal(TrainState.Running, train.State);
        session.Update(1.0);
        Assert.True(train.DistanceOnTrack > frozenDist + 10.0);
    }

    [Fact]
    public void Upgrades_UnlockBypassSpeedAndPlatforms()
    {
        var net = NetworkCatalog.GetById("valle_verde").CloneForSession();
        var richNet = new NetworkDefinition
        {
            Id = net.Id, Name = net.Name, Region = net.Region, Subtitle = net.Subtitle,
            Nodes = net.Nodes, Tracks = net.Tracks, Signals = net.Signals, Timetable = net.Timetable,
            Terrain = net.Terrain, StartingCredits = 1500, TargetDeliveries = net.TargetDeliveries,
            UnlockableBypassTrackId = net.UnlockableBypassTrackId, BypassCost = 220,
            AutoSignalCost = 160, SpeedUpgradeCost = 280, PlatformUpgradeCost = 220
        };
        var session = new RailSession(richNet, GameMode.Campaign);
        var bypass = session.GetTrack("t_bypass")!;
        Assert.False(bypass.IsUnlocked);

        Assert.True(session.PurchaseUpgrade(UpgradeKind.BypassTrack));
        Assert.True(bypass.IsUnlocked);

        Assert.True(session.PurchaseUpgrade(UpgradeKind.SpeedModernization));
        Assert.Equal(1.20, session.SpeedMultiplier, 3);

        var st = session.GetNode("sa")!;
        int prevPlat = st.Platforms;
        double prevDwell = st.DefaultDwellSeconds;
        Assert.True(session.PurchaseUpgrade(UpgradeKind.PlatformCapacity));
        Assert.Equal(prevPlat + 1, st.Platforms);
        Assert.True(st.DefaultDwellSeconds < prevDwell);
    }

    [Fact]
    public void InsufficientCredits_BlocksUpgradePurchase()
    {
        var session = new RailSession("valle_verde", GameMode.Campaign);
        // Buy bypass (220) leaving 80 credits
        Assert.True(session.PurchaseUpgrade(UpgradeKind.BypassTrack));
        Assert.Equal(80, session.Credits);

        // Cannot afford ABS (160)
        Assert.False(session.PurchaseUpgrade(UpgradeKind.AutoSignal));
        var events = session.DrainEvents();
        Assert.Contains(events, e => e.Kind == GameEventKind.ErrorAlert);
    }

    [Fact]
    public void EndlessMode_SchedulesContinuousTrainsPastTarget()
    {
        var session = new RailSession("valle_verde", GameMode.Endless, seed: 42);
        int initialTimetable = session.Network.Timetable.Count;
        // Disable auto-collisions by routing every train away? Just test spawning well past initial timetable.
        for (int i = 0; i < 2000; i++)
        {
            // Keep signals green and clear collisions if random overlaps happen
            session.Update(0.05);
            if (session.Outcome == GameOutcome.Defeat) break;
            if (session.Network.Timetable.Count > initialTimetable) break;
        }
        Assert.True(session.Network.Timetable.Count > initialTimetable);
        Assert.NotEqual(GameOutcome.Victory, session.Outcome);
    }

    [Fact]
    public void CampaignVictory_AndProgressJsonRoundTrip()
    {
        var net = NetworkCatalog.GetById("valle_verde").CloneForSession();
        var fastNet = new NetworkDefinition
        {
            Id = net.Id, Name = net.Name, Region = net.Region, Subtitle = net.Subtitle,
            Nodes = net.Nodes, Tracks = net.Tracks, Signals = net.Signals, Timetable = new(),
            Terrain = net.Terrain, StartingCredits = 300, TargetDeliveries = 1, MaxCollisions = 3
        };
        var session = new RailSession(fastNet, GameMode.Campaign);
        session.TrySpawnTrain(new TimetableEntry
        {
            Id = "win1", Callsign = "EXP-W", Type = TrainType.Express,
            EntryPortalId = "pw", ExitPortalId = "pe", TargetArrivalTime = 60
        });

        for (int i = 0; i < 500 && session.Outcome == GameOutcome.Playing; i++)
        {
            session.Update(0.05);
        }
        Assert.Equal(GameOutcome.Victory, session.Outcome);

        string tmp = Path.Combine(Path.GetTempPath(), $"rail_dispatch_test_{Guid.NewGuid():N}.json");
        try
        {
            var progress = new CampaignProgress();
            progress.RecordCompletion("valle_verde", session.Score, session.PunctualityPercent, session.DeliveredCount, 1, 8);
            progress.SaveToFile(tmp);

            var loaded = CampaignProgress.LoadFromFile(tmp);
            Assert.Contains("valle_verde", loaded.CompletedNetworkIds);
            Assert.Equal(session.Score, loaded.BestScores["valle_verde"]);
            Assert.Equal(1, loaded.CurrentNetworkIndex);
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
        }
    }

    [Fact]
    public void Simulation_IsStrictlyDeterministic()
    {
        var s1 = new RailSession("cruce_del_rio", GameMode.Campaign, seed: 1337);
        var s2 = new RailSession("cruce_del_rio", GameMode.Campaign, seed: 1337);

        for (int i = 0; i < 300; i++)
        {
            s1.Update(0.05);
            s2.Update(0.05);
        }

        Assert.Equal(s1.ElapsedSeconds, s2.ElapsedSeconds, 6);
        Assert.Equal(s1.Credits, s2.Credits);
        Assert.Equal(s1.Score, s2.Score);
        Assert.Equal(s1.Trains.Count, s2.Trains.Count);
        for (int i = 0; i < s1.Trains.Count; i++)
        {
            Assert.Equal(s1.Trains[i].HeadPos.X, s2.Trains[i].HeadPos.X, 6);
            Assert.Equal(s1.Trains[i].HeadPos.Y, s2.Trains[i].HeadPos.Y, 6);
        }
    }

    [Fact]
    public void MultiCarPoses_FollowCurvedTrackAndMaintainSpacing()
    {
        var session = new RailSession("cruce_del_rio", GameMode.Campaign);
        var train = session.TrySpawnTrain(new TimetableEntry
        {
            Id = "pose1",
            Callsign = "CRG-P",
            Type = TrainType.Freight,
            EntryPortalId = "pw",
            ExitPortalId = "pe"
        })!;

        for (int i = 0; i < 200; i++) session.Update(0.05);

        var poses = train.GetCarPoses();
        Assert.Equal(train.CarsCount, poses.Count);
        Assert.True(poses[0].IsLocomotive);
        for (int i = 1; i < poses.Count; i++)
        {
            Assert.False(double.IsNaN(poses[i].Center.X) || double.IsNaN(poses[i].Center.Y));
            double dist = poses[i - 1].Center.DistanceTo(poses[i].Center);
            Assert.InRange(dist, 24.0, 42.0);
        }
    }
}
