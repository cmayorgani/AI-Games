using System;
using System.Collections.Generic;

namespace Pong.Simulation;

public enum PongMode
{
    OnePlayerVsAi = 0,
    TwoPlayersLocal = 1
}

public enum AiDifficulty
{
    Facil = 0,
    Normal = 1,
    Dificil = 2,
    Maestro = 3
}

public enum PongModifier
{
    ClasicoPuro = 0,
    BumpersCentrales = 1,
    MultibolaRally = 2,
    PalasEncogibles = 3,
    ParedesPortal = 4
}

public enum PongWinner
{
    None = 0,
    Left = 1,
    Right = 2
}

public enum PongEventType
{
    PaddleHitLeft = 0,
    PaddleHitRight = 1,
    WallBounce = 2,
    PortalWrap = 3,
    BumperHit = 4,
    MultiballSpawned = 5,
    PointScoredLeft = 6,
    PointScoredRight = 7,
    ServeReleased = 8,
    MatchWon = 9
}

public readonly record struct PongInput(
    double LeftMove = 0.0,
    double RightMove = 0.0);

public sealed record PongBallSnapshot(
    int Id,
    Vec2 Position,
    Vec2 Velocity,
    double Radius,
    double Spin,
    double Speed);

public sealed record PongBumperSnapshot(
    Vec2 Position,
    double Radius,
    double FlashTimer);

public sealed record PongEvent(
    PongEventType Type,
    Vec2 Position,
    double Intensity = 1.0,
    double Spin = 0.0);

public sealed record PongConfig(
    PongMode Mode = PongMode.OnePlayerVsAi,
    AiDifficulty Difficulty = AiDifficulty.Normal,
    int TargetScore = 7,
    PongModifier Modifier = PongModifier.ClasicoPuro,
    int Seed = 2026)
{
    public static readonly int[] AllowedTargetScores = { 5, 7, 11, 15 };

    public int NormalizedTargetScore()
    {
        return TargetScore switch
        {
            5 or 7 or 11 or 15 => TargetScore,
            _ => Math.Clamp(TargetScore, 1, 99)
        };
    }
}

public sealed record PongSnapshot(
    double CourtWidth,
    double CourtHeight,
    PongMode Mode,
    AiDifficulty Difficulty,
    PongModifier Modifier,
    int TargetScore,
    int LeftScore,
    int RightScore,
    double LeftPaddleY,
    double LeftPaddleHeight,
    double LeftPaddleVelocity,
    double RightPaddleY,
    double RightPaddleHeight,
    double RightPaddleVelocity,
    double PaddleWidth,
    double LeftPaddleX,
    double RightPaddleX,
    int CurrentRally,
    int BestRally,
    double ServeTimer,
    int NextServeDirection,
    bool IsFinished,
    PongWinner Winner,
    double ElapsedSeconds,
    IReadOnlyList<PongBallSnapshot> Balls,
    IReadOnlyList<PongBumperSnapshot> Bumpers,
    IReadOnlyList<PongEvent> Events);

public sealed record TournamentOpponent(
    int Stage,
    string Name,
    string Title,
    AiDifficulty Difficulty,
    PongModifier Modifier,
    int TargetScore);

public sealed record PongSummary(
    PongMode Mode,
    AiDifficulty Difficulty,
    PongModifier Modifier,
    int TargetScore,
    int LeftScore,
    int RightScore,
    PongWinner Winner,
    int BestRally,
    int TotalPaddleHits,
    int MultiballActivations,
    double DurationSeconds,
    int Seed);
