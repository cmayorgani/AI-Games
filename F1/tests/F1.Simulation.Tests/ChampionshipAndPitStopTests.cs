using F1.Simulation;

namespace F1.Simulation.Tests;

public class ChampionshipAndPitStopTests
{
    [Fact]
    public void TireWear_OrderedByCompoundDurability_SoftWearsFasterThanMediumAndHard()
    {
        var circuit = CircuitCatalog.GetById("barcelona");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);
        var start = spline.SampleAt(0.05);

        CarState CreateCar(TireCompound compound)
        {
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
                TireCompound = compound,
                PitCompound = compound,
                FuelKg = 20.0
            };
            car.ResetWheels(TireCatalog.Get(compound).OptimalTempMinC + 5.0);
            return car;
        }

        var softCar = CreateCar(TireCompound.Soft);
        var mediumCar = CreateCar(TireCompound.Medium);
        var hardCar = CreateCar(TireCompound.Hard);

        for (int i = 0; i < 450; i++)
        {
            var input = new DriverInput(1.0, 0.0, 0.22);
            CarPhysics.Step(softCar, input, circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            CarPhysics.Step(mediumCar, input, circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
            CarPhysics.Step(hardCar, input, circuit, spline, 0.0, RaceFlag.Green, true, 0.02);
        }

        Assert.InRange(softCar.TireWear, 0.0, 1.0);
        Assert.InRange(mediumCar.TireWear, 0.0, 1.0);
        Assert.InRange(hardCar.TireWear, 0.0, 1.0);
        Assert.True(softCar.TireWear > mediumCar.TireWear, $"Soft ({softCar.TireWear:0.000}) debe desgastarse más que Medium ({mediumCar.TireWear:0.000}).");
        Assert.True(mediumCar.TireWear > hardCar.TireWear, $"Medium ({mediumCar.TireWear:0.000}) debe desgastarse más que Hard ({hardCar.TireWear:0.000}).");
    }

    [Fact]
    public void RainWeatherCondition_PenalizesSlicksWhileIntermediateMaintainsGrip()
    {
        var circuit = CircuitCatalog.GetById("silverstone");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, WeatherState.Seco, seed: 12);
        session.SetWeatherCondition(WeatherCondition.Rain);

        Assert.Equal(WeatherCondition.Rain, session.WeatherCondition);
        Assert.True(session.Wetness > 0.35);

        CarState MakeCar(TireCompound compound)
        {
            var c = new CarState { TireCompound = compound, Profile = TeamCatalog.Drivers[0], Team = TeamCatalog.Teams[0] };
            c.ResetWheels(TireCatalog.Get(compound).OptimalTempMinC + 5.0);
            return c;
        }

        var softCar = MakeCar(TireCompound.Soft);
        var mediumCar = MakeCar(TireCompound.Medium);
        var hardCar = MakeCar(TireCompound.Hard);
        var interCar = MakeCar(TireCompound.Intermediate);

        double drySoftGrip = CarPhysics.ComputeTireGrip(softCar, 0.0);
        double rainSoftGrip = CarPhysics.ComputeTireGrip(softCar, session.Wetness);
        double rainMediumGrip = CarPhysics.ComputeTireGrip(mediumCar, session.Wetness);
        double rainHardGrip = CarPhysics.ComputeTireGrip(hardCar, session.Wetness);
        double rainInterGrip = CarPhysics.ComputeTireGrip(interCar, session.Wetness);

        Assert.True(rainSoftGrip < drySoftGrip * 0.80, "Los slicks Blandos deben perder agarre notable en lluvia.");
        Assert.True(rainInterGrip > rainSoftGrip, $"Intermediate ({rainInterGrip:0.000}) debe superar a Soft ({rainSoftGrip:0.000}) en lluvia.");
        Assert.True(rainInterGrip > rainMediumGrip, $"Intermediate ({rainInterGrip:0.000}) debe superar a Medium ({rainMediumGrip:0.000}) en lluvia.");
        Assert.True(rainInterGrip > rainHardGrip, $"Intermediate ({rainInterGrip:0.000}) debe superar a Hard ({rainHardGrip:0.000}) en lluvia.");

        session.SetWeatherCondition(WeatherCondition.Dry);
        Assert.Equal(WeatherCondition.Dry, session.WeatherCondition);
        Assert.True(CarPhysics.ComputeTireGrip(softCar, session.Wetness) > CarPhysics.ComputeTireGrip(interCar, session.Wetness));
    }

    [Fact]
    public void RequestPitStop_CrossingStartFinish_StopsForAbout2Point6Sec_ChangesCompoundAndResetsWear()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 77);
        var player = session.PlayerCar;

        player.TireWear = 0.72;
        Assert.InRange(player.TireWear, 0.71, 0.73);

        session.RequestPitStop(TireCompound.Hard);
        Assert.True(player.PitRequested);
        Assert.Equal(TireCompound.Hard, player.PitCompound);

        // Posicionar justo antes de la línea de meta (después de PitEntryT) y cruzar meta
        var preLine = session.Spline.SampleAt(0.985);
        var postLine = session.Spline.SampleAt(0.015);
        player.Position = preLine.Position;
        player.HeadingRad = preLine.Tangent.AngleRad;
        player.Velocity = preLine.Tangent * (180.0 / 3.6);
        player.PrevNormalizedT = 0.980;
        player.NormalizedT = 0.985;

        // Mover cruzando la línea de meta en el siguiente Step
        player.Position = postLine.Position;
        player.HeadingRad = postLine.Tangent.AngleRad;
        session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));

        Assert.True(player.InPitLane, "Al cruzar meta con PitRequested=true el coche debe entrar a boxes.");
        Assert.InRange(player.PitStopTimer, 2.3, 2.9);
        Assert.Equal(0, player.PitStopsCompleted);

        // En el siguiente tick el coche permanece frenado (0 km/h) en su box
        session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        Assert.Equal(0.0, player.SpeedKmh, 2);

        // Avanzar ~2.0 s: sigue detenido en boxes
        for (int i = 0; i < 99; i++)
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }
        Assert.True(player.PitStopTimer > 0.0);
        Assert.Equal(0, player.PitStopsCompleted);

        // Avanzar +1.2 s: completa parada (~2.6 s total)
        for (int i = 0; i < 60; i++)
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }

        Assert.Equal(0.0, player.PitStopTimer, 4);
        Assert.False(player.PitRequested);
        Assert.Equal(1, player.PitStopsCompleted);
        Assert.Equal(TireCompound.Hard, player.TireCompound);
        Assert.True(player.TireWear < 0.01, $"Se esperaba desgaste ~0.0 tras pit stop, obtenido {player.TireWear:0.0000}");
    }

    [Fact]
    public void Championship_OfficialF1Points_ScoresDriversAndConstructorsCorrectly()
    {
        var champ = new ChampionshipState();
        Assert.Equal(1, champ.CurrentRound);
        Assert.False(champ.SeasonCompleted);
        Assert.Equal(new[] { 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 }, ChampionshipState.OfficialPointsTable);

        // Orden fijo con los 20 pilotos reales
        var order = TeamCatalog.Drivers.Select(d => d.Code).ToArray();
        // VER (redbull) P1 -> 25, LAW (redbull) P2 -> 18  => redbull = 43
        // LEC (ferrari) P3 -> 15, HAM (ferrari) P4 -> 12  => ferrari = 27
        // NOR (mclaren) P5 -> 10, PIA (mclaren) P6 -> 8   => mclaren = 18
        // RUS (mercedes) P7 -> 6, ANT (mercedes) P8 -> 4  => mercedes = 10
        // ALO (astonmartin) P9 -> 2, STR (astonmartin) P10 -> 1 => astonmartin = 3
        // P11..P20 -> 0 pts
        champ.RecordRaceResult("melbourne", "Albert Park", order, playerPosition: 4);

        var drivers = champ.GetDriverStandings();
        var constructors = champ.GetConstructorStandings();
        Assert.Equal(20, drivers.Count);
        Assert.Equal(10, constructors.Count);

        Assert.Equal("VER", drivers[0].Code);
        Assert.Equal(25, drivers[0].Points);
        Assert.Equal(1, drivers[0].Wins);
        Assert.Equal(1, drivers[0].Podiums);
        Assert.Equal(18, champ.GetDriverPoints("LAW"));
        Assert.Equal(15, champ.GetDriverPoints("LEC"));
        Assert.Equal(12, champ.GetDriverPoints("HAM"));
        Assert.Equal(10, champ.GetDriverPoints("NOR"));
        Assert.Equal(8, champ.GetDriverPoints("PIA"));
        Assert.Equal(6, champ.GetDriverPoints("RUS"));
        Assert.Equal(4, champ.GetDriverPoints("ANT"));
        Assert.Equal(2, champ.GetDriverPoints("ALO"));
        Assert.Equal(1, champ.GetDriverPoints("STR"));
        Assert.Equal(0, champ.GetDriverPoints("GAS"));
        Assert.Equal(0, champ.GetDriverPoints("BOR"));

        Assert.Equal("redbull", constructors[0].TeamId);
        Assert.Equal(43, constructors[0].Points);
        Assert.Equal(1, constructors[0].Wins);
        Assert.Equal(27, champ.GetConstructorPoints("ferrari"));
        Assert.Equal(18, champ.GetConstructorPoints("mclaren"));
        Assert.Equal(10, champ.GetConstructorPoints("mercedes"));
        Assert.Equal(3, champ.GetConstructorPoints("astonmartin"));
        Assert.Equal(0, champ.GetConstructorPoints("alpine"));

        // Verificar suma total de puntos F1 por GP (25+18+15+12+10+8+6+4+2+1 = 101)
        Assert.Equal(101, drivers.Sum(d => d.Points));
        Assert.Equal(101, constructors.Sum(t => t.Points));
    }

    [Fact]
    public void Championship_AdvanceRound_Completes24GpsAndPersistsViaJson()
    {
        var champ = new ChampionshipState();
        var order = TeamCatalog.Drivers.Select(d => d.Code).ToArray();

        for (int round = 1; round <= ChampionshipState.TotalRounds; round++)
        {
            Assert.Equal(round, champ.CurrentRound);
            Assert.False(champ.SeasonCompleted);
            champ.RecordRaceResult(champ.CurrentCircuit.Id, champ.CurrentCircuit.Name, order, playerPosition: 1);
            champ.AdvanceRound();
        }

        Assert.True(champ.SeasonCompleted);
        Assert.Equal(24, champ.Results.Count);
        Assert.Equal(24 * 25, champ.GetDriverPoints("VER"));
        Assert.Equal(24 * 43, champ.GetConstructorPoints("redbull"));

        // Persistencia ida y vuelta
        string json = champ.Serialize();
        var restored = ChampionshipState.Deserialize(json);
        Assert.True(restored.SeasonCompleted);
        Assert.Equal(24, restored.CurrentRound);
        Assert.Equal(24, restored.Results.Count);
        Assert.Equal(600, restored.GetDriverPoints("VER"));
        Assert.Equal(1032, restored.GetConstructorPoints("redbull"));

        // Reset vuelve a ronda 1 limpia
        restored.Reset();
        Assert.Equal(1, restored.CurrentRound);
        Assert.False(restored.SeasonCompleted);
        Assert.Empty(restored.Results);
        Assert.Equal(0, restored.GetDriverPoints("VER"));
        Assert.Equal(0, restored.GetConstructorPoints("redbull"));
    }
}
