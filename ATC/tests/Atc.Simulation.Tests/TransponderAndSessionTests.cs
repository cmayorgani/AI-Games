using Atc.Simulation;

namespace Atc.Simulation.Tests;

public sealed class TransponderAndSessionTests
{
    private static AirportDefinition LoadKsan()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "data", "airports", "ksan.json");
            if (File.Exists(candidate))
            {
                return AirportRepository.LoadFromFile(candidate);
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("No se encontró ksan.json");
    }

    [Theory]
    [InlineData("7700", SquawkKind.Emergency7700, true)]
    [InlineData("7600", SquawkKind.Nordo7600, true)]
    [InlineData("7500", SquawkKind.Hijack7500, true)]
    [InlineData("1200", SquawkKind.Vfr1200Or7000, true)]
    [InlineData("7000", SquawkKind.Vfr1200Or7000, true)]
    [InlineData("2000", SquawkKind.Ifr2000, true)]
    [InlineData("7400", SquawkKind.Uas7400, true)]
    [InlineData("7777", SquawkKind.Military7777, true)]
    [InlineData("7890", SquawkKind.Standard, false)]
    [InlineData("123", SquawkKind.Standard, false)]
    public void SquawkValidationAndClassification(string code, SquawkKind expectedKind, bool expectedValid)
    {
        Assert.Equal(expectedValid, TransponderState.IsValidOctalCode(code));
        if (expectedValid)
        {
            var xpdr = new TransponderState(code);
            Assert.Equal(expectedKind, xpdr.Kind);
        }
    }

    [Fact]
    public void Nordo7600IgnoresRadioHeadingCommands()
    {
        var flight = new Flight("NRD1", Vector2.Zero, 90, 10000, 220, transponder: new TransponderState("7600"));

        var result = flight.TrySetCommand(new HeadingCommand(270));

        Assert.False(result.Accepted);
        Assert.Contains("7600", result.Message);
    }

    [Fact]
    public void PsrOnlyRejectsRadioCommandsAndDisablesModeC()
    {
        var xpdr = new TransponderState(psrOnly: true);
        var flight = new Flight("UNK9", Vector2.Zero, 90, 8000, 170, transponder: xpdr, role: FlightRole.UnknownPsr);

        Assert.False(xpdr.ModeCEnabled);
        Assert.Equal(SquawkKind.PsrOnly, xpdr.Kind);
        Assert.False(flight.TrySetCommand(new AltitudeCommand(10000)).Accepted);
    }

    [Fact]
    public void AtcSessionIsDeterministicForSameSeed()
    {
        var airport = LoadKsan();
        var s1 = new AtcSession(airport, SessionMode.Oleadas, seed: 4242);
        var s2 = new AtcSession(airport, SessionMode.Oleadas, seed: 4242);

        for (int i = 0; i < 300; i++)
        {
            s1.Step(0.1);
            s2.Step(0.1);
        }

        Assert.Equal(s1.Flights.Count, s2.Flights.Count);
        for (int i = 0; i < s1.Flights.Count; i++)
        {
            Assert.Equal(s1.Flights[i].Callsign, s2.Flights[i].Callsign);
            Assert.Equal(s1.Flights[i].Position.X, s2.Flights[i].Position.X, 6);
            Assert.Equal(s1.Flights[i].Position.Y, s2.Flights[i].Position.Y, 6);
            Assert.Equal(s1.Flights[i].AltitudeFeet, s2.Flights[i].AltitudeFeet, 4);
        }
    }

    [Fact]
    public void SessionPausePreventsElapsedTimeAndMovement()
    {
        var s = new AtcSession(LoadKsan(), SessionMode.Tutorial, seed: 7);
        double startX = s.Flights[0].Position.X;

        s.SetPaused(true);
        s.Update(2.0);

        Assert.Equal(0, s.ElapsedSeconds);
        Assert.Equal(startX, s.Flights[0].Position.X);
    }

    [Fact]
    public void RadioChannelQueuesAndPublishesMessages()
    {
        var radio = new RadioChannel();
        radio.Enqueue(0.0, RadioSpeaker.Pilot, "AUR101", "Copiado rumbo 270", durationSeconds: 2.0);

        Assert.True(radio.IsBusy(0.5));
        Assert.Empty(radio.History);

        radio.Update(1.0);
        Assert.Single(radio.History);
        Assert.Equal("AUR101", radio.History[0].Callsign);
    }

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
    public void MultiRunwayAirportStartsWithOneArrivalAndOneDepartureUnlocked()
    {
        var mmmx = LoadAirport("mmmx");
        var session = new AtcSession(mmmx, SessionMode.Oleadas, seed: 100);

        Assert.Single(session.UnlockedArrivalRunways);
        Assert.Single(session.UnlockedDepartureRunways);
        Assert.Equal("05R", session.UnlockedArrivalRunways[0]);
        Assert.Equal("05L", session.UnlockedDepartureRunways[0]);

        var arrival = session.Flights.First(f => f.Role == FlightRole.Arrival);
        var closedApp = session.IssueCommand(arrival, new ClearApproachCommand("05L", Vector2.Zero, 53, 7316));
        Assert.False(closedApp.Accepted);
        Assert.Contains("cerrada", closedApp.Message, StringComparison.OrdinalIgnoreCase);

        var dep = session.Flights.First(f => f.Role == FlightRole.Departure);
        var closedDep = session.IssueCommand(dep, new TakeoffCommand("05R", 53, 12000));
        Assert.False(closedDep.Accepted);
        Assert.Contains("cerrada", closedDep.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void KjfkStartsWithDistinctArrivalAndDepartureRunways()
    {
        var kjfk = LoadAirport("kjfk");
        var session = new AtcSession(kjfk, SessionMode.Oleadas, seed: 200);

        Assert.Single(session.UnlockedArrivalRunways);
        Assert.Single(session.UnlockedDepartureRunways);
        Assert.Equal("31R", session.UnlockedArrivalRunways[0]);
        Assert.Equal("31L", session.UnlockedDepartureRunways[0]);
    }

    [Fact]
    public void FlowModesRestrictGeneratedTrafficRoles()
    {
        var ksan = LoadKsan();

        var arrOnly = new AtcSession(ksan, SessionMode.Oleadas, seed: 301, TrafficFlowMode.ArrivalsOnly);
        Assert.NotEmpty(arrOnly.Flights);
        Assert.All(arrOnly.Flights, f => Assert.Equal(FlightRole.Arrival, f.Role));

        var depOnly = new AtcSession(ksan, SessionMode.Oleadas, seed: 302, TrafficFlowMode.DeparturesOnly);
        Assert.NotEmpty(depOnly.Flights);
        Assert.All(depOnly.Flights, f => Assert.Equal(FlightRole.Departure, f.Role));

        var both = new AtcSession(ksan, SessionMode.Oleadas, seed: 303, TrafficFlowMode.Both);
        Assert.Contains(both.Flights, f => f.Role == FlightRole.Arrival);
        Assert.Contains(both.Flights, f => f.Role == FlightRole.Departure);
    }

    [Fact]
    public void HigherDifficultyAirportIncreasesInitialTrafficOrDifficultyLabel()
    {
        var ksanSession = new AtcSession(LoadKsan(), SessionMode.Oleadas, seed: 500);
        var kjfkSession = new AtcSession(LoadAirport("kjfk"), SessionMode.Oleadas, seed: 500);

        Assert.Equal("Fácil", ksanSession.DifficultyLabel);
        Assert.Equal("Experto", kjfkSession.DifficultyLabel);
        Assert.True(kjfkSession.EffectiveDifficulty > ksanSession.EffectiveDifficulty);
        Assert.True(kjfkSession.Flights.Count >= ksanSession.Flights.Count);
    }

    [Fact]
    public void UnlockingRunwaysProgressesWhenWaveIncreases()
    {
        var mmmx = LoadAirport("mmmx");
        var session = new AtcSession(mmmx, SessionMode.Oleadas, seed: 600, TrafficFlowMode.DeparturesOnly);
        Assert.Single(session.UnlockedArrivalRunways);
        Assert.Single(session.UnlockedDepartureRunways);

        // Despegar los 3 vuelos iniciales escalonadamente (separación real) hasta que salgan del sector
        var rwy = mmmx.FindRunway("05L")!;
        double[] headings = { 350, 90, 53 };
        var deps = session.Flights.Where(f => f.State == FlightState.EnTierraListo).ToArray();
        int nextDep = 0;

        for (int i = 0; i < 15000 && session.Wave < 2 && !session.IsFinished; i++)
        {
            if (nextDep < deps.Length && i % 600 == 0)
            {
                var dep = deps[nextDep];
                Assert.True(session.IssueCommand(dep, new TakeoffCommand("05L", rwy.HeadingMag, 14000)).Accepted);
                dep.ApplyPendingCommand();
                dep.HighSpeedAuthorized = true;
                Assert.True(dep.TrySetCommand(new SpeedCommand(320)).Accepted);
                dep.ApplyPendingCommand();
                Assert.True(dep.TrySetCommand(new HeadingCommand(headings[nextDep])).Accepted);
                dep.ApplyPendingCommand();
                nextDep++;
            }
            session.Step(0.1);
        }

        Assert.True(session.Wave >= 2,
            $"Se esperaba Wave >= 2, actual: {session.Wave} (Salidas: {session.DeparturesCompleted}, Fin: {session.IsFinished}, Motivo: {session.EndReason})");
        Assert.True(session.UnlockedArrivalRunways.Count >= 2);
        Assert.True(session.UnlockedDepartureRunways.Count >= 2);
    }
}
