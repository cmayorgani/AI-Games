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
    public void Catalog_HasThreeCarriersSixAircraftThreeAcademyAndEightMissions()
    {
        Assert.Equal(3, CarrierCatalog.Carriers.Count);
        Assert.Equal(6, CarrierCatalog.AircraftTypes.Count);
        Assert.Equal(3, CarrierCatalog.AcademyExercises.Count);
        Assert.Equal(8, CarrierCatalog.Missions.Count);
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
    public void ArrestedLanding_PerfectApproachCatches3Wire()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: 0.14, luErr: 0.05);
        StepSec(s, 1.0);

        Assert.Equal(1, s.RecoveriesCompleted);
        Assert.Equal(1, s.Perfect3Wires);
        Assert.Equal(3, s.Aircraft.First(a => a.Id == air.Id).CaughtWire);
    }

    [Fact]
    public void ArrestedLanding_BadApproachTriggersBolter()
    {
        var s = new CarrierSession(CarrierClassId.NimitzCvn68);
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 24.0);
        var air = s.Aircraft.First(a => a.Status == AircraftStatus.MarshalStack);
        s.DebugForceFinalApproach(air.Id, gsErr: 0.85, luErr: 0.0);
        StepSec(s, 1.0);

        Assert.Equal(0, s.RecoveriesCompleted);
        Assert.Equal(1, s.BoltersCount);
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
    public void CommandParser_ExecutesCompoundOrdersAndRejectsInvalid()
    {
        var s = new CarrierSession();
        s.DebugSetShipHeadingAndSpeed(s.AmbientWindDeg, 26.0);
        var ok = s.ExecuteTextCommand("R 090 V 25 SUBIR CAT");
        Assert.True(ok.Accepted);
        Assert.Equal(90.0, s.TargetShipHeadingDeg);
        Assert.Equal(25.0, s.TargetShipSpeedKnots);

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
}
