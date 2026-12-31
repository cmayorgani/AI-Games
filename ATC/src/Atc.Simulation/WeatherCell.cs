namespace Atc.Simulation;

public enum WeatherIntensity
{
    Ligera,
    Moderada,
    Severa
}

public sealed class WeatherCell
{
    public WeatherCell(
        string id,
        Vector2 centerNm,
        double radiusNm,
        WeatherIntensity intensity,
        Vector2 driftNmPerSecond,
        double topAltitudeFeet = 32000)
    {
        Id = id;
        CenterNm = centerNm;
        RadiusNm = Math.Max(0.5, radiusNm);
        Intensity = intensity;
        DriftNmPerSecond = driftNmPerSecond;
        TopAltitudeFeet = topAltitudeFeet;
    }

    public string Id { get; }
    public Vector2 CenterNm { get; private set; }
    public double RadiusNm { get; }
    public WeatherIntensity Intensity { get; }
    public Vector2 DriftNmPerSecond { get; }
    public double TopAltitudeFeet { get; }

    public void Advance(double stepSeconds)
    {
        CenterNm += DriftNmPerSecond * stepSeconds;
    }

    public bool Contains(Vector2 positionNm, double altitudeFeet) =>
        altitudeFeet <= TopAltitudeFeet && CenterNm.DistanceTo(positionNm) <= RadiusNm;
}
