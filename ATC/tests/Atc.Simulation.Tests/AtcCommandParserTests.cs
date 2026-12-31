using Atc.Simulation;

namespace Atc.Simulation.Tests;

public class AtcCommandParserTests
{
    private static AirportDefinition LoadAirport(string id = "mnmg")
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "airports", $"{id}.json");
        return AirportRepository.LoadFromFile(path);
    }

    private static (AtcSession Session, Flight Selected) CreateSession(string airportId = "mnmg", TrafficFlowMode flow = TrafficFlowMode.Both, int seed = 42)
    {
        var session = new AtcSession(LoadAirport(airportId), SessionMode.Oleadas, seed, flow);
        var selected = session.Flights.First(f => f.IsActive);
        return (session, selected);
    }

    [Fact]
    public void Parse_AltitudeAbsolute_AndAliases()
    {
        var (session, flight) = CreateSession();

        var r1 = AtcCommandParser.Parse("A 6000", session, flight);
        Assert.True(r1.Success);
        var cmd1 = Assert.IsType<AltitudeCommand>(Assert.Single(r1.Commands));
        Assert.Equal(6000, cmd1.AltitudeFeet);

        var r2 = AtcCommandParser.Parse("ALT 4500", session, flight);
        Assert.True(r2.Success);
        var cmd2 = Assert.IsType<AltitudeCommand>(Assert.Single(r2.Commands));
        Assert.Equal(4500, cmd2.AltitudeFeet);
    }

    [Fact]
    public void Parse_FlightLevels_ConvertToFeet()
    {
        var (session, flight) = CreateSession();

        var fl080 = AtcCommandParser.Parse("FL080", session, flight);
        Assert.True(fl080.Success);
        Assert.Equal(8000, Assert.IsType<AltitudeCommand>(Assert.Single(fl080.Commands)).AltitudeFeet);

        var a60 = AtcCommandParser.Parse("A 60", session, flight);
        Assert.True(a60.Success);
        Assert.Equal(6000, Assert.IsType<AltitudeCommand>(Assert.Single(a60.Commands)).AltitudeFeet);

        var flSpaced = AtcCommandParser.Parse("FL 110", session, flight);
        Assert.True(flSpaced.Success);
        Assert.Equal(11000, Assert.IsType<AltitudeCommand>(Assert.Single(flSpaced.Commands)).AltitudeFeet);
    }

    [Fact]
    public void Parse_AltitudeOutOfRange_ReturnsError()
    {
        var (session, flight) = CreateSession();

        var tooLow = AtcCommandParser.Parse("A 500", session, flight);
        Assert.False(tooLow.Success);
        Assert.Contains("rango", tooLow.Message, StringComparison.OrdinalIgnoreCase);

        var tooHigh = AtcCommandParser.Parse("A 50000", session, flight);
        Assert.False(tooHigh.Success);
        Assert.Contains("rango", tooHigh.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_HeadingAbsoluteAndRelative()
    {
        var (session, flight) = CreateSession();
        double baseHdg = flight.TargetHeadingDegrees;

        var abs = AtcCommandParser.Parse("H 270", session, flight);
        Assert.True(abs.Success);
        Assert.Equal(270, Assert.IsType<HeadingCommand>(Assert.Single(abs.Commands)).HeadingDegrees);

        var plus = AtcCommandParser.Parse("H +15", session, flight);
        Assert.True(plus.Success);
        Assert.Equal(Vector2.NormalizeDegrees(baseHdg + 15), Assert.IsType<HeadingCommand>(Assert.Single(plus.Commands)).HeadingDegrees, 3);

        var minus = AtcCommandParser.Parse("H -20", session, flight);
        Assert.True(minus.Success);
        Assert.Equal(Vector2.NormalizeDegrees(baseHdg - 20), Assert.IsType<HeadingCommand>(Assert.Single(minus.Commands)).HeadingDegrees, 3);

        var left = AtcCommandParser.Parse("L 30", session, flight);
        Assert.True(left.Success);
        Assert.Equal(Vector2.NormalizeDegrees(baseHdg - 30), Assert.IsType<HeadingCommand>(Assert.Single(left.Commands)).HeadingDegrees, 3);

        var right = AtcCommandParser.Parse("R 45", session, flight);
        Assert.True(right.Success);
        Assert.Equal(Vector2.NormalizeDegrees(baseHdg + 45), Assert.IsType<HeadingCommand>(Assert.Single(right.Commands)).HeadingDegrees, 3);
    }

    [Fact]
    public void Parse_SpeedValidAndOutOfRange()
    {
        var (session, flight) = CreateSession();

        var ok = AtcCommandParser.Parse("S 200", session, flight);
        Assert.True(ok.Success);
        Assert.Equal(200, Assert.IsType<SpeedCommand>(Assert.Single(ok.Commands)).SpeedKnots);

        var spd = AtcCommandParser.Parse("SPD 180", session, flight);
        Assert.True(spd.Success);
        Assert.Equal(180, Assert.IsType<SpeedCommand>(Assert.Single(spd.Commands)).SpeedKnots);

        var bad = AtcCommandParser.Parse("S 50", session, flight);
        Assert.False(bad.Success);
        Assert.Contains("rango", bad.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_DirectToFix_AndNumericDescent()
    {
        var (session, flight) = CreateSession();
        var fix = session.Airport.Fixes.First();

        var dct = AtcCommandParser.Parse($"DCT {fix.Id}", session, flight);
        Assert.True(dct.Success);
        var dctCmd = Assert.IsType<DirectToFixCommand>(Assert.Single(dct.Commands));
        Assert.Equal(fix.Id, dctCmd.FixId);

        var dFix = AtcCommandParser.Parse($"D {fix.Id}", session, flight);
        Assert.True(dFix.Success);
        Assert.Equal(fix.Id, Assert.IsType<DirectToFixCommand>(Assert.Single(dFix.Commands)).FixId);

        var dAlt = AtcCommandParser.Parse("D 5000", session, flight);
        Assert.True(dAlt.Success);
        Assert.Equal(5000, Assert.IsType<AltitudeCommand>(Assert.Single(dAlt.Commands)).AltitudeFeet);
    }

    [Fact]
    public void Parse_HoldDefaultLeftAndRight()
    {
        var (session, flight) = CreateSession();
        var fix = session.Airport.Fixes.First();

        var holdNearest = AtcCommandParser.Parse("HOLD", session, flight);
        Assert.True(holdNearest.Success);
        Assert.True(Assert.IsType<HoldAtFixCommand>(Assert.Single(holdNearest.Commands)).RightTurns);

        var holdLeft = AtcCommandParser.Parse($"HOLD {fix.Id} L", session, flight);
        Assert.True(holdLeft.Success);
        var leftCmd = Assert.IsType<HoldAtFixCommand>(Assert.Single(holdLeft.Commands));
        Assert.Equal(fix.Id, leftCmd.FixId);
        Assert.False(leftCmd.RightTurns);

        var holdRight = AtcCommandParser.Parse($"HOLD {fix.Id} R", session, flight);
        Assert.True(holdRight.Success);
        Assert.True(Assert.IsType<HoldAtFixCommand>(Assert.Single(holdRight.Commands)).RightTurns);
    }

    [Fact]
    public void Parse_ClearApproach_DefaultAndExplicitRunway()
    {
        var (session, flight) = CreateSession();
        string rwyId = session.UnlockedArrivalRunways[0];

        var def = AtcCommandParser.Parse("ILS", session, flight);
        Assert.True(def.Success);
        Assert.IsType<ClearApproachCommand>(Assert.Single(def.Commands));

        var explicitIls = AtcCommandParser.Parse($"ILS {rwyId}", session, flight);
        Assert.True(explicitIls.Success);
        Assert.Equal(rwyId, Assert.IsType<ClearApproachCommand>(Assert.Single(explicitIls.Commands)).RunwayId);

        var app = AtcCommandParser.Parse($"APP {rwyId}", session, flight);
        Assert.True(app.Success);
        Assert.Equal(rwyId, Assert.IsType<ClearApproachCommand>(Assert.Single(app.Commands)).RunwayId);
    }

    [Fact]
    public void Parse_TakeoffAndGoAround()
    {
        var (session, flight) = CreateSession();
        string depRwy = session.UnlockedDepartureRunways[0];

        var desp = AtcCommandParser.Parse("DESP", session, flight);
        Assert.True(desp.Success);
        Assert.IsType<TakeoffCommand>(Assert.Single(desp.Commands));

        var to = AtcCommandParser.Parse($"TO {depRwy}", session, flight);
        Assert.True(to.Success);
        Assert.Equal(depRwy, Assert.IsType<TakeoffCommand>(Assert.Single(to.Commands)).RunwayId);

        var ga = AtcCommandParser.Parse("GA", session, flight);
        Assert.True(ga.Success);
        Assert.IsType<GoAroundCommand>(Assert.Single(ga.Commands));
    }

    [Fact]
    public void Parse_SquawkIdentCancel()
    {
        var (session, flight) = CreateSession();

        var sqOk = AtcCommandParser.Parse("SQ 2410", session, flight);
        Assert.True(sqOk.Success);
        Assert.Equal("2410", Assert.IsType<SquawkCommand>(Assert.Single(sqOk.Commands)).Code);

        var sqBad = AtcCommandParser.Parse("SQ 8899", session, flight);
        Assert.False(sqBad.Success);
        Assert.Contains("0 y 7", sqBad.Message);

        var ident = AtcCommandParser.Parse("IDENT", session, flight);
        Assert.True(ident.Success);
        Assert.IsType<IdentCommand>(Assert.Single(ident.Commands));

        var cancel = AtcCommandParser.Parse("CANCEL", session, flight);
        Assert.True(cancel.Success);
        Assert.IsType<CancelPendingCommand>(Assert.Single(cancel.Commands));
    }

    [Fact]
    public void Parse_CompoundCommand_WithExplicitCallsignOverridesSelected()
    {
        var (session, first) = CreateSession();
        var other = session.Flights.First(f => f.IsActive && !ReferenceEquals(f, first));

        var res = AtcCommandParser.Parse($"{other.Callsign} H 270 A 6000 S 190", session, first);
        Assert.True(res.Success);
        Assert.Same(other, res.TargetFlight);
        Assert.Equal(3, res.Commands.Count);
        Assert.Equal(270, Assert.IsType<HeadingCommand>(res.Commands[0]).HeadingDegrees);
        Assert.Equal(6000, Assert.IsType<AltitudeCommand>(res.Commands[1]).AltitudeFeet);
        Assert.Equal(190, Assert.IsType<SpeedCommand>(res.Commands[2]).SpeedKnots);
    }

    [Fact]
    public void Parse_UniqueSuffixMatchesCallsign_AndRejectsAmbiguousSuffix()
    {
        var (session, selected) = CreateSession("kjfk");
        var active = session.Flights.Where(f => f.IsActive).ToArray();
        Assert.True(active.Length >= 2);

        // Encontrar un sufijo único (últimos 3 caracteres o callsign completo)
        var target = active.Last();
        string suffix = target.Callsign.Length >= 3 ? target.Callsign[^3..] : target.Callsign;
        int matchCount = active.Count(f => f.Callsign.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        if (matchCount == 1)
        {
            var uniqueRes = AtcCommandParser.Parse($"{suffix} A 7000", session, selected);
            Assert.True(uniqueRes.Success);
            Assert.Same(target, uniqueRes.TargetFlight);
        }

        // Probar ambigüedad si dos vuelos comparten el último carácter
        var dupGroup = active
            .GroupBy(f => f.Callsign[^1])
            .FirstOrDefault(g => g.Count() > 1);
        if (dupGroup != null)
        {
            var ambRes = AtcCommandParser.Parse($"{dupGroup.Key} A 7000", session, selected);
            Assert.False(ambRes.Success);
            Assert.Contains("ambiguo", ambRes.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Parse_WithoutSelectedFlightAndNoCallsign_ReturnsError()
    {
        var (session, _) = CreateSession();

        var res = AtcCommandParser.Parse("A 6000", session, selectedFlight: null);
        Assert.False(res.Success);
        Assert.Contains("indicativo", res.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExecuteTextCommand_CorrectReadback_AwardsBonusPoints()
    {
        var (session, flight) = CreateSession();
        session.SeedReadbackErrorForTest(flight);
        int scoreBefore = session.Score;

        var res = session.ExecuteTextCommand($"{flight.Callsign} FIX", selectedFlight: null);
        Assert.True(res.Accepted);
        Assert.Same(flight, res.TargetFlight);
        Assert.Equal(scoreBefore + 75, session.Score);
        Assert.False(session.HasPendingReadbackError(flight));
    }

    [Fact]
    public void ExecuteTextCommand_SwitchConfig_WorksWithoutSelectedFlight()
    {
        var (session, _) = CreateSession("mnmg");
        Assert.True(session.Airport.Configurations.Count >= 2);

        var ok = session.ExecuteTextCommand("CFG 2", selectedFlight: null);
        Assert.True(ok.Accepted);
        Assert.Equal(1, session.ActiveConfigurationIndex);

        var invalid = session.ExecuteTextCommand("CFG 99", selectedFlight: null);
        Assert.False(invalid.Accepted);
        Assert.Contains("rango", invalid.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Parse_UnknownCommand_ReturnsHelpfulError()
    {
        var (session, flight) = CreateSession();

        var res = AtcCommandParser.Parse("WARP 9", session, flight);
        Assert.False(res.Success);
        Assert.Contains("WARP", res.Message);
        Assert.Contains("F1", res.Message);
    }

    [Fact]
    public void GetAutocompleteSuggestions_MatchesCallsignsCommandsFixesAndRunways()
    {
        var (session, flight) = CreateSession("mnmg");
        string prefix = flight.Callsign[..2];

        var callsignHits = AtcCommandParser.GetAutocompleteSuggestions(prefix, session);
        Assert.Contains(flight.Callsign, callsignHits);

        var cmdHits = AtcCommandParser.GetAutocompleteSuggestions("HAN", session);
        Assert.Contains("HANDOFF", cmdHits);

        var fixHits = AtcCommandParser.GetAutocompleteSuggestions("DCT ", session);
        Assert.NotEmpty(fixHits);
        Assert.All(fixHits, id => Assert.NotNull(session.Airport.FindFix(id)));

        var firstFix = session.Airport.Fixes.First();
        var fixPrefixHits = AtcCommandParser.GetAutocompleteSuggestions($"DCT {firstFix.Id[..2]}", session);
        Assert.Contains(firstFix.Id, fixPrefixHits);

        var rwyHits = AtcCommandParser.GetAutocompleteSuggestions("ILS ", session);
        Assert.NotEmpty(rwyHits);
        Assert.Contains(session.UnlockedArrivalRunways[0], rwyHits);

        var depRwyHits = AtcCommandParser.GetAutocompleteSuggestions("DESP ", session);
        Assert.Contains(session.UnlockedDepartureRunways[0], depRwyHits);
    }

    [Fact]
    public void Parse_AndExecute_ContactAndHandoffCommands()
    {
        var (session, _) = CreateSession("mnmg", TrafficFlowMode.Both, seed: 77);
        var arrival = session.Flights.First(f => f.Role == FlightRole.Arrival);
        Assert.True(arrival.NeedsContact);

        int scoreBefore = session.Score;
        var conRes = session.ExecuteTextCommand($"{arrival.Callsign} CONTACT", selectedFlight: null);
        Assert.True(conRes.Accepted);
        Assert.False(arrival.NeedsContact);
        Assert.Equal(scoreBefore + 50, session.Score);

        var conDup = session.ExecuteTextCommand($"{arrival.Callsign} CON", selectedFlight: null);
        Assert.False(conDup.Accepted);

        var dep = session.Flights.First(f => f.Role == FlightRole.Departure);
        Assert.False(dep.NeedsHandoff);
        var prematureHo = session.ExecuteTextCommand($"{dep.Callsign} HO", selectedFlight: null);
        Assert.False(prematureHo.Accepted);

        // Despegar y subir sobre FL160 para activar NeedsHandoff
        var rwy = session.Airport.FindRunway(session.UnlockedDepartureRunways[0])!;
        Assert.True(session.IssueCommand(dep, new TakeoffCommand(rwy.Id, rwy.HeadingMag, 18000)).Accepted);
        dep.ApplyPendingCommand();
        for (int i = 0; i < 6000 && !dep.NeedsHandoff && dep.IsActive; i++)
        {
            session.Step(0.1);
        }

        Assert.True(dep.NeedsHandoff);
        int scoreBeforeHo = session.Score;
        int depsBeforeHo = session.DeparturesCompleted;
        var hoRes = session.ExecuteTextCommand($"{dep.Callsign} HANDOFF", selectedFlight: null);
        Assert.True(hoRes.Accepted);
        Assert.False(dep.NeedsHandoff);
        Assert.False(dep.IsActive);
        Assert.Equal(scoreBeforeHo + 100, session.Score);
        Assert.Equal(depsBeforeHo + 1, session.DeparturesCompleted);
    }

    [Fact]
    public void GetIlsWeatherAdvisories_DetectsCellOnFinalCorridorAndIgnoresFarCell()
    {
        var (session, _) = CreateSession("mnmg", TrafficFlowMode.ArrivalsOnly, seed: 12);
        Assert.Empty(session.GetIlsWeatherAdvisories());

        string rwyId = session.UnlockedArrivalRunways[0];
        var rwy = session.Airport.FindRunway(rwyId)!;
        var threshold = session.Projection.ToLocalNm(rwy.ThresholdCoordinate);
        double trueFinal = Vector2.NormalizeDegrees(rwy.HeadingMag + session.Projection.MagneticVariation);
        var reciprocal = Vector2.FromHeading(Vector2.NormalizeDegrees(trueFinal + 180.0));

        // Célula lejana fuera del corredor
        session.AddWeatherCellForTest(new WeatherCell("WXFAR", threshold + Vector2.FromHeading(trueFinal, 15.0), 2.0, WeatherIntensity.Moderada, Vector2.Zero));
        Assert.Empty(session.GetIlsWeatherAdvisories());

        // Célula a 5 NM sobre el corredor final ILS
        var cellOnFinal = threshold + reciprocal * 5.0;
        session.AddWeatherCellForTest(new WeatherCell("WXILS", cellOnFinal, 2.5, WeatherIntensity.Severa, Vector2.Zero));
        var advisories = session.GetIlsWeatherAdvisories();
        Assert.Single(advisories);
        Assert.Contains(rwyId, advisories[0]);
        Assert.Contains("WXILS", advisories[0]);
        Assert.Contains("SEVERA", advisories[0]);
    }
}
