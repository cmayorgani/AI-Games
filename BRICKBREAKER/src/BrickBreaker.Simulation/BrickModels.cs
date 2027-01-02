namespace BrickBreaker.Simulation;

public enum BrickKind
{
    Standard = 0,
    Armored = 1,
    Indestructible = 2,
    Explosive = 3,
    PowerBrick = 4
}

public enum CapsuleKind
{
    Multiball = 0,
    Laser = 1,
    Catch = 2,
    Expand = 3,
    Slow = 4,
    Fireball = 5,
    ExtraLife = 6
}

public static class CapsuleExtensions
{
    public static string ShortCode(this CapsuleKind kind) => kind switch
    {
        CapsuleKind.Multiball => "M",
        CapsuleKind.Laser => "L",
        CapsuleKind.Catch => "C",
        CapsuleKind.Expand => "W",
        CapsuleKind.Slow => "S",
        CapsuleKind.Fireball => "F",
        CapsuleKind.ExtraLife => "E",
        _ => "?"
    };

    public static string DisplayName(this CapsuleKind kind) => kind switch
    {
        CapsuleKind.Multiball => "Multibola (x3)",
        CapsuleKind.Laser => "Cañón Láser",
        CapsuleKind.Catch => "Atrapar Bola",
        CapsuleKind.Expand => "Paleta Ancha",
        CapsuleKind.Slow => "Cámara Lenta",
        CapsuleKind.Fireball => "Bola de Fuego (8s)",
        CapsuleKind.ExtraLife => "Vida Extra (+1)",
        _ => "Cápsula"
    };
}

public enum SessionPhase
{
    Playing = 0,
    LevelCleared = 1,
    Victory = 2,
    GameOver = 3
}

public enum GameEventKind
{
    WallBounce = 0,
    PaddleBounce = 1,
    BrickHit = 2,
    BrickDestroyed = 3,
    BrickExploded = 4,
    IndestructibleHit = 5,
    CapsuleSpawned = 6,
    CapsuleCaught = 7,
    LaserFired = 8,
    BallLaunched = 9,
    BallLost = 10,
    LifeLost = 11,
    ExtraLife = 12,
    LevelCleared = 13,
    Victory = 14,
    GameOver = 15,
    ComboMilestone = 16
}

public sealed record GameEvent(
    GameEventKind Kind,
    int Row,
    double Intensity,
    Vec2 Position,
    string Text = "");

public sealed record BrickDef(
    int Col,
    int Row,
    BrickKind Kind,
    int MaxHp,
    CapsuleKind? ForcedCapsule = null,
    bool IsBoss = false);

public sealed record LevelDef(
    int Number,
    string Name,
    string Description,
    int Cols,
    int Rows,
    IReadOnlyList<BrickDef> Bricks);

public sealed class BrickState
{
    public int Id { get; init; }
    public int Col { get; init; }
    public int Row { get; init; }
    public BrickKind Kind { get; init; }
    public int MaxHp { get; init; }
    public int Hp { get; set; }
    public CapsuleKind? ForcedCapsule { get; init; }
    public bool IsBoss { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public double HitFlash { get; set; }
    public bool Alive { get; set; } = true;

    public bool IsDestructible => Kind != BrickKind.Indestructible;
    public int DamageStage => MaxHp <= 1 ? 0 : Math.Clamp(MaxHp - Hp, 0, MaxHp - 1);
    public Vec2 Center => new(X + Width * 0.5, Y + Height * 0.5);
}

public sealed class BallState
{
    public int Id { get; init; }
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public double Radius { get; set; }
    public bool StuckToPaddle { get; set; }
    public double StuckOffsetX { get; set; }
    public List<Vec2> Trail { get; } = new(14);
}

public sealed class CapsuleState
{
    public int Id { get; init; }
    public CapsuleKind Kind { get; init; }
    public Vec2 Position { get; set; }
    public double SpeedY { get; init; }
    public double Radius { get; init; } = 13.0;
    public bool Alive { get; set; } = true;
}

public sealed class LaserBolt
{
    public Vec2 Position { get; set; }
    public double SpeedY { get; init; }
    public bool Alive { get; set; } = true;
}

public sealed class ParticleState
{
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public double Life { get; set; }
    public double MaxLife { get; init; }
    public double Size { get; init; }
    public int RowColorIndex { get; init; }
    public bool IsFire { get; init; }
}

public readonly record struct BrickBreakerInput(
    double MoveAxis = 0.0,
    bool LaunchOrFirePressed = false,
    bool LaunchOrFireHeld = false,
    double? MouseTargetX = null);

public sealed record BrickSnapshot(
    int Id,
    int Col,
    int Row,
    BrickKind Kind,
    int Hp,
    int MaxHp,
    double X,
    double Y,
    double Width,
    double Height,
    double HitFlash,
    bool IsBoss = false);

public sealed record BallSnapshot(
    int Id,
    Vec2 Position,
    Vec2 Velocity,
    double Radius,
    bool StuckToPaddle,
    IReadOnlyList<Vec2> Trail);

public sealed record CapsuleSnapshot(
    int Id,
    CapsuleKind Kind,
    Vec2 Position,
    double Radius);

public sealed record LaserSnapshot(Vec2 Position);

public sealed record ParticleSnapshot(
    Vec2 Position,
    double NormalizedLife,
    double Size,
    int RowColorIndex,
    bool IsFire);

public sealed record BrickBreakerSnapshot(
    double ArenaWidth,
    double ArenaHeight,
    int LevelNumber,
    string LevelName,
    int TotalLevels,
    SessionPhase Phase,
    bool Paused,
    int Score,
    int HighScore,
    int Lives,
    int ComboCount,
    int ComboMultiplier,
    int DestructibleRemaining,
    double PaddleCenterX,
    double PaddleY,
    double PaddleWidth,
    double PaddleHeight,
    double LaserRemaining,
    double CatchRemaining,
    double ExpandRemaining,
    double SlowRemaining,
    double FireballRemaining,
    double ScreenShake,
    int Seed,
    IReadOnlyList<BrickSnapshot> Bricks,
    IReadOnlyList<BallSnapshot> Balls,
    IReadOnlyList<CapsuleSnapshot> Capsules,
    IReadOnlyList<LaserSnapshot> Lasers,
    IReadOnlyList<ParticleSnapshot> Particles,
    int BossHp = 0,
    int BossMaxHp = 0);

public sealed record BrickBreakerSummary(
    bool IsVictory,
    string EndReason,
    int LevelReached,
    int LevelsCleared,
    int FinalScore,
    int HighScore,
    bool IsNewHighScore,
    int Seed,
    double ElapsedSeconds,
    int BricksDestroyed,
    int MaxCombo,
    int CapsulesCollected,
    int ExtraLivesEarned,
    int LasersFired,
    int ExplosionsTriggered);
