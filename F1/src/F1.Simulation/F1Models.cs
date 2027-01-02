namespace F1.Simulation;

public enum TireCompound
{
    Soft = 0,
    Medium = 1,
    Hard = 2,
    Intermediate = 3,
    Wet = 4
}

public enum ErsMode
{
    Build = 0,
    Balanced = 1,
    Overtake = 2
}

public enum WeatherState
{
    Seco = 0,
    Nublado = 1,
    LluviaLigera = 2,
    LluviaIntensa = 3
}

public enum WeatherCondition
{
    Dry = 0,
    Rain = 1
}

public static class WeatherHelper
{
    public static WeatherState ToWeatherState(WeatherCondition condition) => condition switch
    {
        WeatherCondition.Rain => WeatherState.LluviaLigera,
        _ => WeatherState.Seco
    };

    public static WeatherCondition ToWeatherCondition(WeatherState state) => state switch
    {
        WeatherState.LluviaLigera or WeatherState.LluviaIntensa => WeatherCondition.Rain,
        _ => WeatherCondition.Dry
    };
}

public enum RaceFlag
{
    Green = 0,
    Yellow = 1,
    Vsc = 2,
    SafetyCar = 3,
    Blue = 4,
    Checkered = 5
}

public enum RaceNeutralization
{
    None = 0,
    Vsc = 1,
    SafetyCar = 2
}

public enum RaceMode
{
    GranPremio = 0,
    Clasificacion = 1,
    Campeonato = 2,
    Contrarreloj = 3
}

public readonly record struct GhostFrame(
    double LapTimeSec,
    Vec2 Position,
    double HeadingRad,
    double SpeedKmh,
    bool DrsActive);

public readonly record struct GhostSample(
    float LapTime,
    float X,
    float Y,
    float Heading);

public sealed record QualifyingResult(
    int GridPosition,
    string Code,
    string DriverName,
    string TeamId,
    double LapTimeSec,
    bool IsPlayer);

public enum RaceLengthPreset
{
    Sprint3 = 0,
    Rapida5 = 1,
    Media12 = 2,
    Completa = 3,
    Distancia25 = 4,
    Distancia50 = 5
}

public sealed record TireSpec(
    TireCompound Compound,
    string Code,
    string DisplayName,
    string HexColor,
    double BaseGrip,
    double WearRatePerSec,
    double OptimalTempMinC,
    double OptimalTempMaxC,
    double WetGripFactor,
    bool IsWetCompound);

public static class TireCatalog
{
    public static readonly TireSpec Soft = new(TireCompound.Soft, "S", "Blando (S)", "#EF4444", 1.24, 1.85, 88, 112, 0.42, false);
    public static readonly TireSpec Medium = new(TireCompound.Medium, "M", "Medio (M)", "#FACC15", 1.15, 1.15, 85, 110, 0.45, false);
    public static readonly TireSpec Hard = new(TireCompound.Hard, "H", "Duro (H)", "#F1F5F9", 1.07, 0.72, 82, 112, 0.48, false);
    public static readonly TireSpec Intermediate = new(TireCompound.Intermediate, "I", "Intermedio (I)", "#22C55E", 1.02, 1.25, 65, 95, 0.96, true);
    public static readonly TireSpec Wet = new(TireCompound.Wet, "W", "Lluvia Extrema (W)", "#38BDF8", 0.94, 1.05, 55, 85, 1.08, true);

    public static TireSpec Get(TireCompound compound) => compound switch
    {
        TireCompound.Soft => Soft,
        TireCompound.Medium => Medium,
        TireCompound.Hard => Hard,
        TireCompound.Intermediate => Intermediate,
        TireCompound.Wet => Wet,
        _ => Medium
    };

    public static IReadOnlyList<TireSpec> All { get; } = new[] { Soft, Medium, Hard, Intermediate, Wet };
}

public sealed record DrsZone(double StartT, double EndT, double DetectionT, string Name = "DRS");

public sealed record CornerLabel(double NormalizedT, string Name, int CornerNumber = 0);

public sealed record CircuitDefinition(
    string Id,
    string Name,
    string City,
    string Country,
    string Region,
    double LengthKm,
    int Turns,
    int DrsZones,
    int Laps,
    double AltitudeM,
    double RainProbability,
    int Difficulty,
    double TrackWidthM,
    double PitEntryT,
    double PitExitT,
    double PitLaneSide,
    IReadOnlyList<double> SectorSplits,
    IReadOnlyList<DrsZone> DrsRanges,
    IReadOnlyList<CornerLabel> CornerLabels,
    IReadOnlyList<Vec2> ControlPoints,
    bool AllowsBridgeCrossing = false,
    bool Clockwise = true)
{
    public double LengthM => LengthKm * 1000.0;

    /// <summary>
    /// Densidad del aire relativa respecto al nivel del mar (atmósfera estándar ISA simplificada).
    /// </summary>
    public double AirDensityRatio
    {
        get
        {
            double h = Math.Clamp(AltitudeM, -500.0, 5000.0);
            double tempRatio = Math.Max(0.5, 1.0 - 0.0000225577 * h);
            return Math.Pow(tempRatio, 4.25588);
        }
    }

    public int ResolveLapCount(RaceLengthPreset preset) => preset switch
    {
        RaceLengthPreset.Sprint3 => 3,
        RaceLengthPreset.Rapida5 => 5,
        RaceLengthPreset.Media12 => 12,
        RaceLengthPreset.Completa => Laps,
        RaceLengthPreset.Distancia25 => Math.Max(3, (int)Math.Round(Laps * 0.25)),
        RaceLengthPreset.Distancia50 => Math.Max(5, (int)Math.Round(Laps * 0.5)),
        _ => 5
    };
}

public sealed record TeamInfo(
    string Id,
    string Name,
    string PrimaryHex,
    string SecondaryHex,
    string AccentHex,
    double EngineRating,
    double AeroRating);

public sealed record DriverProfile(
    string Code,
    string Name,
    string TeamId,
    int Number,
    double PaceSkill,
    double ConsistencySkill,
    double WetSkill,
    double TireManagementSkill);

/// <summary>
/// 10 escuderías reales de Fórmula 1 y 20 pilotos con libreas de 3 tonos.
/// </summary>
public static class TeamCatalog
{
    public static readonly IReadOnlyList<TeamInfo> Teams = new[]
    {
        new TeamInfo("redbull", "Oracle Red Bull Racing", "#061E49", "#FACC15", "#DC2626", 1.018, 1.020),
        new TeamInfo("ferrari", "Scuderia Ferrari", "#DC0000", "#FACC15", "#FFFFFF", 1.020, 1.012),
        new TeamInfo("mclaren", "McLaren Formula 1 Team", "#FF8000", "#111827", "#38BDF8", 1.016, 1.020),
        new TeamInfo("mercedes", "Mercedes-AMG PETRONAS", "#1F2937", "#00D2BE", "#CBD5E1", 1.012, 1.010),
        new TeamInfo("astonmartin", "Aston Martin Aramco", "#006F62", "#CEDC00", "#111827", 0.996, 1.000),
        new TeamInfo("alpine", "BWT Alpine F1 Team", "#0090FF", "#FF87BC", "#111827", 0.992, 0.994),
        new TeamInfo("williams", "Williams Racing", "#005AFF", "#38BDF8", "#FFFFFF", 0.995, 0.996),
        new TeamInfo("racingbulls", "Visa Cash App Racing Bulls", "#F1F5F9", "#1D4ED8", "#EF4444", 0.992, 0.992),
        new TeamInfo("haas", "MoneyGram Haas F1 Team", "#E5E7EB", "#DC2626", "#18181B", 0.988, 0.989),
        new TeamInfo("sauber", "Stake F1 Team Kick Sauber", "#111827", "#52E252", "#FFFFFF", 0.982, 0.984)
    };

    public static readonly IReadOnlyList<DriverProfile> Drivers = new[]
    {
        new DriverProfile("VER", "Max Verstappen", "redbull", 1, 1.022, 0.98, 0.99, 0.96),
        new DriverProfile("LAW", "Liam Lawson", "redbull", 30, 0.992, 0.91, 0.91, 0.91),
        new DriverProfile("LEC", "Charles Leclerc", "ferrari", 16, 1.019, 0.95, 0.93, 0.93),
        new DriverProfile("HAM", "Lewis Hamilton", "ferrari", 44, 1.017, 0.97, 0.99, 0.98),
        new DriverProfile("NOR", "Lando Norris", "mclaren", 4, 1.018, 0.96, 0.94, 0.95),
        new DriverProfile("PIA", "Oscar Piastri", "mclaren", 81, 1.013, 0.96, 0.92, 0.95),
        new DriverProfile("RUS", "George Russell", "mercedes", 63, 1.010, 0.95, 0.94, 0.93),
        new DriverProfile("ANT", "Kimi Antonelli", "mercedes", 12, 0.995, 0.90, 0.92, 0.90),
        new DriverProfile("ALO", "Fernando Alonso", "astonmartin", 14, 1.010, 0.98, 0.97, 0.98),
        new DriverProfile("STR", "Lance Stroll", "astonmartin", 18, 0.980, 0.88, 0.90, 0.90),
        new DriverProfile("GAS", "Pierre Gasly", "alpine", 10, 0.995, 0.93, 0.93, 0.92),
        new DriverProfile("DOO", "Jack Doohan", "alpine", 7, 0.981, 0.88, 0.88, 0.89),
        new DriverProfile("ALB", "Alexander Albon", "williams", 23, 0.996, 0.94, 0.93, 0.95),
        new DriverProfile("SAI", "Carlos Sainz", "williams", 55, 1.008, 0.96, 0.94, 0.96),
        new DriverProfile("TSU", "Yuki Tsunoda", "racingbulls", 22, 0.993, 0.90, 0.92, 0.90),
        new DriverProfile("HAD", "Isack Hadjar", "racingbulls", 6, 0.984, 0.89, 0.89, 0.89),
        new DriverProfile("OCO", "Esteban Ocon", "haas", 31, 0.991, 0.92, 0.92, 0.92),
        new DriverProfile("BEA", "Oliver Bearman", "haas", 87, 0.986, 0.90, 0.90, 0.90),
        new DriverProfile("HUL", "Nico Hülkenberg", "sauber", 27, 0.991, 0.94, 0.93, 0.93),
        new DriverProfile("BOR", "Gabriel Bortoleto", "sauber", 5, 0.982, 0.89, 0.89, 0.90)
    };

    public static TeamInfo GetTeam(string teamId)
    {
        for (int i = 0; i < Teams.Count; i++)
        {
            if (Teams[i].Id == teamId)
            {
                return Teams[i];
            }
        }
        return Teams[0];
    }
}

public sealed class WheelState
{
    /// <summary>Desgaste acumulado 0..100 (0 = nuevo, 100 = destruido).</summary>
    public double Wear { get; set; }
    /// <summary>Temperatura superficial en grados Celsius.</summary>
    public double TempC { get; set; } = 82.0;

    public double LifePercent => Math.Clamp(100.0 - Wear, 0.0, 100.0);

    public void Reset(double tempC = 82.0)
    {
        Wear = 0.0;
        TempC = tempC;
    }
}

public sealed class CarState
{
    public string Code { get; init; } = "";
    public string DriverName { get; init; } = "";
    public string TeamId { get; init; } = "";
    public string TeamName { get; init; } = "";
    public string PrimaryHex { get; init; } = "#DC0000";
    public string SecondaryHex { get; init; } = "#FACC15";
    public string AccentHex { get; init; } = "#FFFFFF";
    public int Number { get; init; }
    public bool IsPlayer { get; init; }
    public bool IsPlayer2 { get; init; }
    public DriverProfile Profile { get; init; } = TeamCatalog.Drivers[0];
    public TeamInfo Team { get; init; } = TeamCatalog.Teams[0];

    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public double HeadingRad { get; set; }
    public double SpeedKmh { get; set; }
    public double SlipAngleDeg { get; set; }
    public double Throttle { get; set; }
    public double Brake { get; set; }
    public double Steer { get; set; }
    public int Gear { get; set; } = 1;
    public double Rpm { get; set; } = 4200.0;

    public TireCompound Compound { get; set; } = TireCompound.Medium;
    public TireCompound TireCompound
    {
        get => Compound;
        set => Compound = value;
    }
    public WheelState FL { get; } = new();
    public WheelState FR { get; } = new();
    public WheelState RL { get; } = new();
    public WheelState RR { get; } = new();

    public double AverageWear => (FL.Wear + FR.Wear + RL.Wear + RR.Wear) * 0.25;
    /// <summary>Desgaste normalizado de neumáticos (0.0 = nuevo, 1.0 = agotado).</summary>
    public double TireWear
    {
        get => Math.Clamp(AverageWear / 100.0, 0.0, 1.0);
        set
        {
            double w = Math.Clamp(value, 0.0, 1.0) * 100.0;
            FL.Wear = w;
            FR.Wear = w;
            RL.Wear = w;
            RR.Wear = w;
        }
    }
    public double AverageTempC => (FL.TempC + FR.TempC + RL.TempC + RR.TempC) * 0.25;

    public double FuelKg { get; set; } = 30.0;
    public double ErsCharge { get; set; } = 85.0;
    public ErsMode ErsMode { get; set; } = ErsMode.Balanced;

    public bool DrsAvailable { get; set; }
    public bool DrsActive { get; set; }
    public bool DrsRequested { get; set; }
    public bool InSlipstream { get; set; }
    /// <summary>Alias semántico para el estado de rebufo aerodinámico activo (&lt; 35 m, &lt; 22°).</summary>
    public bool SlipstreamActive
    {
        get => InSlipstream;
        set => InSlipstream = value;
    }
    /// <summary>Integridad del alerón delantero (0.0 = dañado, 1.0 = intacto). Se repara en boxes.</summary>
    public double FrontWingHealth { get; set; } = 1.0;

    public bool InPitLane { get; set; }
    public bool PitRequested { get; set; }
    public TireCompound PitCompound { get; set; } = TireCompound.Medium;
    public double PitTimer { get; set; }
    public double PitStopTimer
    {
        get => PitTimer;
        set => PitTimer = value;
    }
    public double PitTargetDuration { get; set; }
    public int PitStops { get; set; }
    public int PitStopsCompleted
    {
        get => PitStops;
        set => PitStops = value;
    }

    public int Lap { get; set; } = 1;
    public double NormalizedT { get; set; }
    public double PrevNormalizedT { get; set; }
    public double TotalProgress { get; set; }
    public int Sector { get; set; } = 1;
    public double[] LastSectorTimes { get; } = new double[3];
    public double CurrentSectorStartTime { get; set; }
    public double CurrentLapTime { get; set; }
    public double BestLapTime { get; set; }
    public double TotalRaceTime { get; set; }
    public int LastPitLap { get; set; }
    public int StartingPosition { get; set; }
    public int PositionOrder { get; set; }
    public double GapToLeaderSec { get; set; }
    public double IntervalSec { get; set; }
    public bool Finished { get; set; }
    public bool HasFastestLap { get; set; }
    public bool UnderBlueFlag { get; set; }
    public double AiPreferredOffsetM { get; set; }
    public double AiOvertakeTimer { get; set; }
    public double AiLaunchDelay { get; set; }
    public double YellowTimer { get; set; }

    public SurfaceType Surface { get; set; } = SurfaceType.Asphalt;
    public double OffTrackSeconds { get; set; }
    public double StuckSeconds { get; set; }
    public bool Recovering { get; set; }
    /// <summary>Daño de carrocería acumulado (0 = intacto, 1 = destrozado). Reduce velocidad punta.</summary>
    public double BodyDamage { get; set; }
    /// <summary>Destello de impacto 1→0 para chispas en el render.</summary>
    public double ImpactFlash { get; set; }
    public int TrackLimitWarnings { get; set; }
    public double TimePenaltySeconds { get; set; }
    public int PenaltiesCount { get; set; }
    public double TrackLimitCooldownSec { get; set; }
    public double AiMistakeTimer { get; set; }
    public double AiMistakeSteer { get; set; }

    public IEnumerable<WheelState> Wheels
    {
        get
        {
            yield return FL;
            yield return FR;
            yield return RL;
            yield return RR;
        }
    }

    public void ResetWheels(double tempC)
    {
        FL.Reset(tempC);
        FR.Reset(tempC);
        RL.Reset(tempC);
        RR.Reset(tempC);
    }
}

public readonly record struct DriverInput(
    double Throttle,
    double Brake,
    double Steer,
    bool RequestDrs = false,
    bool ErsOvertakeHold = false);

public sealed record RadioMessage(
    double TimestampSec,
    string Sender,
    string Text,
    string Severity = "INFO");

public sealed record StandingEntry(
    int Position,
    string Code,
    string DriverName,
    string TeamName,
    string PrimaryHex,
    TireCompound Compound,
    int PitStops,
    double GapToLeaderSec,
    double IntervalSec,
    double BestLapTime,
    double AverageWear,
    int Lap,
    bool InPitLane,
    bool Finished,
    bool IsPlayer,
    bool HasFastestLap);

public sealed record RaceSummary(
    string CircuitId,
    string CircuitName,
    RaceMode Mode,
    int TotalLaps,
    int PlayerPosition,
    double PlayerBestLap,
    double PlayerTotalTime,
    int PlayerPitStops,
    string FastestLapCode,
    double FastestLapTime,
    IReadOnlyList<StandingEntry> Classification);

public enum SurfaceType
{
    Asphalt = 0,
    Kerb = 1,
    Gravel = 2,
    Grass = 3,
    Pit = 4
}

/// <summary>Clasificación de superficies por desplazamiento lateral y agarre asociado.</summary>
public static class SurfaceModel
{
    public const double KerbWidthM = 1.3;
    public const double GravelWidthM = 6.0;
    public const double KerbCurvatureThreshold = 0.0028;

    public static SurfaceType Classify(double lateralOffsetM, double halfTrackM, bool inPitLane, double curvature)
    {
        if (inPitLane) return SurfaceType.Pit;
        double a = Math.Abs(lateralOffsetM);
        if (a <= halfTrackM) return SurfaceType.Asphalt;
        if (a <= halfTrackM + KerbWidthM) return Math.Abs(curvature) >= KerbCurvatureThreshold ? SurfaceType.Kerb : SurfaceType.Asphalt;
        if (a <= halfTrackM + GravelWidthM) return SurfaceType.Gravel;
        return SurfaceType.Grass;
    }

    public static bool IsOffTrack(SurfaceType s) => s is SurfaceType.Gravel or SurfaceType.Grass;

    public static double GripMultiplier(SurfaceType s, double wetness) => s switch
    {
        SurfaceType.Asphalt => 1.0,
        SurfaceType.Pit => 1.0,
        SurfaceType.Kerb => 0.93 - 0.10 * Math.Clamp(wetness, 0.0, 1.0),
        SurfaceType.Gravel => 0.52,
        SurfaceType.Grass => 0.40 - 0.08 * Math.Clamp(wetness, 0.0, 1.0),
        _ => 1.0
    };

    public static double ExtraResistance(SurfaceType s) => s switch
    {
        SurfaceType.Gravel => 1.9,
        SurfaceType.Grass => 1.35,
        _ => 0.0
    };
}
