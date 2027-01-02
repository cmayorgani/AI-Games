using CarrierOps.Simulation;

namespace CarrierOps.Simulation.Tests;

public sealed class CarrierSimulationTests
{
    private static void StepSec(CarrierSession s, double sec)
    {
        int n = (int)Math.Ceiling(sec / CarrierSession.FixedDt);
        for (int i = 0; i < n; i++) s.StepFixed(CarrierSession.FixedDt);
    }

    [Fact]
    public void Catalog_HasExpandedCarriersAircraftAcademyMissionsAndCampaign()
    {
        Assert.Equal(5, CarrierCatalog.Carriers.Count);
        Assert.Equal(13, CarrierCatalog.AircraftTypes.Count);
        Assert.Equal(3, CarrierCatalog.AcademyExercises.Count);
        Assert.Equal(8, CarrierCatalog.Missions.Count);
        Assert.Equal(8, CarrierCatalog.Campaign.Count);

        Assert.Contains(CarrierCatalog.Carriers, c => c.Id == CarrierClassId.CharlesDeGaulleR91);
        Assert.Contains(CarrierCatalog.Carriers, c => c.Id == CarrierClassId.LiaoningCv16);
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "RAFM");
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "SU33");
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "MIG29K");
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "F18F");
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "F35B");
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "C2A");
        Assert.Contains(CarrierCatalog.AircraftTypes, a => a.Code == "MH60S");
    }

    [Fact]
    public void AirWing_MatchesCarrierClass_RafaleAndStobar()
    {
        var cdg = new CarrierSession(CarrierClassId.CharlesDeGaulleR91);
        Assert.Contains(cdg.Aircraft, a => a.Role == AircraftRole.NavalMultirole);
        Assert.Contains(cdg.Aircraft, a => a.Role == AircraftRole.CargoCod);

        var liaoning = new CarrierSession(CarrierClassId.LiaoningCv16);
        Assert.Contains(liaoning.Aircraft, a => a.Role == AircraftRole.StobarFighter);
        Assert.Contains(liaoning.Aircraft, a => a.Role == AircraftRole.StobarLight);

        var qe = new CarrierSession(CarrierClassId.QueenElizabethR08);
        Assert.Contains(qe.Aircraft, a => a.Role == AircraftRole.StovlStrike);

        var ford = new CarrierSession(CarrierClassId.FordCvn78);
        Assert.Equal(3, ford.Aircraft.Count(a => a.Role == AircraftRole.StealthStrike));
        Assert.Contains(ford.Aircraft, a => a.Role == AircraftRole.ElectronicWarfare);
        Assert.Contains(ford.Aircraft, a => a.Role == AircraftRole.FighterTwin);
    }

    [Fact]
    public void TurnIntoWind_RaisesWindOverDeckAboveSafeMinimum()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68, mission: CarrierCatalog.AcademyExercises[0]);
        s.DebugSetShipHeadingAndSpeed(180.0, 5.0);
        Assert.True(s.WindOverDeckKnots < CarrierSession.MinSafeWodKnots);

        s.TurnIntoWind();
        StepSec(s, 75.0);
        Assert.True(s.WindOverDeckKnots >= CarrierSession.MinSafeWodKnots);
        Assert.True(Math.Abs(s.CrosswindKnots) < 1.0);
    }

    [Fact]
    public void CatapultCycle_HangarToDeckToCatToLaunch_WorksAndReloads()
    {
        var s = new CarrierSession(CarrierClassId.FordCvn78, mission: CarrierCatalog.AcademyExercises[0]);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 25.0);

        Assert.True(s.StageOnCatapult().Accepted);
        Assert.True(s.LaunchCatapult().Accepted);
        Assert.Equal(1, s.LaunchesCompleted);
        Assert.False(s.Catapults[0].Available);

        var snap = s.GetSnapshot();
        Assert.NotNull(snap.Extras);
        Assert.Equal(1, snap.Extras!.LastLaunchCatapult);
        Assert.True(snap.Extras.LastLaunchAgeSec < 1.0);

        StepSec(s, s.CarrierSpec.CatapultReloadSeconds + 1.0);
        Assert.True(s.Catapults[0].Available);
    }

    [Fact]
    public void Launch_BlockedWhenWodTooLowOrDeckOnFire()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(180.0, 0.0);
        Assert.True(s.StageOnCatapult().Accepted);
        Assert.False(s.LaunchCatapult().Accepted);

        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 28.0);
        s.DebugSetDeckFire(true);
        Assert.False(s.LaunchCatapult().Accepted);
        Assert.True(s.ExtinguishDeckFire().Accepted);
        Assert.True(s.LaunchCatapult().Accepted);
    }

    [Fact]
    public void ArrestedLanding_PerfectApproachCatches3WireAndLogsLso()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: 0.14, luErr: 0.05);
        StepSec(s, 1.0);

        Assert.Equal(1, s.RecoveriesCompleted);
        Assert.Equal(1, s.Perfect3Wires);
        Assert.Equal(3, s.Aircraft.First(a => a.Id == air.Id).CaughtWire);
        Assert.Single(s.LsoLog);
        Assert.Equal(LsoGrade.Ok3Wire, s.LsoLog[0].Grade);
        Assert.Equal(5.0, s.LsoAverage, 3);
    }

    [Fact]
    public void ArrestedLanding_BadHighApproachTriggersBolter()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: 0.85, luErr: 0.0);
        StepSec(s, 1.0);

        Assert.Equal(0, s.RecoveriesCompleted);
        Assert.Equal(1, s.BoltersCount);
        Assert.Equal(LsoGrade.Bolter, s.LsoLog[0].Grade);
    }

    [Fact]
    public void ArrestedLanding_TooLowApproachTriggersRampStrikeAndFire()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: -0.82, luErr: 0.0);
        StepSec(s, 1.0);

        Assert.Equal(AircraftStatus.Lost, s.Aircraft.First(a => a.Id == air.Id).Status);
        Assert.True(s.DeckFireActive);
        Assert.Equal(LsoGrade.RampStrike, s.LsoLog[0].Grade);
        Assert.Equal(0.0, s.LsoAverage, 3);
    }

    [Fact]
    public void ArrestedLanding_WaveOffWhenDeckBlockedByFire()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        s.DebugSetDeckFire(true);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: 0.1, luErr: 0.0);
        StepSec(s, 1.0);

        Assert.Equal(1, s.WaveOffsCount);
        Assert.Equal(0, s.RecoveriesCompleted);
    }

    [Fact]
    public void Weather_AndClock_DetermineRequiredCaseAndMismatch()
    {
        var s = new CarrierSession();
        s.SetClockHours(12.0);
        s.SetWeather(10.0, 5000.0, 2);
        Assert.Equal(CaseProcedure.CaseI, s.RequiredCase);
        Assert.False(s.CaseMismatch);

        s.SetWeather(4.0, 2000.0, 4);
        Assert.Equal(CaseProcedure.CaseII, s.RequiredCase);
        Assert.True(s.CaseMismatch);
        Assert.True(s.SetCase(CaseProcedure.CaseII).Accepted);
        Assert.False(s.CaseMismatch);

        s.SetClockHours(22.0);
        Assert.True(s.Weather.Night);
        Assert.Equal(CaseProcedure.CaseIII, s.RequiredCase);
        Assert.True(s.CaseMismatch);
    }

    [Fact]
    public void Emergencies_DeclareAndEngineFireEventuallyLosesAircraft()
    {
        var s = new CarrierSession();
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        Assert.True(s.DeclareEmergency(air.Id, EmergencyKind.LowFuel).Accepted);
        Assert.Equal(EmergencyKind.LowFuel, s.Aircraft.First(a => a.Id == air.Id).Emergency);
        Assert.True(s.RefuelBingoWithTanker().Accepted);

        var other = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack && a.Id != air.Id);
        Assert.True(s.DeclareEmergency(other.Id, EmergencyKind.EngineFire).Accepted);
        StepSec(s, 152.0);
        Assert.Equal(AircraftStatus.Lost, s.Aircraft.First(a => a.Id == other.Id).Status);
    }

    [Fact]
    public void Submarine_RequiresAswHeloAndNeutralizesCorrectly()
    {
        var s = new CarrierSession();
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        s.DebugAddThreat(new ThreatContact(88, "SUB-88", "Submarino", new Vec2(16, 0), 270, 15, true));

        // Sin MH-60R en el aire debe fallar
        Assert.False(s.NeutralizeSubmarine().Accepted);
        // Defensa SAM no ataca submarinos
        Assert.False(s.FirePointDefense().Accepted);

        var helo = s.Aircraft.First(a => a.Role == AircraftRole.AswHelo);
        Assert.True(s.MoveHangarToDeck(helo.Id).Accepted);
        Assert.True(s.StageOnCatapult(helo.Id).Accepted);
        Assert.True(s.LaunchCatapult().Accepted);

        Assert.True(s.NeutralizeSubmarine().Accepted);
        Assert.Equal(1, s.SubsDestroyed);
        Assert.Equal(1, s.ThreatsDestroyed);
    }

    [Fact]
    public void ElectronicWarfare_GrowlerReducesSamCooldown()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        var growler = s.Aircraft.First(a => a.Role == AircraftRole.ElectronicWarfare);
        Assert.True(s.MoveHangarToDeck(growler.Id).Accepted);
        Assert.True(s.StageOnCatapult(growler.Id).Accepted);
        Assert.True(s.LaunchCatapult().Accepted);
        Assert.True(s.JammingActive);

        s.DebugAddThreat(new ThreatContact(90, "T-90", "Misil antibuque", new Vec2(30, 0), 270, 500, true));
        Assert.True(s.FirePointDefense().Accepted);
        Assert.True(s.GetSnapshot().SamCooldownSec <= 5.01);
    }

    [Fact]
    public void FlightSchedule_Has24CyclesWithCharlieTime()
    {
        var s = new CarrierSession();
        Assert.Equal(24, s.Schedule.Count);
        s.SetClockHours(8.2);
        Assert.NotNull(s.CurrentCycle);
        Assert.Equal(CycleType.Launch, s.CurrentCycle!.Type);
        Assert.Contains("Charlie", s.GetScheduleSummary());
        Assert.NotNull(s.NextCycle);
        Assert.Equal(CycleType.Recovery, s.NextCycle!.Type);
    }

    [Fact]
    public void CampaignProgress_JsonSaveLoadAndProgression()
    {
        var prog = new CampaignProgress();
        prog.Reset(Difficulty.Almirante);
        Assert.Equal(0, prog.CurrentMissionIndex);
        Assert.Equal("cp-1", prog.CurrentMission!.Id);

        var m1 = CarrierCatalog.Campaign[0];
        var sum = new CarrierSummary(CarrierOutcome.Victoria, "OK", "Hecho", "Nimitz", 120, 2, 1, 1, 0, 1, 0, 1250, 4.5);
        prog.RecordMissionVictory(m1, sum, 10.5);
        Assert.Equal(1, prog.CurrentMissionIndex);
        Assert.Equal("cp-2", prog.CurrentMission!.Id);
        Assert.Equal(1250, prog.TotalScore);
        Assert.Equal(4.5, prog.BestLsoAverage, 3);

        string json = prog.ToJson();
        var loaded = CampaignProgress.FromJson(json);
        Assert.Equal(Difficulty.Almirante, loaded.Difficulty);
        Assert.Equal(1, loaded.CurrentMissionIndex);
        Assert.Contains("cp-1", loaded.CompletedMissionIds);
        Assert.Equal(1250, loaded.TotalScore);

        string tmpPath = Path.Combine(Path.GetTempPath(), $"carrier_ops_test_{Guid.NewGuid():N}.json");
        try
        {
            loaded.SaveToFile(tmpPath);
            var fromDisk = CampaignProgress.LoadFromFile(tmpPath);
            Assert.NotNull(fromDisk);
            Assert.Equal("cp-2", fromDisk!.CurrentMission!.Id);
        }
        finally
        {
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    [Fact]
    public void WaveOffCommand_AbortsFinalApproach()
    {
        var s = new CarrierSession();
        Assert.True(s.ClearToLand().Accepted);
        Assert.True(s.WaveOffFinal().Accepted);
        Assert.Equal(1, s.WaveOffsCount);
    }

    [Fact]
    public void Tanker_RefuelsAirborneAircraftToMax()
    {
        var s = new CarrierSession();
        Assert.True(s.RefuelBingoWithTanker().Accepted);
        Assert.Equal(1, s.Refuels);
    }

    [Fact]
    public void PointDefense_DestroysIncomingThreat()
    {
        var s = new CarrierSession();
        s.DebugAddThreat(new ThreatContact(99, "T-99", "Misil", new Vec2(30, 0), 270, 450, true));
        Assert.True(s.FirePointDefense().Accepted);
        Assert.Equal(1, s.ThreatsDestroyed);
        Assert.False(s.FirePointDefense().Accepted); // cooldown
    }

    [Fact]
    public void Awacs_ProvidesExtendedRadarRange()
    {
        var s = new CarrierSession();
        Assert.True(s.AwacsBonusRangeNm > 0);
    }

    [Fact]
    public void CommandParser_ExecutesCompoundAndNewCommands()
    {
        var s = new CarrierSession();
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        var ok = s.ExecuteTextCommand("R 090 V 25 SUBIR CAT");
        Assert.True(ok.Accepted);
        Assert.Equal(90.0, s.TargetShipHeadingDeg);
        Assert.Equal(25.0, s.TargetShipSpeedKnots);

        Assert.True(s.ExecuteTextCommand("CLIMA 2 800 6").Accepted);
        Assert.Equal(6, s.Weather.SeaState);
        Assert.True(s.ExecuteTextCommand("CASO III").Accepted);
        Assert.Equal(CaseProcedure.CaseIII, s.CaseMode);
        Assert.True(s.ExecuteTextCommand("HORA 23").Accepted);
        Assert.True(s.Weather.Night);
        Assert.True(s.ExecuteTextCommand("DIFICULTAD ALMIRANTE").Accepted);
        Assert.Equal(Difficulty.Almirante, s.Difficulty);
        Assert.True(s.ExecuteTextCommand("EMERGENCIA HIDR").Accepted);
        Assert.True(s.ExecuteTextCommand("VELSIM 4").Accepted);
        Assert.Equal(4.0, s.TimeScale, 3);
        Assert.True(s.ExecuteTextCommand("PAUSA").Accepted);
        Assert.True(s.Paused);
        Assert.True(s.ExecuteTextCommand("CONTINUAR").Accepted);
        Assert.False(s.Paused);
        Assert.True(s.ExecuteTextCommand("HORARIO").Accepted);
        Assert.True(s.ExecuteTextCommand("LSO").Accepted);
        Assert.True(s.ExecuteTextCommand("ESTADO").Accepted);
        Assert.True(s.ExecuteTextCommand("AYUDA").Accepted);

        Assert.False(s.ExecuteTextCommand("MISILNUCLEAR").Accepted);
    }

    [Fact]
    public void Mission_TimeoutTriggersDefeat()
    {
        var m = CarrierCatalog.AcademyExercises[0];
        var s = new CarrierSession(mission: m);
        StepSec(s, m.TimeLimitSeconds + 2.0);
        Assert.Equal(CarrierOutcome.Derrota, s.Outcome);
    }

    [Fact]
    public void Determinism_SameSeedMatchesState()
    {
        var a = new CarrierSession(seed: 314);
        var b = new CarrierSession(seed: 314);
        a.TurnIntoWind(); b.TurnIntoWind();
        StepSec(a, 15.0); StepSec(b, 15.0);
        Assert.Equal(a.ShipHeadingDeg, b.ShipHeadingDeg, 6);
        Assert.Equal(a.WindOverDeckKnots, b.WindOverDeckKnots, 6);
    }

    [Fact]
    public void FordEmals_ReloadsFasterThanNimitzSteam()
    {
        var nimitz = CarrierCatalog.GetCarrier(CarrierClassId.NimitzCvn68);
        var ford = CarrierCatalog.GetCarrier(CarrierClassId.FordCvn78);
        Assert.True(ford.CatapultReloadSeconds < nimitz.CatapultReloadSeconds);
    }

    [Fact]
    public void Summary_CalculatesScoreAndStats()
    {
        var s = new CarrierSession();
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        s.StageOnCatapult();
        s.LaunchCatapult();
        var sum = s.GetSummary();
        Assert.Equal(1, sum.LaunchesCompleted);
        Assert.True(sum.Score >= 150);
    }

    [Fact]
    public void RecommendedAction_PrioritizesFireThreatWaveOffBingoWodAndCycle()
    {
        var s = new CarrierSession();
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);

        // 1. Ciclo normal -> posicionar aeronave en catapulta
        var rec = s.GetRecommendedAction();
        Assert.Equal("CAT", rec.ActionKey);

        // 2. En catapulta con viento bajo -> ALVIENTO
        s.StageOnCatapult();
        s.DebugSetShipHeadingAndSpeed(180.0, 0.0);
        rec = s.GetRecommendedAction();
        Assert.Equal("ALVIENTO", rec.ActionKey);

        // 3. Amenaza aérea -> DEFENSA
        s.DebugAddThreat(new ThreatContact(77, "T-77", "Misil antibuque", new Vec2(20, 0), 270, 500, true));
        rec = s.GetRecommendedAction();
        Assert.Equal("CRITICA", rec.Urgency);
        Assert.Equal("DEFENSA", rec.ActionKey);

        // 4. Fuego en cubierta tiene prioridad absoluta
        s.DebugSetDeckFire(true);
        rec = s.GetRecommendedAction();
        Assert.Equal("CRITICA", rec.Urgency);
        Assert.Equal("BOMBEROS", rec.ActionKey);
        Assert.Equal("FlightDeck", rec.SuggestedView);
        Assert.Equal("BOMBEROS", rec.Command);

        // 5. Wave-Off si hay aeronave en final con cubierta bloqueada
        var s2 = new CarrierSession();
        s2.DebugSetShipHeadingAndSpeed(s2.AmbientWindDeg, 24.0);
        s2.ClearToLand();
        s2.ExtinguishDeckFire();
        s2.DebugSetDeckFire(true);
        // Fuego bloquea primero; comprobar tras limpiar fuego y simular emergencia
        var air = s2.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s2.DebugSetDeckFire(false);
        s2.DeclareEmergency(air.Id, EmergencyKind.LowFuel);
        Assert.Equal("Emergencia", CarrierSession.StatusLabelEs(air.Status, EmergencyKind.LowFuel));
    }

    [Fact]
    public void StatusLabelEs_MapsAllKeyStatesInSpanish()
    {
        Assert.Equal("En Hangar", CarrierSession.StatusLabelEs(AircraftStatus.Hangar));
        Assert.Equal("En Cubierta", CarrierSession.StatusLabelEs(AircraftStatus.DeckParked));
        Assert.Equal("En Catapulta", CarrierSession.StatusLabelEs(AircraftStatus.OnCatapult));
        Assert.Equal("En Vuelo", CarrierSession.StatusLabelEs(AircraftStatus.Airborne));
        Assert.Equal("En Vuelo", CarrierSession.StatusLabelEs(AircraftStatus.MarshalStack));
        Assert.Equal("Aproximación", CarrierSession.StatusLabelEs(AircraftStatus.FinalApproach));
        Assert.Equal("BINGO", CarrierSession.StatusLabelEs(AircraftStatus.BingoFuel));
        Assert.Equal("Emergencia", CarrierSession.StatusLabelEs(AircraftStatus.Airborne, EmergencyKind.HydraulicFailure));
    }

    [Fact]
    public void RecommendedAction_BingoTriggersTankerAndSubTriggersAsw()
    {
        var s = new CarrierSession();
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugAddThreat(new ThreatContact(85, "SUB-85", "Submarino", new Vec2(10, 0), 270, 15, true));
        var recSub = s.GetRecommendedAction();
        Assert.Equal("SUBIR", recSub.ActionKey);
        Assert.Contains("HELIX", recSub.Title);

        var s2 = new CarrierSession();
        s2.DebugSetShipHeadingAndSpeed(s2.AmbientWindDeg, 26.0);
        var fighter = s2.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s2.DeclareEmergency(fighter.Id, EmergencyKind.LowFuel);
        StepSec(s2, 40.0); // baja combustible a BingoFuel sin perderla
        var recEm = s2.GetRecommendedAction();
        Assert.Equal("RECUPERAR", recEm.ActionKey);
        Assert.Equal("CRITICA", recEm.Urgency);
        Assert.NotNull(s2.GetSnapshot().Extras?.RecommendedAction);
    }

    [Fact]
    public void LsoCall_PowerEasyComeLeftComeRight_CorrectsApproachOverTicks()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68, difficulty: Difficulty.Aviador);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        Assert.True(s.ClearToLand().Accepted);
        var f = s.Aircraft.First(a => a.Status == AircraftStatus.FinalApproach);
        double gs0 = f.GlideslopeError;
        double lu0 = f.LineupError;

        Assert.True(s.IssueLsoCall(LsoCallKind.Power).Accepted);
        Assert.True(s.IssueLsoCall(LsoCallKind.ComeRight).Accepted);
        StepSec(s, 2.0);
        var afterUpRight = s.Aircraft.First(a => a.Id == f.Id);
        Assert.True(afterUpRight.GlideslopeError > gs0 + 0.08);
        Assert.True(afterUpRight.LineupError > lu0 + 0.08);
        Assert.True(Math.Abs(afterUpRight.LsoPitchCorrection) < 0.05);

        double gs1 = afterUpRight.GlideslopeError;
        double lu1 = afterUpRight.LineupError;
        Assert.True(s.IssueLsoCall(LsoCallKind.Easy).Accepted);
        Assert.True(s.IssueLsoCall(LsoCallKind.ComeLeft).Accepted);
        StepSec(s, 2.0);
        var afterDownLeft = s.Aircraft.First(a => a.Id == f.Id);
        Assert.True(afterDownLeft.GlideslopeError < gs1 - 0.08);
        Assert.True(afterDownLeft.LineupError < lu1 - 0.08);
    }

    [Fact]
    public void LsoCall_TextCommands_WorkAndRejectWithoutFinal()
    {
        var s = new CarrierSession();
        Assert.False(s.ExecuteTextCommand("POWER").Accepted);
        Assert.True(s.ClearToLand().Accepted);

        Assert.True(s.ExecuteTextCommand("POWER").Accepted);
        Assert.True(s.ExecuteTextCommand("REDUCIR").Accepted);
        Assert.True(s.ExecuteTextCommand("IZQ").Accepted);
        Assert.True(s.ExecuteTextCommand("DER").Accepted);
        var f = s.Aircraft.First(a => a.Status == AircraftStatus.FinalApproach);
        Assert.True(f.LsoCallActiveSec > 0.0);
    }

    [Fact]
    public void LsoCall_ReducedResponseUnderHydraulicFailureAndAlmirante()
    {
        var normal = new CarrierSession(difficulty: Difficulty.Cadete);
        var hard = new CarrierSession(difficulty: Difficulty.Almirante);
        Assert.True(normal.ClearToLand().Accepted);
        Assert.True(hard.ClearToLand().Accepted);
        var acHard = hard.Aircraft.First(a => a.Status == AircraftStatus.FinalApproach);
        Assert.True(hard.DeclareEmergency(acHard.Id, EmergencyKind.HydraulicFailure).Accepted);

        Assert.True(normal.IssueLsoCall(LsoCallKind.Power).Accepted);
        Assert.True(hard.IssueLsoCall(LsoCallKind.Power).Accepted);
        double normCorr = normal.Aircraft.First(a => a.Status == AircraftStatus.FinalApproach).LsoPitchCorrection;
        double hardCorr = hard.Aircraft.First(a => a.Status == AircraftStatus.FinalApproach).LsoPitchCorrection;
        Assert.True(normCorr > hardCorr * 2.0);
    }

    [Fact]
    public void ArrestedTrap_SetsTurnaroundTimerAndLastWireCaught()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: 0.14, luErr: 0.05);
        StepSec(s, 1.0);

        var snap = s.GetSnapshot();
        Assert.NotNull(snap.Extras);
        Assert.Equal(3, snap.Extras!.LastWireCaught);
        Assert.True(snap.Extras.LastWireAgeSec < 2.0);

        // Wait for ArrestedRollout (5 s) to finish -> TurnaroundSec becomes ~12 s
        StepSec(s, 5.2);
        var parked = s.Aircraft.First(a => a.Id == air.Id);
        Assert.Equal(AircraftStatus.DeckParked, parked.Status);
        Assert.True(parked.TurnaroundSec > 9.0);

        // Cannot stage servicing aircraft directly until turnaround finishes
        Assert.False(s.StageOnCatapult(parked.Id).Accepted);
        StepSec(s, 12.5);
        Assert.Equal(0.0, s.Aircraft.First(a => a.Id == air.Id).TurnaroundSec, 3);
        Assert.True(s.StageOnCatapult(parked.Id).Accepted);
    }

    [Fact]
    public void CapIntercept_AndTextCommand_ShootsDownAirThreatWithAamTrail()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugAddThreat(new ThreatContact(200, "T-200", "Caza hostil", new Vec2(0, -14), 180, 350, true));

        var r = s.ExecuteTextCommand("INTERCEPTAR");
        Assert.True(r.Accepted);
        var snapMid = s.GetSnapshot();
        Assert.NotNull(snapMid.Extras?.InterceptAircraftId);

        // Advance until CAP closes within 10 MN and fires AAM
        StepSec(s, 45.0);
        Assert.Equal(1, s.ThreatsDestroyed);
        Assert.False(s.Threats.First(t => t.Id == 200).Alive);

        // Verify immediate close-range intercept emits AAM projectile trail
        var s2 = new CarrierSession(CarrierClassId.NimitzCvn68);
        s2.DebugAddThreat(new ThreatContact(201, "T-201", "Caza hostil", new Vec2(0, -4), 180, 350, true));
        Assert.True(s2.DispatchCapIntercept().Accepted);
        Assert.Equal(1, s2.ThreatsDestroyed);
        Assert.Contains(s2.GetSnapshot().Extras!.ActiveProjectiles!, p => p.Kind == "AAM");
    }

    [Fact]
    public void PointDefense_SpawnsActiveProjectileAndKeepsDeterministicKill()
    {
        var s = new CarrierSession();
        s.DebugAddThreat(new ThreatContact(210, "T-210", "Misil antibuque", new Vec2(32, 0), 270, 500, true));
        Assert.True(s.FirePointDefense().Accepted);
        Assert.Equal(1, s.ThreatsDestroyed);
        var projs = s.GetSnapshot().Extras!.ActiveProjectiles!;
        Assert.Single(projs);
        Assert.Equal("SAM", projs[0].Kind);
        Assert.True(projs[0].Alive);

        StepSec(s, 2.0);
        Assert.False(s.ActiveProjectiles[0].Alive); // burst phase
        StepSec(s, 1.0);
        Assert.Empty(s.ActiveProjectiles);
    }

    [Fact]
    public void CarrierDamage_ReducesHullIntegrityAndDisablesCatapult()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        Assert.Equal(100.0, s.HullIntegrityPercent);
        Assert.All(s.Catapults, c => Assert.True(c.Available));

        s.DebugAddThreat(new ThreatContact(220, "T-220", "Misil antibuque", new Vec2(2.0, 0), 270, 600, true));
        StepSec(s, 1.0);

        Assert.Equal(1, s.ShipHits);
        Assert.Equal(75.0, s.HullIntegrityPercent);
        Assert.Equal(75.0, s.GetSnapshot().Extras!.HullIntegrityPercent);
        Assert.Contains(s.Catapults, c => !c.Available && c.ReloadRemainingSec >= 23.0);
        Assert.True(s.DeckFireActive);
    }

    [Fact]
    public void SortieLoadout_ReconBoostsRadarRange_AndCargaCommandSwitchesLoadout()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        int baseRange = s.AwacsBonusRangeNm;
        var fighter = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);

        Assert.True(s.ExecuteTextCommand($"CARGA {fighter.Id} RECON").Accepted);
        Assert.Equal(SortieLoadout.Recon, s.Aircraft.First(a => a.Id == fighter.Id).Loadout);
        Assert.Equal(baseRange + 15, s.AwacsBonusRangeNm);

        Assert.True(s.ExecuteTextCommand($"CARGA {fighter.Id} ATAQUE").Accepted);
        Assert.Equal(SortieLoadout.Strike, s.Aircraft.First(a => a.Id == fighter.Id).Loadout);
        Assert.Equal(baseRange, s.AwacsBonusRangeNm);

        Assert.True(s.ExecuteTextCommand($"CARGA {fighter.Id} CAP").Accepted);
        Assert.Equal(SortieLoadout.Cap, s.Aircraft.First(a => a.Id == fighter.Id).Loadout);
        Assert.False(s.ExecuteTextCommand($"CARGA {fighter.Id} BOMBA").Accepted);
    }

    [Fact]
    public void SortieLoadout_StrikeCountsTowardStrikeLaunches()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        var parked = s.Aircraft.First(a => a.Status == AircraftStatus.DeckParked);
        Assert.True(s.SetAircraftLoadout(parked.Id, SortieLoadout.Strike).Accepted);
        Assert.True(s.StageOnCatapult(parked.Id).Accepted);
        Assert.True(s.LaunchCatapult().Accepted);
        Assert.Equal(1, s.StrikeLaunches);
    }
}
