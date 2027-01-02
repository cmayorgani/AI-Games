using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RailDispatch.Simulation;

public readonly record struct Vec2(double X, double Y)
{
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);

    public double Length => Math.Sqrt(X * X + Y * Y);
    public double DistanceTo(Vec2 other) => (this - other).Length;
    public Vec2 Normalized()
    {
        double len = Length;
        return len > 1e-9 ? new Vec2(X / len, Y / len) : new Vec2(1, 0);
    }
    public Vec2 Perp() => new(-Y, X);
    public static Vec2 Lerp(Vec2 a, Vec2 b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}

public enum NodeKind
{
    Station,
    Junction,
    Portal,
    Waypoint
}

public enum SignalAspect
{
    Green,
    Yellow,
    Red
}

public enum TrainType
{
    Commuter,
    Freight,
    Express
}

public enum TrainState
{
    Running,
    StoppedAtSignal,
    DwellingAtStation,
    EmergencyStopped,
    Delivered,
    Collided
}

public enum GameMode
{
    Campaign,
    Endless
}

public enum GameOutcome
{
    Playing,
    Victory,
    Defeat
}

public enum UpgradeKind
{
    BypassTrack,
    AutoSignal,
    SpeedModernization,
    PlatformCapacity
}

public enum GameEventKind
{
    Click,
    SwitchToggled,
    SignalToggled,
    TrainSpawned,
    TrainDeparted,
    StationArrival,
    TrainDelivered,
    LatePenalty,
    NearMissWarning,
    Collision,
    EmergencyBrake,
    UpgradePurchased,
    ErrorAlert
}

public sealed record GameEvent(GameEventKind Kind, string Message = "", double WorldX = 0, double WorldY = 0);

public sealed record TrainSpec(
    TrainType Type,
    string DisplayName,
    string ShortCode,
    int CarsCount,
    double CarLength,
    double CarGap,
    double MaxSpeed,
    double Acceleration,
    double Braking,
    int BasePayout,
    int ExpressBonus,
    int LatePenaltyPerSec,
    string PrimaryColorHex,
    string AccentColorHex,
    bool SkipsSmallStops)
{
    public double TotalLength => CarsCount * CarLength + Math.Max(0, CarsCount - 1) * CarGap;

    public static readonly IReadOnlyDictionary<TrainType, TrainSpec> Catalog =
        new Dictionary<TrainType, TrainSpec>
        {
            [TrainType.Commuter] = new(
                TrainType.Commuter,
                "Cercanías",
                "CER",
                3,
                30,
                5,
                92,
                52,
                84,
                140,
                45,
                2,
                "#2563EB",
                "#E0F2FE",
                false),
            [TrainType.Freight] = new(
                TrainType.Freight,
                "Carga Pesada",
                "CRG",
                5,
                32,
                6,
                58,
                28,
                48,
                260,
                65,
                1,
                "#D97706",
                "#FEF3C7",
                true),
            [TrainType.Express] = new(
                TrainType.Express,
                "Alta Velocidad",
                "EXP",
                4,
                34,
                4,
                138,
                68,
                105,
                220,
                120,
                4,
                "#DC2626",
                "#F8FAFC",
                true)
        };
}

public sealed class RailNode
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public NodeKind Kind { get; init; }
    public Vec2 Pos { get; init; }
    public string ColorHex { get; init; } = "#3B82F6";
    public int Platforms { get; set; } = 1;
    public double DefaultDwellSeconds { get; set; } = 4.5;
    public bool IsEntryPortal { get; init; }
    public bool IsExitPortal { get; init; }
    public bool IsSmallStop { get; init; }
    public int ActiveBranchIndex { get; set; }
    public List<string> OutgoingTrackIds { get; } = new();
    public List<string> IncomingTrackIds { get; } = new();
    public int WaitingPassengers { get; set; }
    public int MaxPassengers { get; set; } = 6;
    public int OccupiedBerths { get; set; }
}

public sealed class RailTrack
{
    public string Id { get; init; } = "";
    public string FromNodeId { get; init; } = "";
    public string ToNodeId { get; init; } = "";
    public string Label { get; init; } = "";
    public bool IsBridge { get; init; }
    public bool IsTunnel { get; init; }
    public bool IsDoubleTrack { get; init; }
    public bool IsBypass { get; init; }
    public double SpeedLimit { get; set; } = 110;
    public bool UnlockedByUpgrade { get; init; }
    public bool IsUnlocked { get; set; } = true;
    public List<Vec2> ControlPoints { get; init; } = new();

    public List<Vec2> SampledPoints { get; private set; } = new();
    public List<double> ArcLengths { get; private set; } = new();
    public double TotalLength { get; private set; }

    public void RebuildGeometry(int subdivisionsPerSegment = 14)
    {
        var raw = ControlPoints.Count >= 2 ? ControlPoints : new List<Vec2> { new(0, 0), new(10, 0) };
        var pts = new List<Vec2>();

        if (raw.Count == 2)
        {
            pts.Add(raw[0]);
            pts.Add(Vec2.Lerp(raw[0], raw[1], 0.5));
            pts.Add(raw[1]);
        }
        else
        {
            // Catmull-Rom smooth spline through control points
            for (int i = 0; i < raw.Count - 1; i++)
            {
                Vec2 p0 = i == 0 ? raw[0] : raw[i - 1];
                Vec2 p1 = raw[i];
                Vec2 p2 = raw[i + 1];
                Vec2 p3 = i + 2 < raw.Count ? raw[i + 2] : raw[raw.Count - 1];

                int steps = Math.Max(4, subdivisionsPerSegment);
                for (int s = 0; s < steps; s++)
                {
                    double t = (double)s / steps;
                    pts.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            pts.Add(raw[raw.Count - 1]);
        }

        var lengths = new List<double>(pts.Count) { 0.0 };
        double total = 0.0;
        for (int i = 1; i < pts.Count; i++)
        {
            total += pts[i - 1].DistanceTo(pts[i]);
            lengths.Add(total);
        }

        SampledPoints = pts;
        ArcLengths = lengths;
        TotalLength = Math.Max(1.0, total);
    }

    public (Vec2 Pos, Vec2 Tangent) SampleAtDistance(double dist)
    {
        if (SampledPoints.Count < 2)
        {
            return (new Vec2(0, 0), new Vec2(1, 0));
        }

        double clamped = Math.Clamp(dist, 0.0, TotalLength);
        int lo = 0;
        int hi = ArcLengths.Count - 1;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (ArcLengths[mid] <= clamped) lo = mid;
            else hi = mid;
        }

        double l0 = ArcLengths[lo];
        double l1 = ArcLengths[hi];
        double segLen = Math.Max(1e-6, l1 - l0);
        double t = Math.Clamp((clamped - l0) / segLen, 0.0, 1.0);
        Vec2 p0 = SampledPoints[lo];
        Vec2 p1 = SampledPoints[hi];
        Vec2 pos = Vec2.Lerp(p0, p1, t);
        Vec2 tan = (p1 - p0).Normalized();
        return (pos, tan);
    }

    private static Vec2 CatmullRom(Vec2 p0, Vec2 p1, Vec2 p2, Vec2 p3, double t)
    {
        double t2 = t * t;
        double t3 = t2 * t;
        double x = 0.5 * ((2.0 * p1.X) +
                          (-p0.X + p2.X) * t +
                          (2.0 * p0.X - 5.0 * p1.X + 4.0 * p2.X - p3.X) * t2 +
                          (-p0.X + 3.0 * p1.X - 3.0 * p2.X + p3.X) * t3);
        double y = 0.5 * ((2.0 * p1.Y) +
                          (-p0.Y + p2.Y) * t +
                          (2.0 * p0.Y - 5.0 * p1.Y + 4.0 * p2.Y - p3.Y) * t2 +
                          (-p0.Y + 3.0 * p1.Y - 3.0 * p2.Y + p3.Y) * t3);
        return new Vec2(x, y);
    }
}

public sealed class RailSignal
{
    public string Id { get; init; } = "";
    public string NodeId { get; init; } = "";
    public string ApproachTrackId { get; init; } = "";
    public string ProtectedTrackId { get; init; } = "";
    public SignalAspect Aspect { get; set; } = SignalAspect.Green;
    public bool IsAutomatic { get; set; }
    public bool ManualHoldRed { get; set; }
    public Vec2 Pos { get; set; }
    public Vec2 Direction { get; set; } = new(1, 0);
}

public sealed class TimetableEntry
{
    public string Id { get; init; } = "";
    public string Callsign { get; init; } = "";
    public TrainType Type { get; init; }
    public string EntryPortalId { get; init; } = "";
    public string ExitPortalId { get; init; } = "";
    public List<string> StopStationIds { get; init; } = new();
    public double SpawnTime { get; init; }
    public double TargetArrivalTime { get; init; }
    public bool Spawned { get; set; }
    public int RewardBonus { get; init; }
}

public readonly record struct BreadcrumbPoint(Vec2 Pos, Vec2 Dir, double CumulativeDist);

public readonly record struct CarPose(Vec2 Center, Vec2 Forward, int CarIndex, bool IsLocomotive);

public sealed class TrainEntity
{
    public int Id { get; init; }
    public string Callsign { get; init; } = "";
    public TrainType Type { get; init; }
    public string CurrentTrackId { get; set; } = "";
    public double DistanceOnTrack { get; set; }
    public double Speed { get; set; }
    public double TargetSpeed { get; set; }
    public List<string> RouteStops { get; init; } = new();
    public HashSet<string> CompletedStops { get; } = new();
    public string ExitPortalId { get; init; } = "";
    public TrainState State { get; set; } = TrainState.Running;
    public double DwellRemaining { get; set; }
    public double SpawnTime { get; init; }
    public double ScheduledArrivalTime { get; init; }
    public double ActualArrivalTime { get; set; }
    public double DelaySeconds { get; set; }
    public double DistanceTraveled { get; set; }
    public int RewardBonus { get; init; }
    public int CarsCount { get; init; }
    public double TotalLength { get; init; }
    public bool Braking { get; set; }
    public double NearMissCooldown { get; set; }
    public double CollidedAge { get; set; }
    public string? WaitingAtSignalId { get; set; }
    public string? DwellingStationId { get; set; }
    public Vec2 HeadPos { get; set; }
    public Vec2 HeadDir { get; set; } = new(1, 0);

    public List<BreadcrumbPoint> Trail { get; } = new();

    public TrainSpec Spec => TrainSpec.Catalog[Type];

    public void RecordHead(Vec2 pos, Vec2 dir, double minSpacing = 4.0)
    {
        HeadPos = pos;
        HeadDir = dir.Normalized();

        if (Trail.Count == 0)
        {
            Trail.Add(new BreadcrumbPoint(HeadPos, HeadDir, DistanceTraveled));
            return;
        }

        var last = Trail[Trail.Count - 1];
        if (last.Pos.DistanceTo(HeadPos) >= minSpacing)
        {
            Trail.Add(new BreadcrumbPoint(HeadPos, HeadDir, DistanceTraveled));
            double keepDist = TotalLength + 90.0;
            while (Trail.Count > 2 && DistanceTraveled - Trail[0].CumulativeDist > keepDist)
            {
                Trail.RemoveAt(0);
            }
        }
    }

    public List<CarPose> GetCarPoses()
    {
        var spec = Spec;
        var poses = new List<CarPose>(spec.CarsCount);
        double pitch = spec.CarLength + spec.CarGap;

        for (int i = 0; i < spec.CarsCount; i++)
        {
            double backOffset = (spec.CarLength * 0.5) + (i * pitch);
            var (pos, dir) = SampleTrailBehind(backOffset);
            poses.Add(new CarPose(pos, dir, i, i == 0));
        }

        return poses;
    }

    public (Vec2 Pos, Vec2 Dir) SampleTrailBehind(double backOffset)
    {
        if (Trail.Count == 0)
        {
            return (HeadPos - HeadDir * backOffset, HeadDir);
        }

        double target = DistanceTraveled - backOffset;
        if (target >= Trail[Trail.Count - 1].CumulativeDist)
        {
            double extra = target - Trail[Trail.Count - 1].CumulativeDist;
            return (Trail[Trail.Count - 1].Pos + Trail[Trail.Count - 1].Dir * extra, Trail[Trail.Count - 1].Dir);
        }

        if (target <= Trail[0].CumulativeDist)
        {
            double extra = Trail[0].CumulativeDist - target;
            return (Trail[0].Pos - Trail[0].Dir * extra, Trail[0].Dir);
        }

        for (int i = Trail.Count - 1; i > 0; i--)
        {
            var hi = Trail[i];
            var lo = Trail[i - 1];
            if (target <= hi.CumulativeDist && target >= lo.CumulativeDist)
            {
                double span = Math.Max(1e-6, hi.CumulativeDist - lo.CumulativeDist);
                double t = (target - lo.CumulativeDist) / span;
                Vec2 pos = Vec2.Lerp(lo.Pos, hi.Pos, t);
                Vec2 dir = (hi.Pos - lo.Pos).Length > 1e-5 ? (hi.Pos - lo.Pos).Normalized() : hi.Dir;
                return (pos, dir);
            }
        }

        return (HeadPos - HeadDir * backOffset, HeadDir);
    }
}

public sealed class RiverFeature
{
    public List<Vec2> Points { get; init; } = new();
    public double Width { get; init; } = 52;
}

public sealed class RidgeFeature
{
    public Vec2 Center { get; init; }
    public double RadiusX { get; init; } = 130;
    public double RadiusY { get; init; } = 90;
    public double AngleRad { get; init; }
    public double Elevation { get; init; } = 1.0;
}

public sealed class CityFeature
{
    public Vec2 Center { get; init; }
    public double Radius { get; init; } = 68;
    public string Label { get; init; } = "";
}

public sealed class ForestFeature
{
    public Vec2 Center { get; init; }
    public double Radius { get; init; } = 95;
    public int Seed { get; init; }
}

public sealed class NetworkTerrain
{
    public List<RiverFeature> Rivers { get; init; } = new();
    public List<RidgeFeature> Ridges { get; init; } = new();
    public List<CityFeature> Cities { get; init; } = new();
    public List<ForestFeature> Forests { get; init; } = new();
}

public sealed class NetworkDefinition
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Region { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public int DifficultyStars { get; init; } = 1;
    public double WorldWidth { get; init; } = 1600;
    public double WorldHeight { get; init; } = 900;
    public List<RailNode> Nodes { get; init; } = new();
    public List<RailTrack> Tracks { get; init; } = new();
    public List<RailSignal> Signals { get; init; } = new();
    public List<TimetableEntry> Timetable { get; init; } = new();
    public NetworkTerrain Terrain { get; init; } = new();
    public int StartingCredits { get; init; } = 320;
    public int TargetDeliveries { get; init; } = 8;
    public int MaxCollisions { get; init; } = 3;
    public string? UnlockableBypassTrackId { get; init; }
    public int BypassCost { get; init; } = 260;
    public int AutoSignalCost { get; init; } = 160;
    public int SpeedUpgradeCost { get; init; } = 280;
    public int PlatformUpgradeCost { get; init; } = 220;

    public NetworkDefinition CloneForSession()
    {
        var nodes = Nodes.Select(n => new RailNode
        {
            Id = n.Id,
            Name = n.Name,
            Kind = n.Kind,
            Pos = n.Pos,
            ColorHex = n.ColorHex,
            Platforms = n.Platforms,
            DefaultDwellSeconds = n.DefaultDwellSeconds,
            IsEntryPortal = n.IsEntryPortal,
            IsExitPortal = n.IsExitPortal,
            IsSmallStop = n.IsSmallStop,
            ActiveBranchIndex = n.ActiveBranchIndex,
            WaitingPassengers = n.WaitingPassengers,
            MaxPassengers = n.MaxPassengers,
            OccupiedBerths = 0
        }).ToList();

        var tracks = Tracks.Select(t =>
        {
            var copy = new RailTrack
            {
                Id = t.Id,
                FromNodeId = t.FromNodeId,
                ToNodeId = t.ToNodeId,
                Label = t.Label,
                IsBridge = t.IsBridge,
                IsTunnel = t.IsTunnel,
                IsDoubleTrack = t.IsDoubleTrack,
                IsBypass = t.IsBypass,
                SpeedLimit = t.SpeedLimit,
                UnlockedByUpgrade = t.UnlockedByUpgrade,
                IsUnlocked = t.IsUnlocked,
                ControlPoints = t.ControlPoints.ToList()
            };
            copy.RebuildGeometry();
            return copy;
        }).ToList();

        var signals = Signals.Select(s => new RailSignal
        {
            Id = s.Id,
            NodeId = s.NodeId,
            ApproachTrackId = s.ApproachTrackId,
            ProtectedTrackId = s.ProtectedTrackId,
            Aspect = s.Aspect,
            IsAutomatic = s.IsAutomatic,
            ManualHoldRed = s.ManualHoldRed,
            Pos = s.Pos,
            Direction = s.Direction
        }).ToList();

        var timetable = Timetable.Select(e => new TimetableEntry
        {
            Id = e.Id,
            Callsign = e.Callsign,
            Type = e.Type,
            EntryPortalId = e.EntryPortalId,
            ExitPortalId = e.ExitPortalId,
            StopStationIds = e.StopStationIds.ToList(),
            SpawnTime = e.SpawnTime,
            TargetArrivalTime = e.TargetArrivalTime,
            Spawned = false,
            RewardBonus = e.RewardBonus
        }).ToList();

        var def = new NetworkDefinition
        {
            Id = Id,
            Name = Name,
            Region = Region,
            Subtitle = Subtitle,
            DifficultyStars = DifficultyStars,
            WorldWidth = WorldWidth,
            WorldHeight = WorldHeight,
            Nodes = nodes,
            Tracks = tracks,
            Signals = signals,
            Timetable = timetable,
            Terrain = Terrain,
            StartingCredits = StartingCredits,
            TargetDeliveries = TargetDeliveries,
            MaxCollisions = MaxCollisions,
            UnlockableBypassTrackId = UnlockableBypassTrackId,
            BypassCost = BypassCost,
            AutoSignalCost = AutoSignalCost,
            SpeedUpgradeCost = SpeedUpgradeCost,
            PlatformUpgradeCost = PlatformUpgradeCost
        };

        def.RebuildTopologyAndSignalPositions();
        return def;
    }

    public void RebuildTopologyAndSignalPositions()
    {
        var nodeMap = Nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        foreach (var n in Nodes)
        {
            n.OutgoingTrackIds.Clear();
            n.IncomingTrackIds.Clear();
        }

        foreach (var t in Tracks)
        {
            t.RebuildGeometry();
            if (nodeMap.TryGetValue(t.FromNodeId, out var from))
            {
                from.OutgoingTrackIds.Add(t.Id);
            }
            if (nodeMap.TryGetValue(t.ToNodeId, out var to))
            {
                to.IncomingTrackIds.Add(t.Id);
            }
        }

        foreach (var n in Nodes)
        {
            if (n.OutgoingTrackIds.Count == 0)
            {
                n.ActiveBranchIndex = 0;
            }
            else
            {
                // Clamp active branch to unlocked outgoing track if possible
                n.ActiveBranchIndex = Math.Clamp(n.ActiveBranchIndex, 0, n.OutgoingTrackIds.Count - 1);
                var current = Tracks.FirstOrDefault(t => t.Id == n.OutgoingTrackIds[n.ActiveBranchIndex]);
                if (current != null && !current.IsUnlocked)
                {
                    int unlockedIdx = n.OutgoingTrackIds.FindIndex(id => Tracks.First(tr => tr.Id == id).IsUnlocked);
                    if (unlockedIdx >= 0) n.ActiveBranchIndex = unlockedIdx;
                }
            }
        }

        var trackMap = Tracks.ToDictionary(t => t.Id, StringComparer.Ordinal);
        foreach (var s in Signals)
        {
            if (!string.IsNullOrEmpty(s.ApproachTrackId) && trackMap.TryGetValue(s.ApproachTrackId, out var app))
            {
                double d = Math.Max(0, app.TotalLength - 34.0);
                var (pt, tan) = app.SampleAtDistance(d);
                Vec2 side = tan.Perp();
                s.Pos = pt + side * 24.0;
                s.Direction = tan;
            }
            else if (trackMap.TryGetValue(s.ProtectedTrackId, out var prot))
            {
                double d = Math.Min(prot.TotalLength, 28.0);
                var (pt, tan) = prot.SampleAtDistance(d);
                Vec2 side = tan.Perp();
                s.Pos = pt - side * 24.0;
                s.Direction = tan;
            }
            else if (nodeMap.TryGetValue(s.NodeId, out var node))
            {
                s.Pos = node.Pos + new Vec2(0, -28);
                s.Direction = new Vec2(1, 0);
            }
        }
    }
}

public sealed record UpgradeOffer(
    UpgradeKind Kind,
    string Label,
    string ShortLabel,
    int Cost,
    bool Available,
    bool Applied,
    string? TargetId,
    string Description);

public sealed class CampaignProgress
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public List<string> CompletedNetworkIds { get; set; } = new();
    public Dictionary<string, int> BestScores { get; set; } = new();
    public Dictionary<string, int> BestPunctuality { get; set; } = new();
    public int CurrentNetworkIndex { get; set; }
    public int TotalDelivered { get; set; }

    public void RecordCompletion(string networkId, int score, int punctualityPct, int delivered, int nextIndex, int totalNetworks)
    {
        if (!CompletedNetworkIds.Contains(networkId))
        {
            CompletedNetworkIds.Add(networkId);
        }
        if (!BestScores.TryGetValue(networkId, out int prevScore) || score > prevScore)
        {
            BestScores[networkId] = score;
        }
        if (!BestPunctuality.TryGetValue(networkId, out int prevPunc) || punctualityPct > prevPunc)
        {
            BestPunctuality[networkId] = punctualityPct;
        }
        TotalDelivered += delivered;
        CurrentNetworkIndex = Math.Clamp(nextIndex, 0, Math.Max(0, totalNetworks - 1));
    }

    public static CampaignProgress LoadFromFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<CampaignProgress>(File.ReadAllText(path), JsonOptions);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            // Fall back safely
        }
        return new CampaignProgress();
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
            // Ignore write errors in headless/sandboxed runs
        }
    }
}
