using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MiniMetro.Simulation;

public enum StationShape
{
    Circle = 0,
    Triangle = 1,
    Square = 2,
    Star = 3,
    Cross = 4,
    Pentagon = 5,
    Diamond = 6,
    Gem = 7
}

public static class StationShapeExtensions
{
    public static bool IsCommon(this StationShape shape) =>
        shape is StationShape.Circle or StationShape.Triangle or StationShape.Square;

    public static bool IsRare(this StationShape shape) => !shape.IsCommon();

    public static string ToSpanishName(this StationShape shape) => shape switch
    {
        StationShape.Circle => "Círculo",
        StationShape.Triangle => "Triángulo",
        StationShape.Square => "Cuadrado",
        StationShape.Star => "Estrella",
        StationShape.Cross => "Cruz",
        StationShape.Pentagon => "Pentágono",
        StationShape.Diamond => "Rombo",
        StationShape.Gem => "Gema",
        _ => shape.ToString()
    };
}

public enum GameMode
{
    Normal = 0,
    Endless = 1,
    Extreme = 2,
    Creative = 3
}

public static class GameModeExtensions
{
    public static string ToDisplayName(this GameMode mode) => mode switch
    {
        GameMode.Normal => "Normal",
        GameMode.Endless => "Sin Fin (Zen)",
        GameMode.Extreme => "Extremo",
        GameMode.Creative => "Creativo",
        _ => mode.ToString()
    };

    public static bool AllowsOvercrowdGameOver(this GameMode mode) =>
        mode is GameMode.Normal or GameMode.Extreme;

    public static bool AllowsLineModification(this GameMode mode) =>
        mode != GameMode.Extreme;
}

public enum WeeklyUpgradeType
{
    NewLine = 0,
    Carriage = 1,
    Tunnels = 2,
    Interchange = 3,
    ExpressTrain = 4
}

public static class WeeklyUpgradeExtensions
{
    public static string ToDisplayTitle(this WeeklyUpgradeType type) => type switch
    {
        WeeklyUpgradeType.NewLine => "Nueva Línea",
        WeeklyUpgradeType.Carriage => "Vagón Extra (+6)",
        WeeklyUpgradeType.Tunnels => "Túneles (+2)",
        WeeklyUpgradeType.Interchange => "Intercambiador",
        WeeklyUpgradeType.ExpressTrain => "Tren Exprés",
        _ => type.ToString()
    };

    public static string ToDescription(this WeeklyUpgradeType type) => type switch
    {
        WeeklyUpgradeType.NewLine => "Desbloquea 1 línea adicional para ampliar la cobertura.",
        WeeklyUpgradeType.Carriage => "Añade 1 vagón (+6 plazas, máx. 3 extra por tren).",
        WeeklyUpgradeType.Tunnels => "Otorga +2 túneles/puentes para cruzar ríos o bahías.",
        WeeklyUpgradeType.Interchange => "Amplía 1 estación de 6 a 12 pasajeros de capacidad.",
        WeeklyUpgradeType.ExpressTrain => "Locomotora Shinkansen (1.65× velocidad) que salta bypass.",
        _ => string.Empty
    };
}

public readonly record struct Vec2f(float X, float Y)
{
    public static float Distance(Vec2f a, Vec2f b)
    {
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    public static Vec2f Lerp(Vec2f a, Vec2f b, float t) =>
        new(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t));
}

public readonly record struct WaterSegment(Vec2f A, Vec2f B, float HalfWidth);

public sealed record WaterBody(
    string Id,
    string Name,
    bool IsClosedPolygon,
    IReadOnlyList<Vec2f> Points,
    float HalfWidth = 22f)
{
    public IReadOnlyList<WaterSegment> GetSegments()
    {
        var list = new List<WaterSegment>();
        if (Points.Count < 2) return list;
        for (int i = 0; i < Points.Count - 1; i++)
        {
            list.Add(new WaterSegment(Points[i], Points[i + 1], HalfWidth));
        }
        if (IsClosedPolygon && Points.Count >= 3)
        {
            list.Add(new WaterSegment(Points[^1], Points[0], HalfWidth));
        }
        return list;
    }
}

public readonly record struct SpawnBounds(float MinX, float MinY, float MaxX, float MaxY);

public readonly record struct StationSeedDef(float X, float Y, StationShape Shape);

public sealed record CityMapDef(
    string Id,
    string Name,
    string Country,
    string Subtitle,
    int InitialLines,
    int MaxLines,
    int InitialLocomotives,
    int InitialTunnels,
    bool HasShinkansen,
    float OvercrowdSeconds,
    IReadOnlyList<WaterBody> WaterRivers,
    SpawnBounds SpawnBounds,
    IReadOnlyList<StationSeedDef> InitialStations);

public enum StationAlertLevel
{
    None = 0,
    WarningSpin = 1,
    EscalatingMediumBlink = 2,
    CriticalIntenseBlink = 3
}

public sealed class StationNode
{
    public int Id { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public StationShape Shape { get; set; }
    public bool HasInterchange { get; set; }
    public List<StationShape> Passengers { get; } = new();
    public float OvercrowdTimer { get; set; }
    public bool ExpressBypass { get; set; }
    public float SpawnAnim { get; set; } = 1f;
    public int LastWarningStep { get; set; }

    public int Capacity => HasInterchange ? 12 : 6;
    public bool IsOvercrowded => Passengers.Count > Capacity;
    public Vec2f Position => new(X, Y);

    public float GetOvercrowdFraction(float limitSeconds) =>
        limitSeconds <= 0f ? 0f : Math.Clamp(OvercrowdTimer / limitSeconds, 0f, 1f);

    public StationAlertLevel GetAlertLevel(float limitSeconds)
    {
        float frac = GetOvercrowdFraction(limitSeconds);
        if (frac >= 0.65f || Passengers.Count >= Capacity + 4)
        {
            return StationAlertLevel.CriticalIntenseBlink;
        }
        if (frac >= 0.25f || Passengers.Count >= Capacity + 2)
        {
            return StationAlertLevel.EscalatingMediumBlink;
        }
        int warnThreshold = (int)MathF.Ceiling((Capacity * 2f) / 3f);
        if (IsOvercrowded || OvercrowdTimer > 0.1f || Passengers.Count >= warnThreshold)
        {
            return StationAlertLevel.WarningSpin;
        }
        return StationAlertLevel.None;
    }
}

public sealed class TrainUnit
{
    public int Id { get; init; }
    public int LineId { get; set; }
    public int SegmentIndex { get; set; }
    public float SegmentT { get; set; }
    public int Direction { get; set; } = 1;
    public int Carriages { get; set; }
    public bool IsShinkansen { get; set; }
    public List<StationShape> Passengers { get; } = new();
    public float DwellTimer { get; set; }
    public bool PendingRemoval { get; set; }
    public int LastStoppedStationId { get; set; } = -1;

    public int Capacity => 6 * (1 + Math.Clamp(Carriages, 0, 3));
    public float SpeedMultiplier => IsShinkansen ? 1.65f : 1.0f;
}

public sealed class MetroLine
{
    public int Id { get; init; }
    public bool Unlocked { get; set; }
    public List<int> StationIds { get; } = new();
    public bool IsLoop { get; set; }
    public List<TrainUnit> Trains { get; } = new();
    public bool IsExpressLine { get; set; }

    public bool Active => StationIds.Count >= 2;

    public int SegmentCount => !Active
        ? 0
        : (IsLoop && StationIds.Count >= 3 ? StationIds.Count : StationIds.Count - 1);

    public (int FromId, int ToId) GetSegment(int index)
    {
        int n = StationIds.Count;
        if (n < 2) return (-1, -1);
        int i = ((index % SegmentCount) + SegmentCount) % SegmentCount;
        int from = StationIds[i];
        int to = StationIds[(i + 1) % n];
        return (from, to);
    }

    public bool ContainsSegment(int a, int b)
    {
        int segs = SegmentCount;
        for (int i = 0; i < segs; i++)
        {
            var (u, v) = GetSegment(i);
            if ((u == a && v == b) || (u == b && v == a)) return true;
        }
        return false;
    }

    public int FindSegmentIndex(int a, int b)
    {
        int segs = SegmentCount;
        for (int i = 0; i < segs; i++)
        {
            var (u, v) = GetSegment(i);
            if ((u == a && v == b) || (u == b && v == a)) return i;
        }
        return -1;
    }
}

public sealed record WeeklyUpgradeOffer(
    int WeekNumber,
    int BaseLocomotives,
    WeeklyUpgradeType OptionA,
    WeeklyUpgradeType OptionB);

public sealed class MetroLineSnapshot
{
    public int Id { get; init; }
    public bool Unlocked { get; init; }
    public List<int> StationIds { get; init; } = new();
    public bool IsLoop { get; init; }
    public bool IsExpressLine { get; init; }
    public List<TrainSnapshot> Trains { get; init; } = new();
}

public sealed class TrainSnapshot
{
    public int Id { get; init; }
    public int SegmentIndex { get; init; }
    public float SegmentT { get; init; }
    public int Direction { get; init; }
    public int Carriages { get; init; }
    public bool IsShinkansen { get; init; }
    public List<StationShape> Passengers { get; init; } = new();
    public float DwellTimer { get; init; }
    public bool PendingRemoval { get; init; }
    public int LastStoppedStationId { get; init; }
}

public sealed class MetroTopologySnapshot
{
    public List<MetroLineSnapshot> Lines { get; init; } = new();
    public int AvailableLocomotives { get; init; }
    public int AvailableCarriages { get; init; }
    public int AvailableTunnels { get; init; }
    public int UsedTunnels { get; init; }
    public int AvailableInterchanges { get; init; }
    public int AvailableExpressTrains { get; init; }
}

public static class Geometry2D
{
    public static float PointToSegmentDistance(Vec2f p, Vec2f a, Vec2f b)
    {
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float lenSq = (dx * dx) + (dy * dy);
        if (lenSq <= 0.0001f) return Vec2f.Distance(p, a);
        float t = Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / lenSq, 0f, 1f);
        float px = a.X + (t * dx);
        float py = a.Y + (t * dy);
        float ex = p.X - px;
        float ey = p.Y - py;
        return MathF.Sqrt((ex * ex) + (ey * ey));
    }

    public static bool SegmentsIntersect(Vec2f a, Vec2f b, Vec2f c, Vec2f d)
    {
        float o1 = Cross(a, b, c);
        float o2 = Cross(a, b, d);
        float o3 = Cross(c, d, a);
        float o4 = Cross(c, d, b);

        if ((o1 > 0f && o2 < 0f || o1 < 0f && o2 > 0f) &&
            (o3 > 0f && o4 < 0f || o3 < 0f && o4 > 0f))
        {
            return true;
        }

        const float eps = 1e-4f;
        if (MathF.Abs(o1) <= eps && OnSegment(a, c, b)) return true;
        if (MathF.Abs(o2) <= eps && OnSegment(a, d, b)) return true;
        if (MathF.Abs(o3) <= eps && OnSegment(c, a, d)) return true;
        if (MathF.Abs(o4) <= eps && OnSegment(c, b, d)) return true;
        return false;
    }

    public static float SegmentToSegmentDistance(Vec2f a, Vec2f b, Vec2f c, Vec2f d)
    {
        if (SegmentsIntersect(a, b, c, d)) return 0f;
        float d1 = PointToSegmentDistance(a, c, d);
        float d2 = PointToSegmentDistance(b, c, d);
        float d3 = PointToSegmentDistance(c, a, b);
        float d4 = PointToSegmentDistance(d, a, b);
        return MathF.Min(MathF.Min(d1, d2), MathF.Min(d3, d4));
    }

    public static bool IsPointInPolygon(Vec2f p, IReadOnlyList<Vec2f> poly)
    {
        if (poly.Count < 3) return false;
        bool inside = false;
        int j = poly.Count - 1;
        for (int i = 0; i < poly.Count; i++)
        {
            var pi = poly[i];
            var pj = poly[j];
            bool intersects = ((pi.Y > p.Y) != (pj.Y > p.Y)) &&
                              (p.X < ((pj.X - pi.X) * (p.Y - pi.Y) / ((pj.Y - pi.Y) + 1e-6f)) + pi.X);
            if (intersects) inside = !inside;
            j = i;
        }
        return inside;
    }

    public static bool IsPointInWater(Vec2f p, WaterBody water, float extraMargin = 0f)
    {
        if (water.IsClosedPolygon && IsPointInPolygon(p, water.Points))
        {
            return true;
        }
        float effectiveWidth = water.IsClosedPolygon ? extraMargin : water.HalfWidth + extraMargin;
        if (effectiveWidth <= 0f) return false;
        var segs = water.GetSegments();
        for (int i = 0; i < segs.Count; i++)
        {
            if (PointToSegmentDistance(p, segs[i].A, segs[i].B) <= effectiveWidth)
            {
                return true;
            }
        }
        return false;
    }

    public static bool IsPointInAnyWater(Vec2f p, IReadOnlyList<WaterBody> waters, float extraMargin = 0f)
    {
        for (int i = 0; i < waters.Count; i++)
        {
            if (IsPointInWater(p, waters[i], extraMargin)) return true;
        }
        return false;
    }

    public static int CountWaterCrossings(Vec2f a, Vec2f b, IReadOnlyList<WaterBody> waters)
    {
        float length = Vec2f.Distance(a, b);
        if (length < 1f || waters.Count == 0) return 0;

        int total = 0;
        // Sample along the segment to merge curved/adjacent segments of the same water body
        // while detecting multiple distinct crossings of a winding river or separate bodies.
        int steps = Math.Clamp((int)MathF.Ceiling(length / 6f), 20, 240);

        for (int w = 0; w < waters.Count; w++)
        {
            var body = waters[w];
            bool inWater = false;
            int bodyCrossings = 0;

            for (int s = 1; s < steps; s++)
            {
                float t = (float)s / steps;
                var pt = Vec2f.Lerp(a, b, t);
                bool wet = IsPointInWater(pt, body, 0f);
                if (wet && !inWater)
                {
                    bodyCrossings++;
                    inWater = true;
                }
                else if (!wet && inWater)
                {
                    inWater = false;
                }
            }

            // Fallback exact check in case a very narrow river lies strictly between two samples
            if (bodyCrossings == 0)
            {
                var segs = body.GetSegments();
                for (int i = 0; i < segs.Count; i++)
                {
                    if (SegmentsIntersect(a, b, segs[i].A, segs[i].B))
                    {
                        bodyCrossings = 1;
                        break;
                    }
                }
            }

            total += bodyCrossings;
        }

        return total;
    }

    private static float Cross(Vec2f a, Vec2f b, Vec2f c) =>
        ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));

    private static bool OnSegment(Vec2f a, Vec2f p, Vec2f b) =>
        p.X >= MathF.Min(a.X, b.X) - 1e-4f && p.X <= MathF.Max(a.X, b.X) + 1e-4f &&
        p.Y >= MathF.Min(a.Y, b.Y) - 1e-4f && p.Y <= MathF.Max(a.Y, b.Y) + 1e-4f;
}

public sealed class MetroScoreEntry
{
    public int BestDelivered { get; set; }
    public int BestWeeks { get; set; }
    public int BestDays { get; set; }
    public int GamesPlayed { get; set; }
}

public sealed class MetroScoreStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public Dictionary<string, MetroScoreEntry> Entries { get; set; } = new();

    public static string MakeKey(string cityId, GameMode mode) => $"{cityId}|{mode}";

    public MetroScoreEntry GetEntry(string cityId, GameMode mode)
    {
        string key = MakeKey(cityId, mode);
        if (Entries.TryGetValue(key, out var entry)) return entry;
        entry = new MetroScoreEntry();
        Entries[key] = entry;
        return entry;
    }

    public bool RecordResult(string cityId, GameMode mode, int delivered, int weekNumber, int dayOfWeek)
    {
        var entry = GetEntry(cityId, mode);
        entry.GamesPlayed++;
        bool isRecord = false;
        int totalDays = ((Math.Max(1, weekNumber) - 1) * 7) + Math.Clamp(dayOfWeek, 0, 6) + 1;
        if (delivered > entry.BestDelivered)
        {
            entry.BestDelivered = delivered;
            isRecord = true;
        }
        if (totalDays > entry.BestDays)
        {
            entry.BestDays = totalDays;
            entry.BestWeeks = Math.Max(1, weekNumber);
        }
        return isRecord;
    }

    public void SaveToFile(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write errors in headless/sandbox environments
        }
    }

    public static MetroScoreStore LoadFromFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<MetroScoreStore>(File.ReadAllText(path), JsonOptions);
                if (loaded != null)
                {
                    loaded.Entries ??= new();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to empty store
        }
        return new MetroScoreStore();
    }
}
