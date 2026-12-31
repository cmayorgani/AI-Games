using System;
using BrickBreaker.Simulation;
using Godot;

namespace BrickBreaker.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://brickbreaker_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public ArenaPaletteId PaletteId { get; set; } = ArenaPaletteId.NeonArcade;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool UseMousePaddle { get; set; }
    public int SelectedLevel { get; set; } = 1;
    public int HighScore { get; set; }

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)ArenaPaletteId.NeonArcade);
                if (Enum.IsDefined(typeof(ArenaPaletteId), pal))
                {
                    settings.PaletteId = (ArenaPaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
                settings.UseMousePaddle = (bool)cfg.GetValue("gameplay", "use_mouse_paddle", false);
                settings.SelectedLevel = Math.Clamp((int)cfg.GetValue("gameplay", "selected_level", 1), 1, LevelCatalog.TotalLevels);
                settings.HighScore = Math.Max(0, (int)cfg.GetValue("records", "high_score", 0));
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
            cfg.SetValue("audio", "muted", Muted);
            cfg.SetValue("gameplay", "use_mouse_paddle", UseMousePaddle);
            cfg.SetValue("gameplay", "selected_level", SelectedLevel);
            cfg.SetValue("records", "high_score", HighScore);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
