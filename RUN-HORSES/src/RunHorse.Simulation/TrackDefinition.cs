namespace RunHorse.Simulation;

public enum TrackSurface
{
    Cesped,
    Arena,
    Sintetica
}

public enum TrackCondition
{
    Seco,
    Humedo,
    Barro
}

public enum RaceDistance
{
    Sprint1000 = 1000,
    Mile1600 = 1600,
    Classic2400 = 2400
}

public sealed record TrackConfig(
    TrackSurface Surface,
    TrackCondition Condition,
    RaceDistance Distance)
{
    public const double BaseCruisingSpeedMps = 16.8;
    public const double HorseLengthMeters = 2.4;

    public int DistanceMeters => (int)Distance;

    public double SurfaceSpeedFactor => Surface switch
    {
        TrackSurface.Cesped => 1.00,
        TrackSurface.Sintetica => 0.99,
        TrackSurface.Arena => 0.96,
        _ => 1.00
    };

    public double ConditionSpeedFactor => (Surface, Condition) switch
    {
        // La pista sintética sufre menos variación climática
        (TrackSurface.Sintetica, TrackCondition.Seco) => 1.00,
        (TrackSurface.Sintetica, TrackCondition.Humedo) => 0.985,
        (TrackSurface.Sintetica, TrackCondition.Barro) => 0.965,
        (_, TrackCondition.Seco) => 1.00,
        (_, TrackCondition.Humedo) => 0.955,
        (_, TrackCondition.Barro) => 0.895,
        _ => 1.00
    };

    public double EffectiveBaseSpeedMps =>
        BaseCruisingSpeedMps * SurfaceSpeedFactor * ConditionSpeedFactor;

    public double StaminaDrainMultiplier
    {
        get
        {
            double surf = Surface switch
            {
                TrackSurface.Cesped => 1.00,
                TrackSurface.Sintetica => 0.95,
                TrackSurface.Arena => 1.08,
                _ => 1.00
            };

            double cond = Condition switch
            {
                TrackCondition.Seco => 1.00,
                TrackCondition.Humedo => 1.12,
                TrackCondition.Barro => 1.28,
                _ => 1.00
            };

            return surf * cond;
        }
    }

    public double DistanceStaminaFactor => Distance switch
    {
        RaceDistance.Sprint1000 => 0.85,
        RaceDistance.Mile1600 => 1.00,
        RaceDistance.Classic2400 => 1.18,
        _ => 1.00
    };

    public double NominalDurationSeconds => DistanceMeters / EffectiveBaseSpeedMps;

    /// <summary>
    /// Variación determinista sutil de velocidad según estado de pista y carril.
    /// En Seco retorna exactamente 1.0 para preservar determinismo base.
    /// </summary>
    public double ConditionVarianceMultiplier(int lane, double progress)
    {
        double amplitude = Condition switch
        {
            TrackCondition.Humedo => 0.025,
            TrackCondition.Barro => 0.048,
            _ => 0.0
        };

        if (amplitude == 0.0)
        {
            return 1.0;
        }

        double wave = Math.Sin(progress * Math.PI * 3.0 + lane * 1.37) * 0.65
                    + Math.Cos(progress * Math.PI * 5.0 + lane * 0.83) * 0.35;
        return 1.0 + wave * amplitude;
    }

    public string SurfaceLabel => Surface switch
    {
        TrackSurface.Cesped => "Césped",
        TrackSurface.Arena => "Arena",
        TrackSurface.Sintetica => "Sintética",
        _ => "Césped"
    };

    public string ConditionLabel => Condition switch
    {
        TrackCondition.Seco => "Seco",
        TrackCondition.Humedo => "Húmedo",
        TrackCondition.Barro => "Barro",
        _ => "Seco"
    };

    public string DistanceLabel => Distance switch
    {
        RaceDistance.Sprint1000 => "1000 m (Velocidad)",
        RaceDistance.Mile1600 => "1600 m (Milla)",
        RaceDistance.Classic2400 => "2400 m (Clásico)",
        _ => $"{DistanceMeters} m"
    };

    public string DisplaySummary => $"{SurfaceLabel} · {ConditionLabel} · {DistanceMeters} m";

    public static TrackConfig Default => new(
        TrackSurface.Cesped,
        TrackCondition.Seco,
        RaceDistance.Mile1600);
}
