using System;
using System.Linq;
using FlightSim.Simulation;
using Xunit;

namespace FlightSim.Simulation.Tests;

public class FlightSimTests
{
    private static FlightSession MakeFreeFlight(
        AircraftId aircraft = AircraftId.Cessna172,
        string regionId = "bahia_calma",
        WeatherKind weather = WeatherKind.Despejado,
        TimeOfDay time = TimeOfDay.Dia,
        int seed = 42)
    {
        return new FlightSession(new FlightLaunchConfig(FlightMode.FreeFlight, aircraft, regionId, weather, time, 0, seed));
    }

    [Fact]
    public void Catalog_HasFourDistinctAircraft()
    {
        Assert.Equal(4, AircraftCatalog.All.Count);
        Assert.Contains(AircraftCatalog.All, a => a.Id == AircraftId.Cessna172 && !a.HasRetractableGear);
        Assert.Contains(AircraftCatalog.All, a => a.Id == AircraftId.TwinTurboprop && a.HasReverseThrust);
        Assert.Contains(AircraftCatalog.All, a => a.Id == AircraftId.CommercialJet && a.HasSpoilers);
        Assert.Contains(AircraftCatalog.All, a => a.Id == AircraftId.TacticalFighter && a.HasAfterburner && a.HasMilitaryRadar);
    }

    [Fact]
    public void RegionCatalog_HasSixRegions_AndArchipelagoHasThreeAirports()
    {
        Assert.Equal(6, RegionCatalog.All.Count);
        var arch = RegionCatalog.Get("archipielago_tropical");
        Assert.Equal(3, arch.Airports.Count);
        Assert.True(RegionCatalog.Get("desierto_canon").BaseElevationM > 1000.0);
    }

    [Fact]
    public void Terrain_IsStrictlyFlatAcrossEveryRunwayAndApron()
    {
        foreach (var region in RegionCatalog.All)
        {
            foreach (var ap in region.Airports)
            {
                var rwy = ap.Runway;
                for (double t = -0.5; t <= 0.5; t += 0.25)
                {
                    var p = rwy.Center + rwy.Forward * (rwy.LengthM * t);
                    double h = RegionCatalog.SampleTerrainHeight(region, p.X, p.Z);
                    Assert.Equal(rwy.ElevationM, h, 3);
                }
                double hApron = RegionCatalog.SampleTerrainHeight(region, ap.CenterX + ap.ApronRadiusM * 0.5, ap.CenterZ);
                Assert.Equal(rwy.ElevationM, hApron, 3);
            }
        }
    }

    [Fact]
    public void AttitudeFrame_MaintainsOrthonormalityAndCorrectAxes()
    {
        var frame = AttitudeFrame.FromEuler(0.0, 0.0, 0.0);
        Assert.Equal(0.0, frame.Forward.X, 6);
        Assert.Equal(-1.0, frame.Forward.Z, 6);
        Assert.Equal(1.0, frame.Right.X, 6);
        Assert.Equal(1.0, frame.Up.Y, 6);

        var pitched = frame.RotatePitch(15.0 * FlightUnits.DegToRad);
        Assert.InRange(pitched.PitchDeg, 14.9, 15.1);
        Assert.True(Math.Abs(Vec3.Dot(pitched.Forward, pitched.Up)) < 1e-6);

        var banked = AttitudeFrame.FromEuler(90.0, 5.0, 22.0);
        Assert.InRange(banked.HeadingDeg, 89.5, 90.5);
        Assert.InRange(banked.PitchDeg, 4.5, 5.5);
        Assert.InRange(banked.RollDeg, 21.5, 22.5);
    }

    [Fact]
    public void AirDensity_DecreasesWithAltitude()
    {
        double rho0 = FlightUnits.AirDensity(0.0);
        double rho1100 = FlightUnits.AirDensity(1100.0);
        double rho5000 = FlightUnits.AirDensity(5000.0);
        Assert.True(rho0 > rho1100);
        Assert.True(rho1100 > rho5000);
    }

    [Fact]
    public void Cessna172_GeneratesLiftAndTakesOffWithFullThrottleAndRotation()
    {
        var sim = MakeFreeFlight(AircraftId.Cessna172);
        double startY = sim.Position.Y;
        var input = new ControlInput { SetThrottle = 1.0 };

        for (int i = 0; i < 60 * 24; i++)
        {
            input.Pitch = sim.AirspeedKt > 56.0
                ? (sim.Attitude.PitchDeg < 9.5 ? 0.42 : (sim.Attitude.PitchDeg > 11.5 ? -0.2 : 0.0))
                : 0.0;
            sim.Step(FlightSession.FixedDt, input);
        }

        Assert.False(sim.OnGround);
        Assert.True(sim.Position.Y > startY + 20.0, $"dY={sim.Position.Y - startY:0.0}m kt={sim.AirspeedKt:0.0} pitch={sim.Attitude.PitchDeg:0.0} vs={sim.VerticalSpeedFpm:0} stall={sim.IsStalling}");
        Assert.True(sim.AirspeedKt > 55.0);
    }

    [Fact]
    public void StallOccursAtHighAngleOfAttackAndRecoversWithNoseDown()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.Cessna172, "bahia_calma", WeatherKind.Despejado, TimeOfDay.Dia, 1));
        bool sawStall = false;
        var pull = new ControlInput { SetThrottle = 0.0, Pitch = 0.95 };

        for (int i = 0; i < 60 * 12; i++)
        {
            sim.Step(FlightSession.FixedDt, pull);
            if (sim.IsStalling) { sawStall = true; break; }
        }

        Assert.True(sawStall, "Expected high-AoA stall with idle power and full nose-up input.");

        var recover = new ControlInput { SetThrottle = 1.0, Pitch = -0.6 };
        for (int i = 0; i < 60 * 8; i++)
        {
            sim.Step(FlightSession.FixedDt, recover);
        }
        Assert.False(sim.IsStalling);
    }

    [Fact]
    public void FlapsAndGear_IncreaseDragSlowingAirspeed()
    {
        var simClean = new FlightSession(new FlightLaunchConfig(FlightMode.FlightSchool, AircraftId.CommercialJet, "metropoli_nocturna", WeatherKind.Despejado, TimeOfDay.Dia, 4));
        var simDirty = new FlightSession(new FlightLaunchConfig(FlightMode.FlightSchool, AircraftId.CommercialJet, "metropoli_nocturna", WeatherKind.Despejado, TimeOfDay.Dia, 4));
        simClean.SetFlaps(0);
        simDirty.SetFlaps(simDirty.Spec.FlapDetents);

        for (int i = 0; i < 60 * 6; i++)
        {
            simClean.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.0 });
            simDirty.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.0 });
        }

        Assert.True(simDirty.AirspeedKt < simClean.AirspeedKt - 4.0);
    }

    [Fact]
    public void BrakesAndReverseThrust_DecelerateAircraftOnGround()
    {
        var sim = MakeFreeFlight(AircraftId.CommercialJet);
        sim.Velocity = sim.Attitude.Forward * 55.0; // ~107 kt ground roll
        sim.ToggleSpoilersOrReverse(); // reverse on ground
        Assert.True(sim.ReverseThrustActive);

        sim.Step(FlightSession.FixedDt, new ControlInput { Brakes = true, SetThrottle = 0.85 });
        double startKt = sim.AirspeedKt;
        for (int i = 0; i < 60 * 4; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { Brakes = true, SetThrottle = 0.85 });
        }

        Assert.True(sim.AirspeedKt < startKt - 35.0);
    }

    [Fact]
    public void FighterAfterburner_AcceleratesFasterThanMilitaryJet()
    {
        var fighter = MakeFreeFlight(AircraftId.TacticalFighter);
        fighter.Throttle = 0.98;
        fighter.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.98 });
        Assert.True(fighter.AfterburnerActive);

        var jet = MakeFreeFlight(AircraftId.CommercialJet);
        for (int i = 0; i < 60 * 5; i++)
        {
            fighter.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 1.0 });
            jet.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 1.0 });
        }
        Assert.True(fighter.AirspeedKt > jet.AirspeedKt + 25.0);
    }

    [Fact]
    public void Crosswind_ProducesLateralDriftInFlight()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.Challenge, AircraftId.TwinTurboprop, "isla_viento", WeatherKind.Nublado, TimeOfDay.Dia, 0));
        // Wind from 180° (South) pushes North (-Z), runway 09 heads East (+X)
        double startZ = sim.Position.Z;
        for (int i = 0; i < 60 * 8; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.65 });
        }
        Assert.True(Math.Abs(sim.Position.Z - startZ) > 15.0);
    }

    [Theory]
    [InlineData(2.1, 0)]
    [InlineData(2.6, 1)]
    [InlineData(3.0, 2)]
    [InlineData(3.35, 3)]
    [InlineData(3.9, 4)]
    public void PapiThresholds_MatchStandardGlideAngles(double angleDeg, int expectedWhite)
    {
        Assert.Equal(expectedWhite, FlightSession.ComputePapiWhiteLights(angleDeg));
    }

    [Fact]
    public void IlsLocalizerAndGlideslope_DeflectWithPositionError()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.CommercialJet, "metropoli_nocturna", WeatherKind.NieblaILS, TimeOfDay.Noche, 4));
        var rwy = sim.ActiveAirport.Runway;

        // Place aircraft RIGHT of centerline & HIGH on approach
        sim.Position = rwy.TouchdownZone - rwy.Forward * 3000.0 + rwy.Right * 120.0 + new Vec3(0, 240.0, 0);
        sim.UpdateNavigation();

        Assert.True(sim.Nav.LocalizerValid);
        Assert.True(sim.Nav.GlideslopeValid);
        Assert.True(sim.Nav.LocalizerDots < -0.5, "When right of centerline, localizer needle points left (negative).");
        Assert.True(sim.Nav.GlideslopeDots < -0.5, "When high on approach, glideslope needle points down (negative).");
    }

    [Fact]
    public void Autopilot_HeadingHold_TurnsTowardTargetHeading()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.Cessna172, "bahia_calma", WeatherKind.Despejado, TimeOfDay.Dia, 1));
        sim.ToggleAutopilot();
        sim.Autopilot.HeadingHold = true;
        sim.Autopilot.AltHold = true;
        sim.Autopilot.TargetHeadingDeg = 90.0;
        sim.Autopilot.TargetAltitudeFt = sim.AltitudeFeet;

        double initialDiff = Math.Abs(FlightUnits.WrapAngle180(90.0 - sim.Attitude.HeadingDeg));
        for (int i = 0; i < 60 * 20; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.72 });
        }
        double finalDiff = Math.Abs(FlightUnits.WrapAngle180(90.0 - sim.Attitude.HeadingDeg));
        Assert.True(finalDiff < initialDiff * 0.45);
    }

    [Fact]
    public void Autopilot_AltHold_MaintainsTargetAltitude()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.TwinTurboprop, "bahia_calma", WeatherKind.Despejado, TimeOfDay.Dia, 1));
        sim.Autopilot.Enabled = true;
        sim.Autopilot.AltHold = true;
        sim.Autopilot.HeadingHold = true;
        sim.Autopilot.TargetAltitudeFt = 2200.0;
        sim.Autopilot.TargetHeadingDeg = sim.Attitude.HeadingDeg;

        for (int i = 0; i < 60 * 18; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.72 });
        }
        Assert.InRange(sim.AltitudeFeet, 1950.0, 2450.0);
    }

    [Fact]
    public void Autopilot_ApproachIls_CommandsDescentTowardGlideslope()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.CommercialJet, "metropoli_nocturna", WeatherKind.NieblaILS, TimeOfDay.Noche, 4));
        sim.ToggleApproachIls();
        double startAlt = sim.Position.Y;

        for (int i = 0; i < 60 * 10; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput());
        }
        Assert.True(sim.Position.Y < startAlt - 20.0);
        Assert.True(sim.Nav.LocalizerValid);
    }

    [Fact]
    public void LandingGrading_SmoothTouchdownScoresBetterThanHard()
    {
        var smooth = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.Cessna172, "bahia_calma", WeatherKind.Despejado, TimeOfDay.Dia, 3));
        var rwy = smooth.ActiveAirport.Runway;
        smooth.Position = rwy.TouchdownZone + new Vec3(0, smooth.Spec.WheelHeightM + 0.15, 0);
        smooth.Velocity = rwy.Forward * 34.0 + new Vec3(0, -0.6, 0); // ~118 fpm
        smooth.Attitude = AttitudeFrame.FromEuler(rwy.HeadingDeg, 3.0, 0.0);
        for (int i = 0; i < 30 && smooth.LastLanding == null; i++)
            smooth.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.0 });

        var hard = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.Cessna172, "bahia_calma", WeatherKind.Despejado, TimeOfDay.Dia, 3));
        hard.Position = rwy.TouchdownZone + rwy.Right * 12.0 + new Vec3(0, hard.Spec.WheelHeightM + 0.15, 0);
        hard.Velocity = rwy.Forward * 34.0 + new Vec3(0, -3.1, 0); // ~610 fpm
        hard.Attitude = AttitudeFrame.FromEuler(rwy.HeadingDeg, 1.0, 0.0);
        for (int i = 0; i < 30 && hard.LastLanding == null; i++)
            hard.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.0 });

        Assert.NotNull(smooth.LastLanding);
        Assert.NotNull(hard.LastLanding);
        Assert.Equal("S", smooth.LastLanding!.Grade);
        Assert.True(smooth.LastLanding.Score > hard.LastLanding!.Score);
    }

    [Fact]
    public void Gpws_TriggersPullUpAndGearWarnings()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.CommercialJet, "metropoli_nocturna", WeatherKind.Despejado, TimeOfDay.Dia, 4));
        var rwy = sim.ActiveAirport.Runway;
        sim.Position = rwy.TouchdownZone - rwy.Forward * 1500.0 + new Vec3(0, 75.0, 0);
        sim.Velocity = rwy.Forward * 70.0 + new Vec3(0, -10.5, 0);
        sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.2 });
        Assert.True(sim.GpwsPullUp);
        Assert.Equal("PULL UP", sim.ActiveGpwsCallout);
    }

    [Fact]
    public void GearUpLanding_CausesCrashOnRetractableAircraft()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.FlightSchool, AircraftId.CommercialJet, "metropoli_nocturna", WeatherKind.Despejado, TimeOfDay.Dia, 4));
        sim.ToggleGear(); // retract gear
        var rwy = sim.ActiveAirport.Runway;
        sim.Position = rwy.TouchdownZone + new Vec3(0, sim.Spec.WheelHeightM + 0.1, 0);
        sim.Velocity = rwy.Forward * 65.0 + new Vec3(0, -1.2, 0);
        for (int i = 0; i < 30 && !sim.Crashed; i++)
            sim.Step(FlightSession.FixedDt, new ControlInput());
        Assert.True(sim.Crashed);
    }

    [Fact]
    public void EngineFailureChallenge_FailsEngineAbove350FeetAgl()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.Challenge, AircraftId.Cessna172, "valle_alpino", WeatherKind.Despejado, TimeOfDay.Dia, 1));
        Assert.False(sim.EngineFailed);
        sim.Position = new Vec3(0, sim.ActiveAirport.Runway.ElevationM + 160.0, 0);
        sim.Velocity = new Vec3(0, 5.0, -35.0);
        sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 1.0 });
        Assert.True(sim.EngineFailed);
        Assert.Equal(0.0, sim.Throttle);
    }

    [Fact]
    public void ArchipelagoRoute_HasMultipleWaypointsAndCyclesAirports()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.Challenge, AircraftId.TwinTurboprop, "archipielago_tropical", WeatherKind.Despejado, TimeOfDay.Dia, 3));
        Assert.Equal(2, sim.FlightPlan.Count);
        string first = sim.ActiveAirport.Icao;
        sim.CycleActiveAirport();
        Assert.NotEqual(first, sim.ActiveAirport.Icao);
    }

    [Fact]
    public void TacticalMission_TracksRadarAndInterceptsTargets()
    {
        var sim = new FlightSession(new FlightLaunchConfig(
            FlightMode.Challenge, AircraftId.TacticalFighter, "desierto_canon", WeatherKind.Despejado, TimeOfDay.Atardecer, 4));
        Assert.True(sim.IsTacticalMission);
        Assert.Equal(3, sim.TacticalTargets.Count);

        var t0 = sim.TacticalTargets[0];
        sim.Position = t0.Position - new Vec3(0, 0, -900.0);
        sim.Attitude = AttitudeFrame.FromEuler(0.0, 0.0, 0.0);
        sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.85 });

        Assert.True(t0.InLockCone);
        Assert.True(sim.TryInterceptTarget());
        Assert.Equal(1, sim.TargetsIntercepted);
    }

    [Fact]
    public void Curriculum_HasSixLessonsAndFiveChallenges()
    {
        Assert.Equal(6, FlightCurriculum.Lessons.Count);
        Assert.Equal(5, FlightCurriculum.Challenges.Count);
        Assert.Contains(FlightCurriculum.Challenges, c => c.IsTactical);
    }

    [Fact]
    public void Simulation_IsDeterministicForIdenticalSeedAndInputs()
    {
        var a = MakeFreeFlight(AircraftId.TwinTurboprop, "valle_alpino", WeatherKind.Tormenta, TimeOfDay.Noche, 777);
        var b = MakeFreeFlight(AircraftId.TwinTurboprop, "valle_alpino", WeatherKind.Tormenta, TimeOfDay.Noche, 777);
        var input = new ControlInput { SetThrottle = 0.9, Pitch = 0.15, Roll = -0.1, Yaw = 0.05 };

        for (int i = 0; i < 60 * 5; i++)
        {
            a.Step(FlightSession.FixedDt, input);
            b.Step(FlightSession.FixedDt, input);
        }

        Assert.Equal(a.Position.X, b.Position.X, 9);
        Assert.Equal(a.Position.Y, b.Position.Y, 9);
        Assert.Equal(a.Position.Z, b.Position.Z, 9);
        Assert.Equal(a.AirspeedMs, b.AirspeedMs, 9);
    }

    [Fact]
    public void IfrFlightPlanWaypoints_ArchipelagoAutoAdvancesWithin1_2Nm()
    {
        var sim = MakeFreeFlight(AircraftId.TwinTurboprop, "archipielago_tropical");
        Assert.True(sim.FlightPlanWaypoints.Count >= 5, $"Expected 3 airports + intermediate fixes, got {sim.FlightPlanWaypoints.Count}");
        // Spawning at SKAP (< 1.2 nm from departure wp 0) automatically advances active fix to wp 1 (CORAL-W)
        Assert.Equal(1, sim.ActiveWaypointIndex);

        var fix1 = sim.FlightPlanWaypoints[1];
        sim.Position = fix1.Position + new Vec3(500.0, 200.0, 0.0); // ~0.27 nm (< 1.2 nm)
        sim.UpdateNavigation();
        Assert.Equal(2, sim.ActiveWaypointIndex);

        var wp2 = sim.FlightPlanWaypoints[2];
        sim.Position = wp2.Position + new Vec3(0.0, 150.0, 1800.0); // ~0.97 nm (< 1.2 nm)
        sim.UpdateNavigation();
        Assert.Equal(3, sim.ActiveWaypointIndex);
    }

    [Fact]
    public void AmbientAiTraffic_SpawnsAndMovesAlongHoldingPattern()
    {
        var sim = MakeFreeFlight(AircraftId.Cessna172, "bahia_calma");
        Assert.InRange(sim.AmbientTraffic.Count, 2, 3);

        var initialPositions = sim.AmbientTraffic.Select(t => t.Position).ToList();
        for (int i = 0; i < 60 * 5; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.2 });
        }

        for (int i = 0; i < sim.AmbientTraffic.Count; i++)
        {
            double moved = Vec3.HorizontalDistance(initialPositions[i], sim.AmbientTraffic[i].Position);
            Assert.True(moved > 50.0, $"Ambient traffic {sim.AmbientTraffic[i].Callsign} only moved {moved:0.0} m in 5s.");
        }
    }

    [Fact]
    public void LandingReplayBuffer_RecordsWrapsAt120SamplesAndFreezesPhysics()
    {
        var sim = MakeFreeFlight(AircraftId.Cessna172, "bahia_calma");
        for (int i = 0; i < 60 * 15; i++) // 15 seconds -> should wrap at 120 samples (12 s)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 0.7 });
        }

        Assert.Equal(FlightSession.MaxReplaySamples, sim.ReplaySampleCount);
        var samples = sim.ReplaySamples;
        Assert.Equal(120, samples.Count);
        Assert.True(samples[^1].Time > samples[0].Time);
        Assert.True(samples[^1].Time - samples[0].Time <= 12.2);

        // Toggle replay freezes physics time/position
        Assert.True(sim.ToggleReplay());
        double frozenTime = sim.ElapsedTimeSec;
        var frozenPos = sim.Position;
        for (int i = 0; i < 30; i++)
        {
            sim.Step(FlightSession.FixedDt, new ControlInput { SetThrottle = 1.0, Pitch = 1.0 });
        }
        Assert.Equal(frozenTime, sim.ElapsedTimeSec, 9);
        Assert.Equal(frozenPos, sim.Position);
        Assert.True(sim.ReplayIndex > 0);
        Assert.False(sim.ToggleReplay());
    }
}
