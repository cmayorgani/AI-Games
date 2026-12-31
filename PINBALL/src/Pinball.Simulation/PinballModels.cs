namespace Pinball.Simulation;

public sealed class BallState
{
    public const int MaxTrailPoints = 18;

    public int Id { get; init; }
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public double Radius { get; set; } = 13.0;
    public List<Vec2> Trail { get; } = new(MaxTrailPoints);
    public bool Active { get; set; } = true;
    public bool InShooterLane { get; set; }
    public double SleepTimer { get; set; }
    public int TrailAccumulator { get; set; }

    public void RecordTrailPoint()
    {
        Trail.Add(Position);
        if (Trail.Count > MaxTrailPoints)
        {
            Trail.RemoveAt(0);
        }
    }

    public void ClearTrail() => Trail.Clear();
}

public sealed record WallSegment(
    Vec2 A,
    Vec2 B,
    double Restitution = 0.55,
    Vec2? OneWayNormal = null,
    bool IsDecorativeGate = false);

public sealed class FlipperState
{
    public string Id { get; init; } = "";
    public Vec2 Pivot { get; init; }
    public double Length { get; init; }
    public double Radius { get; init; }
    public double RestAngle { get; init; }
    public double ActiveAngle { get; init; }
    public double CurrentAngle { get; set; }
    public double AngularVelocity { get; set; }
    public bool IsLeft { get; init; }
    public bool IsPressed { get; set; }
    public double UpSpeed { get; init; } = 23.0;
    public double DownSpeed { get; init; } = 13.0;

    public Vec2 Tip => Pivot + new Vec2(Math.Cos(CurrentAngle), Math.Sin(CurrentAngle)) * Length;
}

public sealed class PopBumper
{
    public string Id { get; init; } = "";
    public Vec2 Position { get; init; }
    public double Radius { get; init; } = 28.0;
    public double KickSpeed { get; init; } = 540.0;
    public int BasePoints { get; init; } = 100;
    public double FlashTimer { get; set; }
}

public sealed class Slingshot
{
    public string Id { get; init; } = "";
    public Vec2 A { get; init; }
    public Vec2 B { get; init; }
    public Vec2 C { get; init; }
    /// <summary>Normal unitaria hacia fuera de la cara activa (A -> C).</summary>
    public Vec2 ActiveNormal { get; init; }
    public double KickSpeed { get; init; } = 580.0;
    public int BasePoints { get; init; } = 150;
    public double FlashTimer { get; set; }
}

public sealed class DropTarget
{
    public string Id { get; init; } = "";
    public int Index { get; init; }
    public Vec2 A { get; init; }
    public Vec2 B { get; init; }
    public Vec2 Normal { get; init; }
    public int BasePoints { get; init; } = 250;
    public bool IsDown { get; set; }
    public double FlashTimer { get; set; }
}

public sealed class RolloverLane
{
    public string Id { get; init; } = "";
    public char Label { get; init; }
    public Vec2 Position { get; init; }
    public double Radius { get; init; } = 18.0;
    public bool IsLit { get; set; }
    public double FlashTimer { get; set; }
    public double CooldownTimer { get; set; }
}

public sealed class TableDefinition
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public double Width { get; init; } = 600.0;
    public double Height { get; init; } = 960.0;
    public double Gravity { get; init; } = 620.0;
    public double AirDrag { get; init; } = 0.04;
    public double MaxBallSpeed { get; init; } = 1950.0;
    public double BallRadius { get; init; } = 13.0;
    public double ShooterLaneX { get; init; } = 532.0;
    public Vec2 PlungerSpawn { get; init; } = new(554.0, 875.0);
    public double PlungerMinSpeed { get; init; } = 620.0;
    public double PlungerMaxSpeed { get; init; } = 1720.0;
    public double DrainY { get; init; } = 945.0;
    public double SkillShotSpeedMin { get; init; } = 0.72;
    public double SkillShotSpeedMax { get; init; } = 0.88;
    public double FlipperLength { get; init; } = 74.0;
    public double FlipperRadius { get; init; } = 9.0;
    public double FlipperRestAngleOffset { get; init; } = 0.44;
    public double FlipperActiveAngleOffset { get; init; } = -0.56;
    public double BumperKickScale { get; init; } = 1.0;
    public double SlingshotKickScale { get; init; } = 1.0;
    public Vec2 LeftFlipperPivot { get; init; } = new(172.0, 800.0);
    public Vec2 RightFlipperPivot { get; init; } = new(380.0, 800.0);
    public Vec2 MultiballSpawn { get; init; } = new(276.0, 235.0);
    public string RecommendedPalette { get; init; } = "neon";

    public List<WallSegment> Walls { get; init; } = new();
    public List<PopBumper> BumperTemplates { get; init; } = new();
    public List<Slingshot> SlingshotTemplates { get; init; } = new();
    public List<DropTarget> DropTargetTemplates { get; init; } = new();
    public List<RolloverLane> RolloverTemplates { get; init; } = new();

    public FlipperState CreateLeftFlipper() => new()
    {
        Id = "L",
        Pivot = LeftFlipperPivot,
        Length = FlipperLength,
        Radius = FlipperRadius,
        RestAngle = FlipperRestAngleOffset,
        ActiveAngle = FlipperActiveAngleOffset,
        CurrentAngle = FlipperRestAngleOffset,
        IsLeft = true
    };

    public FlipperState CreateRightFlipper() => new()
    {
        Id = "R",
        Pivot = RightFlipperPivot,
        Length = FlipperLength,
        Radius = FlipperRadius,
        RestAngle = Math.PI - FlipperRestAngleOffset,
        ActiveAngle = Math.PI - FlipperActiveAngleOffset,
        CurrentAngle = Math.PI - FlipperRestAngleOffset,
        IsLeft = false
    };
}

public enum PinballEventKind
{
    Launch,
    FlipperUp,
    BumperHit,
    SlingshotHit,
    DropTargetHit,
    DropBankComplete,
    RolloverLit,
    RolloverComplete,
    MultiballStart,
    Jackpot,
    BallSaved,
    KickbackFired,
    ExtraBall,
    NudgeWarning,
    Tilt,
    BallDrained,
    GameOver,
    SkillShot
}

public sealed record PinballEvent(PinballEventKind Kind, string Message, long Points = 0, double Timestamp = 0.0);

public sealed record PinballSummary(
    string TableId,
    string TableName,
    int Seed,
    long FinalScore,
    long HighScore,
    int BallsPlayed,
    int MaxMultiplier,
    int BumperHits,
    int DropBanksCompleted,
    int MultiballsTriggered,
    int RolloversCompleted,
    int BallSaves,
    int Tilts,
    double ElapsedSeconds,
    IReadOnlyList<string> Highlights,
    int KickbacksTriggered = 0);
