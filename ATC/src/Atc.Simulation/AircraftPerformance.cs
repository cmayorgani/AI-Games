namespace Atc.Simulation;

public enum WakeCategory
{
    Light,
    Medium,
    Heavy,
    Super
}

public sealed record AircraftPerformanceProfile(
    string TypeCode,
    WakeCategory WakeCategory,
    double MinCleanSpeedKnots,
    double ApproachSpeedKnots,
    double MaxSpeedKnots,
    double MaxCeilingFeet,
    double TurnRateDegPerSec,
    double ClimbRateFpm,
    double DescentRateFpm,
    double AccelerationKtPerSec,
    double FuelBurnMinutesPerSecond = 1.0 / 60.0,
    string ModelName = "")
{
    public string DisplayModel => string.IsNullOrWhiteSpace(ModelName) ? TypeCode : ModelName;

    public static AircraftPerformanceProfile Light { get; } = new(
        TypeCode: "C172",
        WakeCategory: WakeCategory.Light,
        MinCleanSpeedKnots: 80,
        ApproachSpeedKnots: 95,
        MaxSpeedKnots: 190,
        MaxCeilingFeet: 18000,
        TurnRateDegPerSec: 4.0,
        ClimbRateFpm: 1200,
        DescentRateFpm: 1400,
        AccelerationKtPerSec: 3.0,
        ModelName: "Cessna 172 Skyhawk");

    public static AircraftPerformanceProfile Medium { get; } = new(
        TypeCode: "A320",
        WakeCategory: WakeCategory.Medium,
        MinCleanSpeedKnots: 140,
        ApproachSpeedKnots: 145,
        MaxSpeedKnots: 320,
        MaxCeilingFeet: 39000,
        TurnRateDegPerSec: 3.0,
        ClimbRateFpm: 1800,
        DescentRateFpm: 2200,
        AccelerationKtPerSec: 2.5,
        ModelName: "Airbus A320");

    public static AircraftPerformanceProfile Heavy { get; } = new(
        TypeCode: "B77W",
        WakeCategory: WakeCategory.Heavy,
        MinCleanSpeedKnots: 160,
        ApproachSpeedKnots: 155,
        MaxSpeedKnots: 340,
        MaxCeilingFeet: 41000,
        TurnRateDegPerSec: 2.2,
        ClimbRateFpm: 1400,
        DescentRateFpm: 2000,
        AccelerationKtPerSec: 1.8,
        ModelName: "Boeing 777-300ER");

    public static AircraftPerformanceProfile Super { get; } = new(
        TypeCode: "A388",
        WakeCategory: WakeCategory.Super,
        MinCleanSpeedKnots: 165,
        ApproachSpeedKnots: 158,
        MaxSpeedKnots: 330,
        MaxCeilingFeet: 43000,
        TurnRateDegPerSec: 1.9,
        ClimbRateFpm: 1250,
        DescentRateFpm: 1800,
        AccelerationKtPerSec: 1.5,
        ModelName: "Airbus A380-800");

    public static AircraftPerformanceProfile Military { get; } = new(
        TypeCode: "F18S",
        WakeCategory: WakeCategory.Medium,
        MinCleanSpeedKnots: 170,
        ApproachSpeedKnots: 165,
        MaxSpeedKnots: 500,
        MaxCeilingFeet: 45000,
        TurnRateDegPerSec: 5.5,
        ClimbRateFpm: 4500,
        DescentRateFpm: 4000,
        AccelerationKtPerSec: 6.0,
        ModelName: "F/A-18 Hornet");

    public static AircraftPerformanceProfile Uas { get; } = new(
        TypeCode: "UAS",
        WakeCategory: WakeCategory.Light,
        MinCleanSpeedKnots: 35,
        ApproachSpeedKnots: 45,
        MaxSpeedKnots: 85,
        MaxCeilingFeet: 4000,
        TurnRateDegPerSec: 8.0,
        ClimbRateFpm: 600,
        DescentRateFpm: 600,
        AccelerationKtPerSec: 4.0,
        ModelName: "Dron UAS");

    private static readonly AircraftPerformanceProfile[] LightModels =
    {
        Light,
        Light with { TypeCode = "PC12", ModelName = "Pilatus PC-12", MaxSpeedKnots = 230, MaxCeilingFeet = 30000, ClimbRateFpm = 1700 },
        Light with { TypeCode = "BE36", ModelName = "Beechcraft Bonanza", MaxSpeedKnots = 180, MaxCeilingFeet = 18500 }
    };

    private static readonly AircraftPerformanceProfile[] MediumModels =
    {
        Medium,
        Medium with { TypeCode = "B738", ModelName = "Boeing 737-800", MaxSpeedKnots = 330, ClimbRateFpm = 1900 },
        Medium with { TypeCode = "E190", ModelName = "Embraer E190", MinCleanSpeedKnots = 135, ApproachSpeedKnots = 138, ClimbRateFpm = 2000 },
        Medium with { TypeCode = "A21N", ModelName = "Airbus A321neo", ApproachSpeedKnots = 148, MaxSpeedKnots = 325 }
    };

    private static readonly AircraftPerformanceProfile[] HeavyModels =
    {
        Heavy,
        Heavy with { TypeCode = "B789", ModelName = "Boeing 787-9 Dreamliner", TurnRateDegPerSec = 2.4, ClimbRateFpm = 1600 },
        Heavy with { TypeCode = "A359", ModelName = "Airbus A350-900", TurnRateDegPerSec = 2.3, ClimbRateFpm = 1550 },
        Heavy with { TypeCode = "B744", ModelName = "Boeing 747-400", MinCleanSpeedKnots = 165, ApproachSpeedKnots = 160, TurnRateDegPerSec = 2.0 }
    };

    public static AircraftPerformanceProfile ForCategory(WakeCategory category) => category switch
    {
        WakeCategory.Light => Light,
        WakeCategory.Medium => Medium,
        WakeCategory.Heavy => Heavy,
        WakeCategory.Super => Super,
        _ => Medium
    };

    public static AircraftPerformanceProfile PickModel(WakeCategory category, Random rng) => category switch
    {
        WakeCategory.Light => LightModels[rng.Next(LightModels.Length)],
        WakeCategory.Medium => MediumModels[rng.Next(MediumModels.Length)],
        WakeCategory.Heavy => HeavyModels[rng.Next(HeavyModels.Length)],
        WakeCategory.Super => Super,
        _ => Medium
    };

    /// <summary>
    /// Convierte velocidad indicada (IAS) a verdadera (TAS): +2% por cada 1,000 ft MSL.
    /// </summary>
    public static double IndicatedToTrueAirspeed(double iasKnots, double altitudeFeet)
    {
        double clampedAlt = Math.Max(0, altitudeFeet);
        return iasKnots * (1.0 + 0.02 * (clampedAlt / 1000.0));
    }

    /// <summary>
    /// Degradación simplificada de ascenso en aeropuertos de gran elevación (hot &amp; high).
    /// </summary>
    public double EffectiveClimbRateFpm(double altitudeFeet)
    {
        double factor = 1.0 - Math.Clamp(altitudeFeet / 45000.0, 0.0, 0.45);
        return ClimbRateFpm * factor;
    }

    /// <summary>
    /// Separación mínima OACI de estela turbulenta en aproximación final (en NM).
    /// </summary>
    public static double WakeSeparationNm(WakeCategory leader, WakeCategory follower) => (leader, follower) switch
    {
        (WakeCategory.Super, WakeCategory.Heavy) => 6.0,
        (WakeCategory.Super, WakeCategory.Medium) => 7.0,
        (WakeCategory.Super, WakeCategory.Light) => 8.0,
        (WakeCategory.Heavy, WakeCategory.Heavy) => 4.0,
        (WakeCategory.Heavy, WakeCategory.Medium) => 5.0,
        (WakeCategory.Heavy, WakeCategory.Light) => 6.0,
        (WakeCategory.Medium, WakeCategory.Light) => 5.0,
        _ => 3.0
    };
}
