using System.Globalization;
using Atc.Simulation;

namespace Atc.Simulation.Tests;

public class NavaidsAndTacticalTests
{
    private static AirportDefinition LoadAirport(string id)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "airports", $"{id}.json");
        return AirportRepository.LoadFromFile(path);
    }

    [Fact]
    public void AllThirteenAirports_PassExtendedValidator_WithVorIlsAndAirspaces()
    {
        Assert.Equal(13, AirportRepository.DefaultAirportIds.Count);
        foreach (var id in AirportRepository.DefaultAirportIds)
        {
            var airport = LoadAirport(id);
            var validation = AirportValidator.Validate(airport);
            Assert.True(validation.IsValid, $"{id}: {string.Join("; ", validation.Errors)}");

            int vorCount = airport.Fixes.Count(f => f.IsVor);
            Assert.True(vorCount >= 3, $"{airport.Icao} debe tener >=3 VORs, tiene {vorCount}");

            int ilsCount = airport.Runways.Count(r => r.Ils != null);
            Assert.True(ilsCount >= 2, $"{airport.Icao} debe tener >=2 pistas con ILS, tiene {ilsCount}");

            Assert.True(airport.EffectiveNearbyAirspaces.Count >= 2, $"{airport.Icao} debe tener >=2 espacios aéreos cercanos.");
        }
    }

    [Fact]
    public void AllVorFrequencies_AreWithinAviationVhfBand()
    {
        foreach (var id in AirportRepository.DefaultAirportIds)
        {
            var airport = LoadAirport(id);
            foreach (var vor in airport.Fixes.Where(f => f.IsVor))
            {
                Assert.True(
                    double.TryParse(vor.Frequency, NumberStyles.Float, CultureInfo.InvariantCulture, out double mhz),
                    $"{airport.Icao} VOR {vor.Id} sin frecuencia numérica válida.");
                Assert.InRange(mhz, 108.0, 117.95);
            }
        }
    }

    [Fact]
    public void AllIlsEntries_HaveValidFrequencyAndMarkers()
    {
        foreach (var id in AirportRepository.DefaultAirportIds)
        {
            var airport = LoadAirport(id);
            foreach (var rwy in airport.Runways.Where(r => r.Ils != null))
            {
                Assert.InRange(rwy.Ils!.FrequencyMhz, 108.10, 111.95);
                Assert.True(rwy.Ils.OuterMarkerNm > rwy.Ils.MiddleMarkerNm);
                Assert.True(rwy.Ils.MiddleMarkerNm > 0.0);
                Assert.False(string.IsNullOrWhiteSpace(rwy.Ils.Category));
            }
        }
    }

    [Fact]
    public void AirportValidator_RejectsInvalidVorFrequency()
    {
        var airport = LoadAirport("mnmg");
        var badFixes = airport.Fixes.Append(new NavFix("BAD", "VorDme", new[] { 12.2, -86.2 }, "121.5")).ToArray();
        var invalid = airport with { Fixes = badFixes };

        var res = AirportValidator.Validate(invalid);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("BAD"));
    }

    [Fact]
    public void AirportValidator_RejectsInvalidAirspaceZone()
    {
        var airport = LoadAirport("mnmg");
        var badZone = new AirspaceZone("ZBAD", "Bad", "Ctr", FloorFeet: 5000, CeilingFeet: 2000, Center: new[] { 12.1, -86.1 }, RadiusNm: 5.0);
        var invalid = airport with { NearbyAirspaces = new[] { badZone } };

        var res = AirportValidator.Validate(invalid);
        Assert.False(res.IsValid);
        Assert.Contains(res.Errors, e => e.Contains("ZBAD"));
    }

    [Fact]
    public void RunwayWakeTimer_ActivatesForHeavyAndSuper_AndExpires()
    {
        var session = new AtcSession(LoadAirport("kjfk"), SessionMode.Oleadas, seed: 10);
        var rwy = session.UnlockedDepartureRunways[0];
        var heavyFlight = new Flight(
            "HVY1", Vector2.Zero, 314, 13, 0, FlightState.EnTierraListo,
            AircraftPerformanceProfile.Heavy, new TransponderState("2345"), FlightRole.Departure);

        session.RegisterRunwayWake(rwy, heavyFlight);
        Assert.InRange(session.GetRunwayWakeRemainingSeconds(rwy), 89.0, 90.1);
        Assert.Equal("HVY1", session.GetRunwayWakeLeader(rwy)?.Callsign);

        for (int i = 0; i < 950; i++) // 95 s
        {
            session.Step(0.1);
        }
        Assert.Equal(0.0, session.GetRunwayWakeRemainingSeconds(rwy));
        Assert.Null(session.GetRunwayWakeLeader(rwy));
    }

    [Fact]
    public void ArrivalSequence_OrdersActiveArrivalsByEta()
    {
        var session = new AtcSession(LoadAirport("mnmg"), SessionMode.Oleadas, seed: 77, TrafficFlowMode.ArrivalsOnly);
        var seq = session.GetArrivalSequence();

        Assert.NotEmpty(seq);
        for (int i = 1; i < seq.Count; i++)
        {
            Assert.True(seq[i].EtaSeconds >= seq[i - 1].EtaSeconds - 1e-6);
            Assert.True(seq[i].SpacingSeconds >= 0.0);
        }
    }

    [Fact]
    public void TailwindDetection_ReportsPositiveTailwindAndAdvisory()
    {
        var airport = LoadAirport("mnmg");
        var session = new AtcSession(airport, SessionMode.Tutorial, seed: 1);
        string activeRwy = session.UnlockedArrivalRunways[0];
        double rwyHdg = airport.FindRunway(activeRwy)!.HeadingMag;

        // Viento desde la dirección opuesta => tailwind puro
        session.SetWindForTest(new WindCondition(Vector2.NormalizeDegrees(rwyHdg + 180.0), 15.0));
        Assert.True(session.GetTailwindKnots(activeRwy) > 14.0);
        Assert.True(session.HasActiveTailwindAdvisory);

        // Viento de frente => sin aviso de viento de cola
        session.SetWindForTest(new WindCondition(rwyHdg, 12.0));
        Assert.True(session.GetTailwindKnots(activeRwy) < -10.0);
        Assert.False(session.HasActiveTailwindAdvisory);
    }

    [Fact]
    public void ReadbackError_CanBeCorrectedForBonusScore()
    {
        var session = new AtcSession(LoadAirport("mnmg"), SessionMode.Oleadas, seed: 19);
        var flight = session.Flights.First(f => f.IsActive);

        session.SeedReadbackErrorForTest(flight);
        Assert.True(session.HasPendingReadbackError(flight));
        Assert.Equal(1, session.PendingReadbackErrorsCount);
        int beforeScore = session.Score;

        Assert.True(session.CorrectReadback(flight));
        Assert.False(session.HasPendingReadbackError(flight));
        Assert.Equal(0, session.PendingReadbackErrorsCount);
        Assert.Equal(1, session.ReadbacksCorrected);
        Assert.Equal(beforeScore + 75, session.Score);

        // Repetir no duplica bonus
        Assert.False(session.CorrectReadback(flight));
    }

    [Fact]
    public void ReplayBuffer_CapsAt60Frames_AndReturnsNearestOffset()
    {
        var session = new AtcSession(LoadAirport("mnmg"), SessionMode.Tutorial, seed: 55);
        for (int i = 0; i < 750; i++) // 75 s sim => >= 70 frames grabados, cap a 60
        {
            session.Step(0.1);
        }

        Assert.Equal(60, session.ReplayFrames.Count);
        var latest = session.GetReplayFrameAtOffset(0.0);
        var old = session.GetReplayFrameAtOffset(45.0);
        Assert.NotNull(latest);
        Assert.NotNull(old);
        Assert.True(latest!.TimeSeconds > old!.TimeSeconds + 30.0);
    }

    [Fact]
    public void SessionSummary_IncludesAarGradeAndScores()
    {
        var session = new AtcSession(LoadAirport("mnmg"), SessionMode.Oleadas, seed: 33);
        var summary = session.GetSummary();

        Assert.InRange(summary.SafetyScore, 0, 100);
        Assert.InRange(summary.EfficiencyScore, 0, 100);
        Assert.Contains(summary.Grade, new[] { "S", "A", "B", "C", "D" });
    }

    [Fact]
    public void NearbyAirspaces_IncludeExpectedRegionalReferences()
    {
        var kjfk = LoadAirport("kjfk");
        Assert.Contains(kjfk.EffectiveNearbyAirspaces, z => z.Id.Contains("KLGA"));
        Assert.Contains(kjfk.EffectiveNearbyAirspaces, z => z.Id.Contains("KEWR"));

        var mmmx = LoadAirport("mmmx");
        Assert.Contains(mmmx.EffectiveNearbyAirspaces, z => z.Id.Contains("MMSM"));
        Assert.Contains(mmmx.EffectiveNearbyAirspaces, z => z.Id.Contains("MMTO"));

        var egkk = LoadAirport("egkk");
        Assert.Contains(egkk.EffectiveNearbyAirspaces, z => z.Id.Contains("EGLL"));
    }
}
