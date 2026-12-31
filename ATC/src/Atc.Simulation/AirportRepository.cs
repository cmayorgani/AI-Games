using System.Text.Json;

namespace Atc.Simulation;

public static class AirportRepository
{
    public static readonly IReadOnlyList<string> DefaultAirportIds = new[]
    {
        "mnmg", "ksan", "egkk", "mmmx", "sbgr", "faor", "omdb", "skbo", "yssy", "lemd", "rjtt", "kjfk", "eham"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static AirportDefinition LoadFromJson(string json)
    {
        var airport = JsonSerializer.Deserialize<AirportDefinition>(json, SerializerOptions)
            ?? throw new InvalidOperationException("No se pudo deserializar la definición del aeropuerto.");
        return airport;
    }

    public static AirportDefinition LoadFromFile(string path)
    {
        string json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    public static IReadOnlyList<AirportDefinition> LoadFromDirectory(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            throw new DirectoryNotFoundException($"Directorio de aeropuertos no encontrado: {directoryPath}");
        }

        return Directory.EnumerateFiles(directoryPath, "*.json")
            .Select(LoadFromFile)
            .OrderBy(a => a.Difficulty)
            .ThenBy(a => a.EffectivePhysicalRunways)
            .ThenBy(a => a.Icao, StringComparer.Ordinal)
            .ToArray();
    }
}
