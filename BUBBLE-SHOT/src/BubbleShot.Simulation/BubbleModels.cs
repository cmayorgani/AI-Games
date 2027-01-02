using System.Collections.Generic;

namespace BubbleShot.Simulation;

public enum BubbleShotMode
{
    Puzzle,
    Infinito,
    Versus2P
}

public enum AimGuideMode
{
    Completa,
    UnRebote,
    Corta
}

public enum BubbleColor
{
    Ruby,
    Sapphire,
    Emerald,
    Amber,
    Amethyst,
    Cyan
}

public enum BubbleKind
{
    Normal,
    Bomb,
    Rainbow,
    LaserRow,
    ColorEraser,
    Stone
}

public enum SpecialBubbleKind
{
    None = 0,
    Bomb = 1,
    Rainbow = 2
}

public enum GamePhase
{
    Playing,
    LevelCleared,
    Victory,
    GameOver
}

public enum BubbleShotAudioEvent
{
    Shoot,
    WallBounce,
    Snap,
    Pop,
    Avalanche,
    BombBlast,
    LaserRow,
    ColorErase,
    Swap,
    CeilingDrop,
    SpecialReady,
    LevelClear,
    Victory,
    GameOver
}

public readonly record struct GridCoord(int Row, int Col);

public readonly record struct BubbleCell(BubbleColor Color, BubbleKind Kind)
{
    public bool IsDestructible => Kind != BubbleKind.Stone;

    public SpecialBubbleKind SpecialKind => Kind switch
    {
        BubbleKind.Bomb => SpecialBubbleKind.Bomb,
        BubbleKind.Rainbow => SpecialBubbleKind.Rainbow,
        _ => SpecialBubbleKind.None
    };
}

public readonly record struct ActiveProjectile(
    Vec2 Position,
    Vec2 Velocity,
    BubbleCell Bubble,
    int WallBounces);

public readonly record struct FallingBubble(
    Vec2 Position,
    Vec2 Velocity,
    BubbleCell Bubble,
    double Rotation);

public readonly record struct PopParticleEvent(
    Vec2 Position,
    BubbleColor Color,
    BubbleKind Kind,
    bool IsAvalanche,
    bool IsBlast);

public readonly record struct AimPreview(
    IReadOnlyList<Vec2> Points,
    int BounceCount,
    GridCoord? LandingCell,
    Vec2? LandingCenter);

public sealed record BubbleShotConfig
{
    public BubbleShotMode Mode { get; init; } = BubbleShotMode.Puzzle;
    public int StartLevel { get; init; } = 1;
    public int Seed { get; init; } = 2026;
    public AimGuideMode AimGuide { get; init; } = AimGuideMode.Completa;
    public int InfiniteDropShots { get; init; } = 7;
}

public readonly record struct BubbleShotInput(
    double AimDeltaDegrees,
    double? DirectAimDegrees,
    bool FirePressed,
    bool SwapPressed);

public sealed record BubbleShotSnapshot(
    GamePhase Phase,
    BubbleShotMode Mode,
    int LevelNumber,
    string LevelName,
    string LevelChapter,
    int TotalLevels,
    int Score,
    int BestScore,
    int Streak,
    int MaxStreak,
    int ShotsFired,
    int ShotsUntilDrop,
    int DropInterval,
    int CeilingDropCount,
    double CeilingOffsetY,
    int TopRowParity,
    double DangerLineY,
    bool DangerWarning,
    double AimAngleDegrees,
    Vec2 CannonPosition,
    BubbleCell CurrentBubble,
    BubbleCell NextBubble,
    ActiveProjectile? Projectile,
    AimPreview AimPreview,
    double SpecialMeter,
    int BubblesPopped,
    int BubblesDropped,
    int MaxAvalanche,
    int BankShotsLanded,
    int RowsRemaining,
    IReadOnlyDictionary<GridCoord, BubbleCell> Grid,
    IReadOnlyList<FallingBubble> FallingBubbles,
    IReadOnlyList<PopParticleEvent> PopEvents,
    IReadOnlyList<BubbleShotAudioEvent> AudioEvents,
    double LastLaserRowY,
    double LaserFlashTimer,
    Vec2 LastBlastPosition,
    double BlastFlashTimer,
    int PendingAttackBubbles = 0,
    int AttackSent = 0);

public sealed record BubbleShotSummary(
    bool IsVictory,
    bool IsLevelClear,
    BubbleShotMode Mode,
    int LevelReached,
    string LevelName,
    int Score,
    int MaxStreak,
    int MaxAvalanche,
    int BankShotsLanded,
    int BubblesPopped,
    int BubblesDropped,
    int ShotsFired);
