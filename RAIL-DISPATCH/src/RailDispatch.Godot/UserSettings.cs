using System;
using System.IO;
using System.Text.Json;
using Godot;
using RailDispatch.Simulation;

namespace RailDispatch.GodotUi;

public sealed class UserSettings
{
    public int PaletteIndex { get; set; }
    public int UiScalePercent { get; set; } = 100;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }
    public string LastNetworkId { get; set; } = "valle_verde";
    public GameMode LastMode { get; set; } = GameMode.Campaign;
    public double GameSpeed { get; set; } = 1.0;

    public static double NormalizeGameSpeed(double speed)
    {
        if (speed <= 0.85) return 0.75;
        if (speed >= 1.25) return 1.50;
        return 1.0;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsPath => ProjectSettings.GlobalizePath("user://raildispatch_settings.json");
    public static string CampaignSavePath => ProjectSettings.GlobalizePath("user://raildispatch_campaign.json");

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
                    if (loaded.PaletteIndex < 0 || loaded.PaletteIndex >= GameTheme.Palettes.Length)
                    {
                        loaded.PaletteIndex = 0; // Default to Modo Oscuro
                    }
                    loaded.UiScalePercent = Math.Clamp(loaded.UiScalePercent, 100, 200);
                    loaded.GameSpeed = NormalizeGameSpeed(loaded.GameSpeed);
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back safely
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
            GameSpeed = NormalizeGameSpeed(GameSpeed);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write errors in sandboxed/headless runs
        }
    }
}
