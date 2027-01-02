using Pinball.Simulation;

namespace Pinball.Simulation.Tests;

public class PinballSimulationTests
{
    private static TableDefinition DefaultTable => TableCatalog.GetById("neon-arcade");

    [Fact]
    public void HighSpeedBall_At240Hz_DoesNotTunnelThroughOuterWall()
    {
        var session = new PinballSession(DefaultTable, seed: 42);
        var ball = session.Balls[0];
        ball.InShooterLane = false;
        ball.Position = new Vec2(120, 400);
        ball.Velocity = new Vec2(-1900, 0);

        session.StepFixedTicks(120); // 0.5 s a 240 Hz

        Assert.True(ball.Active);
        Assert.True(ball.Position.X >= 20.0 + ball.Radius - 0.1, $"Bola atravesó pared izquierda: X={ball.Position.X}");
        Assert.True(ball.Position.X <= 576.0 - ball.Radius + 0.1, $"Bola atravesó pared derecha: X={ball.Position.X}");
    }

    [Fact]
    public void PlungerChargeAndRelease_LaunchesBallUpShooterLaneAndOutToPlayfield()
    {
        var session = new PinballSession(DefaultTable, seed: 100);
        var ball = session.Balls[0];
        Assert.True(ball.InShooterLane);
        double startY = ball.Position.Y;

        session.SetPlungerCharging(true);
        session.StepFixedTicks(180); // 0.75 s cargando
        Assert.True(session.PlungerCharge > 0.75);

        session.SetPlungerCharging(false);
        Assert.Equal(0.0, session.PlungerCharge);

        // Avanzar ~2 s para recorrer el carril y el arco superior
        bool exitedLane = false;
        double minY = startY;
        for (int i = 0; i < 480; i++)
        {
            session.StepFixedTicks(1);
            minY = Math.Min(minY, ball.Position.Y);
            if (!ball.InShooterLane)
            {
                exitedLane = true;
                break;
            }
        }

        Assert.True(minY < 200.0, $"La bola no subió lo suficiente: minY={minY}");
        Assert.True(exitedLane, $"La bola no salió del carril del émbolo. Pos={ball.Position}, Vel={ball.Velocity}");
    }

    [Fact]
    public void OneWayGate_BlocksBallFromReenteringShooterLane()
    {
        var table = DefaultTable;
        var gate = table.Walls.Single(w => w.OneWayNormal.HasValue);

        // Bola viniendo desde el playfield (izquierda) hacia el carril del émbolo (derecha)
        var ballFromLeft = new BallState
        {
            Position = new Vec2(gate.A.X - 6.0, (gate.A.Y + gate.B.Y) * 0.5),
            Velocity = new Vec2(500.0, 0.0),
            Radius = 13.0,
            InShooterLane = false
        };
        bool blocked = PinballPhysics.ResolveBallVsSegment(ballFromLeft, gate, out Vec2 normal, out _);
        Assert.True(blocked);
        Assert.True(normal.X < 0, "La normal debe empujar hacia el playfield (izquierda)");
        Assert.True(ballFromLeft.Velocity.X < 0, "La bola debe rebotar hacia la izquierda");

        // Bola saliendo del carril del émbolo (derecha) hacia el playfield (izquierda)
        var ballExiting = new BallState
        {
            Position = new Vec2(gate.A.X + 4.0, (gate.A.Y + gate.B.Y) * 0.5),
            Velocity = new Vec2(-400.0, 0.0),
            Radius = 13.0,
            InShooterLane = true
        };
        bool blockedExit = PinballPhysics.ResolveBallVsSegment(ballExiting, gate, out _, out _);
        Assert.False(blockedExit);
        Assert.True(ballExiting.Velocity.X < 0);
    }

    [Fact]
    public void FlipperPhysics_TipHitImpartsGreaterSpeedThanBaseHit()
    {
        var table = DefaultTable;
        var leftFlipperBase = table.CreateLeftFlipper();
        leftFlipperBase.IsPressed = true;
        var leftFlipperTip = table.CreateLeftFlipper();
        leftFlipperTip.IsPressed = true;

        // Avanzar ambos flippers un pequeño paso en pleno ascenso
        PinballPhysics.StepFlipper(leftFlipperBase, 1.0 / 240.0, disabledByTilt: false);
        PinballPhysics.StepFlipper(leftFlipperTip, 1.0 / 240.0, disabledByTilt: false);

        Vec2 baseContact = leftFlipperBase.Pivot + (leftFlipperBase.Tip - leftFlipperBase.Pivot) * 0.25;
        Vec2 tipContact = leftFlipperTip.Pivot + (leftFlipperTip.Tip - leftFlipperTip.Pivot) * 0.90;

        var ballBase = new BallState
        {
            Position = new Vec2(baseContact.X, baseContact.Y - 16.0),
            Velocity = new Vec2(0, 120),
            Radius = 13.0
        };
        var ballTip = new BallState
        {
            Position = new Vec2(tipContact.X, tipContact.Y - 16.0),
            Velocity = new Vec2(0, 120),
            Radius = 13.0
        };

        bool hitBase = PinballPhysics.ResolveBallVsFlipper(ballBase, leftFlipperBase, table.MaxBallSpeed, out _);
        bool hitTip = PinballPhysics.ResolveBallVsFlipper(ballTip, leftFlipperTip, table.MaxBallSpeed, out _);

        Assert.True(hitBase);
        Assert.True(hitTip);
        Assert.True(ballTip.Velocity.Length > ballBase.Velocity.Length * 1.5,
            $"Se esperaba punta más rápida. Base={ballBase.Velocity.Length:0.0}, Punta={ballTip.Velocity.Length:0.0}");
        Assert.True(ballTip.Velocity.Y < ballBase.Velocity.Y, "La punta debe lanzar la bola más arriba (-Y)");
    }

    [Fact]
    public void RaisedFlipper_AllowsCradlingAndReducesBounce()
    {
        var flipper = DefaultTable.CreateLeftFlipper();
        flipper.CurrentAngle = flipper.ActiveAngle;
        flipper.AngularVelocity = 0.0;
        flipper.IsPressed = true;

        Vec2 mid = flipper.Pivot + (flipper.Tip - flipper.Pivot) * 0.5;
        var ball = new BallState
        {
            Position = new Vec2(mid.X, mid.Y - 18.0),
            Velocity = new Vec2(0.0, 260.0),
            Radius = 13.0
        };

        PinballPhysics.ResolveBallVsFlipper(ball, flipper, DefaultTable.MaxBallSpeed, out _);

        // El rebote en flipper quieto debe ser muy amortiguado para permitir cradle/trampa
        Assert.True(Math.Abs(ball.Velocity.Y) < 90.0, $"Rebote excesivo al atrapar bola: Vy={ball.Velocity.Y}");
    }

    [Fact]
    public void PopBumper_AppliesRadialOutwardImpulseAndScores100TimesMultiplier()
    {
        var session = new PinballSession(DefaultTable, seed: 7);
        var bumper = session.Bumpers[0];
        var ball = session.Balls[0];
        ball.InShooterLane = false;
        ball.Position = bumper.Position + new Vec2(bumper.Radius + ball.Radius - 2.0, 0.0);
        ball.Velocity = new Vec2(-200.0, 0.0);

        session.StepFixedTicks(1);

        Assert.True(ball.Velocity.X > 400.0, $"El bumper debe repeler radialmente hacia +X: Vx={ball.Velocity.X}");
        Assert.True(bumper.FlashTimer > 0.0);
        Assert.Equal(100L * session.Multiplier, session.Score);
        Assert.Contains(session.DrainEvents(), e => e.Kind == PinballEventKind.BumperHit);
    }

    [Fact]
    public void Slingshot_AppliesDiagonalImpulseAndScores150TimesMultiplier()
    {
        var session = new PinballSession(DefaultTable, seed: 9);
        var sling = session.Slingshots[0]; // Slingshot izquierdo
        var ball = session.Balls[0];
        ball.InShooterLane = false;
        Vec2 faceMid = Vec2.Lerp(sling.A, sling.C, 0.5);
        ball.Position = faceMid + sling.ActiveNormal * (ball.Radius - 3.0);
        ball.Velocity = -sling.ActiveNormal * 200.0;

        session.StepFixedTicks(1);

        Assert.True(ball.Velocity.X > 250.0, $"Slingshot izquierdo debe patear hacia +X: {ball.Velocity}");
        Assert.True(ball.Velocity.Y < -150.0, $"Slingshot izquierdo debe patear hacia -Y: {ball.Velocity}");
        Assert.Equal(150L * session.Multiplier, session.Score);
        Assert.Contains(session.DrainEvents(), e => e.Kind == PinballEventKind.SlingshotHit);
    }

    [Fact]
    public void DropTargets_CompletingAll4ResetsBankAdvancesMultiplierAndTriggersMultiball()
    {
        var session = new PinballSession(DefaultTable, seed: 11);
        var ball = session.Balls[0];
        ball.InShooterLane = false;

        foreach (var target in session.DropTargets)
        {
            Vec2 mid = Vec2.Lerp(target.A, target.B, 0.5);
            ball.Position = mid + target.Normal * (ball.Radius - 3.0);
            ball.Velocity = -target.Normal * 200.0;
            session.StepFixedTicks(1);
        }

        Assert.Equal(1, session.DropBanksCompleted);
        Assert.Equal(2, session.Multiplier);
        Assert.All(session.DropTargets, t => Assert.False(t.IsDown));
        Assert.True(session.IsMultiballActive);
        Assert.Equal(3, session.Balls.Count(b => b.Active));
        Assert.True(session.JackpotLit);
        // 4 * 250 (x1) + 2000 * 2 (tras subir mult a x2) = 5000
        Assert.Equal(5_000L, session.Score);
    }

    [Fact]
    public void Multiball_KeepsGameActiveUntilAllActiveBallsDrain()
    {
        var session = new PinballSession(DefaultTable, seed: 12);
        session.Balls[0].InShooterLane = false;
        session.Balls[0].Position = new Vec2(276, 300);
        session.TriggerMultiball(3);
        Assert.Equal(3, session.Balls.Count(b => b.Active));

        // Drenar 2 bolas dejando 1 activa en juego
        session.Balls[0].Position = new Vec2(276, DefaultTable.DrainY + 20);
        session.Balls[1].Position = new Vec2(276, DefaultTable.DrainY + 20);
        session.StepFixedTicks(1);

        Assert.False(session.IsGameOver);
        Assert.Equal(3, session.BallsRemaining);
        Assert.Single(session.Balls);
    }

    [Fact]
    public void BallSave_ExpiresAfter8SecondsAndAllowsNormalDrain()
    {
        var session = new PinballSession(DefaultTable, seed: 24);
        session.ReleasePlunger(0.8);
        var ball = session.Balls[0];
        ball.InShooterLane = false;
        ball.Position = new Vec2(276, 300);
        ball.Velocity = Vec2.Zero;

        // Mantener la bola en juego más de 8 s para que expire la ventana de Ball Save
        for (int i = 0; i < 2000; i++)
        {
            ball.Position = new Vec2(276, 300);
            ball.Velocity = Vec2.Zero;
            session.StepFixedTicks(1);
        }
        Assert.Equal(0.0, session.BallSaveTimer);

        ball.Position = new Vec2(276, DefaultTable.DrainY + 25);
        session.StepFixedTicks(1);

        Assert.Equal(2, session.BallsRemaining);
        Assert.Equal(2, session.CurrentBallNumber);
    }

    [Fact]
    public void GameOver_TriggersAfterThreeBallsDrain()
    {
        var session = new PinballSession(DefaultTable, seed: 25);
        for (int b = 0; b < 3; b++)
        {
            var ball = session.Balls[0];
            ball.InShooterLane = false;
            ball.Position = new Vec2(276, DefaultTable.DrainY + 25);
            session.StepFixedTicks(1);
        }

        Assert.True(session.IsGameOver);
        Assert.Equal(0, session.BallsRemaining);
        Assert.Contains(session.DrainEvents(), e => e.Kind == PinballEventKind.GameOver);
        var summary = session.BuildSummary();
        Assert.Equal(3, summary.BallsPlayed);
    }

    [Fact]
    public void BallToBallElasticCollision_ConservesLinearMomentum()
    {
        var a = new BallState { Position = new Vec2(100, 100), Velocity = new Vec2(300, 50), Radius = 13 };
        var b = new BallState { Position = new Vec2(124, 100), Velocity = new Vec2(-100, -20), Radius = 13 };

        Vec2 pBefore = a.Velocity + b.Velocity;
        bool collided = PinballPhysics.ResolveBallVsBall(a, b, restitution: 1.0);
        Vec2 pAfter = a.Velocity + b.Velocity;

        Assert.True(collided);
        Assert.True((pAfter - pBefore).Length < 1e-6, $"Momento no conservado: antes={pBefore}, después={pAfter}");
        Assert.True(a.Velocity.X < b.Velocity.X, "Las velocidades X deben invertirse/separarse");
    }

    [Fact]
    public void RolloverLanes_LightOnPassAndRotateWithFlippers()
    {
        var session = new PinballSession(DefaultTable, seed: 15);
        var ball = session.Balls[0];
        ball.InShooterLane = false;

        // Encender carril A (índice 0)
        ball.Position = session.Rollovers[0].Position;
        ball.Velocity = new Vec2(0, 100);
        session.StepFixedTicks(1);

        Assert.True(session.Rollovers[0].IsLit);
        Assert.False(session.Rollovers[1].IsLit);
        Assert.False(session.Rollovers[2].IsLit);

        // Flipper derecho rota a la derecha: A -> I
        session.SetRightFlipperPressed(true);
        Assert.False(session.Rollovers[0].IsLit);
        Assert.True(session.Rollovers[1].IsLit);
        Assert.False(session.Rollovers[2].IsLit);

        // Flipper izquierdo rota a la izquierda: I -> A
        session.SetLeftFlipperPressed(true);
        Assert.True(session.Rollovers[0].IsLit);
        Assert.False(session.Rollovers[1].IsLit);
        Assert.False(session.Rollovers[2].IsLit);
    }

    [Fact]
    public void CompletingAllThreeRolloverLanes_Awards5000AndAdvancesMultiplier()
    {
        var session = new PinballSession(DefaultTable, seed: 16);
        var ball = session.Balls[0];
        ball.InShooterLane = false;

        foreach (var lane in session.Rollovers)
        {
            ball.Position = lane.Position;
            ball.Velocity = new Vec2(0, 120);
            session.StepFixedTicks(1);
        }

        Assert.Equal(1, session.RolloversCompleted);
        Assert.Equal(2, session.Multiplier);
        Assert.All(session.Rollovers, r => Assert.False(r.IsLit));
        // 3 * 200 + 5000 = 5600
        Assert.Equal(5_600L, session.Score);
    }

    [Fact]
    public void BallSave_Within8Seconds_RelaunchesWithoutLosingBall()
    {
        var session = new PinballSession(DefaultTable, seed: 20);
        session.ReleasePlunger(0.8);
        Assert.True(session.BallSaveTimer > 0.0);

        // Simular drenaje inmediato antes de 8 segundos
        var ball = session.Balls[0];
        ball.InShooterLane = false;
        ball.Position = new Vec2(276, DefaultTable.DrainY + 20);
        session.StepFixedTicks(1);

        Assert.Equal(3, session.BallsRemaining);
        Assert.Equal(1, session.BallSavesCount);
        Assert.Equal(1, session.CurrentBallNumber);
        Assert.Contains(session.DrainEvents(), e => e.Kind == PinballEventKind.BallSaved);
    }

    [Fact]
    public void Nudge_AppliesImpulseAndThreeRapidNudgesTriggerTiltDisablingFlippers()
    {
        var session = new PinballSession(DefaultTable, seed: 21);
        var ball = session.Balls[0];
        ball.InShooterLane = false;
        ball.Position = new Vec2(276, 500);
        ball.Velocity = Vec2.Zero;

        session.Nudge(1.0, 0.0);
        Assert.True(ball.Velocity.X > 100.0);
        Assert.False(session.IsTilted);
        Assert.Equal(1, session.TiltWarnings);

        session.Nudge(-1.0, 0.0);
        Assert.False(session.IsTilted);
        Assert.Equal(2, session.TiltWarnings);

        session.Nudge(0.0, -1.0);
        Assert.True(session.IsTilted);
        Assert.Equal(1, session.TiltsCount);

        // Verificar que flipper no sube cuando está en TILT
        double restAngle = session.LeftFlipper.RestAngle;
        session.SetLeftFlipperPressed(true);
        session.StepFixedTicks(60);
        Assert.Equal(restAngle, session.LeftFlipper.CurrentAngle, 5);
    }

    [Fact]
    public void Tilt_ResetsAfterBallDrains()
    {
        var session = new PinballSession(DefaultTable, seed: 22);
        session.Balls[0].InShooterLane = false;
        session.Nudge();
        session.Nudge();
        session.Nudge();
        Assert.True(session.IsTilted);

        // Drenar bola
        session.Balls[0].Position = new Vec2(276, DefaultTable.DrainY + 25);
        session.StepFixedTicks(1);

        Assert.False(session.IsTilted);
        Assert.Equal(0, session.TiltWarnings);
        Assert.Equal(2, session.BallsRemaining);
    }

    [Fact]
    public void ExtraBall_AwardedAt50000Points()
    {
        var session = new PinballSession(DefaultTable, seed: 23);
        Assert.Equal(3, session.BallsRemaining);

        session.AddDirectScore(50_000, "Prueba");

        Assert.Equal(1, session.ExtraBalls);
        Assert.Equal(4, session.BallsRemaining);
        Assert.Contains(session.DrainEvents(), e => e.Kind == PinballEventKind.ExtraBall);
    }

    [Fact]
    public void TableCatalog_ContainsThreeValidDistinctTables()
    {
        Assert.Equal(3, TableCatalog.All.Count);
        var ids = TableCatalog.All.Select(t => t.Id).ToHashSet();
        Assert.Contains("neon-arcade", ids);
        Assert.Contains("space-p31", ids);
        Assert.Contains("faro-retro", ids);

        foreach (var table in TableCatalog.All)
        {
            Assert.True(table.Walls.Count >= 25);
            Assert.True(table.BumperTemplates.Count >= 3);
            Assert.Equal(2, table.SlingshotTemplates.Count);
            Assert.Equal(4, table.DropTargetTemplates.Count);
            Assert.Equal(3, table.RolloverTemplates.Count);
            Assert.Single(table.Walls, w => w.OneWayNormal.HasValue);
            Assert.True(table.Gravity > 0);
            Assert.True(table.FlipperLength > 0);
            Assert.False(string.IsNullOrWhiteSpace(table.RecommendedPalette));
        }

        var neon = TableCatalog.GetById("neon-arcade");
        var space = TableCatalog.GetById("space-p31");
        var faro = TableCatalog.GetById("faro-retro");

        Assert.NotEqual(neon.RecommendedPalette, space.RecommendedPalette);
        Assert.NotEqual(neon.RecommendedPalette, faro.RecommendedPalette);
        Assert.NotEqual(space.RecommendedPalette, faro.RecommendedPalette);
        Assert.Equal(4, space.BumperTemplates.Count);
        Assert.True(faro.FlipperLength > neon.FlipperLength);
        Assert.NotEqual(neon.BumperTemplates[0].Position, space.BumperTemplates[0].Position);
        Assert.NotEqual(neon.BumperTemplates[0].Position, faro.BumperTemplates[0].Position);
        Assert.NotEqual(neon.DropTargetTemplates[0].A, space.DropTargetTemplates[0].A);
        Assert.NotEqual(neon.DropTargetTemplates[0].A, faro.DropTargetTemplates[0].A);
    }

    [Fact]
    public void Kickback_LightsOnRolloverComplete_FiresUpwardInLeftOutlane_AndTurnsOff()
    {
        var session = new PinballSession(DefaultTable, seed: 30);
        Assert.False(session.KickbackLit);

        var ball = session.Balls[0];
        ball.InShooterLane = false;

        // Completar los 3 carriles superiores A-I-G enciende el kickback
        foreach (var lane in session.Rollovers)
        {
            ball.Position = lane.Position;
            ball.Velocity = new Vec2(0, 120);
            session.StepFixedTicks(1);
        }

        Assert.True(session.KickbackLit);

        // Enviar la bola al outlane izquierdo cayendo
        ball.Position = new Vec2(44.0, 748.0);
        ball.Velocity = new Vec2(0.0, 260.0);
        session.StepFixedTicks(1);

        Assert.False(session.KickbackLit);
        Assert.Equal(1, session.KickbacksTriggered);
        Assert.True(ball.Velocity.Y < -800.0, $"El kickback debe disparar hacia arriba: Vy={ball.Velocity.Y}");
        Assert.True(session.KickbackFlashTimer > 0.0);
        Assert.Contains(session.DrainEvents(), e => e.Kind == PinballEventKind.KickbackFired);
    }

    [Fact]
    public void Kickback_DoesNotFireWhenUnlit()
    {
        var session = new PinballSession(DefaultTable, seed: 31);
        Assert.False(session.KickbackLit);

        var ball = session.Balls[0];
        ball.InShooterLane = false;
        ball.Position = new Vec2(44.0, 748.0);
        ball.Velocity = new Vec2(0.0, 260.0);
        session.StepFixedTicks(1);

        Assert.Equal(0, session.KickbacksTriggered);
        Assert.True(ball.Velocity.Y > 0.0, "Sin kickback encendido la bola debe seguir cayendo.");
    }

    [Fact]
    public void DeterminismBySeed_AndEndOfGameSummary()
    {
        long RunGame(int seed, out PinballSummary summary)
        {
            var s = new PinballSession(DefaultTable, seed);
            s.ReleasePlunger(0.82);
            for (int tick = 0; tick < 6000 && !s.IsGameOver; tick++)
            {
                if (tick % 120 == 30) s.SetLeftFlipperPressed(true);
                if (tick % 120 == 50) s.SetLeftFlipperPressed(false);
                if (tick % 140 == 70) s.SetRightFlipperPressed(true);
                if (tick % 140 == 90) s.SetRightFlipperPressed(false);
                s.StepFixedTicks(1);
                if (s.HasBallInShooterLane && tick > 100)
                {
                    s.ReleasePlunger(0.80);
                }
            }
            summary = s.BuildSummary();
            return s.Score;
        }

        long scoreA = RunGame(777, out var sumA);
        long scoreB = RunGame(777, out var sumB);

        Assert.Equal(scoreA, scoreB);
        Assert.Equal(sumA.BumperHits, sumB.BumperHits);
        Assert.Equal(sumA.TableId, sumB.TableId);
        Assert.Equal(777, sumA.Seed);
    }

    [Fact]
    public void BallFallingOntoRestingFlipper_RollsDownSmoothlyAndDrains_AcrossAllTables()
    {
        foreach (var table in TableCatalog.All)
        {
            foreach (bool isLeft in new[] { true, false })
            {
                var session = new PinballSession(table, seed: 55);
                var ball = session.Balls[0];
                var flipper = isLeft ? session.LeftFlipper : session.RightFlipper;
                Vec2 mid = Vec2.Lerp(flipper.Pivot, flipper.Tip, 0.35);

                ball.InShooterLane = false;
                ball.Position = new Vec2(mid.X, mid.Y - flipper.Radius - ball.Radius - 12.0);
                ball.Velocity = new Vec2(0.0, 120.0);

                bool drained = false;
                for (int i = 0; i < 600; i++)
                {
                    session.StepFixedTicks(1);
                    if (session.BallsRemaining < PinballSession.TotalBallsPerGame)
                    {
                        drained = true;
                        break;
                    }
                }

                Assert.True(drained,
                    $"La bola se quedó pegada en el flipper {(isLeft ? "izquierdo" : "derecho")} de {table.Id}. Pos={ball.Position}, Vel={ball.Velocity}");
            }
        }
    }

    [Fact]
    public void BallRollingDownInlane_TransitionsSmoothlyOverFlipperPivotWithoutWedging_AcrossAllTables()
    {
        foreach (var table in TableCatalog.All)
        {
            foreach (double startX in new[] { 89.0, 463.0 })
            {
                var session = new PinballSession(table, seed: 66);
                var ball = session.Balls[0];
                ball.InShooterLane = false;
                ball.Position = new Vec2(startX, 660.0);
                ball.Velocity = Vec2.Zero;

                bool drained = false;
                for (int i = 0; i < 840; i++)
                {
                    session.StepFixedTicks(1);
                    if (session.BallsRemaining < PinballSession.TotalBallsPerGame)
                    {
                        drained = true;
                        break;
                    }
                }

                Assert.True(drained,
                    $"La bola se encajó en el inlane (x={startX}) de {table.Id}. Pos={ball.Position}, Vel={ball.Velocity}");
            }
        }
    }

    [Fact]
    public void StuckBallOnPostTop_IsFreedByAntiStuckSafeguard()
    {
        var session = new PinballSession(DefaultTable, seed: 77);
        var ball = session.Balls[0];
        var startPos = new Vec2(186.0, 144.0 - ball.Radius);
        ball.InShooterLane = false;
        ball.Position = startPos;
        ball.Velocity = Vec2.Zero;

        double maxDist = 0.0;
        for (int i = 0; i < 480; i++) // 2.0 s
        {
            session.StepFixedTicks(1);
            maxDist = Math.Max(maxDist, ball.Position.DistanceTo(startPos));
        }

        Assert.True(maxDist > 25.0 || ball.Velocity.Length > 50.0,
            $"La bola siguió atascada sobre el poste: Start={startPos}, Now={ball.Position}, MaxDist={maxDist:0.0}, Vel={ball.Velocity}");
    }
}
