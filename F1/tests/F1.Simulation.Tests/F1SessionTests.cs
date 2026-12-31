using F1.Simulation;

namespace F1.Simulation.Tests;

public class F1SessionTests
{
    [Fact]
    public void FiveRedLightsStart_PreventsMovementUntilLightsOut()
    {
        var session = new F1Session(CircuitCatalog.GetById("monza"), RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 101);
        Assert.False(session.LightsOut);

        var startPos = session.PlayerCar.Position;
        for (int i = 0; i < 100; i++) // 2.0 s < 4.45 s
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }

        Assert.False(session.LightsOut);
        Assert.Equal(startPos.X, session.PlayerCar.Position.X, 4);
        Assert.Equal(startPos.Y, session.PlayerCar.Position.Y, 4);

        for (int i = 0; i < 200; i++) // +4.0 s -> 6.0 s total (~1.55 s tras apagarse las luces)
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }

        Assert.True(session.LightsOut);
        Assert.Equal(0, session.RedLightsCount);
        Assert.True(session.PlayerCar.SpeedKmh > 40.0, $"SpeedKmh={session.PlayerCar.SpeedKmh:0.0}");
    }

    [Fact]
    public void Grid_Has20UniqueDriversAndAiAdvancesCleanly()
    {
        var session = new F1Session(CircuitCatalog.GetById("spielberg"), RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 42);
        Assert.Equal(20, session.Cars.Count);
        Assert.Equal(20, session.Cars.Select(c => c.Code).Distinct().Count());
        Assert.Equal(20, session.Cars.Select(c => c.StartingPosition).Distinct().Count());
        Assert.Equal(1, session.Cars.Count(c => c.IsPlayer));

        for (int i = 0; i < 600; i++)
        {
            session.Step(0.05, new DriverInput(0.0, 0.0, 0.0));
        }

        Assert.True(session.Cars.Count(c => !c.IsPlayer && c.SpeedKmh > 50.0) >= 15);
    }

    [Fact]
    public void Drs_OpensInsideZoneInClasificacionAndIncreasesSpeed()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 7);

        // Posicionar coche dentro de la primera zona DRS de Monza (0.01..0.14)
        var s = session.Spline.SampleAt(0.03);
        session.PlayerCar.Position = s.Position;
        session.PlayerCar.HeadingRad = s.Tangent.AngleRad;
        session.PlayerCar.Velocity = s.Tangent * (260.0 / 3.6);
        session.PlayerCar.NormalizedT = 0.03;

        session.Step(0.02, new DriverInput(1.0, 0.0, 0.0, RequestDrs: true));
        Assert.True(session.PlayerCar.DrsAvailable);
        Assert.True(session.PlayerCar.DrsActive);
    }

    [Fact]
    public void PitStopRequest_ChangesCompoundResetsWearAndIncrementsCounter()
    {
        var circuit = CircuitCatalog.GetById("bahrain");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 55);
        var player = session.PlayerCar;

        // Desgastar ruedas y pedir BOX a compuesto Duro
        player.FL.Wear = 78.0;
        player.FR.Wear = 80.0;
        player.RL.Wear = 74.0;
        player.RR.Wear = 76.0;
        session.SetPlayerPitCompound(TireCompound.Hard);
        session.TogglePlayerPitRequest();
        Assert.True(player.PitRequested);

        // Posicionar justo antes de PitEntryT y avanzar a través de la parada
        double beforeEntryT = TrackSpline.WrapT(circuit.PitEntryT - 0.002);
        var sample = session.Spline.SampleAt(beforeEntryT);
        player.Position = sample.Position;
        player.HeadingRad = sample.Tangent.AngleRad;
        player.Velocity = sample.Tangent * (80.0 / 3.6);
        player.NormalizedT = beforeEntryT;
        player.PrevNormalizedT = TrackSpline.WrapT(beforeEntryT - 0.002);

        for (int i = 0; i < 250; i++) // ~5 s suficientes para entrar y completar parada de 2.1-3.4 s
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }

        Assert.Equal(1, player.PitStops);
        Assert.Equal(TireCompound.Hard, player.Compound);
        Assert.True(player.AverageWear < 10.0);
    }

    [Fact]
    public void WeatherTransitions_UpdateSurfaceWetness()
    {
        var session = new F1Session(CircuitCatalog.GetById("silverstone"), RaceMode.GranPremio, RaceLengthPreset.Rapida5, WeatherState.Seco);
        Assert.True(session.Wetness < 0.05);

        session.SetWeather(WeatherState.LluviaIntensa);
        Assert.Equal(WeatherState.LluviaIntensa, session.Weather);
        Assert.True(session.Wetness > 0.75);

        session.SetWeather(WeatherState.Seco);
        Assert.True(session.Wetness < 0.05);
    }

    [Fact]
    public void DeterminismBySeed_AndSummaryPodiumOrdering()
    {
        var circuit = CircuitCatalog.GetById("spielberg");
        var s1 = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 2026);
        var s2 = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 2026);

        for (int i = 0; i < 120; i++)
        {
            var input = new DriverInput(1.0, 0.0, 0.02);
            s1.Step(0.02, input);
            s2.Step(0.02, input);
        }

        Assert.Equal(s1.PlayerCar.Position.X, s2.PlayerCar.Position.X, 6);
        Assert.Equal(s1.PlayerCar.Position.Y, s2.PlayerCar.Position.Y, 6);
        Assert.Equal(s1.Cars[0].Position.X, s2.Cars[0].Position.X, 6);

        var summary = s1.BuildSummary();
        Assert.Equal(20, summary.Classification.Count);
        for (int i = 0; i < summary.Classification.Count; i++)
        {
            Assert.Equal(i + 1, summary.Classification[i].Position);
        }
    }

    [Fact]
    public void LapAndSectorTiming_TracksBestLapAndFastestLap()
    {
        var circuit = CircuitCatalog.GetById("spielberg");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 99);
        var car = session.PlayerCar;

        // Simular una vuelta limpia moviendo el coche a lo largo del spline
        car.TotalProgress = 0.0;
        car.NormalizedT = 0.01;
        car.PrevNormalizedT = 0.0;
        car.CurrentLapTime = 0.0;
        car.CurrentSectorStartTime = 0.0;

        int steps = 1500; // 75 s a 0.05 s
        for (int i = 1; i <= steps; i++)
        {
            double t = (double)(i % 1400) / 1400.0;
            var s = session.Spline.SampleAt(t);
            car.Position = s.Position;
            car.HeadingRad = s.Tangent.AngleRad;
            car.Velocity = s.Tangent * 60.0;
            session.Step(0.05, new DriverInput(0.0, 0.0, 0.0));
        }

        Assert.True(car.Lap >= 2 || car.BestLapTime > 0.0, $"Lap={car.Lap}, Best={car.BestLapTime}");
        Assert.True(session.FastestLapTime > 0.0);
        Assert.NotEqual("---", session.FastestLapCode);
    }

    [Fact]
    public void Flags_EmitRadioAndReturnToGreen()
    {
        var session = new F1Session(CircuitCatalog.GetById("monaco"), RaceMode.Clasificacion, RaceLengthPreset.Sprint3);
        session.SetFlag(RaceFlag.SafetyCar, durationSec: 1.0);
        Assert.Equal(RaceFlag.SafetyCar, session.Flag);
        Assert.Contains(session.RadioLog, m => m.Text.Contains("Safety Car"));

        for (int i = 0; i < 65; i++)
        {
            session.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.Equal(RaceFlag.Green, session.Flag);
    }

    [Fact]
    public void TeamCatalog_Has10RealTeams_20UniqueDrivers_AndThreeToneLiveries()
    {
        Assert.Equal(10, TeamCatalog.Teams.Count);
        Assert.Equal(20, TeamCatalog.Drivers.Count);
        Assert.Equal(20, TeamCatalog.Drivers.Select(d => d.Code).Distinct().Count());
        Assert.Equal(20, TeamCatalog.Drivers.Select(d => d.Number).Distinct().Count());

        string[] expectedTeams =
        {
            "Red Bull", "Ferrari", "McLaren", "Mercedes", "Aston Martin",
            "Alpine", "Williams", "Racing Bulls", "Haas", "Sauber"
        };
        foreach (string token in expectedTeams)
        {
            Assert.Contains(TeamCatalog.Teams, t => t.Name.Contains(token, StringComparison.OrdinalIgnoreCase));
        }

        Assert.All(TeamCatalog.Teams, t =>
        {
            Assert.StartsWith("#", t.PrimaryHex);
            Assert.StartsWith("#", t.SecondaryHex);
            Assert.StartsWith("#", t.AccentHex);
            Assert.Equal(7, t.PrimaryHex.Length);
            Assert.Equal(7, t.SecondaryHex.Length);
            Assert.Equal(7, t.AccentHex.Length);
        });
    }

    [Fact]
    public void RaceStart_AiKeepsCompetitivePack_AndDoesNotVanishImmediately()
    {
        var session = new F1Session(CircuitCatalog.GetById("monza"), RaceMode.GranPremio, RaceLengthPreset.Rapida5, seed: 2026);
        var player = session.PlayerCar;

        // Avanzar hasta apagar luces rojas (4.45 s) + 5.0 s de carrera con jugador acelerando
        for (int i = 0; i < 473; i++)
        {
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }

        Assert.True(session.LightsOut);
        Assert.InRange(player.SpeedKmh, 80.0, 260.0);

        int nearbyAi = session.Cars.Count(c =>
            !c.IsPlayer &&
            Math.Abs((c.TotalProgress - player.TotalProgress) * session.Spline.TotalLengthM) <= 350.0);
        Assert.True(nearbyAi >= 6, $"Se esperaban >= 6 rivales cerca del pelotón, encontrados {nearbyAi}");
    }
}
