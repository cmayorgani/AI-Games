using EagleLander.Simulation;
using Xunit;

namespace EagleLander.Simulation.Tests;

public class Phase3LanderTests
{
    [Fact]
    public void ApolloCatalog_ContainsSixDistinctHistoricalMissions()
    {
        Assert.Equal(6, ApolloCatalog.Missions.Count);
        var ids = ApolloCatalog.Missions.Select(m => m.Id).ToArray();
        Assert.Equal(
            new[] { "apollo-11", "apollo-12", "apollo-14", "apollo-15", "apollo-16", "apollo-17" },
            ids);

        Assert.Equal(6, ApolloCatalog.Missions.Select(m => m.Seed).Distinct().Count());
        Assert.Equal(6, ApolloCatalog.Missions.Select(m => m.SiteName).Distinct().Count());

        var a11 = ApolloCatalog.FindById("apollo-11")!;
        var a17 = ApolloCatalog.FindById("apollo-17")!;
        Assert.True(a17.Difficulty > a11.Difficulty);
        Assert.True(a17.PadWidthScale < a11.PadWidthScale);
        Assert.True(a17.TerrainRoughness > a11.TerrainRoughness);

        // Ensure terrain generates validly for every Apollo mission
        foreach (var mission in ApolloCatalog.Missions)
        {
            var session = new LanderSession(mission.Body, FlightControlMode.SimulacionApollo, mission.Seed);
            Assert.NotEmpty(session.Pads);
            Assert.NotEmpty(session.Terrain);
        }
    }

    [Fact]
    public void TelemetryLog_RecordsSamplesDuringDescentAndIntoSummary()
    {
        var a11 = ApolloCatalog.FindById("apollo-11")!;
        var session = new LanderSession(a11.Body, FlightControlMode.ClasicoAsistido, a11.Seed);
        session.Start();

        for (int i = 0; i < 360; i++)
        {
            session.Step(LanderSession.FixedStep, new ControlInput(Main: i % 4 == 0));
        }

        Assert.True(session.TelemetryLog.Count >= 10, $"Expected >=10 telemetry samples, got {session.TelemetryLog.Count}");
        Assert.True(session.TelemetryLog[^1].Time > session.TelemetryLog[0].Time);
        Assert.True(session.TelemetryLog[^1].Fuel <= session.TelemetryLog[0].Fuel);

        var summary = session.BuildSummary();
        Assert.NotNull(summary.TelemetryLog);
        Assert.Equal(session.TelemetryLog.Count, summary.TelemetryLog!.Count);
    }

    [Fact]
    public void TelemetryLog_ResetsCleanlyOnRestart()
    {
        var session1 = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 1969);
        session1.Start();
        for (int i = 0; i < 240; i++)
        {
            session1.Step(LanderSession.FixedStep, new ControlInput());
        }
        Assert.True(session1.TelemetryLog.Count >= 5);

        // Restarting creates a clean session with empty log before Start() and single initial sample at Start()
        var session2 = new LanderSession(CelestialBody.Luna, FlightControlMode.ClasicoAsistido, 1969);
        Assert.Empty(session2.TelemetryLog);
        session2.Start();
        Assert.Single(session2.TelemetryLog);
        Assert.Equal(0.0, session2.TelemetryLog[0].Time, 6);
    }
}
