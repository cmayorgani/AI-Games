using Paratrooper.Simulation;

namespace Paratrooper.Simulation.Tests;

public sealed class ParatrooperSimulationTests
{
    private const double Dt = 1.0 / 120.0;

    private static void StepFor(ParatrooperSession session, double seconds, ParatrooperInput input = default)
    {
        int steps = (int)Math.Ceiling(seconds / Dt);
        for (int i = 0; i < steps; i++)
        {
            session.Step(Dt, input);
        }
    }

    [Fact]
    public void BarrelAngle_ClampsToMinus80AndPlus80Degrees()
    {
        var session = new ParatrooperSession();
        session.Step(Dt, new ParatrooperInput(AimDeltaDegrees: -250.0, DirectAimDegrees: null, FirePressed: false));
        Assert.Equal(-80.0, session.BarrelAngleDegrees, 3);

        session.Step(Dt, new ParatrooperInput(AimDeltaDegrees: 400.0, DirectAimDegrees: null, FirePressed: false));
        Assert.Equal(80.0, session.BarrelAngleDegrees, 3);

        session.Step(Dt, new ParatrooperInput(AimDeltaDegrees: 0.0, DirectAimDegrees: -120.0, FirePressed: false));
        Assert.Equal(-80.0, session.BarrelAngleDegrees, 3);

        session.Step(Dt, new ParatrooperInput(AimDeltaDegrees: 0.0, DirectAimDegrees: 145.0, FirePressed: false));
        Assert.Equal(80.0, session.BarrelAngleDegrees, 3);
    }

    [Fact]
    public void Clasico1982_StartsWithOneLife_AndCostsOnePointPerShot()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 10 });
        session.DebugClearAll();
        session.DebugSetScore(10);

        Assert.Equal(1, session.Lives);
        session.Step(Dt, new ParatrooperInput(0, 0, FirePressed: true));
        Assert.Equal(9, session.Score);

        session.DebugSetFireCooldown(0.0);
        session.Step(Dt, new ParatrooperInput(0, 0, FirePressed: true));
        Assert.Equal(8, session.Score);
    }

    [Fact]
    public void Clasico1982_ShotCostFloorsScoreAtZero()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 11 });
        session.DebugClearAll();
        session.DebugSetScore(0);

        session.Step(Dt, new ParatrooperInput(0, 0, FirePressed: true));
        Assert.Equal(0, session.Score);
    }

    [Fact]
    public void TacticoModerno_StartsWithThreeLives_AndNoShotPenalty()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 12 });
        session.DebugClearAll();
        session.DebugSetScore(10);

        Assert.Equal(3, session.Lives);
        session.Step(Dt, new ParatrooperInput(0, 0, FirePressed: true));
        Assert.Equal(10, session.Score);
    }

    [Fact]
    public void ShootingHelicopter_DestroysItAndAwardsTenPoints()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 20 });
        session.DebugClearAll();
        session.DebugAddHelicopter(new Vec2(480.0, 220.0));
        session.DebugAddBullet(new Vec2(480.0, 232.0), new Vec2(0.0, -620.0));

        StepFor(session, 0.08);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Empty(snap.Helicopters);
        Assert.Equal(10, snap.Score);
        Assert.Contains(ParatrooperAudioEvent.HelicopterDestroyed, snap.AudioEvents);
    }

    [Fact]
    public void ShootingParatrooperBody_RemovesUnitAndAwardsFivePoints()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 21 });
        session.DebugClearAll();
        session.DebugAddParatrooper(new Vec2(320.0, 300.0), hasParachute: true);
        session.DebugAddBullet(new Vec2(320.0, 306.0), new Vec2(0.0, -620.0));

        StepFor(session, 0.05);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Empty(snap.Paratroopers);
        Assert.Equal(5, snap.Score);
    }

    [Fact]
    public void ShootingParachuteCanopy_CutsChuteWithoutImmediateDestruction()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 22 });
        session.DebugClearAll();
        session.DebugAddParatrooper(new Vec2(320.0, 280.0), hasParachute: true);
        // Canopy center is at (320, 256)
        session.DebugAddBullet(new Vec2(320.0, 256.0), new Vec2(0.0, -620.0));

        session.Step(Dt, default);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Single(snap.Paratroopers);
        Assert.False(snap.Paratroopers[0].HasParachute);
        Assert.True(snap.Paratroopers[0].IsFallingFast);
        Assert.Contains(ParatrooperAudioEvent.ChuteCut, snap.AudioEvents);
    }

    [Fact]
    public void CutParatrooper_FallingAtLeast65Units_IsFatalAndAwardsFivePoints()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 23 });
        session.DebugClearAll();
        // GroundY is 556; fallStartY = 400 -> distance = 156 >= 65
        session.DebugAddParatrooper(new Vec2(300.0, 400.0), hasParachute: false, fallStartY: 400.0);

        StepFor(session, 1.1);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Empty(snap.Paratroopers);
        Assert.Empty(snap.LeftLanded);
        Assert.Equal(5, snap.Score);
        Assert.Contains(ParatrooperAudioEvent.FallImpact, snap.AudioEvents);
    }

    [Fact]
    public void CutParatrooper_ShortFallBelow65Units_LandsAlive()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 24 });
        session.DebugClearAll();
        // GroundY is 556; fallStartY = 515 -> distance = 41 < 65
        session.DebugAddParatrooper(new Vec2(300.0, 515.0), hasParachute: false, fallStartY: 515.0);

        StepFor(session, 0.6);
        Assert.Equal(1, session.LeftLandedCount);
        Assert.Equal(0, session.Score);
    }

    [Fact]
    public void FallingParatrooper_CrushesAlreadyLandedSoldierAndAwardsBonus()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 25 });
        session.DebugClearAll();
        session.DebugAddLanded(TurretSide.Left);
        ParatrooperSnapshot before = session.GetSnapshot();
        double landedX = before.LeftLanded[0].X;

        session.DebugAddParatrooper(new Vec2(landedX, 340.0), hasParachute: false, fallStartY: 340.0);
        StepFor(session, 1.2);

        ParatrooperSnapshot after = session.GetSnapshot();
        Assert.Empty(after.LeftLanded);
        Assert.Empty(after.Paratroopers);
        Assert.Equal(5, after.Score);
        Assert.Contains(ParatrooperAudioEvent.LandedCrushed, after.AudioEvents);
    }

    [Fact]
    public void FourLandedOnLeft_Clasico1982_FormsPyramidAndEndsGame()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 30 });
        session.DebugClearAll();

        for (int i = 0; i < 4; i++)
        {
            session.DebugAddLanded(TurretSide.Left);
        }

        Assert.Equal(PyramidPhase.Climbing, session.PyramidState);
        Assert.Equal(TurretSide.Left, session.PyramidSide);

        StepFor(session, ParatrooperSession.PyramidDurationSeconds + 0.1);
        Assert.Equal(GamePhase.GameOver, session.Phase);
        Assert.Equal(0, session.Lives);
    }

    [Fact]
    public void FourLandedOnRight_Clasico1982_FormsPyramidAndEndsGame()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 31 });
        session.DebugClearAll();

        for (int i = 0; i < 4; i++)
        {
            session.DebugAddLanded(TurretSide.Right);
        }

        Assert.Equal(PyramidPhase.Climbing, session.PyramidState);
        Assert.Equal(TurretSide.Right, session.PyramidSide);

        StepFor(session, ParatrooperSession.PyramidDurationSeconds + 0.1);
        Assert.Equal(GamePhase.GameOver, session.Phase);
        Assert.Equal(0, session.Lives);
    }

    [Fact]
    public void FourLanded_TacticoModerno_CostsOneLifeAndClearsThatSide()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 32 });
        session.DebugClearAll();
        session.DebugAddLanded(TurretSide.Left);
        for (int i = 0; i < 4; i++)
        {
            session.DebugAddLanded(TurretSide.Right);
        }

        StepFor(session, ParatrooperSession.PyramidDurationSeconds + 0.1);
        Assert.Equal(GamePhase.Playing, session.Phase);
        Assert.Equal(2, session.Lives);
        Assert.Equal(0, session.RightLandedCount);
        Assert.Equal(1, session.LeftLandedCount);
        Assert.Equal(PyramidPhase.None, session.PyramidState);
    }

    [Fact]
    public void JetBomber_DropsBombDirectedTowardTurret()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 40 });
        session.DebugClearAll();
        session.DebugAddJet(new Vec2(200.0, 90.0), speedX: 250.0, dropX: 220.0);

        StepFor(session, 0.2);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Single(snap.Bombs);

        BombProjectile bomb = snap.Bombs[0];
        Vec2 toTurret = (ParatrooperSession.TurretPivot - bomb.Position).Normalized();
        Vec2 velDir = bomb.Velocity.Normalized();
        double dot = (toTurret.X * velDir.X) + (toTurret.Y * velDir.Y);
        Assert.True(dot > 0.99, $"Expected bomb aimed at turret, dot={dot}");
    }

    [Fact]
    public void ShootingJetBomber_AwardsThirtyPoints()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 41 });
        session.DebugClearAll();
        session.DebugAddJet(new Vec2(480.0, 100.0), speedX: 0.0, dropX: 900.0, hasDropped: true);
        session.DebugAddBullet(new Vec2(480.0, 108.0), new Vec2(0.0, -620.0));

        StepFor(session, 0.05);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Empty(snap.Jets);
        Assert.Equal(30, snap.Score);
        Assert.Contains(ParatrooperAudioEvent.JetDestroyed, snap.AudioEvents);
    }

    [Fact]
    public void InterceptingBombInAir_RemovesBombAndAwardsFifteenPoints()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 42 });
        session.DebugClearAll();
        session.DebugAddBomb(new Vec2(480.0, 300.0), new Vec2(0.0, 180.0));
        session.DebugAddBullet(new Vec2(480.0, 312.0), new Vec2(0.0, -620.0));

        StepFor(session, 0.06);
        ParatrooperSnapshot snap = session.GetSnapshot();
        Assert.Empty(snap.Bombs);
        Assert.Equal(15, snap.Score);
        Assert.Contains(ParatrooperAudioEvent.BombIntercepted, snap.AudioEvents);
    }

    [Fact]
    public void BombHittingTurret_Clasico1982_TriggersGameOver()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 43 });
        session.DebugClearAll();
        session.DebugAddBomb(new Vec2(480.0, 500.0), new Vec2(0.0, 200.0));

        StepFor(session, 0.35);
        Assert.Equal(GamePhase.GameOver, session.Phase);
        Assert.Equal(0, session.Lives);
    }

    [Fact]
    public void BombHittingTurret_TacticoModerno_ReducesLives()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 44 });
        session.DebugClearAll();
        session.DebugAddBomb(new Vec2(480.0, 500.0), new Vec2(0.0, 200.0));

        StepFor(session, 0.35);
        Assert.Equal(GamePhase.Playing, session.Phase);
        Assert.Equal(2, session.Lives);
    }

    [Fact]
    public void ShieldPowerUp_AbsorbsBombImpactWithoutLosingLife()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 50 });
        session.DebugClearAll();
        session.DebugAddPowerUp(PowerUpType.Escudo, new Vec2(360.0, 260.0));
        session.DebugAddBullet(new Vec2(360.0, 266.0), new Vec2(0.0, -620.0));
        session.Step(Dt, default);

        Assert.True(session.HasShield);
        int livesBefore = session.Lives;

        session.DebugAddBomb(new Vec2(480.0, 500.0), new Vec2(0.0, 200.0));
        StepFor(session, 0.35);

        Assert.False(session.HasShield);
        Assert.Equal(livesBefore, session.Lives);
        Assert.Equal(GamePhase.Playing, session.Phase);
    }

    [Fact]
    public void FlakPowerUp_ExplodesInAreaEliminatingNearbyTargets()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 51 });
        session.DebugClearAll();
        session.DebugAddPowerUp(PowerUpType.Flak, new Vec2(480.0, 260.0));
        session.DebugAddBullet(new Vec2(480.0, 266.0), new Vec2(0.0, -620.0));
        session.Step(Dt, default);

        Assert.True(session.FlakRemaining > 0.0);

        session.DebugAddParatrooper(new Vec2(480.0, 220.0));
        session.DebugAddParatrooper(new Vec2(515.0, 220.0)); // inside 72u blast radius
        session.DebugAddBullet(new Vec2(480.0, 226.0), new Vec2(0.0, -620.0), isFlak: true);

        session.Step(Dt, default);
        Assert.Empty(session.GetSnapshot().Paratroopers);
    }

    [Fact]
    public void DoubleCannonPowerUp_FiresTwoParallelBullets()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 52 });
        session.DebugClearAll();
        session.DebugAddPowerUp(PowerUpType.DobleCanon, new Vec2(480.0, 260.0));
        session.DebugAddBullet(new Vec2(480.0, 266.0), new Vec2(0.0, -620.0));
        session.Step(Dt, default);
        Assert.True(session.DoubleCannonRemaining > 0.0);

        session.DebugClearAll();
        session.DebugSetFireCooldown(0.0);
        session.Step(Dt, new ParatrooperInput(0, 0, FirePressed: true));

        Assert.Equal(2, session.GetSnapshot().Bullets.Count);
    }

    [Fact]
    public void WaveProgression_AdvancesAndCyclesSky()
    {
        Assert.Equal(SkyCycle.Dia, ParatrooperSession.GetSkyForWave(1));
        Assert.Equal(SkyCycle.Atardecer, ParatrooperSession.GetSkyForWave(2));
        Assert.Equal(SkyCycle.NocheRadar, ParatrooperSession.GetSkyForWave(3));
        Assert.Equal(SkyCycle.Dia, ParatrooperSession.GetSkyForWave(4));

        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 60 });
        session.DebugClearAll();
        int target = ParatrooperSession.GetWaveTarget(1);

        for (int i = 0; i < target; i++)
        {
            double x = 200.0 + (i * 15.0);
            session.DebugAddParatrooper(new Vec2(x, 260.0));
            session.DebugAddBullet(new Vec2(x, 266.0), new Vec2(0.0, -620.0));
        }

        session.Step(Dt, default);
        Assert.Equal(2, session.Wave);
        Assert.Equal(SkyCycle.Atardecer, session.CurrentSky);
    }

    [Fact]
    public void SameSeedAndInputs_ProduceDeterministicSnapshots()
    {
        var s1 = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 777 });
        var s2 = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.TacticoModerno, Seed = 777 });

        for (int i = 0; i < 600; i++)
        {
            bool fire = (i % 30) == 0;
            double aim = Math.Sin(i * 0.03) * 55.0;
            var input = new ParatrooperInput(0, aim, fire);
            s1.Step(Dt, input);
            s2.Step(Dt, input);
        }

        ParatrooperSnapshot snap1 = s1.GetSnapshot();
        ParatrooperSnapshot snap2 = s2.GetSnapshot();
        Assert.Equal(snap1.Score, snap2.Score);
        Assert.Equal(snap1.Wave, snap2.Wave);
        Assert.Equal(snap1.Helicopters.Count, snap2.Helicopters.Count);
        Assert.Equal(snap1.Paratroopers.Count, snap2.Paratroopers.Count);
        Assert.Equal(snap1.BarrelAngleDegrees, snap2.BarrelAngleDegrees, 6);
    }

    [Fact]
    public void Summary_RecordsAccurateStatsAndEndReason()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 88 });
        session.DebugClearAll();
        session.DebugAddHelicopter(new Vec2(480.0, 220.0));
        session.DebugAddBullet(new Vec2(480.0, 232.0), new Vec2(0.0, -620.0));
        StepFor(session, 0.08);

        session.DebugAddBomb(new Vec2(480.0, 500.0), new Vec2(0.0, 200.0));
        StepFor(session, 0.35);

        ParatrooperSummary summary = session.GetSummary();
        Assert.Equal(ParatrooperMode.Clasico1982, summary.Mode);
        Assert.Equal(1, summary.HelicoptersDestroyed);
        Assert.Equal(10, summary.FinalScore);
        Assert.False(string.IsNullOrWhiteSpace(summary.EndReason));
    }

    [Fact]
    public void LandedSoldiers_StayAtTheirExactLandingPositions_UntilFourAccumulate()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 90 });
        session.DebugClearAll();

        session.DebugAddLanded(TurretSide.Left, x: 120.0);
        session.DebugAddLanded(TurretSide.Left, x: 240.0);
        session.DebugAddLanded(TurretSide.Left, x: 350.0);

        StepFor(session, 2.0);
        ParatrooperSnapshot snap = session.GetSnapshot();

        Assert.Equal(PyramidPhase.None, snap.PyramidState);
        Assert.Equal(3, snap.LeftLanded.Count);
        Assert.Equal(120.0, snap.LeftLanded[0].X, 3);
        Assert.Equal(240.0, snap.LeftLanded[1].X, 3);
        Assert.Equal(350.0, snap.LeftLanded[2].X, 3);
    }

    [Fact]
    public void CutParachuteAboveLanded_FallsStraightAndKillsBoth_WithoutMovingOthers()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 91 });
        session.DebugClearAll();

        session.DebugAddLanded(TurretSide.Left, x: 160.0);
        session.DebugAddLanded(TurretSide.Left, x: 320.0);

        // Paracaidista cayendo exactamente encima del de 160.0
        session.DebugAddParatrooper(new Vec2(160.0, 280.0), hasParachute: true);
        // Cortar el paracaídas (centro en Y = 256)
        session.DebugAddBullet(new Vec2(160.0, 256.0), new Vec2(0.0, -620.0));

        StepFor(session, 1.5);
        ParatrooperSnapshot snap = session.GetSnapshot();

        Assert.Empty(snap.Paratroopers);
        Assert.Single(snap.LeftLanded);
        Assert.Equal(320.0, snap.LeftLanded[0].X, 3);
        Assert.Equal(5, snap.Score);
        Assert.Contains(ParatrooperAudioEvent.LandedCrushed, snap.AudioEvents);
    }

    [Fact]
    public void FourLanded_ConvergeFromLandingPositions_ThenClimbAndExplodeTurret()
    {
        var session = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 92 });
        session.DebugClearAll();

        session.DebugAddLanded(TurretSide.Left, x: 120.0);
        session.DebugAddLanded(TurretSide.Left, x: 200.0);
        session.DebugAddLanded(TurretSide.Left, x: 280.0);
        session.DebugAddLanded(TurretSide.Left, x: 360.0);

        Assert.Equal(PyramidPhase.Climbing, session.PyramidState);

        // Etapa 1: convergencia hacia la torreta (~0.8s)
        StepFor(session, 0.8);
        ParatrooperSnapshot midMarch = session.GetSnapshot();
        Assert.Equal(4, midMarch.LeftLanded.Count);
        Assert.True(midMarch.LeftLanded[^1].X > 120.0, $"Expected farthest soldier to march right, actual X={midMarch.LeftLanded[^1].X}");

        // Etapa 2: escalada en pirámide (~1.2s adicionales -> 2.0s total)
        StepFor(session, 1.2);
        ParatrooperSnapshot midClimb = session.GetSnapshot();
        Assert.True(midClimb.LeftLanded[3].Y < ParatrooperSession.GroundY - 20.0,
            $"Expected climber to rise toward turret, actual Y={midClimb.LeftLanded[3].Y}");

        // Etapa 3: explosión del cañón y GameOver en modo clásico
        StepFor(session, 0.8);
        ParatrooperSnapshot endSnap = session.GetSnapshot();
        Assert.Equal(GamePhase.GameOver, endSnap.Phase);
        Assert.Equal(0, endSnap.Lives);
        Assert.Contains(endSnap.Explosions, e => e.Kind == "base");
        Assert.Contains(ParatrooperAudioEvent.BaseDestroyed, endSnap.AudioEvents);
    }

    [Fact]
    public void JetBombs_MoveAtFairInterceptableSpeed()
    {
        var sWave2 = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 93 });
        sWave2.DebugClearAll();
        sWave2.DebugSetWave(2);
        sWave2.DebugAddJet(new Vec2(200.0, 90.0), speedX: 200.0, dropX: 210.0);
        StepFor(sWave2, 0.15);

        BombProjectile bombW2 = Assert.Single(sWave2.GetSnapshot().Bombs);
        double speedW2 = Math.Sqrt((bombW2.Velocity.X * bombW2.Velocity.X) + (bombW2.Velocity.Y * bombW2.Velocity.Y));
        Assert.Equal(ParatrooperSession.BombBaseSpeed + ParatrooperSession.BombWaveSpeedStep, speedW2, 1);

        var sWave10 = new ParatrooperSession(new ParatrooperConfig { Mode = ParatrooperMode.Clasico1982, Seed = 94 });
        sWave10.DebugClearAll();
        sWave10.DebugSetWave(10);
        sWave10.DebugAddJet(new Vec2(200.0, 90.0), speedX: 200.0, dropX: 210.0);
        StepFor(sWave10, 0.15);

        BombProjectile bombW10 = Assert.Single(sWave10.GetSnapshot().Bombs);
        double speedW10 = Math.Sqrt((bombW10.Velocity.X * bombW10.Velocity.X) + (bombW10.Velocity.Y * bombW10.Velocity.Y));
        Assert.True(speedW10 <= ParatrooperSession.BombMaxSpeed + 0.01, $"Bomb speed too fast: {speedW10}");
    }
}
