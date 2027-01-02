namespace CarrierOps.Simulation;

public enum CarrierClassId
{
    NimitzCvn68,
    FordCvn78,
    QueenElizabethR08,
    CharlesDeGaulleR91,
    LiaoningCv16
}

public enum LaunchSystem
{
    SteamCatobar,
    EmalsCatobar,
    SkiJumpStovl,
    SteamCatobarFrench,
    SkiJumpStobar
}

public enum AircraftRole
{
    FighterCap,
    StealthStrike,
    Awacs,
    ElectronicWarfare,
    Tanker,
    AswHelo,
    StovlStrike,
    NavalMultirole,
    StobarFighter,
    CargoCod,
    FighterTwin,
    UtilityHelo,
    StobarLight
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
    CaseIII,
    CaseII
}

public enum LsoGrade
{
    Ok3Wire,
    Ok,
    Fair,
    NoGrade,
    Bolter,
    WaveOff,
    Cut,
    RampStrike
}

public enum Difficulty
{
    Cadete,
    Aviador,
    Almirante
}

public enum EmergencyKind
{
    None,
    HydraulicFailure,
    EngineFire,
    LowFuel,
    Damaged
}

public enum MissionKind
{
    General,
    CombatAirPatrol,
    Strike,
    SearchAndRescue,
    Refueling,
    AntiSurface
}

public enum CycleType
{
    Launch,
    Recovery
}

public enum CarrierGameMode
{
    Academia,
    Misiones,
    Sandbox,
    Campana
}

public enum LsoCallKind
{
    Power,
    Easy,
    ComeLeft,
    ComeRight
}

public enum SortieLoadout
{
    Cap,
    Strike,
    Recon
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
    CommandErr,
    LsoCall,
    CapDispatch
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
    string ObjectiveText,
    MissionKind Kind = MissionKind.General,
    int RequiredRefuels = 0,
    int RequiredStrikeLaunches = 0,
    int RequiredSubKills = 0,
    int RequiredSarSorties = 0,
    double VisibilityNm = 10.0,
    double CeilingFeet = 5000.0,
    double StartHour = 8.0);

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
    int? CaughtWire,
    EmergencyKind Emergency = EmergencyKind.None,
    double EmergencyTimerSec = 0.0,
    double LsoPitchCorrection = 0.0,
    double LsoLineupCorrection = 0.0,
    double LsoCallActiveSec = 0.0,
    double TurnaroundSec = 0.0,
    SortieLoadout Loadout = SortieLoadout.Cap);

public sealed record ActiveProjectile(
    int Id,
    string Kind,
    Vec2 StartNm,
    Vec2 PosNm,
    Vec2 TargetNm,
    int TargetThreatId,
    double AgeSec,
    double DurationSec,
    bool Alive);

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
    string ObjectiveStatus,
    CarrierExtras? Extras = null);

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
    int Score,
    double LsoAverage = 0.0);

public sealed record WeatherState(double VisibilityNm, double CeilingFeet, int SeaState, bool Night);

public sealed record FlightCycle(int Index, CycleType Type, double StartHour, double EndHour, double CharlieHour);

public sealed record LsoLogEntry(string Callsign, LsoGrade Grade, int? Wire, double GlideslopeError, double LineupError, double AtSeconds);

public sealed record NextActionRecommendation(
    string Urgency,
    string ActionKey,
    string Title,
    string Detail,
    string SuggestedView,
    string Command);

public sealed record CarrierExtras(
    Difficulty Difficulty,
    WeatherState Weather,
    double ClockHours,
    CaseProcedure RequiredCase,
    FlightCycle? CurrentCycle,
    FlightCycle? NextCycle,
    double DeckRollDeg,
    int ShipHits,
    int SubsDestroyed,
    int Refuels,
    int OnTimeOps,
    double LsoAverage,
    IReadOnlyList<LsoLogEntry> LsoLog,
    int LastLaunchCatapult = 0,
    double LastLaunchAgeSec = 999.0,
    bool JammingActive = false,
    int StrikeLaunches = 0,
    int SarSorties = 0,
    double AswCooldownSec = 0.0,
    IReadOnlyList<FlightCycle>? Schedule = null,
    NextActionRecommendation? RecommendedAction = null,
    int LastWireCaught = 0,
    double LastWireAgeSec = 999.0,
    IReadOnlyList<ActiveProjectile>? ActiveProjectiles = null,
    double HullIntegrityPercent = 100.0,
    int? InterceptAircraftId = null,
    int? InterceptThreatId = null);
