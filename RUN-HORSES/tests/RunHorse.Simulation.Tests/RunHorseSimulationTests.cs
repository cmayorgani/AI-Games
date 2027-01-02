using RunHorse.Simulation;

namespace RunHorse.Simulation.Tests;

public class RunHorseSimulationTests
{
    private static void RunToFinish(RunHorseSession session, double stepSeconds = 0.25, int maxSteps = 2000)
    {
        for (int i = 0; i < maxSteps && session.IsRunning; i++)
        {
            session.Step(stepSeconds);
        }
    }

    [Fact]
    public void Catalog_Contains12Horses_IncludingOriginal6_AndAccessibleSilkPatterns()
    {
        Assert.Equal(12, HorseCatalog.All.Count);
        string[] original = { "sol", "brisa", "trueno", "canela", "luna", "cometa" };
        foreach (var id in original)
        {
            var profile = HorseCatalog.GetById(id);
            Assert.False(string.IsNullOrWhiteSpace(profile.Name));
            Assert.StartsWith("#", profile.ColorHex);
        }

        // All 12 horses must have unique, valid coat colors, mane colors, and silk colors
        Assert.Equal(12, HorseCatalog.All.Select(h => h.CoatHex).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(12, HorseCatalog.All.Select(h => h.ColorHex).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(HorseCatalog.All, h =>
        {
            Assert.StartsWith("#", h.CoatHex);
            Assert.StartsWith("#", h.ManeHex);
            Assert.Equal(7, h.CoatHex.Length);
            Assert.Equal(7, h.ManeHex.Length);
        });

        // All 6 accessible silk patterns must be represented across the roster
        var patterns = HorseCatalog.All.Select(h => h.Pattern).Distinct().ToList();
        Assert.Equal(6, patterns.Count);

        // Custom display name override works cleanly
        var custom = new Dictionary<string, string> { ["sol"] = "Relámpago Dorado" };
        Assert.Equal("Relámpago Dorado", HorseCatalog.ResolveDisplayName("sol", custom));
    }

    [Fact]
    public void ShuffleCsprng_PreservesExactUniqueSet()
    {
        var input = HorseCatalog.All.Select(h => h.Id).ToList();
        var shuffled = RunHorseSession.ShuffleCsprng(input);

        Assert.Equal(input.Count, shuffled.Count);
        Assert.Equal(input.OrderBy(x => x), shuffled.OrderBy(x => x));
        Assert.Equal(shuffled.Count, shuffled.Distinct().Count());
    }

    [Fact]
    public void SorteoJusto_FairnessAcrossManyDraws_HasNoHardcodedFavorite()
    {
        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.SorteoJusto,
            TournamentFormat.SingleRace,
            TrackConfig.Default,
            laneCount: 6);

        const int draws = 6000;
        var winCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < draws; i++)
        {
            var order = session.DrawFairOrderCsprng();
            Assert.Equal(6, order.Count);
            string winner = order[0];
            winCounts[winner] = winCounts.GetValueOrDefault(winner) + 1;
        }

        Assert.Equal(6, winCounts.Count);
        double expected = draws / 6.0;
        // Tolerancia estadística generosa (~±15% -> p << 1e-6 de falso positivo)
        foreach (var kv in winCounts)
        {
            Assert.InRange(kv.Value, expected * 0.85, expected * 1.15);
        }
    }

    [Fact]
    public void SorteoJusto_ProducesValidFinishOrder_PositiveMargins_NoNaN()
    {
        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.SorteoJusto,
            TournamentFormat.SingleRace,
            new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, RaceDistance.Mile1600),
            laneCount: 6);

        session.StartNextRace();
        RunToFinish(session);

        Assert.Equal(RacePhase.Finished, session.Phase);
        Assert.Equal(6, session.LastRaceResults.Count);

        for (int i = 0; i < session.LastRaceResults.Count; i++)
        {
            var res = session.LastRaceResults[i];
            Assert.Equal(i + 1, res.Rank);
            Assert.True(res.FinishTimeMs > 0);
            Assert.False(double.IsNaN(res.BodiesBehind));
            Assert.False(double.IsInfinity(res.BodiesBehind));

            if (i == 0)
            {
                Assert.Equal(0, res.GapMs);
                Assert.Equal(0.0, res.BodiesBehind);
            }
            else
            {
                var prev = session.LastRaceResults[i - 1];
                Assert.True(res.FinishTimeMs > prev.FinishTimeMs);
                Assert.True(res.GapMs > prev.GapMs);
                Assert.True(res.BodiesBehind > prev.BodiesBehind);
            }
        }
    }

    [Fact]
    public void GrandPrixTactico_DraftingConservesStamina_VsRunningExposed()
    {
        var session = new RunHorseSession(max => max / 2);
        session.ConfigureTournament(
            RaceMode.GrandPrixTactico,
            TournamentFormat.SingleRace,
            new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, RaceDistance.Mile1600),
            laneCount: 4,
            horseIds: new[] { "sol", "brisa", "trueno", "canela" });
        session.StartNextRace();

        // Todos con el mismo estilo para aislar el efecto del rebufo
        foreach (var r in session.Runners)
        {
            r.Pace = PaceStyle.Acecho;
            r.Stamina = 100.0;
            r.Progress = 0.25;
            r.DistanceMeters = 400.0;
        }

        // Un caballo expuesto en punta y otro en rebufo 6m atrás
        var leader = session.Runners[0];
        var drafter = session.Runners[1];
        var farBack = session.Runners[2];
        var farBack2 = session.Runners[3];

        leader.DistanceMeters = 420.0;
        drafter.DistanceMeters = 414.0; // 6 m atrás -> entra en drafting
        farBack.DistanceMeters = 360.0; // > 20 m atrás -> expuesto
        farBack2.DistanceMeters = 300.0;

        session.Step(1.0);

        Assert.False(leader.IsDrafting);
        Assert.True(drafter.IsDrafting);
        Assert.False(farBack.IsDrafting);
        Assert.True(drafter.Stamina > leader.Stamina);
        Assert.True(drafter.Stamina > farBack.Stamina);
    }

    [Fact]
    public void GrandPrixTactico_ZeroStaminaTriggersExhaustionBonk()
    {
        var session = new RunHorseSession(max => max / 2);
        session.ConfigureTournament(
            RaceMode.GrandPrixTactico,
            TournamentFormat.SingleRace,
            new TrackConfig(TrackSurface.Arena, TrackCondition.Barro, RaceDistance.Classic2400),
            laneCount: 4);
        session.StartNextRace();

        var tired = session.Runners[0];
        var fresh = session.Runners[1];
        tired.Pace = PaceStyle.Acecho;
        fresh.Pace = PaceStyle.Acecho;
        tired.Stamina = 0.2;
        fresh.Stamina = 90.0;

        session.Step(1.0);

        Assert.True(tired.IsBonked);
        Assert.Equal(0.0, tired.Stamina);
        Assert.False(fresh.IsBonked);
        Assert.True(tired.CurrentSpeedMps < fresh.CurrentSpeedMps * 0.85);
    }

    [Fact]
    public void GrandPrixTactico_TriggerSprint_BoostsSpeedAndSpendsStamina()
    {
        var session = new RunHorseSession(max => max / 2);
        session.ConfigureTournament(
            RaceMode.GrandPrixTactico,
            TournamentFormat.SingleRace,
            new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, RaceDistance.Mile1600),
            laneCount: 4,
            horseIds: new[] { "sol", "brisa", "trueno", "canela" },
            selectedHorseId: "sol");
        session.StartNextRace();

        var sprinter = session.Runners.First(r => r.Profile.Id == "sol");
        var rival = session.Runners.First(r => r.Profile.Id == "brisa");
        sprinter.Pace = PaceStyle.Acecho;
        rival.Pace = PaceStyle.Acecho;
        sprinter.DistanceMeters = 500.0;
        rival.DistanceMeters = 500.0;
        sprinter.Stamina = 80.0;
        rival.Stamina = 80.0;

        bool started = session.TriggerSprint("sol");
        Assert.True(started);
        Assert.True(sprinter.IsSprinting);

        session.Step(1.0);

        Assert.True(sprinter.CurrentSpeedMps > rival.CurrentSpeedMps * 1.12);
        Assert.True(sprinter.Stamina < rival.Stamina);
    }

    [Fact]
    public void PaceStyles_AffectStaminaBurnCurve()
    {
        var (puntaEarlySpd, puntaEarlyDrain) = RunHorseSession.GetPaceModifiers(PaceStyle.Punta, 0.15);
        var (acechoEarlySpd, acechoEarlyDrain) = RunHorseSession.GetPaceModifiers(PaceStyle.Acecho, 0.15);
        var (remateEarlySpd, remateEarlyDrain) = RunHorseSession.GetPaceModifiers(PaceStyle.Remate, 0.15);

        Assert.True(puntaEarlySpd > acechoEarlySpd);
        Assert.True(acechoEarlySpd > remateEarlySpd);
        Assert.True(puntaEarlyDrain > acechoEarlyDrain);
        Assert.True(acechoEarlyDrain > remateEarlyDrain);

        var (puntaLateSpd, _) = RunHorseSession.GetPaceModifiers(PaceStyle.Punta, 0.90);
        var (remateLateSpd, remateLateDrain) = RunHorseSession.GetPaceModifiers(PaceStyle.Remate, 0.90);

        Assert.True(remateLateSpd > puntaLateSpd);
        Assert.True(remateLateDrain > remateEarlyDrain);
    }

    [Fact]
    public void TrackSurfaceAndCondition_AffectPacingAndStaminaDrain()
    {
        var fastTurf = new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, RaceDistance.Mile1600);
        var wetTurf = new TrackConfig(TrackSurface.Cesped, TrackCondition.Humedo, RaceDistance.Mile1600);
        var muddyDirt = new TrackConfig(TrackSurface.Arena, TrackCondition.Barro, RaceDistance.Mile1600);
        var muddySynth = new TrackConfig(TrackSurface.Sintetica, TrackCondition.Barro, RaceDistance.Mile1600);

        Assert.True(fastTurf.EffectiveBaseSpeedMps > wetTurf.EffectiveBaseSpeedMps);
        Assert.True(wetTurf.EffectiveBaseSpeedMps > muddyDirt.EffectiveBaseSpeedMps);
        Assert.True(muddySynth.EffectiveBaseSpeedMps > muddyDirt.EffectiveBaseSpeedMps);
        Assert.True(muddyDirt.StaminaDrainMultiplier > fastTurf.StaminaDrainMultiplier);
    }

    [Fact]
    public void DistanceVariants_ScaleTotalRaceDuration()
    {
        long RunDistance(RaceDistance distance)
        {
            var session = new RunHorseSession(max => max / 2);
            session.ConfigureTournament(
                RaceMode.SorteoJusto,
                TournamentFormat.SingleRace,
                new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, distance),
                laneCount: 4);
            session.StartNextRace();
            RunToFinish(session);
            return session.LastRaceResults[0].FinishTimeMs;
        }

        long sprintMs = RunDistance(RaceDistance.Sprint1000);
        long mileMs = RunDistance(RaceDistance.Mile1600);
        long classicMs = RunDistance(RaceDistance.Classic2400);

        Assert.True(sprintMs < mileMs);
        Assert.True(mileMs < classicMs);
        Assert.True(classicMs > sprintMs * 2.0);
    }

    [Fact]
    public void CupTournament_Cup3AndCup5_Award10_6_4_2_1Points()
    {
        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.SorteoJusto,
            TournamentFormat.Cup3,
            TrackConfig.Default,
            laneCount: 6);

        for (int race = 1; race <= 3; race++)
        {
            session.StartNextRace();
            RunToFinish(session);
            Assert.Equal(race, session.CurrentRaceNumber);
        }

        Assert.True(session.IsCupComplete);
        var standings = session.GetHorseStandings();
        int expectedPointsPerRace = 10 + 6 + 4 + 2 + 1;
        Assert.Equal(expectedPointsPerRace * 3, standings.Sum(s => s.Points));
        Assert.Equal(3, standings.Sum(s => s.Wins));
        Assert.All(standings, row => Assert.Equal(3, row.Races));

        // Verificar tabla exacta para Cup5
        Assert.Equal(10, RunHorseSession.PointsForRank(1));
        Assert.Equal(6, RunHorseSession.PointsForRank(2));
        Assert.Equal(4, RunHorseSession.PointsForRank(3));
        Assert.Equal(2, RunHorseSession.PointsForRank(4));
        Assert.Equal(1, RunHorseSession.PointsForRank(5));
        Assert.Equal(0, RunHorseSession.PointsForRank(6));
    }

    [Fact]
    public void LocalMultiplayer_TracksEachPlayersPickAndPoints()
    {
        var players = new[]
        {
            new LocalPlayerEntry("Ana", "sol", PaceStyle.Punta),
            new LocalPlayerEntry("Luis", "brisa", PaceStyle.Acecho),
            new LocalPlayerEntry("Sofía", "luna", PaceStyle.Remate),
            new LocalPlayerEntry("Mateo", "trueno", PaceStyle.Acecho)
        };

        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.SorteoJusto,
            TournamentFormat.Cup5,
            new TrackConfig(TrackSurface.Sintetica, TrackCondition.Seco, RaceDistance.Sprint1000),
            laneCount: 6,
            players: players);

        session.StartNextRace();
        RunToFinish(session);

        var standings = session.GetStandings();
        Assert.Equal(4, standings.Count);
        Assert.All(standings, s => Assert.True(s.IsPlayer));

        foreach (var p in players)
        {
            var result = session.LastRaceResults.Single(r => r.HorseId == p.HorseId);
            var row = standings.Single(s => s.Label == p.Name);
            Assert.Equal(RunHorseSession.PointsForRank(result.Rank), row.Points);
            Assert.Equal(1, row.Races);
        }
    }

    [Fact]
    public void PhotoFinish_RecordsFinishTimesLengthGapsAndReplaySnapshots()
    {
        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.SorteoJusto,
            TournamentFormat.SingleRace,
            new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, RaceDistance.Sprint1000),
            laneCount: 5);

        session.StartNextRace();
        RunToFinish(session);

        Assert.True(session.PhotoFinishFrames.Count >= 10);
        Assert.Equal(0, session.PhotoFinishFrames[0].RaceTimeMs);
        Assert.Equal(5, session.PhotoFinishFrames[0].Runners.Count);
        Assert.True(session.PhotoFinishFrames[^1].Runners.All(r => r.Progress >= 0.99));

        var summary = session.BuildSummary();
        Assert.Equal(5, summary.LastRaceResults.Count);
        Assert.True(summary.LastRaceResults[0].BodiesBehind == 0.0);
        Assert.True(summary.LastRaceResults[^1].BodiesBehind > 0.0);
    }

    [Fact]
    public void CommentaryTicker_EmitsPhaseCalloutsInSpanish()
    {
        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.SorteoJusto,
            TournamentFormat.SingleRace,
            new TrackConfig(TrackSurface.Cesped, TrackCondition.Seco, RaceDistance.Sprint1000),
            laneCount: 5);

        session.StartNextRace();
        RunToFinish(session);

        var tags = session.CommentaryLog.Select(c => c.PhaseTag).ToList();
        Assert.Contains("LARGADA", tags);
        Assert.Contains("MITAD", tags);
        Assert.Contains("RECTA FINAL", tags);
        Assert.Contains("META", tags);
    }

    [Fact]
    public void LaneCountValidation_RejectsOutOfRange()
    {
        var session = new RunHorseSession();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            session.ConfigureTournament(RaceMode.SorteoJusto, TournamentFormat.SingleRace, TrackConfig.Default, laneCount: 3));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            session.ConfigureTournament(RaceMode.SorteoJusto, TournamentFormat.SingleRace, TrackConfig.Default, laneCount: 9));
    }

    [Fact]
    public void Cup5_CompletesFiveRacesAndProducesChampion()
    {
        var session = new RunHorseSession();
        session.ConfigureTournament(
            RaceMode.GrandPrixTactico,
            TournamentFormat.Cup5,
            new TrackConfig(TrackSurface.Cesped, TrackCondition.Humedo, RaceDistance.Sprint1000),
            laneCount: 4);

        for (int i = 0; i < 5; i++)
        {
            session.StartNextRace();
            RunToFinish(session);
        }

        var summary = session.BuildSummary();
        Assert.True(summary.IsCupComplete);
        Assert.Equal(5, summary.RaceNumber);
        Assert.Equal(5, summary.TotalRaces);
        Assert.False(string.IsNullOrWhiteSpace(summary.ChampionLabel));
    }

    [Theory]
    [InlineData(TrackCondition.Seco)]
    [InlineData(TrackCondition.Humedo)]
    [InlineData(TrackCondition.Barro)]
    public void TrackCondition_ModesCompleteDeterministicallyWithExpectedVariance(TrackCondition condition)
    {
        var track = new TrackConfig(TrackSurface.Cesped, condition, RaceDistance.Sprint1000);
        if (condition == TrackCondition.Seco)
        {
            Assert.Equal(1.0, track.ConditionVarianceMultiplier(0, 0.42), precision: 9);
        }
        else
        {
            Assert.NotEqual(1.0, track.ConditionVarianceMultiplier(0, 0.25));
        }

        var session = new RunHorseSession(max => max / 2);
        session.ConfigureTournament(
            RaceMode.GrandPrixTactico,
            TournamentFormat.SingleRace,
            track,
            laneCount: 4);
        session.StartNextRace();
        RunToFinish(session);

        Assert.Equal(RacePhase.Finished, session.Phase);
        Assert.Equal(4, session.LastRaceResults.Count);
        Assert.All(session.LastRaceResults, r => Assert.True(r.FinishTimeMs > 0));
    }

    [Fact]
    public void SetTrackCondition_SwitchesConditionAndScalesSpeedAndDrain()
    {
        var session = new RunHorseSession(max => max / 2);
        session.ConfigureTournament(
            RaceMode.GrandPrixTactico,
            TournamentFormat.SingleRace,
            TrackConfig.Default,
            laneCount: 4);

        Assert.Equal(TrackCondition.Seco, session.Track.Condition);
        double drySpeed = session.Track.EffectiveBaseSpeedMps;
        double dryDrain = session.Track.StaminaDrainMultiplier;

        session.SetTrackCondition(TrackCondition.Humedo);
        Assert.Equal(TrackCondition.Humedo, session.Track.Condition);
        double wetSpeed = session.Track.EffectiveBaseSpeedMps;
        double wetDrain = session.Track.StaminaDrainMultiplier;

        session.SetTrackCondition(TrackCondition.Barro);
        Assert.Equal(TrackCondition.Barro, session.Track.Condition);
        double mudSpeed = session.Track.EffectiveBaseSpeedMps;
        double mudDrain = session.Track.StaminaDrainMultiplier;

        Assert.True(drySpeed > wetSpeed && wetSpeed > mudSpeed);
        Assert.True(dryDrain < wetDrain && wetDrain < mudDrain);
    }
}
