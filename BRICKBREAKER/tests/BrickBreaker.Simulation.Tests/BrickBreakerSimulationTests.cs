using BrickBreaker.Simulation;

namespace BrickBreaker.Simulation.Tests;

public sealed class BrickBreakerSimulationTests
{
    [Fact]
    public void LevelCatalog_Has20ValidUniqueLevels()
    {
        Assert.Equal(20, LevelCatalog.TotalLevels);
        Assert.Equal(20, LevelCatalog.All.Count);

        var names = new HashSet<string>();
        var signatures = new HashSet<string>();

        for (int i = 1; i <= LevelCatalog.TotalLevels; i++)
        {
            var level = LevelCatalog.GetLevel(i);
            Assert.Equal(i, level.Number);
            Assert.False(string.IsNullOrWhiteSpace(level.Name));
            Assert.True(names.Add(level.Name), $"Nombre duplicado en nivel {i}: {level.Name}");
            Assert.Equal(LevelCatalog.GridCols, level.Cols);
            Assert.Equal(LevelCatalog.GridRows, level.Rows);

            int destructibles = level.Bricks.Count(b => b.Kind != BrickKind.Indestructible);
            Assert.True(destructibles > 0, $"Nivel {i} no tiene ladrillos destructibles.");

            foreach (var b in level.Bricks)
            {
                Assert.InRange(b.Col, 0, LevelCatalog.GridCols - 1);
                Assert.InRange(b.Row, 0, LevelCatalog.GridRows - 1);
            }

            string sig = string.Join(";", level.Bricks
                .OrderBy(b => b.Row).ThenBy(b => b.Col)
                .Select(b => $"{b.Col},{b.Row},{(int)b.Kind},{b.MaxHp}"));
            Assert.True(signatures.Add(sig), $"Diseño duplicado en nivel {i}");
        }
    }

    [Fact]
    public void LevelCatalog_Levels10And20_AreArmoredFortresses()
    {
        var l10 = LevelCatalog.GetLevel(10);
        var l20 = LevelCatalog.GetLevel(20);

        Assert.True(l10.Bricks.Count(b => b.Kind == BrickKind.Armored && b.MaxHp == 3) >= 10);
        Assert.True(l10.Bricks.Count(b => b.Kind == BrickKind.Indestructible) >= 6);
        Assert.True(l10.Bricks.Count(b => b.Kind == BrickKind.Explosive) >= 2);

        Assert.True(l20.Bricks.Count(b => b.Kind == BrickKind.Armored && b.MaxHp == 3) >= 16);
        Assert.True(l20.Bricks.Count(b => b.Kind == BrickKind.Indestructible) >= 10);
        Assert.True(l20.Bricks.Count(b => b.Kind == BrickKind.Explosive) >= 4);
    }

    [Fact]
    public void SubStepping_PreventsTunnelingAtExtremeSpeed()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 42);
        var target = session.BricksInternal.First(b => b.Kind == BrickKind.Standard && b.Row == 6);

        var ball = session.BallsInternal[0];
        ball.StuckToPaddle = false;
        ball.Position = new Vec2(target.Center.X, target.Y + target.Height + 25.0);
        // Velocidad extrema: en 1 tick (1/120 s) movería ~25 u, suficiente para atravesar ladrillo de 26 u sin sub-stepping
        ball.Velocity = new Vec2(0.0, -3000.0);

        session.StepFixed(new BrickBreakerInput());

        Assert.False(target.Alive);
        Assert.True(ball.Velocity.Y > 0.0, "La bola debe haber rebotado hacia abajo en vez de atravesar el muro.");
    }

    [Fact]
    public void PaddleBounce_ZoneMapping_ReachesPlusMinus65Degrees()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 7);
        var ball = session.BallsInternal[0];
        double halfW = session.PaddleWidth * 0.5;
        double speed = 500.0;

        // Extremo derecho
        ball.StuckToPaddle = false;
        ball.Position = new Vec2(session.PaddleCenterX + halfW, BrickBreakerSession.PaddleY - ball.Radius);
        ball.Velocity = new Vec2(0.0, speed);
        session.BounceBallOffPaddle(ball, 0.0);
        double rightAngleDeg = Math.Atan2(ball.Velocity.X, -ball.Velocity.Y) * 180.0 / Math.PI;
        Assert.InRange(rightAngleDeg, 64.0, 66.0);

        // Extremo izquierdo
        ball.Position = new Vec2(session.PaddleCenterX - halfW, BrickBreakerSession.PaddleY - ball.Radius);
        ball.Velocity = new Vec2(0.0, speed);
        session.BounceBallOffPaddle(ball, 0.0);
        double leftAngleDeg = Math.Atan2(ball.Velocity.X, -ball.Velocity.Y) * 180.0 / Math.PI;
        Assert.InRange(leftAngleDeg, -66.0, -64.0);
    }

    [Fact]
    public void PaddleBounce_English_TransfersPaddleLateralVelocity()
    {
        var sNoEnglish = new BrickBreakerSession(startLevel: 1, seed: 11);
        var b0 = sNoEnglish.BallsInternal[0];
        b0.StuckToPaddle = false;
        b0.Position = new Vec2(sNoEnglish.PaddleCenterX, BrickBreakerSession.PaddleY - b0.Radius);
        b0.Velocity = new Vec2(0.0, 450.0);
        sNoEnglish.BounceBallOffPaddle(b0, 0.0);

        var sRightEnglish = new BrickBreakerSession(startLevel: 1, seed: 11);
        var b1 = sRightEnglish.BallsInternal[0];
        b1.StuckToPaddle = false;
        b1.Position = new Vec2(sRightEnglish.PaddleCenterX, BrickBreakerSession.PaddleY - b1.Radius);
        b1.Velocity = new Vec2(0.0, 450.0);
        sRightEnglish.BounceBallOffPaddle(b1, BrickBreakerSession.PaddleSpeed);

        Assert.True(b1.Velocity.X > b0.Velocity.X + 80.0,
            "El movimiento lateral de la paleta debe transferir English horizontal a la bola.");
    }

    [Fact]
    public void AntiHorizontalLoopGuard_EnforcesMinimumVerticalVelocity()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 19);
        var ball = session.BallsInternal[0];
        ball.StuckToPaddle = false;
        ball.Velocity = new Vec2(500.0, 0.5);

        session.EnforceMinVerticalAngle(ball);

        double speed = ball.Velocity.Length;
        double ratio = Math.Abs(ball.Velocity.Y) / speed;
        Assert.InRange(speed, 499.0, 501.0);
        Assert.True(ratio >= BrickBreakerSession.MinVerticalSpeedRatio - 1e-6);
    }

    [Fact]
    public void Brick_Standard_DestroyedInOneHit_ScoresWithCombo()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 12);
        var standards = session.BricksInternal.Where(b => b.Kind == BrickKind.Standard).Take(4).ToList();

        session.DamageBrick(standards[0]);
        int scoreAfterOne = session.Score;
        Assert.False(standards[0].Alive);
        Assert.Equal(1, session.ComboCount);
        Assert.True(scoreAfterOne > 0);

        session.DamageBrick(standards[1]);
        session.DamageBrick(standards[2]);
        Assert.Equal(2, session.ComboMultiplier);
        int beforeFourth = session.Score;
        session.DamageBrick(standards[3]);
        Assert.True(session.Score - beforeFourth >= (scoreAfterOne * 2) - 40);
    }

    [Fact]
    public void Brick_Armored_TracksHpAndCracksBeforeBreaking()
    {
        var session = new BrickBreakerSession(startLevel: 10, seed: 15);
        var armored = session.BricksInternal.First(b => b.Kind == BrickKind.Armored && b.MaxHp == 3);

        Assert.Equal(0, armored.DamageStage);
        session.DamageBrick(armored);
        Assert.True(armored.Alive);
        Assert.Equal(2, armored.Hp);
        Assert.Equal(1, armored.DamageStage);

        session.DamageBrick(armored);
        Assert.True(armored.Alive);
        Assert.Equal(1, armored.Hp);
        Assert.Equal(2, armored.DamageStage);

        session.DamageBrick(armored);
        Assert.False(armored.Alive);
        Assert.Equal(0, armored.Hp);
    }

    [Fact]
    public void Brick_Indestructible_ImmuneToNormalFireballAndLaser()
    {
        var session = new BrickBreakerSession(startLevel: 10, seed: 22);
        var steel = session.BricksInternal.First(b => b.Kind == BrickKind.Indestructible);

        session.DamageBrick(steel, fromExplosionOrLaser: false, fireball: false);
        session.DamageBrick(steel, fromExplosionOrLaser: false, fireball: true);
        session.DamageBrick(steel, fromExplosionOrLaser: true, fireball: false);

        Assert.True(steel.Alive);
        Assert.Equal(int.MaxValue, steel.Hp);
    }

    [Fact]
    public void Brick_Explosive_Triggers3x3ChainReaction()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 33);
        var explosive = session.BricksInternal.First(b => b.Kind == BrickKind.Explosive);
        int expectedNeighbors = session.BricksInternal.Count(b =>
            b.IsDestructible &&
            Math.Abs(b.Col - explosive.Col) <= 1 &&
            Math.Abs(b.Row - explosive.Row) <= 1);

        Assert.True(expectedNeighbors >= 6);
        int beforeAlive = session.DestructibleRemaining;

        session.DamageBrick(explosive);

        Assert.False(explosive.Alive);
        Assert.True(beforeAlive - session.DestructibleRemaining >= expectedNeighbors);
        Assert.Contains(session.ConsumeEvents(), e => e.Kind == GameEventKind.BrickExploded);
    }

    [Fact]
    public void Brick_PowerBrick_DropsCapsule()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 44);
        var powerBrick = session.BricksInternal.First(b => b.Kind == BrickKind.PowerBrick);

        session.DamageBrick(powerBrick);

        Assert.False(powerBrick.Alive);
        Assert.NotEmpty(session.CapsulesInternal);
        Assert.Contains(session.ConsumeEvents(), e => e.Kind == GameEventKind.CapsuleSpawned);
    }

    [Fact]
    public void Capsule_Multiball_SpawnsUpToThreeAndDrainSafe()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 55);
        session.ApplyCapsule(CapsuleKind.Multiball);
        Assert.Equal(3, session.BallsInternal.Count);

        // Aplicar una segunda vez no supera el máximo de 3 bolas
        session.ApplyCapsule(CapsuleKind.Multiball);
        Assert.Equal(3, session.BallsInternal.Count);

        // Perder una bola no descuenta vida mientras quede otra
        int livesBefore = session.Lives;
        session.BallsInternal[0].Position = new Vec2(500.0, BrickBreakerSession.ArenaHeight + 60.0);
        session.BallsInternal[0].Velocity = new Vec2(0.0, 200.0);
        session.StepFixed(new BrickBreakerInput());

        Assert.Equal(2, session.BallsInternal.Count);
        Assert.Equal(livesBefore, session.Lives);
    }

    [Fact]
    public void Capsule_Laser_EquipsTwinCannonsAndDestroysBricks()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 66);
        session.LaunchStuckBalls();
        // Mover bola lejos del objetivo
        session.BallsInternal[0].Position = new Vec2(500.0, 620.0);
        session.BallsInternal[0].Velocity = new Vec2(0.0, -300.0);

        session.ApplyCapsule(CapsuleKind.Laser);
        Assert.True(session.LaserRemaining > 0.0);

        session.StepFixed(new BrickBreakerInput(LaunchOrFirePressed: true, LaunchOrFireHeld: true));
        Assert.Equal(2, session.LasersInternal.Count);

        int before = session.DestructibleRemaining;
        for (int i = 0; i < 180 && session.DestructibleRemaining == before; i++)
        {
            session.StepFixed(new BrickBreakerInput());
        }

        Assert.True(session.DestructibleRemaining < before, "Los proyectiles láser deben destruir ladrillos.");
    }

    [Fact]
    public void Capsule_Catch_SticksBallToPaddleAndRelaunches()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 77);
        session.ApplyCapsule(CapsuleKind.Catch);
        Assert.True(session.CatchRemaining > 0.0);

        var ball = session.BallsInternal[0];
        ball.StuckToPaddle = false;
        ball.Position = new Vec2(session.PaddleCenterX + 18.0, BrickBreakerSession.PaddleY - ball.Radius);
        ball.Velocity = new Vec2(20.0, 400.0);

        session.StepFixed(new BrickBreakerInput());
        Assert.True(ball.StuckToPaddle);

        session.StepFixed(new BrickBreakerInput(LaunchOrFirePressed: true));
        Assert.False(ball.StuckToPaddle);
        Assert.True(ball.Velocity.Y < 0.0);
    }

    [Fact]
    public void Capsule_Expand_WidensPaddle()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 88);
        Assert.Equal(BrickBreakerSession.BasePaddleWidth, session.PaddleWidth);

        session.ApplyCapsule(CapsuleKind.Expand);
        Assert.Equal(BrickBreakerSession.ExpandedPaddleWidth, session.PaddleWidth);
        Assert.True(session.ExpandRemaining > 0.0);
    }

    [Fact]
    public void Capsule_Slow_ReducesBallSpeed()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 99);
        session.LaunchStuckBalls();
        double beforeSpeed = session.BallsInternal[0].Velocity.Length;

        session.ApplyCapsule(CapsuleKind.Slow);
        double afterSpeed = session.BallsInternal[0].Velocity.Length;

        Assert.True(afterSpeed < beforeSpeed);
        Assert.InRange(afterSpeed, BrickBreakerSession.SlowBallSpeed - 1.0, BrickBreakerSession.SlowBallSpeed + 1.0);
    }

    [Fact]
    public void Capsule_Fireball_PiercesDestructibleBricksFor8Seconds()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 101);
        session.ApplyCapsule(CapsuleKind.Fireball);
        Assert.InRange(session.FireballRemaining, 7.9, 8.01);

        var brick = session.BricksInternal.First(b => b.Kind == BrickKind.Standard && b.Row == 6);
        var ball = session.BallsInternal[0];
        ball.StuckToPaddle = false;
        ball.Position = new Vec2(brick.Center.X, brick.Y + brick.Height + 12.0);
        ball.Velocity = new Vec2(0.0, -450.0);

        session.StepFixed(new BrickBreakerInput());

        Assert.False(brick.Alive);
        Assert.True(ball.Velocity.Y < 0.0, "La bola de fuego debe atravesar el ladrillo destructible sin rebotar.");
    }

    [Fact]
    public void Capsule_ExtraLife_IncrementsLives()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 111);
        int initial = session.Lives;

        session.ApplyCapsule(CapsuleKind.ExtraLife);
        Assert.Equal(initial + 1, session.Lives);
        Assert.Contains(session.ConsumeEvents(), e => e.Kind == GameEventKind.ExtraLife);
    }

    [Fact]
    public void ComboMultiplier_ResetsOnPaddleTouch()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 121);
        var bricks = session.BricksInternal.Where(b => b.Kind == BrickKind.Standard).Take(3).ToList();
        foreach (var b in bricks)
        {
            session.DamageBrick(b);
        }
        Assert.True(session.ComboCount >= 3);
        Assert.True(session.ComboMultiplier >= 2);

        var ball = session.BallsInternal[0];
        ball.StuckToPaddle = false;
        ball.Position = new Vec2(session.PaddleCenterX, BrickBreakerSession.PaddleY - ball.Radius);
        ball.Velocity = new Vec2(0.0, 420.0);
        session.BounceBallOffPaddle(ball, 0.0);

        Assert.Equal(0, session.ComboCount);
        Assert.Equal(1, session.ComboMultiplier);
    }

    [Fact]
    public void LevelCompletion_IgnoresIndestructibleAndAdvancesToNextLevel()
    {
        var session = new BrickBreakerSession(startLevel: 5, seed: 131);
        Assert.Contains(session.BricksInternal, b => b.Kind == BrickKind.Indestructible);

        foreach (var b in session.BricksInternal.Where(b => b.IsDestructible).ToList())
        {
            b.Alive = false;
            b.Hp = 0;
        }

        session.StepFixed(new BrickBreakerInput());
        Assert.Equal(SessionPhase.LevelCleared, session.Phase);

        for (int i = 0; i < 120; i++)
        {
            session.StepFixed(new BrickBreakerInput());
        }

        Assert.Equal(6, session.LevelNumber);
        Assert.Equal(SessionPhase.Playing, session.Phase);
    }

    [Fact]
    public void LosingAllLives_TriggersGameOverAndProducesSummary()
    {
        var session = new BrickBreakerSession(startLevel: 1, seed: 141);

        while (session.Lives > 0 && !session.IsFinished)
        {
            var ball = session.BallsInternal[0];
            ball.StuckToPaddle = false;
            ball.Position = new Vec2(500.0, BrickBreakerSession.ArenaHeight + 50.0);
            ball.Velocity = new Vec2(0.0, 200.0);
            session.StepFixed(new BrickBreakerInput());
        }

        Assert.Equal(SessionPhase.GameOver, session.Phase);
        Assert.True(session.IsFinished);
        var summary = session.GetSummary();
        Assert.False(summary.IsVictory);
        Assert.Equal(1, summary.LevelReached);
        Assert.Equal(141, summary.Seed);
        Assert.True(summary.ElapsedSeconds > 0.0);
    }

    [Fact]
    public void Determinism_SameSeedProducesIdenticalState()
    {
        BrickBreakerSnapshot Run(int seed)
        {
            var s = new BrickBreakerSession(startLevel: 2, seed: seed);
            for (int i = 0; i < 360; i++)
            {
                double move = Math.Sin(i * 0.05);
                s.StepFixed(new BrickBreakerInput(
                    MoveAxis: move,
                    LaunchOrFirePressed: i == 5,
                    LaunchOrFireHeld: false));
            }
            return s.GetSnapshot();
        }

        var a = Run(2026);
        var b = Run(2026);

        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.DestructibleRemaining, b.DestructibleRemaining);
        Assert.Equal(a.PaddleCenterX, b.PaddleCenterX);
        Assert.Equal(a.Balls[0].Position, b.Balls[0].Position);
        Assert.Equal(a.Balls[0].Velocity, b.Balls[0].Velocity);
    }

    [Fact]
    public void Victory_AfterClearingLevel20()
    {
        var session = new BrickBreakerSession(startLevel: 20, seed: 2020);
        foreach (var b in session.BricksInternal.Where(b => b.IsDestructible).ToList())
        {
            b.Alive = false;
            b.Hp = 0;
        }

        session.StepFixed(new BrickBreakerInput());
        Assert.Equal(SessionPhase.Victory, session.Phase);
        Assert.True(session.IsFinished);
        var summary = session.GetSummary();
        Assert.True(summary.IsVictory);
        Assert.Equal(20, summary.LevelReached);
        Assert.Equal(1, summary.LevelsCleared);
    }

    [Fact]
    public void LevelCatalog_BossBricks_PresentOnLevels5_10_15_20()
    {
        int[] bossLevels = { 5, 10, 15, 20 };
        foreach (int levelNum in bossLevels)
        {
            var level = LevelCatalog.GetLevel(levelNum);
            var bosses = level.Bricks.Where(b => b.IsBoss).ToList();
            Assert.Single(bosses);
            Assert.InRange(bosses[0].MaxHp, 8, 12);
        }

        foreach (int normalLevelNum in new[] { 1, 2, 7, 14, 19 })
        {
            var level = LevelCatalog.GetLevel(normalLevelNum);
            Assert.DoesNotContain(level.Bricks, b => b.IsBoss);
        }
    }

    [Fact]
    public void BossBrick_TakesMultipleHits_AndAwardsDestructionBonus()
    {
        var session = new BrickBreakerSession(startLevel: 10, seed: 505);
        var boss = session.BricksInternal.First(b => b.IsBoss);
        int initialHp = boss.MaxHp;
        Assert.Equal(10, initialHp);

        var snapBefore = session.GetSnapshot();
        Assert.Equal(10, snapBefore.BossHp);
        Assert.Equal(10, snapBefore.BossMaxHp);

        session.DamageBrick(boss);
        Assert.True(boss.Alive);
        Assert.Equal(9, boss.Hp);
        Assert.Equal(9, session.GetSnapshot().BossHp);

        // Hit until 1 HP left
        while (boss.Hp > 1)
        {
            session.DamageBrick(boss);
        }
        Assert.True(boss.Alive);
        int scoreBeforeKill = session.Score;

        session.DamageBrick(boss);
        Assert.False(boss.Alive);
        Assert.Equal(0, session.GetSnapshot().BossHp);

        int expectedBonus = BrickBreakerSession.GetBossBonusScore(10);
        Assert.True(session.Score - scoreBeforeKill >= expectedBonus,
            $"Boss destruction delta {session.Score - scoreBeforeKill} should include bonus {expectedBonus}.");
        Assert.Contains(session.ConsumeEvents(), e => e.Kind == GameEventKind.BrickDestroyed && e.Text.Contains("JEFE"));
    }

    [Fact]
    public void BossBrick_ExplosionChipsInsteadOfInstantKill()
    {
        var session = new BrickBreakerSession(startLevel: 10, seed: 606);
        var boss = session.BricksInternal.First(b => b.IsBoss);
        var explosive = session.BricksInternal.FirstOrDefault(b =>
            b.Kind == BrickKind.Explosive &&
            Math.Abs(b.Col - boss.Col) <= 1 &&
            Math.Abs(b.Row - boss.Row) <= 1);
        Assert.NotNull(explosive);

        int hpBefore = boss.Hp;
        session.DamageBrick(explosive!);

        Assert.True(boss.Alive);
        Assert.Equal(hpBefore - BrickBreakerSession.BossExplosionDamage, boss.Hp);
    }

    [Fact]
    public void LevelCompletion_CompletesAfterBreakingBossAndRemainingBricks()
    {
        var session = new BrickBreakerSession(startLevel: 5, seed: 707);
        var boss = session.BricksInternal.First(b => b.IsBoss);

        foreach (var b in session.BricksInternal.Where(b => b.IsDestructible && !b.IsBoss))
        {
            b.Alive = false;
            b.Hp = 0;
        }

        // Boss still stands -> level must remain Playing
        session.StepFixed(new BrickBreakerInput());
        Assert.Equal(SessionPhase.Playing, session.Phase);
        Assert.Equal(1, session.DestructibleRemaining);

        while (boss.Alive)
        {
            session.DamageBrick(boss);
        }

        session.StepFixed(new BrickBreakerInput());
        Assert.Equal(SessionPhase.LevelCleared, session.Phase);
    }
}
