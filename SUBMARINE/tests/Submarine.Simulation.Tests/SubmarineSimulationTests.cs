using Submarine.Simulation;

namespace Submarine.Simulation.Tests;

public sealed class SubmarineSimulationTests
{
    private static void StepSeconds(SubmarineSession session, double seconds)
    {
        int steps = (int)Math.Ceiling(seconds / SubmarineSession.FixedDt);
        for (int i = 0; i < steps; i++)
        {
            session.StepFixed(SubmarineSession.FixedDt);
        }
    }

    [Fact]
    public void Catalog_ContainsFourClassesFiveTheatersThreeAcademyAndEightMissions()
    {
        Assert.Equal(6, SubCatalog.Classes.Count);
        Assert.Equal(5, SubCatalog.Theaters.Count);
        Assert.Equal(3, SubCatalog.AcademyExercises.Count);
        Assert.Equal(8, SubCatalog.TacticalMissions.Count);

        foreach (var c in SubCatalog.Classes)
        {
            Assert.True(c.CrushDepthMeters > c.TestDepthMeters);
            Assert.True(c.TubeCount >= 4);
            Assert.True(c.MaxSpeedKnots > c.SilentMaxKnots);
        }
        foreach (var t in SubCatalog.Theaters)
        {
            Assert.True(t.ThermoclineBottomMeters > t.ThermoclineTopMeters);
            Assert.True(t.SeabedDepthMeters > t.ThermoclineBottomMeters);
            Assert.True(t.ThermoclineAttenuationDb >= 10.0);
        }
    }

    [Fact]
    public void Navigation_TurnsShortestArcAndChangesDepthAndSpeed()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap);
        s.SetTargetHeading(350.0); // desde 0° debe girar -10° (izquierda), no +350°
        s.SetTargetDepth(120.0);
        s.SetTelegraph(TelegraphSpeed.Estandar);

        StepSeconds(s, 15.0);
        Assert.InRange(s.Player.HeadingDeg, 349.0, 351.0);
        Assert.True(s.Player.DepthMeters > 80.0);
        Assert.True(s.Player.SpeedKnots > 15.0);
    }

    [Fact]
    public void Cavitation_TriggersAtHighSpeedShallow_AndRaisesNoise()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap);
        s.SetTargetDepth(25.0);
        s.SetTelegraph(TelegraphSpeed.Flanco);
        StepSeconds(s, 20.0);

        Assert.True(s.Player.IsCavitating);
        double shallowNoise = s.Player.OwnNoiseDb;

        s.SetTargetDepth(300.0);
        s.SetTelegraph(TelegraphSpeed.UnTercio);
        StepSeconds(s, 80.0);

        Assert.False(s.Player.IsCavitating);
        Assert.True(s.Player.OwnNoiseDb < shallowNoise - 25.0);
    }

    [Fact]
    public void Thermocline_AttenuatesPassiveSignalAcrossLayer()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap);
        var p = new Vec2(0, 0);
        var src = new Vec2(0, -2500);

        double sameSide = s.ComputePassiveSignalDb(p, 30.0, src, 10.0, 138.0);
        double crossLayer = s.ComputePassiveSignalDb(p, 150.0, src, 10.0, 138.0);

        Assert.Equal(s.Theater.ThermoclineAttenuationDb, sameSide - crossLayer, 3);
    }

    [Fact]
    public void ActivePing_GrantsFullTmaAndAlertsNearbyEscort()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap, mission: SubCatalog.TacticalMissions[0]);
        var res = s.EmitActivePing();

        Assert.True(res.Accepted);
        Assert.True(s.Player.ActivePingCooldown > 0.0);
        Assert.Contains(s.Contacts, c => c.TmaSolutionQuality >= 0.99 && c.DetectedPassive);
        Assert.Contains(s.Contacts, c => c.IsAlerted);

        // Cooldown blocks immediate second ping
        Assert.False(s.EmitActivePing().Accepted);
    }

    [Fact]
    public void PassiveTma_ImprovesOverTimeWhenContactDetected()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap, mission: SubCatalog.AcademyExercises[1]);
        s.SetTargetHeading(90.0);
        s.SetTelegraph(TelegraphSpeed.DosTercios);
        StepSeconds(s, 20.0);

        var target = s.Contacts.First(c => c.Designator == "M-01");
        Assert.True(target.DetectedPassive);
        Assert.True(target.TmaSolutionQuality > 0.25);
    }

    [Fact]
    public void CrushDepth_DamagesHullAndFloods_AndBilgePumpsDrain()
    {
        var s = new SubmarineSession(SubClassId.TypeViiC, TheaterId.GiukGap);
        s.DebugSetPlayer(s.Player with { DepthMeters = 260.0, TargetDepthMeters = 260.0 });
        StepSeconds(s, 5.0);

        Assert.True(s.Player.HullIntegrity < 100.0);
        Assert.True(s.Player.FloodingPercent > 0.0);

        double floodBefore = s.Player.FloodingPercent;
        s.SetTargetDepth(100.0);
        s.DebugSetPlayer(s.Player with { DepthMeters = 100.0, TargetDepthMeters = 100.0 });
        s.ToggleBilgePumps();
        StepSeconds(s, 4.0);
        Assert.True(s.Player.FloodingPercent < floodBefore);
    }

    [Fact]
    public void SeabedGrounding_ClampsDepthAndDamagesHullWhenMoving()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.NorthSea);
        s.DebugSetPlayer(s.Player with { DepthMeters = s.Theater.SeabedDepthMeters, TargetDepthMeters = s.Theater.SeabedDepthMeters, SpeedKnots = 8.0 });
        StepSeconds(s, 3.0);

        Assert.Equal(s.Theater.SeabedDepthMeters, s.Player.DepthMeters);
        Assert.True(s.Player.HullIntegrity < 100.0);
    }

    [Fact]
    public void DieselSub_DrainsBatteryAndOxygenSubmerged_AndRechargesOnSnorkel()
    {
        var s = new SubmarineSession(SubClassId.TypeViiC, TheaterId.GiukGap);
        s.DebugSetPlayer(s.Player with { DepthMeters = 80.0, TargetDepthMeters = 80.0, SpeedKnots = 6.0 });
        StepSeconds(s, 60.0);

        Assert.True(s.Player.BatteryPercent < 100.0);
        Assert.True(s.Player.OxygenPercent < 100.0);

        double batLow = s.Player.BatteryPercent;
        s.DebugSetPlayer(s.Player with { DepthMeters = 14.0, TargetDepthMeters = 14.0, SnorkelUp = true });
        StepSeconds(s, 20.0);
        Assert.True(s.Player.BatteryPercent > batLow);
    }

    [Fact]
    public void NuclearSub_MaintainsFullBatteryAndOxygen_AndRejectsSnorkel()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap);
        StepSeconds(s, 60.0);

        Assert.Equal(100.0, s.Player.BatteryPercent);
        Assert.Equal(100.0, s.Player.OxygenPercent);
        Assert.False(s.ToggleSnorkel().Accepted);
    }

    [Fact]
    public void Torpedo_HitsAndSinksEnemyTarget_AndTriggersTubeReload()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap, mission: SubCatalog.AcademyExercises[1]);
        s.DebugClearContacts();
        s.DebugAddContact(new ContactState(
            Id: 99, Designator: "M-01", Kind: ContactKind.Mercante, Allegiance: ContactAllegiance.Enemigo,
            Name: "Blanco", Position: new Vec2(0, -1000), HeadingDeg: 0, SpeedKnots: 0, DepthMeters: 6,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 140, IsAlerted: false, ActiveSonarPingTimer: 0,
            WeaponCooldown: 99, DetectedPassive: true, DetectedVisual: true, LastBearingDeg: 0,
            TmaSolutionQuality: 1.0, EstimatedPosition: new Vec2(0, -1000), EstimatedRangeMeters: 1000,
            EstimatedHeadingDeg: 0, EstimatedSpeedKnots: 0, TimeSinceDetected: 5));

        var fire = s.FireTorpedo(1, "M-01");
        Assert.True(fire.Accepted);
        Assert.False(s.Player.Tubes[0].Loaded);
        Assert.True(s.Player.Tubes[0].ReloadRemainingSeconds > 0.0);

        StepSeconds(s, 45.0);
        Assert.Equal(SessionOutcome.Victoria, s.Outcome);
        Assert.True(s.Player.Tubes[0].Loaded);
    }

    [Fact]
    public void WireGuidedTorpedo_CanBeSteeredAfterLaunch()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap);
        var fire = s.FireTorpedo(1, manualBearingDeg: 0.0);
        Assert.True(fire.Accepted);

        int tid = s.Torpedoes[0].Id;
        var steer = s.SteerWireTorpedo(tid, 90.0, 120.0);
        Assert.True(steer.Accepted);
        Assert.Equal(90.0, s.Torpedoes[0].TargetHeadingDeg);
        Assert.Equal(120.0, s.Torpedoes[0].TargetDepthMeters);
    }

    [Fact]
    public void Decoy_AttractsIncomingEnemyTorpedoAwayFromPlayer()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap);
        s.DebugClearContacts();
        s.DebugSetPlayer(s.Player with { Position = Vec2.Zero, DepthMeters = 80.0, TargetDepthMeters = 80.0 });
        Assert.True(s.DeployDecoy().Accepted);

        // Move player east while enemy torpedo spawns north of decoy
        s.DebugSetPlayer(s.Player with { Position = new Vec2(500.0, 0.0) });
        s.DebugAddEnemyTorpedo(new TorpedoEntity(
            Id: 500, FromPlayer: false, Guidance: TorpedoGuidance.FiloguiadoModerno,
            Position: new Vec2(0.0, -400.0), HeadingDeg: 180.0, TargetHeadingDeg: 180.0,
            DepthMeters: 80.0, TargetDepthMeters: 80.0, SpeedKnots: 38.0,
            DistanceTraveledMeters: 0.0, MaxRangeMeters: 4000.0, WireConnected: false,
            HomingActive: true, LockedContactId: null, LockedDecoyId: null, Alive: true));

        StepSeconds(s, 25.0);
        Assert.Equal(100.0, s.Player.HullIntegrity); // decoy absorbed torpedo!
    }

    [Fact]
    public void SinkingProtectedNeutral_FailsMission()
    {
        var m = SubCatalog.TacticalMissions.First(x => x.ProtectNeutrals);
        var s = new SubmarineSession(SubClassId.Type212A, m.Theater, mission: m);
        s.DebugClearContacts();
        s.DebugAddContact(new ContactState(
            Id: 77, Designator: "N-01", Kind: ContactKind.Neutral, Allegiance: ContactAllegiance.Neutral,
            Name: "Civil", Position: new Vec2(0, -600), HeadingDeg: 0, SpeedKnots: 0, DepthMeters: 5,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 135, IsAlerted: false, ActiveSonarPingTimer: 0,
            WeaponCooldown: 99, DetectedPassive: true, DetectedVisual: true, LastBearingDeg: 0,
            TmaSolutionQuality: 1.0, EstimatedPosition: new Vec2(0, -600), EstimatedRangeMeters: 600,
            EstimatedHeadingDeg: 0, EstimatedSpeedKnots: 0, TimeSinceDetected: 5));

        s.FireTorpedo(1, "N-01");
        StepSeconds(s, 35.0);
        Assert.Equal(SessionOutcome.Derrota, s.Outcome);
    }

    [Fact]
    public void SubCommandParser_HandlesCompoundCommandsAndErrors()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap);

        var ok = s.ExecuteTextCommand("R 270 P 140 V 1/3 SILENCIO");
        Assert.True(ok.Accepted);
        Assert.Equal(270.0, s.Player.TargetHeadingDeg);
        Assert.Equal(140.0, s.Player.TargetDepthMeters);
        Assert.Equal(TelegraphSpeed.UnTercio, s.Player.Telegraph);
        Assert.True(s.Player.SilentRunning);

        Assert.True(s.ExecuteTextCommand("PERI").Accepted);
        Assert.Equal(15.0, s.Player.TargetDepthMeters);
        Assert.True(s.Player.PeriscopeUp);

        Assert.True(s.ExecuteTextCommand("CRASH").Accepted);
        Assert.True(s.Player.TargetDepthMeters > 100.0);

        Assert.True(s.ExecuteTextCommand("SUP").Accepted);
        Assert.Equal(0.0, s.Player.TargetDepthMeters);

        Assert.True(s.ExecuteTextCommand("PING").Accepted);
        Assert.True(s.ExecuteTextCommand("SEÑUELO").Accepted);
        Assert.True(s.ExecuteTextCommand("BOMBAS").Accepted);
        Assert.True(s.ExecuteTextCommand("FUEGO 1 045").Accepted);

        var bad = s.ExecuteTextCommand("HIPERESPACIO 9");
        Assert.False(bad.Accepted);
        Assert.Contains("HIPERESPACIO", bad.Message);
    }

    [Fact]
    public void Determinism_SameSeedProducesIdenticalState()
    {
        var a = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap, seed: 4242);
        var b = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap, seed: 4242);
        a.ExecuteTextCommand("R 045 P 110 V 2/3");
        b.ExecuteTextCommand("R 045 P 110 V 2/3");

        StepSeconds(a, 30.0);
        StepSeconds(b, 30.0);

        Assert.Equal(a.Player.Position.X, b.Player.Position.X, 6);
        Assert.Equal(a.Player.Position.Y, b.Player.Position.Y, 6);
        Assert.Equal(a.Player.DepthMeters, b.Player.DepthMeters, 6);
        Assert.Equal(a.Player.OwnNoiseDb, b.Player.OwnNoiseDb, 6);
    }

    [Fact]
    public void PeriscopeBearing_RotatesIndependentlyAndWrapsDegrees()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap);
        s.SetTargetHeading(0.0);
        s.SetPeriscopeBearing(350.0);
        Assert.Equal(350.0, s.Player.PeriscopeBearingDeg, 4);
        Assert.Equal(0.0, s.Player.HeadingDeg, 4);

        s.SetPeriscopeBearing(375.0);
        Assert.Equal(15.0, s.Player.PeriscopeBearingDeg, 4);

        s.SetPeriscopeBearing(-20.0);
        Assert.Equal(340.0, s.Player.PeriscopeBearingDeg, 4);
        Assert.Equal(0.0, s.Player.TargetHeadingDeg, 4);
    }

    [Fact]
    public void SubCommandParser_VerCommand_SupportsAbsoluteRelativeAndRejectsInvalid()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.GiukGap);

        Assert.True(s.ExecuteTextCommand("VER 090").Accepted);
        Assert.Equal(90.0, s.Player.PeriscopeBearingDeg, 4);

        Assert.True(s.ExecuteTextCommand("VER +30").Accepted);
        Assert.Equal(120.0, s.Player.PeriscopeBearingDeg, 4);

        Assert.True(s.ExecuteTextCommand("VER -150").Accepted);
        Assert.Equal(330.0, s.Player.PeriscopeBearingDeg, 4);

        Assert.False(s.ExecuteTextCommand("VER").Accepted);
        Assert.False(s.ExecuteTextCommand("VER ABC").Accepted);
    }

    [Theory]
    [InlineData(ContactKind.Mercante, 10.0, 4, 60.0, 145.0)]
    [InlineData(ContactKind.Petrolero, 8.0, 4, 45.0, 130.0)]
    [InlineData(ContactKind.Neutral, 9.0, 4, 50.0, 140.0)]
    [InlineData(ContactKind.FragataAsw, 14.0, 5, 150.0, 320.0)]
    [InlineData(ContactKind.DestructorAsw, 16.0, 5, 170.0, 360.0)]
    [InlineData(ContactKind.SubmarinoEnemigo, 6.0, 7, 40.0, 120.0)]
    public void AcousticSignature_MatchesBladeCountAndRpmByContactClass(
        ContactKind kind, double speedKnots, int expectedBlades, double minRpm, double maxRpm)
    {
        var c = new ContactState(
            Id: 1, Designator: "C-01", Kind: kind, Allegiance: ContactAllegiance.Enemigo,
            Name: "Test", Position: new Vec2(0, -1000), HeadingDeg: 90, SpeedKnots: speedKnots, DepthMeters: 10,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 135, IsAlerted: false, ActiveSonarPingTimer: 0,
            WeaponCooldown: 10, DetectedPassive: true, DetectedVisual: false, LastBearingDeg: 0,
            TmaSolutionQuality: 0.5, EstimatedPosition: new Vec2(0, -1000), EstimatedRangeMeters: 1000,
            EstimatedHeadingDeg: 90, EstimatedSpeedKnots: speedKnots, TimeSinceDetected: 10);

        var sig = SubmarineSession.GetAcousticSignature(c);
        Assert.Equal(expectedBlades, sig.BladeCount);
        Assert.InRange(sig.EstimatedRpm, minRpm, maxRpm);
        Assert.False(string.IsNullOrWhiteSpace(sig.ClassHint));
    }

    [Fact]
    public void DepthCharges_DamagePlayerWhenEscortAttacksCloseRange()
    {
        var s = new SubmarineSession(SubClassId.TypeViiC, TheaterId.GiukGap);
        s.DebugClearContacts();
        s.DebugSetPlayer(s.Player with { Position = Vec2.Zero, DepthMeters = 45.0, TargetDepthMeters = 45.0, SpeedKnots = 6.0 });
        s.DebugAddContact(new ContactState(
            Id: 50, Designator: "E-01", Kind: ContactKind.DestructorAsw, Allegiance: ContactAllegiance.Enemigo,
            Name: "Destructor", Position: new Vec2(0, -120), HeadingDeg: 180, SpeedKnots: 12, DepthMeters: 5,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 145, IsAlerted: true, ActiveSonarPingTimer: 0,
            WeaponCooldown: 0, DetectedPassive: true, DetectedVisual: false, LastBearingDeg: 0,
            TmaSolutionQuality: 1.0, EstimatedPosition: new Vec2(0, -120), EstimatedRangeMeters: 120,
            EstimatedHeadingDeg: 180, EstimatedSpeedKnots: 12, TimeSinceDetected: 10));

        StepSeconds(s, 10.0);
        Assert.True(s.Player.HullIntegrity < 100.0);
        Assert.True(s.Player.FloodingPercent > 0.0);
    }

    [Fact]
    public void Mine_DamagesPlayerAndDeactivatesOnCollision()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.MalaccaStrait);
        s.DebugClearContacts();
        s.DebugSetPlayer(s.Player with { Position = Vec2.Zero, DepthMeters = 35.0, TargetDepthMeters = 35.0, SpeedKnots = 0.0, Telegraph = TelegraphSpeed.Alto });
        s.DebugAddContact(new ContactState(
            Id: 60, Designator: "MN-1", Kind: ContactKind.Mina, Allegiance: ContactAllegiance.Peligro,
            Name: "Mina", Position: new Vec2(0, -20), HeadingDeg: 0, SpeedKnots: 0, DepthMeters: 35,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 20, IsAlerted: false, ActiveSonarPingTimer: 0,
            WeaponCooldown: 99, DetectedPassive: false, DetectedVisual: false, LastBearingDeg: 0,
            TmaSolutionQuality: 0, EstimatedPosition: new Vec2(0, -20), EstimatedRangeMeters: 20,
            EstimatedHeadingDeg: 0, EstimatedSpeedKnots: 0, TimeSinceDetected: 0));

        StepSeconds(s, 1.0);
        Assert.True(s.Player.HullIntegrity < 100.0);
        Assert.False(s.Contacts[0].Alive);
    }

    [Fact]
    public void Iceberg_DamagesShallowPlayerAndRemainsAlive()
    {
        var s = new SubmarineSession(SubClassId.Type212A, TheaterId.NorwegianArctic);
        s.DebugClearContacts();
        s.DebugSetPlayer(s.Player with { Position = Vec2.Zero, DepthMeters = 10.0, TargetDepthMeters = 10.0, SpeedKnots = 0.0, Telegraph = TelegraphSpeed.Alto });
        s.DebugAddContact(new ContactState(
            Id: 61, Designator: "H-01", Kind: ContactKind.Tempano, Allegiance: ContactAllegiance.Peligro,
            Name: "Témpano", Position: new Vec2(0, -50), HeadingDeg: 0, SpeedKnots: 0, DepthMeters: 10,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 30, IsAlerted: false, ActiveSonarPingTimer: 0,
            WeaponCooldown: 99, DetectedPassive: false, DetectedVisual: false, LastBearingDeg: 0,
            TmaSolutionQuality: 0, EstimatedPosition: new Vec2(0, -50), EstimatedRangeMeters: 50,
            EstimatedHeadingDeg: 0, EstimatedSpeedKnots: 0, TimeSinceDetected: 0));

        StepSeconds(s, 1.0);
        Assert.True(s.Player.HullIntegrity < 100.0);
        Assert.True(s.Contacts[0].Alive);
    }

    [Fact]
    public void AllAcademyAndTacticalMissions_InitializeAndSimulateWithoutError()
    {
        var allMissions = SubCatalog.AcademyExercises.Concat(SubCatalog.TacticalMissions).ToArray();
        Assert.Equal(11, allMissions.Length);

        foreach (var mission in allMissions)
        {
            var session = new SubmarineSession(mission.DefaultClass, mission.Theater, mission.Mode, mission: mission, seed: 2026);
            Assert.NotNull(session.Mission);
            Assert.NotEmpty(session.Contacts);
            StepSeconds(session, 2.0);
            var snap = session.GetSnapshot();
            Assert.True(snap.ElapsedSeconds >= 1.9);
            Assert.False(string.IsNullOrWhiteSpace(snap.ObjectiveStatus));
        }
    }

    [Fact]
    public void Academy1_CompletesWhenAtWaypointAndBelow115Meters()
    {
        var acad1 = SubCatalog.AcademyExercises[0];
        var s = new SubmarineSession(acad1.DefaultClass, acad1.Theater, acad1.Mode, mission: acad1, seed: 101);
        Assert.True(acad1.ReachWaypointMeters.HasValue);

        s.DebugSetPlayer(s.Player with { Position = acad1.ReachWaypointMeters.Value, DepthMeters = 125.0, TargetDepthMeters = 125.0 });
        StepSeconds(s, 0.5);
        Assert.Equal(SessionOutcome.Victoria, s.Outcome);
    }

    [Fact]
    public void MissionTimeLimit_FailsWhenExceeded()
    {
        var customMission = new MissionSpec(
            Id: "test-timeout", Index: 99, Title: "Timeout Test", Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.LosAngeles688i, Theater: TheaterId.GiukGap,
            Briefing: "Test", PrimaryObjectiveText: "Test", RequiredEnemyKills: 2,
            ReachWaypointMeters: null, ProtectNeutrals: false, TimeLimitSeconds: 5.0);

        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap, mission: customMission);
        StepSeconds(s, 6.0);
        Assert.Equal(SessionOutcome.Derrota, s.Outcome);
    }

    [Fact]
    public void SilentRunning_CapsSpeedAndReducesNoise()
    {
        var s = new SubmarineSession(SubClassId.LosAngeles688i, TheaterId.GiukGap);
        s.SetTargetDepth(120.0);
        s.DebugSetPlayer(s.Player with { DepthMeters = 120.0, TargetDepthMeters = 120.0 });
        s.SetTelegraph(TelegraphSpeed.Flanco);
        StepSeconds(s, 15.0);
        double loudNoise = s.Player.OwnNoiseDb;

        s.ToggleSilentRunning();
        StepSeconds(s, 20.0);
        Assert.True(s.Player.SilentRunning);
        Assert.True(s.Player.SpeedKnots <= s.SubSpec.SilentMaxKnots + 0.2);
        Assert.True(s.Player.OwnNoiseDb < loudNoise - 15.0);
    }

    [Fact]
    public void WireTorpedo_RejectsSteeringForWw2StraightTorpedo()
    {
        var ww2 = new SubmarineSession(SubClassId.TypeViiC, TheaterId.GiukGap);
        Assert.True(ww2.FireTorpedo(1, manualBearingDeg: 0.0).Accepted);
        int tid = ww2.Torpedoes[0].Id;
        Assert.False(ww2.Torpedoes[0].WireConnected);
        Assert.False(ww2.SteerWireTorpedo(tid, 90.0).Accepted);
    }

    [Fact]
    public void CrashDive_RetractsPeriscopeAndSnorkelAndSetsDeepTarget()
    {
        var s = new SubmarineSession(SubClassId.TypeViiC, TheaterId.GiukGap);
        s.DebugSetPlayer(s.Player with { DepthMeters = 14.0, TargetDepthMeters = 14.0, PeriscopeUp = true, SnorkelUp = true });
        s.CrashDive();

        Assert.False(s.Player.PeriscopeUp);
        Assert.False(s.Player.SnorkelUp);
        Assert.True(s.Player.TargetDepthMeters > 60.0);
    }
}
