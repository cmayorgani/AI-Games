namespace Atc.Simulation;

public sealed class ConflictPredictor
{
    private readonly ConflictConfig _config;

    public ConflictPredictor(ConflictConfig? config = null)
    {
        _config = config ?? new ConflictConfig();
    }

    public IReadOnlyList<Conflict> Predict(
        IReadOnlyCollection<Flight> flights,
        AirportDefinition? airport = null,
        GeoProjection? projection = null,
        WindCondition? wind = null)
    {
        var conflicts = new List<Conflict>();
        var active = flights.Where(IsAirborneActive).ToArray();
        if (active.Length < 2)
        {
            return conflicts;
        }

        // Proyección discreta sobre snapshots para respetar virajes y descensos reales
        var snapshots = active.Select(f => f.CreatePredictionSnapshot()).ToArray();
        int steps = Math.Max(1, (int)Math.Ceiling(_config.HorizonSeconds / _config.SampleStepSeconds));

        var bestByPair = new Dictionary<(int, int), Conflict>();

        for (int step = 0; step <= steps; step++)
        {
            double t = step * _config.SampleStepSeconds;
            if (step > 0)
            {
                foreach (var snap in snapshots)
                {
                    snap.Advance(_config.SampleStepSeconds, airport, projection, wind, t, recordHistory: false);
                }
            }

            for (int i = 0; i < snapshots.Length; i++)
            {
                for (int j = i + 1; j < snapshots.Length; j++)
                {
                    var first = snapshots[i];
                    var second = snapshots[j];

                    // Si ambos están aterrizando en la misma pista, evaluar estela turbulenta OACI
                    bool bothOnSameFinal = first.State == FlightState.EnAproximacion
                        && second.State == FlightState.EnAproximacion
                        && !string.IsNullOrEmpty(first.AssignedRunwayId)
                        && string.Equals(first.AssignedRunwayId, second.AssignedRunwayId, StringComparison.OrdinalIgnoreCase);

                    double horizontal = first.Position.DistanceTo(second.Position);
                    bool unknownAltitude = first.Transponder.PsrOnly || second.Transponder.PsrOnly
                        || !first.Transponder.ModeCEnabled || !second.Transponder.ModeCEnabled;
                    double altitudeDiff = unknownAltitude ? 0.0 : Math.Abs(first.AltitudeFeet - second.AltitudeFeet);

                    double warnDist = _config.WarningDistance;
                    double critDist = _config.CriticalDistance;
                    bool isWake = false;
                    string reason = unknownAltitude ? "SIN MODO C" : "SEPARACIÓN";

                    if (bothOnSameFinal && step == 0 && airport != null && projection != null)
                    {
                        var rwy = airport.FindRunway(first.AssignedRunwayId);
                        if (rwy != null)
                        {
                            var thr = projection.ToLocalNm(rwy.ThresholdCoordinate);
                            var leader = first.Position.DistanceTo(thr) <= second.Position.DistanceTo(thr) ? first : second;
                            var follower = ReferenceEquals(leader, first) ? second : first;
                            double requiredWakeNm = AircraftPerformanceProfile.WakeSeparationNm(
                                leader.Performance.WakeCategory,
                                follower.Performance.WakeCategory);
                            if (requiredWakeNm > critDist)
                            {
                                critDist = requiredWakeNm;
                                warnDist = requiredWakeNm + 1.5;
                                isWake = true;
                                reason = $"ESTELA {leader.Performance.WakeCategory.ToString().ToUpperInvariant()}";
                            }
                        }
                    }

                    var severity = isWake
                        ? WakeSeverityFor(horizontal, warnDist, critDist)
                        : SeverityFor(horizontal, altitudeDiff, warnDist, critDist);
                    if (severity == ConflictSeverity.Ninguno)
                    {
                        continue;
                    }

                    var key = (i, j);
                    var candidate = new Conflict(
                        active[i],
                        active[j],
                        severity,
                        t,
                        horizontal,
                        altitudeDiff,
                        (first.Position + second.Position) * 0.5,
                        isWake,
                        reason);

                    if (!bestByPair.TryGetValue(key, out var existing)
                        || candidate.Severity > existing.Severity
                        || (candidate.Severity == existing.Severity && candidate.ClosestHorizontalDistance < existing.ClosestHorizontalDistance))
                    {
                        bestByPair[key] = candidate;
                    }
                }
            }
        }

        conflicts.AddRange(bestByPair.Values.OrderByDescending(c => c.Severity).ThenBy(c => c.TimeToClosestSeconds));
        return conflicts;
    }

    public IReadOnlyList<MsawAlert> EvaluateMsaw(
        IReadOnlyCollection<Flight> flights,
        AirportDefinition airport,
        GeoProjection projection)
    {
        var alerts = new List<MsawAlert>();
        foreach (var flight in flights)
        {
            if (!IsAirborneActive(flight) || flight.State == FlightState.EnAproximacion || flight.Transponder.PsrOnly)
            {
                continue;
            }

            if (flight.Role is FlightRole.UasIntruder)
            {
                continue;
            }

            double distanceFromAirport = flight.Position.Length;
            if (distanceFromAirport < 4.5 && flight.Role is FlightRole.Arrival or FlightRole.Departure)
            {
                continue;
            }

            double bearing = flight.Position.ToHeadingDegrees();
            double msa = airport.GetMsaAtBearing(bearing);
            if (flight.AltitudeFeet < msa - 200)
            {
                alerts.Add(new MsawAlert(flight, msa, flight.AltitudeFeet));
            }
        }

        return alerts;
    }

    public IReadOnlyList<ExclusionAlert> EvaluateExclusionZones(
        IReadOnlyCollection<Flight> flights,
        AirportDefinition airport,
        GeoProjection projection)
    {
        var alerts = new List<ExclusionAlert>();
        var activeZones = airport.ExclusionZones.Where(z => z.Active).ToArray();
        if (activeZones.Length == 0)
        {
            return alerts;
        }

        foreach (var flight in flights)
        {
            if (!IsAirborneActive(flight))
            {
                continue;
            }

            foreach (var zone in activeZones)
            {
                bool unknownAlt = flight.Transponder.PsrOnly || !flight.Transponder.ModeCEnabled;
                bool insideVerticalBand = unknownAlt
                    || (flight.AltitudeFeet >= zone.FloorFeet && flight.AltitudeFeet <= zone.CeilingFeet);
                if (!insideVerticalBand)
                {
                    continue;
                }

                double dist = airport.DistanceToZoneEdgeNm(zone, flight.Position, projection);
                if (dist <= 0.001)
                {
                    alerts.Add(new ExclusionAlert(flight, zone, ConflictSeverity.Critico, 0));
                }
                else if (dist <= _config.ExclusionWarningDistanceNm)
                {
                    alerts.Add(new ExclusionAlert(flight, zone, ConflictSeverity.Atencion, dist));
                }
            }
        }

        return alerts.OrderByDescending(a => a.Severity).ThenBy(a => a.DistanceNm).ToArray();
    }

    private static bool IsAirborneActive(Flight flight) =>
        flight.State is not (FlightState.Aterrizado or FlightState.FueraDelSector or FlightState.EnTierraListo);

    private static ConflictSeverity WakeSeverityFor(double horizontal, double warnDist, double critDist)
    {
        if (horizontal <= critDist)
        {
            return ConflictSeverity.Critico;
        }

        if (horizontal <= warnDist)
        {
            return ConflictSeverity.Atencion;
        }

        return ConflictSeverity.Ninguno;
    }

    private static ConflictSeverity SeverityFor(double horizontal, double altitudeDifference, double warnDist, double critDist)
    {
        if (horizontal <= critDist && altitudeDifference <= 950)
        {
            return ConflictSeverity.Critico;
        }

        if (horizontal <= warnDist && altitudeDifference <= 1200)
        {
            return ConflictSeverity.Atencion;
        }

        return ConflictSeverity.Ninguno;
    }
}
