using Atc.Simulation;

namespace Atc.Simulation.Tests;

public sealed class ConflictPredictorTests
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
    public void CrossingFlightsProduceCriticalConflict()
    {
        var first = new Flight("AX101", new Vector2(-5, 0), 90, 10000, 250);
        var second = new Flight("AX102", new Vector2(5, 0), 270, 10000, 250);

        var conflicts = new ConflictPredictor().Predict(new[] { first, second });

        Assert.Single(conflicts);
        Assert.Equal(ConflictSeverity.Critico, conflicts[0].Severity);
        Assert.True(conflicts[0].TimeToClosestSeconds >= 0);
    }

    [Fact]
    public void SeparatedAltitudePreventsConflict()
    {
        var first = new Flight("AX201", new Vector2(-5, 0), 90, 10000, 250);
        var second = new Flight("AX202", new Vector2(5, 0), 270, 13000, 250);

        var conflicts = new ConflictPredictor().Predict(new[] { first, second });

        Assert.Empty(conflicts);
    }

    [Fact]
    public void DivergingFlightsDoNotProduceConflict()
    {
        var first = new Flight("AX301", new Vector2(-10, 0), 270, 10000, 250);
        var second = new Flight("AX302", new Vector2(10, 0), 90, 10000, 250);

        var conflicts = new ConflictPredictor().Predict(new[] { first, second });

        Assert.Empty(conflicts);
    }

    [Fact]
    public void WakeTurbulenceRequiresSixNmBehindHeavyForLightOnFinal()
    {
        var airport = LoadAirport("ksan");
        var proj = airport.CreateProjection();
        var rwy = airport.FindRunway("27")!;
        var thr = proj.ToLocalNm(rwy.ThresholdCoordinate);
        var outbound = Vector2.FromHeading(proj.MagneticToTrue(95));

        var leader = new Flight("HVY1", thr + outbound * 2.0, 275, 1000, 155,
            FlightState.EnAproximacion, AircraftPerformanceProfile.Heavy, assignedRunwayId: "27");
        var follower = new Flight("LGT1", thr + outbound * 6.5, 275, 2000, 100,
            FlightState.EnAproximacion, AircraftPerformanceProfile.Light, assignedRunwayId: "27");

        var conflicts = new ConflictPredictor().Predict(new[] { leader, follower }, airport, proj);

        Assert.Contains(conflicts, c => c.IsWakeTurbulence && c.Severity == ConflictSeverity.Critico);
    }

    [Fact]
    public void PsrOnlyTargetTriggersConflictRegardlessOfAltitude()
    {
        var commercial = new Flight("COM1", new Vector2(-3, 0), 90, 12000, 240);
        var unknown = new Flight("UNK1", new Vector2(3, 0), 270, 4000, 180,
            transponder: new TransponderState(psrOnly: true), role: FlightRole.UnknownPsr);

        var conflicts = new ConflictPredictor().Predict(new[] { commercial, unknown });

        Assert.Single(conflicts);
        Assert.Equal("SIN MODO C", conflicts[0].Reason);
    }

    [Fact]
    public void MsawDetectsFlightBelowSectorMsa()
    {
        var mmmx = LoadAirport("mmmx");
        var proj = mmmx.CreateProjection();
        // Al sur (180°), MSA de MMMX es 19,000 ft por sierras/volcanes
        var lowFlight = new Flight("MSA1", new Vector2(0, 12), 90, 13000, 240);

        var alerts = new ConflictPredictor().EvaluateMsaw(new[] { lowFlight }, mmmx, proj);

        Assert.Single(alerts);
        Assert.Equal(19000, alerts[0].MinimumSafeAltitudeFeet);
    }

    [Fact]
    public void ExclusionZoneEnforcesVerticalBand()
    {
        var mmmx = LoadAirport("mmmx");
        var proj = mmmx.CreateProjection();
        var zocalo = mmmx.ExclusionZones.First(z => z.Id == "MMP-CDMX");
        var center = proj.ToLocalNm(new GeoCoordinate(19.433, -99.136));

        var violating = new Flight("VIO1", center, 90, 9000, 220); // dentro de 0–10,500 ft
        var legalOverflight = new Flight("OVR1", center, 90, 12500, 240); // sobre el techo

        var alerts = new ConflictPredictor().EvaluateExclusionZones(new[] { violating, legalOverflight }, mmmx, proj);

        Assert.Single(alerts);
        Assert.Equal("VIO1", alerts[0].Flight.Callsign);
        Assert.Equal(zocalo.Id, alerts[0].Zone.Id);
        Assert.Equal(ConflictSeverity.Critico, alerts[0].Severity);
    }
}
