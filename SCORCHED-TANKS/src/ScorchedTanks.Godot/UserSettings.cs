using System;
using System.IO;
using System.Text.Json;
using Godot;
using ScorchedTanks.Simulation;

namespace ScorchedTanks.GodotUi;

public sealed class UserSettings
{
    public int PaletteIndex { get; set; }
    public int UiScalePercent { get; set; } = 100;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }
    public string LastBiomeId { get; set; } = "desierto";
    public int LastRounds { get; set; } = 3;
    public AiDifficulty LastDifficulty { get; set; } = AiDifficulty.Artillero;
    public GameMode LastMode { get; set; } = GameMode.VsAi;
    public int LastPlayerCount { get; set; } = 2;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsPath => ProjectSettings.GlobalizePath("user://scorched_tanks_settings.json");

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
                    loaded.LastPlayerCount = Math.Clamp(loaded.LastPlayerCount, 2, 4);
                    if (loaded.LastRounds is not (3 or 5 or 10)) loaded.LastRounds = 3;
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
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write failures in headless/sandboxed runs
        }
    }
}
