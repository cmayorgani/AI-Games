using System;
using System.Collections.Generic;
using System.Linq;

namespace MiniMetro.Simulation;

public sealed class MetroSession
{
    public const int MaxUndoDepth = 20;
    public const float DayDurationSeconds = 12f;
    public const float BaseTrainSpeed = 125f;
    public const float MinStationSpacing = 105f;
    public const int MaxCarriagesPerTrain = 3;

    private static readonly string[] DayNames = ["Lun", "Mar", "Mié", "Jue", "Vie", "Sáb", "Dom"];
    private static readonly StationShape[] CommonShapes = [StationShape.Circle, StationShape.Triangle, StationShape.Square];
    private static readonly StationShape[] RareShapes =
    [
        StationShape.Star, StationShape.Cross, StationShape.Pentagon, StationShape.Diamond, StationShape.Gem
    ];

    private readonly Random _rng;
    private readonly List<MetroTopologySnapshot> _undoStack = new();
    private int _nextStationId = 1;
    private int _nextTrainId = 1;
    private float _stationSpawnTimer;
    private float _passengerSpawnTimer;
    private int _lastUpgradeWeek = 1;
    private int _rareShapesUnlocked;

    public CityMapDef City { get; }
    public GameMode Mode { get; }
    public int Seed { get; }

    public List<StationNode> Stations { get; } = new();
    public List<MetroLine> Lines { get; } = new();

    public float ElapsedSeconds { get; private set; }
    public int DeliveredCount { get; private set; }
    public int TotalPassengersSpawned { get; private set; }

    public int AvailableLocomotives { get; private set; }
    public int AvailableCarriages { get; private set; }
    public int AvailableTunnels { get; private set; }
    public int UsedTunnels { get; private set; }
    public int AvailableInterchanges { get; private set; }
    public int AvailableExpressTrains { get; private set; }

    public WeeklyUpgradeOffer? PendingUpgrade { get; private set; }
    public bool GameOver { get; private set; }
    public string GameOverReason { get; private set; } = string.Empty;
    public string LastError { get; private set; } = string.Empty;

    public int TotalDaysElapsed => (int)(ElapsedSeconds / DayDurationSeconds);
    public int WeekNumber => 1 + (TotalDaysElapsed / 7);
    public int DayOfWeekIndex => TotalDaysElapsed % 7;
    public string DayOfWeekName => DayNames[Math.Clamp(DayOfWeekIndex, 0, 6)];
    public float WeekProgress => Math.Clamp(((ElapsedSeconds % (DayDurationSeconds * 7f)) / (DayDurationSeconds * 7f)), 0f, 1f);
    public float DayProgress => Math.Clamp(((ElapsedSeconds % DayDurationSeconds) / DayDurationSeconds), 0f, 1f);

    public int UndoDepth => _undoStack.Count;
    public bool CanUndo => Mode.AllowsLineModification() && _undoStack.Count > 0 && !GameOver;
    public bool AllowsLineEditing => Mode.AllowsLineModification();

    public event Action<int, StationShape, int>? DeliveredEvent;
    public event Action<int, int, StationShape>? PickupEvent;
    public event Action<StationNode>? StationSpawnEvent;
    public event Action<StationNode, float>? OvercrowdWarningEvent;
    public event Action<WeeklyUpgradeOffer>? WeeklyUpgradeReadyEvent;
    public event Action<string, int, int>? GameOverEvent;

    public MetroSession(CityMapDef city, GameMode mode = GameMode.Normal, int seed = 2026)
    {
        City = city ?? throw new ArgumentNullException(nameof(city));
        Mode = mode;
        Seed = seed;
        _rng = new Random(seed);

        if (mode == GameMode.Creative)
        {
            AvailableLocomotives = 12;
            AvailableCarriages = 10;
            AvailableTunnels = 20;
            AvailableInterchanges = 6;
            AvailableExpressTrains = 4;
        }
        else
        {
            AvailableLocomotives = city.InitialLocomotives;
            AvailableCarriages = 0;
            AvailableTunnels = city.InitialTunnels;
            AvailableInterchanges = 0;
            AvailableExpressTrains = city.HasShinkansen ? 1 : 0;
        }

        int initialUnlocked = mode == GameMode.Creative ? city.MaxLines : city.InitialLines;
        for (int i = 0; i < city.MaxLines; i++)
        {
            Lines.Add(new MetroLine
            {
                Id = i,
                Unlocked = i < initialUnlocked
            });
        }

        foreach (var s in city.InitialStations)
        {
            Stations.Add(new StationNode
            {
                Id = _nextStationId++,
                X = s.X,
                Y = s.Y,
                Shape = s.Shape,
                SpawnAnim = 1f
            });
        }

        // Seed gentle opening demand
        _stationSpawnTimer = 22f;
        _passengerSpawnTimer = 2.6f;
        SpawnInitialPassengers();
    }

    public StationNode? GetStation(int stationId)
    {
        for (int i = 0; i < Stations.Count; i++)
        {
            if (Stations[i].Id == stationId) return Stations[i];
        }
        return null;
    }

    public MetroLine? GetLine(int lineId)
    {
        if (lineId < 0 || lineId >= Lines.Count) return null;
        return Lines[lineId];
    }

    public int UnlockedLineCount => Lines.Count(l => l.Unlocked);

    public int PreviewWaterCrossings(int stationAId, int stationBId)
    {
        var a = GetStation(stationAId);
        var b = GetStation(stationBId);
        if (a == null || b == null) return 0;
        return Geometry2D.CountWaterCrossings(a.Position, b.Position, City.WaterRivers);
    }

    public int PreviewConnectionTunnelCost(int lineId, int fromStationId, int toStationId)
    {
        var line = GetLine(lineId);
        var from = GetStation(fromStationId);
        var to = GetStation(toStationId);
        if (line == null || from == null || to == null || fromStationId == toStationId) return 0;
        if (line.ContainsSegment(fromStationId, toStationId)) return 0;
        return Geometry2D.CountWaterCrossings(from.Position, to.Position, City.WaterRivers);
    }

    public bool CanAffordTunnels(int cost) => Mode == GameMode.Creative || cost <= AvailableTunnels;

    public void Tick(float deltaSeconds)
    {
        if (GameOver || PendingUpgrade != null || deltaSeconds <= 0f) return;

        float remaining = Math.Min(deltaSeconds, 120f);
        const float maxStep = 0.05f;
        while (remaining > 0f && !GameOver && PendingUpgrade == null)
        {
            float dt = MathF.Min(remaining, maxStep);
            remaining -= dt;
            StepFixed(dt);
        }
    }

    private void StepFixed(float dt)
    {
        ElapsedSeconds += dt;

        // Animate newly spawned stations
        for (int i = 0; i < Stations.Count; i++)
        {
            if (Stations[i].SpawnAnim < 1f)
            {
                Stations[i].SpawnAnim = MathF.Min(1f, Stations[i].SpawnAnim + (dt * 2.5f));
            }
        }

        // Sunday -> Monday weekly upgrade check
        if (WeekNumber > _lastUpgradeWeek)
        {
            _lastUpgradeWeek = WeekNumber;
            TriggerWeeklyUpgrade();
            return;
        }

        // Spawn stations gradually (skipped in Creative unless desired; still gentle in Endless/Normal/Extreme)
        if (Mode != GameMode.Creative)
        {
            _stationSpawnTimer -= dt;
            if (_stationSpawnTimer <= 0f)
            {
                TrySpawnStation();
                float baseInterval = Math.Max(16f, 30f - (WeekNumber * 1.4f));
                _stationSpawnTimer = baseInterval;
            }
        }

        // Spawn passengers
        _passengerSpawnTimer -= dt;
        if (_passengerSpawnTimer <= 0f)
        {
            SpawnPassengerBurst();
            float rateScale = Math.Clamp(1.0f + ((WeekNumber - 1) * 0.16f) + ((Stations.Count - 3) * 0.06f), 1f, 3.6f);
            float baseDelay = Mode == GameMode.Creative ? 5.2f : (Mode == GameMode.Endless ? 3.8f : 3.2f);
            _passengerSpawnTimer = Math.Max(0.75f, baseDelay / rateScale);
        }

        // Move trains and handle boarding/alighting/transfers
        UpdateTrains(dt);

        // Update station overcrowd timers
        UpdateOvercrowding(dt);
    }

    private void SpawnInitialPassengers()
    {
        if (Stations.Count < 2) return;
        for (int i = 0; i < Stations.Count; i++)
        {
            var st = Stations[i];
            var target = PickPassengerDestination(st.Shape);
            st.Passengers.Add(target);
            TotalPassengersSpawned++;
        }
    }

    private void SpawnPassengerBurst()
    {
        if (Stations.Count < 2) return;
        int count = Stations.Count >= 8 && _rng.NextDouble() < 0.35 ? 2 : 1;
        for (int k = 0; k < count; k++)
        {
            int idx = _rng.Next(Stations.Count);
            var st = Stations[idx];
            // Soft cap in Creative so sandbox stays clean
            if (Mode == GameMode.Creative && st.Passengers.Count >= st.Capacity) continue;
            var dest = PickPassengerDestination(st.Shape);
            st.Passengers.Add(dest);
            TotalPassengersSpawned++;
        }
    }

    private StationShape PickPassengerDestination(StationShape originShape)
    {
        var availableShapes = Stations
            .Select(s => s.Shape)
            .Distinct()
            .Where(sh => sh != originShape)
            .ToList();

        if (availableShapes.Count == 0)
        {
            return originShape == StationShape.Circle ? StationShape.Triangle : StationShape.Circle;
        }

        // Slightly weight rare shapes higher to encourage smart transfer hubs
        var weighted = new List<StationShape>();
        foreach (var sh in availableShapes)
        {
            int weight = sh.IsRare() ? 3 : 2;
            for (int w = 0; w < weight; w++) weighted.Add(sh);
        }
        return weighted[_rng.Next(weighted.Count)];
    }

    private StationNode? TrySpawnStation()
    {
        const int maxStations = 22;
        if (Stations.Count >= maxStations) return null;

        bool canCrossWater = AvailableTunnels > 0 || Mode == GameMode.Creative;
        var anchor = Stations[0].Position;

        // Expand spawn region gently as weeks progress
        float expansion = Math.Clamp(0.55f + (WeekNumber * 0.12f), 0.55f, 1.0f);
        var b = City.SpawnBounds;
        float cx = (b.MinX + b.MaxX) * 0.5f;
        float cy = (b.MinY + b.MaxY) * 0.5f;
        float halfW = (b.MaxX - b.MinX) * 0.5f * expansion;
        float halfH = (b.MaxY - b.MinY) * 0.5f * expansion;

        float minX = Math.Max(b.MinX, cx - halfW);
        float maxX = Math.Min(b.MaxX, cx + halfW);
        float minY = Math.Max(b.MinY, cy - halfH);
        float maxY = Math.Min(b.MaxY, cy + halfH);

        StationShape shape = ChooseNextStationShape();

        for (int attempt = 0; attempt < 60; attempt++)
        {
            float x = minX + ((float)_rng.NextDouble() * (maxX - minX));
            float y = minY + ((float)_rng.NextDouble() * (maxY - minY));
            var candidate = new Vec2f(x, y);

            // Keep on dry land with comfortable margin from rivers/lakes
            if (Geometry2D.IsPointInAnyWater(candidate, City.WaterRivers, 28f)) continue;

            // Keep minimum spacing from all existing stations
            bool tooClose = false;
            for (int i = 0; i < Stations.Count; i++)
            {
                if (Vec2f.Distance(candidate, Stations[i].Position) < MinStationSpacing)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            // Anti-RNG fairness: avoid spawning a rare unique shape isolated across water when player has 0 tunnels
            if (!canCrossWater && shape.IsRare())
            {
                bool reachableDry = false;
                for (int i = 0; i < Stations.Count; i++)
                {
                    if (Geometry2D.CountWaterCrossings(candidate, Stations[i].Position, City.WaterRivers) == 0)
                    {
                        reachableDry = true;
                        break;
                    }
                }
                if (!reachableDry) continue;
            }
            else if (!canCrossWater && attempt < 40)
            {
                // Prefer same bank when tunnels == 0
                if (Geometry2D.CountWaterCrossings(candidate, anchor, City.WaterRivers) > 0) continue;
            }

            var node = new StationNode
            {
                Id = _nextStationId++,
                X = x,
                Y = y,
                Shape = shape,
                SpawnAnim = 0.01f
            };
            Stations.Add(node);
            StationSpawnEvent?.Invoke(node);
            return node;
        }

        return null;
    }

    private StationShape ChooseNextStationShape()
    {
        // Unlock rare shapes progressively with station count and weeks
        int targetRare = Math.Clamp((Stations.Count - 2) / 2, 0, RareShapes.Length);
        if (_rareShapesUnlocked < targetRare && _rng.NextDouble() < 0.65)
        {
            return RareShapes[_rareShapesUnlocked++];
        }

        // Weighted pick among common shapes (Circle more common)
        double r = _rng.NextDouble();
        if (r < 0.45) return StationShape.Circle;
        if (r < 0.78) return StationShape.Triangle;
        return StationShape.Square;
    }

    private void UpdateTrains(float dt)
    {
        // Build routing graph once per tick step if needed
        Dictionary<StationShape, Dictionary<int, int>>? distanceCache = null;

        for (int l = 0; l < Lines.Count; l++)
        {
            var line = Lines[l];
            if (!line.Active || line.Trains.Count == 0) continue;

            int segCount = line.SegmentCount;
            if (segCount <= 0) continue;

            for (int t = line.Trains.Count - 1; t >= 0; t--)
            {
                var train = line.Trains[t];
                train.SegmentIndex = Math.Clamp(train.SegmentIndex, 0, segCount - 1);

                if (train.DwellTimer > 0f)
                {
                    train.DwellTimer = Math.Max(0f, train.DwellTimer - dt);
                    continue;
                }

                var (fromId, toId) = line.GetSegment(train.SegmentIndex);
                var fromSt = GetStation(fromId);
                var toSt = GetStation(toId);
                if (fromSt == null || toSt == null) continue;

                float segLen = MathF.Max(20f, Vec2f.Distance(fromSt.Position, toSt.Position));
                float speed = BaseTrainSpeed * train.SpeedMultiplier;
                float deltaT = (speed * dt) / segLen;

                train.SegmentT += deltaT * train.Direction;

                if (train.SegmentT >= 1f)
                {
                    train.SegmentT = 1f;
                    distanceCache ??= BuildAllDistanceMaps();
                    ArriveAtStation(line, train, toSt, distanceCache);

                    if (train.PendingRemoval && train.Passengers.Count == 0)
                    {
                        ReclaimTrain(line, train);
                        continue;
                    }

                    AdvanceAfterArrival(line, train, arrivingAtEnd: true);
                }
                else if (train.SegmentT <= 0f)
                {
                    train.SegmentT = 0f;
                    distanceCache ??= BuildAllDistanceMaps();
                    ArriveAtStation(line, train, fromSt, distanceCache);

                    if (train.PendingRemoval && train.Passengers.Count == 0)
                    {
                        ReclaimTrain(line, train);
                        continue;
                    }

                    AdvanceAfterArrival(line, train, arrivingAtEnd: false);
                }
            }
        }
    }

    private void AdvanceAfterArrival(MetroLine line, TrainUnit train, bool arrivingAtEnd)
    {
        int segCount = line.SegmentCount;
        if (segCount <= 0) return;

        if (line.IsLoop && line.StationIds.Count >= 3)
        {
            if (arrivingAtEnd)
            {
                train.SegmentIndex = (train.SegmentIndex + 1) % segCount;
                train.SegmentT = 0f;
            }
            else
            {
                train.SegmentIndex = (train.SegmentIndex - 1 + segCount) % segCount;
                train.SegmentT = 1f;
            }
            return;
        }

        if (arrivingAtEnd)
        {
            if (train.SegmentIndex < segCount - 1)
            {
                train.SegmentIndex++;
                train.SegmentT = 0f;
            }
            else
            {
                train.Direction = -1;
                train.SegmentT = 1f;
            }
        }
        else
        {
            if (train.SegmentIndex > 0)
            {
                train.SegmentIndex--;
                train.SegmentT = 1f;
            }
            else
            {
                train.Direction = 1;
                train.SegmentT = 0f;
            }
        }
    }

    private bool ShouldBypassStation(MetroLine line, TrainUnit train, StationNode station)
    {
        bool isExpress = train.IsShinkansen || line.IsExpressLine;
        if (!isExpress || !station.ExpressBypass) return false;
        if (line.IsLoop && line.StationIds.Count >= 3) return true;
        // Terminals of non-loop lines are never bypassed so trains can reverse cleanly
        bool isTerminal = line.StationIds.Count > 0 &&
                          (station.Id == line.StationIds[0] || station.Id == line.StationIds[^1]);
        return !isTerminal;
    }

    private void ArriveAtStation(
        MetroLine line,
        TrainUnit train,
        StationNode station,
        Dictionary<StationShape, Dictionary<int, int>> distanceMaps)
    {
        if (ShouldBypassStation(line, train, station))
        {
            return;
        }

        train.LastStoppedStationId = station.Id;
        int moved = 0;

        // 1. Alight: deliver matching passengers OR transfer off to strictly better line
        var currentLineShapes = GetReachableShapesOnLine(line, train);
        for (int i = train.Passengers.Count - 1; i >= 0; i--)
        {
            var dest = train.Passengers[i];
            if (dest == station.Shape)
            {
                train.Passengers.RemoveAt(i);
                DeliveredCount++;
                moved++;
                DeliveredEvent?.Invoke(station.Id, dest, DeliveredCount);
                continue;
            }

            if (train.PendingRemoval)
            {
                // Always offload when being retired
                train.Passengers.RemoveAt(i);
                station.Passengers.Add(dest);
                moved++;
                continue;
            }

            // Smart transfer: alight if this line doesn't reach destination directly,
            // station is not already overcrowded, and another line at this station is strictly closer.
            if (!currentLineShapes.Contains(dest) &&
                station.Passengers.Count < station.Capacity &&
                HasStrictlyBetterOtherLine(station.Id, line.Id, dest, distanceMaps))
            {
                train.Passengers.RemoveAt(i);
                station.Passengers.Add(dest);
                moved++;
            }
        }

        // 2. Board waiting passengers (direct destinations first, then BFS hop-reducing transfers)
        if (!train.PendingRemoval && train.Passengers.Count < train.Capacity && station.Passengers.Count > 0)
        {
            var directIndices = new List<int>();
            var transferIndices = new List<int>();

            for (int i = 0; i < station.Passengers.Count; i++)
            {
                var dest = station.Passengers[i];
                if (dest == station.Shape)
                {
                    // Edge case: passenger already at destination
                    directIndices.Add(i);
                    continue;
                }

                if (currentLineShapes.Contains(dest))
                {
                    directIndices.Add(i);
                }
                else if (CanImproveDistanceViaLine(line, train, station.Id, dest, distanceMaps))
                {
                    transferIndices.Add(i);
                }
            }

            var orderedToBoard = directIndices.Concat(transferIndices).ToList();
            var boardedIndices = new HashSet<int>();

            foreach (int idx in orderedToBoard)
            {
                if (train.Passengers.Count >= train.Capacity) break;
                var dest = station.Passengers[idx];
                boardedIndices.Add(idx);

                if (dest == station.Shape)
                {
                    DeliveredCount++;
                    DeliveredEvent?.Invoke(station.Id, dest, DeliveredCount);
                }
                else
                {
                    train.Passengers.Add(dest);
                    PickupEvent?.Invoke(station.Id, train.Id, dest);
                }
                moved++;
            }

            // Remove boarded passengers from highest index down
            if (boardedIndices.Count > 0)
            {
                for (int i = station.Passengers.Count - 1; i >= 0; i--)
                {
                    if (boardedIndices.Contains(i))
                    {
                        station.Passengers.RemoveAt(i);
                    }
                }
            }
        }

        train.DwellTimer = moved > 0
            ? MathF.Min(1.6f, 0.40f + (moved * 0.16f))
            : 0.25f;
    }

    private HashSet<StationShape> GetReachableShapesOnLine(MetroLine line, TrainUnit train)
    {
        var shapes = new HashSet<StationShape>();
        for (int i = 0; i < line.StationIds.Count; i++)
        {
            var st = GetStation(line.StationIds[i]);
            if (st == null) continue;
            if (ShouldBypassStation(line, train, st)) continue;
            shapes.Add(st.Shape);
        }
        return shapes;
    }

    private Dictionary<int, List<(int NeighborId, int LineId)>> BuildNetworkAdjacency()
    {
        var adj = new Dictionary<int, List<(int, int)>>();
        for (int i = 0; i < Stations.Count; i++)
        {
            adj[Stations[i].Id] = new List<(int, int)>();
        }

        for (int l = 0; l < Lines.Count; l++)
        {
            var line = Lines[l];
            if (!line.Active) continue;
            int segs = line.SegmentCount;
            for (int s = 0; s < segs; s++)
            {
                var (u, v) = line.GetSegment(s);
                if (adj.TryGetValue(u, out var lu) && adj.TryGetValue(v, out var lv))
                {
                    lu.Add((v, line.Id));
                    lv.Add((u, line.Id));
                }
            }
        }

        return adj;
    }

    public Dictionary<int, int> ComputeDistancesToShape(StationShape targetShape)
    {
        var adj = BuildNetworkAdjacency();
        var dist = new Dictionary<int, int>();
        var queue = new Queue<int>();

        for (int i = 0; i < Stations.Count; i++)
        {
            if (Stations[i].Shape == targetShape)
            {
                dist[Stations[i].Id] = 0;
                queue.Enqueue(Stations[i].Id);
            }
        }

        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            int curDist = dist[cur];
            if (!adj.TryGetValue(cur, out var neighbors)) continue;
            for (int i = 0; i < neighbors.Count; i++)
            {
                int next = neighbors[i].NeighborId;
                if (!dist.ContainsKey(next))
                {
                    dist[next] = curDist + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return dist;
    }

    private Dictionary<StationShape, Dictionary<int, int>> BuildAllDistanceMaps()
    {
        var result = new Dictionary<StationShape, Dictionary<int, int>>();
        var shapes = Stations.Select(s => s.Shape).Distinct();
        foreach (var sh in shapes)
        {
            result[sh] = ComputeDistancesToShape(sh);
        }
        return result;
    }

    private bool HasStrictlyBetterOtherLine(
        int stationId,
        int currentLineId,
        StationShape targetShape,
        Dictionary<StationShape, Dictionary<int, int>> distanceMaps)
    {
        if (!distanceMaps.TryGetValue(targetShape, out var distMap)) return false;
        int hereDist = distMap.TryGetValue(stationId, out int d) ? d : int.MaxValue;

        for (int l = 0; l < Lines.Count; l++)
        {
            var other = Lines[l];
            if (other.Id == currentLineId || !other.Active) continue;
            if (!other.StationIds.Contains(stationId)) continue;

            for (int i = 0; i < other.StationIds.Count; i++)
            {
                int u = other.StationIds[i];
                if (u == stationId) continue;
                var st = GetStation(u);
                if (st != null && st.Shape == targetShape) return true;
                if (distMap.TryGetValue(u, out int ud) && ud < hereDist) return true;
            }
        }

        return false;
    }

    private bool CanImproveDistanceViaLine(
        MetroLine line,
        TrainUnit train,
        int stationId,
        StationShape targetShape,
        Dictionary<StationShape, Dictionary<int, int>> distanceMaps)
    {
        if (!distanceMaps.TryGetValue(targetShape, out var distMap)) return false;
        int hereDist = distMap.TryGetValue(stationId, out int d) ? d : int.MaxValue;
        if (hereDist == int.MaxValue) return false;

        int bestOnLine = int.MaxValue;
        for (int i = 0; i < line.StationIds.Count; i++)
        {
            int u = line.StationIds[i];
            if (u == stationId) continue;
            var st = GetStation(u);
            if (st == null || ShouldBypassStation(line, train, st)) continue;
            if (distMap.TryGetValue(u, out int ud) && ud < bestOnLine)
            {
                bestOnLine = ud;
            }
        }

        return bestOnLine < hereDist;
    }

    private void UpdateOvercrowding(float dt)
    {
        for (int i = 0; i < Stations.Count; i++)
        {
            var st = Stations[i];
            if (st.IsOvercrowded)
            {
                if (!Mode.AllowsOvercrowdGameOver())
                {
                    // Endless & Creative show a soft visual indicator without ending the game
                    st.OvercrowdTimer = MathF.Min(City.OvercrowdSeconds * 0.4f, st.OvercrowdTimer + (dt * 0.5f));
                    continue;
                }

                st.OvercrowdTimer += dt;
                float frac = st.GetOvercrowdFraction(City.OvercrowdSeconds);
                int step = (int)(frac * 4f); // 1=25%, 2=50%, 3=75%
                if (step > st.LastWarningStep && step <= 3)
                {
                    st.LastWarningStep = step;
                    OvercrowdWarningEvent?.Invoke(st, frac);
                }

                if (st.OvercrowdTimer >= City.OvercrowdSeconds)
                {
                    GameOver = true;
                    GameOverReason = $"La estación {st.Shape.ToSpanishName()} (#{st.Id}) se saturó durante {(int)City.OvercrowdSeconds} s.";
                    GameOverEvent?.Invoke(GameOverReason, DeliveredCount, WeekNumber);
                    return;
                }
            }
            else
            {
                st.OvercrowdTimer = MathF.Max(0f, st.OvercrowdTimer - (dt * 1.5f));
                if (st.OvercrowdTimer <= 0.1f) st.LastWarningStep = 0;
            }
        }
    }

    private bool HasUnreachableStationAcrossWater()
    {
        if (Stations.Count < 2) return false;
        var anchor = Stations[0].Position;
        for (int i = 1; i < Stations.Count; i++)
        {
            if (Geometry2D.CountWaterCrossings(anchor, Stations[i].Position, City.WaterRivers) > 0)
            {
                bool connected = Lines.Any(l => l.Active && l.StationIds.Contains(Stations[i].Id));
                if (!connected) return true;
            }
        }
        return false;
    }

    private void TriggerWeeklyUpgrade()
    {
        var pool = new List<WeeklyUpgradeType>
        {
            WeeklyUpgradeType.Carriage,
            WeeklyUpgradeType.Tunnels,
            WeeklyUpgradeType.Interchange
        };

        if (UnlockedLineCount < City.MaxLines)
        {
            pool.Add(WeeklyUpgradeType.NewLine);
        }

        if (City.HasShinkansen || WeekNumber >= 3)
        {
            pool.Add(WeeklyUpgradeType.ExpressTrain);
        }

        WeeklyUpgradeType optionA;
        if (AvailableTunnels == 0 && HasUnreachableStationAcrossWater())
        {
            optionA = WeeklyUpgradeType.Tunnels;
            pool.Remove(WeeklyUpgradeType.Tunnels);
        }
        else
        {
            int idxA = _rng.Next(pool.Count);
            optionA = pool[idxA];
            pool.RemoveAt(idxA);
        }

        WeeklyUpgradeType optionB = pool[_rng.Next(pool.Count)];

        PendingUpgrade = new WeeklyUpgradeOffer(
            WeekNumber: WeekNumber,
            BaseLocomotives: 1,
            OptionA: optionA,
            OptionB: optionB);
        WeeklyUpgradeReadyEvent?.Invoke(PendingUpgrade);
    }

    public bool ApplyWeeklyUpgrade(WeeklyUpgradeType choice)
    {
        if (PendingUpgrade == null) return false;

        // Always grant base locomotive(s)
        AvailableLocomotives += PendingUpgrade.BaseLocomotives;

        switch (choice)
        {
            case WeeklyUpgradeType.NewLine:
                UnlockNextLine();
                break;
            case WeeklyUpgradeType.Carriage:
                AvailableCarriages += 1;
                break;
            case WeeklyUpgradeType.Tunnels:
                AvailableTunnels += 2;
                break;
            case WeeklyUpgradeType.Interchange:
                AvailableInterchanges += 1;
                break;
            case WeeklyUpgradeType.ExpressTrain:
                AvailableExpressTrains += 1;
                break;
        }

        PendingUpgrade = null;
        return true;
    }

    private void UnlockNextLine()
    {
        for (int i = 0; i < Lines.Count; i++)
        {
            if (!Lines[i].Unlocked)
            {
                Lines[i].Unlocked = true;
                return;
            }
        }
    }

    public int ComputeTotalUsedTunnels()
    {
        int total = 0;
        for (int l = 0; l < Lines.Count; l++)
        {
            var line = Lines[l];
            if (!line.Active) continue;
            int segs = line.SegmentCount;
            for (int s = 0; s < segs; s++)
            {
                var (u, v) = line.GetSegment(s);
                var a = GetStation(u);
                var b = GetStation(v);
                if (a != null && b != null)
                {
                    total += Geometry2D.CountWaterCrossings(a.Position, b.Position, City.WaterRivers);
                }
            }
        }
        return total;
    }

    public bool ConnectStations(int lineId, int fromStationId, int toStationId)
    {
        LastError = string.Empty;
        var line = GetLine(lineId);
        if (line == null || !line.Unlocked)
        {
            LastError = "Línea no disponible.";
            return false;
        }
        if (fromStationId == toStationId)
        {
            LastError = "Selecciona dos estaciones distintas.";
            return false;
        }
        var from = GetStation(fromStationId);
        var to = GetStation(toStationId);
        if (from == null || to == null)
        {
            LastError = "Estación inválida.";
            return false;
        }
        if (line.ContainsSegment(fromStationId, toStationId))
        {
            return false;
        }

        var snapshot = CaptureSnapshot();
        int oldUsed = UsedTunnels;
        bool wasEmpty = line.StationIds.Count == 0;
        bool mutated = false;

        if (wasEmpty)
        {
            line.StationIds.Add(fromStationId);
            line.StationIds.Add(toStationId);
            line.IsLoop = false;
            mutated = true;
        }
        else
        {
            bool fromAtStart = line.StationIds[0] == fromStationId;
            bool fromAtEnd = line.StationIds[^1] == fromStationId;
            bool toAtStart = line.StationIds[0] == toStationId;
            bool toAtEnd = line.StationIds[^1] == toStationId;
            bool fromInLine = line.StationIds.Contains(fromStationId);
            bool toInLine = line.StationIds.Contains(toStationId);

            // Close into a loop when connecting opposite endpoints
            if (!line.IsLoop && line.StationIds.Count >= 3 &&
                ((fromAtStart && toAtEnd) || (fromAtEnd && toAtStart)))
            {
                line.IsLoop = true;
                mutated = true;
            }
            // Extend at end from -> to
            else if (fromAtEnd && !toInLine)
            {
                line.StationIds.Add(toStationId);
                mutated = true;
            }
            // Extend at start from -> to
            else if (fromAtStart && !toInLine)
            {
                line.StationIds.Insert(0, toStationId);
                AdjustTrainSegmentsAfterInsertAtStart(line);
                mutated = true;
            }
            // Extend at end in reverse to -> from
            else if (toAtEnd && !fromInLine)
            {
                line.StationIds.Add(fromStationId);
                mutated = true;
            }
            // Extend at start in reverse to -> from
            else if (toAtStart && !fromInLine)
            {
                line.StationIds.Insert(0, fromStationId);
                AdjustTrainSegmentsAfterInsertAtStart(line);
                mutated = true;
            }
            // Insert interior station adjacent to 'from'
            else if (fromInLine && !toInLine)
            {
                if (!Mode.AllowsLineModification())
                {
                    LastError = "Modo Extremo: no se pueden redirigir líneas existentes.";
                    return false;
                }
                int idx = line.StationIds.IndexOf(fromStationId);
                line.StationIds.Insert(Math.Min(idx + 1, line.StationIds.Count), toStationId);
                mutated = true;
            }
            else if (toInLine && !fromInLine)
            {
                if (!Mode.AllowsLineModification())
                {
                    LastError = "Modo Extremo: no se pueden redirigir líneas existentes.";
                    return false;
                }
                int idx = line.StationIds.IndexOf(toStationId);
                line.StationIds.Insert(Math.Min(idx + 1, line.StationIds.Count), fromStationId);
                mutated = true;
            }
        }

        if (!mutated)
        {
            LastError = "No se puede conectar ese par de estaciones en esta línea.";
            return false;
        }

        int newUsed = ComputeTotalUsedTunnels();
        int delta = newUsed - oldUsed;
        if (Mode != GameMode.Creative && delta > AvailableTunnels)
        {
            RestoreSnapshot(snapshot);
            LastError = $"Necesitas {delta} túnel(es) y solo tienes {AvailableTunnels}.";
            return false;
        }

        AvailableTunnels = Mode == GameMode.Creative
            ? Math.Max(0, AvailableTunnels - delta)
            : AvailableTunnels - delta;
        UsedTunnels = newUsed;

        // Auto-assign a locomotive if creating a brand new active line and one is available
        if (wasEmpty && line.Trains.Count == 0)
        {
            if (AvailableLocomotives > 0)
            {
                SpawnTrainOnLine(line, isShinkansen: false);
                AvailableLocomotives--;
            }
            else if (AvailableExpressTrains > 0)
            {
                SpawnTrainOnLine(line, isShinkansen: true);
                AvailableExpressTrains--;
            }
        }

        ClampTrainsToLine(line);
        PushUndoSnapshot(snapshot);
        return true;
    }

    public bool InsertStationOnSegment(int lineId, int segmentIndex, int stationId)
    {
        LastError = string.Empty;
        if (!Mode.AllowsLineModification())
        {
            LastError = "Modo Extremo: no se pueden modificar tramos existentes.";
            return false;
        }
        var line = GetLine(lineId);
        var st = GetStation(stationId);
        if (line == null || st == null || !line.Active) return false;
        if (line.StationIds.Contains(stationId)) return false;
        if (segmentIndex < 0 || segmentIndex >= line.SegmentCount) return false;

        var snapshot = CaptureSnapshot();
        int oldUsed = UsedTunnels;

        int insertAt = segmentIndex + 1;
        line.StationIds.Insert(Math.Clamp(insertAt, 1, line.StationIds.Count), stationId);

        int newUsed = ComputeTotalUsedTunnels();
        int delta = newUsed - oldUsed;
        if (Mode != GameMode.Creative && delta > AvailableTunnels)
        {
            RestoreSnapshot(snapshot);
            LastError = $"Necesitas {delta} túnel(es) y solo tienes {AvailableTunnels}.";
            return false;
        }

        AvailableTunnels = Mode == GameMode.Creative
            ? Math.Max(0, AvailableTunnels - delta)
            : AvailableTunnels - delta;
        UsedTunnels = newUsed;
        ClampTrainsToLine(line);
        PushUndoSnapshot(snapshot);
        return true;
    }

    public bool RemoveSegment(int lineId, int stationAId, int stationBId)
    {
        LastError = string.Empty;
        if (!Mode.AllowsLineModification())
        {
            LastError = "Modo Extremo: las líneas no se pueden borrar ni redirigir.";
            return false;
        }

        var line = GetLine(lineId);
        if (line == null || !line.Active) return false;

        int segIdx = line.FindSegmentIndex(stationAId, stationBId);
        if (segIdx < 0) return false;

        var snapshot = CaptureSnapshot();
        int oldUsed = UsedTunnels;

        if (line.IsLoop && line.StationIds.Count >= 3)
        {
            // Open the loop cleanly by rotating the list so the removed edge is the break
            int n = line.StationIds.Count;
            if (segIdx == n - 1)
            {
                line.IsLoop = false;
            }
            else
            {
                var rotated = new List<int>(n);
                for (int i = 0; i < n; i++)
                {
                    rotated.Add(line.StationIds[(segIdx + 1 + i) % n]);
                }
                line.StationIds.Clear();
                line.StationIds.AddRange(rotated);
                line.IsLoop = false;
            }
        }
        else if (line.StationIds.Count == 2)
        {
            ReclaimAllTrains(line);
            line.StationIds.Clear();
            line.IsLoop = false;
        }
        else if (segIdx == 0)
        {
            line.StationIds.RemoveAt(0);
            AdjustTrainSegmentsAfterRemoveAtStart(line);
        }
        else if (segIdx == line.StationIds.Count - 2)
        {
            line.StationIds.RemoveAt(line.StationIds.Count - 1);
        }
        else
        {
            // Interior segment cut: trim shorter tail to preserve a clean continuous polyline
            int leftLen = segIdx + 1;
            int rightLen = line.StationIds.Count - leftLen;
            if (leftLen >= rightLen)
            {
                line.StationIds.RemoveRange(segIdx + 1, rightLen);
            }
            else
            {
                line.StationIds.RemoveRange(0, leftLen);
            }
        }

        if (line.StationIds.Count < 2)
        {
            ReclaimAllTrains(line);
            line.StationIds.Clear();
            line.IsLoop = false;
        }

        int newUsed = ComputeTotalUsedTunnels();
        int refunded = oldUsed - newUsed;
        AvailableTunnels += Math.Max(0, refunded);
        UsedTunnels = newUsed;

        ClampTrainsToLine(line);
        PushUndoSnapshot(snapshot);
        return true;
    }

    public bool RemoveEndpoint(int lineId, int stationId)
    {
        LastError = string.Empty;
        if (!Mode.AllowsLineModification())
        {
            LastError = "Modo Extremo: las líneas no se pueden borrar ni redirigir.";
            return false;
        }
        var line = GetLine(lineId);
        if (line == null || line.StationIds.Count < 2) return false;

        if (!line.IsLoop && line.StationIds[0] == stationId)
        {
            return RemoveSegment(lineId, stationId, line.StationIds[1]);
        }
        if (!line.IsLoop && line.StationIds[^1] == stationId)
        {
            return RemoveSegment(lineId, line.StationIds[^2], stationId);
        }
        return false;
    }

    public bool ClearLine(int lineId)
    {
        LastError = string.Empty;
        if (!Mode.AllowsLineModification())
        {
            LastError = "Modo Extremo: las líneas no se pueden borrar.";
            return false;
        }
        var line = GetLine(lineId);
        if (line == null || line.StationIds.Count == 0) return false;

        var snapshot = CaptureSnapshot();
        int oldUsed = UsedTunnels;

        ReclaimAllTrains(line);
        line.StationIds.Clear();
        line.IsLoop = false;
        line.IsExpressLine = false;

        int newUsed = ComputeTotalUsedTunnels();
        int refunded = oldUsed - newUsed;
        AvailableTunnels += Math.Max(0, refunded);
        UsedTunnels = newUsed;

        PushUndoSnapshot(snapshot);
        return true;
    }

    public bool Undo()
    {
        LastError = string.Empty;
        if (!Mode.AllowsLineModification())
        {
            LastError = "Deshacer está deshabilitado en modo Extremo.";
            return false;
        }
        if (_undoStack.Count == 0) return false;

        var snap = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        RestoreSnapshot(snap);
        return true;
    }

    public bool AddLocomotiveToLine(int lineId, bool preferShinkansen = false)
    {
        LastError = string.Empty;
        var line = GetLine(lineId);
        if (line == null || !line.Active)
        {
            LastError = "Crea primero al menos un tramo en esa línea.";
            return false;
        }

        bool useShinkansen = preferShinkansen && AvailableExpressTrains > 0;
        if (!useShinkansen && AvailableLocomotives <= 0)
        {
            if (AvailableExpressTrains > 0)
            {
                useShinkansen = true;
            }
            else
            {
                LastError = "No hay locomotoras disponibles.";
                return false;
            }
        }

        if (useShinkansen) AvailableExpressTrains--;
        else AvailableLocomotives--;

        SpawnTrainOnLine(line, useShinkansen);
        return true;
    }

    public bool AddCarriageToTrain(int trainId)
    {
        LastError = string.Empty;
        if (AvailableCarriages <= 0)
        {
            LastError = "No hay vagones disponibles.";
            return false;
        }

        for (int l = 0; l < Lines.Count; l++)
        {
            var line = Lines[l];
            for (int t = 0; t < line.Trains.Count; t++)
            {
                var train = line.Trains[t];
                if (train.Id == trainId)
                {
                    if (train.Carriages >= MaxCarriagesPerTrain)
                    {
                        LastError = "Máximo de 3 vagones extra por tren.";
                        return false;
                    }
                    train.Carriages++;
                    AvailableCarriages--;
                    return true;
                }
            }
        }

        LastError = "Tren no encontrado.";
        return false;
    }

    public bool AddCarriageToLine(int lineId)
    {
        var line = GetLine(lineId);
        if (line == null || line.Trains.Count == 0)
        {
            LastError = "Asigna una locomotora a la línea primero.";
            return false;
        }
        var target = line.Trains.OrderBy(t => t.Carriages).First();
        return AddCarriageToTrain(target.Id);
    }

    public bool UpgradeStationToInterchange(int stationId)
    {
        LastError = string.Empty;
        var st = GetStation(stationId);
        if (st == null)
        {
            LastError = "Estación no encontrada.";
            return false;
        }
        if (st.HasInterchange)
        {
            LastError = "Esta estación ya es un Intercambiador.";
            return false;
        }
        if (AvailableInterchanges <= 0)
        {
            LastError = "No hay Intercambiadores disponibles.";
            return false;
        }
        st.HasInterchange = true;
        st.OvercrowdTimer = 0f;
        st.LastWarningStep = 0;
        AvailableInterchanges--;
        return true;
    }

    public bool ToggleStationExpressBypass(int stationId)
    {
        var st = GetStation(stationId);
        if (st == null) return false;
        st.ExpressBypass = !st.ExpressBypass;
        return true;
    }

    public bool ToggleLineExpress(int lineId)
    {
        var line = GetLine(lineId);
        if (line == null) return false;
        line.IsExpressLine = !line.IsExpressLine;
        return true;
    }

    public StationNode? AddCreativeStation(float x, float y, StationShape shape)
    {
        LastError = string.Empty;
        if (Mode != GameMode.Creative)
        {
            LastError = "Solo disponible en modo Creativo.";
            return null;
        }

        float cx = Math.Clamp(x, 60f, CityCatalog.WorldWidth - 60f);
        float cy = Math.Clamp(y, 60f, CityCatalog.WorldHeight - 60f);
        if (Geometry2D.IsPointInAnyWater(new Vec2f(cx, cy), City.WaterRivers, 10f))
        {
            LastError = "No se puede colocar una estación dentro del agua.";
            return null;
        }

        var node = new StationNode
        {
            Id = _nextStationId++,
            X = cx,
            Y = cy,
            Shape = shape,
            SpawnAnim = 0.01f
        };
        Stations.Add(node);
        StationSpawnEvent?.Invoke(node);
        return node;
    }

    public bool CycleCreativeStationShape(int stationId)
    {
        LastError = string.Empty;
        if (Mode != GameMode.Creative)
        {
            LastError = "Solo disponible en modo Creativo.";
            return false;
        }
        var st = GetStation(stationId);
        if (st == null) return false;
        st.Shape = (StationShape)(((int)st.Shape + 1) % 8);
        return true;
    }

    public void ForceSpawnPassengerForTesting(int stationId, StationShape destination)
    {
        var st = GetStation(stationId);
        if (st == null) return;
        st.Passengers.Add(destination);
        TotalPassengersSpawned++;
    }

    public StationNode ForceAddStationForTesting(float x, float y, StationShape shape)
    {
        var node = new StationNode
        {
            Id = _nextStationId++,
            X = x,
            Y = y,
            Shape = shape,
            SpawnAnim = 1f
        };
        Stations.Add(node);
        return node;
    }

    public void ForceGrantUpgradeForTesting(WeeklyUpgradeType type)
    {
        PendingUpgrade = new WeeklyUpgradeOffer(WeekNumber, 1, type, WeeklyUpgradeType.Tunnels);
    }

    private TrainUnit SpawnTrainOnLine(MetroLine line, bool isShinkansen)
    {
        int segCount = Math.Max(1, line.SegmentCount);
        int segIdx = line.Trains.Count % segCount;
        var train = new TrainUnit
        {
            Id = _nextTrainId++,
            LineId = line.Id,
            SegmentIndex = segIdx,
            SegmentT = 0.1f,
            Direction = 1,
            Carriages = 0,
            IsShinkansen = isShinkansen
        };
        line.Trains.Add(train);
        return train;
    }

    private void ReclaimTrain(MetroLine line, TrainUnit train)
    {
        line.Trains.Remove(train);
        if (train.IsShinkansen) AvailableExpressTrains++;
        else AvailableLocomotives++;
        AvailableCarriages += train.Carriages;
    }

    private void ReclaimAllTrains(MetroLine line)
    {
        for (int i = line.Trains.Count - 1; i >= 0; i--)
        {
            var train = line.Trains[i];
            if (train.Passengers.Count > 0 && line.StationIds.Count > 0)
            {
                var st = GetStation(line.StationIds[0]);
                if (st != null)
                {
                    st.Passengers.AddRange(train.Passengers);
                }
            }
            ReclaimTrain(line, train);
        }
    }

    private static void AdjustTrainSegmentsAfterInsertAtStart(MetroLine line)
    {
        for (int i = 0; i < line.Trains.Count; i++)
        {
            line.Trains[i].SegmentIndex++;
        }
    }

    private static void AdjustTrainSegmentsAfterRemoveAtStart(MetroLine line)
    {
        for (int i = 0; i < line.Trains.Count; i++)
        {
            line.Trains[i].SegmentIndex = Math.Max(0, line.Trains[i].SegmentIndex - 1);
        }
    }

    private static void ClampTrainsToLine(MetroLine line)
    {
        int segCount = line.SegmentCount;
        if (segCount <= 0) return;
        for (int i = 0; i < line.Trains.Count; i++)
        {
            line.Trains[i].SegmentIndex = Math.Clamp(line.Trains[i].SegmentIndex, 0, segCount - 1);
            line.Trains[i].SegmentT = Math.Clamp(line.Trains[i].SegmentT, 0f, 1f);
        }
    }

    private MetroTopologySnapshot CaptureSnapshot()
    {
        return new MetroTopologySnapshot
        {
            AvailableLocomotives = AvailableLocomotives,
            AvailableCarriages = AvailableCarriages,
            AvailableTunnels = AvailableTunnels,
            UsedTunnels = UsedTunnels,
            AvailableInterchanges = AvailableInterchanges,
            AvailableExpressTrains = AvailableExpressTrains,
            Lines = Lines.Select(l => new MetroLineSnapshot
            {
                Id = l.Id,
                Unlocked = l.Unlocked,
                IsLoop = l.IsLoop,
                IsExpressLine = l.IsExpressLine,
                StationIds = new List<int>(l.StationIds),
                Trains = l.Trains.Select(t => new TrainSnapshot
                {
                    Id = t.Id,
                    SegmentIndex = t.SegmentIndex,
                    SegmentT = t.SegmentT,
                    Direction = t.Direction,
                    Carriages = t.Carriages,
                    IsShinkansen = t.IsShinkansen,
                    DwellTimer = t.DwellTimer,
                    PendingRemoval = t.PendingRemoval,
                    LastStoppedStationId = t.LastStoppedStationId,
                    Passengers = new List<StationShape>(t.Passengers)
                }).ToList()
            }).ToList()
        };
    }

    private void PushUndoSnapshot(MetroTopologySnapshot snapshot)
    {
        if (!Mode.AllowsLineModification()) return;
        _undoStack.Add(snapshot);
        if (_undoStack.Count > MaxUndoDepth)
        {
            _undoStack.RemoveAt(0);
        }
    }

    private void RestoreSnapshot(MetroTopologySnapshot snap)
    {
        AvailableLocomotives = snap.AvailableLocomotives;
        AvailableCarriages = snap.AvailableCarriages;
        AvailableTunnels = snap.AvailableTunnels;
        UsedTunnels = snap.UsedTunnels;
        AvailableInterchanges = snap.AvailableInterchanges;
        AvailableExpressTrains = snap.AvailableExpressTrains;

        for (int i = 0; i < snap.Lines.Count && i < Lines.Count; i++)
        {
            var ls = snap.Lines[i];
            var line = Lines[i];
            line.Unlocked = ls.Unlocked;
            line.IsLoop = ls.IsLoop;
            line.IsExpressLine = ls.IsExpressLine;
            line.StationIds.Clear();
            line.StationIds.AddRange(ls.StationIds);
            line.Trains.Clear();
            foreach (var ts in ls.Trains)
            {
                var train = new TrainUnit
                {
                    Id = ts.Id,
                    LineId = line.Id,
                    SegmentIndex = ts.SegmentIndex,
                    SegmentT = ts.SegmentT,
                    Direction = ts.Direction,
                    Carriages = ts.Carriages,
                    IsShinkansen = ts.IsShinkansen,
                    DwellTimer = ts.DwellTimer,
                    PendingRemoval = ts.PendingRemoval,
                    LastStoppedStationId = ts.LastStoppedStationId
                };
                train.Passengers.AddRange(ts.Passengers);
                line.Trains.Add(train);
            }
        }
    }
}
