using System;
using Godot;

namespace PacMan.GodotUi;

public sealed class UserSettings
{
    public const string SettingsPath = "user://pacman_settings.cfg";
    public static readonly float[] ZoomLevels = [1.0f, 1.25f, 1.50f, 1.75f, 2.0f];

    public float UiScale { get; set; } = 1.0f;
    public PacManPaletteId PaletteId { get; set; } = PacManPaletteId.ArcadeClassic1980;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool ShowAiTargets { get; set; }
    public int HighScore { get; set; }
    public string LastMazeId { get; set; } = "classic";

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)PacManPaletteId.ArcadeClassic1980);
                if (Enum.IsDefined(typeof(PacManPaletteId), pal))
                {
                    settings.PaletteId = (PacManPaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.ShowAiTargets = (bool)cfg.GetValue("display", "show_ai_targets", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
                settings.HighScore = Math.Max(0, (int)cfg.GetValue("progress", "high_score", 0));
                settings.LastMazeId = (string)cfg.GetValue("progress", "last_maze_id", "classic");
            }
        }
        catch
        {
            // Ignorar errores de lectura y usar valores seguros por defecto
        }

        return settings;
    }

    public void Save()
    {
        try
        {
            var cfg = new ConfigFile();
            cfg.SetValue("display", "ui_scale", UiScale);
            cfg.SetValue("display", "palette", (int)PaletteId);
            cfg.SetValue("display", "reduced_motion", ReducedMotion);
            cfg.SetValue("display", "show_ai_targets", ShowAiTargets);
            cfg.SetValue("audio", "muted", Muted);
            cfg.SetValue("progress", "high_score", HighScore);
            cfg.SetValue("progress", "last_maze_id", LastMazeId);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
