using System;
using System.IO;
using System.Text.Json;
using Dune2000.Simulation;
using Godot;

namespace Dune2000.GodotUi;

public sealed class UserSettings
{
    public int PaletteIndex { get; set; }
    public int UiScalePercent { get; set; } = 100;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }
    public HouseId LastHouse { get; set; } = HouseId.Atreides;
    public string LastMapId { get; set; } = "arrakeen_basin";
    public Difficulty LastDifficulty { get; set; } = Difficulty.Iniciado;
    public double GameSpeed { get; set; } = 1.0;

    public static double NormalizeGameSpeed(double speed)
    {
        if (speed <= 0.85) return 0.75;
        if (speed >= 1.2) return 1.35;
        return 1.0;
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsPath => ProjectSettings.GlobalizePath("user://dune2000_settings.json");
    public static string CampaignSavePath => ProjectSettings.GlobalizePath("user://dune2000_campaign.json");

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
                    loaded.GameSpeed = NormalizeGameSpeed(loaded.GameSpeed);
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
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }
            UiScalePercent = Math.Clamp(UiScalePercent, 100, 200);
            GameSpeed = NormalizeGameSpeed(GameSpeed);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write failures in sandboxed/headless runs
        }
    }
}
