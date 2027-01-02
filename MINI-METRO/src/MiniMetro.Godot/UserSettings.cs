using System;
using System.IO;
using System.Text.Json;
using Godot;
using MiniMetro.Simulation;

namespace MiniMetro.GodotUi;

public sealed class UserSettings
{
    public int PaletteIndex { get; set; }
    public int UiScalePercent { get; set; } = 100;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }
    public bool ConfirmOnRestart { get; set; } = true;
    public string LastCityId { get; set; } = "london";
    public GameMode LastMode { get; set; } = GameMode.Normal;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string SettingsPath => ProjectSettings.GlobalizePath("user://minimetro_settings.json");
    public static string ScoresPath => ProjectSettings.GlobalizePath("user://minimetro_scores.json");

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
            PaletteIndex = Math.Clamp(PaletteIndex, 0, GameTheme.Palettes.Length - 1);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write errors in headless/sandbox environments
        }
    }
}
