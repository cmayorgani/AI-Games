using System;
using Godot;

namespace F1.GodotUi;

public enum CameraViewMode
{
    Arcade3D = 0,
    Arcade2D = 1,
    MapaCircuito = 2
}

public sealed class UserSettings
{
    private const string SettingsPath = "user://f1_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public F1PaletteId PaletteId { get; set; } = F1PaletteId.BroadcastTv;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool ShowRacingLine { get; set; } = true;
    public CameraViewMode CameraMode { get; set; } = CameraViewMode.Arcade3D;

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)F1PaletteId.BroadcastTv);
                if (Enum.IsDefined(typeof(F1PaletteId), pal))
                {
                    settings.PaletteId = (F1PaletteId)pal;
                }
                int cam = (int)cfg.GetValue("display", "camera_mode", (int)CameraViewMode.Arcade3D);
                if (Enum.IsDefined(typeof(CameraViewMode), cam))
                {
                    settings.CameraMode = (CameraViewMode)cam;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.ShowRacingLine = (bool)cfg.GetValue("display", "show_racing_line", true);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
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
            cfg.SetValue("display", "camera_mode", (int)CameraMode);
            cfg.SetValue("display", "reduced_motion", ReducedMotion);
            cfg.SetValue("display", "show_racing_line", ShowRacingLine);
            cfg.SetValue("audio", "muted", Muted);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
