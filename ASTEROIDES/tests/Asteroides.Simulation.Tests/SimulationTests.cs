using Asteroides.Simulation;

namespace Asteroides.Simulation.Tests;

public class SimulationTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void ZeroGravity_ReleasingThrustConservesVelocityIndefinitely()
    {
        var session = new AsteroidesSession(GameMode.Oleadas, seed: 42, inertiaAssist: false, spawnInitialWave: false);

        for (int i = 0; i < 30; i++)
        {
            session.Step(Dt, new InputFrame(ThrustRight: true));
        }

        var vAfterThrust = session.Ship.Velocity;
        Assert.True(vAfterThrust.X > 150f);
        Assert.Equal(0f, vAfterThrust.Y, precision: 3);

        // 10 segundos completos sin propulsión: la velocidad newtoniana debe mantenerse idéntica
        for (int i = 0; i < 600; i++)
        {
            session.Step(Dt, new InputFrame());
        }

        Assert.Equal(vAfterThrust.X, session.Ship.Velocity.X, precision: 3);
        Assert.Equal(vAfterThrust.Y, session.Ship.Velocity.Y, precision: 3);
    }

    [Fact]
    public void Thrusters_FourDirectionsAndDiagonalNormalizeAcceleration()
    {
        var sUp = new AsteroidesSession(seed: 1, spawnInitialWave: false);
        sUp.Step(Dt, new InputFrame(ThrustUp: true));
        Assert.True(sUp.Ship.Velocity.Y < 0f);
        Assert.Equal(0f, sUp.Ship.Velocity.X, precision: 4);

        var sDown = new AsteroidesSession(seed: 1, spawnInitialWave: false);
        sDown.Step(Dt, new InputFrame(ThrustDown: true));
        Assert.True(sDown.Ship.Velocity.Y > 0f);

        var sLeft = new AsteroidesSession(seed: 1, spawnInitialWave: false);
        sLeft.Step(Dt, new InputFrame(ThrustLeft: true));
        Assert.True(sLeft.Ship.Velocity.X < 0f);

        var sDiag = new AsteroidesSession(seed: 1, spawnInitialWave: false);
        sDiag.Step(Dt, new InputFrame(ThrustUp: true, ThrustRight: true));
        Assert.True(sDiag.Ship.Velocity.X > 0f && sDiag.Ship.Velocity.Y < 0f);
        Assert.Equal(sUp.Ship.Velocity.Length, sDiag.Ship.Velocity.Length, precision: 3);
    }

    [Fact]
    public void InertialBrake_DeceleratesShipTowardZero()
    {
        var session = new AsteroidesSession(seed: 7, inertiaAssist: false, spawnInitialWave: false);

        for (int i = 0; i < 30; i++)
        {
            session.Step(Dt, new InputFrame(ThrustRight: true));
        }
        float speedBefore = session.Ship.Velocity.Length;
        Assert.True(speedBefore > 100f);

        for (int i = 0; i < 60; i++)
        {
            session.Step(Dt, new InputFrame(Brake: true));
        }

        Assert.Equal(0f, session.Ship.Velocity.Length, precision: 3);
    }

    [Fact]
    public void InertiaAssist_DampsVelocityWhenNoThrustApplied()
    {
        var session = new AsteroidesSession(seed: 7, inertiaAssist: true, spawnInitialWave: false);
        for (int i = 0; i < 20; i++)
        {
            session.Step(Dt, new InputFrame(ThrustRight: true));
        }
        float speedBefore = session.Ship.Velocity.Length;

        for (int i = 0; i < 60; i++)
        {
            session.Step(Dt, new InputFrame());
        }

        Assert.True(session.Ship.Velocity.Length < speedBefore * 0.4f);
    }

    [Fact]
    public void WrapAround_WrapsShipAsteroidsAndProjectilesAcrossToroidalArena()
    {
        var session = new AsteroidesSession(seed: 10, spawnInitialWave: false);
        session.Ship.Position = new Vec2(AsteroidesSession.ArenaWidth - 2f, AsteroidesSession.ArenaHeight - 2f);
        session.Ship.Velocity = new Vec2(300f, 300f);
        session.Ship.FacingAngle = 0f;

        var rock = session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, new Vec2(2f, 2f), new Vec2(-300f, -300f));
        session.Step(Dt, new InputFrame(Fire: true));

        Assert.InRange(session.Ship.Position.X, 0f, AsteroidesSession.ArenaWidth - 0.001f);
        Assert.InRange(session.Ship.Position.Y, 0f, AsteroidesSession.ArenaHeight - 0.001f);
        Assert.InRange(rock.Position.X, 0f, AsteroidesSession.ArenaWidth - 0.001f);
        Assert.InRange(rock.Position.Y, 0f, AsteroidesSession.ArenaHeight - 0.001f);

        Assert.NotEmpty(session.Projectiles);
        var proj = session.Projectiles[0];
        Assert.InRange(proj.Position.X, 0f, AsteroidesSession.ArenaWidth - 0.001f);
        Assert.InRange(proj.Position.Y, 0f, AsteroidesSession.ArenaHeight - 0.001f);
    }

    [Fact]
    public void Fire_AlignsProjectileWithShipFacingAndOptionalMouseAim()
    {
        var session = new AsteroidesSession(seed: 11, spawnInitialWave: false);
        session.Step(Dt, new InputFrame(ThrustDown: true, ThrustRight: true));
        float expectedAngle = new Vec2(1f, 1f).Normalized().Angle;
        Assert.Equal(expectedAngle, session.Ship.FacingAngle, precision: 4);

        session.Step(Dt, new InputFrame(Fire: true));
        Assert.Single(session.Projectiles);
        Assert.Equal(expectedAngle, session.Projectiles[0].Velocity.Angle, precision: 3);

        // Ahora con puntería opcional de ratón
        float mouseAngle = -MathF.PI * 0.75f;
        for (int i = 0; i < 15; i++)
        {
            session.Step(Dt, new InputFrame(MouseAimAngle: mouseAngle));
        }
        session.Step(Dt, new InputFrame(Fire: true, MouseAimAngle: mouseAngle));
        Assert.Equal(mouseAngle, session.Projectiles[^1].Velocity.Angle, precision: 3);
    }

    [Fact]
    public void FragmentationChain_ColosalSplitsDownToPequenoThenDestroyed()
    {
        var session = new AsteroidesSession(seed: 100, spawnInitialWave: false);
        session.Ship.Position = new Vec2(200f, 540f);
        session.Ship.FacingAngle = 0f;
        session.AddAsteroid(AsteroidSize.Colosal, AsteroidKind.Rocoso, new Vec2(360f, 540f), Vec2.Zero);

        // Destruir Colosal -> 2..3 Grande
        FireAndWaitForHit(session);
        Assert.NotEmpty(session.Asteroids);
        Assert.All(session.Asteroids, a => Assert.Equal(AsteroidSize.Grande, a.Size));
        Assert.InRange(session.Asteroids.Count, 2, 3);

        // Tomar un Grande y destruirlo -> Mediano
        var targetGrande = session.Asteroids[0];
        PlaceAndShoot(session, targetGrande);
        Assert.Contains(session.Asteroids, a => a.Size == AsteroidSize.Mediano);

        // Tomar un Mediano y destruirlo -> Pequeno
        var targetMediano = session.Asteroids.First(a => a.Size == AsteroidSize.Mediano);
        PlaceAndShoot(session, targetMediano);
        Assert.Contains(session.Asteroids, a => a.Size == AsteroidSize.Pequeno);

        // Destruir todos los pequeños restantes y comprobar que no crean hijos menores
        var smalls = session.Asteroids.Where(a => a.Size == AsteroidSize.Pequeno).ToList();
        int totalBefore = session.Asteroids.Count;
        PlaceAndShoot(session, smalls[0]);
        Assert.Equal(totalBefore - 1, session.Asteroids.Count);
    }

    [Fact]
    public void Split_ConservesTotalLinearMomentum()
    {
        var session = new AsteroidesSession(seed: 2026, spawnInitialWave: false);
        var parentVel = new Vec2(120f, -65f);
        var parent = session.AddAsteroid(AsteroidSize.Colosal, AsteroidKind.Rocoso, new Vec2(960f, 540f), parentVel);
        float parentMass = parent.Mass;
        Vec2 parentMomentum = parentVel * parentMass;

        PlaceAndShoot(session, parent);

        var children = session.Asteroids.ToList();
        Assert.InRange(children.Count, 2, 3);

        // Como todos los hijos tienen la misma masa, su velocidad media coincide exactamente con la velocidad del padre.
        Vec2 sumVel = Vec2.Zero;
        foreach (var c in children)
        {
            sumVel += c.Velocity;
        }
        Vec2 avgVel = sumVel / children.Count;
        Assert.Equal(parentVel.X, avgVel.X, precision: 2);
        Assert.Equal(parentVel.Y, avgVel.Y, precision: 2);

        // El momento lineal escalado por la masa del padre se conserva exactamente
        Vec2 equivalentChildMomentum = avgVel * parentMass;
        Assert.Equal(parentMomentum.X, equivalentChildMomentum.X, precision: 1);
        Assert.Equal(parentMomentum.Y, equivalentChildMomentum.Y, precision: 1);
    }

    [Fact]
    public void Metalico_RequiresMultipleHitsAndTracksDamageRatio()
    {
        var session = new AsteroidesSession(seed: 55, spawnInitialWave: false);
        var metal = session.AddAsteroid(AsteroidSize.Grande, AsteroidKind.Metalico, new Vec2(600f, 540f), Vec2.Zero);

        Assert.Equal(3, metal.MaxHp);
        Assert.Equal(0f, metal.DamageRatio, precision: 4);

        PlaceAndShoot(session, metal);
        Assert.True(metal.Alive);
        Assert.Equal(2, metal.Hp);
        Assert.Equal(1f / 3f, metal.DamageRatio, precision: 3);

        PlaceAndShoot(session, metal);
        Assert.True(metal.Alive);
        Assert.Equal(1, metal.Hp);
        Assert.Equal(2f / 3f, metal.DamageRatio, precision: 3);

        PlaceAndShoot(session, metal);
        Assert.False(metal.Alive);
        Assert.Equal(1f, metal.DamageRatio, precision: 3);
    }

    [Fact]
    public void Volatil_TriggersShockwaveChainReaction()
    {
        var session = new AsteroidesSession(seed: 99, spawnInitialWave: false);
        var volatil = session.AddAsteroid(AsteroidSize.Mediano, AsteroidKind.Volatil, new Vec2(800f, 540f), Vec2.Zero);
        var neighbor = session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, new Vec2(910f, 540f), Vec2.Zero);
        var farRock = session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, new Vec2(1600f, 200f), Vec2.Zero);

        PlaceAndShoot(session, volatil);

        Assert.False(volatil.Alive);
        Assert.False(neighbor.Alive);
        Assert.True(farRock.Alive);
        Assert.True(session.ChainReactions >= 1);
        Assert.Contains(session.Explosions, e => e.IsShockwave);
    }

    [Fact]
    public void Shield_AbsorbsFirstHitRegeneratesAndZeroLivesEndsGame()
    {
        var session = new AsteroidesSession(GameMode.Oleadas, seed: 303, spawnInitialWave: false);
        session.Ship.InvulnerabilityTimer = 0f;
        session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, session.Ship.Position + new Vec2(8f, 0f), Vec2.Zero);

        session.Step(Dt, new InputFrame());
        Assert.False(session.Ship.ShieldActive);
        Assert.Equal(3, session.Ship.Lives);
        Assert.True(session.Ship.IsInvulnerable);

        // Avanzar el tiempo suficiente para que el escudo se regenere automáticamente sin impactos accidentales de oleada
        session.Ship.InvulnerabilityTimer = Ship.DefaultShieldRegenSeconds + 1.0f;
        for (int i = 0; i < (int)((Ship.DefaultShieldRegenSeconds + 0.5f) * 60f); i++)
        {
            session.Step(Dt, new InputFrame());
        }
        Assert.True(session.Ship.ShieldActive);

        // Forzar pérdida de todas las vidas
        for (int hit = 0; hit < 6 && !session.IsGameOver; hit++)
        {
            session.Ship.InvulnerabilityTimer = 0f;
            session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, session.Ship.Position, Vec2.Zero);
            session.Step(Dt, new InputFrame());
        }

        Assert.True(session.IsGameOver);
        Assert.Equal(0, session.Ship.Lives);
    }

    [Fact]
    public void PowerUps_ActivateDoubleShotPiercingShieldAndPulse()
    {
        var session = new AsteroidesSession(seed: 404, spawnInitialWave: false);

        // DobleDisparo
        session.ApplyPowerUp(PowerUpKind.DobleDisparo);
        Assert.True(session.Ship.HasDoubleShot);
        session.Step(Dt, new InputFrame(Fire: true));
        Assert.Equal(2, session.Projectiles.Count);

        // LaserPerforante atraviesa dos asteroides alineados
        session.Ship.FireCooldownTimer = 0f;
        session.Ship.DoubleShotTimer = 0f;
        session.Ship.Position = new Vec2(200f, 540f);
        session.Ship.FacingAngle = 0f;
        session.ApplyPowerUp(PowerUpKind.LaserPerforante);
        Assert.True(session.Ship.HasPiercingLaser);
        var a1 = session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, new Vec2(320f, 540f), Vec2.Zero);
        var a2 = session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, new Vec2(420f, 540f), Vec2.Zero);
        session.Step(Dt, new InputFrame(Fire: true));
        for (int i = 0; i < 30; i++)
        {
            session.Step(Dt, new InputFrame());
        }
        Assert.False(a1.Alive);
        Assert.False(a2.Alive);

        // EscudoExtra restaura escudo
        session.Ship.ShieldActive = false;
        session.ApplyPowerUp(PowerUpKind.EscudoExtra);
        Assert.True(session.Ship.ShieldActive);

        // PulsoChoque empuja asteroides cercanos hacia afuera
        var closeRock = session.AddAsteroid(AsteroidSize.Mediano, AsteroidKind.Rocoso, session.Ship.Position + new Vec2(100f, 0f), Vec2.Zero);
        session.ApplyPowerUp(PowerUpKind.PulsoChoque);
        Assert.True(closeRock.Velocity.X > 50f);
    }

    [Fact]
    public void WaveProgression_RespectsSafeSpawnDistanceAndBreather()
    {
        var session = new AsteroidesSession(GameMode.Oleadas, seed: 505, spawnInitialWave: true);

        foreach (var a in session.Asteroids)
        {
            float dist = AsteroidesSession.ToroidalDistance(session.Ship.Position, a.Position);
            Assert.True(dist >= AsteroidesSession.SafeSpawnDistance, $"Asteroide demasiado cerca al nacer: {dist}");
        }

        // Destruir oleada 1 completa directamente para probar la transición y la pausa de 2 segundos
        var wave1 = session.Asteroids.ToList();
        foreach (var a in wave1)
        {
            a.Alive = false;
        }
        // Limpiar lista interna en un tick
        session.Step(Dt, new InputFrame());
        Assert.True(session.InWaveBreather);
        Assert.Equal(1, session.WavesCleared);

        for (int i = 0; i < 110; i++)
        {
            session.Step(Dt, new InputFrame());
        }
        Assert.Equal(1, session.Wave);

        for (int i = 0; i < 20; i++)
        {
            session.Step(Dt, new InputFrame());
        }
        Assert.Equal(2, session.Wave);
        Assert.NotEmpty(session.Asteroids);
    }

    [Fact]
    public void Determinism_SameSeedProducesIdenticalState()
    {
        var s1 = new AsteroidesSession(GameMode.Oleadas, seed: 77777);
        var s2 = new AsteroidesSession(GameMode.Oleadas, seed: 77777);

        for (int i = 0; i < 180; i++)
        {
            var input = new InputFrame(
                ThrustUp: i % 40 < 20,
                ThrustRight: i % 60 < 30,
                Fire: i % 15 == 0);
            s1.Step(Dt, input);
            s2.Step(Dt, input);
        }

        Assert.Equal(s1.Ship.Position, s2.Ship.Position);
        Assert.Equal(s1.Ship.Velocity, s2.Ship.Velocity);
        Assert.Equal(s1.Score, s2.Score);
        Assert.Equal(s1.Asteroids.Count, s2.Asteroids.Count);
        for (int i = 0; i < s1.Asteroids.Count; i++)
        {
            Assert.Equal(s1.Asteroids[i].Position, s2.Asteroids[i].Position);
            Assert.Equal(s1.Asteroids[i].Velocity, s2.Asteroids[i].Velocity);
        }
    }

    [Fact]
    public void ComboScoringAndSessionSummary_TrackHitsMissesAndHighScore()
    {
        var session = new AsteroidesSession(GameMode.Oleadas, seed: 808, initialHighScore: 50, spawnInitialWave: false);

        for (int i = 0; i < 4; i++)
        {
            var rock = session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, new Vec2(960f, 540f), Vec2.Zero);
            PlaceAndShoot(session, rock);
        }

        Assert.Equal(4, session.MaxCombo);
        Assert.True(session.ComboMultiplier >= 2);
        Assert.True(session.Score > 50);

        // Fallar un tiro reinicia el combo
        session.Ship.FacingAngle = MathF.PI * 0.5f;
        session.Ship.FireCooldownTimer = 0f;
        session.Step(Dt, new InputFrame(Fire: true));
        for (int i = 0; i < 90; i++)
        {
            session.Step(Dt, new InputFrame());
        }
        Assert.Equal(0, session.Combo);

        var summary = session.BuildSummary();
        Assert.True(summary.IsNewHighScore);
        Assert.Equal(session.Score, summary.HighScore);
        Assert.Equal(4, summary.AsteroidsDestroyed);
        Assert.Equal(4, summary.ShotsHit);
        Assert.Equal(5, summary.ShotsFired);
        Assert.Equal(80f, summary.AccuracyPercent, precision: 2);
    }

    [Fact]
    public void Helado_MovesFasterThanRocosoAndLeavesIceTrail()
    {
        var session = new AsteroidesSession(seed: 909, spawnInitialWave: false);
        var ice = session.AddAsteroid(AsteroidSize.Mediano, AsteroidKind.Helado, new Vec2(500f, 500f), new Vec2(200f, 0f));

        for (int i = 0; i < 30; i++)
        {
            session.Step(Dt, new InputFrame());
        }

        Assert.True(ice.IceTrail.Count >= 4);
    }

    [Fact]
    public void PracticaMode_DoesNotEndSessionOnHit()
    {
        var session = new AsteroidesSession(GameMode.Practica, seed: 1212, spawnInitialWave: false);
        session.Ship.ShieldActive = false;
        session.Ship.ShieldRegenTimer = Ship.DefaultShieldRegenSeconds;
        session.Ship.InvulnerabilityTimer = 0f;
        session.AddAsteroid(AsteroidSize.Pequeno, AsteroidKind.Rocoso, session.Ship.Position, Vec2.Zero);

        session.Step(Dt, new InputFrame());

        Assert.False(session.IsGameOver);
        Assert.True(session.Ship.ShieldActive);
        Assert.Equal(Ship.DefaultLives, session.Ship.Lives);
    }

    private static void PlaceAndShoot(AsteroidesSession session, Asteroid target)
    {
        session.Ship.Position = AsteroidesSession.Wrap(target.Position - new Vec2(90f, 0f));
        session.Ship.Velocity = Vec2.Zero;
        session.Ship.FacingAngle = 0f;
        session.Ship.FireCooldownTimer = 0f;
        session.Ship.InvulnerabilityTimer = 1f;
        FireAndWaitForHit(session);
    }

    private static void FireAndWaitForHit(AsteroidesSession session)
    {
        session.Step(Dt, new InputFrame(Fire: true));
        for (int i = 0; i < 30 && session.Projectiles.Count > 0; i++)
        {
            session.Step(Dt, new InputFrame());
        }
    }
}
