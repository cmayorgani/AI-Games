using System;
using System.Collections.Generic;
using System.Linq;

namespace RailDispatch.Simulation;

public sealed class RailSession
{
    public const double FixedMaxDt = 0.05;
    public const double SignalStopMargin = 20.0;
    public const double CollisionCarRadius = 21.0;
    public const double NearMissCarRadius = 56.0;
    public const double PunctualityGraceSeconds = 8.0;

    private readonly Dictionary<string, RailNode> _nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RailTrack> _tracks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RailSignal> _signals = new(StringComparer.Ordinal);
    private readonly List<GameEvent> _events = new();
    private readonly Random _rng;

    private int _nextTrainId = 1;
    private int _endlessWaveIndex;
    private double _nextEndlessSpawnTime = 2.0;
    private double _passengerSpawnTimer;
    private int _speedUpgradeLevel;
    private int _platformUpgradeLevel;
    private bool _bypassUnlocked;

    public NetworkDefinition Network { get; }
    public GameMode Mode { get; }
    public GameOutcome Outcome { get; private set; } = GameOutcome.Playing;
    public string OutcomeReason { get; private set; } = "";
    public bool IsPaused { get; set; }
    public bool EmergencyBrakeActive { get; private set; }

    public double ElapsedSeconds { get; private set; }
    public int Credits { get; private set; }
    public int Score { get; private set; }
    public int DeliveredCount { get; private set; }
    public int OnTimeCount { get; private set; }
    public int CollisionCount { get; private set; }
    public int NearMissCount { get; private set; }
    public double TotalDelaySeconds { get; private set; }
    public double SpeedMultiplier => 1.0 + (_speedUpgradeLevel * 0.20);
    public int SpeedUpgradeLevel => _speedUpgradeLevel;
    public int PlatformUpgradeLevel => _platformUpgradeLevel;
    public bool BypassUnlocked => _bypassUnlocked;

    public List<TrainEntity> Trains { get; } = new();
    public List<TimetableEntry> UpcomingTimetable => Network.Timetable
        .Where(e => !e.Spawned)
        .OrderBy(e => e.SpawnTime)
        .ToList();

    public IReadOnlyCollection<RailNode> Nodes => Network.Nodes;
    public IReadOnlyCollection<RailTrack> Tracks => Network.Tracks;
    public IReadOnlyCollection<RailSignal> Signals => Network.Signals;

    public int PunctualityPercent
    {
        get
        {
            if (DeliveredCount == 0) return 100;
            double onTimeRatio = (double)OnTimeCount / DeliveredCount;
            double avgDelay = TotalDelaySeconds / DeliveredCount;
            double penalty = Math.Min(35.0, avgDelay * 1.4);
            return (int)Math.Clamp(Math.Round((onTimeRatio * 100.0) - (penalty * (1.0 - onTimeRatio))), 0, 100);
        }
    }

    public int AutoSignalsInstalled => Network.Signals.Count(s => s.IsAutomatic);
    public int TotalSignals => Network.Signals.Count;

    public RailSession(string networkId, GameMode mode = GameMode.Campaign, int seed = 2026)
        : this(NetworkCatalog.GetById(networkId), mode, seed)
    {
    }

    public RailSession(NetworkDefinition definition, GameMode mode = GameMode.Campaign, int seed = 2026)
    {
        Network = definition.CloneForSession();
        Mode = mode;
        _rng = new Random(seed);
        Credits = Network.StartingCredits;

        foreach (var n in Network.Nodes) _nodes[n.Id] = n;
        foreach (var t in Network.Tracks) _tracks[t.Id] = t;
        foreach (var s in Network.Signals) _signals[s.Id] = s;

        _bypassUnlocked = string.IsNullOrEmpty(Network.UnlockableBypassTrackId) ||
                          (_tracks.TryGetValue(Network.UnlockableBypassTrackId, out var bt) && bt.IsUnlocked);

        if (Mode == GameMode.Endless)
        {
            // Keep initial wave clean from the network timetable, then generate continuously
            double maxSpawn = Network.Timetable.Count > 0 ? Network.Timetable.Max(e => e.SpawnTime) : 0;
            _nextEndlessSpawnTime = maxSpawn + 8.0;
        }

        UpdateAutomaticSignals();
    }

    public RailNode? GetNode(string id) => _nodes.TryGetValue(id, out var n) ? n : null;
    public RailTrack? GetTrack(string id) => _tracks.TryGetValue(id, out var t) ? t : null;
    public RailSignal? GetSignal(string id) => _signals.TryGetValue(id, out var s) ? s : null;

    public IReadOnlyList<GameEvent> DrainEvents()
    {
        if (_events.Count == 0) return Array.Empty<GameEvent>();
        var copy = _events.ToList();
        _events.Clear();
        return copy;
    }

    public bool ToggleJunction(string nodeId)
    {
        if (!_nodes.TryGetValue(nodeId, out var node)) return false;
        var unlockedIndices = GetUnlockedOutgoingIndices(node);
        if (unlockedIndices.Count <= 1) return false;

        int pos = unlockedIndices.IndexOf(node.ActiveBranchIndex);
        int nextPos = pos < 0 ? 0 : (pos + 1) % unlockedIndices.Count;
        node.ActiveBranchIndex = unlockedIndices[nextPos];

        string targetLabel = GetTrack(node.OutgoingTrackIds[node.ActiveBranchIndex])?.Label ?? "Ramal";
        _events.Add(new GameEvent(GameEventKind.SwitchToggled, $"{node.Name}: aguja hacia {targetLabel}.", node.Pos.X, node.Pos.Y));
        UpdateAutomaticSignals();
        return true;
    }

    public bool SetJunctionBranch(string nodeId, int branchIndex)
    {
        if (!_nodes.TryGetValue(nodeId, out var node)) return false;
        if (branchIndex < 0 || branchIndex >= node.OutgoingTrackIds.Count) return false;
        var tr = GetTrack(node.OutgoingTrackIds[branchIndex]);
        if (tr == null || !tr.IsUnlocked) return false;

        node.ActiveBranchIndex = branchIndex;
        _events.Add(new GameEvent(GameEventKind.SwitchToggled, $"{node.Name}: aguja hacia {tr.Label}.", node.Pos.X, node.Pos.Y));
        UpdateAutomaticSignals();
        return true;
    }

    public bool ToggleSignal(string signalId)
    {
        if (!_signals.TryGetValue(signalId, out var sig)) return false;

        if (sig.IsAutomatic)
        {
            // Toggle temporary manual red hold vs pure ABS
            sig.ManualHoldRed = !sig.ManualHoldRed;
            sig.Aspect = sig.ManualHoldRed ? SignalAspect.Red : EvaluateAutomaticAspect(sig);
            string st = sig.ManualHoldRed ? "RETENCIÓN ROJA" : "ABS AUTOMÁTICO";
            _events.Add(new GameEvent(GameEventKind.SignalToggled, $"Señal {sig.Id}: {st}.", sig.Pos.X, sig.Pos.Y));
            return true;
        }

        sig.Aspect = sig.Aspect switch
        {
            SignalAspect.Green => SignalAspect.Yellow,
            SignalAspect.Yellow => SignalAspect.Red,
            _ => SignalAspect.Green
        };

        string label = sig.Aspect switch
        {
            SignalAspect.Green => "VERDE (Vía libre)",
            SignalAspect.Yellow => "AMARILLO (Precaución)",
            _ => "ROJO (Alto)"
        };
        _events.Add(new GameEvent(GameEventKind.SignalToggled, $"Señal {sig.Id}: {label}.", sig.Pos.X, sig.Pos.Y));
        return true;
    }

    public void SetEmergencyBrake(bool active)
    {
        if (EmergencyBrakeActive == active) return;
        EmergencyBrakeActive = active;
        if (active)
        {
            foreach (var tr in Trains)
            {
                if (tr.State is TrainState.Running or TrainState.StoppedAtSignal)
                {
                    tr.Speed = 0.0;
                    tr.TargetSpeed = 0.0;
                    tr.Braking = true;
                    tr.State = TrainState.EmergencyStopped;
                }
            }
            _events.Add(new GameEvent(GameEventKind.EmergencyBrake, "¡FRENO DE EMERGENCIA ACTIVADO! Todos los trenes detenidos."));
        }
        else
        {
            foreach (var tr in Trains)
            {
                if (tr.State == TrainState.EmergencyStopped)
                {
                    tr.State = TrainState.Running;
                }
            }
            _events.Add(new GameEvent(GameEventKind.Click, "Freno de emergencia liberado. Reanudando circulación."));
        }
    }

    public void ToggleEmergencyBrake() => SetEmergencyBrake(!EmergencyBrakeActive);

    public List<UpgradeOffer> GetAvailableUpgrades()
    {
        var list = new List<UpgradeOffer>();

        bool hasLockedBypass = !string.IsNullOrEmpty(Network.UnlockableBypassTrackId) &&
                               _tracks.TryGetValue(Network.UnlockableBypassTrackId, out var bt) &&
                               !bt.IsUnlocked;
        string bypassName = !string.IsNullOrEmpty(Network.UnlockableBypassTrackId) &&
                            _tracks.TryGetValue(Network.UnlockableBypassTrackId, out var bn)
            ? bn.Label
            : "Bypass";
        list.Add(new UpgradeOffer(
            UpgradeKind.BypassTrack,
            $"Abrir {bypassName}",
            "Bypass",
            Network.BypassCost,
            hasLockedBypass,
            _bypassUnlocked,
            Network.UnlockableBypassTrackId,
            "Habilita vía adicional rápida de adelantamiento."));

        var nextManualSig = Network.Signals.FirstOrDefault(s => !s.IsAutomatic);
        list.Add(new UpgradeOffer(
            UpgradeKind.AutoSignal,
            nextManualSig != null ? $"Señal ABS ({nextManualSig.Id})" : "Todas con ABS",
            "ABS",
            Network.AutoSignalCost,
            nextManualSig != null,
            nextManualSig == null,
            nextManualSig?.Id,
            "Convierte un semáforo a Bloqueo Automático."));

        bool canSpeed = _speedUpgradeLevel < 2;
        int speedCost = Network.SpeedUpgradeCost + (_speedUpgradeLevel * 120);
        list.Add(new UpgradeOffer(
            UpgradeKind.SpeedModernization,
            $"Vía +{(_speedUpgradeLevel + 1) * 20}% vel.",
            "+20% Vel",
            speedCost,
            canSpeed,
            !canSpeed,
            null,
            "Moderniza catenaria y señalización (+20% límite de velocidad)."));

        bool canPlat = _platformUpgradeLevel < 2;
        int platCost = Network.PlatformUpgradeCost + (_platformUpgradeLevel * 90);
        list.Add(new UpgradeOffer(
            UpgradeKind.PlatformCapacity,
            $"Andenes +1 ({_platformUpgradeLevel}/2)",
            "Andenes",
            platCost,
            canPlat,
            !canPlat,
            null,
            "Aumenta capacidad de estaciones y reduce tiempo de parada 25%."));

        return list;
    }

    public bool PurchaseUpgrade(UpgradeKind kind, string? targetId = null)
    {
        if (Outcome != GameOutcome.Playing) return false;

        switch (kind)
        {
            case UpgradeKind.BypassTrack:
            {
                string? id = targetId ?? Network.UnlockableBypassTrackId;
                if (string.IsNullOrEmpty(id) || !_tracks.TryGetValue(id, out var track) || track.IsUnlocked)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, "No hay vía bypass disponible para desbloquear."));
                    return false;
                }
                if (Credits < Network.BypassCost)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, $"Créditos insuficientes: necesitas ${Network.BypassCost}."));
                    return false;
                }
                Credits -= Network.BypassCost;
                track.IsUnlocked = true;
                _bypassUnlocked = true;
                _events.Add(new GameEvent(GameEventKind.UpgradePurchased, $"¡Mejora completada! Vía '{track.Label}' abierta."));
                UpdateAutomaticSignals();
                return true;
            }
            case UpgradeKind.AutoSignal:
            {
                var sig = !string.IsNullOrEmpty(targetId)
                    ? GetSignal(targetId)
                    : Network.Signals.FirstOrDefault(s => !s.IsAutomatic);
                if (sig == null || sig.IsAutomatic)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, "Todas las señales ya cuentan con ABS."));
                    return false;
                }
                if (Credits < Network.AutoSignalCost)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, $"Créditos insuficientes: necesitas ${Network.AutoSignalCost}."));
                    return false;
                }
                Credits -= Network.AutoSignalCost;
                sig.IsAutomatic = true;
                sig.ManualHoldRed = false;
                sig.Aspect = EvaluateAutomaticAspect(sig);
                _events.Add(new GameEvent(GameEventKind.UpgradePurchased, $"ABS instalado en {sig.Id}.", sig.Pos.X, sig.Pos.Y));
                return true;
            }
            case UpgradeKind.SpeedModernization:
            {
                if (_speedUpgradeLevel >= 2)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, "Velocidad modernizada al máximo."));
                    return false;
                }
                int cost = Network.SpeedUpgradeCost + (_speedUpgradeLevel * 120);
                if (Credits < cost)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, $"Créditos insuficientes: necesitas ${cost}."));
                    return false;
                }
                Credits -= cost;
                _speedUpgradeLevel++;
                _events.Add(new GameEvent(GameEventKind.UpgradePurchased, $"Modernización ferroviaria: +{(_speedUpgradeLevel * 20)}% velocidad en toda la red."));
                return true;
            }
            case UpgradeKind.PlatformCapacity:
            {
                if (_platformUpgradeLevel >= 2)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, "Andenes ampliados al máximo."));
                    return false;
                }
                int cost = Network.PlatformUpgradeCost + (_platformUpgradeLevel * 90);
                if (Credits < cost)
                {
                    _events.Add(new GameEvent(GameEventKind.ErrorAlert, $"Créditos insuficientes: necesitas ${cost}."));
                    return false;
                }
                Credits -= cost;
                _platformUpgradeLevel++;
                foreach (var n in Network.Nodes.Where(n => n.Kind == NodeKind.Station))
                {
                    n.Platforms += 1;
                    n.MaxPassengers += 3;
                    n.DefaultDwellSeconds = Math.Max(1.8, n.DefaultDwellSeconds * 0.78);
                }
                _events.Add(new GameEvent(GameEventKind.UpgradePurchased, "Andenes ampliados: mayor capacidad y embarque 25% más rápido."));
                return true;
            }
            default:
                return false;
        }
    }

    public void Update(double dt)
    {
        if (IsPaused || Outcome != GameOutcome.Playing || dt <= 0) return;

        double remaining = dt;
        while (remaining > 1e-6 && Outcome == GameOutcome.Playing)
        {
            double step = Math.Min(FixedMaxDt, remaining);
            StepInternal(step);
            remaining -= step;
        }
    }

    private void StepInternal(double dt)
    {
        ElapsedSeconds += dt;

        // Ambient passenger arrivals at stations
        _passengerSpawnTimer += dt;
        if (_passengerSpawnTimer >= 5.5)
        {
            _passengerSpawnTimer = 0.0;
            foreach (var n in Network.Nodes.Where(n => n.Kind == NodeKind.Station))
            {
                if (n.WaitingPassengers < n.MaxPassengers && _rng.NextDouble() < 0.45)
                {
                    n.WaitingPassengers++;
                }
            }
        }

        // Timetable spawns
        foreach (var entry in Network.Timetable)
        {
            if (!entry.Spawned && ElapsedSeconds >= entry.SpawnTime)
            {
                TrySpawnTrain(entry);
            }
        }

        // Endless wave scheduling
        if (Mode == GameMode.Endless && ElapsedSeconds >= _nextEndlessSpawnTime)
        {
            ScheduleNextEndlessTrain();
        }

        // Update ABS signals before moving trains
        UpdateAutomaticSignals();

        // Update active trains
        for (int i = Trains.Count - 1; i >= 0; i--)
        {
            var train = Trains[i];
            if (train.NearMissCooldown > 0) train.NearMissCooldown = Math.Max(0, train.NearMissCooldown - dt);

            if (train.State == TrainState.Collided)
            {
                train.CollidedAge += dt;
                if (train.CollidedAge >= 4.0)
                {
                    Trains.RemoveAt(i);
                }
                continue;
            }

            if (train.State == TrainState.Delivered)
            {
                Trains.RemoveAt(i);
                continue;
            }

            if (train.State == TrainState.EmergencyStopped)
            {
                train.Speed = 0;
                train.Braking = true;
                continue;
            }

            if (train.State == TrainState.DwellingAtStation)
            {
                train.Speed = 0;
                train.DwellRemaining -= dt;
                if (train.DwellRemaining <= 0)
                {
                    if (train.DwellingStationId != null && _nodes.TryGetValue(train.DwellingStationId, out var st))
                    {
                        st.OccupiedBerths = Math.Max(0, st.OccupiedBerths - 1);
                        int boarded = Math.Min(st.WaitingPassengers, 3);
                        st.WaitingPassengers = Math.Max(0, st.WaitingPassengers - boarded);
                        if (boarded > 0)
                        {
                            Credits += boarded * 12;
                            Score += boarded * 15;
                        }
                        train.CompletedStops.Add(st.Id);
                        _events.Add(new GameEvent(GameEventKind.TrainDeparted, $"{train.Callsign} parte de {st.Name}.", st.Pos.X, st.Pos.Y));
                    }
                    train.DwellingStationId = null;
                    train.State = TrainState.Running;
                }
                continue;
            }

            UpdateRunningTrain(train, dt);
        }

        // Evaluate collisions and near-misses
        CheckCollisionsAndNearMisses();

        // Update ABS again after movement
        UpdateAutomaticSignals();

        // Check victory / defeat conditions
        if (Outcome == GameOutcome.Playing)
        {
            if (CollisionCount >= Network.MaxCollisions)
            {
                Outcome = GameOutcome.Defeat;
                OutcomeReason = $"Se alcanzó el límite máximo de {Network.MaxCollisions} colisiones en {Network.Name}.";
            }
            else if (Mode == GameMode.Campaign && DeliveredCount >= Network.TargetDeliveries)
            {
                Outcome = GameOutcome.Victory;
                int bonus = PunctualityPercent * 5;
                Score += bonus;
                OutcomeReason = $"¡Red completada! {DeliveredCount} trenes despachados con {PunctualityPercent}% de puntualidad (+{bonus} pts bono).";
            }
        }
    }

    private void UpdateRunningTrain(TrainEntity train, double dt)
    {
        if (!_tracks.TryGetValue(train.CurrentTrackId, out var track)) return;
        var spec = train.Spec;

        double maxAllowedSpeed = Math.Min(spec.MaxSpeed * SpeedMultiplier, track.SpeedLimit * SpeedMultiplier);
        double distToEnd = Math.Max(0, track.TotalLength - train.DistanceOnTrack);
        var toNode = GetNode(track.ToNodeId);

        // Determine controlling signal at end of current track
        RailSignal? aheadSignal = FindControllingSignal(track);
        train.WaitingAtSignalId = null;

        bool mustStopAtSignal = aheadSignal != null && aheadSignal.Aspect == SignalAspect.Red;
        bool cautionSignal = aheadSignal != null && aheadSignal.Aspect == SignalAspect.Yellow;
        bool mustStopAtStation = toNode != null &&
                                 toNode.Kind == NodeKind.Station &&
                                 ShouldStopAtStation(train, toNode) &&
                                 !train.CompletedStops.Contains(toNode.Id);

        double desiredSpeed = maxAllowedSpeed;
        if (cautionSignal)
        {
            desiredSpeed = Math.Min(desiredSpeed, maxAllowedSpeed * 0.52);
        }

        // Check gentle braking distance toward red signal or station stop
        if (mustStopAtSignal)
        {
            double stopDist = Math.Max(0, distToEnd - SignalStopMargin);
            double maxSafeV = Math.Sqrt(Math.Max(0.0, 2.0 * spec.Braking * stopDist));
            desiredSpeed = Math.Min(desiredSpeed, maxSafeV);
            if (stopDist <= 1.5)
            {
                desiredSpeed = 0;
                train.Speed = 0;
                train.State = TrainState.StoppedAtSignal;
                train.WaitingAtSignalId = aheadSignal!.Id;
            }
        }
        else if (mustStopAtStation)
        {
            double maxSafeV = Math.Sqrt(Math.Max(0.0, 2.0 * spec.Braking * distToEnd));
            desiredSpeed = Math.Min(desiredSpeed, Math.Max(14.0, maxSafeV));
        }

        // Also enforce cautious speed on bridges if freight
        if (track.IsBridge && train.Type == TrainType.Freight)
        {
            desiredSpeed = Math.Min(desiredSpeed, track.SpeedLimit * 0.85 * SpeedMultiplier);
        }

        train.TargetSpeed = desiredSpeed;

        if (train.Speed < desiredSpeed)
        {
            train.Speed = Math.Min(desiredSpeed, train.Speed + spec.Acceleration * dt);
            train.Braking = false;
        }
        else if (train.Speed > desiredSpeed)
        {
            train.Speed = Math.Max(desiredSpeed, train.Speed - spec.Braking * dt);
            train.Braking = true;
        }
        else
        {
            train.Braking = false;
        }

        if (train.Speed > 0.2 && train.State == TrainState.StoppedAtSignal)
        {
            train.State = TrainState.Running;
        }

        double deltaDist = train.Speed * dt;
        train.DistanceOnTrack += deltaDist;
        train.DistanceTraveled += deltaDist;

        // Clamp against red signal line
        if (mustStopAtSignal && train.DistanceOnTrack >= track.TotalLength - SignalStopMargin)
        {
            double excess = train.DistanceOnTrack - (track.TotalLength - SignalStopMargin);
            train.DistanceOnTrack = Math.Max(0, track.TotalLength - SignalStopMargin);
            train.DistanceTraveled -= excess;
            train.Speed = 0;
            train.Braking = true;
            train.State = TrainState.StoppedAtSignal;
            train.WaitingAtSignalId = aheadSignal!.Id;
        }

        // Reached end of track?
        if (train.DistanceOnTrack >= track.TotalLength)
        {
            double overflow = train.DistanceOnTrack - track.TotalLength;
            HandleNodeArrival(train, toNode, overflow);
        }

        // Sample updated pose & record breadcrumb
        if (_tracks.TryGetValue(train.CurrentTrackId, out var curTrack))
        {
            var (pos, tan) = curTrack.SampleAtDistance(train.DistanceOnTrack);
            train.RecordHead(pos, tan);
        }
    }

    private void HandleNodeArrival(TrainEntity train, RailNode? node, double overflow)
    {
        if (node == null)
        {
            DeliverTrain(train);
            return;
        }

        if (node.Kind == NodeKind.Station && ShouldStopAtStation(train, node) && !train.CompletedStops.Contains(node.Id))
        {
            train.DistanceOnTrack = GetTrack(train.CurrentTrackId)?.TotalLength ?? train.DistanceOnTrack;
            train.Speed = 0;
            train.Braking = true;
            train.State = TrainState.DwellingAtStation;
            train.DwellingStationId = node.Id;
            double dwellFactor = train.Type == TrainType.Express ? 0.8 : 1.0;
            train.DwellRemaining = Math.Max(1.8, node.DefaultDwellSeconds * dwellFactor);
            node.OccupiedBerths++;
            _events.Add(new GameEvent(GameEventKind.StationArrival, $"{train.Callsign} en andén de {node.Name}.", node.Pos.X, node.Pos.Y));
            return;
        }

        if (node.IsExitPortal || node.OutgoingTrackIds.Count == 0)
        {
            DeliverTrain(train);
            return;
        }

        var nextTrack = ChooseNextTrack(train, node);
        if (nextTrack == null)
        {
            DeliverTrain(train);
            return;
        }

        train.CurrentTrackId = nextTrack.Id;
        train.DistanceOnTrack = Math.Clamp(overflow, 0, nextTrack.TotalLength * 0.5);
    }

    private bool ShouldStopAtStation(TrainEntity train, RailNode station)
    {
        if (train.RouteStops.Contains(station.Id)) return true;
        if (train.Spec.SkipsSmallStops) return false;
        return false;
    }

    private RailTrack? ChooseNextTrack(TrainEntity train, RailNode node)
    {
        var unlocked = GetUnlockedOutgoingIndices(node);
        if (unlocked.Count == 0) return null;

        // Junctions strictly follow the player-controlled active branch switch!
        if (node.Kind == NodeKind.Junction)
        {
            int idx = unlocked.Contains(node.ActiveBranchIndex) ? node.ActiveBranchIndex : unlocked[0];
            return GetTrack(node.OutgoingTrackIds[idx]);
        }

        // Stations/Portals with multiple unlocked exits auto-route toward target exit portal if reachable
        if (unlocked.Count > 1)
        {
            foreach (int i in unlocked)
            {
                var candidate = GetTrack(node.OutgoingTrackIds[i]);
                if (candidate != null && CanReachNode(candidate.ToNodeId, train.ExitPortalId))
                {
                    return candidate;
                }
            }
        }

        int fallback = unlocked.Contains(node.ActiveBranchIndex) ? node.ActiveBranchIndex : unlocked[0];
        return GetTrack(node.OutgoingTrackIds[fallback]);
    }

    public bool CanReachNode(string startNodeId, string targetNodeId)
    {
        if (startNodeId == targetNodeId) return true;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        queue.Enqueue(startNodeId);
        visited.Add(startNodeId);

        while (queue.Count > 0)
        {
            string cur = queue.Dequeue();
            if (!_nodes.TryGetValue(cur, out var node)) continue;
            foreach (string tid in node.OutgoingTrackIds)
            {
                if (!_tracks.TryGetValue(tid, out var tr) || !tr.IsUnlocked) continue;
                if (tr.ToNodeId == targetNodeId) return true;
                if (visited.Add(tr.ToNodeId))
                {
                    queue.Enqueue(tr.ToNodeId);
                }
            }
        }
        return false;
    }

    private RailSignal? FindControllingSignal(RailTrack currentTrack)
    {
        // Prefer an explicit approach signal on this track
        var direct = Network.Signals.FirstOrDefault(s => s.ApproachTrackId == currentTrack.Id);
        if (direct != null) return direct;

        return Network.Signals.FirstOrDefault(s =>
            string.IsNullOrEmpty(s.ApproachTrackId) &&
            s.NodeId == currentTrack.ToNodeId);
    }

    private void UpdateAutomaticSignals()
    {
        foreach (var sig in Network.Signals)
        {
            if (!sig.IsAutomatic) continue;
            sig.Aspect = sig.ManualHoldRed ? SignalAspect.Red : EvaluateAutomaticAspect(sig);
        }
    }

    private SignalAspect EvaluateAutomaticAspect(RailSignal sig)
    {
        string protectedId = sig.ProtectedTrackId;
        if (_nodes.TryGetValue(sig.NodeId, out var sigNode) &&
            sigNode.Kind == NodeKind.Junction &&
            sigNode.OutgoingTrackIds.Count > 1)
        {
            int activeIdx = Math.Clamp(sigNode.ActiveBranchIndex, 0, sigNode.OutgoingTrackIds.Count - 1);
            string activeOut = sigNode.OutgoingTrackIds[activeIdx];
            if (_tracks.TryGetValue(activeOut, out var activeTr) && activeTr.IsUnlocked)
            {
                protectedId = activeOut;
            }
        }

        if (IsTrackOccupied(protectedId))
        {
            return SignalAspect.Red;
        }

        // Look ahead one block along active branch
        if (_tracks.TryGetValue(protectedId, out var protTrack) &&
            _nodes.TryGetValue(protTrack.ToNodeId, out var nextNode) &&
            nextNode.OutgoingTrackIds.Count > 0)
        {
            int idx = Math.Clamp(nextNode.ActiveBranchIndex, 0, nextNode.OutgoingTrackIds.Count - 1);
            string downstreamId = nextNode.OutgoingTrackIds[idx];
            if (IsTrackOccupied(downstreamId))
            {
                return SignalAspect.Yellow;
            }
        }

        return SignalAspect.Green;
    }

    public bool IsTrackOccupied(string trackId)
    {
        foreach (var tr in Trains)
        {
            if (tr.State is TrainState.Delivered or TrainState.Collided) continue;
            if (tr.CurrentTrackId == trackId) return true;
        }
        return false;
    }

    private void DeliverTrain(TrainEntity train)
    {
        train.State = TrainState.Delivered;
        train.ActualArrivalTime = ElapsedSeconds;
        DeliveredCount++;

        var spec = train.Spec;
        double lateBy = Math.Max(0, ElapsedSeconds - train.ScheduledArrivalTime);
        train.DelaySeconds = lateBy;

        bool onTime = lateBy <= PunctualityGraceSeconds;
        int payout = spec.BasePayout + train.RewardBonus;

        if (onTime)
        {
            OnTimeCount++;
            payout += spec.ExpressBonus;
            Score += 120 + spec.ExpressBonus;
            Credits += payout;
            _events.Add(new GameEvent(
                GameEventKind.TrainDelivered,
                $"¡{train.Callsign} entregado A TIEMPO! +${payout}",
                train.HeadPos.X,
                train.HeadPos.Y));
        }
        else
        {
            TotalDelaySeconds += lateBy;
            int penalty = Math.Min(spec.BasePayout / 2, (int)Math.Round(lateBy * spec.LatePenaltyPerSec));
            payout = Math.Max(40, payout - penalty);
            Credits += payout;
            Score += Math.Max(20, 90 - penalty / 2);
            _events.Add(new GameEvent(
                GameEventKind.LatePenalty,
                $"{train.Callsign} entregado con +{lateBy:0}s de retraso. +${payout}",
                train.HeadPos.X,
                train.HeadPos.Y));
        }
    }

    private void CheckCollisionsAndNearMisses()
    {
        var active = Trains.Where(t => t.State is TrainState.Running or TrainState.StoppedAtSignal or TrainState.DwellingAtStation or TrainState.EmergencyStopped).ToList();
        if (active.Count < 2) return;

        var posesByTrain = active.ToDictionary(t => t.Id, t => t.GetCarPoses());

        for (int i = 0; i < active.Count; i++)
        {
            var a = active[i];
            if (a.State == TrainState.Collided) continue;
            var posesA = posesByTrain[a.Id];

            for (int j = i + 1; j < active.Count; j++)
            {
                var b = active[j];
                if (b.State == TrainState.Collided) continue;

                // Same track longitudinal fast check
                bool collided = false;
                bool nearMiss = false;
                double minDist = double.MaxValue;

                var posesB = posesByTrain[b.Id];
                foreach (var ca in posesA)
                {
                    if (!IsInsidePlayableMargin(ca.Center)) continue;
                    foreach (var cb in posesB)
                    {
                        if (!IsInsidePlayableMargin(cb.Center)) continue;
                        double d = ca.Center.DistanceTo(cb.Center);
                        if (d < minDist) minDist = d;
                    }
                }

                if (minDist <= CollisionCarRadius)
                {
                    collided = true;
                }
                else if (minDist <= NearMissCarRadius)
                {
                    nearMiss = true;
                }

                if (collided)
                {
                    HandleCollision(a, b);
                    break;
                }
                else if (nearMiss && a.NearMissCooldown <= 0 && b.NearMissCooldown <= 0)
                {
                    NearMissCount++;
                    a.NearMissCooldown = 3.5;
                    b.NearMissCooldown = 3.5;
                    Vec2 mid = Vec2.Lerp(a.HeadPos, b.HeadPos, 0.5);
                    _events.Add(new GameEvent(
                        GameEventKind.NearMissWarning,
                        $"¡PELIGRO! Proximidad crítica entre {a.Callsign} y {b.Callsign}.",
                        mid.X,
                        mid.Y));
                }
            }
        }
    }

    private bool IsInsidePlayableMargin(Vec2 pos) =>
        pos.X >= 36.0 && pos.X <= Network.WorldWidth - 36.0 &&
        pos.Y >= 24.0 && pos.Y <= Network.WorldHeight - 24.0;

    private void HandleCollision(TrainEntity a, TrainEntity b)
    {
        a.State = TrainState.Collided;
        b.State = TrainState.Collided;
        a.Speed = 0;
        b.Speed = 0;
        CollisionCount++;
        int fine = 150;
        Credits = Math.Max(0, Credits - fine);
        Score = Math.Max(0, Score - 220);

        Vec2 mid = Vec2.Lerp(a.HeadPos, b.HeadPos, 0.5);
        _events.Add(new GameEvent(
            GameEventKind.Collision,
            $"¡COLISIÓN! {a.Callsign} y {b.Callsign} chocaron (-${fine}). ({CollisionCount}/{Network.MaxCollisions})",
            mid.X,
            mid.Y));
    }

    public TrainEntity? TrySpawnTrain(TimetableEntry entry)
    {
        entry.Spawned = true;
        if (!_nodes.TryGetValue(entry.EntryPortalId, out var portal)) return null;

        var unlocked = GetUnlockedOutgoingIndices(portal);
        if (unlocked.Count == 0) return null;

        // Choose entry branch reaching exit portal if multiple
        int pickIdx = unlocked[0];
        foreach (int idx in unlocked)
        {
            var candidate = GetTrack(portal.OutgoingTrackIds[idx]);
            if (candidate != null && CanReachNode(candidate.ToNodeId, entry.ExitPortalId))
            {
                pickIdx = idx;
                break;
            }
        }

        var track = GetTrack(portal.OutgoingTrackIds[pickIdx]);
        if (track == null) return null;

        var spec = TrainSpec.Catalog[entry.Type];
        var (startPos, startTan) = track.SampleAtDistance(2.0);

        var train = new TrainEntity
        {
            Id = _nextTrainId++,
            Callsign = entry.Callsign,
            Type = entry.Type,
            CurrentTrackId = track.Id,
            DistanceOnTrack = 2.0,
            Speed = spec.MaxSpeed * 0.42,
            TargetSpeed = spec.MaxSpeed * 0.8,
            RouteStops = entry.StopStationIds.ToList(),
            ExitPortalId = entry.ExitPortalId,
            SpawnTime = ElapsedSeconds,
            ScheduledArrivalTime = entry.TargetArrivalTime > ElapsedSeconds ? entry.TargetArrivalTime : ElapsedSeconds + 38.0,
            RewardBonus = entry.RewardBonus,
            CarsCount = spec.CarsCount,
            TotalLength = spec.TotalLength,
            HeadPos = startPos,
            HeadDir = startTan
        };

        // Seed trail backward behind entry portal so all trailing cars line up smoothly
        double seedStep = 8.0;
        for (int k = (int)Math.Ceiling((spec.TotalLength + 40.0) / seedStep); k >= 0; k--)
        {
            double back = k * seedStep;
            Vec2 bp = startPos - startTan * back;
            train.Trail.Add(new BreadcrumbPoint(bp, startTan, -back));
        }
        train.DistanceTraveled = 0;

        Trains.Add(train);
        _events.Add(new GameEvent(GameEventKind.TrainSpawned, $"Ingresando {train.Callsign} ({spec.DisplayName}) por {portal.Name}.", startPos.X, startPos.Y));
        return train;
    }

    private void ScheduleNextEndlessTrain()
    {
        var entries = Network.Nodes.Where(n => n.IsEntryPortal && n.OutgoingTrackIds.Count > 0).ToList();
        var exits = Network.Nodes.Where(n => n.IsExitPortal).ToList();
        var stations = Network.Nodes.Where(n => n.Kind == NodeKind.Station).ToList();
        if (entries.Count == 0 || exits.Count == 0) return;

        var entryNode = entries[_rng.Next(entries.Count)];
        var reachableExits = exits.Where(ex => CanReachNode(entryNode.Id, ex.Id)).ToList();
        var exitNode = reachableExits.Count > 0 ? reachableExits[_rng.Next(reachableExits.Count)] : exits[0];

        var roll = _rng.NextDouble();
        TrainType type = roll < 0.42 ? TrainType.Commuter : (roll < 0.72 ? TrainType.Freight : TrainType.Express);
        var spec = TrainSpec.Catalog[type];

        var stops = new List<string>();
        if (type == TrainType.Commuter && stations.Count > 0)
        {
            var valid = stations.Where(s => CanReachNode(entryNode.Id, s.Id) && CanReachNode(s.Id, exitNode.Id)).ToList();
            if (valid.Count > 0)
            {
                stops.Add(valid[_rng.Next(valid.Count)].Id);
            }
        }

        _endlessWaveIndex++;
        double spacing = Math.Max(7.5, 13.5 - (_endlessWaveIndex * 0.25));
        double targetEta = type == TrainType.Express ? 28.0 : (type == TrainType.Freight ? 54.0 : 40.0);
        var entry = new TimetableEntry
        {
            Id = $"endless_{_endlessWaveIndex}",
            Callsign = $"{spec.ShortCode}-E{_endlessWaveIndex:D2}",
            Type = type,
            EntryPortalId = entryNode.Id,
            ExitPortalId = exitNode.Id,
            StopStationIds = stops,
            SpawnTime = ElapsedSeconds,
            TargetArrivalTime = ElapsedSeconds + targetEta,
            RewardBonus = 40 + (_endlessWaveIndex * 4)
        };

        Network.Timetable.Add(entry);
        _nextEndlessSpawnTime = ElapsedSeconds + spacing;
    }

    private List<int> GetUnlockedOutgoingIndices(RailNode node)
    {
        var list = new List<int>();
        for (int i = 0; i < node.OutgoingTrackIds.Count; i++)
        {
            if (_tracks.TryGetValue(node.OutgoingTrackIds[i], out var t) && t.IsUnlocked)
            {
                list.Add(i);
            }
        }
        return list;
    }

    public string GetNextHint()
    {
        if (Outcome == GameOutcome.Victory)
            return "¡Red dominada! Pulsa Siguiente Red para continuar la campaña.";
        if (Outcome == GameOutcome.Defeat)
            return "Demasiadas colisiones. Reintenta y usa Espacio (freno) ante cruces cerrados.";
        if (EmergencyBrakeActive)
            return "Freno de emergencia ACTIVO. Verifica agujas/señales y pulsa Espacio para reanudar.";

        var held = Trains.FirstOrDefault(t => t.State == TrainState.StoppedAtSignal);
        if (held != null && held.WaitingAtSignalId != null)
        {
            return $"{held.Callsign} detenido en {held.WaitingAtSignalId}. Haz clic en el semáforo para liberar la vía.";
        }

        var expressBehindFreight = Trains.FirstOrDefault(t => t.Type == TrainType.Express && t.State == TrainState.Running);
        if (expressBehindFreight != null)
        {
            var freightSame = Trains.FirstOrDefault(f => f.Type == TrainType.Freight && f.CurrentTrackId == expressBehindFreight.CurrentTrackId && f.DistanceOnTrack > expressBehindFreight.DistanceOnTrack);
            if (freightSame != null)
            {
                return $"¡{expressBehindFreight.Callsign} detrás de {freightSame.Callsign}! Desvía uno en la próxima aguja.";
            }
        }

        var affordableUpgrade = GetAvailableUpgrades().FirstOrDefault(u => u.Available && Credits >= u.Cost);
        if (affordableUpgrade != null)
        {
            return $"Mejora disponible: {affordableUpgrade.Label} (${affordableUpgrade.Cost}).";
        }

        var nextTrain = UpcomingTimetable.FirstOrDefault();
        if (nextTrain != null)
        {
            double eta = Math.Max(0, nextTrain.SpawnTime - ElapsedSeconds);
            return $"Próximo: {nextTrain.Callsign} en {eta:0}s. Revisa las agujas y señales activas.";
        }

        return "Mantén separación segura entre trenes y pulsa semáforos para alternar cruces.";
    }
}
