using F1.Simulation;

namespace F1.Simulation.Tests;

public class UrSurfaceRecoveryTests
{
    private static CarState MakeCar(TrackSample s, double lateral, double speedMs, bool facingOut = false)
    {
        var car = new CarState
        {
            Code = "TST",
            Team = TeamCatalog.Teams[0],
            Profile = TeamCatalog.Drivers[0],
            Position = s.Position + s.Normal * lateral,
            HeadingRad = facingOut ? s.Normal.AngleRad : s.Tangent.AngleRad,
            Velocity = (facingOut ? s.Normal : s.Tangent) * speedMs,
            Compound = TireCompound.Medium
        };
        car.ResetWheels(95.0);
        return car;
    }

    [Theory]
    [InlineData(0.0, SurfaceType.Asphalt)]
    [InlineData(7.5, SurfaceType.Asphalt)]
    [InlineData(8.3, SurfaceType.Kerb)]
    [InlineData(12.0, SurfaceType.Gravel)]
    [InlineData(20.0, SurfaceType.Grass)]
    public void Classify_ByLateralOffset(double lat, SurfaceType expected)
    {
        Assert.Equal(expected, SurfaceModel.Classify(lat, 7.5, false, 0.01));
        Assert.Equal(SurfaceType.Pit, SurfaceModel.Classify(lat, 7.5, true, 0.01));
    }

    [Fact]
    public void Kerb_OnlyOnCorners_StraightIsAsphalt()
    {
        Assert.Equal(SurfaceType.Asphalt, SurfaceModel.Classify(8.3, 7.5, false, 0.0));
    }

    [Fact]
    public void Grip_OrderedBySurface()
    {
        double a = SurfaceModel.GripMultiplier(SurfaceType.Asphalt, 0);
        double k = SurfaceModel.GripMultiplier(SurfaceType.Kerb, 0);
        double g = SurfaceModel.GripMultiplier(SurfaceType.Gravel, 0);
        double gr = SurfaceModel.GripMultiplier(SurfaceType.Grass, 0);
        Assert.True(a > k && k > g && g > gr);
    }

    [Fact]
    public void Step_SetsSurface_AndGravelSlowsCar()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var s = spline.SampleAt(0.3);
        double half = circuit.TrackWidthM * 0.5;
        var onRoad = MakeCar(s, 0.0, 60.0);
        var onGravel = MakeCar(s, half + 4.0, 60.0);
        for (int i = 0; i < 50; i++)
        {
            CarPhysics.Step(onRoad, new DriverInput(0.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            CarPhysics.Step(onGravel, new DriverInput(0.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }
        Assert.True(SurfaceModel.IsOffTrack(onGravel.Surface) || onGravel.Surface == SurfaceType.Kerb);
        Assert.True(onGravel.SpeedKmh < onRoad.SpeedKmh);
    }

    [Theory]
    [InlineData("monza")]
    [InlineData("suzuka")]
    [InlineData("monaco")]
    public void StuckOffTrack_AlwaysRecoversToTarmac(string id)
    {
        var circuit = CircuitCatalog.GetById(id);
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var s = spline.SampleAt(0.4);
        double half = circuit.TrackWidthM * 0.5;
        var car = MakeCar(s, half + 7.0, 0.0, facingOut: true);
        bool back = false;
        for (int i = 0; i < 60 * 25 && !back; i++)
        {
            CarPhysics.Step(car, new DriverInput(0.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
            back = Math.Abs(spline.ProjectPoint(car.Position).LateralOffsetM) <= half + 0.5;
        }
        Assert.True(back, $"Car remained stuck off track on {id}");
    }

    [Fact]
    public void BodyDamage_ReducesTopSpeed_AndWallImpactAddsDamage()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var s = spline.SampleAt(0.10);
        double half = circuit.TrackWidthM * 0.5;
        var car = MakeCar(s, half + 8.5, 38.0, facingOut: true);
        for (int i = 0; i < 6; i++)
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        Assert.True(car.BodyDamage > 0.0);
    }

    [Theory]
    [InlineData(RaceLengthPreset.Distancia25, 0.25)]
    [InlineData(RaceLengthPreset.Distancia50, 0.5)]
    public void LongRacePresets_ScaleRealDistance(RaceLengthPreset preset, double frac)
    {
        var c = CircuitCatalog.GetById("monza");
        int laps = c.ResolveLapCount(preset);
        Assert.Equal(Math.Max(preset == RaceLengthPreset.Distancia25 ? 3 : 5, (int)Math.Round(c.Laps * frac)), laps);
        Assert.True(c.ResolveLapCount(RaceLengthPreset.Completa) > laps);
    }

    [Fact]
    public void Start_IsStaggered_NotAllCarsLeaveAtOnce_AndNobodyMovesBeforeLightsOut()
    {
        var session = new F1Session(CircuitCatalog.GetById("monza"), RaceMode.GranPremio, RaceLengthPreset.Sprint3);
        for (int i = 0; i < 60 * 3; i++) session.Step(1.0 / 60.0, new DriverInput(1.0, 0.0, 0.0));
        Assert.False(session.LightsOut);
        Assert.All(session.Cars, c => Assert.True(c.SpeedKmh < 0.5));
        int safety = 0;
        while (!session.LightsOut && safety++ < 60 * 4)
        {
            session.Step(1.0 / 60.0, new DriverInput(1.0, 0.0, 0.0));
        }
        Assert.True(session.LightsOut);
        // Un tercio de segundo tras apagarse, no todos los coches IA han arrancado aún
        for (int i = 0; i < 20; i++) session.Step(1.0 / 60.0, new DriverInput(1.0, 0.0, 0.0));
        int moving = session.Cars.Count(c => c.SpeedKmh > 3.0);
        Assert.True(moving < session.Cars.Count, $"{moving} of {session.Cars.Count} moving");
        var delays = session.Cars.Where(c => !c.IsPlayer).Select(c => c.AiLaunchDelay).Distinct().Count();
        Assert.True(delays > 3);
    }

    [Fact]
    public void CarCollision_AddsBodyDamage_AndImpactFlash()
    {
        var session = new F1Session(CircuitCatalog.GetById("monza"), RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 42);
        var a = session.PlayerCar;
        var b = session.Cars.First(c => !c.IsPlayer);
        var s = session.Spline.SampleAt(0.20);
        a.Position = s.Position;
        a.HeadingRad = s.Tangent.AngleRad;
        a.Velocity = s.Tangent * 40.0;
        b.Position = s.Position + s.Tangent * 2.0;
        b.HeadingRad = s.Tangent.AngleRad;
        b.Velocity = s.Tangent * 10.0;
        session.Step(1.0 / 60.0, new DriverInput(1.0, 0.0, 0.0));
        Assert.True(a.BodyDamage > 0.0);
        Assert.True(b.BodyDamage > 0.0);
        Assert.True(a.ImpactFlash > 0.0);
        Assert.True(b.ImpactFlash > 0.0);
    }

    [Fact]
    public void FullRaceSim_NoCarStaysStuck_AndAiMakesNoNaN()
    {
        var session = new F1Session(CircuitCatalog.GetById("monza"), RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 7);
        for (int i = 0; i < 60 * 150; i++) session.Step(1.0 / 60.0, new DriverInput(0.8, 0.0, 0.0));
        Assert.All(session.Cars, c =>
        {
            Assert.False(double.IsNaN(c.Position.X));
            if (!c.IsPlayer) Assert.True(c.OffTrackSeconds < 10.0, $"{c.Code} off track {c.OffTrackSeconds:0.0}s");
        });
    }

    [Fact]
    public void KeyboardSteeringSmoother_RampsGently_ReachesFull_AndCountersFaster()
    {
        var s = new KeyboardSteeringSmoother();
        double tap = s.Update(1.0, 0.05);
        Assert.InRange(tap, 0.05, 0.25);

        double full = 0.0;
        for (int i = 0; i < 30; i++) full = s.Update(1.0, 1.0 / 60.0);
        Assert.Equal(1.0, full, 3);

        double afterCounter = s.Update(-1.0, 0.05);
        double counterDelta = 1.0 - afterCounter;
        Assert.True(counterDelta > tap, $"Counter-steer should respond faster than ramp-in: counter={counterDelta:0.000}, tap={tap:0.000}");

        s.Reset();
        Assert.Equal(0.0, s.CurrentSteer, 5);
        s.Update(1.0, 0.4);
        double released = s.Update(0.0, 0.05);
        Assert.True(released < 0.8 && released > 0.0, $"Release should smoothly re-center, got {released:0.000}");
    }

    [Fact]
    public void HighSpeedSteerPulse_TurnsGentlyWithoutSnapping()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var sample = spline.SampleAt(0.25);
        var car = MakeCar(sample, 0.0, 250.0 / 3.6);
        double initialHeading = car.HeadingRad;

        for (int i = 0; i < 6; i++)
        {
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, 1.0), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
        }

        double deltaDeg = Math.Abs((car.HeadingRad - initialHeading) * 180.0 / Math.PI);
        Assert.True(deltaDeg < 12.0, $"Expected gentle high-speed turn (<12 deg), got {deltaDeg:0.00} deg");
        Assert.True(deltaDeg > 1.0, $"Expected noticeable turning (>1 deg), got {deltaDeg:0.00} deg");
    }
}
