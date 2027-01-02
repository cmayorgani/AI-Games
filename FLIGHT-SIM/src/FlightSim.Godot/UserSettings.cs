using System;
using System.IO;
using System.Text.Json;
using FlightSim.Simulation;
using Godot;

namespace FlightSim.GodotUi;

public sealed class UserSettings
{
    public int PaletteIndex { get; set; }
    public int UiScalePercent { get; set; } = 100;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }
    public AircraftId LastAircraft { get; set; } = AircraftId.Cessna172;
    public string LastRegionId { get; set; } = "bahia_calma";
    public WeatherKind LastWeather { get; set; } = WeatherKind.Despejado;
    public TimeOfDay LastTime { get; set; } = TimeOfDay.Dia;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsPath => ProjectSettings.GlobalizePath("user://flightsim_settings.json");
    public static string ProgressSavePath => ProjectSettings.GlobalizePath("user://flightsim_progress.json");

    public static UserSettings Load()
    {
        try
        {
            string path = SettingsPath;
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(path), JsonOptions);
                if (loaded != null)
                {
                    loaded.PaletteIndex = Math.Clamp(loaded.PaletteIndex, 0, GameTheme.Palettes.Length - 1);
                    loaded.UiScalePercent = Math.Clamp(loaded.UiScalePercent, 100, 200);
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults safely
        }
        return new UserSettings();
    }

    public void Save()
    {
        try
        {
            string path = SettingsPath;
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            UiScalePercent = Math.Clamp(UiScalePercent, 100, 200);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write failures in headless/sandboxed runs
        }
    }
}
