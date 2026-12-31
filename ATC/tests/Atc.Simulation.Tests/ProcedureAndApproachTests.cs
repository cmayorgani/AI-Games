using Atc.Simulation;

namespace Atc.Simulation.Tests;

public sealed class ProcedureAndApproachTests
{
    private static AirportDefinition LoadAirport(string icao)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "data", "airports", $"{icao.ToLowerInvariant()}.json");
            if (File.Exists(candidate))
            {
                return AirportRepository.LoadFromFile(candidate);
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"No se encontró {icao}.json");
    }

    [Fact]
    public void DepartureSidTransitionsFromVaToTfAfterCrossingAltitude()
    {
        var airport = LoadAirport("ksan");
        var proj = airport.CreateProjection();
        var sid = airport.Sids.First(s => s.Id == "BORDER7");
        var rwy = airport.FindRunway("27")!;
        var pos = proj.ToLocalNm(rwy.ThresholdCoordinate);

        var flight = new Flight("DEP1", pos, 275, 20, 0, FlightState.EnTierraListo, role: FlightRole.Departure);
        Assert.True(flight.TrySetCommand(new TakeoffCommand("27", 275, 10000, sid)).Accepted);
        flight.ApplyPendingCommand();

        Assert.Equal(FlightState.Saliente, flight.State);
        Assert.Equal(NavigationMode.LnavProcedure, flight.NavMode);
        Assert.Equal(0, flight.ActiveLegIndex);

        // Avanzar hasta cruzar los 1,800 ft del tramo VA
        for (int i = 0; i < 1200; i++)
        {
            flight.Advance(0.1, airport, proj, null, i * 0.1);
            if (flight.ActiveLegIndex >= 1)
            {
                break;
            }
        }

        Assert.True(flight.ActiveLegIndex >= 1);
    }

    [Fact]
    public void AlignedArrivalCapturesIlsAndDescendsOnGlideslope()
    {
        // Colocar avión 8 NM antes del umbral rumbo 090 (alineado con pista 09)
        var threshold = Vector2.Zero;
        var flight = new Flight("APP1", new Vector2(-8.0, 0.0), 90, 2600, 180, FlightState.Vectorizado);
        Assert.True(flight.TrySetCommand(new ClearApproachCommand("09", threshold, 90, 0)).Accepted);
        flight.ApplyPendingCommand();

        flight.Advance(1.0);

        Assert.Equal(FlightState.EnAproximacion, flight.State);
        Assert.Equal(NavigationMode.ApproachIls, flight.NavMode);
        Assert.True(flight.TargetAltitudeFeet < 2600);
    }

    [Fact]
    public void UnstabilizedArrivalDoesNotCaptureIlsWhenWayOffCourse()
    {
        var flight = new Flight("APP2", new Vector2(-8.0, 5.0), 180, 2600, 180, FlightState.Vectorizado);
        var approach = new ActiveApproach("09", Vector2.Zero, 90, 0);

        Assert.False(flight.CanCaptureApproach(approach));
    }

    [Fact]
    public void HoldCommandTransitionsFlightToHoldingPatternAndCyclesLeg()
    {
        var fixPos = new Vector2(5, 0);
        var flight = new Flight("HLD1", fixPos, 90, 9000, 200);
        Assert.True(flight.TrySetCommand(new HoldAtFixCommand("FIX1", fixPos, InboundHeadingMag: 90, RightTurns: true)).Accepted);
        flight.ApplyPendingCommand();

        Assert.Equal(FlightState.EnEspera, flight.State);
        Assert.Equal(NavigationMode.Holding, flight.NavMode);

        // Avanzar para virar al rumbo opuesto (270)
        for (int i = 0; i < 600; i++)
        {
            flight.Advance(0.1);
        }

        Assert.NotEqual(fixPos, flight.Position);
    }

    [Fact]
    public void GoAroundChangesStateToAproximacionFrustradaAndClearsApproach()
    {
        var flight = new Flight("GA01", new Vector2(-1, 0), 90, 600, 150, FlightState.EnAproximacion);
        flight.TriggerGoAround(90, 4000, "pista ocupada");

        Assert.Equal(FlightState.AproximacionFrustrada, flight.State);
        Assert.Null(flight.ArmedApproach);
        Assert.Equal(NavigationMode.MissedApproach, flight.NavMode);
        Assert.True(flight.TargetAltitudeFeet >= 4000);
    }
}
