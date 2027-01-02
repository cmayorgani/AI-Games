namespace F1.Simulation;

public sealed record QualifyingPhaseEntry(
    int Position,
    string Code,
    string DriverName,
    string TeamId,
    double LapTimeSec,
    bool Eliminated,
    bool IsPlayer = false);

public sealed record QualifyingWeekendResult(
    string CircuitId,
    string CircuitName,
    WeatherState Weather,
    int Seed,
    IReadOnlyList<QualifyingPhaseEntry> Q1Results,
    IReadOnlyList<QualifyingPhaseEntry> Q2Results,
    IReadOnlyList<QualifyingPhaseEntry> Q3Results,
    IReadOnlyList<QualifyingPhaseEntry> Q1Eliminated,
    IReadOnlyList<QualifyingPhaseEntry> Q2Eliminated,
    double PoleLapTimeSec,
    string PoleDriverCode,
    IReadOnlyList<QualifyingResult> StartingGrid);

/// <summary>
/// Simulador determinista del formato oficial de clasificación Q1 / Q2 / Q3:
/// Q1 (20 -> 15, 5 eliminados P16-P20), Q2 (15 -> 10, 5 eliminados P11-P15) y Q3 (10 -> 1, pole y top 10).
/// </summary>
public static class QualifyingSimulator
{
    public const int Q1Advancers = 15;
    public const int Q2Advancers = 10;

    public static QualifyingWeekendResult Run(
        CircuitDefinition circuit,
        IReadOnlyList<DriverProfile>? drivers = null,
        WeatherState weather = WeatherState.Seco,
        int seed = 2026,
        string? playerDriverCode = null,
        double? playerLapTimeOverride = null)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        var grid = drivers ?? TeamCatalog.Drivers;
        if (grid.Count == 0)
        {
            throw new ArgumentException("Driver grid cannot be empty.", nameof(drivers));
        }

        double wetness = weather switch
        {
            WeatherState.Nublado => 0.04,
            WeatherState.LluviaLigera => 0.45,
            WeatherState.LluviaIntensa => 0.90,
            _ => 0.0
        };

        var rng = new Random(seed ^ 0x4E1F);
        double baseLapSec = Math.Clamp(circuit.LengthM / 58.0, 62.0, 125.0);
        double altitudeFactor = 1.0 - (1.0 - circuit.AirDensityRatio) * 0.04;

        bool IsPlayerDriver(DriverProfile d) =>
            !string.IsNullOrEmpty(playerDriverCode) &&
            string.Equals(d.Code, playerDriverCode, StringComparison.OrdinalIgnoreCase);

        double SimulateLap(DriverProfile profile, double trackEvolutionFactor)
        {
            if (IsPlayerDriver(profile) && playerLapTimeOverride.HasValue && playerLapTimeOverride.Value > 0.0)
            {
                return playerLapTimeOverride.Value;
            }

            var team = TeamCatalog.GetTeam(profile.TeamId);
            double skillFactor = 1.0 / Math.Clamp(profile.PaceSkill, 0.90, 1.06);
            double aeroFactor = 1.0 / Math.Clamp((team.EngineRating + team.AeroRating) * 0.5, 0.95, 1.05);
            double wetPenalty = wetness * (0.14 - 0.06 * profile.WetSkill);
            double variance = (rng.NextDouble() - 0.5) * (1.25 - profile.ConsistencySkill * 0.65);
            return Math.Max(40.0, baseLapSec * altitudeFactor * trackEvolutionFactor * skillFactor * aeroFactor * (1.0 + wetPenalty) + variance);
        }

        // Q1: todos los pilotos (normalmente 20) -> pasan los 15 mejores
        var q1Raw = grid
            .Select(d => new QualifyingPhaseEntry(
                Position: 0,
                Code: d.Code,
                DriverName: d.Name,
                TeamId: d.TeamId,
                LapTimeSec: SimulateLap(d, 1.000),
                Eliminated: false,
                IsPlayer: IsPlayerDriver(d)))
            .OrderBy(e => e.LapTimeSec)
            .ThenBy(e => e.Code, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int q1PassCount = Math.Min(Q1Advancers, q1Raw.Length);
        var q1Results = new List<QualifyingPhaseEntry>(q1Raw.Length);
        var q1Eliminated = new List<QualifyingPhaseEntry>();
        var q2Drivers = new List<DriverProfile>(q1PassCount);
        var profileByCode = grid.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < q1Raw.Length; i++)
        {
            bool eliminated = i >= q1PassCount;
            var entry = q1Raw[i] with { Position = i + 1, Eliminated = eliminated };
            q1Results.Add(entry);
            if (eliminated)
            {
                q1Eliminated.Add(entry);
            }
            else if (profileByCode.TryGetValue(entry.Code, out var p))
            {
                q2Drivers.Add(p);
            }
        }

        // Q2: 15 pilotos -> pasan los 10 mejores (mejor evolución de pista)
        var q2Raw = q2Drivers
            .Select(d => new QualifyingPhaseEntry(
                Position: 0,
                Code: d.Code,
                DriverName: d.Name,
                TeamId: d.TeamId,
                LapTimeSec: SimulateLap(d, 0.996),
                Eliminated: false,
                IsPlayer: IsPlayerDriver(d)))
            .OrderBy(e => e.LapTimeSec)
            .ThenBy(e => e.Code, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int q2PassCount = Math.Min(Q2Advancers, q2Raw.Length);
        var q2Results = new List<QualifyingPhaseEntry>(q2Raw.Length);
        var q2Eliminated = new List<QualifyingPhaseEntry>();
        var q3Drivers = new List<DriverProfile>(q2PassCount);

        for (int i = 0; i < q2Raw.Length; i++)
        {
            bool eliminated = i >= q2PassCount;
            var entry = q2Raw[i] with { Position = i + 1, Eliminated = eliminated };
            q2Results.Add(entry);
            if (eliminated)
            {
                q2Eliminated.Add(entry);
            }
            else if (profileByCode.TryGetValue(entry.Code, out var p))
            {
                q3Drivers.Add(p);
            }
        }

        // Q3: 10 pilotos -> lucha por la Pole (máximo grip de pista)
        var q3Raw = q3Drivers
            .Select(d => new QualifyingPhaseEntry(
                Position: 0,
                Code: d.Code,
                DriverName: d.Name,
                TeamId: d.TeamId,
                LapTimeSec: SimulateLap(d, 0.992),
                Eliminated: false,
                IsPlayer: IsPlayerDriver(d)))
            .OrderBy(e => e.LapTimeSec)
            .ThenBy(e => e.Code, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var q3Results = new List<QualifyingPhaseEntry>(q3Raw.Length);
        for (int i = 0; i < q3Raw.Length; i++)
        {
            q3Results.Add(q3Raw[i] with { Position = i + 1, Eliminated = false });
        }

        // Construir parrilla final P1..P20 (Q3 -> Q2 eliminados -> Q1 eliminados)
        var startingGrid = new List<QualifyingResult>(grid.Count);
        int pos = 1;
        foreach (var e in q3Results)
        {
            startingGrid.Add(new QualifyingResult(pos++, e.Code, e.DriverName, e.TeamId, e.LapTimeSec, e.IsPlayer));
        }
        foreach (var e in q2Eliminated)
        {
            startingGrid.Add(new QualifyingResult(pos++, e.Code, e.DriverName, e.TeamId, e.LapTimeSec, e.IsPlayer));
        }
        foreach (var e in q1Eliminated)
        {
            startingGrid.Add(new QualifyingResult(pos++, e.Code, e.DriverName, e.TeamId, e.LapTimeSec, e.IsPlayer));
        }

        double poleLap = q3Results.Count > 0 ? q3Results[0].LapTimeSec : startingGrid[0].LapTimeSec;
        string poleCode = q3Results.Count > 0 ? q3Results[0].Code : startingGrid[0].Code;

        return new QualifyingWeekendResult(
            CircuitId: circuit.Id,
            CircuitName: circuit.Name,
            Weather: weather,
            Seed: seed,
            Q1Results: q1Results,
            Q2Results: q2Results,
            Q3Results: q3Results,
            Q1Eliminated: q1Eliminated,
            Q2Eliminated: q2Eliminated,
            PoleLapTimeSec: poleLap,
            PoleDriverCode: poleCode,
            StartingGrid: startingGrid);
    }
}
