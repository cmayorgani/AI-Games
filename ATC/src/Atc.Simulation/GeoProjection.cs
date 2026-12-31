namespace Atc.Simulation;

public readonly record struct GeoCoordinate(double Latitude, double Longitude);

/// <summary>
/// Proyección tangente local centrada en el aeropuerto.
/// Convención de ejes: +X = Este (NM), -Y = Norte (NM).
/// </summary>
public sealed class GeoProjection
{
    private const double NauticalMilesPerDegreeLatitude = 60.0;
    private readonly double _cosOriginLat;

    public GeoProjection(GeoCoordinate origin, double magneticVariation = 0.0)
    {
        Origin = origin;
        MagneticVariation = magneticVariation;
        _cosOriginLat = Math.Cos(origin.Latitude * Math.PI / 180.0);
        if (Math.Abs(_cosOriginLat) < 1e-6)
        {
            _cosOriginLat = 1e-6;
        }
    }

    public GeoCoordinate Origin { get; }

    /// <summary>
    /// Variación magnética en grados (positivo = Este, negativo = Oeste).
    /// True = Magnetic + MagneticVariation.
    /// </summary>
    public double MagneticVariation { get; }

    public Vector2 ToLocalNm(GeoCoordinate coordinate)
    {
        double x = (coordinate.Longitude - Origin.Longitude) * NauticalMilesPerDegreeLatitude * _cosOriginLat;
        double y = -(coordinate.Latitude - Origin.Latitude) * NauticalMilesPerDegreeLatitude;
        return new Vector2(x, y);
    }

    public GeoCoordinate ToGeo(Vector2 localNm)
    {
        double lat = Origin.Latitude - localNm.Y / NauticalMilesPerDegreeLatitude;
        double lon = Origin.Longitude + localNm.X / (NauticalMilesPerDegreeLatitude * _cosOriginLat);
        return new GeoCoordinate(lat, lon);
    }

    public double MagneticToTrue(double magneticDegrees) =>
        Vector2.NormalizeDegrees(magneticDegrees + MagneticVariation);

    public double TrueToMagnetic(double trueDegrees) =>
        Vector2.NormalizeDegrees(trueDegrees - MagneticVariation);

    public double BearingMagnetic(Vector2 fromNm, Vector2 toNm)
    {
        double trueBearing = (toNm - fromNm).ToHeadingDegrees();
        return TrueToMagnetic(trueBearing);
    }
}
