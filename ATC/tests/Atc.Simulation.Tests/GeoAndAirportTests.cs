using Atc.Simulation;

namespace Atc.Simulation.Tests;

public sealed class GeoAndAirportTests
{
    private static string FindAirportsDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "data", "airports");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró data/airports desde BaseDirectory.");
    }

    [Fact]
    public void GeoProjection_RoundTripsCoordinatesAndAppliesMagneticVariation()
    {
        var origin = new GeoCoordinate(19.4363, -99.0721);
        var projection = new GeoProjection(origin, magneticVariation: 4.2);

        var target = new GeoCoordinate(19.6030, -98.9000);
        var local = projection.ToLocalNm(target);
        var roundTrip = projection.ToGeo(local);

        Assert.True(local.X > 0); // Este
        Assert.True(local.Y < 0); // Norte (-Y)
        Assert.InRange(roundTrip.Latitude, target.Latitude - 0.0005, target.Latitude + 0.0005);
        Assert.InRange(roundTrip.Longitude, target.Longitude - 0.0005, target.Longitude + 0.0005);
        Assert.Equal(94.2, projection.MagneticToTrue(90.0), 4);
        Assert.Equal(90.0, projection.TrueToMagnetic(94.2), 4);
    }

    [Fact]
    public void AllThirteenGlobalAirportsLoadAndPassValidator()
    {
        string dir = FindAirportsDirectory();
        var airports = AirportRepository.LoadFromDirectory(dir);

        var icaos = airports.Select(a => a.Icao).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] expected = { "MNMG", "KSAN", "EGKK", "MMMX", "SBGR", "FAOR", "OMDB", "SKBO", "YSSY", "LEMD", "RJTT", "KJFK", "EHAM" };
        foreach (var icao in expected)
        {
            Assert.Contains(icao, icaos);
        }
        Assert.Equal(13, airports.Count);

        var regions = airports.Select(a => a.Region).Distinct().ToHashSet();
        Assert.True(regions.Count >= 6, $"Se esperaban al menos 6 regiones, se encontraron {regions.Count}");

        var runwayCounts = airports.Select(a => a.EffectivePhysicalRunways).Distinct().ToHashSet();
        Assert.Contains(1, runwayCounts);
        Assert.Contains(2, runwayCounts);
        Assert.Contains(3, runwayCounts);
        Assert.Contains(4, runwayCounts);
        Assert.Contains(6, runwayCounts);

        foreach (var airport in airports)
        {
            var result = AirportValidator.Validate(airport);
            Assert.True(result.IsValid, $"{airport.Icao} inválido: {string.Join("; ", result.Errors)}");
            Assert.NotEmpty(airport.ExclusionZones);
            Assert.NotEmpty(airport.Stars);
            Assert.NotEmpty(airport.Sids);
            Assert.NotEmpty(airport.Approaches);
        }
    }

    [Fact]
    public void MsaLookupCoversFullCircleForMexicoCity()
    {
        string path = Path.Combine(FindAirportsDirectory(), "mmmx.json");
        var mmmx = AirportRepository.LoadFromFile(path);

        Assert.Equal(12500, mmmx.GetMsaAtBearing(45));
        Assert.Equal(19000, mmmx.GetMsaAtBearing(160));
        Assert.Equal(14500, mmmx.GetMsaAtBearing(300));
    }

    [Fact]
    public void LoadFromDirectoryOrdersByDifficultyAndRunwaysWithEasiestFirst()
    {
        var airports = AirportRepository.LoadFromDirectory(FindAirportsDirectory());

        Assert.Equal(1, airports[0].Difficulty);
        Assert.Equal(1, airports[0].EffectivePhysicalRunways);
        for (int i = 1; i < airports.Count; i++)
        {
            Assert.True(
                airports[i].Difficulty > airports[i - 1].Difficulty
                || (airports[i].Difficulty == airports[i - 1].Difficulty
                    && airports[i].EffectivePhysicalRunways >= airports[i - 1].EffectivePhysicalRunways));
        }
    }
}
