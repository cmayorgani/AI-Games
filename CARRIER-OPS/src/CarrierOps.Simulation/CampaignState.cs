using System.Text.Json;
using System.Text.Json.Serialization;

namespace CarrierOps.Simulation;

public sealed class CampaignProgress
{
    public int Version { get; set; } = 1;
    public int CurrentMissionIndex { get; set; }
    public Difficulty Difficulty { get; set; } = Difficulty.Aviador;
    public List<string> CompletedMissionIds { get; set; } = new();
    public int TotalScore { get; set; }
    public int TotalLaunches { get; set; }
    public int TotalRecoveries { get; set; }
    public int Total3Wires { get; set; }
    public int TotalThreatsDestroyed { get; set; }
    public int TotalAircraftLost { get; set; }
    public double LastClockHours { get; set; } = 8.0;
    public double BestLsoAverage { get; set; }
    public string LastCarrierName { get; set; } = "Clase Nimitz (CVN-68)";
    public string UpdatedUtc { get; set; } = DateTime.UtcNow.ToString("O");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    [JsonIgnore]
    public bool IsCompleted => CurrentMissionIndex >= CarrierCatalog.Campaign.Count;

    [JsonIgnore]
    public MissionSpec? CurrentMission =>
        CarrierCatalog.Campaign.Count == 0
            ? null
            : CarrierCatalog.Campaign[Math.Clamp(CurrentMissionIndex, 0, CarrierCatalog.Campaign.Count - 1)];

    public void RecordMissionVictory(MissionSpec mission, CarrierSummary summary, double endClockHours)
    {
        if (!CompletedMissionIds.Contains(mission.Id))
            CompletedMissionIds.Add(mission.Id);

        TotalScore += summary.Score;
        TotalLaunches += summary.LaunchesCompleted;
        TotalRecoveries += summary.RecoveriesCompleted;
        Total3Wires += summary.Perfect3Wires;
        TotalThreatsDestroyed += summary.ThreatsDestroyed;
        TotalAircraftLost += summary.AircraftLost;
        LastClockHours = endClockHours % 24.0;
        LastCarrierName = summary.CarrierName;
        if (summary.LsoAverage > BestLsoAverage) BestLsoAverage = summary.LsoAverage;

        int idx = -1;
        for (int i = 0; i < CarrierCatalog.Campaign.Count; i++)
        {
            if (CarrierCatalog.Campaign[i].Id == mission.Id) { idx = i; break; }
        }
        if (idx >= 0 && idx >= CurrentMissionIndex)
            CurrentMissionIndex = Math.Min(CarrierCatalog.Campaign.Count, idx + 1);

        UpdatedUtc = DateTime.UtcNow.ToString("O");
    }

    public void Reset(Difficulty difficulty = Difficulty.Aviador)
    {
        CurrentMissionIndex = 0;
        Difficulty = difficulty;
        CompletedMissionIds.Clear();
        TotalScore = 0;
        TotalLaunches = 0;
        TotalRecoveries = 0;
        Total3Wires = 0;
        TotalThreatsDestroyed = 0;
        TotalAircraftLost = 0;
        LastClockHours = 8.0;
        BestLsoAverage = 0.0;
        LastCarrierName = CarrierCatalog.Carriers[0].Name;
        UpdatedUtc = DateTime.UtcNow.ToString("O");
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOpts);

    public static CampaignProgress FromJson(string json)
    {
        var loaded = JsonSerializer.Deserialize<CampaignProgress>(json, JsonOpts)
            ?? throw new InvalidDataException("JSON de campaña vacío o inválido.");
        loaded.CompletedMissionIds ??= new List<string>();
        loaded.CurrentMissionIndex = Math.Clamp(loaded.CurrentMissionIndex, 0, CarrierCatalog.Campaign.Count);
        loaded.LastClockHours = ((loaded.LastClockHours % 24.0) + 24.0) % 24.0;
        return loaded;
    }

    public void SaveToFile(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, ToJson());
    }

    public static CampaignProgress? LoadFromFile(string path)
    {
        if (!File.Exists(path)) return null;
        return FromJson(File.ReadAllText(path));
    }
}
