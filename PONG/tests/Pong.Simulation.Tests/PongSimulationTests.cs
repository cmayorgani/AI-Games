using System;
using System.Collections.Generic;
using Pong.Simulation;

namespace Pong.Simulation.Tests;

public class PongSimulationTests
{
    [Fact]
    public void TopWall_BouncesBallDownward()
    {
        var session = new PongSession(new PongConfig(Seed: 101));
        session.ForceBallStateForTest(new Vec2(640.0, PongSession.BallRadius + 2.0), new Vec2(420.0, -320.0));

        PongSnapshot snap = session.GetSnapshot();
        for (int i = 0; i < 6; i++)
        {
            snap = session.Step(new PongInput());
        }

        Assert.Single(snap.Balls);
        Assert.True(snap.Balls[0].Velocity.Y > 0.0);
        Assert.True(snap.Balls[0].Position.Y >= PongSession.BallRadius);
    }

    [Fact]
    public void BottomWall_BouncesBallUpward()
    {
        var session = new PongSession(new PongConfig(Seed: 102));
        session.ForceBallStateForTest(
            new Vec2(640.0, PongSession.CourtHeight - PongSession.BallRadius - 2.0),
            new Vec2(-420.0, 320.0));

        PongSnapshot snap = session.GetSnapshot();
        for (int i = 0; i < 6; i++)
        {
            snap = session.Step(new PongInput());
        }

        Assert.Single(snap.Balls);
        Assert.True(snap.Balls[0].Velocity.Y < 0.0);
        Assert.True(snap.Balls[0].Position.Y <= PongSession.CourtHeight - PongSession.BallRadius);
    }

    [Fact]
    public void PaddleBounce_CenterHit_ReturnsNearHorizontal()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 103));
        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);
        session.ForceBallStateForTest(
            new Vec2(session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 2.0, paddleY),
            new Vec2(-500.0, 0.0));

        PongSnapshot snap = session.Step(new PongInput());
        var ball = Assert.Single(snap.Balls);

        Assert.True(ball.Velocity.X > 0.0);
        double angleDeg = Math.Abs(Math.Atan2(ball.Velocity.Y, ball.Velocity.X) * (180.0 / Math.PI));
        Assert.True(angleDeg < 1.5, $"Expected near-horizontal bounce, got {angleDeg:F2}°");
    }

    [Fact]
    public void PaddleBounce_EdgeHits_ProduceContinuousAnglesUpTo60Degrees()
    {
        var sessionTop = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 104));
        double paddleY = PongSession.CourtHeight * 0.5;
        double halfH = PongSession.BasePaddleHeight * 0.5;
        sessionTop.ForcePaddleStateForTest(paddleY, paddleY);
        sessionTop.ForceBallStateForTest(
            new Vec2(sessionTop.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY - halfH + 1.0),
            new Vec2(-520.0, 0.0));

        var snapTop = sessionTop.Step(new PongInput());
        var ballTop = Assert.Single(snapTop.Balls);
        double angleTopDeg = Math.Atan2(ballTop.Velocity.Y, ballTop.Velocity.X) * (180.0 / Math.PI);
        Assert.InRange(angleTopDeg, -61.0, -50.0);

        var sessionMid = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 104));
        sessionMid.ForcePaddleStateForTest(paddleY, paddleY);
        sessionMid.ForceBallStateForTest(
            new Vec2(sessionMid.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY + (halfH * 0.5)),
            new Vec2(-520.0, 0.0));

        var snapMid = sessionMid.Step(new PongInput());
        var ballMid = Assert.Single(snapMid.Balls);
        double angleMidDeg = Math.Atan2(ballMid.Velocity.Y, ballMid.Velocity.X) * (180.0 / Math.PI);
        Assert.InRange(angleMidDeg, 25.0, 35.0);

        var sessionBot = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 104));
        sessionBot.ForcePaddleStateForTest(paddleY, paddleY);
        sessionBot.ForceBallStateForTest(
            new Vec2(sessionBot.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY + halfH - 1.0),
            new Vec2(-520.0, 0.0));

        var snapBot = sessionBot.Step(new PongInput());
        var ballBot = Assert.Single(snapBot.Balls);
        double angleBotDeg = Math.Atan2(ballBot.Velocity.Y, ballBot.Velocity.X) * (180.0 / Math.PI);
        Assert.InRange(angleBotDeg, 50.0, 61.0);
    }

    [Fact]
    public void EnglishSpin_MovingPaddleImpartsSpinAndCurvesBallInFlight()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 105));
        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);
        session.ForceBallStateForTest(
            new Vec2(session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 3.0, paddleY),
            new Vec2(-520.0, 0.0));

        // Move left paddle strongly downward on contact to impart positive English spin.
        PongSnapshot hitSnap = session.Step(new PongInput(LeftMove: 1.0));
        var ballAtHit = Assert.Single(hitSnap.Balls);
        Assert.True(ballAtHit.Spin > 0.5, $"Expected positive spin, got {ballAtHit.Spin:F3}");

        double initialVy = ballAtHit.Velocity.Y;
        PongSnapshot laterSnap = hitSnap;
        for (int i = 0; i < 30; i++)
        {
            laterSnap = session.Step(new PongInput(LeftMove: 0.0));
        }

        var ballLater = Assert.Single(laterSnap.Balls);
        Assert.True(ballLater.Velocity.Y > initialVy + 50.0, "Expected ball trajectory to curve downward due to spin");
    }

    [Fact]
    public void EnglishSpin_DecaysSmoothlyAndIsClamped()
    {
        var session = new PongSession(new PongConfig(Seed: 106));
        session.ForceBallStateForTest(new Vec2(300.0, 360.0), new Vec2(480.0, 0.0), spin: 99.0);
        Assert.Equal(PongSession.MaxSpin, session.GetSnapshot().Balls[0].Spin, precision: 6);

        double startSpin = session.GetSnapshot().Balls[0].Spin;
        for (int i = 0; i < 120; i++)
        {
            session.Step(new PongInput());
        }

        double endSpin = session.GetSnapshot().Balls[0].Spin;
        Assert.True(endSpin < startSpin && endSpin > 0.0, $"Expected gentle decay, start={startSpin:F3} end={endSpin:F3}");
    }

    [Fact]
    public void RallySpeedRamp_AcceleratesOnEachHitAndRespectsMaxBallSpeed()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 107));
        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);

        double previousSpeed = PongSession.BaseBallSpeed;
        for (int hit = 0; hit < 25; hit++)
        {
            bool hittingLeft = hit % 2 == 0;
            double x = hittingLeft
                ? session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 2.0
                : session.RightPaddleX - (PongSession.PaddleWidth * 0.5) - PongSession.BallRadius - 2.0;
            double vx = hittingLeft ? -previousSpeed : previousSpeed;

            session.ForceBallStateForTest(new Vec2(x, paddleY), new Vec2(vx, 0.0));
            var snap = session.Step(new PongInput());
            var ball = Assert.Single(snap.Balls);

            if (previousSpeed < PongSession.MaxBallSpeed)
            {
                Assert.True(ball.Speed > previousSpeed);
            }
            Assert.True(ball.Speed <= PongSession.MaxBallSpeed + 1e-6);
            previousSpeed = ball.Speed;
        }

        Assert.Equal(PongSession.MaxBallSpeed, previousSpeed, precision: 3);
    }

    [Fact]
    public void ServePause_LastsPointNineSecondsAndLaunchesWithin18Degrees()
    {
        var session = new PongSession(new PongConfig(Seed: 2026));
        Assert.Equal(PongSession.ServeDelaySeconds, session.ServeTimer, precision: 6);
        Assert.Empty(session.GetSnapshot().Balls);

        int ticksBeforeRelease = (int)Math.Round(PongSession.ServeDelaySeconds / PongSession.FixedDt) - 2;
        for (int i = 0; i < ticksBeforeRelease; i++)
        {
            session.Step(new PongInput());
        }
        Assert.Empty(session.GetSnapshot().Balls);
        Assert.True(session.ServeTimer > 0.0);

        bool released = false;
        PongSnapshot? releasedSnap = null;
        for (int i = 0; i < 6; i++)
        {
            var snap = session.Step(new PongInput());
            if (snap.Balls.Count == 1)
            {
                released = true;
                releasedSnap = snap;
                break;
            }
        }

        Assert.True(released);
        var ball = Assert.Single(releasedSnap!.Balls);
        double angleDeg = Math.Abs(Math.Atan2(ball.Velocity.Y, Math.Abs(ball.Velocity.X)) * (180.0 / Math.PI));
        Assert.True(angleDeg <= 18.01, $"Serve angle {angleDeg:F2}° exceeds ±18°");
    }

    [Fact]
    public void ServeDirection_GoesTowardPlayerWhoConcededPoint()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, TargetScore: 5, Seed: 109));

        // Left scores (ball exits right wall -> Right conceded -> serve goes right +1).
        session.ForceBallStateForTest(new Vec2(PongSession.CourtWidth + 20.0, 360.0), new Vec2(500.0, 0.0));
        var snap1 = session.Step(new PongInput());
        Assert.Equal(1, snap1.LeftScore);
        Assert.Equal(1, snap1.NextServeDirection);
        Assert.Equal(PongSession.ServeDelaySeconds, snap1.ServeTimer, precision: 3);

        // Right scores (ball exits left wall -> Left conceded -> serve goes left -1).
        session.ForceBallStateForTest(new Vec2(-20.0, 360.0), new Vec2(-500.0, 0.0));
        var snap2 = session.Step(new PongInput());
        Assert.Equal(1, snap2.RightScore);
        Assert.Equal(-1, snap2.NextServeDirection);
    }

    [Fact]
    public void AiDifficulties_ScaleSpeedReactionAndErrorMonotonically()
    {
        var levels = new[] { AiDifficulty.Facil, AiDifficulty.Normal, AiDifficulty.Dificil, AiDifficulty.Maestro };
        for (int i = 0; i < levels.Length - 1; i++)
        {
            Assert.True(PongSession.GetAiMaxSpeedForTest(levels[i]) < PongSession.GetAiMaxSpeedForTest(levels[i + 1]));
            Assert.True(PongSession.GetAiReactionIntervalForTest(levels[i]) > PongSession.GetAiReactionIntervalForTest(levels[i + 1]));
            Assert.True(PongSession.GetAiErrorAmplitudeForTest(levels[i]) > PongSession.GetAiErrorAmplitudeForTest(levels[i + 1]));
        }
    }

    [Fact]
    public void AiIsFair_CannotTeleportAcrossCourtInSingleTick()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.OnePlayerVsAi, Difficulty: AiDifficulty.Maestro, Seed: 111));
        session.ForcePaddleStateForTest(360.0, 120.0);
        session.ForceBallStateForTest(new Vec2(900.0, 620.0), new Vec2(600.0, 0.0));

        double beforeY = session.GetSnapshot().RightPaddleY;
        var after = session.Step(new PongInput());
        double moved = Math.Abs(after.RightPaddleY - beforeY);
        double maxAllowed = (PongSession.GetAiMaxSpeedForTest(AiDifficulty.Maestro) * PongSession.FixedDt) + 1e-6;

        Assert.True(moved <= maxAllowed, $"AI moved {moved:F4} px in one tick, exceeding fair cap {maxAllowed:F4}");
    }

    [Fact]
    public void TwoPlayersLocal_MovesBothPaddlesSimultaneously()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 112));
        session.ForcePaddleStateForTest(360.0, 360.0);

        PongSnapshot snap = session.GetSnapshot();
        for (int i = 0; i < 30; i++)
        {
            snap = session.Step(new PongInput(LeftMove: -1.0, RightMove: 1.0));
        }

        Assert.True(snap.LeftPaddleY < 300.0);
        Assert.True(snap.RightPaddleY > 420.0);
    }

    [Fact]
    public void Modifier_BumpersCentrales_CreatesTwoBumpersAndDeflectsBall()
    {
        var session = new PongSession(new PongConfig(Modifier: PongModifier.BumpersCentrales, Seed: 113));
        var initialSnap = session.GetSnapshot();
        Assert.Equal(2, initialSnap.Bumpers.Count);

        var bumper = initialSnap.Bumpers[0];
        session.ForceBallStateForTest(
            new Vec2(bumper.Position.X - bumper.Radius - PongSession.BallRadius - 4.0, bumper.Position.Y),
            new Vec2(520.0, 0.0));

        bool bumperHit = false;
        PongSnapshot snap = initialSnap;
        for (int i = 0; i < 8; i++)
        {
            snap = session.Step(new PongInput());
            foreach (var ev in snap.Events)
            {
                if (ev.Type == PongEventType.BumperHit)
                {
                    bumperHit = true;
                }
            }
        }

        Assert.True(bumperHit, "Expected BumperHit event on central bumper collision");
        Assert.True(snap.Balls[0].Velocity.X < 0.0, "Expected elastic reflection back left");
    }

    [Fact]
    public void Modifier_MultibolaRally_SpawnsSecondBallAtEightHits()
    {
        var session = new PongSession(new PongConfig(
            Mode: PongMode.TwoPlayersLocal,
            Modifier: PongModifier.MultibolaRally,
            Seed: 114));

        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);
        session.ForceRallyForTest(7);
        session.ForceBallStateForTest(
            new Vec2(session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY),
            new Vec2(-500.0, 0.0));

        var snap = session.Step(new PongInput());

        Assert.Equal(8, snap.CurrentRally);
        Assert.Equal(2, snap.Balls.Count);
        Assert.Contains(snap.Events, e => e.Type == PongEventType.MultiballSpawned);
    }

    [Fact]
    public void Modifier_PalasEncogibles_ShrinksPaddlesWithSafeMinimum()
    {
        var session = new PongSession(new PongConfig(
            Mode: PongMode.TwoPlayersLocal,
            Modifier: PongModifier.PalasEncogibles,
            TargetScore: 15,
            Seed: 115));

        double initialHeight = session.GetSnapshot().LeftPaddleHeight;
        Assert.Equal(PongSession.BasePaddleHeight, initialHeight, precision: 6);

        // Trigger multiple points to shrink progressively.
        for (int p = 0; p < 12; p++)
        {
            session.ForceBallStateForTest(new Vec2(PongSession.CourtWidth + 20.0, 360.0), new Vec2(500.0, 0.0));
            session.Step(new PongInput());
        }

        var snap = session.GetSnapshot();
        Assert.True(snap.LeftPaddleHeight < initialHeight);
        Assert.Equal(PongSession.MinPaddleHeight, snap.LeftPaddleHeight, precision: 6);
        Assert.Equal(PongSession.MinPaddleHeight, snap.RightPaddleHeight, precision: 6);
    }

    [Fact]
    public void Modifier_ParedesPortal_WrapsTopAndBottomVertically()
    {
        var session = new PongSession(new PongConfig(Modifier: PongModifier.ParedesPortal, Seed: 116));

        // Crossing top edge should wrap to bottom keeping upward velocity.
        session.ForceBallStateForTest(new Vec2(640.0, PongSession.BallRadius + 1.0), new Vec2(420.0, -400.0));
        var snapTop = session.Step(new PongInput());
        Assert.True(snapTop.Balls[0].Position.Y > PongSession.CourtHeight * 0.75);
        Assert.True(snapTop.Balls[0].Velocity.Y < 0.0);
        Assert.Contains(snapTop.Events, e => e.Type == PongEventType.PortalWrap);

        // Crossing bottom edge should wrap to top keeping downward velocity.
        session.ForceBallStateForTest(new Vec2(640.0, PongSession.CourtHeight - PongSession.BallRadius - 1.0), new Vec2(420.0, 400.0));
        var snapBot = session.Step(new PongInput());
        Assert.True(snapBot.Balls[0].Position.Y < PongSession.CourtHeight * 0.25);
        Assert.True(snapBot.Balls[0].Velocity.Y > 0.0);
        Assert.Contains(snapBot.Events, e => e.Type == PongEventType.PortalWrap);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(11)]
    [InlineData(15)]
    public void TargetScores_5_7_11_15_AreSupportedAndFinishMatch(int targetScore)
    {
        var session = new PongSession(new PongConfig(
            Mode: PongMode.TwoPlayersLocal,
            TargetScore: targetScore,
            Seed: 117));

        session.ForceScoresForTest(targetScore - 1, 2);
        session.ForceBallStateForTest(new Vec2(PongSession.CourtWidth + 20.0, 360.0), new Vec2(500.0, 0.0));

        var snap = session.Step(new PongInput());
        Assert.True(snap.IsFinished);
        Assert.Equal(PongWinner.Left, snap.Winner);
        Assert.Equal(targetScore, snap.LeftScore);
        Assert.Contains(snap.Events, e => e.Type == PongEventType.MatchWon);
    }

    [Fact]
    public void BestRally_TracksLongestRallyAcrossPoints()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, TargetScore: 7, Seed: 118));
        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);

        for (int i = 0; i < 4; i++)
        {
            session.ForceBallStateForTest(
                new Vec2(session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY),
                new Vec2(-500.0, 0.0));
            session.Step(new PongInput());
        }
        Assert.Equal(4, session.CurrentRally);
        Assert.Equal(4, session.BestRally);

        // Score a point -> CurrentRally resets, BestRally stays 4.
        session.ForceBallStateForTest(new Vec2(-20.0, 360.0), new Vec2(-500.0, 0.0));
        var snap = session.Step(new PongInput());
        Assert.Equal(0, snap.CurrentRally);
        Assert.Equal(4, snap.BestRally);
    }

    [Fact]
    public void Determinism_SameSeedAndInputsProduceIdenticalSnapshot()
    {
        var config = new PongConfig(Mode: PongMode.OnePlayerVsAi, Difficulty: AiDifficulty.Dificil, TargetScore: 7, Modifier: PongModifier.BumpersCentrales, Seed: 9999);
        var a = new PongSession(config);
        var b = new PongSession(config);

        for (int i = 0; i < 360; i++)
        {
            var input = new PongInput(LeftMove: Math.Sin(i * 0.05) >= 0.0 ? 1.0 : -1.0);
            a.Step(input);
            b.Step(input);
        }

        var sa = a.GetSnapshot();
        var sb = b.GetSnapshot();

        Assert.Equal(sa.LeftScore, sb.LeftScore);
        Assert.Equal(sa.RightScore, sb.RightScore);
        Assert.Equal(sa.LeftPaddleY, sb.LeftPaddleY, precision: 9);
        Assert.Equal(sa.RightPaddleY, sb.RightPaddleY, precision: 9);
        Assert.Equal(sa.Balls.Count, sb.Balls.Count);
        for (int i = 0; i < sa.Balls.Count; i++)
        {
            Assert.Equal(sa.Balls[i].Position.X, sb.Balls[i].Position.X, precision: 9);
            Assert.Equal(sa.Balls[i].Position.Y, sb.Balls[i].Position.Y, precision: 9);
            Assert.Equal(sa.Balls[i].Velocity.X, sb.Balls[i].Velocity.X, precision: 9);
            Assert.Equal(sa.Balls[i].Velocity.Y, sb.Balls[i].Velocity.Y, precision: 9);
            Assert.Equal(sa.Balls[i].Spin, sb.Balls[i].Spin, precision: 9);
        }
    }

    [Fact]
    public void BuildSummary_ReportsFinalStatsAndWinnerAccurately()
    {
        var session = new PongSession(new PongConfig(
            Mode: PongMode.OnePlayerVsAi,
            Difficulty: AiDifficulty.Facil,
            TargetScore: 5,
            Modifier: PongModifier.MultibolaRally,
            Seed: 120));

        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);
        session.ForceRallyForTest(7);
        session.ForceBallStateForTest(
            new Vec2(session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY),
            new Vec2(-500.0, 0.0));
        session.Step(new PongInput());

        session.ForceScoresForTest(2, 4);
        session.ForceBallStateForTest(new Vec2(-20.0, 360.0), new Vec2(-500.0, 0.0));
        session.Step(new PongInput());

        PongSummary summary = session.BuildSummary();
        Assert.Equal(PongMode.OnePlayerVsAi, summary.Mode);
        Assert.Equal(AiDifficulty.Facil, summary.Difficulty);
        Assert.Equal(PongModifier.MultibolaRally, summary.Modifier);
        Assert.Equal(5, summary.TargetScore);
        Assert.Equal(2, summary.LeftScore);
        Assert.Equal(5, summary.RightScore);
        Assert.Equal(PongWinner.Right, summary.Winner);
        Assert.Equal(8, summary.BestRally);
        Assert.Equal(1, summary.TotalPaddleHits);
        Assert.Equal(1, summary.MultiballActivations);
        Assert.Equal(120, summary.Seed);
    }

    [Fact]
    public void SubStepping_HighSpeedBallDoesNotTunnelThroughPaddle()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 121));
        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);
        session.ForceBallStateForTest(
            new Vec2(session.RightPaddleX - (PongSession.PaddleWidth * 0.5) - PongSession.BallRadius - 2.0, paddleY),
            new Vec2(PongSession.MaxBallSpeed, 0.0));

        var snap = session.Step(new PongInput(), dt: 0.025);
        var ball = Assert.Single(snap.Balls);
        Assert.True(ball.Velocity.X < 0.0, "High-speed ball should bounce instead of tunneling");
        Assert.Equal(0, snap.LeftScore);
    }

    [Fact]
    public void Multiball_ScoringOneBallKeepsOtherActiveUntilGoal()
    {
        var session = new PongSession(new PongConfig(
            Mode: PongMode.TwoPlayersLocal,
            Modifier: PongModifier.MultibolaRally,
            TargetScore: 7,
            Seed: 122));

        double paddleY = PongSession.CourtHeight * 0.5;
        session.ForcePaddleStateForTest(paddleY, paddleY);
        session.ForceRallyForTest(7);
        session.ForceBallStateForTest(
            new Vec2(session.LeftPaddleX + (PongSession.PaddleWidth * 0.5) + PongSession.BallRadius + 1.5, paddleY),
            new Vec2(-500.0, 0.0));

        var afterSpawn = session.Step(new PongInput());
        Assert.Equal(2, afterSpawn.Balls.Count);

        // Let simulation run until one ball scores.
        bool oneScored = false;
        PongSnapshot snap = afterSpawn;
        for (int i = 0; i < 400; i++)
        {
            snap = session.Step(new PongInput());
            if (snap.LeftScore + snap.RightScore == 1)
            {
                oneScored = true;
                break;
            }
        }

        Assert.True(oneScored);
        Assert.Equal(1, snap.Balls.Count);
        Assert.Equal(0.0, snap.ServeTimer, precision: 6);
    }

    [Fact]
    public void TournamentOpponents_HasFourProgressiveRivalsInOrder()
    {
        var rivals = PongSession.TournamentOpponents;
        Assert.Equal(4, rivals.Count);
        Assert.Equal("Cadete", rivals[0].Name);
        Assert.Equal("Rápido", rivals[1].Name);
        Assert.Equal("Efecto", rivals[2].Name);
        Assert.Equal("Maestro", rivals[3].Name);

        for (int i = 0; i < rivals.Count; i++)
        {
            Assert.Equal(i, rivals[i].Stage);
            Assert.Equal((AiDifficulty)i, rivals[i].Difficulty);
            Assert.False(string.IsNullOrWhiteSpace(rivals[i].Title));
        }
    }

    [Fact]
    public void SetTournamentStage_ClampsIndexAndAppliesOpponentConfigAndBumpers()
    {
        var session = new PongSession(new PongConfig(Mode: PongMode.TwoPlayersLocal, Seed: 2027));

        var first = session.SetTournamentStage(-5);
        Assert.Equal(0, session.TournamentStage);
        Assert.Equal("Cadete", first.Name);
        Assert.Equal(PongMode.OnePlayerVsAi, session.Config.Mode);
        Assert.Equal(AiDifficulty.Facil, session.Config.Difficulty);
        Assert.Empty(session.GetSnapshot().Bumpers);

        var second = session.SetTournamentStage(1);
        Assert.Equal(1, session.TournamentStage);
        Assert.Equal("Rápido", second.Name);
        Assert.Equal(PongModifier.BumpersCentrales, session.Config.Modifier);
        Assert.Equal(2, session.GetSnapshot().Bumpers.Count);

        var last = session.SetTournamentStage(99);
        Assert.Equal(3, session.TournamentStage);
        Assert.Equal("Maestro", last.Name);
        Assert.Equal(AiDifficulty.Maestro, session.Config.Difficulty);
        Assert.Equal(11, session.GetSnapshot().TargetScore);
        Assert.Empty(session.GetSnapshot().Bumpers);
    }
}
