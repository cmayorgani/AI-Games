using System.Text.Json;

namespace F1.Simulation;

public sealed record DriverStandingRow(
    int Position,
    string Code,
    string Name,
    string TeamId,
    string TeamName,
    int Number,
    string PrimaryHex,
    int Points,
    int Wins,
    int Podiums);

public sealed record ConstructorStandingRow(
    int Position,
    string TeamId,
    string TeamName,
    string PrimaryHex,
    int Points,
    int Wins);

public sealed record ChampionshipRaceRecord(
    int Round,
    string CircuitId,
    string CircuitName,
    string WinnerCode,
    int PlayerPosition,
    int PlayerPoints,
    IReadOnlyList<string> Top10Codes);

/// <summary>
/// Estado puro del Campeonato de Temporada de Fórmula 1 (24 GP).
/// Gestiona puntuación oficial (25, 18, 15, 12, 10, 8, 6, 4, 2, 1),
/// clasificaciones de pilotos (20) y constructores (10), y persistencia JSON.
/// </summary>
public sealed class ChampionshipState
{
    public const int TotalRounds = 24;

    public static readonly int[] OfficialPointsTable = { 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 };

    private readonly Dictionary<string, int> _driverPoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _driverWins = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _driverPodiums = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _constructorPoints = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _constructorWins = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ChampionshipRaceRecord> _results = new();

    public int CurrentRound { get; private set; } = 1;
    public bool SeasonCompleted { get; private set; }
    public IReadOnlyList<ChampionshipRaceRecord> Results => _results;

    public CircuitDefinition CurrentCircuit =>
        CircuitCatalog.All[Math.Clamp(CurrentRound - 1, 0, CircuitCatalog.All.Count - 1)];

    public ChampionshipState()
    {
        InitializeBuckets();
    }

    private void InitializeBuckets()
    {
        _driverPoints.Clear();
        _driverWins.Clear();
        _driverPodiums.Clear();
        _constructorPoints.Clear();
        _constructorWins.Clear();

        foreach (var driver in TeamCatalog.Drivers)
        {
            _driverPoints[driver.Code] = 0;
            _driverWins[driver.Code] = 0;
            _driverPodiums[driver.Code] = 0;
        }

        foreach (var team in TeamCatalog.Teams)
        {
            _constructorPoints[team.Id] = 0;
            _constructorWins[team.Id] = 0;
        }
    }

    public static int PointsForPosition(int position) =>
        position >= 1 && position <= OfficialPointsTable.Length
            ? OfficialPointsTable[position - 1]
            : 0;

    public int GetDriverPoints(string driverCode) =>
        _driverPoints.TryGetValue(driverCode, out int pts) ? pts : 0;

    public int GetConstructorPoints(string teamId) =>
        _constructorPoints.TryGetValue(teamId, out int pts) ? pts : 0;

    public void RecordRaceResult(RaceSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        var orderedCodes = summary.Classification
            .OrderBy(c => c.Position)
            .Select(c => c.Code)
            .ToArray();

        RecordRaceResult(summary.CircuitId, summary.CircuitName, orderedCodes, summary.PlayerPosition);
    }

    public void RecordRaceResult(
        string circuitId,
        string circuitName,
        IReadOnlyList<string> orderedDriverCodes,
        int playerPosition = 0)
    {
        ArgumentNullException.ThrowIfNull(orderedDriverCodes);

        var top10 = new List<string>(Math.Min(10, orderedDriverCodes.Count));
        string winnerCode = orderedDriverCodes.Count > 0 ? orderedDriverCodes[0] : "---";

        for (int i = 0; i < orderedDriverCodes.Count; i++)
        {
            string code = orderedDriverCodes[i];
            int pos = i + 1;
            int pts = PointsForPosition(pos);

            if (pos <= 10)
            {
                top10.Add(code);
            }

            if (!_driverPoints.ContainsKey(code))
            {
                continue;
            }

            _driverPoints[code] += pts;
            if (pos == 1) _driverWins[code]++;
            if (pos <= 3) _driverPodiums[code]++;

            var driver = FindDriver(code);
            if (driver != null && _constructorPoints.ContainsKey(driver.TeamId))
            {
                _constructorPoints[driver.TeamId] += pts;
                if (pos == 1) _constructorWins[driver.TeamId]++;
            }
        }

        _results.Add(new ChampionshipRaceRecord(
            Round: CurrentRound,
            CircuitId: circuitId,
            CircuitName: circuitName,
            WinnerCode: winnerCode,
            PlayerPosition: playerPosition,
            PlayerPoints: PointsForPosition(playerPosition),
            Top10Codes: top10));
    }

    public void AdvanceRound()
    {
        if (CurrentRound < TotalRounds)
        {
            CurrentRound++;
        }
        else
        {
            SeasonCompleted = true;
        }
    }

    public void Reset()
    {
        CurrentRound = 1;
        SeasonCompleted = false;
        _results.Clear();
        InitializeBuckets();
    }

    public IReadOnlyList<DriverStandingRow> GetDriverStandings()
    {
        var sorted = TeamCatalog.Drivers
            .Select(d =>
            {
                var team = TeamCatalog.GetTeam(d.TeamId);
                return (
                    Driver: d,
                    Team: team,
                    Points: _driverPoints.GetValueOrDefault(d.Code),
                    Wins: _driverWins.GetValueOrDefault(d.Code),
                    Podiums: _driverPodiums.GetValueOrDefault(d.Code));
            })
            .OrderByDescending(x => x.Points)
            .ThenByDescending(x => x.Wins)
            .ThenByDescending(x => x.Podiums)
            .ThenBy(x => x.Driver.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var rows = new List<DriverStandingRow>(sorted.Length);
        for (int i = 0; i < sorted.Length; i++)
        {
            var x = sorted[i];
            rows.Add(new DriverStandingRow(
                Position: i + 1,
                Code: x.Driver.Code,
                Name: x.Driver.Name,
                TeamId: x.Team.Id,
                TeamName: x.Team.Name,
                Number: x.Driver.Number,
                PrimaryHex: x.Team.PrimaryHex,
                Points: x.Points,
                Wins: x.Wins,
                Podiums: x.Podiums));
        }
        return rows;
    }

    public IReadOnlyList<ConstructorStandingRow> GetConstructorStandings()
    {
        var sorted = TeamCatalog.Teams
            .Select(t => (
                Team: t,
                Points: _constructorPoints.GetValueOrDefault(t.Id),
                Wins: _constructorWins.GetValueOrDefault(t.Id)))
            .OrderByDescending(x => x.Points)
            .ThenByDescending(x => x.Wins)
            .ThenBy(x => x.Team.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var rows = new List<ConstructorStandingRow>(sorted.Length);
        for (int i = 0; i < sorted.Length; i++)
        {
            var x = sorted[i];
            rows.Add(new ConstructorStandingRow(
                Position: i + 1,
                TeamId: x.Team.Id,
                TeamName: x.Team.Name,
                PrimaryHex: x.Team.PrimaryHex,
                Points: x.Points,
                Wins: x.Wins));
        }
        return rows;
    }

    public string Serialize()
    {
        var dto = new ChampionshipDto
        {
            CurrentRound = CurrentRound,
            SeasonCompleted = SeasonCompleted,
            DriverPoints = new Dictionary<string, int>(_driverPoints),
            DriverWins = new Dictionary<string, int>(_driverWins),
            DriverPodiums = new Dictionary<string, int>(_driverPodiums),
            ConstructorPoints = new Dictionary<string, int>(_constructorPoints),
            ConstructorWins = new Dictionary<string, int>(_constructorWins),
            Results = _results.ToList()
        };
        return JsonSerializer.Serialize(dto);
    }

    public static ChampionshipState Deserialize(string? json)
    {
        var state = new ChampionshipState();
        if (string.IsNullOrWhiteSpace(json))
        {
            return state;
        }

        try
        {
            var dto = JsonSerializer.Deserialize<ChampionshipDto>(json);
            if (dto == null)
            {
                return state;
            }

            state.CurrentRound = Math.Clamp(dto.CurrentRound, 1, TotalRounds);
            state.SeasonCompleted = dto.SeasonCompleted;

            if (dto.DriverPoints != null)
            {
                foreach (var kv in dto.DriverPoints)
                {
                    if (state._driverPoints.ContainsKey(kv.Key))
                    {
                        state._driverPoints[kv.Key] = Math.Max(0, kv.Value);
                    }
                }
            }
            if (dto.DriverWins != null)
            {
                foreach (var kv in dto.DriverWins)
                {
                    if (state._driverWins.ContainsKey(kv.Key))
                    {
                        state._driverWins[kv.Key] = Math.Max(0, kv.Value);
                    }
                }
            }
            if (dto.DriverPodiums != null)
            {
                foreach (var kv in dto.DriverPodiums)
                {
                    if (state._driverPodiums.ContainsKey(kv.Key))
                    {
                        state._driverPodiums[kv.Key] = Math.Max(0, kv.Value);
                    }
                }
            }
            if (dto.ConstructorPoints != null)
            {
                foreach (var kv in dto.ConstructorPoints)
                {
                    if (state._constructorPoints.ContainsKey(kv.Key))
                    {
                        state._constructorPoints[kv.Key] = Math.Max(0, kv.Value);
                    }
                }
            }
            if (dto.ConstructorWins != null)
            {
                foreach (var kv in dto.ConstructorWins)
                {
                    if (state._constructorWins.ContainsKey(kv.Key))
                    {
                        state._constructorWins[kv.Key] = Math.Max(0, kv.Value);
                    }
                }
            }
            if (dto.Results != null)
            {
                state._results.AddRange(dto.Results);
            }
        }
        catch
        {
            return new ChampionshipState();
        }

        return state;
    }

    private static DriverProfile? FindDriver(string code)
    {
        for (int i = 0; i < TeamCatalog.Drivers.Count; i++)
        {
            if (string.Equals(TeamCatalog.Drivers[i].Code, code, StringComparison.OrdinalIgnoreCase))
            {
                return TeamCatalog.Drivers[i];
            }
        }
        return null;
    }

    private sealed class ChampionshipDto
    {
        public int CurrentRound { get; set; } = 1;
        public bool SeasonCompleted { get; set; }
        public Dictionary<string, int>? DriverPoints { get; set; }
        public Dictionary<string, int>? DriverWins { get; set; }
        public Dictionary<string, int>? DriverPodiums { get; set; }
        public Dictionary<string, int>? ConstructorPoints { get; set; }
        public Dictionary<string, int>? ConstructorWins { get; set; }
        public List<ChampionshipRaceRecord>? Results { get; set; }
    }
}
