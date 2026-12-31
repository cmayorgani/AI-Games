namespace CarrierOps.Simulation;

public enum CarrierClassId
{
    NimitzCvn68,
    FordCvn78,
    QueenElizabethR08
}

public enum LaunchSystem
{
    SteamCatobar,
    EmalsCatobar,
    SkiJumpStovl
}

public enum AircraftRole
{
    FighterCap,
    StealthStrike,
    Awacs,
    ElectronicWarfare,
    Tanker,
    AswHelo
}

public enum AircraftStatus
{
    Hangar,
    DeckParked,
    OnCatapult,
    Launching,
    Airborne,
    MarshalStack,
    FinalApproach,
    ArrestedRollout,
    BingoFuel,
    Lost
}

public enum CaseProcedure
{
    CaseI,
    CaseIII
}

public enum LsoGrade
{
    Ok3Wire,
    Ok,
    Fair,
    NoGrade,
    Bolter,
    WaveOff
}

public enum CarrierGameMode
{
    Academia,
    Misiones,
    Sandbox
}

public enum CarrierAudioEvent
{
    CatapultLaunch,
    ArrestorTrap,
    BolterAlert,
    WaveOffAlert,
    DeckFireAlarm,
    CombatAlert,
    SamLaunch,
    ThreatDestroyed,
    MissionWon,
    MissionLost,
    CommandOk,
    CommandErr
}

public enum CarrierOutcome
{
    EnCurso,
    Victoria,
    Derrota
}

public readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0, 0);
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
    public double Length => Math.Sqrt((X * X) + (Y * Y));
    public double DistanceTo(Vec2 other) => (other - this).Length;

    public static double NormalizeDeg(double deg)
    {
        double m = deg % 360.0;
        return m < 0.0 ? m + 360.0 : m;
    }

    public static double AngleDeltaDeg(double current, double target)
    {
        double diff = NormalizeDeg(target - current);
        return diff > 180.0 ? diff - 360.0 : diff;
    }

    public static Vec2 FromHeadingDeg(double deg)
    {
        double r = deg * (Math.PI / 180.0);
        return new Vec2(Math.Sin(r), -Math.Cos(r));
    }
}

public sealed record CarrierClassSpec(
    CarrierClassId Id,
    string Name,
    LaunchSystem System,
    int CatapultCount,
    int ArrestorWireCount,
    double CatapultReloadSeconds,
    double MaxSpeedKnots,
    double DeckLengthMeters,
    int HangarCapacity,
    string Description);

public sealed record AircraftTypeSpec(
    AircraftRole Role,
    string Code,
    string Name,
    double FuelMinutesMax,
    double BingoFuelMinutes,
    double CruiseSpeedKnots,
    double ApproachSpeedKnots,
    bool RequiresCatapult,
    string Description);

public sealed record MissionSpec(
    string Id,
    string Title,
    CarrierGameMode Mode,
    CarrierClassId DefaultCarrier,
    CaseProcedure CaseMode,
    double AmbientWindDeg,
    double AmbientWindKnots,
    double SeaPitchAmplitudeDeg,
    int RequiredLaunches,
    int RequiredRecoveries,
    int RequiredThreatKills,
    bool SpawnFireEvent,
    double TimeLimitSeconds,
    string ObjectiveText);

public sealed record CatapultState(
    int Number,
    bool Available,
    double ReloadRemainingSec,
    int? LoadedAircraftId);

public sealed record CarrierAircraft(
    int Id,
    string Callsign,
    AircraftRole Role,
    AircraftStatus Status,
    int? CatapultNumber,
    double FuelMinutes,
    double DistanceNm,
    double BearingDeg,
    double AltitudeFeet,
    double GlideslopeError,
    double LineupError,
    double DeckTimerSec,
    LsoGrade? LastGrade,
    int? CaughtWire);

public sealed record ThreatContact(
    int Id,
    string Designator,
    string Kind,
    Vec2 PositionNm,
    double HeadingDeg,
    double SpeedKnots,
    bool Alive);

public sealed record CarrierCommandResult(bool Accepted, string Message);

public sealed record CarrierSnapshot(
    CarrierGameMode Mode,
    CarrierOutcome Outcome,
    CarrierClassSpec CarrierSpec,
    MissionSpec? Mission,
    CaseProcedure CaseMode,
    double ElapsedSeconds,
    double TimeScale,
    bool Paused,
    double ShipHeadingDeg,
    double TargetShipHeadingDeg,
    double ShipSpeedKnots,
    double TargetShipSpeedKnots,
    double AmbientWindDeg,
    double AmbientWindKnots,
    double WindOverDeckKnots,
    double CrosswindKnots,
    double DeckPitchDeg,
    bool DeckFireActive,
    bool RecoveryDeckBlocked,
    bool SamDefenseReady,
    double SamCooldownSec,
    int AwacsBonusRangeNm,
    int LaunchesCompleted,
    int RecoveriesCompleted,
    int Perfect3Wires,
    int BoltersCount,
    int WaveOffsCount,
    int ThreatsDestroyed,
    IReadOnlyList<CatapultState> Catapults,
    IReadOnlyList<CarrierAircraft> Aircraft,
    IReadOnlyList<ThreatContact> Threats,
    IReadOnlyList<string> Log,
    IReadOnlyList<CarrierAudioEvent> AudioEvents,
    string LastLsoCall,
    string ObjectiveStatus);

public sealed record CarrierSummary(
    CarrierOutcome Outcome,
    string Title,
    string Reason,
    string CarrierName,
    double ElapsedSeconds,
    int LaunchesCompleted,
    int RecoveriesCompleted,
    int Perfect3Wires,
    int BoltersCount,
    int ThreatsDestroyed,
    int AircraftLost,
    int Score);
