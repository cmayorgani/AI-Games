namespace EagleLander.Simulation;

public sealed record CelestialBody(
    string Id,
    string Name,
    string SiteName,
    int Difficulty,
    string DifficultyLabel,
    double GravityMps2,
    double MainThrustMps2,
    double SideThrustMps2,
    double MaxSafeVerticalSpeedMps,
    double MaxSafeHorizontalSpeedMps,
    double AtmosphericDragCoeff,
    double BaseWindMps,
    double WindGustAmplitudeMps,
    double FogDensity,
    double PadWidthScale,
    bool HasMovingBarge,
    bool HasOcean,
    bool HasDustPlume,
    string Description,
    string SkyTopHex,
    string SkyBottomHex,
    string TerrainFillHex,
    string TerrainRidgeHex,
    string PadAccentHex,
    string HazeHex,
    double TerrainRoughness = 1.0)
{
    public static readonly CelestialBody Luna = new(
        Id: "luna",
        Name: "Luna",
        SiteName: "Mar de la Tranquilidad",
        Difficulty: 1,
        DifficultyLabel: "Fácil",
        GravityMps2: 1.62,
        MainThrustMps2: 3.35,
        SideThrustMps2: 1.15,
        MaxSafeVerticalSpeedMps: 2.5,
        MaxSafeHorizontalSpeedMps: 1.2,
        AtmosphericDragCoeff: 0.0,
        BaseWindMps: 0.0,
        WindGustAmplitudeMps: 0.0,
        FogDensity: 0.0,
        PadWidthScale: 1.0,
        HasMovingBarge: false,
        HasOcean: false,
        HasDustPlume: true,
        Description: "Sin atmósfera ni viento. Referencia histórica del módulo lunar Apollo 11.",
        SkyTopHex: "#040A0E",
        SkyBottomHex: "#0B181C",
        TerrainFillHex: "#485454",
        TerrainRidgeHex: "#C7D1BC",
        PadAccentHex: "#4ADE80",
        HazeHex: "#00000000");

    public static readonly CelestialBody Europa = new(
        Id: "europa",
        Name: "Europa",
        SiteName: "Grietas Hielo",
        Difficulty: 2,
        DifficultyLabel: "Media",
        GravityMps2: 1.31,
        MainThrustMps2: 3.10,
        SideThrustMps2: 1.10,
        MaxSafeVerticalSpeedMps: 2.4,
        MaxSafeHorizontalSpeedMps: 1.1,
        AtmosphericDragCoeff: 0.0,
        BaseWindMps: 0.0,
        WindGustAmplitudeMps: 0.0,
        FogDensity: 0.08,
        PadWidthScale: 0.78,
        HasMovingBarge: false,
        HasOcean: false,
        HasDustPlume: true,
        Description: "Gravedad baja sobre crestas heladas y zonas de aterrizaje más estrechas.",
        SkyTopHex: "#040914",
        SkyBottomHex: "#0E1C2E",
        TerrainFillHex: "#3C556B",
        TerrainRidgeHex: "#C8E6F5",
        PadAccentHex: "#38BDF8",
        HazeHex: "#7DD3FC18");

    public static readonly CelestialBody Marte = new(
        Id: "marte",
        Name: "Marte",
        SiteName: "Cráter Jezero",
        Difficulty: 3,
        DifficultyLabel: "Alta",
        GravityMps2: 3.72,
        MainThrustMps2: 7.60,
        SideThrustMps2: 2.10,
        MaxSafeVerticalSpeedMps: 2.9,
        MaxSafeHorizontalSpeedMps: 1.4,
        AtmosphericDragCoeff: 0.018,
        BaseWindMps: 0.42,
        WindGustAmplitudeMps: 0.25,
        FogDensity: 0.16,
        PadWidthScale: 0.88,
        HasMovingBarge: false,
        HasOcean: false,
        HasDustPlume: true,
        Description: "Atmósfera tenue con arrastre aerodinámico y viento lateral constante.",
        SkyTopHex: "#1A0D0A",
        SkyBottomHex: "#4B2216",
        TerrainFillHex: "#6B3828",
        TerrainRidgeHex: "#E29572",
        PadAccentHex: "#FACC15",
        HazeHex: "#D9774226");

    public static readonly CelestialBody Titan = new(
        Id: "titan",
        Name: "Titán",
        SiteName: "Lagos de Metano",
        Difficulty: 4,
        DifficultyLabel: "Difícil",
        GravityMps2: 1.35,
        MainThrustMps2: 3.30,
        SideThrustMps2: 1.25,
        MaxSafeVerticalSpeedMps: 2.5,
        MaxSafeHorizontalSpeedMps: 1.15,
        AtmosphericDragCoeff: 0.065,
        BaseWindMps: 0.58,
        WindGustAmplitudeMps: 0.62,
        FogDensity: 0.58,
        PadWidthScale: 0.82,
        HasMovingBarge: false,
        HasOcean: true,
        HasDustPlume: true,
        Description: "Niebla densa de hidrocarburos, fuerte arrastre y ráfagas impredecibles.",
        SkyTopHex: "#1B1205",
        SkyBottomHex: "#5B3B12",
        TerrainFillHex: "#4E3A1E",
        TerrainRidgeHex: "#E3B86A",
        PadAccentHex: "#FB923C",
        HazeHex: "#C9892E66");

    public static readonly CelestialBody Tierra = new(
        Id: "tierra",
        Name: "Tierra",
        SiteName: "Plataforma Oceánica",
        Difficulty: 5,
        DifficultyLabel: "Experto",
        GravityMps2: 9.81,
        MainThrustMps2: 18.80,
        SideThrustMps2: 4.40,
        MaxSafeVerticalSpeedMps: 3.4,
        MaxSafeHorizontalSpeedMps: 1.6,
        AtmosphericDragCoeff: 0.055,
        BaseWindMps: 0.72,
        WindGustAmplitudeMps: 0.50,
        FogDensity: 0.14,
        PadWidthScale: 0.86,
        HasMovingBarge: true,
        HasOcean: true,
        HasDustPlume: true,
        Description: "Gravedad terrestre, viento marino y barcaza oceánica en oscilación.",
        SkyTopHex: "#061426",
        SkyBottomHex: "#143A5E",
        TerrainFillHex: "#1D445E",
        TerrainRidgeHex: "#7DD3FC",
        PadAccentHex: "#4ADE80",
        HazeHex: "#93C5FD24");

    public static readonly IReadOnlyList<CelestialBody> All = new[]
    {
        Luna,
        Europa,
        Marte,
        Titan,
        Tierra
    };

    public static CelestialBody GetById(string id)
    {
        foreach (var body in All)
        {
            if (string.Equals(body.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return body;
            }
        }
        return Luna;
    }
}
