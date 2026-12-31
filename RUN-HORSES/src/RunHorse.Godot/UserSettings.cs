using System;
using Godot;

namespace RunHorse.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://run_horse_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public GamePaletteId PaletteId { get; set; } = GamePaletteId.HipodromoClasico;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)GamePaletteId.HipodromoClasico);
                if (Enum.IsDefined(typeof(GamePaletteId), pal))
                {
                    settings.PaletteId = (GamePaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
            }
        }
        catch
        {
            // Usar valores seguros por defecto si no se puede leer la configuración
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
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la interfaz si el entorno no permite escritura
        }
    }
}
