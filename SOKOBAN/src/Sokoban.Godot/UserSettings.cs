using System;
using System.Collections.Generic;
using Godot;
using Sokoban.Simulation;

namespace Sokoban.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://sokoban_settings.cfg";

    public float UiScale { get; set; } = 1.0f;
    public SokobanPaletteId PaletteId { get; set; } = SokobanPaletteId.WarehouseIndustrial;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool ShowDeadlockWarnings { get; set; } = true;
    public bool ShowGridLines { get; set; } = true;
    public bool ShowStaticDeadlockHints { get; set; }
    public Dictionary<string, LevelProgress> Progress { get; } = new(StringComparer.Ordinal);

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)SokobanPaletteId.WarehouseIndustrial);
                if (Enum.IsDefined(typeof(SokobanPaletteId), pal))
                {
                    settings.PaletteId = (SokobanPaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.ShowDeadlockWarnings = (bool)cfg.GetValue("gameplay", "deadlock_warnings", true);
                settings.ShowGridLines = (bool)cfg.GetValue("display", "grid_lines", true);
                settings.ShowStaticDeadlockHints = (bool)cfg.GetValue("gameplay", "static_deadlock_hints", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);

                if (cfg.HasSection("progress"))
                {
                    foreach (string key in cfg.GetSectionKeys("progress"))
                    {
                        string raw = (string)cfg.GetValue("progress", key, "");
                        string[] parts = raw.Split(',');
                        if (parts.Length == 3 &&
                            int.TryParse(parts[0], out int moves) &&
                            int.TryParse(parts[1], out int pushes) &&
                            int.TryParse(parts[2], out int stars))
                        {
                            settings.Progress[key] = new LevelProgress(true, moves, pushes, stars);
                        }
                    }
                }
            }
        }
        catch
        {
            // Mantener valores seguros por defecto
        }

        return settings;
    }

    public void SyncProgressFrom(IReadOnlyDictionary<string, LevelProgress> progress)
    {
        Progress.Clear();
        foreach (var kvp in progress)
        {
            if (kvp.Value.Completed)
            {
                Progress[kvp.Key] = kvp.Value;
            }
        }
    }

    public void Save()
    {
        try
        {
            var cfg = new ConfigFile();
            cfg.SetValue("display", "ui_scale", UiScale);
            cfg.SetValue("display", "palette", (int)PaletteId);
            cfg.SetValue("display", "reduced_motion", ReducedMotion);
            cfg.SetValue("display", "grid_lines", ShowGridLines);
            cfg.SetValue("gameplay", "deadlock_warnings", ShowDeadlockWarnings);
            cfg.SetValue("gameplay", "static_deadlock_hints", ShowStaticDeadlockHints);
            cfg.SetValue("audio", "muted", Muted);

            foreach (var kvp in Progress)
            {
                if (kvp.Value.Completed)
                {
                    cfg.SetValue("progress", kvp.Key, $"{kvp.Value.BestMoves},{kvp.Value.BestPushes},{kvp.Value.BestStars}");
                }
            }

            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
