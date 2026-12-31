using System;
using Godot;
using RobotsWars.Simulation;

namespace RobotsWars.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://robots_wars_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public GamePaletteId PaletteId { get; set; } = GamePaletteId.CyberCyan;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool MouseAim { get; set; }
    public PaceMode PaceMode { get; set; } = PaceMode.Normal;

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)GamePaletteId.CyberCyan);
                if (Enum.IsDefined(typeof(GamePaletteId), pal))
                {
                    settings.PaletteId = (GamePaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
                settings.MouseAim = (bool)cfg.GetValue("controls", "mouse_aim", false);
                int pace = (int)cfg.GetValue("gameplay", "pace_mode", (int)PaceMode.Normal);
                if (Enum.IsDefined(typeof(PaceMode), pace))
                {
                    settings.PaceMode = (PaceMode)pace;
                }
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
            cfg.SetValue("controls", "mouse_aim", MouseAim);
            cfg.SetValue("gameplay", "pace_mode", (int)PaceMode);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
