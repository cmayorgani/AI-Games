using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Dune2000.Simulation;

public sealed class CampaignProgress
{
    public HouseId House { get; set; } = HouseId.Atreides;
    public int CurrentMissionIndex { get; set; }
    public List<int> CompletedMissions { get; set; } = new();
    public int TotalVictories { get; set; }
    public double BestTimeSeconds { get; set; }
    public string LastPlayedUtc { get; set; } = string.Empty;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public void MarkMissionCompleted(int missionIndex, double elapsedSeconds)
    {
        if (!CompletedMissions.Contains(missionIndex))
        {
            CompletedMissions.Add(missionIndex);
            CompletedMissions.Sort();
        }

        TotalVictories++;
        if (BestTimeSeconds <= 0.0 || elapsedSeconds < BestTimeSeconds)
        {
            BestTimeSeconds = elapsedSeconds;
        }

        int maxIndex = CampaignCatalog.Missions.Count - 1;
        CurrentMissionIndex = Math.Clamp(missionIndex + 1, 0, maxIndex);
        LastPlayedUtc = DateTime.UtcNow.ToString("O");
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static CampaignProgress FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new CampaignProgress();
        }

        try
        {
            return JsonSerializer.Deserialize<CampaignProgress>(json, JsonOptions) ?? new CampaignProgress();
        }
        catch
        {
            return new CampaignProgress();
        }
    }

    public void SaveToFile(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        LastPlayedUtc = DateTime.UtcNow.ToString("O");
        File.WriteAllText(path, ToJson());
    }

    public static CampaignProgress LoadFromFile(string path)
    {
        if (!File.Exists(path))
        {
            return new CampaignProgress();
        }

        try
        {
            return FromJson(File.ReadAllText(path));
        }
        catch
        {
            return new CampaignProgress();
        }
    }
}

public static class CampaignCatalog
{
    public static readonly IReadOnlyList<CampaignMissionDef> Missions = new List<CampaignMissionDef>
    {
        new(
            0,
            "Misión 1 — Toma de Posesión",
            "Despliega tu MCV en la Cuenca de Arrakeen, levanta energía eólica y una refinería para asegurar la cuota de especia antes de que la avanzada enemiga te expulse.",
            "Destruye la base enemiga o recolecta 1500 Solaris de especia.",
            "arrakeen_basin",
            HouseId.Harkonnen,
            Difficulty.Iniciado,
            2200, 1100, 1500,
            StartWithBaseBuilt: false,
            ExtraEnemyUnits: 0,
            WormCount: 1),
        new(
            1,
            "Misión 2 — El Cinturón de Especia",
            "Las Dunas Gemelas esconden dos vetas riquísimas, pero el desierto está vigilado por patrullas rápidas y gusanos hambrientos.",
            "Elimina todas las estructuras enemigas en las Dunas Gemelas.",
            "twin_dunes",
            HouseId.Ordos,
            Difficulty.Iniciado,
            2600, 1800, 0,
            StartWithBaseBuilt: true,
            ExtraEnemyUnits: 1,
            WormCount: 2),
        new(
            2,
            "Misión 3 — Paso de Sietch Tabr",
            "Los desfiladeros rocosos de Sietch Tabr recompensan a quien fortifique con torretas y controle la alta energía.",
            "Rompe el bloqueo y destruye los edificios enemigos.",
            "sietch_tabr",
            HouseId.Harkonnen,
            Difficulty.Comandante,
            2800, 2200, 0,
            StartWithBaseBuilt: true,
            ExtraEnemyUnits: 2,
            WormCount: 1),
        new(
            3,
            "Misión 4 — Furia de Shai-Hulud",
            "El Cráter del Emperador hierve en especia roja, pero las vibraciones despiertan a dos gigantescos gusanos de arena.",
            "Asegura el cráter y arrasa la base rival.",
            "emperor_crater",
            HouseId.Ordos,
            Difficulty.Comandante,
            3000, 2500, 0,
            StartWithBaseBuilt: true,
            ExtraEnemyUnits: 3,
            WormCount: 2),
        new(
            4,
            "Misión 5 — Guerra Total",
            "El enemigo despliega tecnología Ix y apoyo constante. Construye tu Puerto Espacial y usa tu arma especial para abrir brecha.",
            "Neutraliza todo el complejo militar enemigo.",
            "shield_wall",
            HouseId.Harkonnen,
            Difficulty.Emperador,
            3200, 3000, 0,
            StartWithBaseBuilt: true,
            ExtraEnemyUnits: 4,
            WormCount: 2),
        new(
            5,
            "Misión 6 — El Trono de Arrakis",
            "Batalla definitiva en la Gran Cuenca Imperial (104×76). Quien domine el Palacio y la especia gobernará Dune para el Emperador.",
            "Destruye hasta el último edificio de la Casa rival.",
            "imperial_basin",
            HouseId.Harkonnen,
            Difficulty.Emperador,
            3500, 3400, 0,
            StartWithBaseBuilt: true,
            ExtraEnemyUnits: 5,
            WormCount: 2)
    };

    public static HouseId ResolveEnemyHouse(HouseId playerHouse, HouseId defaultEnemy)
    {
        if (playerHouse != defaultEnemy)
        {
            return defaultEnemy;
        }

        return playerHouse switch
        {
            HouseId.Atreides => HouseId.Harkonnen,
            HouseId.Harkonnen => HouseId.Ordos,
            _ => HouseId.Atreides
        };
    }
}
