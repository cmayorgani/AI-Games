using System.Text.Json.Serialization;

namespace Atc.Simulation;

public sealed record WindCondition(double DirectionDeg, double SpeedKnots)
{
    /// <summary>
    /// Vector hacia el que empuja el viento (el viento de 270 empuja hacia 090).
    /// </summary>
    public Vector2 VelocityNmPerSecond()
    {
        double towardHeading = Vector2.NormalizeDegrees(DirectionDeg + 180.0);
        return Vector2.FromHeading(towardHeading, SpeedKnots / 3600.0);
    }
}

public sealed record IlsData(
    string Ident,
    double FrequencyMhz,
    double GlideslopeDeg,
    string FafFix,
    string IafFix,
    double DaFeet,
    double HatFeet,
    double MissedHeadingMag,
    double MissedAltitudeFeet,
    string MissedFix,
    double OuterMarkerNm = 5.0,
    double MiddleMarkerNm = 0.6,
    string Category = "CAT I");

public sealed record RunwayDefinition(
    string Id,
    string Reciprocal,
    double[] ThresholdLatLon,
    double HeadingMag,
    double LengthFeet,
    double TdzeFeet,
    IlsData? Ils)
{
    [JsonIgnore]
    public GeoCoordinate ThresholdCoordinate => new(ThresholdLatLon[0], ThresholdLatLon[1]);

    [JsonIgnore]
    public double LengthNm => LengthFeet / 6076.1154855643;
}

public sealed record RunwayConfiguration(
    string Name,
    IReadOnlyList<string> Arrivals,
    IReadOnlyList<string> Departures,
    double PreferredWindHeadingMag);

public sealed record MsaSector(
    double FromBearing,
    double ToBearing,
    double MinAltitudeFeet);

public sealed record NavFix(
    string Id,
    string Kind,
    double[] LatLon,
    string? Frequency = null,
    string? Name = null)
{
    [JsonIgnore]
    public GeoCoordinate Coordinate => new(LatLon[0], LatLon[1]);

    [JsonIgnore]
    public bool IsVor => Kind.StartsWith("Vor", StringComparison.OrdinalIgnoreCase);
}

public sealed record ProcedureLeg(
    string LegType,
    string? FixId = null,
    string? AltitudeConstraint = null,
    double? AltitudeFeet = null,
    double? AltitudeMaxFeet = null,
    double? MaxSpeedKnots = null,
    double? HeadingMag = null,
    string? TurnDirection = null,
    double? LegMinutes = null);

public sealed record ProcedureDefinition(
    string Id,
    string Name,
    IReadOnlyList<string> Runways,
    IReadOnlyList<ProcedureLeg> Legs);

public sealed record ExclusionZone(
    string Id,
    string Name,
    string Kind,
    double FloorFeet,
    double CeilingFeet,
    bool Active,
    double[][]? Polygon = null,
    double[]? Center = null,
    double? RadiusNm = null);

public sealed record AirspaceZone(
    string Id,
    string Name,
    string Kind,
    double FloorFeet,
    double CeilingFeet,
    double[]? Center = null,
    double? RadiusNm = null,
    double[][]? Polygon = null,
    string? Frequency = null);

public sealed record VideoMapData(
    double[][][]? Coastlines = null,
    double[][][]? TerrainContours = null);

public sealed record AirportDefinition(
    string Icao,
    string Name,
    string City,
    string Country,
    int Difficulty,
    double[] LatLon,
    double ElevationFeet,
    double MagneticVariation,
    double TransitionAltitudeFeet,
    double RadarRangeNm,
    WindCondition DefaultWind,
    IReadOnlyList<RunwayDefinition> Runways,
    IReadOnlyList<RunwayConfiguration> Configurations,
    IReadOnlyList<MsaSector> MsaSectors,
    IReadOnlyList<NavFix> Fixes,
    IReadOnlyList<ProcedureDefinition> Stars,
    IReadOnlyList<ProcedureDefinition> Sids,
    IReadOnlyList<ProcedureDefinition> Approaches,
    IReadOnlyList<ExclusionZone> ExclusionZones,
    VideoMapData? VideoMap = null,
    string Region = "Global",
    int PhysicalRunwayCount = 0,
    IReadOnlyList<AirspaceZone>? NearbyAirspaces = null)
{
    [JsonIgnore]
    public GeoCoordinate Origin => new(LatLon[0], LatLon[1]);

    [JsonIgnore]
    public int EffectivePhysicalRunways => PhysicalRunwayCount > 0 ? PhysicalRunwayCount : Math.Max(1, Runways.Count / 2);

    [JsonIgnore]
    public IReadOnlyList<AirspaceZone> EffectiveNearbyAirspaces => NearbyAirspaces ?? Array.Empty<AirspaceZone>();

    public GeoProjection CreateProjection() => new(Origin, MagneticVariation);

    public NavFix? FindFix(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Fixes.FirstOrDefault(f => string.Equals(f.Id, id, StringComparison.OrdinalIgnoreCase));

    public RunwayDefinition? FindRunway(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Runways.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));

    public ProcedureDefinition? FindProcedure(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return Stars.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
            ?? Sids.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
            ?? Approaches.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public double GetMsaAtBearing(double bearingDegrees)
    {
        double normalized = Vector2.NormalizeDegrees(bearingDegrees);
        foreach (var sector in MsaSectors)
        {
            double from = Vector2.NormalizeDegrees(sector.FromBearing);
            double to = sector.ToBearing >= 360.0 ? 360.0 : Vector2.NormalizeDegrees(sector.ToBearing);
            if (from <= to)
            {
                if (normalized >= from && normalized <= to)
                {
                    return sector.MinAltitudeFeet;
                }
            }
            else if (normalized >= from || normalized <= to)
            {
                return sector.MinAltitudeFeet;
            }
        }

        return ElevationFeet + 2000;
    }

    public bool IsPointInZone(ExclusionZone zone, Vector2 localNm, GeoProjection projection)
    {
        if (zone.Center is { Length: 2 } && zone.RadiusNm is > 0)
        {
            var centerNm = projection.ToLocalNm(new GeoCoordinate(zone.Center[0], zone.Center[1]));
            return localNm.DistanceTo(centerNm) <= zone.RadiusNm.Value;
        }

        if (zone.Polygon is { Length: >= 3 })
        {
            return PointInPolygon(localNm, zone.Polygon.Select(p => projection.ToLocalNm(new GeoCoordinate(p[0], p[1]))).ToArray());
        }

        return false;
    }

    public double DistanceToZoneEdgeNm(ExclusionZone zone, Vector2 localNm, GeoProjection projection)
    {
        if (zone.Center is { Length: 2 } && zone.RadiusNm is > 0)
        {
            var centerNm = projection.ToLocalNm(new GeoCoordinate(zone.Center[0], zone.Center[1]));
            return Math.Max(0, localNm.DistanceTo(centerNm) - zone.RadiusNm.Value);
        }

        if (zone.Polygon is { Length: >= 3 })
        {
            var pts = zone.Polygon.Select(p => projection.ToLocalNm(new GeoCoordinate(p[0], p[1]))).ToArray();
            if (PointInPolygon(localNm, pts))
            {
                return 0;
            }

            double minDist = double.MaxValue;
            for (int i = 0; i < pts.Length; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Length];
                minDist = Math.Min(minDist, DistanceToSegment(localNm, a, b));
            }

            return minDist;
        }

        return double.MaxValue;
    }

    private static bool PointInPolygon(Vector2 point, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            bool intersects = (polygon[i].Y > point.Y) != (polygon[j].Y > point.Y)
                && point.X < (polygon[j].X - polygon[i].X) * (point.Y - polygon[i].Y)
                / (polygon[j].Y - polygon[i].Y + 1e-12) + polygon[i].X;
            if (intersects)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static double DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        double lenSq = ab.LengthSquared;
        if (lenSq < 1e-12)
        {
            return p.DistanceTo(a);
        }

        double t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0.0, 1.0);
        return p.DistanceTo(a + ab * t);
    }
}
