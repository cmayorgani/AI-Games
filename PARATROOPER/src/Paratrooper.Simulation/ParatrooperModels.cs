namespace Paratrooper.Simulation;

public enum ParatrooperMode
{
    Clasico1982,
    TacticoModerno
}

public enum GamePhase
{
    Playing,
    GameOver
}

public enum SkyCycle
{
    Dia,
    Atardecer,
    NocheRadar
}

public enum PowerUpType
{
    Flak,
    DobleCanon,
    Escudo
}

public enum TurretSide
{
    Left,
    Right
}

public enum PyramidPhase
{
    None,
    Climbing,
    Completed
}

public enum ParatrooperAudioEvent
{
    Fire,
    FireFlak,
    HelicopterDestroyed,
    ParatrooperHit,
    ChuteCut,
    FallImpact,
    LandedCrushed,
    UnitLanded,
    PyramidAlarm,
    JetSiren,
    JetDestroyed,
    BombIntercepted,
    ShieldAbsorb,
    BaseDestroyed,
    PowerUpCollected,
    WaveCleared,
    GameOver
}

public sealed record Bullet(
    int Id,
    Vec2 Position,
    Vec2 Velocity,
    bool IsFlak,
    double LifeRemaining);

public sealed record Helicopter(
    int Id,
    Vec2 Position,
    double SpeedX,
    int Direction,
    double RotorPhase,
    double DropTimer,
    int DropsRemaining);

public sealed record ParatrooperUnit(
    int Id,
    Vec2 Position,
    double VelocityY,
    bool HasParachute,
    double FallStartY,
    double SwayPhase,
    bool IsFallingFast);

public sealed record JetBomber(
    int Id,
    Vec2 Position,
    double SpeedX,
    int Direction,
    bool HasDroppedBomb,
    double DropX);

public sealed record BombProjectile(
    int Id,
    Vec2 Position,
    Vec2 Velocity);

public sealed record LandedSoldier(
    int Id,
    TurretSide Side,
    double X,
    double Y);

public sealed record PowerUpDrop(
    int Id,
    PowerUpType Type,
    Vec2 Position,
    double VelocityY,
    double SwayPhase);

public sealed record ExplosionEvent(
    int Id,
    Vec2 Position,
    double Radius,
    double Age,
    double Duration,
    string Kind);

public sealed class ParatrooperConfig
{
    public ParatrooperMode Mode { get; init; } = ParatrooperMode.Clasico1982;
    public int Seed { get; init; } = 1982;
}

public readonly record struct ParatrooperInput(
    double AimDeltaDegrees,
    double? DirectAimDegrees,
    bool FirePressed);

public sealed record ParatrooperSnapshot(
    ParatrooperMode Mode,
    GamePhase Phase,
    SkyCycle Sky,
    int Wave,
    int WaveKills,
    int WaveTarget,
    int Score,
    int HighScore,
    int Lives,
    int MaxLives,
    int ComboMultiplier,
    double ComboTimer,
    double BarrelAngleDegrees,
    Vec2 TurretPivot,
    double GroundY,
    double ArenaWidth,
    double ArenaHeight,
    bool HasShield,
    double FlakRemaining,
    double DoubleCannonRemaining,
    PyramidPhase PyramidState,
    TurretSide? PyramidSide,
    double PyramidProgress,
    double ElapsedSeconds,
    IReadOnlyList<Bullet> Bullets,
    IReadOnlyList<Helicopter> Helicopters,
    IReadOnlyList<ParatrooperUnit> Paratroopers,
    IReadOnlyList<JetBomber> Jets,
    IReadOnlyList<BombProjectile> Bombs,
    IReadOnlyList<LandedSoldier> LeftLanded,
    IReadOnlyList<LandedSoldier> RightLanded,
    IReadOnlyList<PowerUpDrop> PowerUps,
    IReadOnlyList<ExplosionEvent> Explosions,
    IReadOnlyList<ParatrooperAudioEvent> AudioEvents,
    string StatusNote);

public sealed record ParatrooperSummary(
    ParatrooperMode Mode,
    int FinalScore,
    int WaveReached,
    SkyCycle FinalSky,
    int HelicoptersDestroyed,
    int ParatroopersDefeated,
    int ChutesCut,
    int LandedCrushed,
    int JetsDestroyed,
    int BombsIntercepted,
    int ShotsFired,
    int PowerUpsCollected,
    int MaxCombo,
    double SurvivalSeconds,
    string EndReason);
