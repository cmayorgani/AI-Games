using Submarine.Simulation;

namespace Submarine.Simulation.Tests;

public sealed class Phase3SubmarineTests
{
    private static void StepSeconds(SubmarineSession session, double seconds)
    {
        int steps = (int)Math.Ceiling(seconds / SubmarineSession.FixedDt);
        for (int i = 0; i < steps; i++)
        {
            session.StepFixed(SubmarineSession.FixedDt);
        }
    }

    [Fact]
    public void KiloAndVirginiaClasses_ExistWithValidSpecs()
    {
        var kilo = SubCatalog.GetClass(SubClassId.Kilo);
        var virginia = SubCatalog.GetClass(SubClassId.Virginia);

        Assert.False(kilo.IsNuclear);
        Assert.True(kilo.HasSnorkel);
        Assert.True(kilo.BaseNoiseDb < SubCatalog.GetClass(SubClassId.Type212A).BaseNoiseDb);
        Assert.Equal(6, kilo.TubeCount);

        Assert.True(virginia.IsNuclear);
        Assert.False(virginia.HasSnorkel);
        Assert.True(virginia.MaxSpeedKnots > SubCatalog.GetClass(SubClassId.LosAngeles688i).MaxSpeedKnots);
        Assert.True(virginia.CrushDepthMeters > virginia.TestDepthMeters);

        var sKilo = new SubmarineSession(SubClassId.Kilo, TheaterId.GiukGap);
        var sVirg = new SubmarineSession(SubClassId.Virginia, TheaterId.GiukGap);
        StepSeconds(sKilo, 2.0);
        StepSeconds(sVirg, 2.0);
        Assert.Equal(SubClassId.Kilo, sKilo.SubSpec.Id);
        Assert.Equal(SubClassId.Virginia, sVirg.SubSpec.Id);
    }

    [Fact]
    public void CompartmentDamage_DegradesPerformance_AndRepararCommandRestoresIntegrity()
    {
        var s = new SubmarineSession(SubClassId.Virginia, TheaterId.NorthSea);
        s.DebugClearContacts();
        s.DebugSetPlayer(s.Player with { Position = Vec2.Zero, DepthMeters = 35.0, TargetDepthMeters = 35.0, SpeedKnots = 0.0, Telegraph = TelegraphSpeed.Alto });
        s.DebugAddContact(new ContactState(
            Id: 90, Designator: "MN-1", Kind: ContactKind.Mina, Allegiance: ContactAllegiance.Peligro,
            Name: "Mina", Position: new Vec2(0, -15), HeadingDeg: 0, SpeedKnots: 0, DepthMeters: 35,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 20, IsAlerted: false, ActiveSonarPingTimer: 0,
            WeaponCooldown: 99, DetectedPassive: false, DetectedVisual: false, LastBearingDeg: 0,
            TmaSolutionQuality: 0, EstimatedPosition: new Vec2(0, -15), EstimatedRangeMeters: 15,
            EstimatedHeadingDeg: 0, EstimatedSpeedKnots: 0, TimeSinceDetected: 0));

        StepSeconds(s, 1.0);
        Assert.True(s.Player.BowIntegrity < 100.0);
        Assert.True(s.Player.ControlIntegrity < 100.0);
        Assert.True(s.Player.EngineIntegrity < 100.0);

        double bowDamaged = s.Player.BowIntegrity;
        double engDamaged = s.Player.EngineIntegrity;

        var res = s.ExecuteTextCommand("REPARAR");
        Assert.True(res.Accepted);
        Assert.True(s.Player.DamageControlActive);

        StepSeconds(s, 8.0);
        Assert.True(s.Player.BowIntegrity > bowDamaged);
        Assert.True(s.Player.EngineIntegrity > engDamaged);
    }

    [Fact]
    public void HelicopterAsw_EmitsDippingSonarPing_AndDeepStealthPreventsTorpedoDrop()
    {
        var sShallow = new SubmarineSession(SubClassId.TypeViiC, TheaterId.GiukGap);
        sShallow.DebugClearContacts();
        sShallow.DebugSetPlayer(sShallow.Player with
        {
            Position = Vec2.Zero,
            DepthMeters = 18.0,
            TargetDepthMeters = 18.0,
            SpeedKnots = 16.0,
            Telegraph = TelegraphSpeed.Flanco,
            SilentRunning = false
        });
        sShallow.DebugAddContact(new ContactState(
            Id: 200, Designator: "HA-1", Kind: ContactKind.HelicopterAsw, Allegiance: ContactAllegiance.Enemigo,
            Name: "Helo ASW", Position: new Vec2(1500, 0), HeadingDeg: 180, SpeedKnots: 24, DepthMeters: 0,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 136, IsAlerted: false, ActiveSonarPingTimer: 13.5,
            WeaponCooldown: 0.0, DetectedPassive: true, DetectedVisual: false, LastBearingDeg: 90,
            TmaSolutionQuality: 0.6, EstimatedPosition: new Vec2(1500, 0), EstimatedRangeMeters: 1500,
            EstimatedHeadingDeg: 180, EstimatedSpeedKnots: 24, TimeSinceDetected: 5));

        StepSeconds(sShallow, 2.0);
        var snapShallow = sShallow.GetSnapshot();
        Assert.Contains(snapShallow.WaterfallTraces, w => w.IsTorpedoOrPing && w.Designator == "HA-1");
        Assert.Contains(snapShallow.Torpedoes, t => !t.FromPlayer);

        // Deep and quiet under thermocline avoids helicopter torpedo drop
        var sDeep = new SubmarineSession(SubClassId.Kilo, TheaterId.GiukGap);
        sDeep.DebugClearContacts();
        sDeep.DebugSetPlayer(sDeep.Player with
        {
            Position = Vec2.Zero,
            DepthMeters = 180.0,
            TargetDepthMeters = 180.0,
            SpeedKnots = 3.0,
            Telegraph = TelegraphSpeed.UnTercio,
            SilentRunning = true
        });
        sDeep.DebugAddContact(new ContactState(
            Id: 201, Designator: "HA-2", Kind: ContactKind.HelicopterAsw, Allegiance: ContactAllegiance.Enemigo,
            Name: "Helo ASW", Position: new Vec2(1500, 0), HeadingDeg: 180, SpeedKnots: 24, DepthMeters: 0,
            Alive: true, HullIntegrity: 100, RadiatedNoiseDb: 136, IsAlerted: false, ActiveSonarPingTimer: 13.5,
            WeaponCooldown: 0.0, DetectedPassive: true, DetectedVisual: false, LastBearingDeg: 90,
            TmaSolutionQuality: 0.6, EstimatedPosition: new Vec2(1500, 0), EstimatedRangeMeters: 1500,
            EstimatedHeadingDeg: 180, EstimatedSpeedKnots: 24, TimeSinceDetected: 5));

        StepSeconds(sDeep, 2.0);
        var snapDeep = sDeep.GetSnapshot();
        Assert.Contains(snapDeep.WaterfallTraces, w => w.IsTorpedoOrPing && w.Designator == "HA-2");
        Assert.DoesNotContain(snapDeep.Torpedoes, t => !t.FromPlayer);
    }
}
