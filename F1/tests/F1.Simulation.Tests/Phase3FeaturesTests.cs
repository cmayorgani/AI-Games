using F1.Simulation;

namespace F1.Simulation.Tests;

public class Phase3FeaturesTests
{
    [Fact]
    public void QualifyingSimulator_Eliminates5InQ1_5InQ2_10InQ3_AndBuildsValid20CarGrid()
    {
        var circuit = CircuitCatalog.GetById("silverstone");
        var result = QualifyingSimulator.Run(circuit, TeamCatalog.Drivers, WeatherState.Seco, seed: 2026, playerDriverCode: "HAM");

        Assert.Equal(20, result.Q1Results.Count);
        Assert.Equal(5, result.Q1Eliminated.Count);
        Assert.Equal(15, result.Q2Results.Count);
        Assert.Equal(5, result.Q2Eliminated.Count);
        Assert.Equal(10, result.Q3Results.Count);

        Assert.Equal(20, result.StartingGrid.Count);
        Assert.Equal(20, result.StartingGrid.Select(r => r.Code).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 20), result.StartingGrid.Select(r => r.GridPosition));

        Assert.Equal(result.Q3Results[0].Code, result.PoleDriverCode);
        Assert.Equal(result.Q3Results[0].LapTimeSec, result.PoleLapTimeSec, 6);
        Assert.True(result.PoleLapTimeSec > 40.0);

        // Ningún eliminado de Q1 debe aparecer en Q2 ni Q3
        var q1ElimCodes = result.Q1Eliminated.Select(e => e.Code).ToHashSet();
        Assert.DoesNotContain(result.Q2Results, e => q1ElimCodes.Contains(e.Code));
        Assert.DoesNotContain(result.Q3Results, e => q1ElimCodes.Contains(e.Code));

        // Ningún eliminado de Q2 debe aparecer en Q3
        var q2ElimCodes = result.Q2Eliminated.Select(e => e.Code).ToHashSet();
        Assert.DoesNotContain(result.Q3Results, e => q2ElimCodes.Contains(e.Code));

        // Los últimos 5 de la parrilla son los eliminados de Q1 y P11..P15 los de Q2
        Assert.Equal(q2ElimCodes, result.StartingGrid.Skip(10).Take(5).Select(r => r.Code).ToHashSet());
        Assert.Equal(q1ElimCodes, result.StartingGrid.Skip(15).Take(5).Select(r => r.Code).ToHashSet());
    }

    [Fact]
    public void QualifyingSimulator_IsDeterministicBySeed_AndAppliesToSessionGrid()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var r1 = QualifyingSimulator.Run(circuit, weather: WeatherState.LluviaLigera, seed: 777, playerDriverCode: "LEC");
        var r2 = QualifyingSimulator.Run(circuit, weather: WeatherState.LluviaLigera, seed: 777, playerDriverCode: "LEC");

        Assert.Equal(r1.PoleDriverCode, r2.PoleDriverCode);
        Assert.Equal(r1.PoleLapTimeSec, r2.PoleLapTimeSec, 6);
        Assert.Equal(r1.StartingGrid.Select(x => x.Code), r2.StartingGrid.Select(x => x.Code));

        var session = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Rapida5, WeatherState.LluviaLigera, playerDriverCode: "LEC", seed: 777);
        var weekend = session.RunWeekendQualifying(777);
        session.ApplyQualifyingGrid(weekend.StartingGrid);

        var expectedPlayerPos = weekend.StartingGrid.First(r => r.IsPlayer).GridPosition;
        Assert.Equal(expectedPlayerPos, session.PlayerCar.StartingPosition);
        Assert.False(session.LightsOut);
    }

    [Fact]
    public void SafetyCarAndVsc_StateTransitions_SpeedFactors_AndReturnToGreen()
    {
        var session = new F1Session(CircuitCatalog.GetById("monaco"), RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 12);
        Assert.Equal(RaceNeutralization.None, session.Neutralization);
        Assert.Equal(1.0, session.NeutralizationSpeedFactor, 6);

        session.DeploySafetyCar(seconds: 0.8);
        Assert.Equal(RaceNeutralization.SafetyCar, session.Neutralization);
        Assert.Equal(RaceFlag.SafetyCar, session.Flag);
        Assert.Equal(0.60, session.NeutralizationSpeedFactor, 6);
        Assert.True(session.NeutralizationRemainingSec > 0.0);

        // Avanzar hasta expirar SC
        for (int i = 0; i < 60; i++)
        {
            session.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.Equal(RaceNeutralization.None, session.Neutralization);
        Assert.Equal(RaceFlag.Green, session.Flag);
        Assert.Equal(0.0, session.NeutralizationRemainingSec, 6);

        session.DeployVsc(seconds: 1.5);
        Assert.Equal(RaceNeutralization.Vsc, session.Neutralization);
        Assert.Equal(RaceFlag.Vsc, session.Flag);
        Assert.Equal(0.72, session.NeutralizationSpeedFactor, 6);

        session.ClearNeutralization();
        Assert.Equal(RaceNeutralization.None, session.Neutralization);
        Assert.Equal(RaceFlag.Green, session.Flag);
    }

    [Fact]
    public void SafetyCarAndVsc_CapAiSpeedDuringNeutralization()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var greenSession = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 90);
        var scSession = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 90);
        var vscSession = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 90);

        // Avanzar hasta LightsOut
        for (int i = 0; i < 250; i++)
        {
            greenSession.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
            scSession.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
            vscSession.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.True(greenSession.LightsOut);

        scSession.DeploySafetyCar(20.0);
        vscSession.DeployVsc(20.0);

        // Dejar que la IA corra durante varios segundos
        for (int i = 0; i < 250; i++)
        {
            greenSession.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
            scSession.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
            vscSession.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
        }

        double avgGreen = greenSession.Cars.Where(c => !c.IsPlayer).Average(c => c.SpeedKmh);
        double avgVsc = vscSession.Cars.Where(c => !c.IsPlayer).Average(c => c.SpeedKmh);
        double avgSc = scSession.Cars.Where(c => !c.IsPlayer).Average(c => c.SpeedKmh);

        Assert.True(avgSc < avgVsc, $"Expected Safety Car avg ({avgSc:0.0}) < VSC avg ({avgVsc:0.0}).");
        Assert.True(avgVsc < avgGreen, $"Expected VSC avg ({avgVsc:0.0}) < Green avg ({avgGreen:0.0}).");
        Assert.All(scSession.Cars.Where(c => !c.IsPlayer), c => Assert.True(c.SpeedKmh <= 146.0));
        Assert.All(vscSession.Cars.Where(c => !c.IsPlayer), c => Assert.True(c.SpeedKmh <= 206.0));
    }

    [Fact]
    public void TrackLimits_RespectsCooldown_WarnsUpTo3_AndApplies5SecPenaltyOn4th()
    {
        var session = new F1Session(CircuitCatalog.GetById("spielberg"), RaceMode.GranPremio, RaceLengthPreset.Sprint3, seed: 11);
        var car = session.PlayerCar;

        Assert.Equal(0, car.TrackLimitWarnings);
        Assert.Equal(0.0, car.TimePenaltySeconds, 6);
        Assert.Equal(0, car.PenaltiesCount);

        // Primera infracción: advertencia 1/3, segunda inmediata ignorada por cooldown
        Assert.True(session.RegisterTrackLimitViolation(car));
        Assert.Equal(1, car.TrackLimitWarnings);
        Assert.False(session.RegisterTrackLimitViolation(car));
        Assert.Equal(1, car.TrackLimitWarnings);

        // Avanzar > 2.0 s para liberar cooldown y registrar advertencias 2 y 3
        car.TrackLimitCooldownSec = 0.0;
        Assert.True(session.RegisterTrackLimitViolation(car));
        Assert.Equal(2, car.TrackLimitWarnings);

        car.TrackLimitCooldownSec = 0.0;
        Assert.True(session.RegisterTrackLimitViolation(car));
        Assert.Equal(3, car.TrackLimitWarnings);
        Assert.Equal(0.0, car.TimePenaltySeconds, 6);
        Assert.Equal(0, car.PenaltiesCount);

        // 4.ª infracción -> +5.0 s de penalización, PenaltiesCount = 1, warnings reiniciados a 0
        car.TrackLimitCooldownSec = 0.0;
        Assert.True(session.RegisterTrackLimitViolation(car));
        Assert.Equal(0, car.TrackLimitWarnings);
        Assert.Equal(5.0, car.TimePenaltySeconds, 6);
        Assert.Equal(1, car.PenaltiesCount);
        Assert.Contains(session.RadioLog, m => m.Text.Contains("+5s"));
    }

    [Fact]
    public void TrackLimits_AutomaticExcursionRespectsCooldown_AndSkipsDuringSafetyCar()
    {
        var circuit = CircuitCatalog.GetById("monza");
        var session = new F1Session(circuit, RaceMode.Clasificacion, RaceLengthPreset.Sprint3, seed: 22);
        var car = session.PlayerCar;
        var sample = session.Spline.SampleAt(0.20);
        double offTrackOffset = circuit.TrackWidthM * 0.5 + 3.5;

        // Colocar al jugador en grava en marcha
        car.Position = sample.Position + sample.Normal * offTrackOffset;
        car.HeadingRad = sample.Tangent.AngleRad;
        car.Velocity = sample.Tangent * 35.0;

        // Múltiples pasos durante 1.0 s -> solo debe contar 1 advertencia por cooldown >= 2.0 s
        for (int i = 0; i < 50; i++)
        {
            car.Position = sample.Position + sample.Normal * offTrackOffset;
            car.Velocity = sample.Tangent * 35.0;
            session.Step(0.02, new DriverInput(1.0, 0.0, 0.0));
        }
        Assert.Equal(1, car.TrackLimitWarnings);

        // Bajo Safety Car, salir de pista lentamente no debe penalizar
        car.TrackLimitCooldownSec = 0.0;
        session.DeploySafetyCar(10.0);
        car.Position = sample.Position + sample.Normal * offTrackOffset;
        car.Velocity = sample.Tangent * 25.0;
        session.Step(0.02, new DriverInput(0.5, 0.0, 0.0));
        Assert.Equal(1, car.TrackLimitWarnings);
    }

    [Fact]
    public void BestLapGhost_RecordsSamples_PromotesOnFasterLap_AndKeepsFasterOnSlowerLap()
    {
        var circuit = CircuitCatalog.GetById("spielberg");
        var session = new F1Session(circuit, RaceMode.GranPremio, RaceLengthPreset.Rapida5, seed: 303);
        var car = session.PlayerCar;

        // Avanzar hasta luces apagadas
        for (int i = 0; i < 250; i++)
        {
            session.Step(0.02, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.True(session.LightsOut);

        // Colocar justo tras la línea de meta
        car.TotalProgress = 0.0;
        car.NormalizedT = 0.005;
        car.PrevNormalizedT = 0.0;
        car.CurrentLapTime = 0.0;

        // Vuelta 1: lenta (~80 s = 1600 pasos de 0.05 s)
        for (int i = 1; i <= 1605; i++)
        {
            double t = (double)(i % 1600) / 1600.0;
            var s = session.Spline.SampleAt(t);
            car.Position = s.Position;
            car.HeadingRad = s.Tangent.AngleRad;
            car.Velocity = s.Tangent * 55.0;
            session.Step(0.05, new DriverInput(0.0, 0.0, 0.0));
        }

        Assert.True(session.BestLapGhost.Count > 500, $"Expected > 500 GhostSamples at ~0.1s interval, got {session.BestLapGhost.Count}");
        double firstLapBest = car.BestLapTime;
        float firstGhostEnd = session.BestLapGhost[^1].LapTime;
        Assert.True(firstLapBest > 70.0);

        // Vuelta 2: más lenta (~95 s) -> NO debe reemplazar BestLapGhost
        for (int i = 1; i <= 1905; i++)
        {
            double t = (double)(i % 1900) / 1900.0;
            var s = session.Spline.SampleAt(t);
            car.Position = s.Position;
            car.HeadingRad = s.Tangent.AngleRad;
            car.Velocity = s.Tangent * 46.0;
            session.Step(0.05, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.Equal(firstLapBest, car.BestLapTime, 4);
        Assert.Equal(firstGhostEnd, session.BestLapGhost[^1].LapTime, 1e-4f);

        // Vuelta 3: más rápida (~65 s) -> SÍ debe promover el nuevo fantasma
        for (int i = 1; i <= 1305; i++)
        {
            double t = (double)(i % 1300) / 1300.0;
            var s = session.Spline.SampleAt(t);
            car.Position = s.Position;
            car.HeadingRad = s.Tangent.AngleRad;
            car.Velocity = s.Tangent * 68.0;
            session.Step(0.05, new DriverInput(0.0, 0.0, 0.0));
        }
        Assert.True(car.BestLapTime < firstLapBest - 5.0);
        Assert.True(session.BestLapGhost[^1].LapTime < firstGhostEnd - 5.0);
    }

    [Fact]
    public void BestLapGhost_InterpolatesSmoothlyBetweenSamples()
    {
        var session = new F1Session(CircuitCatalog.GetById("monza"), RaceMode.Contrarreloj, seed: 1);
        session.LoadBestGhostLap(new[]
        {
            new GhostFrame(0.0, new Vec2(0.0, 0.0), 0.0, 200.0, false),
            new GhostFrame(1.0, new Vec2(100.0, 20.0), 0.5, 220.0, true)
        });

        var mid = session.SampleBestLapGhost(0.5);
        Assert.NotNull(mid);
        Assert.Equal(0.5f, mid!.Value.LapTime, 1e-4f);
        Assert.Equal(50.0f, mid.Value.X, 1e-3f);
        Assert.Equal(10.0f, mid.Value.Y, 1e-3f);
        Assert.Equal(0.25f, mid.Value.Heading, 1e-3f);
    }
}
