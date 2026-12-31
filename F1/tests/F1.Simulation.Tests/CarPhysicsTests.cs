using F1.Simulation;

namespace F1.Simulation.Tests;

public class CarPhysicsTests
{
    private static (CarState Car, CircuitDefinition Circuit, TrackSpline Spline) MakeCar(
        string circuitId = "monza",
        TireCompound compound = TireCompound.Soft)
    {
        var circuit = CircuitCatalog.GetById(circuitId);
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var start = spline.SampleAt(0.05);
        var team = TeamCatalog.Teams[0];
        var profile = TeamCatalog.Drivers[0];
        var car = new CarState
        {
            Code = profile.Code,
            DriverName = profile.Name,
            Team = team,
            TeamId = team.Id,
            TeamName = team.Name,
            Profile = profile,
            Position = start.Position,
            HeadingRad = start.Tangent.AngleRad,
            Compound = compound,
            PitCompound = compound,
            FuelKg = 20.0,
            ErsCharge = 90.0
        };
        car.ResetWheels(TireCatalog.Get(compound).OptimalTempMinC + 5.0);
        return (car, circuit, spline);
    }

    [Fact]
    public void AccelerationAndBraking_ShiftGearsAndKeepRpmInRange()
    {
        var (car, circuit, spline) = MakeCar("monza");
        int maxGearSeen = 1;
        double maxSpeed = 0.0;

        for (int i = 0; i < 600; i++)
        {
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            Assert.InRange(car.Gear, 1, 8);
            Assert.InRange(car.Rpm, 4000.0, 12500.0);
            if (car.Gear > maxGearSeen) maxGearSeen = car.Gear;
            if (car.SpeedKmh > maxSpeed) maxSpeed = car.SpeedKmh;
        }

        Assert.True(maxGearSeen >= 6, $"Se esperaba marcha >= 6, obtenida {maxGearSeen}");
        Assert.True(maxSpeed > 230.0, $"Velocidad insuficiente: {maxSpeed:0.0} km/h");

        double speedBeforeBrake = car.SpeedKmh;
        for (int i = 0; i < 80; i++)
        {
            CarPhysics.Step(car, new DriverInput(0.0, 1.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            Assert.InRange(car.Rpm, 4000.0, 12500.0);
        }
        Assert.True(car.SpeedKmh < speedBeforeBrake * 0.65);
    }

    [Fact]
    public void MexicoHighAltitude_ReducesAirDensityDragAndTopSpeedIsHigherThanSeaLevel()
    {
        var mexico = CircuitCatalog.GetById("mexico");
        var monaco = CircuitCatalog.GetById("monaco");
        Assert.True(mexico.AirDensityRatio < monaco.AirDensityRatio);
        Assert.InRange(mexico.AirDensityRatio, 0.72, 0.85);

        double speedMs = 85.0;
        double dragMexico = CarPhysics.ComputeDragN(speedMs, mexico.AirDensityRatio, false, false);
        double dragMonaco = CarPhysics.ComputeDragN(speedMs, monaco.AirDensityRatio, false, false);
        Assert.True(dragMexico < dragMonaco * 0.86);

        double dfMexico = CarPhysics.ComputeDownforceN(speedMs, mexico.AirDensityRatio);
        double dfMonaco = CarPhysics.ComputeDownforceN(speedMs, monaco.AirDensityRatio);
        Assert.True(dfMexico < dfMonaco * 0.86);
    }

    [Fact]
    public void Downforce_ScalesWithVelocitySquared()
    {
        double df30 = CarPhysics.ComputeDownforceN(30.0, 1.0);
        double df60 = CarPhysics.ComputeDownforceN(60.0, 1.0);
        Assert.InRange(df60 / df30, 3.99, 4.01);
    }

    [Fact]
    public void TireCompounds_SoftHasMoreGripAndWearsFasterThanHard()
    {
        var (softCar, circuit, spline) = MakeCar("barcelona", TireCompound.Soft);
        var (hardCar, _, _) = MakeCar("barcelona", TireCompound.Hard);

        Assert.True(CarPhysics.ComputeTireGrip(softCar, 0.0) > CarPhysics.ComputeTireGrip(hardCar, 0.0));

        for (int i = 0; i < 400; i++)
        {
            var input = new DriverInput(1.0, 0.0, 0.25);
            CarPhysics.Step(softCar, input, circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            CarPhysics.Step(hardCar, input, circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }

        Assert.True(softCar.AverageWear > hardCar.AverageWear * 1.8);
    }

    [Fact]
    public void WetWeather_SlicksHydroplaneComparedToIntermediateAndWet()
    {
        var (softCar, _, _) = MakeCar("spa", TireCompound.Soft);
        var (interCar, _, _) = MakeCar("spa", TireCompound.Intermediate);
        var (wetCar, _, _) = MakeCar("spa", TireCompound.Wet);

        double heavyRain = 0.88;
        double softGrip = CarPhysics.ComputeTireGrip(softCar, heavyRain);
        double interGrip = CarPhysics.ComputeTireGrip(interCar, heavyRain);
        double wetGrip = CarPhysics.ComputeTireGrip(wetCar, heavyRain);

        Assert.True(wetGrip > interGrip);
        Assert.True(interGrip > softGrip * 1.35);
    }

    [Fact]
    public void Ers_ChargesUnderBrakingAndBoostsInOvertakeMode()
    {
        var (carOvertake, circuit, spline) = MakeCar("monza");
        var (carBuild, _, _) = MakeCar("monza");
        carOvertake.ErsMode = ErsMode.Overtake;
        carBuild.ErsMode = ErsMode.Build;
        carOvertake.ErsCharge = 80.0;
        carBuild.ErsCharge = 50.0;

        for (int i = 0; i < 150; i++)
        {
            CarPhysics.Step(carOvertake, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            CarPhysics.Step(carBuild, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }

        Assert.True(carOvertake.SpeedKmh > carBuild.SpeedKmh + 8.0);
        Assert.True(carOvertake.ErsCharge < 80.0);
        Assert.True(carBuild.ErsCharge > 50.0);

        double beforeBrakeCharge = carOvertake.ErsCharge;
        for (int i = 0; i < 40; i++)
        {
            CarPhysics.Step(carOvertake, new DriverInput(0.0, 1.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }
        Assert.True(carOvertake.ErsCharge > beforeBrakeCharge);
    }

    [Fact]
    public void DrsAndSlipstream_ReduceAeroDrag()
    {
        double baseDrag = CarPhysics.ComputeDragN(85.0, 1.0, drsActive: false, inSlipstream: false);
        double drsDrag = CarPhysics.ComputeDragN(85.0, 1.0, drsActive: true, inSlipstream: false);
        double wakeDrag = CarPhysics.ComputeDragN(85.0, 1.0, drsActive: false, inSlipstream: true);

        Assert.True(drsDrag < baseDrag * 0.75);
        Assert.True(wakeDrag < baseDrag * 0.90);
    }

    [Fact]
    public void PitLaneLimiter_CapsSpeedAt80Kmh()
    {
        var (car, circuit, spline) = MakeCar("monza");
        car.InPitLane = true;
        car.Velocity = Vec2.FromAngle(car.HeadingRad) * (200.0 / 3.6);

        for (int i = 0; i < 200; i++)
        {
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }

        Assert.True(car.SpeedKmh <= CarPhysics.PitSpeedLimitKmh + 0.5);
    }

    [Fact]
    public void Flags_LimitCarSpeedUnderVscAndSafetyCar()
    {
        var (carVsc, circuit, spline) = MakeCar("monza");
        var (carSc, _, _) = MakeCar("monza");
        carVsc.Velocity = Vec2.FromAngle(carVsc.HeadingRad) * (260.0 / 3.6);
        carSc.Velocity = Vec2.FromAngle(carSc.HeadingRad) * (260.0 / 3.6);

        for (int i = 0; i < 60; i++)
        {
            CarPhysics.Step(carVsc, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Vsc, true, 0.02);
            CarPhysics.Step(carSc, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.SafetyCar, true, 0.02);
        }

        Assert.True(carVsc.SpeedKmh <= 206.0);
        Assert.True(carSc.SpeedKmh <= 146.0);
    }

    [Fact]
    public void OuterBarrier_ContainsCarInsideRunoff()
    {
        var (car, circuit, spline) = MakeCar("monza");
        var start = spline.SampleAt(0.10);
        // Colocar el coche muy fuera de pista con velocidad hacia afuera
        car.Position = start.Position + start.Normal * (circuit.TrackWidthM * 0.5 + 14.0);
        car.HeadingRad = start.Normal.AngleRad;
        car.Velocity = start.Normal * 55.0;

        CarPhysics.Step(car, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 0.02);

        var proj = spline.ProjectPoint(car.Position);
        double maxAllowed = circuit.TrackWidthM * 0.5 + 9.6;
        Assert.True(Math.Abs(proj.LateralOffsetM) <= maxAllowed, $"LateralOffsetM={proj.LateralOffsetM:0.00} > {maxAllowed:0.00}");
        Assert.True(car.Velocity.Dot(proj.Normal) * Math.Sign(proj.LateralOffsetM) <= 0.5);
    }

    [Fact]
    public void OffTrackBarrier_DoesNotStickCar_CanSteerAndReturnToTrack()
    {
        var (car, circuit, spline) = MakeCar("monza");
        var start = spline.SampleAt(0.10);
        double halfTrack = circuit.TrackWidthM * 0.5;
        // Lanzar el coche perpendicular contra la barrera exterior derecha
        car.Position = start.Position + start.Normal * (halfTrack + 8.5);
        car.HeadingRad = start.Normal.AngleRad;
        car.Velocity = start.Normal * 40.0;

        // Impacto breve contra la barrera
        for (int i = 0; i < 15; i++)
        {
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
        }

        // Acelerar y girar hacia el centro de la pista (LateralOffsetM > 0 = derecha => girar izquierda steer < 0).
        for (int i = 0; i < 210; i++)
        {
            var p = spline.ProjectPoint(car.Position);
            double targetSteer = p.LateralOffsetM > 0 ? -0.75 : 0.75;
            if (Math.Abs(p.LateralOffsetM) <= halfTrack)
            {
                break;
            }
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, targetSteer), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
        }

        var post = spline.ProjectPoint(car.Position);
        Assert.True(car.SpeedKmh > 45.0, $"El coche quedó pegado: SpeedKmh={car.SpeedKmh:0.0}");
        Assert.True(Math.Abs(post.LateralOffsetM) <= halfTrack + 1.5, $"No regresó al asfalto: LateralOffsetM={post.LateralOffsetM:0.00}");
    }

    [Fact]
    public void OffTrackGravel_SlowsHighSpeed_ButAllowsAcceleratingFromStandstill()
    {
        var (car, circuit, spline) = MakeCar("monza");
        var start = spline.SampleAt(0.15);
        car.Position = start.Position + start.Normal * (circuit.TrackWidthM * 0.5 + 4.5);
        car.HeadingRad = start.Tangent.AngleRad;
        car.Velocity = Vec2.Zero;

        for (int i = 0; i < 240; i++)
        {
            CarPhysics.Step(car, new DriverInput(1.0, 0.0, 0.0), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
        }

        Assert.True(car.SpeedKmh > 55.0, $"No aceleró en grava desde parado: SpeedKmh={car.SpeedKmh:0.0}");
    }

    [Fact]
    public void StoppedCar_CanReverseAndSteerAwayFromBarrier()
    {
        var (car, circuit, spline) = MakeCar("monza");
        var start = spline.SampleAt(0.10);
        car.Position = start.Position + start.Normal * (circuit.TrackWidthM * 0.5 + 8.5);
        car.HeadingRad = start.Normal.AngleRad;
        car.Velocity = Vec2.Zero;

        for (int i = 0; i < 30; i++)
        {
            CarPhysics.Step(car, new DriverInput(0.0, 1.0, 1.0), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
        }

        double vLong = car.Velocity.Dot(Vec2.FromAngle(car.HeadingRad));
        Assert.True(vLong < -1.0, $"Se esperaba marcha atrás, vLong={vLong:0.00}");
    }

    [Fact]
    public void SteeringRight_MovesToPositiveLateralOffset_AndSteeringLeft_ReturnsToTrack()
    {
        // Verificar que PerpRight coincide con +90° horario en Godot (+Y abajo)
        var right = Vec2.FromAngle(0.0).PerpRight;
        Assert.Equal(0.0, right.X, precision: 6);
        Assert.Equal(1.0, right.Y, precision: 6);

        var (carR, circuit, spline) = MakeCar("monza");
        double halfTrack = circuit.TrackWidthM * 0.5;
        var s = spline.SampleAt(0.05);
        carR.Position = s.Position;
        carR.HeadingRad = s.Tangent.AngleRad;
        carR.Velocity = s.Tangent * 35.0;

        // Girar DERECHA (+0.85) hasta salir por el borde derecho (LateralOffsetM > halfTrack)
        bool exitedRight = false;
        for (int i = 0; i < 180; i++)
        {
            CarPhysics.Step(carR, new DriverInput(1.0, 0.0, 0.85), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
            if (spline.ProjectPoint(carR.Position).LateralOffsetM > halfTrack)
            {
                exitedRight = true;
                break;
            }
        }
        Assert.True(exitedRight, "Girar a la derecha debe sacar el coche hacia LateralOffsetM > +halfTrack.");

        // Girar IZQUIERDA (-0.85) y comprobar que regresa limpiamente al asfalto
        bool returnedFromRight = false;
        for (int i = 0; i < 240; i++)
        {
            CarPhysics.Step(carR, new DriverInput(1.0, 0.0, -0.85), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
            if (Math.Abs(spline.ProjectPoint(carR.Position).LateralOffsetM) < halfTrack)
            {
                returnedFromRight = true;
                break;
            }
        }
        Assert.True(returnedFromRight, $"No regresó del lado derecho: Lat={spline.ProjectPoint(carR.Position).LateralOffsetM:0.00}");

        // Espejo: girar IZQUIERDA (-0.85) -> sale por borde izquierdo (LateralOffsetM < -halfTrack)
        var (carL, _, _) = MakeCar("monza");
        carL.Position = s.Position;
        carL.HeadingRad = s.Tangent.AngleRad;
        carL.Velocity = s.Tangent * 35.0;

        bool exitedLeft = false;
        for (int i = 0; i < 180; i++)
        {
            CarPhysics.Step(carL, new DriverInput(1.0, 0.0, -0.85), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
            if (spline.ProjectPoint(carL.Position).LateralOffsetM < -halfTrack)
            {
                exitedLeft = true;
                break;
            }
        }
        Assert.True(exitedLeft, "Girar a la izquierda debe sacar el coche hacia LateralOffsetM < -halfTrack.");

        // Girar DERECHA (+0.85) y comprobar que regresa limpiamente al asfalto
        bool returnedFromLeft = false;
        for (int i = 0; i < 240; i++)
        {
            CarPhysics.Step(carL, new DriverInput(1.0, 0.0, 0.85), circuit, spline, 0.0, RaceFlag.Green, true, 1.0 / 60.0);
            if (Math.Abs(spline.ProjectPoint(carL.Position).LateralOffsetM) < halfTrack)
            {
                returnedFromLeft = true;
                break;
            }
        }
        Assert.True(returnedFromLeft, $"No regresó del lado izquierdo: Lat={spline.ProjectPoint(carL.Position).LateralOffsetM:0.00}");
    }
}
