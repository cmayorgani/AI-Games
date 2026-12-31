using System;
using Centipede.Simulation;
using Godot;

namespace Centipede.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://centipede_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public GardenPaletteId PaletteId { get; set; } = GardenPaletteId.NeonArcade1981;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public FireMode FireMode { get; set; } = FireMode.ClasicoArcade;
    public bool MouseControl { get; set; }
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
                int pal = (int)cfg.GetValue("display", "palette", (int)GardenPaletteId.NeonArcade1981);
                if (Enum.IsDefined(typeof(GardenPaletteId), pal))
                {
                    settings.PaletteId = (GardenPaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);

                int fm = (int)cfg.GetValue("gameplay", "fire_mode", (int)FireMode.ClasicoArcade);
                if (Enum.IsDefined(typeof(FireMode), fm))
                {
                    settings.FireMode = (FireMode)fm;
                }
                settings.MouseControl = (bool)cfg.GetValue("gameplay", "mouse_control", false);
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
            cfg.SetValue("gameplay", "fire_mode", (int)FireMode);
            cfg.SetValue("gameplay", "mouse_control", MouseControl);
            cfg.SetValue("records", "high_score", HighScore);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
