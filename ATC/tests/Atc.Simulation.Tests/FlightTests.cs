using Atc.Simulation;

namespace Atc.Simulation.Tests;

public sealed class FlightTests
{
    [Fact]
    public void HeadingCommand_NormalizesToValidRangeAndIsPending()
    {
        var flight = new Flight("AX001", Vector2.Zero, 90, 10000, 250);

        var accepted = flight.TrySetCommand(new HeadingCommand(450));

        Assert.True(accepted.Accepted);
        var pending = Assert.IsType<HeadingCommand>(flight.PendingCommand);
        Assert.Equal(90, pending.HeadingDegrees, 4);
    }

    [Fact]
    public void InvalidHeadingNaNIsRejectedWithoutChangingFlight()
    {
        var flight = new Flight("AX002", Vector2.Zero, 90, 10000, 250);

        var rejected = flight.TrySetCommand(new HeadingCommand(double.NaN));

        Assert.False(rejected.Accepted);
        Assert.Null(flight.PendingCommand);
        Assert.Equal(90, flight.HeadingDegrees);
    }

    [Fact]
    public void SpeedUsesTrueAirspeedInNauticalMilesPerSecond_WithoutOldBug()
    {
        // A nivel del mar (0 ft), TAS == IAS: 360 kt => exactamente 0.1 NM/s
        var flight = new Flight("AX003", Vector2.Zero, 90, 0, 360, performance: AircraftPerformanceProfile.Heavy)
        {
            HighSpeedAuthorized = true
        };

        flight.Advance(10.0);

        Assert.InRange(flight.Position.X, 0.99, 1.01);
        Assert.InRange(Math.Abs(flight.Position.Y), 0, 0.001);
    }

    [Fact]
    public void HighAltitudeProducesFasterTrueAirspeedThanSeaLevel()
    {
        var low = new Flight("LOW1", Vector2.Zero, 90, 0, 220);
        var high = new Flight("HGH1", Vector2.Zero, 90, 10000, 220);

        low.Advance(60.0);
        high.Advance(60.0);

        // +2% por cada 1000 ft => a 10,000 ft la TAS es 1.2x la IAS
        Assert.True(high.Position.X > low.Position.X * 1.18);
    }

    [Fact]
    public void HeadingTurnsGraduallyAccordingToTurnRate()
    {
        var flight = new Flight("TRN1", Vector2.Zero, 0, 10000, 220, performance: AircraftPerformanceProfile.Medium);
        Assert.True(flight.TrySetCommand(new HeadingCommand(90)).Accepted);
        flight.ApplyPendingCommand();

        flight.Advance(5.0);

        // 3.0 deg/s * 5 s = 15 grados, no giro instantáneo a 90
        Assert.InRange(flight.HeadingDegrees, 14.0, 16.0);
    }

    [Fact]
    public void RejectsSpeedBelowMinCleanOrAboveMaxAndLowAltitude250Rule()
    {
        var heavy = new Flight("HVY1", Vector2.Zero, 90, 8000, 220, performance: AircraftPerformanceProfile.Heavy);

        Assert.False(heavy.TrySetCommand(new SpeedCommand(120)).Accepted);
        Assert.False(heavy.TrySetCommand(new SpeedCommand(380)).Accepted);
        Assert.False(heavy.TrySetCommand(new SpeedCommand(280)).Accepted); // >250 bajo 10,000 ft
        Assert.True(heavy.TrySetCommand(new SpeedCommand(200)).Accepted);
    }

    [Fact]
    public void RejectsAltitudeAboveServiceCeiling()
    {
        var light = new Flight("LGT1", Vector2.Zero, 90, 6000, 120, performance: AircraftPerformanceProfile.Light);

        Assert.False(light.TrySetCommand(new AltitudeCommand(25000)).Accepted);
        Assert.False(light.TrySetCommand(new AltitudeCommand(500)).Accepted);
        Assert.True(light.TrySetCommand(new AltitudeCommand(10000)).Accepted);
    }

    [Fact]
    public void WindDriftsAircraftInVectorsMode()
    {
        var noWind = new Flight("NW1", Vector2.Zero, 360, 5000, 200);
        var withWind = new Flight("WW1", Vector2.Zero, 360, 5000, 200);
        var westWind = new WindCondition(DirectionDeg: 270, SpeedKnots: 36); // empuja al Este a 0.01 NM/s

        noWind.Advance(100.0, null, null, null, 0);
        withWind.Advance(100.0, null, null, westWind, 0);

        Assert.InRange(noWind.Position.X, -0.01, 0.01);
        Assert.InRange(withWind.Position.X, 0.95, 1.05);
    }

    [Fact]
    public void PilotReactionDelayPreventsInstantCommandExecution()
    {
        var flight = new Flight("DEL1", Vector2.Zero, 90, 10000, 220, reactionDelaySeconds: 2.0);
        Assert.True(flight.TrySetCommand(new HeadingCommand(180)).Accepted);

        flight.Advance(1.0);
        Assert.NotNull(flight.PendingCommand);
        Assert.Equal(90, flight.TargetHeadingDegrees, 2);

        flight.Advance(1.5);
        Assert.Null(flight.PendingCommand);
        Assert.Equal(180, flight.TargetHeadingDegrees, 2);
    }

    [Fact]
    public void LowFuelTriggersMinimumFuelAndMayday7700()
    {
        var flight = new Flight("FUL1", Vector2.Zero, 90, 10000, 220, fuelMinutes: 13.0);

        flight.Advance(120.0); // baja a 11 min
        Assert.True(flight.MinimumFuelDeclared);
        Assert.NotEqual("7700", flight.Transponder.Code);

        flight.Advance(500.0); // baja por debajo de 4 min
        Assert.Equal("7700", flight.Transponder.Code);
        Assert.True(flight.InEmergency);
    }

    [Fact]
    public void PathHistoryRecordsFullTrajectoryFromOrigin()
    {
        var flight = new Flight("TRK1", Vector2.Zero, 90, 10000, 260, performance: AircraftPerformanceProfile.Medium);
        Assert.Single(flight.PathHistory);
        Assert.Equal(Vector2.Zero, flight.PathHistory[0].PositionNm);

        for (int i = 0; i < 120; i++)
        {
            flight.Advance(0.5);
        }

        Assert.True(flight.PathHistory.Count >= 5);
        Assert.True(flight.PathHistory[^1].PositionNm.X > flight.PathHistory[0].PositionNm.X);
        Assert.False(string.IsNullOrWhiteSpace(flight.Performance.DisplayModel));
    }
}
