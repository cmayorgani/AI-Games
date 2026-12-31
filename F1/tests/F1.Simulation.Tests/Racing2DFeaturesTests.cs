using F1.Simulation;

namespace F1.Simulation.Tests;

public class Racing2DFeaturesTests
{
    [Fact]
    public void FrontWingDamage_OnBarrierImpact_AndCausesMildUndersteer()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var start = spline.SampleAt(0.10);
        double halfTrack = circuit.TrackWidthM * 0.5;

        var carDamaged = new CarState
        {
            Code = "TST",
            Team = TeamCatalog.Teams[0],
            Profile = TeamCatalog.Drivers[0],
            Position = start.Position + start.Normal * (halfTrack + 8.5),
            HeadingRad = start.Normal.AngleRad,
            Velocity = start.Normal * 38.0,
            Compound = TireCompound.Soft
        };
        carDamaged.ResetWheels(95.0);
        Assert.Equal(1.0, carDamaged.FrontWingHealth, 6);

        for (int i = 0; i < 5; i++)
        {
            CarPhysics.Step(carDamaged, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }
        Assert.True(carDamaged.FrontWingHealth < 1.0, $"Expected wall impact to damage front wing, got {carDamaged.FrontWingHealth:0.000}");
        Assert.InRange(carDamaged.FrontWingHealth, 0.0, 1.0);

        // Comparar subviraje leve con alerón roto (0.2) vs intacto (1.0)
        var intact = new CarState
        {
            Code = "OK",
            Team = TeamCatalog.Teams[0],
            Profile = TeamCatalog.Drivers[0],
            Position = start.Position,
            HeadingRad = start.Tangent.AngleRad,
            Velocity = start.Tangent * 40.0,
            Compound = TireCompound.Soft,
            FrontWingHealth = 1.0
        };
        var broken = new CarState
        {
            Code = "DMG",
            Team = TeamCatalog.Teams[0],
            Profile = TeamCatalog.Drivers[0],
            Position = start.Position,
            HeadingRad = start.Tangent.AngleRad,
            Velocity = start.Tangent * 40.0,
            Compound = TireCompound.Soft,
            FrontWingHealth = 0.2
        };
        intact.ResetWheels(95.0);
        broken.ResetWheels(95.0);

        double h0 = intact.HeadingRad;
        CarPhysics.Step(intact, new DriverInput(1.0, 0.0, 0.8), circuit, spline, 0.0, RaceFlag.Green, true, 0.05);
        CarPhysics.Step(broken, new DriverInput(1.0, 0.0, 0.8), circuit, spline, 0.0, RaceFlag.Green, true, 0.05);

        Assert.True(Math.Abs(intact.HeadingRad - h0) > Math.Abs(broken.HeadingRad - h0),
            "Front wing damage must produce measurable mild understeer.");
    }

    [Fact]
    public void FrontWing_DamagedByCarCollision_RepairedToFullOnPitStop()
    {
        var circuit = CircuitCatalog.GetById("bahrain");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 33);
        var player = session.PlayerCar;
        var rival = session.Cars.First(c => !c.IsPlayer);

        // Colocar rival justo delante chocando frontalmente
        var sample = session.Spline.SampleAt(0.25);
        player.Position = sample.Position;
        player.HeadingRad = sample.Tangent.AngleRad;
        player.Velocity = sample.Tangent * 35.0;

        rival.Position = sample.Position + sample.Tangent * 2.1;
        rival.HeadingRad = sample.Tangent.AngleRad;
        rival.Velocity = sample.Tangent * 12.0;

        session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        Assert.True(player.FrontWingHealth < 1.0,
            $"Car-to-car collision should damage front wing, got {player.FrontWingHealth:0.000}");

        // Ahora pedir boxes y completar parada -> debe reparar FrontWingHealth a 1.0
        session.SetPlayerPitCompound(TireCompound.Medium);
        session.TogglePlayerPitRequest();
        double beforeEntryT = TrackSpline.WrapT(circuit.PitEntryT - 0.002);
        var pitSample = session.Spline.SampleAt(beforeEntryT);
        player.Position = pitSample.Position;
        player.HeadingRad = pitSample.Tangent.AngleRad;
        player.Velocity = pitSample.Tangent * (80.0 / 3.6);
        player.NormalizedT = beforeEntryT;
        player.PrevNormalizedT = TrackSpline.WrapT(beforeEntryT - 0.002);

        for (int i = 0; i < 250; i++)
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }

        Assert.Equal(1, player.PitStops);
        Assert.Equal(1.0, player.FrontWingHealth, 6);
    }

    [Fact]
    public void Slipstream_ActivatesWithin35mAnd22Deg_AndGrantsTopSpeedBonus()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 88);
        var chaser = session.PlayerCar;
        var leader = session.Cars.First(c => !c.IsPlayer);

        // Alejar al resto de la parrilla para aislar la prueba
        foreach (var c in session.Cars)
        {
            if (ReferenceEquals(c, chaser) || ReferenceEquals(c, leader)) continue;
            c.InPitLane = true;
        }

        var sample = session.Spline.SampleAt(0.10);
        var fwd = sample.Tangent;
        var right = fwd.PerpRight;

        // 1) Detrás 20 m alineado -> SlipstreamActive = true
        chaser.Position = sample.Position;
        chaser.HeadingRad = fwd.AngleRad;
        chaser.Velocity = fwd * 65.0;
        leader.Position = sample.Position + fwd * 20.0;
        leader.HeadingRad = fwd.AngleRad;
        leader.Velocity = fwd * 65.0;

        session.Step(0.01, new DriverInput(1.0, 0.0, 0.0));
        Assert.True(chaser.SlipstreamActive, "Expected slipstream active at 20 m aligned.");

        // 2) Demasiado lejos (40 m) -> SlipstreamActive = false
        chaser.Position = sample.Position;
        leader.Position = sample.Position + fwd * 40.0;
        session.Step(0.01, new DriverInput(1.0, 0.0, 0.0));
        Assert.False(chaser.SlipstreamActive, "Expected slipstream inactive at 40 m.");

        // 3) Desalineado (> 22° lateral) -> SlipstreamActive = false
        chaser.Position = sample.Position;
        leader.Position = sample.Position + fwd * 15.0 + right * 12.0; // atan2(12,15) ~ 38.6° > 22°
        session.Step(0.01, new DriverInput(1.0, 0.0, 0.0));
        Assert.False(chaser.SlipstreamActive, "Expected slipstream inactive when lateral angle > 22 deg.");

        // 4) Bono de velocidad punta con rebufo vs sin rebufo
        var noWake = new CarState
        {
            Code = "A",
            Team = TeamCatalog.Teams[0],
            Profile = TeamCatalog.Drivers[0],
            Position = sample.Position,
            HeadingRad = fwd.AngleRad,
            Velocity = fwd * 78.0,
            Compound = TireCompound.Soft,
            SlipstreamActive = false
        };
        var withWake = new CarState
        {
            Code = "B",
            Team = TeamCatalog.Teams[0],
            Profile = TeamCatalog.Drivers[0],
            Position = sample.Position,
            HeadingRad = fwd.AngleRad,
            Velocity = fwd * 78.0,
            Compound = TireCompound.Soft,
            SlipstreamActive = true
        };
        noWake.ResetWheels(95.0);
        withWake.ResetWheels(95.0);

        for (int i = 0; i < 120; i++)
        {
            CarPhysics.Step(noWake, new DriverInput(1.0, 0.0, 0.0), circuit, session.Spline, 0.0, RaceFlag.Green, true, 0.02);
            CarPhysics.Step(withWake, new DriverInput(1.0, 0.0, 0.0), circuit, session.Spline, 0.0, RaceFlag.Green, true, 0.02);
        }

        Assert.True(withWake.SpeedKmh > noWake.SpeedKmh + 5.0,
            $"Slipstream speed ({withWake.SpeedKmh:0.0}) should exceed clean-air speed ({noWake.SpeedKmh:0.0}).");
    }

    [Fact]
    public void Contrarreloj_RecordsBestGhostLap_AndInterpolatesPlayback()
    {
        var circuit = CircuitCatalog.GetById("spielberg");
        var session = new F1Session(circuit, RaceMode.Contrarreloj, seed: 2026);
        Assert.Single(session.Cars);
        Assert.True(session.LightsOut);
        Assert.Empty(session.BestGhostLap);

        var car = session.PlayerCar;
        car.TotalProgress = 0.0;
        car.NormalizedT = 0.005;
        car.PrevNormalizedT = 0.0;
        car.CurrentLapTime = 0.0;

        // Simular una vuelta completa de ~70 s (dt = 0.05 s -> 1400 pasos)
        int steps = 1420;
        for (int i = 1; i <= steps; i++)
        {
            double t = (double)(i % 1400) / 1400.0;
            var s = session.Spline.SampleAt(t);
            car.Position = s.Position;
            car.HeadingRad = s.Tangent.AngleRad;
            car.Velocity = s.Tangent * 62.0;
            session.Step(0.05, new DriverInput(0.0, 0.0, 0.0));
        }

        Assert.True(session.BestGhostLap.Count > 100,
            $"Expected recorded ghost frames > 100, got {session.BestGhostLap.Count}");
        Assert.True(car.BestLapTime > 12.0);

        double midTime = car.BestLapTime * 0.5;
        var sampled = session.SampleGhostFrame(midTime);
        Assert.NotNull(sampled);
        Assert.Equal(midTime, sampled!.Value.LapTimeSec, 4);
    }

    [Fact]
    public void Local2P_ControlsBothCarsIndependently()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var session = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 19, local2P: true, player2DriverCode: "VER");
        Assert.True(session.Local2PEnabled);
        Assert.NotNull(session.Player2Car);
        Assert.NotEqual(session.PlayerCar.Code, session.Player2Car!.Code);

        var p1 = session.PlayerCar;
        var p2 = session.Player2Car!;

        // Avanzar hasta apagar luces rojas
        for (int i = 0; i < 230; i++)
        {
            session.Step(0.02, new DriverInput(0.0, 0.0, 0.0), new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.True(session.LightsOut);

        // P1 acelera a fondo y gira suavemente; P2 se mantiene sin acelerar
        for (int i = 0; i < 100; i++)
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.15), new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.True(p1.SpeedKmh > 40.0, $"Expected P1 speed > 40 km/h, got {p1.SpeedKmh:0.0} km/h");
        Assert.True(p2.SpeedKmh < 10.0, $"Expected P2 speed < 10 km/h, got {p2.SpeedKmh:0.0} km/h");

        // Ahora probar SetPlayer2Input con Step(dt, p1Input)
        session.SetPlayer2Input(new DriverInput(1.0, 0.0, 0.0));
        for (int i = 0; i < 100; i++)
        {
            session.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.True(p2.SpeedKmh > 35.0, $"P2 should accelerate via SetPlayer2Input, got {p2.SpeedKmh:0.0} km/h");
    }

    [Fact]
    public void StartQualifying_ComputesGridFromLapTimes_AndAppliesOrder()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var session = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Rapida5, seed: 505);
        session.StartQualifying();
        Assert.True(session.IsQualifyingSession);
        Assert.Equal(1, session.TotalLaps);
        Assert.True(session.LightsOut);

        // Con una vuelta muy rápida el jugador debe quedar P1 (Pole)
        var poleGrid = session.ComputeQualifyingGrid(playerLapTimeOverride: 55.0);
        Assert.Equal(20, poleGrid.Count);
        Assert.Equal(1, poleGrid[0].GridPosition);
        Assert.True(poleGrid[0].IsPlayer);

        session.ApplyQualifyingGridAndStartRace(playerLapTimeOverride: 55.0);
        Assert.False(session.IsQualifyingSession);
        Assert.Equal(1, session.PlayerCar.StartingPosition);
        Assert.Equal(5, session.TotalLaps);
        Assert.False(session.LightsOut);

        // Con una vuelta muy lenta debe quedar P20
        var lastGrid = session.ComputeQualifyingGrid(playerLapTimeOverride: 180.0);
        Assert.Equal(20, lastGrid[19].GridPosition);
        Assert.True(lastGrid[19].IsPlayer);
    }
}
