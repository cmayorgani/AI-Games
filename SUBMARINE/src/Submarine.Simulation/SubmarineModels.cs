namespace Submarine.Simulation;

public enum SubEra
{
    Ww2,
    Moderno
}

public enum SubClassId
{
    TypeViiC,
    Gato,
    Type212A,
    LosAngeles688i,
    Kilo,
    Virginia
}

public enum TheaterId
{
    GiukGap,
    Gibraltar,
    NorthSea,
    NorwegianArctic,
    MalaccaStrait
}

public enum SubGameMode
{
    Academia,
    Misiones,
    PatrullaLibre
}

public enum RealismLevel
{
    SimulacionRealista,
    ArcadeTactico
}

public enum TelegraphSpeed
{
    Alto = 0,
    UnTercio = 1,
    DosTercios = 2,
    Estandar = 3,
    Flanco = 4
}

public enum ContactKind
{
    Mercante,
    Petrolero,
    Neutral,
    FragataAsw,
    DestructorAsw,
    SubmarinoEnemigo,
    Mina,
    Tempano,
    HelicopterAsw
}

public enum ContactAllegiance
{
    Enemigo,
    Neutral,
    Peligro
}

public enum TorpedoGuidance
{
    RectoWw2,
    FiloguiadoModerno
}

public enum SubAudioEvent
{
    SonarPing,
    PingEcho,
    DiveKlaxon,
    TorpedoLaunch,
    DecoyLaunch,
    HullCreak,
    Explosion,
    AlertAsw,
    DamageHit,
    MissionVictory,
    MissionFailure,
    CommandOk,
    CommandErr
}

public enum SessionOutcome
{
    EnCurso,
    Victoria,
    Derrota
}

public readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0.0, 0.0);

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);

    public double Length => Math.Sqrt((X * X) + (Y * Y));

    public Vec2 Normalized()
    {
        double len = Length;
        return len > 1e-9 ? new Vec2(X / len, Y / len) : Zero;
    }

    public double DistanceTo(Vec2 other) => (other - this).Length;

    /// <summary>Marcación en grados náuticos (0° = Norte / -Y, 90° = Este / +X).</summary>
    public double BearingDegreesTo(Vec2 target)
    {
        double dx = target.X - X;
        double dy = target.Y - Y;
        return NormalizeDegrees(Math.Atan2(dx, -dy) * (180.0 / Math.PI));
    }

    public static Vec2 FromBearingDegrees(double bearingDeg)
    {
        double rad = bearingDeg * (Math.PI / 180.0);
        return new Vec2(Math.Sin(rad), -Math.Cos(rad));
    }

    public static double NormalizeDegrees(double deg)
    {
        double m = deg % 360.0;
        return m < 0.0 ? m + 360.0 : m;
    }

    /// <summary>Diferencia angular más corta (-180°..+180°).</summary>
    public static double AngleDeltaDegrees(double currentDeg, double targetDeg)
    {
        double diff = NormalizeDegrees(targetDeg - currentDeg);
        return diff > 180.0 ? diff - 360.0 : diff;
    }
}

public sealed record SubmarineClassSpec(
    SubClassId Id,
    string Name,
    SubEra Era,
    bool IsNuclear,
    double MaxSpeedKnots,
    double SilentMaxKnots,
    double TestDepthMeters,
    double CrushDepthMeters,
    double BaseNoiseDb,
    int TubeCount,
    int TorpedoReserve,
    int DecoyReserve,
    TorpedoGuidance TorpedoGuidance,
    double TorpedoSpeedKnots,
    double TorpedoRangeMeters,
    bool HasSnorkel,
    double BatteryCapacityMinutes,
    double OxygenCapacityMinutes,
    double TurnRateDegPerSec,
    double DiveRateMetersPerSec,
    string Description);

public sealed record TheaterSpec(
    TheaterId Id,
    string Name,
    double SeabedDepthMeters,
    double ThermoclineTopMeters,
    double ThermoclineBottomMeters,
    double ThermoclineAttenuationDb,
    double AmbientNoiseDb,
    int SeaState,
    bool HasIcebergs,
    bool HasMines,
    bool HasNeutrals,
    string Description);

public sealed record MissionSpec(
    string Id,
    int Index,
    string Title,
    SubGameMode Mode,
    SubClassId DefaultClass,
    TheaterId Theater,
    string Briefing,
    string PrimaryObjectiveText,
    int RequiredEnemyKills,
    Vec2? ReachWaypointMeters,
    bool ProtectNeutrals,
    double TimeLimitSeconds);

public sealed record TorpedoTubeState(
    int TubeIndex,
    bool Loaded,
    double ReloadRemainingSeconds,
    int? ActiveWireTorpedoId);

public sealed record PlayerSubState(
    Vec2 Position,
    double HeadingDeg,
    double TargetHeadingDeg,
    double DepthMeters,
    double TargetDepthMeters,
    double SpeedKnots,
    TelegraphSpeed Telegraph,
    bool SilentRunning,
    bool SnorkelUp,
    bool PeriscopeUp,
    bool IsCavitating,
    double HullIntegrity,
    double FloodingPercent,
    bool BilgePumpsActive,
    double BatteryPercent,
    double OxygenPercent,
    double OwnNoiseDb,
    int TorpedoesInReserve,
    int DecoysRemaining,
    IReadOnlyList<TorpedoTubeState> Tubes,
    double ActivePingCooldown,
    double PeriscopeBearingDeg = 0.0,
    double BowIntegrity = 100.0,
    double ControlIntegrity = 100.0,
    double EngineIntegrity = 100.0,
    bool DamageControlActive = false);

public sealed record AcousticSignature(
    int BladeCount,
    double EstimatedRpm,
    string ClassHint);

public sealed record ContactState(
    int Id,
    string Designator,
    ContactKind Kind,
    ContactAllegiance Allegiance,
    string Name,
    Vec2 Position,
    double HeadingDeg,
    double SpeedKnots,
    double DepthMeters,
    bool Alive,
    double HullIntegrity,
    double RadiatedNoiseDb,
    bool IsAlerted,
    double ActiveSonarPingTimer,
    double WeaponCooldown,
    bool DetectedPassive,
    bool DetectedVisual,
    double LastBearingDeg,
    double TmaSolutionQuality,
    Vec2 EstimatedPosition,
    double EstimatedRangeMeters,
    double EstimatedHeadingDeg,
    double EstimatedSpeedKnots,
    double TimeSinceDetected);

public sealed record TorpedoEntity(
    int Id,
    bool FromPlayer,
    TorpedoGuidance Guidance,
    Vec2 Position,
    double HeadingDeg,
    double TargetHeadingDeg,
    double DepthMeters,
    double TargetDepthMeters,
    double SpeedKnots,
    double DistanceTraveledMeters,
    double MaxRangeMeters,
    bool WireConnected,
    bool HomingActive,
    int? LockedContactId,
    int? LockedDecoyId,
    bool Alive);

public sealed record DecoyEntity(
    int Id,
    Vec2 Position,
    double DepthMeters,
    double NoiseDb,
    double LifeRemainingSeconds);

public sealed record DepthChargeEntity(
    int Id,
    Vec2 Position,
    double DepthMeters,
    double DetonationDepthMeters,
    double SinkSpeedMps,
    bool Alive);

public sealed record WaterfallTrace(
    double TimeSeconds,
    double BearingDeg,
    double Strength,
    string Designator,
    bool IsTorpedoOrPing);

public sealed record LogEntry(
    double TimeSeconds,
    string Speaker,
    string Text,
    bool IsAlert);

public sealed record SubCommandResult(
    bool Accepted,
    string Message);

public sealed record SubmarineSnapshot(
    SubGameMode Mode,
    RealismLevel Realism,
    SessionOutcome Outcome,
    SubmarineClassSpec SubSpec,
    TheaterSpec Theater,
    MissionSpec? Mission,
    double ElapsedSeconds,
    double TimeScale,
    bool Paused,
    PlayerSubState Player,
    IReadOnlyList<ContactState> Contacts,
    IReadOnlyList<TorpedoEntity> Torpedoes,
    IReadOnlyList<DecoyEntity> Decoys,
    IReadOnlyList<DepthChargeEntity> DepthCharges,
    IReadOnlyList<WaterfallTrace> WaterfallTraces,
    IReadOnlyList<LogEntry> Log,
    IReadOnlyList<SubAudioEvent> AudioEvents,
    int EnemyKills,
    int RequiredKills,
    int NeutralsSunk,
    int TorpedoesFired,
    string ObjectiveStatus);

public sealed record SubmarineSummary(
    SessionOutcome Outcome,
    string Title,
    string Reason,
    string SubClassName,
    string TheaterName,
    double ElapsedSeconds,
    int EnemyKills,
    int NeutralsSunk,
    int TorpedoesFired,
    int TorpedoesHit,
    int DecoysDeployed,
    int PingsEmitted,
    double FinalHullIntegrity,
    int Score);
