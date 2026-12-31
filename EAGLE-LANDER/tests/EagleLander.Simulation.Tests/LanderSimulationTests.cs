using EagleLander.Simulation;
using Xunit;

namespace EagleLander.Simulation.Tests;

public class LanderSimulationTests
{
    [Fact]
    public void CelestialBodies_AreOrderedByDifficultyWithRealGravity()
    {
        Assert.Equal(5, CelestialBody.All.Count);
        Assert.Equal(new[] { "luna", "europa", "marte", "titan", "tierra" }, CelestialBody.All.Select(b => b.Id).ToArray());
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, CelestialBody.All.Select(b => b.Difficulty).ToArray());
        Assert.Equal(1.62, CelestialBody.Luna.GravityMps2, 2);
        Assert.Equal(1.31, CelestialBody.Europa.GravityMps2, 2);
        Assert.Equal(3.72, CelestialBody.Marte.GravityMps2, 2);
        Assert.Equal(1.35, CelestialBody.Titan.GravityMps2, 2);
        Assert.Equal(9.81, CelestialBody.Tierra.GravityMps2, 2);
        Assert.True(CelestialBody.Tierra.HasMovingBarge);
        Assert.True(CelestialBody.Titan.FogDensity > 0.4);
    }

    [Fact]
    public void TerrainGenerator_IsDeterministicBySeedAndPadsAreFlat()
    {
        var t1 = TerrainGenerator.Generate(CelestialBody.Luna, 2026);
        var t2 = TerrainGenerator.Generate(CelestialBody.Luna, 2026);
        var t3 = TerrainGenerator.Generate(CelestialBody.Luna, 9999);

        Assert.Equal(t1.Points.Count, t2.Points.Count);
        Assert.Equal(t1.Pads.Count, t2.Pads.Count);
        Assert.InRange(t1.Pads.Count, 3, 5);

        for (int i = 0; i < t1.Points.Count; i++)
        {
            Assert.Equal(t1.Points[i], t2.Points[i]);
        }

        Assert.NotEqual(t1.Points[50], t3.Points[50]);

        foreach (var pad in t1.Pads)
        {
            double yLeft = TerrainGenerator.SampleTerrain(t1.Points, pad.X1 + 2.0);
            double yMid = TerrainGenerator.SampleTerrain(t1.Points, pad.CenterX);
            double yRight = TerrainGenerator.SampleTerrain(t1.Points, pad.X2 - 2.0);
            Assert.Equal(yMid, yLeft, 3);
            Assert.Equal(yMid, yRight, 3);
            Assert.InRange(pad.Multiplier, 1, 3);
        }
    }

    [Fact]
    public void VariableMass_LighterLanderAcceleratesFasterUnderMainThrust()
    {
        var heavy = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 100);
        var light = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 100);
        heavy.Start();
        light.Start();
        heavy.SetStateForTest(heavy.Pads[0].CenterX, 500.0, fuelPercent: 100.0);
        light.SetStateForTest(light.Pads[0].CenterX, 500.0, fuelPercent: 10.0);

        for (int i = 0; i < 60; i++)
        {
            heavy.Step(LanderSession.FixedStep, new ControlInput(Main: true));
            light.Step(LanderSession.FixedStep, new ControlInput(Main: true));
        }

        // More negative Vy means faster upward acceleration
        Assert.True(light.VyMps < heavy.VyMps, $"Expected light ({light.VyMps}) < heavy ({heavy.VyMps})");
    }

    [Fact]
    public void DeltaVRemaining_DecreasesWhenBurningFuel()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 42);
        session.Start();
        double initialDv = session.DeltaVRemaining;

        for (int i = 0; i < 240; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput(Main: true));
        }

        Assert.True(session.FuelPercent < 100.0);
        Assert.True(session.DeltaVRemaining < initialDv);
    }

    [Fact]
    public void InfiniteFuel_KeepsFuelTankAndDeltaVFull()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 42, infiniteFuel: true);
        session.Start();
        double initialDv = session.DeltaVRemaining;

        for (int i = 0; i < 360; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput(Main: true, Left: true));
        }

        Assert.Equal(LanderSession.FuelCapacityPercent, session.FuelPercent, 6);
        Assert.Equal(initialDv, session.DeltaVRemaining, 6);
    }

    [Fact]
    public void ClasicoAsistido_SideThrustersPushOppositeDirection()
    {
        var leftPush = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 123);
        var rightPush = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 123);
        leftPush.Start();
        rightPush.Start();
        leftPush.SetStateForTest(5000, 600);
        rightPush.SetStateForTest(5000, 600);

        for (int i = 0; i < 60; i++)
        {
            leftPush.Step(LanderSession.FixedStep, new ControlInput(Left: true));
            rightPush.Step(LanderSession.FixedStep, new ControlInput(Right: true));
        }

        Assert.True(leftPush.VxMps > 0.0);
        Assert.True(rightPush.VxMps < 0.0);
        Assert.Equal(0.0, leftPush.AngleDeg, 6);
    }

    [Fact]
    public void SimulacionApollo_RotationAndThrottleClampFromZeroToHundred()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.SimulacionApollo, 2026);
        session.Start();
        session.SetStateForTest(5000, 500, throttle: 0.0);

        for (int i = 0; i < 240; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput(ThrottleUp: true, RotateRight: true));
        }

        Assert.InRange(session.Throttle, 0.99, 1.0);
        Assert.True(session.AngleDeg > 10.0);
        Assert.True(session.VxMps > 0.0); // tilted right -> thrusts right

        for (int i = 0; i < 240; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput(ThrottleDown: true, RotateLeft: true));
        }

        Assert.InRange(session.Throttle, 0.0, 0.01);
    }

    [Fact]
    public void SimulacionApollo_ExcessiveTiltAtTouchdownCausesCrash()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.SimulacionApollo, 2026);
        var pad = session.Pads[0];
        session.Start();
        session.SetStateForTest(pad.CenterX, pad.Y - LanderSession.LanderFootOffset - 1.0, vxMps: 0.0, vyMps: 1.0, angleDeg: 10.5);

        for (int i = 0; i < 30 && session.Phase == LanderPhase.Running; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput());
        }

        Assert.Equal(LanderPhase.Crashed, session.Phase);
        Assert.Contains("Inclinación", session.ResultMessage);
    }

    [Fact]
    public void LandingCriteria_OutOfPadAndHighSpeedCrash()
    {
        // Out of pad crash
        var outOfPad = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 55);
        double offPadX = outOfPad.Pads[0].CenterX + 420.0;
        double groundY = outOfPad.GroundAt(offPadX);
        outOfPad.Start();
        outOfPad.SetStateForTest(offPadX, groundY - LanderSession.LanderFootOffset - 0.5, vyMps: 0.5);
        for (int i = 0; i < 30 && outOfPad.Phase == LanderPhase.Running; i++)
        {
            outOfPad.Step(LanderSession.FixedStep, new ControlInput());
        }
        Assert.Equal(LanderPhase.Crashed, outOfPad.Phase);
        Assert.Contains("fuera", outOfPad.ResultMessage);

        // Excessive vertical speed crash
        var fastV = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 55);
        var pad = fastV.Pads[0];
        fastV.Start();
        fastV.SetStateForTest(pad.CenterX, pad.Y - LanderSession.LanderFootOffset - 0.5, vyMps: 5.2);
        for (int i = 0; i < 30 && fastV.Phase == LanderPhase.Running; i++)
        {
            fastV.Step(LanderSession.FixedStep, new ControlInput());
        }
        Assert.Equal(LanderPhase.Crashed, fastV.Phase);
        Assert.Contains("vertical", fastV.ResultMessage);

        // Excessive horizontal speed crash
        var fastH = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 55);
        fastH.Start();
        fastH.SetStateForTest(pad.CenterX, pad.Y - LanderSession.LanderFootOffset - 0.5, vxMps: 3.1, vyMps: 0.6);
        for (int i = 0; i < 30 && fastH.Phase == LanderPhase.Running; i++)
        {
            fastH.Step(LanderSession.FixedStep, new ControlInput());
        }
        Assert.Equal(LanderPhase.Crashed, fastH.Phase);
        Assert.Contains("horizontal", fastH.ResultMessage);
    }

    [Fact]
    public void MovingOceanBarge_OscillatesOnEarth()
    {
        var session = new LanderSession(CelestialBody.Tierra, FlightControlMode.ClasicoAsistido, 777);
        var barge = session.Pads[0];
        Assert.True(barge.IsMovingBarge);
        double initialX = barge.CenterX;

        session.Start();
        session.SetStateForTest(5000, 300, vyMps: 0.0);
        for (int i = 0; i < 240; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput(Main: true));
        }

        Assert.NotEqual(initialX, barge.CenterX);
        Assert.True(Math.Abs(barge.CenterX - initialX) > 10.0);
    }

    [Theory]
    [InlineData("marte")]
    [InlineData("titan")]
    [InlineData("tierra")]
    public void WindDrift_MovesLanderHorizontallyWithoutSideThrust(string bodyId)
    {
        var body = CelestialBody.GetById(bodyId);
        var session = new LanderSession(body, FlightControlMode.ClasicoAsistido, 314);
        session.Start();
        session.SetStateForTest(5000, 400, vxMps: 0.0, vyMps: 0.0);

        for (int i = 0; i < 120; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput());
        }

        Assert.True(Math.Abs(session.VxMps) > 0.02, $"Expected wind drift on {body.Name}, got vx={session.VxMps}");
    }

    [Fact]
    public void RegolithDustIntensity_ActivatesBelow30MetersWithMainEngine()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 2026);
        var pad = session.Pads[0];
        session.Start();

        // High altitude -> zero dust
        session.SetStateForTest(pad.CenterX, pad.Y - LanderSession.LanderFootOffset - 60.0 * LanderSession.Scale);
        session.Step(LanderSession.FixedStep, new ControlInput(Main: true));
        Assert.Equal(0.0, session.RegolithDustIntensity, 6);

        // Low altitude (<30 m) with engine firing -> positive dust
        session.SetStateForTest(pad.CenterX, pad.Y - LanderSession.LanderFootOffset - 10.0 * LanderSession.Scale);
        session.Step(LanderSession.FixedStep, new ControlInput(Main: true));
        Assert.True(session.RegolithDustIntensity > 0.4);
    }

    [Fact]
    public void ProgramAlarm_TriggersAndClearsWithProAcknowledge()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.SimulacionApollo, 1969);
        session.Start();

        session.TriggerAlarm(ProgramAlarm.Alarm1202);
        Assert.Equal(ProgramAlarm.Alarm1202, session.ActiveAlarm);
        Assert.Equal(1, session.AlarmsTriggered);
        Assert.Contains("1202", session.ActiveAlarmMessage);

        bool cleared = session.AcknowledgeAlarm();
        Assert.True(cleared);
        Assert.Equal(ProgramAlarm.None, session.ActiveAlarm);
        Assert.Equal(1, session.AlarmsCleared);

        // Clearing again returns false
        Assert.False(session.AcknowledgeAlarm());

        session.TriggerAlarm(ProgramAlarm.Alarm1201);
        Assert.Equal(ProgramAlarm.Alarm1201, session.ActiveAlarm);
        Assert.Equal(2, session.AlarmsTriggered);
    }

    [Fact]
    public void BallisticArcPrediction_FollowsGravityDownwardToSurface()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 2026);
        session.Start();
        session.SetStateForTest(session.Pads[0].CenterX, 1200.0, vxMps: 3.0, vyMps: 0.0);

        var arc = session.ComputeBallisticArc(40, 0.25);
        Assert.True(arc.Count >= 5);
        Assert.True(arc[^1].X > arc[0].X);
        Assert.True(arc[^1].Y > arc[0].Y);
        Assert.True(arc[^1].TimeSeconds > 0.0);
    }

    [Fact]
    public void SafeLanding_ComputesScoreWithMultiplierAndSummary()
    {
        var session = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 2026);
        var pad = session.Pads[0];
        session.Start();
        session.TriggerAlarm(ProgramAlarm.Alarm1202);
        session.AcknowledgeAlarm();
        session.SetStateForTest(pad.CenterX, pad.Y - LanderSession.LanderFootOffset - 0.5, vxMps: 0.0, vyMps: 0.9, fuelPercent: 75.0);

        for (int i = 0; i < 40 && session.Phase == LanderPhase.Running; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput());
        }

        Assert.Equal(LanderPhase.Landed, session.Phase);
        var summary = session.BuildSummary();
        Assert.True(summary.LandedSafely);
        Assert.Equal(pad.Multiplier, summary.PadMultiplier);
        Assert.True(summary.CenterAccuracy > 0.95);
        Assert.True(summary.Score > 500 * pad.Multiplier);
        Assert.Equal(1, summary.AlarmsTriggered);
        Assert.Equal(1, summary.AlarmsCleared);
        Assert.NotEmpty(summary.KeyEvents);
    }

    [Fact]
    public void CameraZoomCurve_TransitionsSmoothlyFromFarToNear()
    {
        double far = LanderSession.ZoomForAltitude(900.0, 1000.0);
        double mid = LanderSession.ZoomForAltitude(500.0, 1000.0);
        double near = LanderSession.ZoomForAltitude(100.0, 1000.0);

        Assert.Equal(LanderSession.FarZoom, far, 4);
        Assert.Equal(LanderSession.MidZoom, mid, 4);
        Assert.Equal(LanderSession.NearZoom, near, 4);
        Assert.True(near > mid && mid > far);
    }
}
